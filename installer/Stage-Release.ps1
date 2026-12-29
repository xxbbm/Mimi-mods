[CmdletBinding()]
param([string]$PreviousLauncher,[string]$PreviousUpdate,[string]$Previous4121,[string]$Previous4122,[string]$Previous4123,[string]$Previous4124,[string]$Previous4125)
$ErrorActionPreference='Stop'
if ($Previous4125) {
    $Previous4125=(Resolve-Path -LiteralPath $Previous4125).Path
    if ((Get-FileHash -LiteralPath $Previous4125 -Algorithm SHA256).Hash -cne '0A882CF32739EC0B530917CF19BE21B5F4F8D40706797F344C57C388C32F3C89') {
        throw 'Expected the released Mimi-mods 4.11.2.5 executable.'
    }
}
if ($Previous4124) {
    $Previous4124=(Resolve-Path -LiteralPath $Previous4124).Path
    if ((Get-FileHash -LiteralPath $Previous4124 -Algorithm SHA256).Hash -cne 'A06D012E2ABDF5F1E20C6CF9A490E27F067868FA126B7C525F499B633EEE0959') {
        throw 'Expected the released Mimi-mods 4.11.2.4 executable.'
    }
}
if ($Previous4123) {
    $Previous4123=(Resolve-Path -LiteralPath $Previous4123).Path
    if ((Get-FileHash -LiteralPath $Previous4123 -Algorithm SHA256).Hash -cne 'D19FC13F6705A3021D7EFAA3F7FA496584FF513DB4FBFB159116FC693F0EE624') {
        throw 'Expected the released Mimi-mods 4.11.2.3 executable.'
    }
}
if ($Previous4122) {
    $Previous4122=(Resolve-Path -LiteralPath $Previous4122).Path
    if ((Get-FileHash -LiteralPath $Previous4122 -Algorithm SHA256).Hash -cne '615D970DCD14C3D2CD5B6448549957B6A53539F9B9FE09A7BC52DF54E088E0A3') {
        throw 'Expected the released Mimi-mods 4.11.2.2 executable.'
    }
}
if ($Previous4121) {
    $Previous4121=(Resolve-Path -LiteralPath $Previous4121).Path
    if ((Get-FileHash -LiteralPath $Previous4121 -Algorithm SHA256).Hash -cne '7BE9A4FB73E7653A04D350E3D04A1AE86BA0B2D726044DD88162C761BC838CAC') {
        throw 'Expected the released Mimi-mods 4.11.2.1 executable.'
    }
}
if ($PreviousUpdate) {
    $PreviousUpdate=(Resolve-Path -LiteralPath $PreviousUpdate).Path
    if ((Get-FileHash -LiteralPath $PreviousUpdate -Algorithm SHA256).Hash -cne '2F595310FCDC5A052CAE0AF909DABE9121AF4A3849363577CD051C0C0C72DA67') {
        throw 'Expected the original Mimi-mods 4.11.1 executable.'
    }
}
if ($PreviousLauncher) {
    $PreviousLauncher=(Resolve-Path -LiteralPath $PreviousLauncher).Path
    if ((Get-FileHash $PreviousLauncher -Algorithm SHA256).Hash -cne 'EDC51E4CF709F06708D9718F82BBF69E1167DB9470E3D33C59A2EC0561E86835') {
        throw 'Expected the original Mimi-mods 4.11 executable.'
    }
}
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $setup=Get-Item -LiteralPath bin\Mimi-mods-Setup.exe
    $app=Get-Item -LiteralPath bin\Mimi-mods.exe
    $version='4.11.2.6'
    if ($setup.VersionInfo.FileVersion -ne $version -or $app.VersionInfo.FileVersion -ne $version) {
        throw 'Unexpected product version.'
    }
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
    $zips=foreach($kind in 'Backrooms-Offline','Backrooms-Patch','Report-Only'){
        $zip=Get-Item -LiteralPath "bin\Mimi-mods-$version-$kind.zip"
        if ($zip.LastWriteTimeUtc -lt $app.LastWriteTimeUtc) { throw 'Run Build-Offline.ps1 again.' }
        $sums+="$((Get-FileHash -LiteralPath $zip.FullName -Algorithm SHA256).Hash)  $($zip.Name)"
        $zip
    }
    $hashes=Join-Path $app.Directory.FullName 'SHA256SUMS.txt'
    [IO.File]::WriteAllText($hashes,($sums -join [char]10)+[char]10,[Text.Encoding]::ASCII)
    $web=Join-Path (Get-Location).Path ".cache\www-$version"
    New-Item -ItemType Directory -Path (Join-Path $web 'assets') -Force | Out-Null
    foreach($file in 'index.html','style.css','site.js','offline.mjs','vercel.json'){
        Copy-Item -LiteralPath (Join-Path 'site' $file) -Destination $web -Force
    }
    $api=New-Item -ItemType Directory -Path (Join-Path $web 'api') -Force
    Copy-Item -LiteralPath 'site\api\latest.mjs','site\api\delivery.mjs' -Destination $api.FullName -Force
    # The installer only accepts release metadata from GitHub or our two HTTPS hosts.
    # A static snapshot is useful if both live version checks are temporarily unavailable.
    $snapshot=[ordered]@{tag_name="v$version";draft=$false;prerelease=$false;assets=@(
        [ordered]@{name=$setup.Name;state='uploaded';size=$setup.Length;digest='sha256:' + $sums[0].Substring(0,64).ToLowerInvariant()}
    )} | ConvertTo-Json -Depth 5 -Compress
    [IO.File]::WriteAllText((Join-Path $web 'update.json'),$snapshot,[Text.UTF8Encoding]::new($false))
    & .\ui\Build-Interface.ps1 -Target browser
    Copy-Item -LiteralPath '.cache\browser.html' -Destination (Join-Path $web 'play.html') -Force
    foreach($file in 'MMSJDY','launcher','nav1','nav2','nav3','macro','mapping','caps','pad','installer','both','success'){
        Copy-Item -LiteralPath "site\assets\$file.png" -Destination (Join-Path $web 'assets') -Force
    }
    Copy-Item -LiteralPath $setup.FullName,$hashes -Destination $web -Force
    # Large offline downloads are handed off to the configured release host.
    Copy-Item -LiteralPath $zips[1].FullName,$zips[2].FullName -Destination $web -Force
    # The browser uses only a small same-origin index. No ZIP or mirror response is
    # trusted as its own source of checksums. Write each verified 4 MiB block once.
    $block=4MB
    $buffer=New-Object byte[] $block
    $hasher=[Security.Cryptography.SHA256]::Create()
    $inputStream=$zips[0].OpenRead()
    try {
        $hashList=@(while ($inputStream.Position -lt $inputStream.Length) {
            $length=[int][math]::Min([long]$block, $inputStream.Length-$inputStream.Position)
            $got=0
            while ($got -lt $length) {
                $n=$inputStream.Read($buffer,$got,$length-$got)
                if (!$n) {throw 'Unexpected end of ZIP file.'}
                $got+=$n
            }
            [BitConverter]::ToString($hasher.ComputeHash($buffer,0,$length)).Replace('-','').ToLowerInvariant()
        })
    } finally {$inputStream.Dispose();$hasher.Dispose()}
    $index=[ordered]@{file=$zips[0].Name;size=$zips[0].Length;block=$block;hashes=$hashList}
    [IO.File]::WriteAllText((Join-Path $web "offline-$version.json"), ($index|ConvertTo-Json -Depth 3 -Compress),[Text.UTF8Encoding]::new($false))
    $versioned=New-Item -ItemType Directory -Path (Join-Path $web "v$version") -Force
    Copy-Item -LiteralPath $app.FullName -Destination $versioned.FullName -Force
    # The original installer pins this unversioned URL to the 4.11 launcher.
    if($PreviousLauncher){ Copy-Item -LiteralPath $PreviousLauncher -Destination (Join-Path $web 'Mimi-mods.exe') -Force }
    if($PreviousUpdate){
        $prior=New-Item -ItemType Directory -Path (Join-Path $web 'v4.11.1') -Force
        Copy-Item -LiteralPath $PreviousUpdate -Destination (Join-Path $prior.FullName 'Mimi-mods.exe') -Force
    }
    if($Previous4121){
        $prior=New-Item -ItemType Directory -Path (Join-Path $web 'v4.11.2.1') -Force
        Copy-Item -LiteralPath $Previous4121 -Destination (Join-Path $prior.FullName 'Mimi-mods.exe') -Force
    }
    if($Previous4125){
        $prior=New-Item -ItemType Directory -Path (Join-Path $web 'v4.11.2.5') -Force
        Copy-Item -LiteralPath $Previous4125 -Destination (Join-Path $prior.FullName 'Mimi-mods.exe') -Force
    }
    if($Previous4124){
        $prior=New-Item -ItemType Directory -Path (Join-Path $web 'v4.11.2.4') -Force
        Copy-Item -LiteralPath $Previous4124 -Destination (Join-Path $prior.FullName 'Mimi-mods.exe') -Force
    }
    if($Previous4123){
        $prior=New-Item -ItemType Directory -Path (Join-Path $web 'v4.11.2.3') -Force
        Copy-Item -LiteralPath $Previous4123 -Destination (Join-Path $prior.FullName 'Mimi-mods.exe') -Force
    }
    if($Previous4122){
        $prior=New-Item -ItemType Directory -Path (Join-Path $web 'v4.11.2.2') -Force
        Copy-Item -LiteralPath $Previous4122 -Destination (Join-Path $prior.FullName 'Mimi-mods.exe') -Force
    }
    $notices=foreach($file in 'LICENSE','LICENSES\Core-MIT.txt','THIRD_PARTY\DawnUI.md','THIRD_PARTY\UiverseGalaxy.txt','THIRD_PARTY\ViGEm.NET.txt','THIRD_PARTY\WebView2-LICENSE.txt','THIRD_PARTY\WebView2-NOTICE.txt','THIRD_PARTY\ViGEmBus.txt'){
        [IO.File]::ReadAllText((Resolve-Path -LiteralPath $file).Path)
    }
    [IO.File]::WriteAllText((Join-Path $web 'notices.txt'),($notices -join ([Environment]::NewLine * 2)),[Text.UTF8Encoding]::new($false))
    Write-Host "Staged site at $web"
} finally {Pop-Location}
