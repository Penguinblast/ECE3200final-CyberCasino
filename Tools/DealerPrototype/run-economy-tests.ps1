$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$output=Join-Path $env:TEMP 'CyberCasino.EconomyTests.exe'
$runtime=Join-Path $PSScriptRoot '..\..\Assets\DealerPrototype\Runtime\DiceTableGame.cs'
$policy=Join-Path $PSScriptRoot '..\..\Assets\GuestBehavior\GuestWagerEconomy.cs'
& $compiler /nologo /optimize+ "/out:$output" $runtime $policy (Join-Path $PSScriptRoot 'EconomyTests.cs')
if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
& $output
if($LASTEXITCODE -ne 0){throw 'Tests failed'}
