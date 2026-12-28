# Build stand-alone scripts: users can roll back an individual module without
# introducing a dependency on the version of UEHelpers in another installation.
$ErrorActionPreference='Stop'
$utf8=[Text.UTF8Encoding]::new($false,$true)
$overlay=Join-Path $PSScriptRoot 'overlays'
$stage=Join-Path $PSScriptRoot '..\.cache\travel'
$null=[IO.Directory]::CreateDirectory($stage)
$common=[IO.File]::ReadAllText((Join-Path $overlay 'MimiTravel.lua'),$utf8).Replace("`r`n","`n").TrimEnd()
$include='local Gate = require("MimiTravel")'
$inline="local Gate = (function()`n$common`nend)()"
foreach($name in 'ETBGuide','GaiaRifle','MMSHost','MMSMusic','MMSRestart','QuietChat','FogNotice'){
    $src=if($name -eq 'MMSRestart'){Join-Path $PSScriptRoot 'MMSRestart.lua'}else{Join-Path $overlay "$name.lua"}
    $code=[IO.File]::ReadAllText($src,$utf8).Replace("`r`n","`n")
    if([regex]::Matches($code,[regex]::Escape($include)).Count -ne 1){throw "Expected one travel guard in $name"}
    [IO.File]::WriteAllText((Join-Path $stage "$name.lua"),$code.Replace($include,$inline),$utf8)
}
