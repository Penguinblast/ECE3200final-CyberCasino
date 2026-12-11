param(
    [Parameter(Mandatory = $true)]
    [string]$EditorDirectory,
    [switch]$Balance
)

$ErrorActionPreference = 'Stop'
$monoDirectory = Join-Path $EditorDirectory 'Data\MonoBleedingEdge'
$mono = Join-Path $monoDirectory 'bin\mono.exe'
$compiler = Join-Path $monoDirectory 'lib\mono\msbuild\Current\bin\Roslyn\csc.exe'
$assets = Join-Path $PSScriptRoot '..\..\Assets'
$guestBehavior = Join-Path $assets 'GuestBehavior'
$sources = @(
    (Join-Path $assets 'CasinoFloor\DuckRaceGame.cs')
    (Join-Path $guestBehavior 'GuestBehaviorContracts.cs')
    (Join-Path $guestBehavior 'GuestCatalog.cs')
    (Join-Path $guestBehavior 'GuestProfiles.cs')
    (Join-Path $guestBehavior 'GuestWagerEconomy.cs')
    (Join-Path $guestBehavior 'GuestTableSession.cs')
    (Join-Path $PSScriptRoot 'DuckRaceTests.cs')
)
$output = Join-Path ([System.IO.Path]::GetTempPath()) ('CyberCasino.DuckRaceTests-' + [Guid]::NewGuid() + '.exe')
$entryPoint = 'DuckRaceTests'
$compilerArgs = @()
$runtimeArgs = @()
if ($Balance) {
    $entryPoint = 'DuckRaceBalanceReport'
    $compilerArgs += '/r:System.Web.Extensions.dll'
    $sources += Join-Path $PSScriptRoot 'DuckRaceBalanceReport.cs'
    $runtimeArgs += Join-Path $guestBehavior 'Resources\GuestCatalog.json'
}

try {
    & $mono $compiler /nologo /optimize+ /warnaserror "/main:$entryPoint" "/out:$output" @compilerArgs @sources
    if ($LASTEXITCODE -ne 0) { throw 'Duck race test compilation failed' }
    & $mono $output @runtimeArgs
    if ($LASTEXITCODE -ne 0) { throw 'Duck race tests failed' }
} finally {
    if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output }
}
