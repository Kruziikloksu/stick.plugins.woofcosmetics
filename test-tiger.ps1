param([switch]$PreviewOnly)
$ErrorActionPreference='Stop'
$testPath=Join-Path $PSScriptRoot 'tests'
$target=Join-Path $testPath 'TigerTests.exe'
$sources=@('CanineShape.cs','CanineProjection.cs','TigerKeyforms.cs','TigerProjection.cs','TigerVolume.cs','TigerAttachment.cs','tests\TigerTests.cs') | ForEach-Object { Join-Path $PSScriptRoot $_ }
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /optimize+ /target:exe "/out:$target" @sources
if($LASTEXITCODE -ne 0){throw 'Tiger test compile failed'}
if($PreviewOnly){& $target (Join-Path $testPath 'tiger-preview.csv') --preview}
else{& $target (Join-Path $testPath 'tiger-preview.csv')}
if($LASTEXITCODE -ne 0){throw 'Tiger geometry tests failed'}
