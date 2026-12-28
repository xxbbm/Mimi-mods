[CmdletBinding()]
param(
    [switch]$Test,
    [string]$DriverInstaller,
    [string]$ClientPackage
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
if ($ClientPackage) { $ClientPackage = (Resolve-Path -LiteralPath $ClientPackage).Path }
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Path '.cache','bin' -Force | Out-Null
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

    $references = @(
        '/nologo','/optimize+','/platform:x64','/codepage:65001','/utf8output',
        "/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll",
        "/r:$fx\WPF\PresentationFramework.dll",'/r:System.Xaml.dll','/r:System.Core.dll',
        '/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.IO.Compression.dll',
        '/r:System.IO.Compression.FileSystem.dll',"/r:$fx\netstandard.dll","/r:$lib"
    )
    $restart = 'Binaries/Win64/ue4ss/Mods/MMSRestart'
    [IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '.cache\enabled.txt'),[byte[]]@())
    $resources = @(
        '/define:LAUNCHER','/resource:installer\pack-manifest.txt,Mimi.Parts','installer\Downloader.cs',
        "/resource:$lib,Pad.Client", '/resource:THIRD_PARTY\ViGEm.NET.txt,Pad.License',
        '/resource:resources\backrooms.tsv,Plan', '/resource:resources\keys.ini,Keys48',
        '/resource:resources\styles.xaml,Styles', '/resource:resources\MMSJDY.ico,MMSJDY.AppIcon',
        '/resource:resources\l4d2.txt,L4D2.Hashes', '/resource:resources\starry.txt,Starry.Hashes',
        '/resource:resources\workshop.txt,Mods.Index',
        "/resource:resources\MMSRestart.lua,$restart/Scripts/main.lua",
        "/resource:.cache\enabled.txt,$restart/enabled.txt",
        '/resource:resources\MMSJDY-Night.ico,Night.ico',
        '/resource:THIRD_PARTY\DawnUI.md,MMSJDY.DawnLicense',
        '/resource:LICENSE,Mimi.License', '/resource:LICENSES\Core-MIT.txt,Mimi.MIT',
        '/resource:resources\overlays\Backrooms.ico,backrooms.ico',
        '/resource:resources\overlays\left4dead2.ico,left4dead2.ico',
        '/resource:resources\overlays\put.png,Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/put.png',
        '/resource:resources\overlays\put2.png,Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/put2.png',
        '/resource:resources\overlays\take.png,Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/take.png',
        '/resource:resources\overlays\ETBGuide.lua,Binaries/Win64/ue4ss/Mods/ETBGuide/Scripts/main.lua',
        '/resource:resources\overlays\GaiaRifle.lua,Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/main.lua',
        '/resource:resources\overlays\confirm.png,Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/confirm.png',
        '/resource:resources\overlays\MMSHost.lua,Binaries/Win64/ue4ss/Mods/MMSHost/Scripts/main.lua',
        '/resource:.cache\enabled.txt,Binaries/Win64/ue4ss/Mods/MMSHost/enabled.txt'
    )
    if ($DriverInstaller) {
        Verify-File $DriverInstaller '89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A'
        $resources += "/resource:$DriverInstaller,Pad.ViGEmBus"
    }
    $sources = @(Get-ChildItem -Path src -Filter '*.cs' -File -Recurse | Sort-Object FullName | ForEach-Object { $_.FullName })
    Invoke-Compiler (@('/target:winexe','/main:Program','/out:bin\Mimi-mods.exe','/win32icon:resources\MMSJDY.ico') + $resources + $sources)
    Write-Host "Built $PSScriptRoot\bin\Mimi-mods.exe"
    if ($Test) {
        $mapping = @($sources | Where-Object { $_ -like '*\Mapping\*' })
        foreach ($suite in 'Hold','Model','Runner','Integration','Serial','Launcher') {
            $name = $suite + 'Tests'
            $opts = @('/target:exe',"/out:bin\$name.exe","tests\$name.cs")
            if ($suite -eq 'Launcher') {
                Invoke-Compiler ($opts + '/main:LauncherTests' + $resources + $sources)
            } else {
                Invoke-Compiler ($opts + "/main:PadMapping.$name" + ('/define:' + $suite.ToUpperInvariant() + '_TESTS') + $mapping)
            }
            & ".\bin\$name.exe"
            if ($LASTEXITCODE -ne 0) { throw "$name failed." }
        }
    }
} finally { Pop-Location }
