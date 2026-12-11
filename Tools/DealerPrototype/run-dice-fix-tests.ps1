$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$output=Join-Path $env:TEMP 'CyberCasino.DiceFixTests.exe'
$source=Join-Path $PSScriptRoot '..\..\Assets\DealerPrototype\Runtime\DiceTableGame.cs'
& $compiler /nologo /optimize+ "/out:$output" $source (Join-Path $PSScriptRoot '..\..\Assets\GuestBehavior\GuestWagerEconomy.cs') (Join-Path $PSScriptRoot 'DiceFixTests.cs')
if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
& $output
if($LASTEXITCODE -ne 0){throw 'Tests failed'}
