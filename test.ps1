param([string]$GamePath = $env:STICKFIGHT_GAME_DIR)
$ErrorActionPreference = 'Stop'
if (-not $GamePath) { throw "Use -GamePath or set STICKFIGHT_GAME_DIR to the game directory." }
$testPath = Join-Path $PSScriptRoot 'tests'
& (Join-Path $PSScriptRoot 'test-environment-budget.ps1')
& (Join-Path $PSScriptRoot 'test-tiger.ps1')
& (Join-Path $PSScriptRoot 'test-rabbit.ps1')
& (Join-Path $PSScriptRoot 'test-sync.ps1')
$recoveryExe = Join-Path $testPath 'CatRecoveryTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$recoveryExe" (Join-Path $PSScriptRoot 'TailMotion.cs') (Join-Path $PSScriptRoot 'CatTailMotion.cs') (Join-Path $PSScriptRoot 'TailRibbon.cs') (Join-Path $PSScriptRoot 'TailAvoidance.cs') (Join-Path $testPath 'CatRecoveryTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Cat recovery test compilation failed.' }
& $recoveryExe (Join-Path $testPath 'cat-recovery-after.csv')
if ($LASTEXITCODE -ne 0) { throw 'Cat recovery tests failed.' }
$bendExe = Join-Path $testPath 'CatBendTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$bendExe" (Join-Path $PSScriptRoot 'TailMotion.cs') (Join-Path $PSScriptRoot 'CatTailMotion.cs') (Join-Path $PSScriptRoot 'TailRibbon.cs') (Join-Path $PSScriptRoot 'TailAvoidance.cs') (Join-Path $testPath 'CatBendTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Cat bend test compilation failed.' }
& $bendExe (Join-Path $testPath 'cat-bend-after.csv')
if ($LASTEXITCODE -ne 0) { throw 'Cat bend tests failed.' }
$proneExe = Join-Path $testPath 'CatProneTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$proneExe" (Join-Path $PSScriptRoot 'TailMotion.cs') (Join-Path $PSScriptRoot 'CatTailMotion.cs') (Join-Path $PSScriptRoot 'TailRibbon.cs') (Join-Path $PSScriptRoot 'TailAvoidance.cs') (Join-Path $testPath 'CatProneTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Cat prone test compilation failed.' }
& $proneExe (Join-Path $testPath 'cat-prone-after.csv')
if ($LASTEXITCODE -ne 0) { throw 'Cat prone tests failed.' }
$timingExe = Join-Path $testPath 'CatTimingTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$timingExe" (Join-Path $PSScriptRoot 'TailMotion.cs') (Join-Path $PSScriptRoot 'CatTailMotion.cs') (Join-Path $PSScriptRoot 'TailRibbon.cs') (Join-Path $testPath 'CatTimingTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Cat timing test compilation failed.' }
& $timingExe
if ($LASTEXITCODE -ne 0) { throw 'Cat timing tests failed.' }
$airExe = Join-Path $testPath 'CatAirTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$airExe" (Join-Path $PSScriptRoot 'TailMotion.cs') (Join-Path $PSScriptRoot 'CatTailMotion.cs') (Join-Path $PSScriptRoot 'TailRibbon.cs') (Join-Path $PSScriptRoot 'TailAvoidance.cs') (Join-Path $testPath 'CatAirTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Cat air test compilation failed.' }
& $airExe (Join-Path $testPath 'cat-air-preview.csv')
if ($LASTEXITCODE -ne 0) { throw 'Cat air tests failed.' }
$inertiaExe = Join-Path $testPath 'CatInertiaTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$inertiaExe" (Join-Path $PSScriptRoot 'TailMotion.cs') (Join-Path $PSScriptRoot 'CatTailMotion.cs') (Join-Path $PSScriptRoot 'TailRibbon.cs') (Join-Path $testPath 'CatInertiaTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Cat inertia test compilation failed.' }
& $inertiaExe (Join-Path $testPath 'cat-inertia-after.csv')
if ($LASTEXITCODE -ne 0) { throw 'Cat inertia tests failed.' }
$catExe = Join-Path $testPath 'CatTailTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$catExe" (Join-Path $PSScriptRoot 'TailMotion.cs') (Join-Path $PSScriptRoot 'CatTailMotion.cs') (Join-Path $PSScriptRoot 'TailRibbon.cs') (Join-Path $PSScriptRoot 'TailAvoidance.cs') (Join-Path $testPath 'CatTailTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Cat tail test compilation failed.' }
& $catExe (Join-Path $testPath 'cat-tail-preview.csv')
if ($LASTEXITCODE -ne 0) { throw 'Cat tail tests failed.' }
$targetExe = Join-Path $testPath 'TargetTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$targetExe" (Join-Path $PSScriptRoot 'CosmeticTargets.cs') (Join-Path $testPath 'TargetTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Target test compilation failed.' }
& $targetExe
if ($LASTEXITCODE -ne 0) { throw 'Target tests failed.' }
$headExe = Join-Path $testPath 'HeadTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$headExe" (Join-Path $PSScriptRoot 'CanineShape.cs') (Join-Path $PSScriptRoot 'CanineProjection.cs') (Join-Path $PSScriptRoot 'HeadRenderScope.cs') (Join-Path $testPath 'HeadTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Head test compilation failed.' }
& $headExe (Join-Path $testPath 'head-preview.csv')
if ($LASTEXITCODE -ne 0) { throw 'Head tests failed.' }
$testExe = Join-Path $testPath 'MotionTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$testExe" (Join-Path $PSScriptRoot 'TailMotion.cs') (Join-Path $PSScriptRoot 'TailRibbon.cs') (Join-Path $testPath 'MotionTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
& $testExe (Join-Path $testPath 'motion-preview.csv')
if ($LASTEXITCODE -ne 0) { throw 'Motion tests failed.' }
$settingsExe = Join-Path $testPath 'SettingsTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$settingsExe" "/reference:$GamePath\BepInEx\core\BepInEx.dll" "/reference:$GamePath\StickFight_Data\Managed\UnityEngine.dll" (Join-Path $PSScriptRoot 'SkinModes.cs') (Join-Path $PSScriptRoot 'SkinProfile.cs') (Join-Path $PSScriptRoot 'WoofSettings.cs') (Join-Path $testPath 'SettingsTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Settings test compilation failed.' }
& $settingsExe $GamePath
if ($LASTEXITCODE -ne 0) { throw 'Settings tests failed.' }
$environmentExe = Join-Path $testPath 'EnvironmentTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$environmentExe" (Join-Path $PSScriptRoot 'TailMotion.cs') (Join-Path $PSScriptRoot 'TailRibbon.cs') (Join-Path $PSScriptRoot 'TailAvoidance.cs') (Join-Path $testPath 'EnvironmentTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Environment test compilation failed.' }
& $environmentExe (Join-Path $testPath 'environment-preview.csv')
if ($LASTEXITCODE -ne 0) { throw 'Environment tests failed.' }
$meshExe = Join-Path $testPath 'ContactMeshTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$meshExe" (Join-Path $PSScriptRoot 'TailMotion.cs') (Join-Path $PSScriptRoot 'TailRibbon.cs') (Join-Path $PSScriptRoot 'TailAvoidance.cs') (Join-Path $testPath 'ContactMeshTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Contact mesh test compilation failed.' }
& $meshExe (Join-Path $testPath 'contact-mesh-after.csv')
if ($LASTEXITCODE -ne 0) { throw 'Contact mesh tests failed.' }
$transitionExe = Join-Path $testPath 'TransitionTests.exe'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" /nologo /target:exe "/out:$transitionExe" (Join-Path $PSScriptRoot 'TailMotion.cs') (Join-Path $PSScriptRoot 'TailRibbon.cs') (Join-Path $PSScriptRoot 'TailAvoidance.cs') (Join-Path $PSScriptRoot 'TailTransition.cs') (Join-Path $testPath 'TransitionTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Transition test compilation failed.' }
& $transitionExe
if ($LASTEXITCODE -ne 0) { throw 'Transition tests failed.' }
