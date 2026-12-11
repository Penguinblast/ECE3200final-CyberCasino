param(
    [Parameter(Mandatory = $true)]
    [string]$EditorDirectory
)

$ErrorActionPreference = 'Stop'
$monoDirectory = Join-Path $EditorDirectory 'Data\MonoBleedingEdge'
$mono = Join-Path $monoDirectory 'bin\mono.exe'
$compiler = Join-Path $monoDirectory 'lib\mono\msbuild\Current\bin\Roslyn\csc.exe'
$assets = Join-Path $PSScriptRoot '..\..\Assets'
$sources = @(
    (Join-Path $assets 'DealerPrototype\Runtime\Poker.cs')
    (Join-Path $assets 'CasinoFloor\BlackjackGame.cs')
    (Join-Path $assets 'CasinoFloor\BlackjackGuestPolicy.cs')
    (Join-Path $assets 'CasinoFloor\BlackjackHitStrategy.cs')
    (Join-Path $PSScriptRoot 'BlackjackMonteCarlo.cs')
    (Join-Path $PSScriptRoot 'BlackjackTargetedTraining.cs')
    (Join-Path $PSScriptRoot 'BlackjackTests.cs')
)
$output = Join-Path ([System.IO.Path]::GetTempPath()) ('CyberCasino.BlackjackTests-' + [Guid]::NewGuid() + '.exe')

try {
    & $mono $compiler /nologo /optimize+ /warnaserror '/main:BlackjackTests' "/out:$output" @sources
    if ($LASTEXITCODE -ne 0) { throw 'Blackjack test compilation failed' }
    & $mono $output (Join-Path $assets 'Resources\BlackjackHitStrategy.txt')
    if ($LASTEXITCODE -ne 0) { throw 'Blackjack tests failed' }
} finally {
    if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output }
}
