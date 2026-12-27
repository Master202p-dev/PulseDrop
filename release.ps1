param(
    [string]$Version = "1.3.1",
    [string]$RepoOwner = "Master202p-dev",
    [string]$RepoName = "PulseDrop",
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$gh = Join-Path $env:USERPROFILE ".gemini\config\plugins\github\skills\github\scripts\gh.cmd"
if (-not (Test-Path $gh)) { $gh = "gh" }

# 1. Build & run updater safety tests
if (-not $SkipBuild) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "build.ps1") -Version $Version
    if ($LASTEXITCODE -ne 0) { throw "Build failed" }
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "test-updater.ps1")
    if ($LASTEXITCODE -ne 0) { throw "Updater tests failed" }
}

# 2. Explicit whitelist of files to publish (NEVER commit AI_MASTER_PROFILE.md, binaries, temp files!)
$relFiles = @(
    ".gitignore",
    "LICENSE",
    "README.md",
    "README.en.md",
    "CHANGELOG.md",
    "CHANGELOG.en.md",
    "RELEASE_MANUAL.md",
    "build.ps1",
    "test-updater.ps1",
    "release.ps1",
    "build/make-icons.ps1",
    "build/icon.ico",
    "build/setup.ico",
    "src/Lang.cs",
    "src/Theme.cs",
    "src/Models.cs",
    "src/Storage.cs",
    "src/DwmHelper.cs",
    "src/SmoothWindowPhysics.cs",
    "src/UiPrimitives.cs",
    "src/NativeDialogs.cs",
    "src/ToolLocator.cs",
    "src/FeedsService.cs",
    "src/UpdaterCore.cs",
    "src/YtDlpService.cs",
    "src/MainWindow.cs",
    "src/MainWindow.Modals.cs",
    "src/Program.cs",
    "src/SetupProgram.cs",
    "docs/index.html",
    "docs/manifest.json",
    "docs/changelog.json",
    "docs/assets/icon.png",
    "docs/assets/setup-icon.png",
    "docs/assets/preview-app.png",
    "docs/assets/preview-app-en.png",
    "docs/assets/preview-guide.png",
    "docs/assets/preview-guide-en.png",
    "docs/assets/preview-tools.png",
    "docs/assets/preview-tools-en.png",
    "docs/assets/preview-settings.png",
    "docs/assets/preview-settings-en.png"
)

