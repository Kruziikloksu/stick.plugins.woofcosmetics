param()
$ErrorActionPreference = 'Stop'
$testPath = Join-Path $PSScriptRoot 'tests'
$rabbitExe = Join-Path $testPath 'RabbitTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$rabbitExe" (Join-Path $PSScriptRoot 'TailMotion.cs') (Join-Path $PSScriptRoot 'TailRibbon.cs') (Join-Path $PSScriptRoot 'TailAvoidance.cs') (Join-Path $PSScriptRoot 'RabbitMotion.cs') (Join-Path $testPath 'RabbitTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Rabbit test compilation failed.' }
& $rabbitExe (Join-Path $testPath 'rabbit-preview.csv')
if ($LASTEXITCODE -ne 0) { throw 'Rabbit tests failed.' }
