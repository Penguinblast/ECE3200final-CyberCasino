param(
    [Parameter(Mandatory = $true)]
    [string]$EditorDirectory
)

$ErrorActionPreference = 'Stop'
$monoDirectory = Join-Path $EditorDirectory 'Data\MonoBleedingEdge'
$mono = Join-Path $monoDirectory 'bin\mono.exe'
$compiler = Join-Path $monoDirectory 'lib\mono\msbuild\Current\bin\Roslyn\csc.exe'
$assets = Join-Path $PSScriptRoot '..\..\Assets'
$guestBehavior = Join-Path $assets 'GuestBehavior'
$sources = @(
    (Join-Path $assets 'CasinoFloor\PinballGame.cs')
    (Join-Path $guestBehavior 'GuestBehaviorContracts.cs')
    (Join-Path $guestBehavior 'GuestCatalog.cs')
    (Join-Path $guestBehavior 'GuestProfiles.cs')
    (Join-Path $guestBehavior 'GuestWagerEconomy.cs')
    (Join-Path $guestBehavior 'GuestTableSession.cs')
    (Join-Path $PSScriptRoot 'PinballTests.cs')
)
$output = Join-Path ([System.IO.Path]::GetTempPath()) ('CyberCasino.PinballTests-' + [Guid]::NewGuid() + '.exe')

try {
    & $mono $compiler /nologo /optimize+ /warnaserror '/main:PinballTests' "/out:$output" @sources
    if ($LASTEXITCODE -ne 0) { throw 'Pinball test compilation failed' }
    & $mono $output
    if ($LASTEXITCODE -ne 0) { throw 'Pinball tests failed' }
} finally {
    if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output }
}