# 3. Privacy check on all text files before publishing (skip self-check for patterns list)
$badEmails = @("@gmail\.com", "@yandex\.", "@mail\.ru", "Users\\[^\\]+\\Desktop")
foreach ($rf in $relFiles) {
    $full = Join-Path $root ($rf -replace '/', '\')
    if (-not (Test-Path $full)) { throw "Missing file in whitelist: $rf" }
    if ($rf -ne "release.ps1" -and $rf -match '\.(cs|ps1|md|html|json|gitignore)$') {
        $txt = [System.IO.File]::ReadAllText($full)
        foreach ($pat in $badEmails) {
            if ($txt -match $pat) {
                throw "PRIVACY AUDIT FAILED in $rf (matched pattern: $pat)"
            }
        }
    }
}
Write-Host "[release] Privacy audit passed (0 leaks)."

# 4. Ensure repository exists
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$ErrorActionPreference = 'Continue'
$repoCheck = & $gh api "repos/$RepoOwner/$RepoName" 2>$null
$exists = ($LASTEXITCODE -eq 0)
$ErrorActionPreference = 'Stop'

if (-not $exists) {
    Write-Host "[release] Creating public repository $RepoOwner/$RepoName..."
    $createTmp = Join-Path $env:TEMP "pd_create_repo.json"
    $createBody = @{
        name = $RepoName
        description = "PulseDrop — Native C# / WPF YouTube & media downloader with dark glass UI, clickable interactive guide, RU/EN & smart SHA-256 updater"
        homepage = "https://master202p-dev.github.io/$RepoName/"
        private = $false
        auto_init = $true
    } | ConvertTo-Json -Compress
    [System.IO.File]::WriteAllText($createTmp, $createBody, $utf8NoBom)
    & $gh api -X POST "user/repos" --input $createTmp | Out-Null
    Remove-Item $createTmp -Force -ErrorAction SilentlyContinue
    if ($LASTEXITCODE -ne 0) { throw "Failed to create repo" }
    Start-Sleep -Seconds 3
}

# 5. Get parent commit SHA on main
$parentSha = (& $gh api "repos/$RepoOwner/$RepoName/git/ref/heads/main" --jq ".object.sha").Trim()
if ([string]::IsNullOrEmpty($parentSha)) { throw "Could not resolve main branch ref" }

# 6. Upload blobs & build atomic Git Tree
$treeItems = New-Object System.Collections.ArrayList
foreach ($rf in $relFiles) {
    $full = Join-Path $root ($rf -replace '/', '\')
    $bytes = [System.IO.File]::ReadAllBytes($full)
    $b64 = [Convert]::ToBase64String($bytes)
    $blobTmp = Join-Path $env:TEMP "pd_blob.json"
    $blobJson = (@{ content = $b64; encoding = "base64" } | ConvertTo-Json -Compress)
    [System.IO.File]::WriteAllText($blobTmp, $blobJson, $utf8NoBom)
    $blobSha = (& $gh api -X POST "repos/$RepoOwner/$RepoName/git/blobs" --input $blobTmp --jq ".sha").Trim()
    Remove-Item $blobTmp -Force -ErrorAction SilentlyContinue
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrEmpty($blobSha)) { throw "Blob upload failed for $rf" }
    [void]$treeItems.Add(@{ path = $rf; mode = "100644"; type = "blob"; sha = $blobSha })
    Write-Host "[release] Uploaded $rf"
}

$treeTmp = Join-Path $env:TEMP "pd_tree.json"
$treeBody = @{ tree = $treeItems } | ConvertTo-Json -Depth 4 -Compress
[System.IO.File]::WriteAllText($treeTmp, $treeBody, $utf8NoBom)
$treeSha = (& $gh api -X POST "repos/$RepoOwner/$RepoName/git/trees" --input $treeTmp --jq ".sha").Trim()
Remove-Item $treeTmp -Force -ErrorAction SilentlyContinue
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrEmpty($treeSha)) { throw "Tree creation failed" }

# 7. Create commit with anonymous Master202p identity
$commitTmp = Join-Path $env:TEMP "pd_commit.json"
$commitBody = @{
    message = "Release v${Version}: PulseDrop native C# WPF downloader (RU/EN)"
    tree = $treeSha
    parents = @($parentSha)
    author = @{
        name = "Master202p"
        email = "366976373+Master202p-dev@users.noreply.github.com"
    }
    committer = @{
        name = "Master202p"
        email = "366976373+Master202p-dev@users.noreply.github.com"
    }
} | ConvertTo-Json -Depth 4 -Compress
[System.IO.File]::WriteAllText($commitTmp, $commitBody, $utf8NoBom)
$commitSha = (& $gh api -X POST "repos/$RepoOwner/$RepoName/git/commits" --input $commitTmp --jq ".sha").Trim()
Remove-Item $commitTmp -Force -ErrorAction SilentlyContinue
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrEmpty($commitSha)) { throw "Commit creation failed" }

# 8. Move main ref to the new commit
$refTmp = Join-Path $env:TEMP "pd_ref.json"
[System.IO.File]::WriteAllText($refTmp, (@{ sha = $commitSha; force = $false } | ConvertTo-Json -Compress), $utf8NoBom)
& $gh api -X PATCH "repos/$RepoOwner/$RepoName/git/refs/heads/main" --input $refTmp | Out-Null
Remove-Item $refTmp -Force -ErrorAction SilentlyContinue
if ($LASTEXITCODE -ne 0) { throw "Failed to update main ref" }
Write-Host "[release] Pushed commit $commitSha to main!"

# 9. Enable GitHub Pages (main / /docs)
$pagesTmp = Join-Path $env:TEMP "pd_pages.json"
[System.IO.File]::WriteAllText($pagesTmp, (@{ source = @{ branch = "main"; path = "/docs" } } | ConvertTo-Json -Depth 4 -Compress), $utf8NoBom)
$ErrorActionPreference = 'Continue'
& $gh api -X POST "repos/$RepoOwner/$RepoName/pages" --input $pagesTmp 2>$null | Out-Null
if ($LASTEXITCODE -ne 0) {
    & $gh api -X PUT "repos/$RepoOwner/$RepoName/pages" --input $pagesTmp 2>$null | Out-Null
}
$ErrorActionPreference = 'Stop'
Remove-Item $pagesTmp -Force -ErrorAction SilentlyContinue
Write-Host "[release] Configured GitHub Pages (/docs)."

