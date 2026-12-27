param(
    [string]$Version = "1.3.0",
    [switch]$CaptureScreenshots
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dist = Join-Path $root "dist"
$src = Join-Path $root "src"
$buildDir = Join-Path $root "build"
$docsDir = Join-Path $root "docs"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"

if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }
New-Item -ItemType Directory -Force -Path $dist | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $docsDir "assets") | Out-Null

# 1. Generate icons if missing
$iconIco = Join-Path $buildDir "icon.ico"
$setupIco = Join-Path $buildDir "setup.ico"
$iconPng = Join-Path $docsDir "assets\icon.png"
if (-not (Test-Path $iconIco) -or -not (Test-Path $setupIco) -or -not (Test-Path $iconPng)) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $buildDir "make-icons.ps1")
    if ($LASTEXITCODE -ne 0) { throw "Icon generation failed" }
}

$refs = @(
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Xml.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.IO.Compression.dll",
    "/r:System.IO.Compression.FileSystem.dll",
    "/r:System.Web.Extensions.dll",
    "/r:$wpfDir\WindowsBase.dll",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\PresentationFramework.dll",
    "/r:$wpfDir\WindowsFormsIntegration.dll",
    "/r:System.Xaml.dll"
)

# 2. Compile PulseDrop.exe
$appExe = Join-Path $dist "PulseDrop.exe"
$appSources = @(
    (Join-Path $src "Lang.cs"),
    (Join-Path $src "Theme.cs"),
    (Join-Path $src "Models.cs"),
    (Join-Path $src "Storage.cs"),
    (Join-Path $src "DwmHelper.cs"),
    (Join-Path $src "SmoothWindowPhysics.cs"),
    (Join-Path $src "UiPrimitives.cs"),
    (Join-Path $src "NativeDialogs.cs"),
    (Join-Path $src "ToolLocator.cs"),
    (Join-Path $src "FeedsService.cs"),
    (Join-Path $src "UpdaterCore.cs"),
    (Join-Path $src "YtDlpService.cs"),
    (Join-Path $src "MainWindow.cs"),
    (Join-Path $src "MainWindow.Modals.cs"),
    (Join-Path $src "Program.cs")
)

Write-Host "[build] Compiling PulseDrop.exe..."
$appArgs = @("/nologo", "/target:winexe", "/optimize+", "/utf8output", "/win32icon:$iconIco", "/resource:$iconPng,icon.png", "/out:$appExe") + $refs + $appSources
& $csc @appArgs
if ($LASTEXITCODE -ne 0) { throw "PulseDrop.exe compilation failed" }

$appHash = (Get-FileHash -Path $appExe -Algorithm SHA256).Hash.ToLowerInvariant()
$appSize = (Get-Item $appExe).Length
Write-Host "[build] PulseDrop.exe ready ($appSize bytes, sha256=$appHash)"

# 3. Generate interim docs/manifest.json for embedding inside Setup
$released = (Get-Date).ToString("yyyy-MM-dd")
$manifestPath = Join-Path $docsDir "manifest.json"
$manifestObj = [ordered]@{
    app = "PulseDrop"
    version = $Version
    released = $released
    siteUrl = "https://Master202p-dev.github.io/PulseDrop/"
    repoUrl = "https://github.com/Master202p-dev/PulseDrop"
    installerUrl = "https://github.com/Master202p-dev/PulseDrop/releases/download/v$Version/PulseDropSetup.exe"
    installerSize = 0
    installerSha256 = ""
    notes = @(
        "Стеклянные кнопки окна 28×28 px справа, переключатель языка перенесён в «Настройки» и определяется автоматически при первом запуске",
        "Разблокирована частота ≥ 144 FPS и добавлена пружинная физика перетаскивания окна Spring Follow (0% CPU в покое)",
        "Полная тактильная реакция кнопок с бликом за курсором и обновлённый установщик PulseDropSetup.exe"
    )
    notes_en = @(
        "28×28 px Glass Circle window controls on the right; language switcher moved into Settings with first-run auto-detection",
        "Unlocked ≥ 144 FPS animation rate and added Spring Follow window drag physics (0% idle CPU)",
        "Full tactile button response with pointer spotlight glare and redesigned PulseDropSetup.exe"
    )
    files = @(
        [ordered]@{
            name = "PulseDrop.exe"
            sha256 = $appHash
            size = $appSize
            url = "https://github.com/Master202p-dev/PulseDrop/releases/download/v$Version/PulseDrop.exe"
            required = $true
        }
    )
    obsoleteFiles = @("PulseDrop.exe.old", "PulseDrop.pdb", "PulseDrop_old.exe", "update.tmp")
    obsoletePatterns = @("PulseDrop_*.exe", "*.pulsedrop.tmp", "*.pulsedrop.part", "*.pulsedrop.bak")
}
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($manifestPath, ($manifestObj | ConvertTo-Json -Depth 6), $utf8NoBom)

