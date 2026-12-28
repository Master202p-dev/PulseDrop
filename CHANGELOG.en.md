> [🇷🇺 Русский](CHANGELOG.md) | 🇬🇧 **English**

# PulseDrop Changelog

## [1.4] — 2026-12-28
### Fixed & Improved
- **YouTube audio track language selection (`YtDlpService.cs`, Settings & `⋯` popover)**: fixed downloads picking English audio or AI auto-dubs instead of Russian tracks. **`Auto (region)`** prioritizes `[language^=ru]` → `[format_note*=original]` → `bestaudio` and passes `--extractor-args "youtube:lang=ru"` for RU users. Choose `Auto`, `Russian (ru)`, `Original track`, `English (en)`, or `yt-dlp default` globally or per download.
- **Rock-solid `Updates` button & atomic updater (`UpdaterCore.cs`, `SetupProgram.cs`, `MainWindow.Modals.cs`)**: 6-state status button with zero width jitter, no-cache `manifest.json` fetch, numeric version comparison with downgrade protection, strict `/vX.Y/` tag validation across all URLs, `2.5×` disk space check, isolated temp `PulseDropSetup.exe` download with live `%` and instant `Abort()`, `--update --dir --pid --target-ver --lang` handoff, full `.staging` + `SwapWithRollback` recovery on file lock, and final `SHA-256` + `FileVersionInfo` verification (`test-updater.ps1` — 10 tests).
- **GPU `Funnel Warp` & strictly 1:1 dragging (`FunnelWindowAnimator.cs`)**: replaced legacy spring-drag with zero-lag native `DragMove()` and added GPU `Viewport3D` `Funnel Warp` (`380ms`) for open, minimize, and restore transitions in both `PulseDrop.exe` and `PulseDropSetup.exe`.
- **Safe 160ms GPU cross-fade on Glass Circles & idle CPU savings**: switched Glass Circle hover from `ColorAnimation` to GPU `Opacity` cross-fade layers with soft hover halo; ambient background orbs pause automatically when minimized or under Reduced Motion.
- **Unified `X.Y` versioning**: added single-source `VERSION` (`1.4`), `bump-version.ps1` (`1.9 → 2.0`), build-time `src/VersionInfo.g.cs` generation in `build.ps1`, expanded `test-updater.ps1` to 13 checks, and raised website muted label contrast to `5.75:1`.
- **Opt-In anonymous diagnostics**: strictly off by default (`0` requests and `0` files when disabled). Added open-source PII scrubber (`TelemetryScrubber.cs`, `TelemetryClient.cs`), installer toggle, first-run consent prompt, JSON/log viewer in Settings, and manual `/sendlogs` / `--send-logs`.
- **Android companion (`PulseDrop.apk`)**: lightweight signed APK (`minSdk 24`, `targetSdk 34`, `v1+v2+v3`, ~241 KB) built without Android Studio via `build-android.ps1`. Handles Share Intents, downloads direct media URLs via `DownloadManager`, and builds `yt-dlp` commands prioritizing Russian/regional audio.

## [1.3.1] — 2026-12-27
### Fixed & Improved
- **Installer (`PulseDropSetup.exe`)**: switching `RU | EN` during installation updates texts in-place without resetting progress; manually typed install path is preserved across language changes; language cards now include `CaptureMouse`, keyboard focus ring, and `Tab / Enter / Space` activation.
- **Animations & window physics (`UiPrimitives.cs`, `SmoothWindowPhysics.cs`)**: Reduced Motion (`ClientAreaAnimation`) now applies inside all XAML button templates; Glass Circle window buttons now animate color smoothly over `160ms` with a soft hover glow halo; drag loop stops on `Closed`, and maximized titlebars support drag-to-restore.
- **Cleaner main window**: removed duplicate Guide entry points (right edge pull tab and bottom pulsing status badge), leaving the top menu, center button, optional startup banner, and `F1`.
- **Website (`docs/index.html`)**: added English screenshots for every tab (`Main Window`, `Settings`, `Guide`, `Dependencies`), live translation of seeded demo queue rows on `RU ↔ EN` switch, interval cleanup on demo reset (`×`) and timeout cancellation on rapid version clicks.

