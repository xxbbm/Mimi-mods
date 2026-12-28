[CmdletBinding()]
param(
    [switch]$Test,
    [string]$Volumes,
    [string]$TestFolder
)
$ErrorActionPreference='Stop'
$fx = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $fx 'csc.exe'
if ($Volumes) { $Volumes = (Resolve-Path -LiteralPath $Volumes).Path }
if ($TestFolder) { $TestFolder = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($TestFolder) }
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $app = Get-Item -LiteralPath 'bin\Mimi-mods.exe'
    $appHash = (Get-FileHash -LiteralPath $app.FullName -Algorithm SHA256).Hash
    $list = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'pack-manifest.txt')).Trim()
    $manifest = $list + [char]10 + "app Mimi-mods.exe $($app.Length) $appHash" + [char]10
    [IO.File]::WriteAllText((Join-Path $app.Directory.FullName 'release.txt'),$manifest,[Text.Encoding]::ASCII)
    $common = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/utf8output',
        '/r:System.Core.dll','/resource:bin\release.txt,Mimi.Parts','installer\Downloader.cs','installer\InstallLocation.cs')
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
        'installer\Setup.cs')
    & $compiler /target:winexe /main:Setup /out:bin\Mimi-mods-Setup.exe @common @ui
    if ($LASTEXITCODE) {throw 'Setup build failed'}
    Write-Host "Built Mimi-mods-Setup.exe for $appHash"
    if ($Test) {
        & $compiler /target:exe /define:INSTALLER_TESTS /main:DownloadTests /out:bin\DownloadTests.exe @common installer\DownloadTests.cs
        if ($LASTEXITCODE) {throw 'Installer tests build failed'}
        & .\bin\DownloadTests.exe "$Volumes" "$TestFolder"
        if ($LASTEXITCODE) {throw 'Installer tests failed'}
    }
} finally { Pop-Location }
