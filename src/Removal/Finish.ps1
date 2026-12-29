# Embedded, fixed command. Only the running parent image can be removed.
# No caller may supply a program, script, arbitrary file path or directory list.
$ErrorActionPreference = 'Stop'
$committed = $false
$held = $false
$mutex = $null
$installer = $null
$ownsInstaller = $false
function Test-RegularPath([string]$name) {
    while ($name -and $name.Length -gt 3) {
        if ([IO.File]::GetAttributes($name) -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked path' }
        $name = [IO.Path]::GetDirectoryName($name)
    }
}
function Get-Digest([string]$file) {
    $sha = [Security.Cryptography.SHA256]::Create()
    $s = [IO.File]::OpenRead($file)
    try { return [BitConverter]::ToString($sha.ComputeHash($s)).Replace('-','') }
    finally { $s.Dispose(); $sha.Dispose() }
}
function Remove-EmptyFolder([string]$folder) {
    if (![IO.Directory]::Exists($folder)) { return }
    Test-RegularPath $folder
    if ([IO.Directory]::GetFileSystemEntries($folder).Length -eq 0) {
        [IO.Directory]::Delete($folder,$false)
    }
}
function Remove-CheckedFile([string]$file,[string]$sum) {
    Test-RegularPath $file
    if ((Get-Digest $file) -cne $sum) { throw 'Changed file' }
    [IO.File]::Delete($file)
}
try {
    $parent = [Diagnostics.Process]::GetProcessById([int]$env:MIMI_FINISH_PARENT)
    $null = $parent.Handle
    $image = $parent.MainModule.FileName
    if ([IO.Path]::GetFileName($image) -ine 'Mimi-mods.exe') { throw 'Parent mismatch' }
    $folder = [IO.Path]::GetDirectoryName($image)
    if ($folder.Length -le 3) { throw 'Invalid parent folder' }
    Test-RegularPath $image
    if ((Get-Digest $image) -cne $env:MIMI_FINISH_DIGEST) { throw 'Parent changed' }
    if ($env:MIMI_FINISH_ID -cnotmatch '^Mimi-mods-[0-9A-F]{24}$') { throw 'Unknown installation' }
    Add-Type -AssemblyName PresentationFramework
    [Console]::WriteLine('READY')
    [Console]::Out.Flush()
    if ([Console]::ReadLine() -cne 'complete') { return }
    $committed = $true
    if (!$parent.WaitForExit(45000)) { throw 'Application still open' }
    $mutex = [Threading.Mutex]::new($false,'Local\MMSJDY_Backrooms_Offline_v4')
    try { $held=$mutex.WaitOne(3000) } catch [Threading.AbandonedMutexException] { $held=$true }
    if (!$held) { throw 'Application reopened' }
    $installer = [Threading.Mutex]::new($false,'Local\MimiMods_InstallOrRemove_411')
    try { $ownsInstaller=$installer.WaitOne(0) } catch [Threading.AbandonedMutexException] { $ownsInstaller=$true }
    if (!$ownsInstaller) { throw 'Installation in progress' }
    if ($env:MIMI_FINISH_BROWSER -eq 'yes') {
        $profile = [IO.Path]::Combine([Environment]::GetFolderPath('LocalApplicationData'),'MMSJDY\ModManager')
        $loader = [IO.Path]::Combine($profile,'Browser\1.0.3405.78-x64\WebView2Loader.dll')
        if ([IO.File]::Exists($loader)) {
            Remove-CheckedFile $loader 'AE26D6EF7C8F6B533585EAD76318B6CBF8EFAD708064953A312DD97F4761BA45'
        }
        Remove-EmptyFolder ([IO.Path]::GetDirectoryName($loader))
        Remove-EmptyFolder ([IO.Path]::Combine($profile,'Browser'))
        Remove-EmptyFolder $profile
        Remove-EmptyFolder ([IO.Path]::GetDirectoryName($profile))
    }
    $registered=$false
    if ($env:MIMI_FINISH_REGISTERED -eq 'yes') {
        $name='Software\Microsoft\Windows\CurrentVersion\Uninstall\'+$env:MIMI_FINISH_ID
        $key=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($name)
        if ($key) {
            try {
                $cmd=([string][char]34)+$image+([string][char]34)+' --uninstall'
                if ($key.GetValue('MimiModsOwner') -cne 'Mimi-mods.Windows.4.11' -or
                    $key.GetValue('InstallLocation') -ine $folder -or
                    $key.GetValue('UninstallString') -ine $cmd -or $key.SubKeyCount -ne 0) { throw 'Registration changed' }
                $registered=$true
            } finally { $key.Dispose() }
        }
    }
    Remove-CheckedFile $image $env:MIMI_FINISH_DIGEST
    if ($registered) { [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKey($name,$false) }
    if ([IO.Path]::GetFileName($folder) -ieq 'Mimi-mods' -or $env:MIMI_FINISH_REGISTERED -eq 'yes') {
        Remove-EmptyFolder $folder
    }
    $installer.ReleaseMutex()
    $ownsInstaller=$false
    $mutex.ReleaseMutex()
    $held=$false
    if ($env:MIMI_FINISH_SUCCESS) {
        [void][System.Windows.MessageBox]::Show($env:MIMI_FINISH_SUCCESS,'Mimi-mods','OK','Information')
    }
}
catch {
    if ($committed) {
        [void][System.Windows.MessageBox]::Show(($env:MIMI_FINISH_ERROR+[Environment]::NewLine+$image),'Mimi-mods','OK','Warning')
    }
    exit 1
}
finally {
    if ($ownsInstaller) { $installer.ReleaseMutex() }
    if ($installer) { $installer.Dispose() }
    if ($held) { $mutex.ReleaseMutex() }
    if ($mutex) { $mutex.Dispose() }
    if ($parent) { $parent.Dispose() }
}
