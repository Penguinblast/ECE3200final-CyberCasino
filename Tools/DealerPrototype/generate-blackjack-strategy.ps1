param(
    [Parameter(Mandatory = $true)]
    [string]$EditorDirectory,
    [int]$Seed = 19005,
    [ValidateRange(1, 1000000)][int]$TrainingRounds = 60000,
    [ValidateRange(1, 10)][int]$Iterations = 2,
    [ValidateRange(2, 1000000)][int]$ValidationRounds = 3000,
    [ValidateRange(2, 1000000)][int]$SensitivityRounds = 6000,
    [ValidateRange(2, 1000000)][int]$MinimumRounds = 100,
    [ValidateRange(0.0, 1.0)][double]$Near = 0.04,
    [string]$StrategyPath = (Join-Path $PSScriptRoot '..\..\Assets\Resources\BlackjackHitStrategy.txt'),
    [switch]$Targeted,
    [string]$BaselineStrategyPath = (Join-Path $PSScriptRoot 'Reports\BlackjackHitStrategyBaseline.txt'),
    [string]$CandidateStrategyPath = (Join-Path $PSScriptRoot 'Reports\BlackjackHitStrategyCandidate.txt'),
    [string]$ReportPath = (Join-Path $PSScriptRoot 'Reports\BlackjackTargetedTraining.txt'),
    [ValidateRange(1, 440)][int]$TargetStates = 24,
    [ValidateRange(0.0, 1.0)][double]$MinimumGain = 0.01,
    [ValidateRange(0.0, 1.0)][double]$MaxDivertLoss = 0.05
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
)
$output = Join-Path ([System.IO.Path]::GetTempPath()) ('CyberCasino.BlackjackMonteCarlo-' + [Guid]::NewGuid() + '.exe')
$strategyFile = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($StrategyPath)
$invariant = [Globalization.CultureInfo]::InvariantCulture

if ($Targeted) {
    $baselineFile = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($BaselineStrategyPath)
    $candidateFile = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($CandidateStrategyPath)
    $reportFile = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ReportPath)
    if ((@($baselineFile, $candidateFile, $reportFile, $strategyFile) | Sort-Object -Unique).Count -ne 4) {
        throw 'Baseline, candidate, report, and release paths must be distinct.'
    }
    if (!(Test-Path -LiteralPath $baselineFile -PathType Leaf)) {
        throw "The frozen strategy baseline is missing at $baselineFile"
    }
    # Targeted mode fixes discovery/refinement/holdout at 40k/160k/3k.
    $runArguments = @('targeted', $baselineFile, $candidateFile, $reportFile, $strategyFile, $Seed,
        $MinimumRounds, $Near.ToString($invariant), $MinimumGain.ToString($invariant),
        $TargetStates, $MaxDivertLoss.ToString($invariant))
} else {
    $runArguments = @($strategyFile, $Seed, $TrainingRounds, $Iterations, $ValidationRounds,
        $SensitivityRounds, $MinimumRounds, $Near.ToString($invariant))
}

try {
    & $mono $compiler /nologo /optimize+ /warnaserror '/main:BlackjackMonteCarlo' "/out:$output" @sources
    if ($LASTEXITCODE -ne 0) { throw 'Blackjack strategy compilation failed' }
    & $mono $output @runArguments
    if ($LASTEXITCODE -ne 0) { throw 'Blackjack strategy generation failed' }
} finally {
    if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output }
}