# 4. Compile PulseDropSetup.exe (embedding manifest.json + PulseDrop.exe for offline support!)
$setupExe = Join-Path $dist "PulseDropSetup.exe"
$setupSources = @(
    (Join-Path $src "Lang.cs"),
    (Join-Path $src "Theme.cs"),
    (Join-Path $src "Models.cs"),
    (Join-Path $src "Storage.cs"),
    (Join-Path $src "DwmHelper.cs"),
    (Join-Path $src "SmoothWindowPhysics.cs"),
    (Join-Path $src "UiPrimitives.cs"),
    (Join-Path $src "NativeDialogs.cs"),
    (Join-Path $src "UpdaterCore.cs"),
    (Join-Path $src "SetupProgram.cs")
)
Write-Host "[build] Compiling PulseDropSetup.exe..."
$setupArgs = @("/nologo", "/target:winexe", "/optimize+", "/utf8output", "/win32icon:$setupIco", "/resource:$manifestPath,manifest.json", "/resource:$appExe,PulseDrop.exe", "/out:$setupExe") + $refs + $setupSources
& $csc @setupArgs
if ($LASTEXITCODE -ne 0) { throw "PulseDropSetup.exe compilation failed" }

$setupHash = (Get-FileHash -Path $setupExe -Algorithm SHA256).Hash.ToLowerInvariant()
$setupSize = (Get-Item $setupExe).Length
Write-Host "[build] PulseDropSetup.exe ready ($setupSize bytes, sha256=$setupHash)"

# 5. Update final manifest.json with Setup size + SHA-256
$manifestObj.installerSize = $setupSize
$manifestObj.installerSha256 = $setupHash
[System.IO.File]::WriteAllText($manifestPath, ($manifestObj | ConvertTo-Json -Depth 6), $utf8NoBom)
Write-Host "[build] Updated $manifestPath"

# 6. Optional live screenshot capture (saves and restores user settings!)
if ($CaptureScreenshots) {
    $settingsFile = Join-Path $env:APPDATA "PulseDrop\settings.json"
    $backup = if (Test-Path $settingsFile) { [System.IO.File]::ReadAllBytes($settingsFile) } else { $null }
    try {
        Write-Host "[build] Capturing real UI screenshots (RU, EN, Guide)..."
        $shotDir = Join-Path $docsDir "assets"
        $proc = Start-Process -FilePath $appExe -ArgumentList ("--screenshot-out `"$shotDir`"") -PassThru -Wait
        if ($proc.ExitCode -ne 0) { Write-Warning "Screenshot run exited with $($proc.ExitCode)" }
    } finally {
        if ($null -ne $backup) {
            [System.IO.File]::WriteAllBytes($settingsFile, $backup)
        } elseif (Test-Path $settingsFile) {
            Remove-Item $settingsFile -Force -ErrorAction SilentlyContinue
        }
    }
}

Write-Host "[build] Complete!"
