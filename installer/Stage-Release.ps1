[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $setup=Get-Item -LiteralPath bin\Mimi-mods-Setup.exe
    $app=Get-Item -LiteralPath bin\Mimi-mods.exe
    $list=Get-Content -LiteralPath bin\release.txt -Encoding ASCII
    $appDigest=(Get-FileHash -LiteralPath $app.FullName -Algorithm SHA256).Hash
    if (($list[-1] -cne "app Mimi-mods.exe $($app.Length) $appDigest") -or ($app.LastWriteTimeUtc -gt $setup.LastWriteTimeUtc)) {
        throw 'Launcher changed. Build the matching setup again.'
    }
    $sums=@("$((Get-FileHash -LiteralPath $setup.FullName -Algorithm SHA256).Hash)  Mimi-mods-Setup.exe")
    foreach ($line in $list) {
        $fields=$line.Split(' ')
        $sums+="$($fields[3])  $($fields[1])"
    }
    $hashes=Join-Path $app.Directory.FullName 'SHA256SUMS.txt'
    [IO.File]::WriteAllText($hashes,($sums -join [char]10)+[char]10,[Text.Encoding]::ASCII)
    $web=Join-Path (Get-Location).Path '.cache\www'
    New-Item -ItemType Directory -Path (Join-Path $web 'assets') -Force | Out-Null
    foreach($file in 'index.html','style.css','site.js','vercel.json'){
        Copy-Item -LiteralPath (Join-Path 'site' $file) -Destination $web -Force
    }
    & .\ui\Build-Interface.ps1 -Target browser
    Copy-Item -LiteralPath '.cache\browser.html' -Destination (Join-Path $web 'play.html') -Force
    foreach($file in 'MMSJDY','launcher','nav1','nav2','nav3','macro','mapping','caps','pad','installer','both','success'){
        Copy-Item -LiteralPath "site\assets\$file.png" -Destination (Join-Path $web 'assets') -Force
    }
    Copy-Item -LiteralPath $setup.FullName,$app.FullName,$hashes -Destination $web -Force
    $notices=foreach($file in 'LICENSE','LICENSES\Core-MIT.txt','THIRD_PARTY\DawnUI.md','THIRD_PARTY\UiverseGalaxy.txt','THIRD_PARTY\ViGEm.NET.txt','THIRD_PARTY\WebView2-LICENSE.txt','THIRD_PARTY\WebView2-NOTICE.txt','THIRD_PARTY\ViGEmBus.txt'){
        [IO.File]::ReadAllText((Resolve-Path -LiteralPath $file).Path)
    }
    [IO.File]::WriteAllText((Join-Path $web 'notices.txt'),($notices -join ([Environment]::NewLine * 2)),[Text.UTF8Encoding]::new($false))
    Write-Host "Staged site at $web"
} finally {Pop-Location}
