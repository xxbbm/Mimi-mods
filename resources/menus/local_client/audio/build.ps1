# Build only the local launcher audio worker. No game or playback is required.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Zig,
    [Parameter(Mandatory)][string]$Snapshot,
    [Parameter(Mandatory)][string]$Workspace
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$Zig=(Get-Item -LiteralPath $Zig).FullName
foreach ($root in $Workspace,$Snapshot,$PSScriptRoot) {
    $item=Get-Item -LiteralPath $root
    while ($item) {
        if (($item -isnot [IO.DirectoryInfo]) -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Not a regular directory: $($item.FullName)"
        }
        $item=$item.Parent
    }
}
$work = Join-Path (Get-Item -LiteralPath $Workspace).FullName ('audio-'+[Guid]::NewGuid().ToString('N').Substring(0,12))
$null=New-Item -ItemType Directory -Path $work
$Cache=Join-Path $work 'temp'
$qa=Join-Path $work 'qa'
$release=Join-Path (Get-Item -LiteralPath $Snapshot).FullName 'audio'
if ((Test-Path $release) -and (Get-Item -LiteralPath $release).Attributes -band [IO.FileAttributes]::ReparsePoint) {throw 'Linked output'}
$candidate = Join-Path $qa 'candidate'
$binary = Join-Path $candidate 'ETBLastAudio.dll'
$out = Join-Path $release 'ETBLastAudio.dll'
$long = Join-Path $qa ('测试\'+('1234567890123456789012345678901234567890\'*6))
$stub = '\\?\' + [IO.Path]::Combine($long,'stub.dll')
$settings = @{
    ZIG_GLOBAL_CACHE_DIR = (Join-Path $Cache 'global')
    ZIG_LOCAL_CACHE_DIR = (Join-Path $Cache 'local')
    TEMP = $Cache
    TMP = $Cache
    TMPDIR = $Cache
    SOURCE_DATE_EPOCH = '1767225600'
}
$saved = @{}
foreach ($key in $settings.Keys) {
    $saved[$key]=[Environment]::GetEnvironmentVariable($key)
    [Environment]::SetEnvironmentVariable($key, $settings[$key])
}
$flags = @('cc','-target','x86_64-windows-gnu','-std=c11','-O2','-s','-Wall','-Wextra','-Werror','-ffunction-sections','-fdata-sections','-Wl,--gc-sections')
function Invoke-AudioCompiler([string[]]$Options) {
    & $Zig @flags @Options
    if ($LASTEXITCODE) { throw "Compiler exited with $LASTEXITCODE" }
}
function Invoke-AudioTest([string]$Program, [string[]]$Options) {
    $extra=@{}
    if ($Options.Count -gt 0) { $extra.ArgumentList=@($Options | ForEach-Object {'"'+$_+'"'}) }
    $p=Start-Process -FilePath (Join-Path $work $Program) -WindowStyle Hidden -PassThru -WorkingDirectory $work @extra -RedirectStandardOutput "$work\stdout.log" -RedirectStandardError "$work\stderr.log"
    if (!$p.WaitForExit(60000)) { $p.Kill(); throw "Timed out $Program" }
    $p.WaitForExit()
    Get-Content -LiteralPath "$work\stdout.log","$work\stderr.log"
    if ($p.ExitCode) { throw "Test $Program exited with $($p.ExitCode)" }
}
Push-Location -LiteralPath $work
try {
    foreach ($name in 'ETBLastAudio.c','probe.c','service_test.c') {
        [IO.File]::Copy((Join-Path $PSScriptRoot $name),(Join-Path $work $name),$false)
    }
    foreach ($folder in @($Cache, $qa, $candidate, $release, $long)) {
        [void][IO.Directory]::CreateDirectory($folder)
    }
    foreach ($folder in @($candidate, $release, $qa, $work)) {
        if (Test-Path -LiteralPath (Join-Path $folder 'last.mp3')) {
            throw 'This isolated test must never run next to audio.'
        }
    }
    $version = & $Zig version
    if ($LASTEXITCODE -or $version -ne '0.14.1') {throw "Expected Zig 0.14.1"}
    Invoke-AudioCompiler @('-shared','-DAUDIO_STUB','ETBLastAudio.c','-o','qa\stub.dll')
    Invoke-AudioCompiler @('-municode','probe.c','-o','qa\AudioProbe.exe')
    Invoke-AudioCompiler @('service_test.c','-lole32','-o','qa\ServiceTest.exe')
    $link = @('-shared','ETBLastAudio.c','-lole32','-o','qa\candidate\ETBLastAudio.dll')
    Invoke-AudioCompiler $link
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $binary).Hash
    Invoke-AudioCompiler $link
    if ($hash -ne (Get-FileHash -Algorithm SHA256 -LiteralPath $binary).Hash) {
        throw 'Independent rebuild hash mismatch'
    }
    [IO.File]::Copy((Join-Path $qa 'stub.dll'), $stub, $true)
    $results = & {
        Invoke-AudioTest '.\qa\AudioProbe.exe' @($stub,'stub')
        $clock = [Diagnostics.Stopwatch]::StartNew()
        Invoke-AudioTest '.\qa\AudioProbe.exe' @($stub,'exit')
        $clock.Stop()
        if ($clock.ElapsedMilliseconds -gt 2000) { throw 'Exit blocked' }
        "process exit took $($clock.ElapsedMilliseconds)ms"
        Invoke-AudioTest '.\qa\ServiceTest.exe' @()
        Invoke-AudioTest '.\qa\AudioProbe.exe' @($binary,'release')
    } | Tee-Object -Variable report
    $results
    if ($hash -ne (Get-FileHash -Algorithm SHA256 -LiteralPath $binary).Hash) {
        throw 'Binary changed during test'
    }
    if ($hash -ne 'C4B7FECABA6DC5856B58E812FD009729E463D2126317C2A429B5079A3BC63F53') { throw "Unexpected audio build $hash" }
    if (!(Test-Path -LiteralPath $out)) { [IO.File]::Copy($binary,$out,$false) }
    if ((Get-FileHash -LiteralPath $out).Hash -ne $hash) { throw 'Snapshot already contains a different audio worker.' }
    "$hash  $out"
} finally {
    Pop-Location
    foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key, $saved[$key]) }
}
