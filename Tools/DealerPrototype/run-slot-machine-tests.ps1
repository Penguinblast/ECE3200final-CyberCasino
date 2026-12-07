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
$sources = @(
    (Join-Path $assets 'CasinoFloor\SlotMachineGame.cs')
    (Join-Path $PSScriptRoot 'SlotMachineTests.cs')
)
$output = Join-Path ([System.IO.Path]::GetTempPath()) ('CyberCasino.SlotMachineTests-' + [Guid]::NewGuid() + '.exe')

try {
    & $mono $compiler /nologo /optimize+ /warnaserror '/main:SlotMachineTests' "/out:$output" @sources
    if ($LASTEXITCODE -ne 0) { throw 'Slot machine test compilation failed' }
    $runtimeArgs = @()
    if ($Balance) { $runtimeArgs += '--balance' }
    & $mono $output @runtimeArgs
    if ($LASTEXITCODE -ne 0) { throw 'Slot machine tests failed' }
} finally {
    if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output }
}
