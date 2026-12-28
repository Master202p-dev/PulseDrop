> [🇷🇺 Русский](README.md) | 🇬🇧 **English**

<div align="center">
  <img src="docs/assets/icon.png" width="96" alt="PulseDrop icon" />
  <h1>PulseDrop</h1>
  <p><strong>Fast, crisp native C# / WPF video &amp; audio downloader for YouTube and 1000+ sites.</strong></p>
  <p>
    <a href="https://master202p-dev.github.io/PulseDrop/?lang=en"><strong>Project Website &amp; Changelog</strong></a> ·
    <a href="https://github.com/Master202p-dev/PulseDrop/releases/latest"><strong>Download PulseDrop v1.4</strong></a> ·
    <a href="CHANGELOG.en.md">Changelog</a>
  </p>
  <img src="docs/assets/preview-app-en.png" alt="PulseDrop English preview" width="880" />
</div>

## ✨ Features

- **Native C# / WPF (.NET Framework 4.8)** — tiny standalone executable (~523 KB), runs out of the box on Windows 10/11 with zero runtime downloads and no Electron bloat.
- **Dark matte glass, Funnel Warp &amp; 1:1 dragging** — `28×28 px` Glass Circle window controls on the right with smooth `160ms` GPU cross-fade, `Funnel Warp` open/minimize/restore transitions, zero-lag native dragging, and live **Dark / Light** themes.
- **Smart YouTube audio track selection** — prioritizes your regional/Russian audio track or the original voice over unwanted AI dubs; configurable in Settings and the quick `⋯` menu.
- **Live RU / EN localization** — first-run system language auto-detection plus a glass **`Русский | English`** segmented switch in Settings that re-translates open dialogs instantly.
- **Pop-up clickable Download Guide** — an animated banner slides up on startup; clicking it (or the right-edge `? Guide` tab / `F1`) opens a frosted slide-out drawer docked below the toolbar, spotlighting the exact button for every step.
- **Enhanced Folder Picker** — modern native Windows `IFileOpenDialog` picker, quick presets (`Downloads`, `Videos`, `Music`, `Desktop`), recent folders dropdown, and 1-click Reveal in Explorer.
- **Full `yt-dlp` &amp; `FFmpeg` power**:
  - Video up to **4K** (`best`, `2160p`, `1440p`, `1080p`, `720p`, `480p`, `360p`) in `MP4 / MKV / WebM`;
  - Audio extraction (`MP3`, `M4A`, `WAV`, `FLAC`) with selectable bitrate;
  - Time range trimming, `CC` subtitles, playlist mode, thumbnail saving;
  - **SponsorBlock**, **browser cookies**, video preview &amp; format picker, **RSS feeds**, and live **console logs** `>_`.
- **Works on any Windows PC** — deep auto-discovery of **all 4 dependencies** (`yt-dlp.exe`, `ffmpeg.exe`, `ffprobe.exe`, and YouTube JS Runtime `deno`/`node`/`bun` with automatic `--js-runtimes`) plus **1-click Install All Missing** over HTTPS with no `winget` or admin rights.
- **Smart open-source installer (`PulseDropSetup.exe`)** — glass language cards synced 2-way with a compact header `RU | EN` switcher, **install folder picker**, toggles for **Desktop / Start Menu shortcuts** and **launch after install**, `SHA-256` verification, and strict protection for personal files.

## 🚀 Installation

1. Download **`PulseDropSetup.exe`** (or portable **`PulseDrop.exe`**) from [Releases](https://github.com/Master202p-dev/PulseDrop/releases/latest) or the [project website](https://master202p-dev.github.io/PulseDrop/?lang=en).
2. Choose your language (**Русский** / **English**) and click **Install &amp; Launch**.
3. If `yt-dlp` or `FFmpeg` is missing, click the top-right status indicator to install them directly over HTTPS into `%APPDATA%\PulseDrop\bin`.

## 🛠 Build from Source

Zero Visual Studio or Node.js required — builds directly with Windows' built-in `csc.exe`:

```powershell
.\build.ps1
.\test-updater.ps1
```

Outputs are written to `dist\PulseDrop.exe` and `dist\PulseDropSetup.exe`.

## 📱 Android Companion (`PulseDrop.apk`)

Lightweight signed Android app (`minSdk 24`, Android 7–16+, `v1+v2+v3`, ~241 KB) built without Android Studio via `.\build-android.ps1`.
- Accepts links directly from the system **Share → PulseDrop** sheet.
- Downloads direct media URLs (`.mp4`, `.mp3`, `.webm`, `.png`, etc.) straight into `Downloads/PulseDrop`.
- Builds ready-to-run `yt-dlp` commands with your selected quality and audio track language for YouTube links (Termux / PC).

## 🔒 Privacy &amp; Anonymous Diagnostics (Opt-In)

Diagnostics are **off by default (Opt-In)**. You may voluntarily enable them in the installer, on first launch, or inside Settings — and disable them anytime (turning them off immediately wipes local pending queues and action logs).
- **Sent only when enabled:** app version (`X.Y`), Windows/Android version, language, exception type &amp; scrubbed stack trace, operation timing, tool versions (`yt-dlp`, `ffmpeg`, `node`/`deno`), anonymized action breadcrumbs (15 lines on events, up to 60 on `/sendlogs` / `--send-logs`), process RAM, and free disk GB.
- **Never sent:** file names or contents, URLs/links, full user paths, IP addresses, HWID, PC name, email, or clipboard contents.
- Full scrubber &amp; client code is open source in `src/TelemetryScrubber.cs`, `src/TelemetryClient.cs`, and `android/src/dev/master202p/pulsedrop/TelemetryClient.java`.

## 📄 License

[MIT](LICENSE) · Author: `Master202p`
