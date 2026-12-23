param(
    [string]$GamePath = $env:STICKFIGHT_GAME_DIR,
    [switch]$Install
)
$ErrorActionPreference = 'Stop'
if (-not $GamePath) { throw "Use -GamePath or set STICKFIGHT_GAME_DIR to the game directory." }
$managedPath = Join-Path $GamePath 'StickFight_Data\Managed'
$outputPath = Join-Path $PSScriptRoot 'stick.plugins.woofcosmetics.dll'
$references = @("$managedPath\mscorlib.dll", "$managedPath\System.dll", "$managedPath\System.Core.dll",
    "$managedPath\UnityEngine.dll", "$managedPath\Assembly-CSharp.dll", "$managedPath\Assembly-CSharp-firstpass.dll",
    "$GamePath\BepInEx\core\BepInEx.dll")
$compilerArgs = @('/noconfig', '/nostdlib+', '/codepage:65001', '/target:library', '/optimize+', "/out:$outputPath")
foreach ($referencePath in $references) {
    if (-not (Test-Path -LiteralPath $referencePath)) { throw "Missing dependency: $referencePath" }
    $compilerArgs += '/reference:' + $referencePath
}
$compilerArgs += @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | ForEach-Object { $_.FullName })
$compilerArgs += Join-Path $PSScriptRoot 'Shared\OptionalQolCommands.cs'
& "$env:windir\Microsoft.NET\Framework\v3.5\csc.exe" @compilerArgs
if ($LASTEXITCODE -ne 0) { throw "Build failed: $LASTEXITCODE" }
Write-Output "Built $outputPath"
if ($Install) {
    $installPath = Join-Path $GamePath 'BepInEx\plugins\stick.plugins.woofcosmetics'
    New-Item -ItemType Directory -Path $installPath -Force | Out-Null
    # Keep legacy binaries outside the recursive plugin discovery directory.
    # Configs remain in place for the merged plugin's first-run migration.
    $pluginRoot = [IO.Path]::GetFullPath((Join-Path $GamePath 'BepInEx\plugins'))
    $backupPath = Join-Path $GamePath ('BepInEx\backups\woofcosmetics-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
    # Historical names are required to retire installed predecessors. Also move
    # the current build before copying, so updates work while its DLL is mapped.
    $legacyFiles = @(Get-ChildItem -LiteralPath $pluginRoot -Recurse -File | Where-Object { $_.Name -in @('stick.plugins.foxtail.dll', 'stick.plugins.ears.dll', 'stick.plugins.foxcosmetics.dll', 'stick.plugins.woofcosmetics.dll') })
    $movedFiles = @()
    $copyStarted = $false
    $targetDll = Join-Path $installPath 'stick.plugins.woofcosmetics.dll'
    try {
        foreach ($legacyFile in $legacyFiles) {
            $sourcePath = [IO.Path]::GetFullPath($legacyFile.FullName)
            if (-not $sourcePath.StartsWith($pluginRoot + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Backup source is outside plugins.' }
            $relativePath = $sourcePath.Substring($pluginRoot.Length + 1)
            $backupFile = Join-Path $backupPath $relativePath
            New-Item -ItemType Directory -Path (Split-Path -Parent $backupFile) -Force | Out-Null
            Move-Item -LiteralPath $sourcePath -Destination $backupFile
            $movedFiles += [pscustomobject]@{ Original = $sourcePath; Backup = $backupFile }
            Write-Output "Backed up legacy plugin to $backupFile"
        }
        $copyStarted = $true
        Copy-Item -LiteralPath $outputPath -Destination $targetDll
        if ((Get-FileHash -LiteralPath $outputPath -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $targetDll -Algorithm SHA256).Hash) { throw 'Installed DLL hash mismatch.' }
    } catch {
        if ($copyStarted -and (Test-Path -LiteralPath $targetDll)) { Remove-Item -LiteralPath $targetDll }
        foreach ($movedFile in $movedFiles) { Move-Item -LiteralPath $movedFile.Backup -Destination $movedFile.Original }
        throw
    }
    Write-Output "Installed to $installPath (restart game to load)."
}
