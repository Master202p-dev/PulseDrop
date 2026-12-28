using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace PulseDrop
{
    public class YtDlpService
    {
        private static readonly Regex AnsiRe = new Regex(@"\x1B\[[0-9;]*[mK]", RegexOptions.Compiled);
        private static readonly Regex TimeRe = new Regex(@"^\d{1,2}(:\d{1,2}){0,2}(\.\d+)?$", RegexOptions.Compiled);
        private static readonly HashSet<string> AllowedAudio = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "mp3", "m4a", "wav", "flac", "opus" };
        private static readonly HashSet<string> AllowedContainers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "mp4", "mkv", "webm" };
        private static readonly HashSet<string> AllowedCookies = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "none", "edge", "chrome", "firefox", "brave", "opera", "vivaldi", "chromium" };

        private readonly object _lock = new object();
        private readonly Dictionary<string, Process> _running = new Dictionary<string, Process>();
        private readonly Queue<DownloadTask> _queue = new Queue<DownloadTask>();
        private readonly AutoResetEvent _signal = new AutoResetEvent(false);
        private int _activeWorkers;
        private bool _stopped;

        public ToolStatus Tools { get; private set; }
        public AppSettings Settings { get; set; }

        public event Action<DownloadTask> TaskUpdated;
        public event Action<LogEntry> LogAdded;
        public event Action<ToolStatus> ToolsUpdated;

        public YtDlpService(AppSettings settings)
        {
            Settings = settings;
            Tools = new ToolStatus();
            for (int i = 0; i < 4; i++)
            {
                Thread t = new Thread(WorkerLoop);
                t.IsBackground = true;
                t.Start();
            }
        }

        public ToolStatus RefreshTools()
        {
            ToolStatus st = ToolLocator.Detect();
            Tools = st;
            Action<ToolStatus> handler = ToolsUpdated;
            if (handler != null) handler(st);
            return st;
        }

        public void StopAll()
        {
            _stopped = true;
            _signal.Set();
            lock (_lock)
            {
                foreach (KeyValuePair<string, Process> kv in _running)
                {
                    try
                    {
                        if (!kv.Value.HasExited) kv.Value.Kill();
                    }
                    catch { }
                }
                _running.Clear();
            }
        }

        public void Log(string msg, string level)
        {
            LogEntry entry = new LogEntry();
            entry.Time = DateTime.Now.ToString("HH:mm:ss");
            entry.Level = level ?? "info";
            entry.Message = msg ?? "";
            Action<LogEntry> handler = LogAdded;
            if (handler != null) handler(entry);
        }

        public static bool IsValidUrl(string url)
        {
            Uri uri;
            return Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out uri) &&
                   (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }

        public bool HasEnoughDiskSpace(string dir, out string warning)
        {
            warning = "";
            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(dir));
                if (!string.IsNullOrEmpty(root))
                {
                    DriveInfo di = new DriveInfo(root);
                    if (di.IsReady && di.AvailableFreeSpace < 200L * 1024L * 1024L)
                    {
                        warning = Loc.T(
                            "На диске " + root + " осталось менее 200 МБ (" + Loc.FormatBytes(di.AvailableFreeSpace) + ")",
                            "Less than 200 MB free on " + root + " (" + Loc.FormatBytes(di.AvailableFreeSpace) + ")"
                        );
                        return false;
                    }
                }
            }
            catch { }
            return true;
        }

        public void Enqueue(DownloadTask task)
        {
            task.Status = "queued";
            task.StatusText = Loc.T("В очереди...", "Queued...");
            task.Error = "";
            Emit(task);
            lock (_lock)
            {
                _queue.Enqueue(task);
            }
            Log(Loc.T("Добавлено в очередь: ", "Queued: ") + task.Url + " (" + task.Quality + ")", "info");
            _signal.Set();
        }

        public void Cancel(DownloadTask task)
        {
            if (task == null) return;
            task.Status = "cancelled";
            task.StatusText = Loc.T("Отменено", "Cancelled");
            task.Speed = "";
            task.Eta = "";

            Process proc = null;
            lock (_lock)
            {
                if (_running.ContainsKey(task.Id))
                {
                    proc = _running[task.Id];
                }
            }
            if (proc != null)
            {
                try
                {
                    if (!proc.HasExited) proc.Kill();
                }
                catch { }
            }
            CleanupTempFiles(task);
            Emit(task);
            Log(Loc.T("Загрузка отменена: ", "Cancelled: ") + task.Title, "warn");
        }

        private void CleanupTempFiles(DownloadTask task)
        {
            try
            {
                if (string.IsNullOrEmpty(task.DownloadDir) || !Directory.Exists(task.DownloadDir)) return;
                string vidId = ExtractVideoId(task.Url);
                if (string.IsNullOrEmpty(vidId)) return;
                string[] tempFiles = Directory.GetFiles(task.DownloadDir);
                foreach (string f in tempFiles)
                {
                    string name = Path.GetFileName(f);
                    if (name.IndexOf(vidId, StringComparison.OrdinalIgnoreCase) >= 0 &&
                        (name.EndsWith(".part", StringComparison.OrdinalIgnoreCase) ||
                         name.EndsWith(".ytdl", StringComparison.OrdinalIgnoreCase)))
                    {
                        try { File.Delete(f); } catch { }
                    }
                }
            }
            catch { }
        }

        private static string ExtractVideoId(string url)
        {
            Match m = Regex.Match(url ?? "", @"(?:v=|youtu\.be/|shorts/)([\w-]{11})");
            return m.Success ? m.Groups[1].Value : "";
        }

        private void WorkerLoop()
        {
            while (!_stopped)
            {
                DownloadTask next = null;
                lock (_lock)
                {
                    if (_queue.Count > 0 && _activeWorkers < Math.Max(1, Settings.MaxConcurrent))
                    {
                        next = _queue.Dequeue();
                        if (next.Status != "cancelled")
                            _activeWorkers++;
                        else
                            next = null;
                    }
                }
                if (next == null)
                {
                    _signal.WaitOne(400);
                    continue;
                }
                try
                {
                    RunTask(next);
                }
                catch (Exception ex)
                {
                    next.Status = "error";
                    next.StatusText = Loc.T("Ошибка", "Error");
                    next.Error = ex.Message;
                    Emit(next);
                    Log(ex.Message, "error");
                }
                finally
                {
                    lock (_lock)
                    {
                        _activeWorkers = Math.Max(0, _activeWorkers - 1);
                    }
                    _signal.Set();
                }
            }
        }

        private string BuildArguments(DownloadTask task)
        {
            string outDir = string.IsNullOrEmpty(task.DownloadDir) ? Settings.DownloadDir : task.DownloadDir;
            if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
            string tmpl = string.IsNullOrEmpty(Settings.FilenameTemplate) ? "%(title).150s [%(id)s].%(ext)s" : Settings.FilenameTemplate;
            string outPath = Path.Combine(outDir, tmpl);

            string quality = (task.Quality ?? "1080p").Trim().ToLowerInvariant();
            string container = AllowedContainers.Contains(task.Container ?? "") ? task.Container.ToLowerInvariant() : "mp4";
            string audioLang = string.IsNullOrEmpty(task.AudioLang) ? (Settings.AudioLang ?? "auto") : task.AudioLang;
            string effAudioLang = ResolveEffectiveAudioLang(audioLang);
            bool isAudio = AllowedAudio.Contains(quality);
            task.IsAudio = isAudio;

            string fmtSpec = BuildFormatSelector(quality, container, audioLang);
            if (!string.IsNullOrEmpty(task.FormatId) && Regex.IsMatch(task.FormatId, @"^[\w+./-]+$"))
                fmtSpec = (isAudio || task.FormatId.IndexOf('+') >= 0) ? task.FormatId : (task.FormatId + "+" + BuildAudioExpr(effAudioLang, false) + "/" + task.FormatId);

            List<string> args = new List<string>();
            args.Add("--no-quiet");
            args.Add("--newline");
            args.Add("--progress");
            args.Add("--no-warnings");
            args.Add("--no-color");
            args.Add("--ignore-errors");
            args.Add("--windows-filenames");
            args.Add("--encoding"); args.Add("utf-8");
            args.Add("--output"); args.Add(outPath);
            args.Add("--format"); args.Add(fmtSpec);
            args.Add("--print"); args.Add("before_dl:[META]|%(id)s|%(title)s|%(uploader)s|%(duration_string)s|%(thumbnail)s|%(webpage_url)s");
            args.Add("--print"); args.Add("after_move:[FILE]|%(filepath)s");
            args.Add("--progress-template"); args.Add("download:[PD]|%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s|%(progress._total_bytes_str)s|%(progress._downloaded_bytes_str)s|%(progress.status)s");

            bool hasCustomExtArgs = !string.IsNullOrEmpty(Settings.CustomArgs) &&
                Settings.CustomArgs.IndexOf("--extractor-args", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!hasCustomExtArgs && !string.IsNullOrEmpty(effAudioLang) && effAudioLang != "original")
            {
                args.Add("--extractor-args");
                args.Add("youtube:lang=" + effAudioLang);
            }

            if (Tools.FfmpegReady)
            {
                args.Add("--ffmpeg-location");
                args.Add(Path.GetDirectoryName(Tools.FfmpegPath));
            }
            if (Tools.JsRuntimeReady && !string.IsNullOrEmpty(Tools.JsRuntimeName))
            {
                args.Add("--js-runtimes");
                args.Add(Tools.JsRuntimeName + ":" + Tools.JsRuntimePath);
            }
            string effInfoLang = ResolveEffectiveAudioLang(Settings.AudioLang);
            if (!string.IsNullOrEmpty(effInfoLang) && effInfoLang != "original")
            {
                args.Add("--extractor-args");
                args.Add("youtube:lang=" + effInfoLang);
            }

            if (isAudio)
            {
                string bitrate = string.IsNullOrEmpty(Settings.AudioBitrate) ? "320" : Settings.AudioBitrate;
                args.Add("-x");
                args.Add("--audio-format"); args.Add(quality);
                args.Add("--audio-quality"); args.Add((quality == "mp3" || quality == "m4a" || quality == "opus") ? (bitrate + "K") : "0");
            }
            else
            {
                args.Add("--merge-output-format");
                args.Add(container);
            }

            args.Add(task.PlaylistMode ? "--yes-playlist" : "--no-playlist");

            if (task.Subtitles)
            {
                string langs = string.IsNullOrEmpty(Settings.SubtitleLangs) ? "ru,en,ru-orig" : Settings.SubtitleLangs;
                langs = Regex.Replace(langs, @"[^a-zA-Z0-9,\-_.*]", "");
                if (string.IsNullOrEmpty(langs)) langs = "ru,en";
                args.Add("--write-subs");
                args.Add("--write-auto-subs");
                args.Add("--sub-langs"); args.Add(langs);
                args.Add("--sub-format"); args.Add("srt/vtt/best");
                if (!isAudio) args.Add("--embed-subs");
            }

            if (task.EmbedThumbnail && Tools.FfmpegReady && quality != "wav")
                args.Add("--embed-thumbnail");
            if (task.SaveThumbnail)
                args.Add("--write-thumbnail");
            if (task.EmbedMetadata && Tools.FfmpegReady)
                args.Add("--embed-metadata");
            if (task.SponsorBlockRemove)
            {
                args.Add("--sponsorblock-remove");
                args.Add("sponsor,intro,outro,selfpromo");
            }

            string ts = (task.TrimStart ?? "").Trim();
            string te = (task.TrimEnd ?? "").Trim();
            if (!string.IsNullOrEmpty(ts) || !string.IsNullOrEmpty(te))
            {
                bool sOk = string.IsNullOrEmpty(ts) || TimeRe.IsMatch(ts);
                bool eOk = string.IsNullOrEmpty(te) || TimeRe.IsMatch(te);
                if (sOk && eOk)
                {
                    args.Add("--download-sections");
                    args.Add("*" + (string.IsNullOrEmpty(ts) ? "0" : ts) + "-" + (string.IsNullOrEmpty(te) ? "inf" : te));
                    args.Add("--force-keyframes-at-cuts");
                }
            }

            string ck = (task.CookiesBrowser ?? "none").Trim().ToLowerInvariant();
            if (AllowedCookies.Contains(ck) && ck != "none")
            {
                args.Add("--cookies-from-browser");
                args.Add(ck);
            }

            if (!string.IsNullOrEmpty(Settings.CustomArgs))
            {
                string[] extra = SplitArgs(Settings.CustomArgs);
                foreach (string a in extra)
                    args.Add(a);
            }

            args.Add("--");
            args.Add(task.Url);
            return JoinArgs(args);
        }

        public static string ResolveEffectiveAudioLang(string audioLang)
        {
            string raw = (audioLang ?? "auto").Trim().ToLowerInvariant();
            if (raw == "default") return "";
            if (raw == "original") return "original";
            if (raw == "auto" || string.IsNullOrEmpty(raw))
            {
                if (!Loc.IsEn) return "ru";
                try
                {
                    if (string.Equals(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, "ru", StringComparison.OrdinalIgnoreCase))
                        return "ru";
                }
                catch { }
                return "en";
            }
            if (Regex.IsMatch(raw, "^[a-z]{2,3}$")) return raw;
            return "";
        }

        private static string BuildAudioExpr(string effLang, bool preferM4a)
        {
            if (string.IsNullOrEmpty(effLang))
                return preferM4a ? "(bestaudio[ext=m4a]/bestaudio)" : "bestaudio";
            if (effLang == "original")
            {
                return preferM4a
                    ? "(bestaudio[format_note*=original][ext=m4a]/bestaudio[format_note*=original]/bestaudio[ext=m4a]/bestaudio)"
                    : "(bestaudio[format_note*=original]/bestaudio)";
            }
            return preferM4a
                ? string.Format("(bestaudio[language^={0}][ext=m4a]/bestaudio[language^={0}]/bestaudio[format_note*=original][ext=m4a]/bestaudio[format_note*=original]/bestaudio[ext=m4a]/bestaudio)", effLang)
                : string.Format("(bestaudio[language^={0}]/bestaudio[format_note*=original]/bestaudio)", effLang);
        }

        public static string BuildFormatSelector(string quality, string container, string audioLang)
        {
            string q = (quality ?? "1080p").Trim().ToLowerInvariant();
            string c = (container ?? "mp4").Trim().ToLowerInvariant();
            string eff = ResolveEffectiveAudioLang(audioLang);

            if (AllowedAudio.Contains(q))
            {
                if (string.IsNullOrEmpty(eff)) return "bestaudio/best";
                if (eff == "original") return "bestaudio[format_note*=original]/bestaudio/best";
                return string.Format("bestaudio[language^={0}]/bestaudio[format_note*=original]/bestaudio/best", eff);
            }

            string audioAny = BuildAudioExpr(eff, false);
            if (q == "best") return "bestvideo+" + audioAny + "/best";

            Match m = Regex.Match(q, @"^(\d{3,4})p?$");
            if (m.Success)
            {
                int h = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                if (c == "mp4")
                {
                    string audioM4a = BuildAudioExpr(eff, true);
                    return string.Format("bestvideo[height<={0}][ext=mp4]+{1}/bestvideo[height<={0}]+{2}/best[height<={0}]/best", h, audioM4a, audioAny);
                }
                return string.Format("bestvideo[height<={0}]+{1}/best[height<={0}]/best", h, audioAny);
            }
            return "bestvideo[height<=1080]+" + audioAny + "/best[height<=1080]/best";
        }

        private void RunTask(DownloadTask task)
        {
            if (!Tools.YtDlpReady)
                RefreshTools();
            if (!Tools.YtDlpReady)
            {
                task.Status = "error";
                task.StatusText = Loc.T("Нет yt-dlp", "yt-dlp missing");
                task.Error = Loc.T("Нажмите «Установить yt-dlp» в правом верхнем углу", "Click Install yt-dlp in the status indicator");
                Emit(task);
                return;
            }

            string diskWarn;
            if (!HasEnoughDiskSpace(task.DownloadDir, out diskWarn))
            {
                task.Status = "error";
                task.StatusText = Loc.T("Мало места", "Low disk space");
                task.Error = diskWarn;
                Emit(task);
                Log(diskWarn, "error");
                return;
            }

            task.Status = "downloading";
            task.StatusText = Loc.T("Подготовка...", "Preparing...");
            task.Progress = 0;
            Emit(task);

            string cmdArgs = BuildArguments(task);
            Log("yt-dlp " + cmdArgs, "cmd");

            ProcessStartInfo psi = new ProcessStartInfo(Tools.YtDlpPath, cmdArgs);
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            psi.CreateNoWindow = true;
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            psi.EnvironmentVariables["PYTHONUTF8"] = "1";

            string lastErr = "";
            string savedFile = "";

            using (Process proc = new Process())
            {
                proc.StartInfo = psi;
                proc.Start();
                lock (_lock)
                {
                    _running[task.Id] = proc;
                }

                Thread errReader = new Thread(delegate ()
                {
                    try
                    {
                        string el;
                        while ((el = proc.StandardError.ReadLine()) != null)
                        {
                            string clean = AnsiRe.Replace(el, "").Trim();
                            if (string.IsNullOrEmpty(clean)) continue;
                            if (clean.IndexOf("ERROR:", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                lastErr = clean;
                                Log(clean, "error");
                            }
                            else if (clean.StartsWith("WARNING:", StringComparison.OrdinalIgnoreCase))
                            {
                                Log(clean, "warn");
                            }
                            else
                            {
                                Log(clean, "info");
                            }
                        }
                    }
                    catch { }
                });
                errReader.IsBackground = true;
                errReader.Start();

                string line;
                while ((line = proc.StandardOutput.ReadLine()) != null)
                {
                    string clean = AnsiRe.Replace(line, "").Trim();
                    if (string.IsNullOrEmpty(clean)) continue;

                    if (clean.StartsWith("[META]|"))
                    {
                        string[] parts = clean.Split(new char[] { '|' }, 7);
                        if (parts.Length >= 7)
                        {
                            if (!string.IsNullOrEmpty(parts[2]) && parts[2] != "NA") task.Title = parts[2];
                            if (!string.IsNullOrEmpty(parts[3]) && parts[3] != "NA") task.Uploader = parts[3];
                            if (!string.IsNullOrEmpty(parts[4]) && parts[4] != "NA") task.Duration = parts[4];
                            if (!string.IsNullOrEmpty(parts[5]) && parts[5] != "NA") task.Thumbnail = parts[5];
                            task.StatusText = Loc.T("Скачивание...", "Downloading...");
                            Emit(task);
                        }
                        continue;
                    }
                    if (clean.StartsWith("[FILE]|"))
                    {
                        string fp = clean.Substring(7).Trim();
                        if (!string.IsNullOrEmpty(fp) && fp != "NA")
                        {
                            savedFile = fp;
                            task.FilePath = fp;
                            string dir = Path.GetDirectoryName(fp);
                            if (!string.IsNullOrEmpty(dir)) task.DownloadDir = dir;
                            Emit(task);
                        }
                        continue;
                    }
                    if (clean.StartsWith("[PD]|"))
                    {
                        if (task.Status == "cancelled") continue;
                        string[] parts = clean.Split('|');
                        if (parts.Length >= 7)
                        {
                            double pct;
                            string pctStr = parts[1].Replace("%", "").Trim();
                            if (double.TryParse(pctStr, NumberStyles.Float, CultureInfo.InvariantCulture, out pct))
                                task.Progress = Math.Max(0, Math.Min(100, pct));
                            task.Speed = parts[2] == "NA" || parts[2] == "Unknown" ? "" : parts[2].Trim();
                            task.Eta = parts[3] == "NA" || parts[3] == "Unknown" ? "" : parts[3].Trim();
                            task.SizeText = parts[4] == "NA" || parts[4] == "Unknown" ? "" : parts[4].Trim();
                            task.DownloadedText = parts[5] == "NA" || parts[5] == "Unknown" ? "" : parts[5].Trim();
                            if (parts[6].Trim() == "finished")
                            {
                                task.Status = "processing";
                                task.StatusText = Loc.T("Обработка (FFmpeg)...", "Processing (FFmpeg)...");
                                task.Progress = 100;
                            }
                            else
                            {
                                task.Status = "downloading";
                                task.StatusText = Loc.T("Скачивание ", "Downloading ") + Math.Round(task.Progress) + "%";
                            }
                            Emit(task);
                        }
                        continue;
                    }

                    if (clean.IndexOf("[Merger]", StringComparison.Ordinal) >= 0 ||
                        clean.IndexOf("[ExtractAudio]", StringComparison.Ordinal) >= 0 ||
                        clean.IndexOf("[EmbedThumbnail]", StringComparison.Ordinal) >= 0)
                    {
                        task.Status = "processing";
                        task.StatusText = Loc.T("Склейка / конвертация...", "Merging / converting...");
                        Emit(task);
                    }
                    Log(clean, "info");
                }

                proc.WaitForExit();
                errReader.Join(1500);
                lock (_lock)
                {
                    _running.Remove(task.Id);
                }

                if (task.Status == "cancelled")
                {
                    CleanupTempFiles(task);
                    Emit(task);
                    return;
                }

                if (proc.ExitCode == 0 || (!string.IsNullOrEmpty(savedFile) && File.Exists(savedFile)))
                {
                    task.Status = "completed";
                    task.StatusText = Loc.T("Готово", "Done");
                    task.Progress = 100;
                    task.Speed = "";
                    task.Eta = "";
                    task.FinishedAt = DateTime.UtcNow.ToString("o");
                    if (!string.IsNullOrEmpty(savedFile) && File.Exists(savedFile))
                    {
                        FileInfo fi = new FileInfo(savedFile);
                        task.SizeText = Loc.FormatBytes(fi.Length);
                    }
                    Log(Loc.T("Завершено: ", "Completed: ") + task.Title, "success");
                    if (Settings.AutoOpenFolder)
                        NativeDialogs.RevealFile(task.FilePath, task.DownloadDir);
                }
                else
                {
                    task.Status = "error";
                    task.StatusText = Loc.T("Ошибка", "Error");
                    task.Speed = "";
                    task.Eta = "";
                    task.Error = !string.IsNullOrEmpty(lastErr)
                        ? lastErr
                        : Loc.T("yt-dlp завершился с кодом ", "yt-dlp exited with code ") + proc.ExitCode;
                    Log(task.Error, "error");
                }
                Emit(task);
            }
        }

        public VideoInfo FetchVideoInfo(string url)
        {
            if (!Tools.YtDlpReady) RefreshTools();
            if (!Tools.YtDlpReady)
                throw new Exception(Loc.T("yt-dlp.exe не установлен", "yt-dlp.exe is not installed"));
            if (!IsValidUrl(url))
                throw new ArgumentException(Loc.T("Введите корректную ссылку http:// или https://", "Enter a valid http:// or https:// URL"));

            List<string> args = new List<string>();
            args.Add("-J");
            args.Add("--no-playlist");
            args.Add("--no-warnings");
            args.Add("--skip-download");
            if (Tools.JsRuntimeReady && !string.IsNullOrEmpty(Tools.JsRuntimeName))
            {
                args.Add("--js-runtimes");
                args.Add(Tools.JsRuntimeName + ":" + Tools.JsRuntimePath);
            }
            string effInfoLang = ResolveEffectiveAudioLang(Settings.AudioLang);
            if (!string.IsNullOrEmpty(effInfoLang) && effInfoLang != "original")
            {
                args.Add("--extractor-args");
                args.Add("youtube:lang=" + effInfoLang);
            }
            string ck = (Settings.CookiesBrowser ?? "none").Trim().ToLowerInvariant();
            if (AllowedCookies.Contains(ck) && ck != "none")
            {
                args.Add("--cookies-from-browser");
                args.Add(ck);
            }
            args.Add("--");
            args.Add(url.Trim());

            ProcessStartInfo psi = new ProcessStartInfo(Tools.YtDlpPath, JoinArgs(args));
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            psi.CreateNoWindow = true;

            using (Process p = Process.Start(psi))
            {
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                p.WaitForExit(45000);
                if (p.ExitCode != 0 || string.IsNullOrEmpty(stdout))
                    throw new Exception(!string.IsNullOrEmpty(stderr) ? stderr.Trim() : Loc.T("Не удалось получить информацию", "Failed to fetch video info"));

                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 40 * 1024 * 1024;
                Dictionary<string, object> raw = ser.Deserialize<Dictionary<string, object>>(stdout);
                VideoInfo info = new VideoInfo();
                info.Id = GetStr(raw, "id");
                info.Title = GetStr(raw, "title");
                info.Uploader = GetStr(raw, "uploader");
                if (string.IsNullOrEmpty(info.Uploader)) info.Uploader = GetStr(raw, "channel");
                info.Duration = GetStr(raw, "duration_string");
                info.Thumbnail = GetStr(raw, "thumbnail");
                info.WebpageUrl = GetStr(raw, "webpage_url");
                if (string.IsNullOrEmpty(info.WebpageUrl)) info.WebpageUrl = url.Trim();

                HashSet<string> seen = new HashSet<string>();
                if (raw.ContainsKey("formats") && raw["formats"] is System.Collections.ArrayList)
                {
                    System.Collections.ArrayList fmts = (System.Collections.ArrayList)raw["formats"];
                    List<VideoFormatInfo> parsed = new List<VideoFormatInfo>();
                    foreach (object fo in fmts)
                    {
                        Dictionary<string, object> f = fo as Dictionary<string, object>;
                        if (f == null) continue;
                        string vcodec = GetStr(f, "vcodec");
                        if (string.IsNullOrEmpty(vcodec) || vcodec == "none") continue;
                        int h = GetInt(f, "height");
                        if (h < 144) continue;
                        string ext = GetStr(f, "ext");
                        string key = h + "_" + ext;
                        if (seen.Contains(key)) continue;
                        seen.Add(key);
                        long sz = GetLong(f, "filesize");
                        if (sz <= 0) sz = GetLong(f, "filesize_approx");
                        VideoFormatInfo vfi = new VideoFormatInfo();
                        vfi.FormatId = GetStr(f, "format_id");
                        vfi.Height = h;
                        vfi.Resolution = h + "p";
                        vfi.Ext = ext;
                        vfi.Fps = GetStr(f, "fps");
                        vfi.SizeText = sz > 0 ? Loc.FormatBytes(sz) : "~";
                        parsed.Add(vfi);
                    }
                    parsed.Sort(delegate (VideoFormatInfo a, VideoFormatInfo b) { return b.Height.CompareTo(a.Height); });
                    if (parsed.Count > 12) parsed = parsed.GetRange(0, 12);
                    info.Formats = parsed;
                }
                return info;
            }
        }

        public void SelfUpdateYtDlp()
        {
            if (!Tools.YtDlpReady)
            {
                Log(Loc.T("yt-dlp.exe не найден для обновления.", "yt-dlp.exe not found to update."), "error");
                return;
            }
            Log(Loc.T("Обновление yt-dlp...", "Updating yt-dlp..."), "info");
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Tools.YtDlpPath, "-U");
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    string line;
                    while ((line = p.StandardOutput.ReadLine()) != null)
                        if (!string.IsNullOrEmpty(line.Trim())) Log(line.Trim(), "info");
                    string err = p.StandardError.ReadToEnd();
                    if (!string.IsNullOrEmpty(err.Trim())) Log(err.Trim(), "warn");
                    p.WaitForExit();
                    Log(p.ExitCode == 0 ? Loc.T("yt-dlp проверен/обновлён!", "yt-dlp updated!") : Loc.T("Ошибка обновления yt-dlp", "yt-dlp update failed"),
                        p.ExitCode == 0 ? "success" : "error");
                }
            }
            catch (Exception ex)
            {
                Log(ex.Message, "error");
            }
            RefreshTools();
        }

        private void Emit(DownloadTask task)
        {
            Action<DownloadTask> handler = TaskUpdated;
            if (handler != null) handler(task);
        }

        private static string GetStr(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return "";
            return d[key].ToString();
        }

        private static int GetInt(Dictionary<string, object> d, string key)
        {
            int val;
            return int.TryParse(GetStr(d, key), out val) ? val : 0;
        }

        private static long GetLong(Dictionary<string, object> d, string key)
        {
            long val;
            return long.TryParse(GetStr(d, key), out val) ? val : 0;
        }

        private static string JoinArgs(List<string> args)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < args.Count; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(QuoteArg(args[i]));
            }
            return sb.ToString();
        }

        private static string QuoteArg(string arg)
        {
            if (string.IsNullOrEmpty(arg)) return "\"\"";
            if (arg.IndexOfAny(new char[] { ' ', '\t', '"' }) < 0) return arg;
            return "\"" + arg.Replace("\"", "\\\"") + "\"";
        }

        private static string[] SplitArgs(string raw)
        {
            List<string> list = new List<string>();
            StringBuilder cur = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == '"') { inQuotes = !inQuotes; continue; }
                if (!inQuotes && char.IsWhiteSpace(c))
                {
                    if (cur.Length > 0) { list.Add(cur.ToString()); cur.Length = 0; }
                    continue;
                }
                cur.Append(c);
            }
            if (cur.Length > 0) list.Add(cur.ToString());
            return list.ToArray();
        }
    }
}
