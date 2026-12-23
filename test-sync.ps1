$ErrorActionPreference = 'Stop'
$tests = Join-Path $PSScriptRoot 'tests'
$syncExe = Join-Path $tests 'SkinSyncTests.exe'
$sources = @('SkinProfile.cs','SkinModes.cs','SkinProtocol.cs','LegacySkinProtocol.cs','SkinSync.cs') | ForEach-Object { Join-Path $PSScriptRoot $_ }
$sources += @('SkinSyncTests.cs','UnifiedProtocolTests.cs','Mixed182Tests.cs','Mixed190Tests.cs','TigerProtocolTests.cs') | ForEach-Object { Join-Path $tests $_ }
$sources += Get-ChildItem -LiteralPath (Join-Path $tests 'published182') -Filter '*.cs' | ForEach-Object { $_.FullName }
$sources += Get-ChildItem -LiteralPath (Join-Path $tests 'published190') -Filter '*.cs' | ForEach-Object { $_.FullName }
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$syncExe" @sources
if ($LASTEXITCODE -ne 0) { throw 'Skin sync test compilation failed.' }
& $syncExe
if ($LASTEXITCODE -ne 0) { throw 'Skin sync tests failed.' }
