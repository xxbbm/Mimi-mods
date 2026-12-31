[CmdletBinding()]
param(
    [switch]$Test,
    [switch]$DesktopTest,
    [string]$Screenshots,
    [string]$DriverInstaller,
    [switch]$WithoutDriver,
    [string]$ClientPackage,
    [string]$MenuPackage,
    [string]$WebViewPackage
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$fx = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $fx 'csc.exe'
if (!(Test-Path $compiler) -or !(Test-Path "$fx\netstandard.dll")) {
    throw 'Use Windows x64 with .NET Framework 4.8.'
}

function Verify-File([string]$File, [string]$Expected) {
    if ((Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash -ne $Expected) {
        throw "Unexpected SHA256 for $File"
    }
}

function Invoke-Compiler([string[]]$Options) {
    & $compiler @references @Options
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
}

if ($DriverInstaller) { $DriverInstaller = (Resolve-Path -LiteralPath $DriverInstaller).Path }
if ($WebViewPackage) { $WebViewPackage = (Resolve-Path -LiteralPath $WebViewPackage).Path }
if ($MenuPackage) { $MenuPackage = (Resolve-Path -LiteralPath $MenuPackage).Path }
if ($ClientPackage) { $ClientPackage = (Resolve-Path -LiteralPath $ClientPackage).Path }
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Path '.cache','bin' -Force | Out-Null
    # Art already vetted for this release. Embed its ZIP directly, so no game
    # data or previous launcher install is needed on a developer's machine.
    $menuHash = '0775F43D9F36563CD024C5B1934C2C7BBDBF7979E899DAD589BA253A29F26372'
    if (!$MenuPackage) {
        $menuName = 'Mimi-menu-art-4.11.2.10.zip'
        $MenuPackage = Join-Path $PSScriptRoot ".cache\$menuName"
        if (!(Test-Path -LiteralPath $MenuPackage)) {
            $url = "https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.10/$menuName"
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
            Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile "$MenuPackage.tmp" -TimeoutSec 900
            Verify-File "$MenuPackage.tmp" $menuHash
            Move-Item -LiteralPath "$MenuPackage.tmp" -Destination $MenuPackage -Force
        }
    }
    Verify-File $MenuPackage $menuHash
    Verify-File 'resources\backrooms.tsv' '8255586370E61528368BCF758B12B1D35F8927F4AAB602BEB4DCFCBB5495F5E3'
    if (!$ClientPackage) {
        $ClientPackage = Join-Path $PSScriptRoot '.cache\client.zip'
        if (!(Test-Path -LiteralPath $ClientPackage)) {
            $url = 'https://api.nuget.org/v3-flatcontainer/nefarius.vigem.client/1.21.256/nefarius.vigem.client.1.21.256.nupkg'
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
            Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile "$ClientPackage.tmp" -TimeoutSec 90
            Verify-File "$ClientPackage.tmp" 'FF460031B33E0882CD1166FE2D072D0FE97578480C61ED85DCCFA6C930FDB55E'
            Move-Item -LiteralPath "$ClientPackage.tmp" -Destination $ClientPackage -Force
        }
    }
    Verify-File $ClientPackage 'FF460031B33E0882CD1166FE2D072D0FE97578480C61ED85DCCFA6C930FDB55E'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $lib = Join-Path $PSScriptRoot '.cache\Nefarius.ViGEm.Client.dll'
    $archive = [System.IO.Compression.ZipFile]::OpenRead($ClientPackage)
    try {
        $entry = $archive.GetEntry('lib/netstandard2.0/Nefarius.ViGEm.Client.dll')
        [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$lib,$true)
    } finally { $archive.Dispose() }
    Verify-File $lib '4458301000B732D115521E99F9936F4EDB70D6CEB3036EF158715E0E6B8902E0'

    # The desktop renderer uses the installed Evergreen runtime. Embed the fixed, verified SDK
    # files so no loose application DLLs are required by the download or portable builds.
    $webVersion = '1.0.3405.78'
    $webHash = 'D035807B2AABA871E8C014759626F566E96934E6CE6F0587056EE81D5228C373'
    if (!$WebViewPackage) {
        $WebViewPackage = Join-Path $PSScriptRoot ".cache\webview2-$webVersion.zip"
        if (!(Test-Path -LiteralPath $WebViewPackage)) {
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
            $url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$webVersion/microsoft.web.webview2.$webVersion.nupkg"
            Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile "$WebViewPackage.tmp" -TimeoutSec 120
            Verify-File "$WebViewPackage.tmp" $webHash
            Move-Item -LiteralPath "$WebViewPackage.tmp" -Destination $WebViewPackage -Force
        }
    }
    Verify-File $WebViewPackage $webHash
    $archive = [System.IO.Compression.ZipFile]::OpenRead($WebViewPackage)
    try {
        foreach ($name in 'lib/net462/Microsoft.Web.WebView2.Core.dll','lib/net462/Microsoft.Web.WebView2.Wpf.dll','runtimes/win-x64/native/WebView2Loader.dll') {
            $target = Join-Path $PSScriptRoot ('.cache\' + [IO.Path]::GetFileName($name))
            [System.IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry($name),$target,$true)
        }
    } finally { $archive.Dispose() }
    & .\ui\Build-Interface.ps1 -Target desktop
    & .\resources\Build-Travel.ps1

    $references = @(
        '/r:System.Web.Extensions.dll','/r:System.Net.Http.dll','/r:System.Runtime.Serialization.dll',
        '/r:.cache\Microsoft.Web.WebView2.Core.dll','/r:.cache\Microsoft.Web.WebView2.Wpf.dll',
        '/nologo','/optimize+','/platform:x64','/codepage:65001','/utf8output',
        "/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll",
        "/r:$fx\WPF\PresentationFramework.dll",'/r:System.Xaml.dll','/r:System.Core.dll',
        '/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.IO.Compression.dll',
        '/r:System.IO.Compression.FileSystem.dll',"/r:$fx\netstandard.dll","/r:$lib"
    )
    $restart = 'Binaries/Win64/ue4ss/Mods/MMSRestart'
    [IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '.cache\enabled.txt'),[byte[]]@())
    $resources = @(
        '/resource:.cache\desktop.html,Mimi.Window',
        '/resource:src\Removal\Finish.ps1,Mimi.Finish',
        '/resource:.cache\Microsoft.Web.WebView2.Core.dll,Web.Core',
        '/resource:.cache\Microsoft.Web.WebView2.Wpf.dll,Web.Wpf',
        '/resource:.cache\WebView2Loader.dll,Web.Loader',
        '/define:LAUNCHER','/resource:installer\pack-manifest.txt,Mimi.Parts','installer\Downloader.cs',
        "/resource:$lib,Pad.Client", '/resource:THIRD_PARTY\ViGEm.NET.txt,Pad.License',
        '/resource:resources\backrooms.tsv,Plan', '/resource:resources\keys.ini,Keys48',
        '/resource:resources\styles.xaml,Styles', '/resource:resources\MMSJDY.ico,MMSJDY.AppIcon',
        '/resource:resources\l4d2.txt,L4D2.Hashes', '/resource:resources\starry.txt,Starry.Hashes',
        '/resource:resources\workshop.txt,Mods.Index',
        "/resource:.cache\travel\MMSRestart.lua,$restart/Scripts/main.lua",
        "/resource:.cache\enabled.txt,$restart/enabled.txt",
        '/resource:resources\MMSJDY-Night.ico,Night.ico',
        '/resource:resources\level-zero.jpg,LevelZero',
        '/resource:THIRD_PARTY\DawnUI.md,MMSJDY.DawnLicense',
        '/resource:THIRD_PARTY\UiverseGalaxy.txt,Mimi.Galaxy',
        '/resource:LICENSE,Mimi.License', '/resource:LICENSES\Core-MIT.txt,Mimi.MIT',
        '/resource:resources\overlays\Backrooms.ico,backrooms.ico',
        '/resource:resources\overlays\left4dead2.ico,left4dead2.ico',
        "/resource:$MenuPackage,Mimi.MenuArt",
        '/resource:.cache\travel\mods.txt,Binaries/Win64/ue4ss/Mods/mods.txt',
        '/resource:.cache\travel\mods.json,Binaries/Win64/ue4ss/Mods/mods.json',
        '/resource:.cache\travel\ETBGuide.lua,Binaries/Win64/ue4ss/Mods/ETBGuide/Scripts/main.lua',
        '/resource:.cache\travel\GaiaRifle.lua,Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/main.lua',
        '/resource:.cache\travel\MMSMusic.lua,Binaries/Win64/ue4ss/Mods/B通压了/Scripts/main.lua',
        '/resource:.cache\travel\QuietChat.lua,Binaries/Win64/ue4ss/Mods/QuietChat/Scripts/main.lua',
        '/resource:.cache\travel\FogNotice.lua,Binaries/Win64/ue4ss/Mods/FogNotice/Scripts/main.lua',
        '/resource:.cache\travel\MMSHost.lua,Binaries/Win64/ue4ss/Mods/MMSHost/Scripts/main.lua',
        '/resource:.cache\enabled.txt,Binaries/Win64/ue4ss/Mods/MMSHost/enabled.txt'
    )
    if (!$WithoutDriver -and !$DriverInstaller) {
        $DriverInstaller = Join-Path $PSScriptRoot '.cache\ViGEmBus_1.22.0_x64_x86_arm64.exe'
        if (!(Test-Path -LiteralPath $DriverInstaller)) {
            $url='https://github.com/nefarius/ViGEmBus/releases/download/v1.22.0/ViGEmBus_1.22.0_x64_x86_arm64.exe'
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
            Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile "$DriverInstaller.tmp" -TimeoutSec 120
            Verify-File "$DriverInstaller.tmp" '89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A'
            Move-Item -LiteralPath "$DriverInstaller.tmp" -Destination $DriverInstaller -Force
        }
    }
    if ($DriverInstaller -and !$WithoutDriver) {
        Verify-File $DriverInstaller '89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A'
        $resources += "/resource:$DriverInstaller,Pad.ViGEmBus"
        $resources += '/resource:THIRD_PARTY\ViGEmBus.txt,Pad.BusLicense'
    }
    $sources = @(Get-ChildItem -Path src -Filter '*.cs' -File -Recurse | Sort-Object FullName | ForEach-Object { $_.FullName })
    $sources += 'support\MultiplayerReport.cs','support\RecentCrashes.cs'
    Invoke-Compiler (@('/target:winexe','/main:Program','/out:bin\Mimi-mods.exe','/win32icon:resources\MMSJDY.ico') + $resources + $sources)
    Write-Host "Built $PSScriptRoot\bin\Mimi-mods.exe"
    if ($DesktopTest) {
        Invoke-Compiler (@('/target:exe','/main:DesktopTests','/out:bin\DesktopTests.exe','tests\DesktopTests.cs') + $resources + $sources)
        & .\bin\DesktopTests.exe "$Screenshots"
        if ($LASTEXITCODE -ne 0) { throw 'Desktop tests failed.' }
    }
    if ($Test) {
        $mapping = @($sources | Where-Object { $_ -like '*\Mapping\*' })
        foreach ($suite in 'Hold','Model','Runner','Integration','Serial','Launcher','Removal') {
            $name = $suite + 'Tests'
            $opts = @('/target:exe',"/out:bin\$name.exe","tests\$name.cs")
            if ($suite -eq 'Launcher' -or $suite -eq 'Removal') {
                if ($suite -eq 'Removal') { $opts += '/define:REMOVAL_TESTS' }
                Invoke-Compiler ($opts + "/main:$name" + $resources + $sources)
            } else {
                Invoke-Compiler ($opts + "/main:PadMapping.$name" + ('/define:' + $suite.ToUpperInvariant() + '_TESTS') + $mapping)
            }
            & ".\bin\$name.exe"
            if ($LASTEXITCODE -ne 0) { throw "$name failed." }
        }
        & .\tests\RemovalJunctions.ps1
    }
} finally { Pop-Location }
