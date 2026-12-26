> 🇷🇺 **Русский** | [🇬🇧 English](README.en.md)

<div align="center">
  <img src="docs/assets/icon.png" width="96" alt="PulseDrop icon" />
  <h1>PulseDrop</h1>
  <p><strong>Быстрый и красивый нативный загрузчик видео и аудио (C# / WPF) для YouTube и 1000+ сайтов.</strong></p>
  <p>
    <a href="https://master202p-dev.github.io/PulseDrop/"><strong>Сайт проекта и влог обновлений</strong></a> ·
    <a href="https://github.com/Master202p-dev/PulseDrop/releases/latest"><strong>Скачать PulseDrop v1.0.0</strong></a> ·
    <a href="CHANGELOG.md">История версий</a>
  </p>
  <img src="docs/assets/preview-app.png" alt="PulseDrop preview" width="880" />
</div>

## ✨ Возможности

- **Нативный C# / WPF (.NET Framework 4.8)** — лёгкий бинарник (~430 КБ), работает «из коробки» на Windows 10/11 без установки рантайма и без Electron.
- **Эстетика Apple + тёмное стекло с неоновыми акцентами** — плавные фоновые свечения, анимации наведения и переходов, кнопки-«светофор», живые темы **Тёмная / Светлая**.
- **Полная локализация RU / EN на лету** — переключатель `RU | EN` в шапке мгновенно переводит весь интерфейс без перезапуска.
- **Вылазящая кликабельная плашка с инструкцией** — при запуске снизу справа выезжает плашка «Инструкция по скачиванию»; клик открывает выдвижную панель с 6 шагами, которые неоновой рамкой подсвечивают нужные кнопки прямо над панелью.
- **Удобный выбор папки** — современный системный диалог Windows (`IFileOpenDialog`), раскрывающийся список быстрых папок (`Загрузки`, `Видео`, `Музыка`, `Рабочий стол`), недавние папки и открытие в Проводнике в 1 клик.
- **Все возможности `yt-dlp` и `FFmpeg`**:
  - видео до **4K** (`best`, `2160p`, `1440p`, `1080p`, `720p`, `480p`, `360p`) и контейнеры `MP4 / MKV / WebM`;
  - извлечение аудио (`MP3`, `M4A`, `WAV`, `FLAC`) с выбором битрейта;
  - обрезка по таймкодам, субтитры `CC`, режим плейлиста, сохранение обложки;
  - **SponsorBlock**, **cookies браузера**, предпросмотр и выбор формата, **RSS-подписки** и живая **консоль логов** `>_`.
- **Надёжная работа на любом ПК** — глубокий автопоиск `yt-dlp.exe` и `ffmpeg.exe` (рядом с `.exe`, `%APPDATA%\PulseDrop\bin`, `PATH`, реестр Windows, WinGet/Scoop/Chocolatey) и **прямая загрузка по HTTPS в 1 клик без `winget` и UAC**.
- **Умный open-source установщик (`PulseDropSetup.exe`)** — выбор языка `RU | EN` на первом экране, онлайн/офлайн манифест, проверка `SHA-256` и защита личных файлов.

## 🚀 Установка

1. Скачайте **`PulseDropSetup.exe`** (или портативный **`PulseDrop.exe`**) со страницы [Releases](https://github.com/Master202p-dev/PulseDrop/releases/latest) или с [сайта проекта](https://master202p-dev.github.io/PulseDrop/).
2. Выберите язык (**Русский** / **English**) и нажмите **«Установить и запустить»**.
3. Если на ПК нет `yt-dlp` или `FFmpeg`, нажмите на индикатор в правом верхнем углу или внизу — приложение скачает их напрямую по HTTPS в `%APPDATA%\PulseDrop\bin`.

## 🛠 Сборка из исходников

Не нужны ни Visual Studio, ни Node.js — используется встроенный компилятор `csc.exe` из Windows:

```powershell
.\build.ps1
.\test-updater.ps1
```

Готовые файлы появятся в `dist\PulseDrop.exe` и `dist\PulseDropSetup.exe`.

## 📄 Лицензия

[MIT](LICENSE) · Автор: `Master202p`
