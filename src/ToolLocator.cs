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
        public bool YtDlpReady { get { return !string.IsNullOrEmpty(YtDlpPath) && File.Exists(YtDlpPath); } }
        public bool FfmpegReady { get { return !string.IsNullOrEmpty(FfmpegPath) && File.Exists(FfmpegPath); } }

        public ToolStatus()
        {
            YtDlpPath = "";
            YtDlpVersion = "";
            FfmpegPath = "";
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

        public static ToolStatus Detect()
        {
            ToolStatus st = new ToolStatus();
            st.YtDlpPath = FindExecutable("yt-dlp.exe");
            st.FfmpegPath = FindExecutable("ffmpeg.exe");
            if (st.YtDlpReady)
            {
                st.YtDlpVersion = ReadYtDlpVersion(st.YtDlpPath);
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

            // 4. Common Windows package managers & folders
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            searchDirs.Add(Path.Combine(local, @"Microsoft\WinGet\Links"));
            searchDirs.Add(Path.Combine(profile, @"scoop\shims"));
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

        public static string ReadYtDlpVersion(string path)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(path, "--version");
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(10000);
                    if (!string.IsNullOrEmpty(output))
                    {
                        string[] lines = output.Trim().Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        if (lines.Length > 0) return lines[0].Trim();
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
            DownloadWithFallback(FfmpegZipUrls, zipTmp, Loc.T("Загрузка FFmpeg", "Downloading FFmpeg"), onProgress, token);

            if (onProgress != null)
                onProgress(95, Loc.T("Распаковка ffmpeg.exe...", "Extracting ffmpeg.exe..."));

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
                onProgress(100, Loc.T("FFmpeg готов!", "FFmpeg ready!"));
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
