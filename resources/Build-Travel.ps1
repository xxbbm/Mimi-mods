# Build stand-alone scripts: users can roll back an individual module without
# introducing a dependency on the version of UEHelpers in another installation.
$ErrorActionPreference='Stop'
$utf8=[Text.UTF8Encoding]::new($false,$true)
$overlay=Join-Path $PSScriptRoot 'overlays'
$menus=Join-Path $PSScriptRoot 'menus/public'
$catalog=@{}
foreach($line in [IO.File]::ReadLines((Join-Path $PSScriptRoot 'backrooms.tsv'),$utf8)){
    $r=$line.Split("`t")
    if($r[0] -eq 'F'){$catalog[$r[2]]=$r[3]}
}
$stage=Join-Path $PSScriptRoot '..\.cache\travel'
$null=[IO.Directory]::CreateDirectory($stage)
$common=[IO.File]::ReadAllText((Join-Path $overlay 'MimiTravel.lua'),$utf8).Replace("`r`n","`n").TrimEnd()
$include='local Gate = require("MimiTravel")'
$inline="local Gate = (function()`n$common`nend)()"
$inputCode=[IO.File]::ReadAllText((Join-Path $menus 'MimiInput.lua'),$utf8).Replace("`r`n","`n").TrimEnd()
$inputMarker='local GameInput = require("MimiInput")'
$inputInline="local GameInput = (function()`n$inputCode`nend)()"
function Write-Overlay([string]$Name,[string]$Relative,[string]$Content) {
    $target=Join-Path $stage $Name
    [IO.File]::WriteAllText($target,$Content,$utf8)
    if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $catalog["Binaries/Win64/ue4ss/Mods/$Relative"]) {
        throw "Script differs from the release catalog: $Name"
    }
}
foreach($name in 'ETBGuide','GaiaRifle','MMSHost','MMSMusic','MMSRestart','QuietChat','FogNotice'){
    $folder=if($name -eq 'MMSRestart'){$PSScriptRoot}
            elseif($name -in 'ETBGuide','GaiaRifle','MMSHost','QuietChat'){$menus}
            else{$overlay}
    $code=[IO.File]::ReadAllText((Join-Path $folder "$name.lua"),$utf8).Replace("`r`n","`n")
    if([regex]::Matches($code,[regex]::Escape($include)).Count -ne 1){throw "Expected one travel guard in $name"}
    if($name -in 'ETBGuide','GaiaRifle','MMSHost'){
        if([regex]::Matches($code,[regex]::Escape($inputMarker)).Count -ne 1){throw "Expected one input helper in $name"}
        $code=$code.Replace($inputMarker,$inputInline)
    }
    $mod=if($name -eq 'MMSMusic'){'B通压了'}else{$name}
    Write-Overlay "$name.lua" "$mod/Scripts/main.lua" $code.Replace($include,$inline)
}
foreach($name in 'mods.json','mods.txt'){
    $data=[IO.File]::ReadAllText((Join-Path $menus $name),$utf8).Replace("`r`n","`n")
    if($name -eq 'mods.txt'){$data=$data.Replace("`n","`r`n")}
    Write-Overlay $name $name $data
}
