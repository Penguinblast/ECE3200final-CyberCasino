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
    (Join-Path $assets 'CasinoFloor\NeonShuttleGame.cs')
    (Join-Path $guestBehavior 'GuestBehaviorContracts.cs')
    (Join-Path $guestBehavior 'GuestCatalog.cs')
    (Join-Path $guestBehavior 'GuestProfiles.cs')
    (Join-Path $guestBehavior 'GuestTableSession.cs')
    (Join-Path $guestBehavior 'GuestWagerEconomy.cs')
    (Join-Path $PSScriptRoot 'NeonShuttleTests.cs')
)
$output = Join-Path ([System.IO.Path]::GetTempPath()) ('CyberCasino.NeonShuttleTests-' + [Guid]::NewGuid() + '.exe')
$entryPoint = 'NeonShuttleTests'
if ($Balance) {
    $entryPoint = 'NeonShuttleBalanceReport'
    $sources += Join-Path $PSScriptRoot 'NeonShuttleBalanceReport.cs'
}

try {
    & $mono $compiler /nologo /optimize+ /warnaserror "/main:$entryPoint" "/out:$output" @sources
    if ($LASTEXITCODE -ne 0) { throw 'Neon Shuttle test compilation failed' }
    & $mono $output
    if ($LASTEXITCODE -ne 0) { throw 'Neon Shuttle tests failed' }
} finally {
    if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output }
}
