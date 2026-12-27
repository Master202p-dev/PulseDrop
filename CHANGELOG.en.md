> [🇷🇺 Русский](CHANGELOG.md) | 🇬🇧 **English**

# PulseDrop Changelog

## [1.2.0] — 2026-12-27
### Added & Improved
- Complete **Settings**, options popover, console, and guide drawer redesign per macOS guide (`src/UiPrimitives.cs`):
  - **Custom dark-glass `ComboBox`es** with vector chevron & dark rounded dropdown (eliminated harsh white Win32 dropdowns).
  - **Animated iOS-style pill toggle switches** (`#30D158`) replacing default square white `CheckBox`es.
  - **Rounded glass `TextBox` inputs**, concentric radii (`18 / 12 / 10 / 9`), and top specular glass rims.
  - All 5 Settings switches now fit cleanly without scrolling.
- Eliminated bright double gray DWM window border (`GlassFrameThickness = 0`, `DWMWA_BORDER_COLOR`).
- Upgraded vector macOS traffic-light dots: group-hover vector glyphs, tactile press feedback, and inactive gray dimming.
- Interruptible spring animations (button press 80ms / release 360ms spring, sheet modal 290ms spring / close 145ms ease-in), tabular numerals for live counters, horizontal error shake on invalid URL, and `ClientAreaAnimation` (Reduced Motion) support.

## [1.1.1] — 2026-12-26
### Fixed & Improved
- Fixed file-lock error (`process cannot access the file`) while downloading `FFmpeg` / `Deno` / `yt-dlp`: unique temp `.part` filenames, single-flight install guard, and antivirus-safe retries.
- Switched from software `AllowsTransparency` to **hardware-accelerated GPU `WindowChrome` + native DWM rounded corners** — eliminated clipped edges/shadows and resize grip, fixed maximize fit.
- Instant window startup with zero delay and smooth **60/120 FPS animations** with zero software blur lag.

## [1.1.0] — 2026-12-26
### Added
- Full auto-discovery of all 4 app dependencies: **`yt-dlp.exe`**, **`ffmpeg.exe`**, **`ffprobe.exe`**, and **YouTube JS Runtime** (`deno.exe` / `node.exe` / `bun.exe`).
- **Install All Missing** button inside the Components modal — direct HTTPS downloads (including `Deno`) into `%APPDATA%\PulseDrop\bin` with no `winget` or admin rights.
- Automatic `--js-runtimes` flag passed to `yt-dlp` for reliable YouTube JS challenge solving.
- Upgraded **`PulseDropSetup.exe`**: interactive **install folder picker** (`IFileOpenDialog`) plus iOS-style toggles for **Desktop shortcut**, **Start Menu shortcut**, and **Launch after installation**.
- Smooth **macOS-style spring animations**: window & modal sheet entrance, dock-like tab hover magnification, and gliding spotlight ring transitions.

## [1.0.0] — 2026-12-26
### Added
- First public release of native C# / WPF **PulseDrop** (~430 KB, zero Electron or runtime bloat).
- Dark glass interface with animated ambient glows, smooth hover/entrance animations, traffic-light window controls, and **Dark / Light** themes.
- Auto-peeking clickable **Download Guide** banner + right-edge `? Guide` tab + slide-out drawer with 6 interactive spotlight steps.
- Live **`RU | EN`** language switching everywhere (installer, desktop app, website, devlog, and docs).
- Modern Windows folder picker (`IFileOpenDialog`), quick preset dropdown (`Downloads`, `Videos`, `Music`, `Desktop`), and recent folders.
- Deep `yt-dlp.exe` & `ffmpeg.exe` auto-discovery plus 1-click direct HTTPS install into `%APPDATA%\PulseDrop\bin` (no `winget` or UAC).
- Time range trimming, `CC` subtitles, playlist mode, **SponsorBlock**, browser cookies, video preview/format picker, **RSS feeds**, and live console logs `>_`.
- Smart open-source installer & updater (`PulseDropSetup.exe`) with `SHA-256` verification, strict personal file protection, and automated tests (`test-updater.ps1`).
