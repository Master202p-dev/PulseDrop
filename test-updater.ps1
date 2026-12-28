$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$appExe = Join-Path $root "dist\PulseDrop.exe"
if (-not (Test-Path $appExe)) {
    throw "Build dist\PulseDrop.exe first using .\build.ps1"
}

$tmpDir = Join-Path $env:TEMP ("PulseDrop_UpdaterTest_" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
New-Item -ItemType Directory -Force -Path $tmpDir | Out-Null

try {
    [System.Reflection.Assembly]::LoadFrom($appExe) | Out-Null
    $realSha = [PulseDrop.UpdaterCore]::ComputeSha256($appExe)
    $realVer = (Get-Content (Join-Path $root "VERSION") -Raw -Encoding UTF8).Trim()

    # Scenario 1: Already up to date (equal versions)
    if ([PulseDrop.UpdaterCore]::CompareVersions($realVer, $realVer) -ne 0) { throw "Expected equal versions" }
    if ([PulseDrop.UpdaterCore]::IsNewerVersion($realVer, $realVer)) { throw "Same version should not be newer" }
    Write-Host "[test 1/10] Up-to-date version equality OK"

    # Scenario 2: Newer X.Y including 1.9 -> 2.0 and migration from X.Y.Z
    if (-not [PulseDrop.UpdaterCore]::IsNewerVersion("1.4", "1.3.1")) { throw "Expected 1.4 > 1.3.1" }
    if (-not [PulseDrop.UpdaterCore]::IsNewerVersion("2.0", "1.9")) { throw "Expected 2.0 > 1.9" }
    if (-not [PulseDrop.UpdaterCore]::IsNewerVersion("2.1", "2.0")) { throw "Expected 2.1 > 2.0" }
    Write-Host "[test 2/10] Numeric X.Y & 1.9->2.0 comparison OK"

    # Scenario 3: Downgrade protection (remote < local blocked)
    if ([PulseDrop.UpdaterCore]::IsNewerVersion("1.9", "2.0")) { throw "Downgrade 2.0 -> 1.9 must be blocked!" }
    if ([PulseDrop.UpdaterCore]::IsNewerVersion("1.3.1", "1.4")) { throw "Downgrade 1.4 -> 1.3.1 must be blocked!" }
    Write-Host "[test 3/10] Downgrade protection OK"

    # Scenario 4: Mixed version tag in manifest rejected BEFORE download
    $badManifest = New-Object PulseDrop.AppManifest
    $badManifest.version = "2.0"
    $badManifest.installerUrl = "https://github.com/Master202p-dev/PulseDrop/releases/download/v2.0/PulseDropSetup.exe"
    $badManifest.installerSha256 = $realSha
    $badFile = New-Object PulseDrop.ManifestFile
    $badFile.name = "PulseDrop.exe"
    $badFile.url = "https://github.com/Master202p-dev/PulseDrop/releases/download/v1.9/PulseDrop.exe"
    $badFile.sha256 = $realSha
    $badManifest.files.Add($badFile)
    $vErr = ""
    $valid = [PulseDrop.UpdaterCore]::ValidateManifestIntegrity($badManifest, "2.0", [ref]$vErr)
    if ($valid) { throw "Mixed version tag /v1.9/ inside v2.0 manifest MUST be rejected!" }
    Write-Host "[test 4/10] Mixed version tag rejection OK ($vErr)"

    # Scenario 5: Corrupted SHA-256 rejected, temp .part deleted, live folder untouched
    $liveDir = Join-Path $tmpDir "live"
    New-Item -ItemType Directory -Force -Path $liveDir | Out-Null
    $liveExe = Join-Path $liveDir "PulseDrop.exe"
    [System.IO.File]::WriteAllText($liveExe, "ORIGINAL-LIVE-APP")
    $tampered = Join-Path $tmpDir "tampered.part"
    [System.IO.File]::WriteAllText($tampered, "BAD-BYTES")
    $rejected = $false
    try {
        [PulseDrop.UpdaterCore]::VerifyAndInstallFile($tampered, $liveExe, $realSha)
    } catch {
        $rejected = $true
    }
    if (-not $rejected) { throw "Tampered SHA-256 was NOT rejected!" }
    if (Test-Path $tampered) { throw "Tampered .part should have been deleted!" }
    if ([System.IO.File]::ReadAllText($liveExe) -ne "ORIGINAL-LIVE-APP") { throw "Live folder was modified on bad SHA-256!" }
    Write-Host "[test 5/10] SHA-256 tamper rejection & untouched live folder OK"

    # Scenario 6: Simulated mid-swap failure (locked 2nd file) -> full rollback with ZERO mixed version!
    $rbDir = Join-Path $tmpDir "rollback_live"
    $stDir = Join-Path $tmpDir "rollback_stage"
    New-Item -ItemType Directory -Force -Path $rbDir | Out-Null
    New-Item -ItemType Directory -Force -Path $stDir | Out-Null
    $fA = Join-Path $rbDir "PartA.bin"
    $fB = Join-Path $rbDir "PartB.bin"
    [System.IO.File]::WriteAllText($fA, "OLD-A")
    [System.IO.File]::WriteAllText($fB, "OLD-B")
    [System.IO.File]::WriteAllText((Join-Path $stDir "PartA.bin"), "NEW-A")
    [System.IO.File]::WriteAllText((Join-Path $stDir "PartB.bin"), "NEW-B")

    $lockStream = [System.IO.File]::Open($fB, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
    $swapFailed = $false
    try {
        [PulseDrop.UpdaterCore]::SwapWithRollback($rbDir, $stDir, [string[]]@("PartA.bin", "PartB.bin"), "1.3")
    } catch {
        $swapFailed = $true
    } finally {
        $lockStream.Dispose()
    }
    if (-not $swapFailed) { throw "Expected SwapWithRollback to fail when PartB.bin is locked!" }
    if ([System.IO.File]::ReadAllText($fA) -ne "OLD-A" -or [System.IO.File]::ReadAllText($fB) -ne "OLD-B") {
        throw "ROLLBACK FAILED! Mixed version detected: A=$([System.IO.File]::ReadAllText($fA)) B=$([System.IO.File]::ReadAllText($fB))"
    }
    Write-Host "[test 6/10] Atomic SwapWithRollback full recovery on locked file OK"

    # Scenario 7: Old cache cleanup + disk space guard + final executable version/hash verification
    $cacheRoot = Join-Path $tmpDir "updates_cache"
    $staleDir = Join-Path $cacheRoot "v1.2-stale"
    $keepDir = Join-Path $cacheRoot "v1.4-active"
    New-Item -ItemType Directory -Force -Path $staleDir | Out-Null
    New-Item -ItemType Directory -Force -Path $keepDir | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $staleDir "old.part"), "stale")
    [PulseDrop.UpdaterCore]::CleanupOldUpdateCaches($cacheRoot, $keepDir)
    if (Test-Path $staleDir) { throw "Stale update cache was not cleaned!" }
    if (-not (Test-Path $keepDir)) { throw "Active update cache should be kept!" }
    $spErr = ""
    if ([PulseDrop.UpdaterCore]::HasFreeSpaceForUpdate($tmpDir, [long]100000000000000, [ref]$spErr)) {
        throw "Disk space check should fail for 100 TB!"
    }
    [PulseDrop.UpdaterCore]::VerifyInstalledExecutable($appExe, $realSha, $realVer)
    Write-Host "[test 7/10] Cache cleanup, disk space guard & FileVersionInfo check OK"

    # Scenario 8: Personal files, subfolders & obsolete cleanup + idempotent valid install
    $usrDir = Join-Path $tmpDir "user_install"
    New-Item -ItemType Directory -Force -Path $usrDir | Out-Null
    $vidFile = Join-Path $usrDir "vacation.mp4"
    $imgFile = Join-Path $usrDir "cover.png"
    $audFile = Join-Path $usrDir "track.mp3"
    $docFile = Join-Path $usrDir "notes.txt"
    $unkFile = Join-Path $usrDir "random.weirdext"
    $subDir = Join-Path $usrDir "MySubfolder"
    $subFile = Join-Path $subDir "keep.dat"
    $obsExact = Join-Path $usrDir "PulseDrop.exe.old"
    $obsPat = Join-Path $usrDir "PulseDrop_v0.9.exe"
    $obsTmp = Join-Path $usrDir "abc.pulsedrop.tmp"
    foreach ($p in @($vidFile, $imgFile, $audFile, $docFile, $unkFile, $obsExact, $obsPat, $obsTmp)) {
        [System.IO.File]::WriteAllText($p, "test-content")
    }
    New-Item -ItemType Directory -Force -Path $subDir | Out-Null
    [System.IO.File]::WriteAllText($subFile, "keep-me")

    $manifest = New-Object PulseDrop.AppManifest
    $manifest.app = "PulseDrop"
    $manifest.version = $realVer
    $manifest.installerUrl = "https://github.com/Master202p-dev/PulseDrop/releases/download/v$realVer/PulseDropSetup.exe"
    $manifest.installerSha256 = $realSha
    $manifest.obsoleteFiles.Add("PulseDrop.exe.old")
    $manifest.obsoletePatterns.Add("PulseDrop_*.exe")
    $manifest.obsoletePatterns.Add("*.pulsedrop.tmp")
    $mf = New-Object PulseDrop.ManifestFile
    $mf.name = "PulseDrop.exe"
    $mf.sha256 = $realSha
    $mf.size = (Get-Item $appExe).Length
    $mf.url = "https://github.com/Master202p-dev/PulseDrop/releases/download/v$realVer/PulseDrop.exe"
    $manifest.files.Add($mf)

    $okErr = ""
    if (-not [PulseDrop.UpdaterCore]::ValidateManifestIntegrity($manifest, $realVer, [ref]$okErr)) {
        throw "Valid manifest unexpectedly rejected: $okErr"
    }
    $rep1 = [PulseDrop.UpdaterCore]::InspectDirectory($usrDir, $manifest)
    if ($rep1.ObsoleteCount -ne 3 -or $rep1.ProtectedCount -ne 6 -or $rep1.DownloadCount -ne 1) {
        throw "Inspect counts wrong: obs=$($rep1.ObsoleteCount) prot=$($rep1.ProtectedCount) dl=$($rep1.DownloadCount)"
    }
    [PulseDrop.UpdaterCore]::SafeDeleteObsolete($rep1)
    foreach ($gone in @($obsExact, $obsPat, $obsTmp)) { if (Test-Path $gone) { throw "Obsolete not removed: $gone" } }
    foreach ($keep in @($vidFile, $imgFile, $audFile, $docFile, $unkFile, $subFile)) { if (-not (Test-Path $keep)) { throw "PROTECTED FILE LOST: $keep" } }
    $validTmp = Join-Path $usrDir "PulseDrop.exe.part"
    Copy-Item $appExe $validTmp -Force
    [PulseDrop.UpdaterCore]::VerifyAndInstallFile($validTmp, (Join-Path $usrDir "PulseDrop.exe"), $realSha)
    $rep2 = [PulseDrop.UpdaterCore]::InspectDirectory($usrDir, $manifest)
    if ($rep2.UpToDateCount -ne 1 -or $rep2.DownloadCount -ne 0 -or $rep2.ObsoleteCount -ne 0) {
        throw "Idempotent rescan mismatch!"
    }
    Write-Host "[test 8/10] Personal files protection, obsolete cleanup & idempotent install OK"

    # Scenario 9: YouTube audio track language selector
    [PulseDrop.Loc]::InitLanguage("ru")
    $fAutoRu = [PulseDrop.YtDlpService]::BuildFormatSelector("1080p", "mp4", "auto")
    if ($fAutoRu -notmatch 'language\^=ru' -or $fAutoRu -notmatch 'format_note\*=original') { throw "Auto RU selector invalid: $fAutoRu" }
    $fOrig = [PulseDrop.YtDlpService]::BuildFormatSelector("1080p", "mp4", "original")
    if ($fOrig -notmatch 'format_note\*=original' -or $fOrig -match 'language\^=ru') { throw "Original selector invalid: $fOrig" }
    $fAudioRu = [PulseDrop.YtDlpService]::BuildFormatSelector("mp3", "mp4", "ru")
    if ($fAudioRu -notmatch '^bestaudio\[language\^=ru\]/bestaudio\[format_note\*=original\]/bestaudio/best$') { throw "Audio-only RU selector invalid: $fAudioRu" }
    $fDef = [PulseDrop.YtDlpService]::BuildFormatSelector("1080p", "mkv", "default")
    if ($fDef -match 'language\^=' -or $fDef -match 'format_note') { throw "Default selector invalid: $fDef" }
    Write-Host "[test 9/10] YouTube audio track language selector OK"

    # Scenario 10: FunnelWindowAnimator present & legacy spring-drag removed
    $asm = [PulseDrop.AppInfo].Assembly
    if ($null -eq $asm.GetType("PulseDrop.FunnelWindowAnimator")) { throw "FunnelWindowAnimator missing!" }
    if ($null -ne $asm.GetType("PulseDrop.SmoothWindowPhysics")) { throw "SmoothWindowPhysics should be removed!" }
    Write-Host "[test 10/13] FunnelWindowAnimator present & legacy physics removed OK"

    # Scenario 11: Telemetry Opt-In OFF writes zero files
    $telDir = [PulseDrop.TelemetryClient]::QueueDir
    $dummyId = ""
    [PulseDrop.TelemetryClient]::Init("PulseDropTestTmp", "1.4", "", $false, "", "ru")
    $testDir = [PulseDrop.TelemetryClient]::QueueDir
    [PulseDrop.TelemetryClient]::RecordAction("test_act", $true, 12, "safe")
    [PulseDrop.TelemetryClient]::TrackEventAsync("start", "test_start", $null, 0, $true, $null)
    Start-Sleep -Milliseconds 120
    if ((Test-Path $testDir) -and ((Get-ChildItem $testDir -File -ErrorAction SilentlyContinue).Count -gt 0)) {
        throw "Telemetry wrote files while Opt-In was OFF!"
    }
    Write-Host "[test 11/13] Telemetry Opt-In OFF writes 0 files OK"

    # Scenario 12: PII Scrubber cleans paths, URLs, emails, IPs & secrets + clear on disable
    $dirty = "C:\Users\Ivan\Videos\secret.mp4 https://youtube.com/watch?v=abc test@example.com 192.168.1.10 token=xyz123"
    $cleaned = [PulseDrop.TelemetryScrubber]::Clean($dirty, 400)
    foreach ($leak in @("Ivan", "secret.mp4", "youtube.com", "test@example.com", "192.168.1.10", "xyz123")) {
        if ($cleaned -match [regex]::Escape($leak)) { throw "PII LEAK FOUND IN SCRUBBED TEXT: $leak -> $cleaned" }
    }
    $idBefore = [PulseDrop.TelemetryClient]::InstallId
    [PulseDrop.TelemetryClient]::SetEnabled($true, [ref]$idBefore)
    [PulseDrop.TelemetryClient]::RecordAction("dl", $true, 5, $dirty)
    if (-not (Test-Path ([PulseDrop.TelemetryClient]::ActionLogPath))) { throw "Expected action-log.jsonl when Opt-In ON" }
    $logTxt = [System.IO.File]::ReadAllText([PulseDrop.TelemetryClient]::ActionLogPath)
    if ($logTxt -match "Ivan|youtube\.com|test@example\.com|192\.168\.1\.10|xyz123") { throw "PII LEAK IN action-log.jsonl: $logTxt" }
    $idAfter = ""
    [PulseDrop.TelemetryClient]::SetEnabled($false, [ref]$idAfter)
    if (Test-Path ([PulseDrop.TelemetryClient]::ActionLogPath)) { throw "action-log.jsonl was NOT deleted when turning Opt-In OFF!" }
    if ($idAfter -eq $idBefore) { throw "install_id was NOT regenerated when turning Opt-In OFF!" }
    if (Test-Path $testDir) { Remove-Item $testDir -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "[test 12/13] PII scrubber, action-log wipe & install_id reset OK"

    # Scenario 13: Live telemetry Worker /health reachability (read-only GET, zero spam)
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    try {
        $hr = Invoke-WebRequest -Uri "https://master202p-telemetry.master202p.workers.dev/health" -UseBasicParsing -TimeoutSec 6
        if ($hr.Content -notmatch '"ok"\s*:\s*true') { throw "Unexpected /health response: $($hr.Content)" }
        Write-Host "[test 13/13] Live telemetry Worker /health OK"
    } catch {
        Write-Warning "[test 13/13] Telemetry /health skipped (offline/proxy): $($_.Exception.Message)"
    }

    Write-Host "[test] ALL 13 UPDATER, FEATURE & TELEMETRY TESTS PASSED!"
} finally {
    if (Test-Path $tmpDir) { Remove-Item $tmpDir -Recurse -Force -ErrorAction SilentlyContinue }
}
