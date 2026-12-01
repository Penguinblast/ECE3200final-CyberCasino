param([switch]$Exhaustive)
$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$output=Join-Path $env:TEMP 'DealerPrototype.Tests.exe'
$sources=@(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot '..\..\Assets\DealerPrototype\Runtime') -Filter '*.cs' | ForEach-Object FullName)
& $compiler /nologo /optimize+ "/out:$output" @sources (Join-Path $PSScriptRoot 'Tests.cs')
if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
if($Exhaustive){& $output --exhaustive}else{& $output}
if($LASTEXITCODE -ne 0){throw 'Tests failed'}


