[CmdletBinding()]
param([string]$Zig=$env:MIMI_ZIG,[switch]$Test)
$ErrorActionPreference='Stop'
if (!$Zig){$Zig=(Get-Command zig.exe -ErrorAction Stop).Source}
$Zig=(Resolve-Path -LiteralPath $Zig).Path
if ((& $Zig version) -ne '0.14.1'){throw 'Build the native installer with Zig 0.14.1 x64.'}
Push-Location (Join-Path $PSScriptRoot '..\..')
try {
    $cc=@('cc','-std=c11','-target','x86_64-windows-gnu','-DUNICODE','-D_UNICODE','-municode',
          '-Os','-s','-Werror=implicit-function-declaration','-Werror=incompatible-pointer-types')
    $libs=@('-luser32','-ladvapi32','-lbcrypt','-lwintrust','-lcrypt32','-lwinhttp','-lcomctl32','-lshell32','-lole32')
    & $Zig rc /c 65001 /fo .cache\Package.res installer\runtime\Package.rc
    if($LASTEXITCODE){throw 'Could not embed the installer resources.'}
    & $Zig @cc '-Wl,--subsystem,windows' installer\runtime\Host.c .cache\Package.res @libs -o bin\Mimi-mods-Setup.exe
    if($LASTEXITCODE){throw 'Native installer compilation failed.'}
    $outer=Get-Item -LiteralPath 'bin\Mimi-mods-Setup.exe'
    $inner=Get-Item -LiteralPath '.cache\SetupEngine.exe'
    $image=[IO.File]::ReadAllBytes($outer.FullName)
    $opt=[BitConverter]::ToInt32($image,60)+24
    if([BitConverter]::ToUInt16($image,$opt+68) -ne 2 -or [BitConverter]::ToUInt32($image,$opt+224) -ne 0){
        throw 'Setup must be a native 64-bit GUI executable without a CLR dependency.'
    }
    if($outer.VersionInfo.FileVersion -ne $inner.VersionInfo.FileVersion -or
       $outer.VersionInfo.FileDescription -cne $inner.VersionInfo.FileDescription -or
       $outer.VersionInfo.ProductName -cne 'Mimi-mods' -or $outer.Length -ge 32MB){
        throw 'The native wrapper does not match the update metadata.'
    }
    if($Test) {
        & $Zig @cc installer\runtime\RuntimeTests.c .cache\Package.res @libs -o bin\RuntimeTests.exe
        if($LASTEXITCODE){throw 'Native installer test compilation failed.'}
        & .\bin\RuntimeTests.exe
        if($LASTEXITCODE){throw 'Prerequisite tests failed.'}
        & $Zig @cc installer\runtime\DialogTests.c .cache\Package.res @libs -o bin\DialogTests.exe
        if($LASTEXITCODE){throw 'Native dialog test compilation failed.'}
        & .\bin\DialogTests.exe
        if($LASTEXITCODE){throw "Native dialog test failed ($LASTEXITCODE)."}
        $check=Start-Process -FilePath $outer.FullName -ArgumentList '--check-package' -WindowStyle Hidden -Wait -PassThru
        if($check.ExitCode -ne 0){throw "Native to WPF handoff failed ($($check.ExitCode))."}
        Write-Host 'PASS release EXE to WPF, offline path and update identity (no install)'
    }
} finally { Pop-Location }
