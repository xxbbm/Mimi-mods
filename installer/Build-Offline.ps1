[CmdletBinding()]
param([Parameter(Mandatory)][string]$Volumes)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$volumes=(Resolve-Path -LiteralPath $Volumes).Path
$version='4.11.2.10'
$repo=Split-Path -Parent $PSScriptRoot
$bin=Join-Path $repo 'bin'
$utf8=[Text.UTF8Encoding]::new($true)
$launcher=Get-Item -LiteralPath (Join-Path $bin 'Mimi-mods.exe')
$report=Get-Item -LiteralPath (Join-Path $bin 'MultiplayerReport.exe')
if($launcher.VersionInfo.FileVersion -ne $version -or $report.VersionInfo.FileVersion -ne $version){
    throw 'Build the matching launcher and multiplayer report tool first.'
}
$parts=@(Get-Content (Join-Path $PSScriptRoot 'pack-manifest.txt') -Encoding ASCII | Where-Object { $_.StartsWith('backrooms ') })
if ($parts.Count -ne 4) { throw 'Expected four Backrooms volumes.' }
$inputs=foreach ($line in $parts){
    $fields=$line.Split(' ')
    $item=Get-Item -LiteralPath (Join-Path $volumes $fields[1])
    if($item.Length -ne [long]$fields[2] -or (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash -cne $fields[3]){
        throw "Damaged data in $($item.Name)"
    }
    $item
}
$notices=foreach ($file in 'LICENSE','LICENSES\Core-MIT.txt','THIRD_PARTY\DawnUI.md','THIRD_PARTY\UiverseGalaxy.txt','THIRD_PARTY\ViGEm.NET.txt','THIRD_PARTY\ViGEmBus.txt','THIRD_PARTY\WebView2-LICENSE.txt','THIRD_PARTY\WebView2-NOTICE.txt'){
    "=== $file ==="+[Environment]::NewLine+[Environment]::NewLine+[IO.File]::ReadAllText((Join-Path $repo $file)).TrimEnd()
}
$notice=$notices -join ([Environment]::NewLine * 2)
function Write-ZipText($archive, [string]$name, [string]$content) {
    $writer=[IO.StreamWriter]::new($archive.CreateEntry($name).Open(),$utf8)
    try { $writer.WriteLine(($content.TrimEnd() -replace '\r?\n', [Environment]::NewLine)) } finally { $writer.Dispose() }
}
function Write-ZipBinary($archive,[string]$name,[string]$source) {
    $null=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$source,$name,[IO.Compression.CompressionLevel]::Optimal)
}
foreach($kind in 'Offline','Patch','Report-Only'){
    $isReport=$kind -eq 'Report-Only'
    $prefix=if($isReport){''}else{'Mimi-mods/'}
    $suffix=if($isReport){$kind}else{"Backrooms-$kind"}
    $target=Join-Path $bin "Mimi-mods-$version-$suffix.zip"
    $tmp="$target.$([guid]::NewGuid().ToString('N')).tmp"
    try{
        $zip=[IO.Compression.ZipFile]::Open($tmp,[IO.Compression.ZipArchiveMode]::Create,[Text.Encoding]::UTF8)
        try{
            if ($kind -eq 'Offline') {
                $out=$zip.CreateEntry($prefix+'Mimi-4.11-backrooms.pack',[IO.Compression.CompressionLevel]::Optimal).Open()
                try{
                    foreach($file in $inputs){
                        $reader=$file.OpenRead()
                        try { $reader.CopyTo($out) } finally { $reader.Dispose() }
                    }
                }finally{ $out.Dispose() }
            }
            if (!$isReport) { Write-ZipBinary $zip ($prefix+'Mimi-mods.exe') $launcher.FullName }
            $text=[IO.File]::ReadAllText((Join-Path $PSScriptRoot "offline\$kind.txt"))
            Write-ZipText $zip ($prefix+'使用说明.txt') $text
            Write-ZipText $zip ($prefix+'许可与署名.txt') $notice
            $tools=if($isReport){''}else{$prefix+'联机排查/'}
            Write-ZipBinary $zip ($tools+'生成联机摘要.exe') $report.FullName
        } finally { $zip.Dispose() }
        # Only these three ancillary files can be removed from an extracted copy.
        if (!$isReport) {
            $reader=[IO.Compression.ZipFile]::OpenRead($tmp)
            $hasher=[Security.Cryptography.SHA256]::Create()
            try {
                $records=foreach($relative in '使用说明.txt','许可与署名.txt','联机排查/生成联机摘要.exe'){
                    $stream=$reader.GetEntry($prefix+$relative).Open()
                    try { [BitConverter]::ToString($hasher.ComputeHash($stream)).Replace('-','') }
                    finally { $stream.Dispose() }
                }
            }finally{$reader.Dispose();$hasher.Dispose()}
            $zip=[IO.Compression.ZipFile]::Open($tmp,[IO.Compression.ZipArchiveMode]::Update,[Text.Encoding]::UTF8)
            try { Write-ZipText $zip ($prefix+'.mimi-package') ("Mimi.Offline/1"+[char]10+($records -join [char]10)) }
            finally { $zip.Dispose() }
        }
        Move-Item -LiteralPath $tmp -Destination $target -Force
        Write-Host "Built $target"
    } finally { if (Test-Path -LiteralPath $tmp) {Remove-Item -LiteralPath $tmp -Force} }
}
