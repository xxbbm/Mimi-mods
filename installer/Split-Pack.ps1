[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Pack,
    [Parameter(Mandatory)][string]$Destination
)
$ErrorActionPreference='Stop'
$source=Get-Item -LiteralPath $Pack
if ($source.Length -ne 3102277884L) { throw 'Expected the 4.11 pack.' }
if (!(Test-Path -LiteralPath $Destination)) { New-Item -ItemType Directory -Path $Destination | Out-Null }
$Destination=(Resolve-Path -LiteralPath $Destination).Path
$inputFile=$source.OpenRead()
try {
    $buffer=[byte[]]::new(1MB)
    if ($inputFile.Read($buffer,0,72) -ne 72 -or [Text.Encoding]::ASCII.GetString($buffer,0,72) -cne 'MMSJDY01022B6048E15CEBE6E1FE099B7EB9A0075ED29FC890380AF9540423C1B1620348') {
        throw 'Wrong resource version'
    }
    $inputFile.Position=0
    $rows=foreach ($game in 'backrooms','l4d2') {
        $end=if($game -eq 'backrooms'){333161614L}else{$inputFile.Length}
        $index=1
        while($inputFile.Position -lt $end) {
            $length=[Math]::Min([long](96MB), $end-$inputFile.Position)
            $name='{0}-{1:D2}.bin' -f $game,$index
            $out=Join-Path $Destination $name
            $file=[IO.File]::Open($out,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write)
            try {
                $remaining=$length
                while ($remaining -gt 0) {
                    $n=$inputFile.Read($buffer,0,[int][Math]::Min(1MB,$remaining))
                    if($n -le 0){throw 'Unexpected end of file'}
                    $file.Write($buffer,0,$n)
                    $remaining-=$n
                }
            } finally {$file.Dispose()}
            "$game $name $length $((Get-FileHash -LiteralPath $out -Algorithm SHA256).Hash)"
            $index++
        }
    }
    $list=Join-Path $Destination 'pack-manifest.txt'
    [IO.File]::WriteAllText($list,($rows -join [char]10)+[char]10,[Text.Encoding]::ASCII)
    Write-Host "Created $($rows.Count) volumes."
} finally { $inputFile.Dispose() }
