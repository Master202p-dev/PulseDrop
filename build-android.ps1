# Builds signed PulseDrop.apk (API 24-34, Build-Tools 35, v1+v2+v3) without Android Studio or Gradle!
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$androidDir = Join-Path $root "android"
$dist = Join-Path $root "dist"
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

# 1. Read single-source VERSION (X.Y)
$ver = (Get-Content (Join-Path $root "VERSION") -Raw -Encoding UTF8).Trim()
if ($ver -notmatch '^(\d+)\.(\d)$') {
    throw "Invalid VERSION format: '$ver' (expected X.Y)"
}
$verCode = ([int]$Matches[1]) * 10 + ([int]$Matches[2])
Write-Host "[android] Building PulseDrop v$ver (versionCode=$verCode)..."

# 2. Locate JDK & Android Build-Tools 35 + Platform 34
$java = (Get-Command java -ErrorAction Stop).Source
$javac = (Get-Command javac -ErrorAction Stop).Source
$keytool = Join-Path (Split-Path $java -Parent) "keytool.exe"

$toolchainCandidates = @(
    (Join-Path $env:LOCALAPPDATA "PulseDropToolchain"),
    (Join-Path $env:LOCALAPPDATA "ApkForgeToolchain")
)
$btDir = $null
$platJar = $null
foreach ($tc in $toolchainCandidates) {
    $candBt = Join-Path $tc "build-tools-35\android-15"
    $candJar = Join-Path $tc "platform-34\android-34\android.jar"
    if ((Test-Path (Join-Path $candBt "aapt2.exe")) -and (Test-Path (Join-Path $candBt "lib\d8.jar"))) { $btDir = $candBt }
    if (Test-Path $candJar) { $platJar = $candJar }
}
if (-not $btDir -or -not $platJar) {
    throw "Android Build-Tools 35 or Platform 34 android.jar not found under %LOCALAPPDATA%\PulseDropToolchain or ApkForgeToolchain."
}
$aapt2 = Join-Path $btDir "aapt2.exe"
$d8Jar = Join-Path $btDir "lib\d8.jar"
$zipalign = Join-Path $btDir "zipalign.exe"
$apksignerJar = Join-Path $btDir "lib\apksigner.jar"

# 3. Runtime JS smoke-test (catches TDZ / ReferenceError / missing DOM IDs BEFORE packaging!)
$htmlPath = Join-Path $androidDir "assets\www\index.html"
$htmlRaw = [System.IO.File]::ReadAllText($htmlPath, $utf8NoBom)
if ($htmlRaw -match '\b(confirm|prompt|alert)\s*\(') {
    throw "FORBIDDEN native browser dialog (confirm/prompt/alert) found in android/assets/www/index.html!"
}
$jsMatch = [regex]::Match($htmlRaw, '(?s)<script>(.*?)</script>')
if (-not $jsMatch.Success) { throw "No <script> block in android/assets/www/index.html" }
$idMatches = [regex]::Matches($htmlRaw, 'id="([^"]+)"') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
$testScript = Join-Path $env:TEMP ("pd_android_smoke_" + [Guid]::NewGuid().ToString("N").Substring(0,6) + ".js")
$idsJson = ($idMatches | ConvertTo-Json -Compress)
$smokeJs = @"
const vm = require('vm');
const knownIds = new Set($idsJson);
const els = new Map();
function makeEl(id) {
  return {
    id, hidden: false, value: '', textContent: '', innerHTML: '', placeholder: '',
    options: [{text:''},{text:''},{text:''},{text:''},{text:''}],
    classList: { toggle() {}, add() {}, remove() {} },
    setAttribute() {}, getAttribute() { return ''; },
    querySelectorAll() { return []; },
    closest() { return null; },
    addEventListener() {}
  };
}
const document = {
  documentElement: { lang: 'ru' },
  body: { classList: { toggle() {} } },
  getElementById(id) {
    if (!knownIds.has(id)) throw new Error('MISSING DOM ID: ' + id);
    if (!els.has(id)) els.set(id, makeEl(id));
    return els.get(id);
  }
};
const windowObj = {
  onerror: null,
  document,
  localStorage: { getItem() { return null; }, setItem() {} },
  navigator: { clipboard: { writeText() { return Promise.resolve(); } } },
  setTimeout: () => 1, clearTimeout: () => {},
  PulseDropBridge: {
    getAppInfo: () => JSON.stringify({ version: '$ver', versionCode: $verCode, lang: 'ru', theme: 'dark', quality: '1080p', audioLang: 'auto', sponsorBlock: false, subtitles: false, telemetryEnabled: false, telemetryPromptShown: false }),
    loadQueueJson: () => '[]',
    saveQueueJson() {}, saveSetting() {}, recordAction() {},
    setTelemetryOptIn() {}, getSampleTelemetryJson: () => '{}', getActionLogJson: () => '[]'
  }
};
windowObj.window = windowObj;
vm.runInNewContext($(($jsMatch.Groups[1].Value | ConvertTo-Json)), windowObj, { filename: 'android-index.js' });
console.log('ANDROID_JS_SMOKE_OK ids=' + knownIds.size);
"@
[System.IO.File]::WriteAllText($testScript, $smokeJs, $utf8NoBom)
try {
    & node $testScript
    if ($LASTEXITCODE -ne 0) { throw "Android HTML/JS runtime smoke-test FAILED!" }
} finally {
    Remove-Item $testScript -Force -ErrorAction SilentlyContinue
}

