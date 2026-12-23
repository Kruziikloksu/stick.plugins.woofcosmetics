$ErrorActionPreference='Stop'
$legacyPath=Join-Path $PSScriptRoot 'tests\LegacyTailEnvironment.cs'
$legacy=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'tests\published1109\TailEnvironment.cs'))
[IO.File]::WriteAllText($legacyPath,$legacy.Replace('TailEnvironment','LegacyTailEnvironment').Replace('ILegacyTailEnvironment','ITailEnvironment'))
$sources=@('TailMotion.cs','TailRibbon.cs','TailAvoidance.cs','RabbitMotion.cs','TailQueryBudget.cs','TailEnvironment.cs','tests\LegacyTailEnvironment.cs','tests\EnvironmentUnityStubs.cs','tests\EnvironmentBudgetTests.cs')|ForEach-Object {Join-Path $PSScriptRoot $_}
$exe=Join-Path $PSScriptRoot 'tests\EnvironmentBudgetTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /optimize+ /target:exe "/out:$exe" @sources
if($LASTEXITCODE -ne 0){throw 'Environment budget tests compile failed'}
& $exe
if($LASTEXITCODE -ne 0){throw 'Environment budget tests failed'}
