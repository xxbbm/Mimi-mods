[CmdletBinding()]
param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $null=New-Item -Path .\bin -ItemType Directory -Force
    $compiler="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    $flags=@('/nologo','/codepage:65001','/optimize+','/platform:x64','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll','/r:System.Windows.Forms.dll','/resource:resources\backrooms.tsv,Plan')
    $sources=@('support\MultiplayerReport.cs','support\RecentCrashes.cs','src\AssemblyInfo.cs','src\Backrooms\GamePath.cs','src\Backrooms\Manager.cs','src\Backrooms\Package.cs','src\Backrooms\PackWindow.cs','src\Removal\OwnedFiles.cs')
    & $compiler @flags '/target:winexe' '/out:bin\MultiplayerReport.exe' '/win32icon:resources\MMSJDY.ico' @sources
    if ($LASTEXITCODE) {throw 'Could not build local report'}
    if($Test){
        & $compiler @flags '/target:exe' '/main:ReportTests' '/out:bin\ReportTests.exe' 'tests\ReportTests.cs' @sources
        if ($LASTEXITCODE) {throw 'Could not build report fixtures'}
        & '.\bin\ReportTests.exe'
        if ($LASTEXITCODE) {throw 'Report fixtures failed'}
    }
} finally {Pop-Location}
