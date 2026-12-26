using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Threading;
using Microsoft.Win32;

namespace PulseDrop
{
    public class ToolStatus
    {
        public string YtDlpPath { get; set; }
        public string YtDlpVersion { get; set; }
        public string FfmpegPath { get; set; }
        public string FfprobePath { get; set; }
        public string JsRuntimeName { get; set; }   // "deno", "node", or "bun"
        public string JsRuntimePath { get; set; }
        public string JsRuntimeVersion { get; set; }
        public bool NetworkChecked { get; set; }

        public bool YtDlpReady { get { return !string.IsNullOrEmpty(YtDlpPath) && File.Exists(YtDlpPath); } }
        public bool FfmpegReady { get { return !string.IsNullOrEmpty(FfmpegPath) && File.Exists(FfmpegPath); } }
        public bool FfprobeReady { get { return !string.IsNullOrEmpty(FfprobePath) && File.Exists(FfprobePath); } }
        public bool JsRuntimeReady { get { return !string.IsNullOrEmpty(JsRuntimePath) && File.Exists(JsRuntimePath); } }

        public bool AllReady
        {
            get { return YtDlpReady && FfmpegReady && FfprobeReady && JsRuntimeReady; }
        }

        public int ReadyCount
        {
            get
            {
                int c = 0;
                if (YtDlpReady) c++;
                if (FfmpegReady) c++;
                if (FfprobeReady) c++;
                if (JsRuntimeReady) c++;
                return c;
            }
        }

        public int MissingCount
        {
            get { return 4 - ReadyCount; }
        }

        public ToolStatus()
        {
            YtDlpPath = "";
            YtDlpVersion = "";
            FfmpegPath = "";
            FfprobePath = "";
            JsRuntimeName = "";
            JsRuntimePath = "";
            JsRuntimeVersion = "";
        }
    }

    public static class ToolLocator
    {
        private static readonly string[] YtDlpUrls = new string[]
        {
            "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe",
            "https://github.com/yt-dlp/yt-dlp/releases/download/2026.12.12/yt-dlp.exe"
        };

        private static readonly string[] FfmpegZipUrls = new string[]
        {
            "https://github.com/GyanD/codexffmpeg/releases/latest/download/ffmpeg-release-essentials.zip",
            "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip"
        };

        private static readonly string[] DenoZipUrls = new string[]
        {
            "https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip"
        };

        public static ToolStatus Detect()
        {
            ToolStatus st = new ToolStatus();
            st.YtDlpPath = FindExecutable("yt-dlp.exe");
            st.FfmpegPath = FindExecutable("ffmpeg.exe");
            st.FfprobePath = FindExecutable("ffprobe.exe");

            if (st.YtDlpReady)
                st.YtDlpVersion = ReadFirstVersionLine(st.YtDlpPath, "--version");

            // Detect YouTube JavaScript runtime (Deno preferred by yt-dlp, then Node.js, then Bun)
            string deno = FindExecutable("deno.exe");
            if (!string.IsNullOrEmpty(deno))
            {
                st.JsRuntimeName = "deno";
                st.JsRuntimePath = deno;
                st.JsRuntimeVersion = ReadFirstVersionLine(deno, "--version");
            }
            else
            {
                string node = FindExecutable("node.exe");
                if (!string.IsNullOrEmpty(node))
                {
                    st.JsRuntimeName = "node";
                    st.JsRuntimePath = node;
                    st.JsRuntimeVersion = ReadFirstVersionLine(node, "--version");
                }
                else
                {
                    string bun = FindExecutable("bun.exe");
                    if (!string.IsNullOrEmpty(bun))
                    {
                        st.JsRuntimeName = "bun";
                        st.JsRuntimePath = bun;
                        st.JsRuntimeVersion = ReadFirstVersionLine(bun, "--version");
                    }
                }
            }

            return st;
        }

