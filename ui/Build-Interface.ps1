[CmdletBinding()]
param([ValidateSet('desktop','browser')][string]$Target='desktop')
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$repo=Split-Path -Parent $PSScriptRoot
function Read-Text([string]$name) {
    return [IO.File]::ReadAllText((Join-Path $repo $name),[Text.Encoding]::UTF8).Replace("`r`n","`n")
}
function Read-Payload([string]$name) {
    return [Convert]::ToBase64String([IO.File]::ReadAllBytes((Join-Path $repo $name)))
}
$art=[ordered]@{
    logo='site/assets/MMSJDY.png';night='ui/art/Night.png'
    back='site/assets/backrooms.png';left='site/assets/left4dead2.png'
    pad='site/assets/pad.png';macro='site/assets/caps.png';wall='resources/level-zero.jpg'
    still='resources/backrooms-strip.jpg';sunset='resources/l4d2-strip.jpg';sky='ui/art/sky.jpg'
}
foreach($name in 'distant','city','bridge','foreground','grass','birds'){$art[$name]="ui/art/$name.png"}
$images=foreach($item in $art.GetEnumerator()){
    $type=if($item.Value.EndsWith('.png')){'png'}else{'jpeg'}
    '--img-'+$item.Key+':url("data:image/'+$type+';base64,'+(Read-Payload $item.Value)+'");'
}
$css=foreach($name in 'basis','general','controls','views','more','guide'){Read-Text "ui/$name.css"}
$notices=foreach($file in 'THIRD_PARTY/DawnUI.md','THIRD_PARTY/ViGEm.NET.txt','LICENSE','LICENSES/Core-MIT.txt','THIRD_PARTY/UiverseGalaxy.txt','THIRD_PARTY/WebView2-LICENSE.txt','THIRD_PARTY/WebView2-NOTICE.txt','THIRD_PARTY/ViGEmBus.txt'){Read-Text $file}
$catalog=Read-Text 'ui/catalog.json' | ConvertFrom-Json
$entries=@()
foreach($line in (Read-Text 'resources/workshop.txt').Split([char]10)){
    if($line.StartsWith('M|')){$entries+=,($line.Substring(2).Split([char]124))}
}
if($catalog.kb.Count -ne 32 -or $catalog.names.Count -ne 24 -or $entries.Count -ne 91 -or $catalog.groups.Count -ne 18){throw 'Unexpected game catalog.'}
$catalog|Add-Member -NotePropertyName licenses -NotePropertyValue $notices
$catalog|Add-Member -NotePropertyName meta -NotePropertyValue $entries
$data=($catalog | ConvertTo-Json -Depth 12 -Compress).Replace('<','\u003c')
$parts=@('base')
if($Target -eq 'desktop'){$parts+=@('desktop/passage','desktop/actor','desktop/hall')}
$parts+=@('deck','shell','games','input','binding','mapping','macro','recorder','l4','look','language','lessons','guide')
foreach($name in 'bridge','task','games','binding','mapping','macro','l4','plan'){$parts+="$Target/$name"}
if($Target -eq 'desktop'){$parts+='desktop/updates'}
$parts+='desktop/menu'
$parts+='start'
$js=foreach($name in $parts){Read-Text "ui/$name.js"}
$code="'use strict';`nconst DATA="+$data+";`n"+($js -join "`n;`n")
$code=$code.Replace('__ENGLISH__',(Read-Text 'ui/i18n/en.json')).Replace('__TRADITIONAL__',(Read-Text 'ui/i18n/hant.json'))
$code=$code.Replace('__PLANES__',(Read-Text 'ui/art/room.json')).Replace('__ATLAS__',(Read-Payload 'ui/art/room.jpg'))
if($Target -eq 'desktop'){$code=$code.Replace('__HALL_AUDIO__',(Read-Payload 'ui/art/call.mp3'))}
if($code.Contains('</script>') -or $code -cmatch '__[A-Z]{3,}__'){throw 'Invalid interface bundle.'}
$html=(Read-Text 'ui/page.html').Replace('/*assets*/',(':root{'+($images -join "`n")+'}')).Replace('/*styles*/',($css -join "`n")).Replace('/*script*/',$code)
$dir=Join-Path $repo '.cache'
New-Item -ItemType Directory -Path $dir -Force|Out-Null
[IO.File]::WriteAllText((Join-Path $dir "$Target.html"),$html,[Text.UTF8Encoding]::new($false))
