[CmdletBinding()]
param(
    [switch]$Test,
    [switch]$GuideTest,
    [string]$Screenshots,
    [string]$Volumes,
    [string]$PreviousLauncher,
    [string]$Zig=$env:MIMI_ZIG,
    [string]$TestFolder
)
$ErrorActionPreference='Stop'
$fx = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $fx 'csc.exe'
if ($Volumes) { $Volumes = (Resolve-Path -LiteralPath $Volumes).Path }
if ($PreviousLauncher) { $PreviousLauncher = (Resolve-Path -LiteralPath $PreviousLauncher).Path }
if ($TestFolder) { $TestFolder = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($TestFolder) }
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $app = Get-Item -LiteralPath 'bin\Mimi-mods.exe'
    $appHash = (Get-FileHash -LiteralPath $app.FullName -Algorithm SHA256).Hash
    $list = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'pack-manifest.txt')).Trim()
    $manifest = $list + [char]10 + "app Mimi-mods.exe $($app.Length) $appHash" + [char]10
    [IO.File]::WriteAllText((Join-Path $app.Directory.FullName 'release.txt'),$manifest,[Text.Encoding]::ASCII)
    # Embed only known release hashes, including the earlier offline build of this revision. Custom and newer builds stay untouched.
    $older = foreach ($entry in (Get-Content -LiteralPath 'installer\known-launchers.txt' -Encoding ASCII)) {
        if ($entry -cnotmatch '^(\d+\.\d+\.\d+\.\d+) ([1-9]\d*) ([0-9A-F]{64})$') {
            throw 'Invalid known launcher record'
        }
        if ([version]$Matches[1] -le [version]$app.VersionInfo.FileVersion -and $Matches[3] -cne $appHash) { $entry }
    }
    [IO.File]::WriteAllText((Join-Path $app.Directory.FullName 'older.txt'),($older -join [char]10),[Text.Encoding]::ASCII)
    $common = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/utf8output',
        '/r:System.Core.dll','/resource:bin\release.txt,Mimi.Parts',
        '/resource:bin\older.txt,Mimi.KnownLaunchers','installer\Downloader.cs','installer\InstallLocation.cs','src\Removal\Installation.cs')
    $ui = @("/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll",
        "/r:$fx\WPF\PresentationFramework.dll",'/r:System.Xaml.dll','/r:System.Windows.Forms.dll',
        '/r:System.Drawing.dll','/win32icon:resources\MMSJDY.ico',
        '/resource:resources\MMSJDY.ico,Logo.ico','/resource:LICENSE,License',
        '/resource:resources\backrooms-strip.jpg,LevelZero',
        '/resource:site\assets\backrooms.png,Backrooms','/resource:site\assets\left4dead2.png,Left4Dead',
        '/resource:THIRD_PARTY\UiverseGalaxy.txt,GalaxyNotice',
        '/resource:THIRD_PARTY\ViGEmBus.txt,BusNotice',
        '/resource:THIRD_PARTY\DawnUI.md,DawnNotice','/resource:installer\Window.xaml,Window',
        '/win32manifest:installer\setup.manifest',
        '/resource:installer\Strings.txt,Setup.Strings',
        'installer\Setup.cs','installer\UserGuide.cs','src\InterfacePreferences.cs')
    $null=New-Item -ItemType Directory -Path .cache -Force
    & $compiler /target:winexe /main:Setup /out:.cache\SetupEngine.exe @common @ui
    if ($LASTEXITCODE) {throw 'Setup build failed'}
    & .\installer\runtime\Build.ps1 -Zig $Zig -Test:$Test
    Write-Host "Built Mimi-mods-Setup.exe for $appHash"
    if ($GuideTest) {
        & $compiler /target:exe /main:GuideTests /out:bin\GuideTests.exe @common @ui installer\GuideTests.cs
        if ($LASTEXITCODE) {throw 'Installer guide tests build failed'}
        & .\bin\GuideTests.exe "$Screenshots"
        if ($LASTEXITCODE) {throw 'Installer guide tests failed'}
    }
    if ($Test) {
        & $compiler /target:exe /main:UpdateTests /out:bin\UpdateTests.exe /r:System.Runtime.Serialization.dll @common src\AssemblyInfo.cs src\ReleaseUpdate.cs tests\UpdateTests.cs
        if ($LASTEXITCODE) {throw 'Update tests build failed'}
        & .\bin\UpdateTests.exe
        if ($LASTEXITCODE) {throw 'Update tests failed'}
        & $compiler /target:exe /define:INSTALLER_TESTS /main:DownloadTests /out:bin\DownloadTests.exe @common installer\DownloadTests.cs
        if ($LASTEXITCODE) {throw 'Installer tests build failed'}
        & .\bin\DownloadTests.exe "$Volumes" "$TestFolder" "$PreviousLauncher"
        if ($LASTEXITCODE) {throw 'Installer tests failed'}
    }
} finally { Pop-Location }