        public static string FindExecutable(string exeName)
        {
            // 1. Folder right next to PulseDrop.exe
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            string p1 = Path.Combine(appDir, exeName);
            if (File.Exists(p1)) return p1;
            string p1b = Path.Combine(Path.Combine(appDir, "bin"), exeName);
            if (File.Exists(p1b)) return p1b;

            // 2. %APPDATA%\PulseDrop\bin
            string p2 = Path.Combine(Storage.BinDir, exeName);
            if (File.Exists(p2)) return p2;

            // 3. Current process PATH + fresh Registry PATH (HKCU + HKLM)
            List<string> searchDirs = new List<string>();
            AddPathDirs(searchDirs, Environment.GetEnvironmentVariable("PATH"));
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey("Environment"))
                {
                    if (k != null) AddPathDirs(searchDirs, k.GetValue("Path") as string);
                }
            }
            catch { }
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Environment"))
                {
                    if (k != null) AddPathDirs(searchDirs, k.GetValue("Path") as string);
                }
            }
            catch { }

            // 4. Common Windows package managers & runtime folders (including Node / Deno / Bun / FFmpeg)
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

            searchDirs.Add(Path.Combine(local, @"Microsoft\WinGet\Links"));
            searchDirs.Add(Path.Combine(profile, @"scoop\shims"));
            searchDirs.Add(Path.Combine(profile, @".deno\bin"));
            searchDirs.Add(Path.Combine(profile, @".bun\bin"));
            searchDirs.Add(Path.Combine(pf, "nodejs"));
            searchDirs.Add(Path.Combine(pf86, "nodejs"));
            searchDirs.Add(@"C:\ProgramData\chocolatey\bin");
            searchDirs.Add(@"C:\ffmpeg\bin");
            searchDirs.Add(@"C:\Tools");
            searchDirs.Add(@"C:\yt-dlp");

            foreach (string dir in searchDirs)
            {
                try
                {
                    string cand = Path.Combine(dir, exeName);
                    if (File.Exists(cand)) return cand;
                }
                catch { }
            }

            // 5. WinGet Packages scan
            try
            {
                string wgPkg = Path.Combine(local, @"Microsoft\WinGet\Packages");
                if (Directory.Exists(wgPkg))
                {
                    string[] hits = Directory.GetFiles(wgPkg, exeName, SearchOption.AllDirectories);
                    if (hits.Length > 0) return hits[0];
                }
            }
            catch { }

            return "";
        }

        private static void AddPathDirs(List<string> target, string rawPath)
        {
            if (string.IsNullOrEmpty(rawPath)) return;
            string[] parts = rawPath.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string part in parts)
            {
                string trimmed = part.Trim().Trim('"');
                if (trimmed.Length == 0) continue;
                try { trimmed = Environment.ExpandEnvironmentVariables(trimmed); } catch { }
                bool exists = false;
                for (int i = 0; i < target.Count; i++)
                {
                    if (string.Equals(target[i], trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists) target.Add(trimmed);
            }
        }

        public static string ReadFirstVersionLine(string path, string arg)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(path, arg);
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(8000);
                    if (!string.IsNullOrEmpty(output))
                    {
                        string[] lines = output.Trim().Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        if (lines.Length > 0)
                        {
                            string first = lines[0].Trim();
                            if (first.Length > 36) first = first.Substring(0, 36);
                            return first;
                        }
                    }
                }
            }
            catch { }
            return "";
        }

        public static void DownloadYtDlp(Action<double, string> onProgress, CancellationToken token)
        {
            Directory.CreateDirectory(Storage.BinDir);
            string dest = Path.Combine(Storage.BinDir, "yt-dlp.exe");
            string tmp = dest + ".part";
            DownloadWithFallback(YtDlpUrls, tmp, Loc.T("Загрузка yt-dlp.exe", "Downloading yt-dlp.exe"), onProgress, token);
            if (File.Exists(dest)) File.Delete(dest);
            File.Move(tmp, dest);
        }

        public static void DownloadFfmpeg(Action<double, string> onProgress, CancellationToken token)
        {
            Directory.CreateDirectory(Storage.BinDir);
            string zipTmp = Path.Combine(Storage.BinDir, "ffmpeg-download.zip.part");
            DownloadWithFallback(FfmpegZipUrls, zipTmp, Loc.T("Загрузка FFmpeg + FFprobe", "Downloading FFmpeg + FFprobe"), onProgress, token);

            if (onProgress != null)
                onProgress(95, Loc.T("Распаковка ffmpeg.exe и ffprobe.exe...", "Extracting ffmpeg.exe & ffprobe.exe..."));

            try
            {
                using (ZipArchive archive = ZipFile.OpenRead(zipTmp))
                {
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string name = entry.Name;
                        if (string.Equals(name, "ffmpeg.exe", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(name, "ffprobe.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            string outPath = Path.Combine(Storage.BinDir, name);
                            string outTmp = outPath + ".part";
                            entry.ExtractToFile(outTmp, true);
                            if (File.Exists(outPath)) File.Delete(outPath);
                            File.Move(outTmp, outPath);
                        }
                    }
                }
            }
            finally
            {
                try { if (File.Exists(zipTmp)) File.Delete(zipTmp); } catch { }
            }
            if (onProgress != null)
                onProgress(100, Loc.T("FFmpeg и FFprobe готовы!", "FFmpeg & FFprobe ready!"));
        }

        public static void DownloadDeno(Action<double, string> onProgress, CancellationToken token)
        {
            Directory.CreateDirectory(Storage.BinDir);
            string zipTmp = Path.Combine(Storage.BinDir, "deno-download.zip.part");
            DownloadWithFallback(DenoZipUrls, zipTmp, Loc.T("Загрузка Deno (JS для YouTube)", "Downloading Deno (YouTube JS)"), onProgress, token);

            if (onProgress != null)
                onProgress(95, Loc.T("Распаковка deno.exe...", "Extracting deno.exe..."));

            try
            {
                using (ZipArchive archive = ZipFile.OpenRead(zipTmp))
                {
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        if (string.Equals(entry.Name, "deno.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            string outPath = Path.Combine(Storage.BinDir, "deno.exe");
                            string outTmp = outPath + ".part";
                            entry.ExtractToFile(outTmp, true);
                            if (File.Exists(outPath)) File.Delete(outPath);
                            File.Move(outTmp, outPath);
                        }
                    }
                }
            }
            finally
            {
                try { if (File.Exists(zipTmp)) File.Delete(zipTmp); } catch { }
            }
            if (onProgress != null)
                onProgress(100, Loc.T("Deno готов!", "Deno ready!"));
        }

        public static void DownloadAllMissing(ToolStatus current, Action<double, string> onProgress, CancellationToken token)
        {
            List<string> steps = new List<string>();
            if (!current.YtDlpReady) steps.Add("ytdlp");
            if (!current.FfmpegReady || !current.FfprobeReady) steps.Add("ffmpeg");
            if (!current.JsRuntimeReady) steps.Add("deno");

            if (steps.Count == 0)
            {
                if (onProgress != null) onProgress(100, Loc.T("Все компоненты уже установлены!", "All components are already installed!"));
                return;
            }

            for (int i = 0; i < steps.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                double sliceStart = (i * 100.0) / steps.Count;
                double sliceWidth = 100.0 / steps.Count;
                Action<double, string> sub = delegate (double pct, string msg)
                {
                    if (onProgress != null)
                        onProgress(sliceStart + (pct / 100.0) * sliceWidth, string.Format("[{0}/{1}] {2}", i + 1, steps.Count, msg));
                };

                if (steps[i] == "ytdlp") DownloadYtDlp(sub, token);
                else if (steps[i] == "ffmpeg") DownloadFfmpeg(sub, token);
                else if (steps[i] == "deno") DownloadDeno(sub, token);
            }
            if (onProgress != null) onProgress(100, Loc.T("Все нужные компоненты установлены!", "All required components installed!"));
        }

        private static void DownloadWithFallback(string[] urls, string targetPath, string label, Action<double, string> onProgress, CancellationToken token)
        {
            Exception lastErr = null;
            foreach (string url in urls)
            {
                try
                {
                    token.ThrowIfCancellationRequested();
                    DownloadSingleFile(url, targetPath, label, onProgress, token);
                    return;
                }
                catch (OperationCanceledException)
                {
                    try { if (File.Exists(targetPath)) File.Delete(targetPath); } catch { }
                    throw;
                }
                catch (Exception ex)
                {
                    lastErr = ex;
                    try { if (File.Exists(targetPath)) File.Delete(targetPath); } catch { }
                }
            }
            throw lastErr ?? new Exception("Download failed");
        }

        private static void DownloadSingleFile(string url, string targetPath, string label, Action<double, string> onProgress, CancellationToken token)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "PulseDrop/" + AppInfo.Version;
            req.AllowAutoRedirect = true;
            req.Timeout = 30000;
            req.ReadWriteTimeout = 30000;

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                long total = resp.ContentLength;
                using (Stream input = resp.GetResponseStream())
                using (FileStream output = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] buffer = new byte[65536];
                    long readTotal = 0;
                    int count;
                    DateTime lastReport = DateTime.MinValue;
                    while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        token.ThrowIfCancellationRequested();
                        output.Write(buffer, 0, count);
                        readTotal += count;
                        if (onProgress != null && (DateTime.UtcNow - lastReport).TotalMilliseconds > 100)
                        {
                            lastReport = DateTime.UtcNow;
                            double pct = total > 0 ? Math.Min(94.0, (readTotal * 94.0) / total) : 50.0;
                            string text = total > 0
                                ? string.Format("{0}: {1} / {2}", label, Loc.FormatBytes(readTotal), Loc.FormatBytes(total))
                                : string.Format("{0}: {1}", label, Loc.FormatBytes(readTotal));
                            onProgress(pct, text);
                        }
                    }
                }
            }
        }
    }
}