## [1.3.0] — 2026-12-27
### Added & Improved
- **Glass Circle window controls (`28×28 px`) on the right** (`−`, `⤢`, `×`): crisp vector glyphs, colored hover glow (`#FEBC2E` / `#28C840` / `#FF5F57`), tactile press squeeze (`0.88`), and inactive window dimming (`0.45`).
- **Language switcher moved into Settings**: cleaner main window header with a glass **`Русский | English`** segmented switch inside Settings that instantly re-translates the open dialog without losing unsaved edits; first run auto-detects system UI language.
- **≥ 144 FPS spring window physics** (`src/SmoothWindowPhysics.cs`): unlocked monitor refresh rate and **Spring Follow** window dragging with `0%` idle CPU usage.
- **Five-phase tactile button response**: pointer spotlight glare, specular top rim, `75ms` press squeeze, `BackEase` spring release, and smooth window open/minimize/close lifecycle transitions.
- **Redesigned `PulseDropSetup.exe`**: large glass language cards on Step 1 synced 2-way with a compact `RU | EN` segmented switch in the header.
- **Rebuilt website & release history**: interactive demo with right-side Glass Circles, animated folder-revision simulation, and clean master-detail changelog with `#vX.Y.Z` direct links.

## [1.2.0] — 2026-12-27
### Added & Improved
- Complete **Settings**, options popover, console, and guide drawer redesign (`src/UiPrimitives.cs`):
  - **Custom dark-glass `ComboBox`es** with vector chevron & dark rounded dropdowns.
  - **Smooth animated pill toggle switches** (`#30D158`) replacing default square white `CheckBox`es.
  - **Rounded glass `TextBox` inputs**, concentric radii (`18 / 12 / 10 / 9`), and top specular glass rims.
  - All 5 Settings switches fit cleanly without scrolling.
- Eliminated bright double gray DWM window border (`GlassFrameThickness = 0`, `DWMWA_BORDER_COLOR`).
- Refined vector window control buttons with hover glyphs, spring press feedback, and inactive dimming.
- Interruptible spring animations, tabular numerals for live counters, horizontal error shake on invalid URL, and Reduced Motion support.

## [1.1.1] — 2026-12-26
### Fixed & Improved
- Fixed file-lock error (`process cannot access the file`) while downloading `FFmpeg` / `Deno` / `yt-dlp`: unique temp `.part` filenames, single-flight install guard, and antivirus-safe retries.
- Switched from software `AllowsTransparency` to **hardware-accelerated GPU `WindowChrome` + native DWM rounded corners** — eliminated clipped edges/shadows and resize grip, fixed maximize fit.
- Instant window startup with zero delay and consistent hardware-accelerated rendering.

## [1.1.0] — 2026-12-26
### Added
- Full auto-discovery of all 4 app dependencies: **`yt-dlp.exe`**, **`ffmpeg.exe`**, **`ffprobe.exe`**, and **YouTube JS Runtime** (`deno.exe` / `node.exe` / `bun.exe`).
- **Install All Missing** button inside the Components modal — direct HTTPS downloads (including `Deno`) into `%APPDATA%\PulseDrop\bin` with no `winget` or admin rights.
- Automatic `--js-runtimes` flag passed to `yt-dlp` for reliable YouTube JS challenge solving.
- Upgraded **`PulseDropSetup.exe`**: interactive **install folder picker** (`IFileOpenDialog`) plus toggles for **Desktop shortcut**, **Start Menu shortcut**, and **Launch after installation**.
- Smooth spring animations for window and modal transitions, tab hover magnification, and gliding spotlight ring.

## [1.0.0] — 2026-12-26
### Added
- First public release of native C# / WPF **PulseDrop** (zero Electron or runtime bloat).
- Dark glass interface with subtle ambient glows, smooth hover/entrance animations, and **Dark / Light** themes.
- Auto-peeking clickable **Download Guide** banner + right-edge `? Guide` tab + slide-out drawer with 6 interactive spotlight steps.
- Live **`RU | EN`** language switching everywhere (installer, desktop app, website, changelog, and docs).
- Modern Windows folder picker (`IFileOpenDialog`), quick preset dropdown (`Downloads`, `Videos`, `Music`, `Desktop`), and recent folders.
- Deep `yt-dlp.exe` & `ffmpeg.exe` auto-discovery plus 1-click direct HTTPS install into `%APPDATA%\PulseDrop\bin` (no `winget` or UAC).
- Time range trimming, `CC` subtitles, playlist mode, **SponsorBlock**, browser cookies, video preview/format picker, **RSS feeds**, and live console logs `>_`.
- Smart open-source installer & updater (`PulseDropSetup.exe`) with `SHA-256` verification, strict personal file protection, and automated tests (`test-updater.ps1`).
