# Test actual NTFS junctions without touching the system Steam installation.
$ErrorActionPreference='Stop'
$base=Join-Path ([IO.Path]::GetTempPath()) ('MimiRemoval-'+[Guid]::NewGuid().ToString('N'))
$null=New-Item -ItemType Directory -Path $base
$steam=Join-Path $base 'Library\steamapps\common'
$links=[ordered]@{
    'Steam'='Library'
    'Library\steamapps\common\Left 4 Dead 2'='Real Left'
    'Library\steamapps\common\EscapeTheBackrooms'='Real Back'
    'Invalid\.mmsjdy-l4mods'='Unrelated'
    'Invalid Back\.mmsjdy-mods-backups'='Unrelated'
    'Invalid Marker\bin'='Unrelated'
}
$null=[IO.Directory]::CreateDirectory($steam)
try {
    foreach($pair in $links.GetEnumerator()) {
        $path=Join-Path $base $pair.Key
        $target=Join-Path $base $pair.Value
        $null=[IO.Directory]::CreateDirectory((Split-Path -Parent $path))
        $null=[IO.Directory]::CreateDirectory($target)
        $null=New-Item -ItemType Junction -Path $path -Target $target
    }
    & (Join-Path $PSScriptRoot '..\bin\RemovalTests.exe') --junctions $base
    if($LASTEXITCODE){throw 'Steam junction regression tests failed.'}
} finally {
    foreach($name in $links.Keys) {
        $link=Get-Item -LiteralPath (Join-Path $base $name) -Force -ErrorAction SilentlyContinue
        if($link -and $link.LinkType -eq 'Junction'){$link.Delete($false)}
    }
}
