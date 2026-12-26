$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$appExe = Join-Path $root "dist\PulseDrop.exe"
if (-not (Test-Path $appExe)) {
    throw "Build dist\PulseDrop.exe first using .\build.ps1"
}

$tmpDir = Join-Path $env:TEMP ("PulseDrop_UpdaterTest_" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
New-Item -ItemType Directory -Force -Path $tmpDir | Out-Null

try {
    # Load PulseDrop assembly types directly for deterministic unit verification
    [System.Reflection.Assembly]::LoadFrom($appExe) | Out-Null

    # Seed personal user files + subfolders + unknown files + obsolete artifacts
    $vidFile = Join-Path $tmpDir "vacation.mp4"
    $imgFile = Join-Path $tmpDir "cover.png"
    $audFile = Join-Path $tmpDir "track.mp3"
    $docFile = Join-Path $tmpDir "notes.txt"
    $unkFile = Join-Path $tmpDir "random.weirdext"
    $subDir = Join-Path $tmpDir "MySubfolder"
    $subFile = Join-Path $subDir "keep.dat"
    $obsExact = Join-Path $tmpDir "PulseDrop.exe.old"
    $obsPat = Join-Path $tmpDir "PulseDrop_v0.9.exe"
    $obsTmp = Join-Path $tmpDir "abc.pulsedrop.tmp"

    foreach ($p in @($vidFile, $imgFile, $audFile, $docFile, $unkFile, $obsExact, $obsPat, $obsTmp)) {
        [System.IO.File]::WriteAllText($p, "test-content")
    }
    New-Item -ItemType Directory -Force -Path $subDir | Out-Null
    [System.IO.File]::WriteAllText($subFile, "keep-me")

    $manifest = New-Object PulseDrop.AppManifest
    $manifest.app = "PulseDrop"
    $manifest.version = "1.0.0"
    $manifest.obsoleteFiles.Add("PulseDrop.exe.old")
    $manifest.obsoletePatterns.Add("PulseDrop_*.exe")
    $manifest.obsoletePatterns.Add("*.pulsedrop.tmp")

    $mf = New-Object PulseDrop.ManifestFile
    $mf.name = "PulseDrop.exe"
    $mf.sha256 = [PulseDrop.UpdaterCore]::ComputeSha256($appExe)
    $mf.size = (Get-Item $appExe).Length
    $manifest.files.Add($mf)

    # Test 1: Inspect classifies obsolete vs protected accurately
    $rep1 = [PulseDrop.UpdaterCore]::InspectDirectory($tmpDir, $manifest)
    if ($rep1.ObsoleteCount -ne 3) { throw "Expected 3 obsolete items, got $($rep1.ObsoleteCount)" }
    if ($rep1.ProtectedCount -ne 6) { throw "Expected 6 protected items (5 files + 1 subfolder), got $($rep1.ProtectedCount)" }
    if ($rep1.DownloadCount -ne 1) { throw "Expected 1 download item, got $($rep1.DownloadCount)" }
    Write-Host "[test] Inspect classification OK"

    # Test 2: Safe delete removes ONLY obsolete artifacts
    [PulseDrop.UpdaterCore]::SafeDeleteObsolete($rep1)
    foreach ($gone in @($obsExact, $obsPat, $obsTmp)) {
        if (Test-Path $gone) { throw "Obsolete artifact should have been removed: $gone" }
    }
    foreach ($keep in @($vidFile, $imgFile, $audFile, $docFile, $unkFile, $subFile)) {
        if (-not (Test-Path $keep)) { throw "PROTECTED FILE WAS LOST: $keep" }
    }
    Write-Host "[test] Personal file & subfolder protection OK"

    # Test 3: Tampered SHA-256 is rejected
    $tampered = Join-Path $tmpDir "tampered.part"
    [System.IO.File]::WriteAllText($tampered, "bad-bytes")
    $rejected = $false
    try {
        [PulseDrop.UpdaterCore]::VerifyAndInstallFile($tampered, (Join-Path $tmpDir "PulseDrop.exe"), $mf.sha256)
    } catch {
        $rejected = $true
    }
    if (-not $rejected) { throw "Tampered file was NOT rejected!" }
    if (Test-Path $tampered) { throw "Tampered temp file should be deleted!" }
    Write-Host "[test] SHA-256 tamper rejection OK"

    # Test 4: Valid install + idempotent re-scan
    $validTmp = Join-Path $tmpDir "PulseDrop.exe.part"
    Copy-Item $appExe $validTmp -Force
    [PulseDrop.UpdaterCore]::VerifyAndInstallFile($validTmp, (Join-Path $tmpDir "PulseDrop.exe"), $mf.sha256)
    $rep2 = [PulseDrop.UpdaterCore]::InspectDirectory($tmpDir, $manifest)
    if ($rep2.UpToDateCount -ne 1 -or $rep2.DownloadCount -ne 0 -or $rep2.ObsoleteCount -ne 0) {
        throw "Idempotent rescan mismatch: up=$($rep2.UpToDateCount) dl=$($rep2.DownloadCount) obs=$($rep2.ObsoleteCount)"
    }
    Write-Host "[test] Valid install & idempotency OK"
    Write-Host "[test] ALL UPDATER SAFETY TESTS PASSED!"
} finally {
    if (Test-Path $tmpDir) { Remove-Item $tmpDir -Recurse -Force -ErrorAction SilentlyContinue }
}