# 4. Sync icon.png & generate 5 mipmap densities (48, 72, 96, 144, 192 px)
$srcIcon = Join-Path $root "docs\assets\icon.png"
$wwwIcon = Join-Path $androidDir "assets\www\icon.png"
Copy-Item $srcIcon $wwwIcon -Force

$densities = [ordered]@{
    "mipmap-mdpi" = 48
    "mipmap-hdpi" = 72
    "mipmap-xhdpi" = 96
    "mipmap-xxhdpi" = 144
    "mipmap-xxxhdpi" = 192
}
$baseImg = [System.Drawing.Image]::FromFile($srcIcon)
try {
    foreach ($d in $densities.GetEnumerator()) {
        $dir = Join-Path $androidDir ("res\" + $d.Key)
        New-Item -ItemType Directory -Force -Path $dir | Out-Null
        $sz = [int]$d.Value
        $bmp = New-Object System.Drawing.Bitmap($sz, $sz)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $g.DrawImage($baseImg, 0, 0, $sz, $sz)
        $g.Dispose()
        $bmp.Save((Join-Path $dir "ic_launcher.png"), [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
    }
} finally {
    $baseImg.Dispose()
}

# 5. Update AndroidManifest versionName & versionCode from VERSION
$manifestXmlPath = Join-Path $androidDir "AndroidManifest.xml"
$manifestXml = [System.IO.File]::ReadAllText($manifestXmlPath, $utf8NoBom)
$manifestXml = [regex]::Replace($manifestXml, 'android:versionCode="\d+"', ('android:versionCode="' + $verCode + '"'))
$manifestXml = [regex]::Replace($manifestXml, 'android:versionName="[^"]+"', ('android:versionName="' + $ver + '"'))
[System.IO.File]::WriteAllText($manifestXmlPath, $manifestXml, $utf8NoBom)

# 6. Prepare isolated temp build directory
$work = Join-Path $env:TEMP ("PulseDrop_ApkBuild_" + [Guid]::NewGuid().ToString("N").Substring(0,6))
New-Item -ItemType Directory -Force -Path $work | Out-Null
New-Item -ItemType Directory -Force -Path $dist | Out-Null

try {
    $resZip = Join-Path $work "res.zip"
    $unaligned = Join-Path $work "unaligned.apk"
    $aligned = Join-Path $work "aligned.apk"
    $classesDir = Join-Path $work "classes"
    $dexDir = Join-Path $work "dex"
    New-Item -ItemType Directory -Force -Path $classesDir, $dexDir | Out-Null

    Write-Host "[android] aapt2 compile & link (NO -A flag)..."
    & $aapt2 compile --dir (Join-Path $androidDir "res") -o $resZip
    if ($LASTEXITCODE -ne 0) { throw "aapt2 compile failed" }
    & $aapt2 link -I $platJar --manifest $manifestXmlPath --min-sdk-version 24 --target-sdk-version 34 --auto-add-overlay -o $unaligned $resZip
    if ($LASTEXITCODE -ne 0) { throw "aapt2 link failed" }

    Write-Host "[android] javac (--release 8)..."
    $javaFiles = Get-ChildItem -Path (Join-Path $androidDir "src") -Recurse -Filter "*.java" | ForEach-Object { $_.FullName }
    & $javac --release 8 -encoding UTF-8 -cp $platJar -d $classesDir @javaFiles
    if ($LASTEXITCODE -ne 0) { throw "javac failed" }

    Write-Host "[android] d8 (Build-Tools 35)..."
    $classFiles = Get-ChildItem -Path $classesDir -Recurse -Filter "*.class" | ForEach-Object { $_.FullName }
    & $java -cp $d8Jar com.android.tools.r8.D8 --release --min-api 24 --lib $platJar --output $dexDir @classFiles
    if ($LASTEXITCODE -ne 0) { throw "d8 failed" }

    Write-Host "[android] Packing classes.dex + assets with POSIX '/' and STORED media..."
    $storedExts = @('.apk', '.png', '.jpg', '.jpeg', '.webp', '.mp3', '.ogg', '.mp4', '.arsc')
    $zip = [System.IO.Compression.ZipFile]::Open($unaligned, [System.IO.Compression.ZipArchiveMode]::Update)
    try {
        # Add classes.dex
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $dexDir "classes.dex"), "classes.dex", [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null

        # Add assets/ with strictly forward slashes '/'
        $assetsRoot = Join-Path $androidDir "assets"
        $assetFiles = Get-ChildItem -Path $assetsRoot -Recurse -File
        foreach ($af in $assetFiles) {
            $rel = $af.FullName.Substring($assetsRoot.Length).TrimStart('\', '/').Replace('\', '/')
            $entryName = "assets/" + $rel
            $ext = $af.Extension.ToLowerInvariant()
            $lvl = if ($storedExts -contains $ext) { [System.IO.Compression.CompressionLevel]::NoCompression } else { [System.IO.Compression.CompressionLevel]::Optimal }
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $af.FullName, $entryName, $lvl) | Out-Null
        }
    } finally {
        $zip.Dispose()
    }

    # STRICT ASSERT: ZERO backslashes inside APK!
    $vz = [System.IO.Compression.ZipFile]::OpenRead($unaligned)
    try {
        $badPaths = $vz.Entries | Where-Object { $_.FullName.Contains('\') }
        if ($badPaths) { throw ("Backslash found in APK entries: " + (($badPaths | ForEach-Object { $_.FullName }) -join ', ')) }
        $arscEntry = $vz.Entries | Where-Object { $_.FullName -eq 'resources.arsc' }
        if (-not $arscEntry) { throw "resources.arsc missing in APK!" }
        Write-Host ("[android] ZIP check OK (entries=" + $vz.Entries.Count + ", backslashes=0)")
    } finally {
        $vz.Dispose()
    }

    Write-Host "[android] zipalign -f -p 4..."
    & $zipalign -f -p 4 $unaligned $aligned
    if ($LASTEXITCODE -ne 0) { throw "zipalign failed" }
    & $zipalign -c -p 4 $aligned
    if ($LASTEXITCODE -ne 0) { throw "zipalign verify failed" }

    # 7. Dedicated PulseDrop release keystore (strictly OUTSIDE Git!)
    $ksDir = Join-Path $env:LOCALAPPDATA "PulseDropToolchain"
    New-Item -ItemType Directory -Force -Path $ksDir | Out-Null
    $ksPath = Join-Path $ksDir "pulsedrop-release.p12"
    $ksPass = "PulseDropLocalKey2026"
    if (-not (Test-Path $ksPath)) {
        Write-Host "[android] Generating dedicated RSA-2048 keystore in $ksPath..."
        $ErrorActionPreference = 'Continue'
        & $keytool -genkeypair -v -storetype PKCS12 -keystore $ksPath -storepass $ksPass -keypass $ksPass -alias pulsedrop -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=PulseDrop, O=Master202p, C=RU" 2>$null
        $ktCode = $LASTEXITCODE
        $ErrorActionPreference = 'Stop'
        if ($ktCode -ne 0) { throw "keytool failed with exit code $ktCode" }
    }

    $finalApk = Join-Path $dist "PulseDrop.apk"
    Write-Host "[android] apksigner sign (v1+v2+v3)..."
    & $java -jar $apksignerJar sign --ks $ksPath --ks-pass "pass:$ksPass" --ks-key-alias pulsedrop --key-pass "pass:$ksPass" --v1-signing-enabled true --v2-signing-enabled true --v3-signing-enabled true --out $finalApk $aligned
    if ($LASTEXITCODE -ne 0) { throw "apksigner sign failed" }

    Write-Host "[android] Verifying signature & badging..."
    & $java -jar $apksignerJar verify --verbose --min-sdk-version 24 $finalApk
    if ($LASTEXITCODE -ne 0) { throw "apksigner verify failed" }
    & $aapt2 dump badging $finalApk | Select-String -Pattern '^(package:|sdkVersion:|targetSdkVersion:|application-label:|application-icon-)'

    $apkSize = (Get-Item $finalApk).Length
    $apkHash = (Get-FileHash -Path $finalApk -Algorithm SHA256).Hash.ToLowerInvariant()
    Write-Host "[android] PulseDrop.apk READY ($apkSize bytes, sha256=$apkHash)" -ForegroundColor Green
} finally {
    if (Test-Path $work) { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
}
