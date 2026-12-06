$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$output=Join-Path $env:TEMP 'CyberCasino.LiveCheatingTests.exe'
$runtime=Join-Path $PSScriptRoot '..\..\Assets\DealerPrototype\Runtime'
$sources=@('Betting.cs','DealerGame.cs','PacedRoundDriver.cs','Poker.cs' | ForEach-Object { Join-Path $runtime $_ })
& $compiler /nologo /optimize+ "/out:$output" @sources (Join-Path $PSScriptRoot 'LiveCheatingTests.cs')
if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
& $output
if($LASTEXITCODE -ne 0){throw 'Tests failed'}