# 10. Create bilingual GitHub Release with binary assets
$notesTmp = Join-Path $env:TEMP "pd_notes.md"
$notes = @"
### Русский
**PulseDrop v$Version** — полировка анимаций, доступности, установщика, главного экрана и сайта.
- **Установщик `PulseDropSetup.exe`**: переключение `RU | EN` во время установки больше не сбрасывает прогресс и не теряет введённый путь; карточки языка поддерживают захват мыши и клавиатуру (`Tab / Enter / Space`)
- **Анимации и физика окна**: учтён системный режим «Уменьшить движение» во всех XAML-шаблонах кнопок; плавные `160 мс` цветовые переходы и мягкое свечение у стеклянных кнопок окна; остановка цикла перетаскивания на закрытии и восстановление размера при потягивании развёрнутой шапки
- **Чище главный экран**: убраны дублирующие входы в «Инструкцию» (боковой ярлык и нижний бейдж), остались аккуратные пункты в верхнем меню и центре
- **Сайт и журнал релизов**: английские скриншоты для всех вкладок (`Main Window`, `Settings`, `Guide`, `Dependencies`), живой перевод очереди демо, очистка таймеров при сбросе и быстром переключении версий, исправлена опечатка «офлайн-пакет»

🌐 [Сайт и журнал обновлений](https://master202p-dev.github.io/$RepoName/) · 📋 [CHANGELOG](https://github.com/$RepoOwner/$RepoName/blob/main/CHANGELOG.md)

---

### English
**PulseDrop v$Version** — motion polish, accessibility fixes, cleaner main window & website upgrades.
- **`PulseDropSetup.exe`**: switching `RU | EN` during install no longer resets progress or overwrites typed paths; language cards add mouse capture and keyboard navigation (`Tab / Enter / Space`)
- **Animations & window physics**: Reduced Motion now applies inside all XAML button templates; smooth `160ms` color transitions and soft hover glow halo on Glass Circles; drag loop stops on window close and maximized titlebars support drag-to-restore
- **Cleaner main window**: removed duplicate Guide entries (right edge pull tab and bottom status badge)
- **Website & changelog**: added English screenshots for every tab (`Main Window`, `Settings`, `Guide`, `Dependencies`), live demo queue translation, timer cleanup on demo reset and rapid version switching

🌐 [Website & Changelog](https://master202p-dev.github.io/$RepoName/?lang=en) · 📋 [CHANGELOG](https://github.com/$RepoOwner/$RepoName/blob/main/CHANGELOG.en.md)
"@
[System.IO.File]::WriteAllText($notesTmp, $notes, $utf8NoBom)

$setupExe = Join-Path $root "dist\PulseDropSetup.exe"
$appExe = Join-Path $root "dist\PulseDrop.exe"
$manifestFile = Join-Path $root "docs\manifest.json"
$tag = "v$Version"

$ErrorActionPreference = 'Continue'
& $gh release view $tag -R "$RepoOwner/$RepoName" 2>$null | Out-Null
$relExists = ($LASTEXITCODE -eq 0)
$ErrorActionPreference = 'Stop'

if ($relExists) {
    & $gh release edit $tag -R "$RepoOwner/$RepoName" --title "PulseDrop $tag" --notes-file $notesTmp
    & $gh release upload $tag $setupExe $appExe $manifestFile -R "$RepoOwner/$RepoName" --clobber
} else {
    & $gh release create $tag $setupExe $appExe $manifestFile -R "$RepoOwner/$RepoName" --title "PulseDrop $tag" --notes-file $notesTmp
}
Remove-Item $notesTmp -Force -ErrorAction SilentlyContinue
if ($LASTEXITCODE -ne 0) { throw "GitHub Release creation failed" }

Write-Host "[release] PUBLISHED SUCCESSFULLY!"
Write-Host "  Repo:    https://github.com/$RepoOwner/$RepoName"
Write-Host "  Pages:   https://master202p-dev.github.io/$RepoName/"
Write-Host "  Release: https://github.com/$RepoOwner/$RepoName/releases/tag/$tag"
