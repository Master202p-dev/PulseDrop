using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace PulseDrop
{
    public enum FileActionKind
    {
        UpToDate,
        Update,
        Download,
        ObsoleteDelete,
        ProtectedUserFile
    }

    public class RevisionItem
    {
        public string Name { get; set; }
        public string FullPath { get; set; }
        public FileActionKind Action { get; set; }
        public string ExpectedSha256 { get; set; }
        public string DownloadUrl { get; set; }
        public long ExpectedSize { get; set; }
        public string Reason { get; set; }
    }

    public class RevisionReport
    {
        public List<RevisionItem> Items { get; set; }
        public int UpToDateCount { get; set; }
        public int DownloadCount { get; set; }
        public int ObsoleteCount { get; set; }
        public int ProtectedCount { get; set; }

        public RevisionReport()
        {
            Items = new List<RevisionItem>();
        }
    }

    public static class UpdaterCore
    {
        private static readonly Regex Sha256Re = new Regex("^[a-fA-F0-9]{64}$", RegexOptions.Compiled);

        private static readonly HashSet<string> ProtectedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mp4", ".mkv", ".mov", ".avi", ".webm", ".ts", ".m4v", ".flv", ".wmv", ".mpg", ".mpeg",
            ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp", ".heic", ".raw", ".psd", ".svg", ".ico",
            ".mp3", ".wav", ".flac", ".aac", ".ogg", ".m4a", ".opus", ".wma",
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".md", ".csv", ".json",
            ".zip", ".rar", ".7z", ".tar", ".gz", ".srt", ".vtt", ".ass", ".prproj", ".aep", ".veg"
        };

        /* ==================== VERSION PARSING & COMPARISON ==================== */
        public static bool TryParseVersion(string raw, out int major, out int minor, out int patch)
        {
            major = 0; minor = 0; patch = 0;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string s = raw.Trim().TrimStart('v', 'V');
            string[] parts = s.Split('.');
            if (parts.Length < 2 || parts.Length > 3) return false;
            if (!int.TryParse(parts[0], out major) || major < 0) return false;
            if (!int.TryParse(parts[1], out minor) || minor < 0) return false;
            if (parts.Length == 3 && (!int.TryParse(parts[2], out patch) || patch < 0)) return false;
            return true;
        }

        public static int CompareVersions(string a, string b)
        {
            int a1, a2, a3, b1, b2, b3;
            if (!TryParseVersion(a, out a1, out a2, out a3)) return -1;
            if (!TryParseVersion(b, out b1, out b2, out b3)) return 1;
            if (a1 != b1) return a1.CompareTo(b1);
            if (a2 != b2) return a2.CompareTo(b2);
            return a3.CompareTo(b3);
        }

        public static bool IsNewerVersion(string candidate, string current)
        {
            return CompareVersions(candidate, current) > 0;
        }

        public static bool UrlMatchesVersionTag(string url, string targetVer)
        {
            if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(targetVer)) return false;
            string clean = targetVer.Trim().TrimStart('v', 'V');
            string marker = "/releases/download/v" + clean + "/";
            return url.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool ValidateManifestIntegrity(AppManifest manifest, string expectedTargetVer, out string error)
        {
            error = "";
            if (manifest == null)
            {
                error = Loc.T("Манифест обновления пуст", "Update manifest is empty");
                return false;
            }
            int v1, v2, v3;
            if (!TryParseVersion(manifest.version, out v1, out v2, out v3))
            {
                error = Loc.T("Некорректный формат версии в манифесте", "Invalid version format in manifest");
                return false;
            }
            string mVer = manifest.version.Trim().TrimStart('v', 'V');
            if (!string.IsNullOrEmpty(expectedTargetVer))
            {
                string tVer = expectedTargetVer.Trim().TrimStart('v', 'V');
                if (!string.Equals(mVer, tVer, StringComparison.OrdinalIgnoreCase))
                {
                    error = Loc.T("Несовпадение версии манифеста (" + mVer + " ≠ " + tVer + ")", "Manifest version mismatch (" + mVer + " != " + tVer + ")");
                    return false;
                }
            }
            if (!string.IsNullOrEmpty(manifest.installerUrl))
            {
                if (!UrlMatchesVersionTag(manifest.installerUrl, mVer))
                {
                    error = Loc.T("URL установщика не соответствует версии v" + mVer, "Installer URL does not match version tag v" + mVer);
                    return false;
                }
                if (string.IsNullOrEmpty(manifest.installerSha256) || !Sha256Re.IsMatch(manifest.installerSha256.Trim()))
                {
                    error = Loc.T("В манифесте отсутствует корректный SHA-256 установщика", "Manifest is missing a valid installer SHA-256");
                    return false;
                }
            }
            if (manifest.files == null || manifest.files.Count == 0)
            {
                error = Loc.T("В манифесте нет списка файлов приложения", "Manifest contains no application files");
                return false;
            }
            foreach (ManifestFile mf in manifest.files)
            {
                if (mf == null || string.IsNullOrEmpty(mf.name))
                {
                    error = Loc.T("Повреждённая запись файла в манифесте", "Corrupted file entry in manifest");
                    return false;
                }
                if (!UrlMatchesVersionTag(mf.url, mVer))
                {
                    error = Loc.T("URL файла " + mf.name + " указывает на другую версию (ожидалось v" + mVer + ")", "URL for " + mf.name + " points to a mismatched version tag (expected v" + mVer + ")");
                    return false;
                }
                if (string.IsNullOrEmpty(mf.sha256) || !Sha256Re.IsMatch(mf.sha256.Trim()))
                {
                    error = Loc.T("В манифесте некорректный SHA-256 для " + mf.name, "Invalid SHA-256 in manifest for " + mf.name);
                    return false;
                }
            }
            return true;
        }

        /* ==================== NETWORK & HASHING ==================== */
        public static string ComputeSha256(string filePath)
        {
            using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        public static AppManifest ParseManifest(string json)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            return ser.Deserialize<AppManifest>(json);
        }

        public static string FetchManifestNoCache(string baseUrl, int timeoutMs, Action<HttpWebRequest> trackReq)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            string sep = baseUrl.IndexOf('?') >= 0 ? "&" : "?";
            string url = baseUrl + sep + "t=" + DateTime.UtcNow.Ticks.ToString();

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.AllowAutoRedirect = true;
            req.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            req.Headers.Add("Cache-Control", "no-cache, no-store, max-age=0");
            req.Headers.Add("Pragma", "no-cache");
            req.UserAgent = "PulseDrop-Updater/" + AppInfo.Version;
            if (trackReq != null) trackReq(req);

            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                    return sr.ReadToEnd();
            }
            finally
            {
                if (trackReq != null) trackReq(null);
            }
        }

        public static AppManifest FetchOnlineManifest(string url)
        {
            return ParseManifest(FetchManifestNoCache(url, 8000, null));
        }

        public static AppManifest FetchOnlineManifest(string url, int timeoutMs, Action<HttpWebRequest> trackReq)
        {
            return ParseManifest(FetchManifestNoCache(url, timeoutMs, trackReq));
        }

        public static void DownloadFileWithProgress(
            string url,
            string partPath,
            long expectedSize,
            Action<HttpWebRequest> trackReq,
            Func<bool> isCancelled,
            Action<int, long, long> onProgress)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            string dir = Path.GetDirectoryName(partPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = 15000;
            req.ReadWriteTimeout = 20000;
            req.AllowAutoRedirect = true;
            req.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            req.Headers.Add("Cache-Control", "no-cache, no-store, max-age=0");
            req.UserAgent = "PulseDrop-Updater/" + AppInfo.Version;
            if (trackReq != null) trackReq(req);

            bool completed = false;
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream input = resp.GetResponseStream())
                using (FileStream fs = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.Read))
                {
                    long total = resp.ContentLength > 0 ? resp.ContentLength : expectedSize;
                    byte[] buf = new byte[32768];
                    long done = 0;
                    int read;
                    Stopwatch sw = Stopwatch.StartNew();
                    long lastEmitMs = -200;

                    while ((read = input.Read(buf, 0, buf.Length)) > 0)
                    {
                        if (isCancelled != null && isCancelled())
                            throw new OperationCanceledException(Loc.T("Загрузка отменена", "Download cancelled"));

                        fs.Write(buf, 0, read);
                        done += read;

                        long nowMs = sw.ElapsedMilliseconds;
                        if (onProgress != null && (nowMs - lastEmitMs >= 120 || (total > 0 && done >= total)))
                        {
                            lastEmitMs = nowMs;
                            int pct = total > 0 ? (int)Math.Min(100, (done * 100L) / total) : 0;
                            onProgress(pct, done, total);
                        }
                    }
                    fs.Flush();
                    if (expectedSize > 0 && done != expectedSize)
                        throw new InvalidDataException(Loc.T("Неполная загрузка файла (" + done + " из " + expectedSize + " байт)", "Incomplete download (" + done + " / " + expectedSize + " bytes)"));
                    completed = true;
                }
            }
            finally
            {
                if (trackReq != null) trackReq(null);
                if (!completed)
                    TryDeleteFile(partPath);
            }
        }

        /* ==================== DISK, PROCESS & CACHE HELPERS ==================== */
        public static long ComputeRequiredUpdateBytes(AppManifest manifest)
        {
            long sum = 0;
            if (manifest != null)
            {
                if (manifest.installerSize > 0) sum += manifest.installerSize;
                if (manifest.files != null)
                    foreach (ManifestFile mf in manifest.files)
                        if (mf != null && mf.size > 0) sum += mf.size;
            }
            if (sum <= 0) sum = 2L * 1024L * 1024L;
            return (long)Math.Ceiling(sum * 2.5);
        }

        public static bool HasFreeSpaceForUpdate(string dir, long requiredBytes, out string error)
        {
            error = "";
            try
            {
                string full = Path.GetFullPath(string.IsNullOrEmpty(dir) ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) : dir);
                string root = Path.GetPathRoot(full);
                if (!string.IsNullOrEmpty(root))
                {
                    DriveInfo di = new DriveInfo(root);
                    if (di.IsReady && di.AvailableFreeSpace < requiredBytes)
                    {
                        error = Loc.T(
                            "Мало места на диске " + root + " (нужно " + Loc.FormatBytes(requiredBytes) + ", свободно " + Loc.FormatBytes(di.AvailableFreeSpace) + ")",
                            "Not enough disk space on " + root + " (need " + Loc.FormatBytes(requiredBytes) + ", free " + Loc.FormatBytes(di.AvailableFreeSpace) + ")"
                        );
                        return false;
                    }
                }
            }
            catch { }
            return true;
        }

        public static void CleanupOldUpdateCaches(string updatesRoot, string keepDir)
        {
            try
            {
                if (string.IsNullOrEmpty(updatesRoot) || !Directory.Exists(updatesRoot)) return;
                string keepNorm = string.IsNullOrEmpty(keepDir) ? "" : Path.GetFullPath(keepDir).TrimEnd('\\');
                string curExeDir = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
                string[] dirs = Directory.GetDirectories(updatesRoot);
                foreach (string d in dirs)
                {
                    string norm = Path.GetFullPath(d).TrimEnd('\\');
                    if (!string.IsNullOrEmpty(keepNorm) && string.Equals(norm, keepNorm, StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(norm, curExeDir, StringComparison.OrdinalIgnoreCase)) continue;
                    try { Directory.Delete(d, true); } catch { }
                }
            }
            catch { }
        }

        public static void WaitForProcessExit(int pid, int timeoutMs)
        {
            if (pid <= 0) return;
            try
            {
                Process p = Process.GetProcessById(pid);
                if (!p.HasExited) p.WaitForExit(timeoutMs);
            }
            catch { }
        }

        public static string ReadExecutableVersion(string exePath)
        {
            try
            {
                if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath)) return "";
                FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(exePath);
                string raw = !string.IsNullOrEmpty(fvi.FileVersion) ? fvi.FileVersion : fvi.ProductVersion;
                if (string.IsNullOrEmpty(raw)) return "";
                string[] parts = raw.Split('.');
                if (parts.Length >= 2)
                {
                    if (parts.Length >= 3 && parts[2] != "0")
                        return parts[0] + "." + parts[1] + "." + parts[2];
                    return parts[0] + "." + parts[1];
                }
                return raw;
            }
            catch { return ""; }
        }

        public static void VerifyInstalledExecutable(string exePath, string expectedSha256, string expectedVer)
        {
            if (!File.Exists(exePath))
                throw new FileNotFoundException(Loc.T("Итоговый исполняемый файл не найден", "Installed executable not found"), exePath);

            if (!string.IsNullOrEmpty(expectedSha256))
            {
                string actualSha = ComputeSha256(exePath);
                if (!string.Equals(actualSha, expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(Loc.T("Не совпал SHA-256 итогового файла после установки", "Installed executable SHA-256 mismatch"));
            }

            if (!string.IsNullOrEmpty(expectedVer))
            {
                string installedVer = ReadExecutableVersion(exePath);
                if (!string.IsNullOrEmpty(installedVer) && CompareVersions(installedVer, expectedVer) != 0)
                    throw new InvalidDataException(Loc.T("Версия итогового файла (" + installedVer + ") не совпадает с целевой (" + expectedVer + ")", "Installed file version (" + installedVer + ") does not match target (" + expectedVer + ")"));
            }
        }

        /* ==================== DIRECTORY INSPECTION ==================== */
        public static RevisionReport InspectDirectory(string installDir, AppManifest manifest)
        {
            RevisionReport report = new RevisionReport();
            HashSet<string> expectedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (manifest != null && manifest.files != null)
            {
                foreach (ManifestFile mf in manifest.files)
                {
                    if (string.IsNullOrEmpty(mf.name)) continue;
                    expectedNames.Add(mf.name);
                    string path = Path.Combine(installDir, mf.name);
                    RevisionItem ri = new RevisionItem();
                    ri.Name = mf.name;
                    ri.FullPath = path;
                    ri.ExpectedSha256 = (mf.sha256 ?? "").Trim().ToLowerInvariant();
                    ri.DownloadUrl = mf.url;
                    ri.ExpectedSize = mf.size;

                    if (File.Exists(path))
                    {
                        string actual = ComputeSha256(path);
                        if (!string.IsNullOrEmpty(ri.ExpectedSha256) &&
                            string.Equals(actual, ri.ExpectedSha256, StringComparison.OrdinalIgnoreCase))
                        {
                            ri.Action = FileActionKind.UpToDate;
                            ri.Reason = Loc.T("Актуален (SHA-256 совпал)", "Up to date (SHA-256 verified)");
                            report.UpToDateCount++;
                        }
                        else
                        {
                            ri.Action = FileActionKind.Update;
                            ri.Reason = Loc.T("Будет обновлён", "Will be updated");
                            report.DownloadCount++;
                        }
                    }
                    else
                    {
                        ri.Action = FileActionKind.Download;
                        ri.Reason = Loc.T("Будет скачан", "Will be downloaded");
                        report.DownloadCount++;
                    }
                    report.Items.Add(ri);
                }
            }

            if (Directory.Exists(installDir))
            {
                string[] subdirs = Directory.GetDirectories(installDir);
                foreach (string sd in subdirs)
                {
                    string folderName = Path.GetFileName(sd);
                    if (folderName.StartsWith(".staging-", StringComparison.OrdinalIgnoreCase) ||
                        folderName.StartsWith(".rollback-", StringComparison.OrdinalIgnoreCase))
                        continue;

                    RevisionItem sub = new RevisionItem();
                    sub.Name = folderName + "\\";
                    sub.FullPath = sd;
                    sub.Action = FileActionKind.ProtectedUserFile;
                    sub.Reason = Loc.T("Подпапка защищена", "Subfolder protected");
                    report.ProtectedCount++;
                    report.Items.Add(sub);
                }

                string[] existingFiles = Directory.GetFiles(installDir);
                foreach (string file in existingFiles)
                {
                    string name = Path.GetFileName(file);
                    if (expectedNames.Contains(name)) continue;

                    string ext = Path.GetExtension(file);
                    RevisionItem ri = new RevisionItem();
                    ri.Name = name;
                    ri.FullPath = file;

                    bool isObsoleteExact = false;
                    if (manifest != null && manifest.obsoleteFiles != null)
                    {
                        foreach (string obs in manifest.obsoleteFiles)
                        {
                            if (string.Equals(obs, name, StringComparison.OrdinalIgnoreCase))
                            {
                                isObsoleteExact = true;
                                break;
                            }
                        }
                    }

                    bool isObsoletePattern = false;
                    if (!isObsoleteExact && manifest != null && manifest.obsoletePatterns != null)
                    {
                        foreach (string pat in manifest.obsoletePatterns)
                        {
                            if (MatchesWildcard(name, pat))
                            {
                                isObsoletePattern = true;
                                break;
                            }
                        }
                    }

                    bool isLegacyBinary = false;
                    if (!isObsoleteExact && !isObsoletePattern &&
                        (string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(ext, ".dll", StringComparison.OrdinalIgnoreCase)))
                    {
                        try
                        {
                            FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(file);
                            if (string.Equals((fvi.ProductName ?? "").Trim(), AppInfo.Name, StringComparison.OrdinalIgnoreCase))
                                isLegacyBinary = true;
                        }
                        catch { }
                    }

                    if (ProtectedExtensions.Contains(ext))
                    {
                        ri.Action = FileActionKind.ProtectedUserFile;
                        ri.Reason = Loc.T("Личный файл защищён", "Personal file protected");
                        report.ProtectedCount++;
                    }
                    else if (isObsoleteExact || isObsoletePattern || isLegacyBinary)
                    {
                        ri.Action = FileActionKind.ObsoleteDelete;
                        ri.Reason = Loc.T("Устаревший файл PulseDrop", "Obsolete PulseDrop artifact");
                        report.ObsoleteCount++;
                    }
                    else
                    {
                        ri.Action = FileActionKind.ProtectedUserFile;
                        ri.Reason = Loc.T("Неизвестный файл сохранён", "Unknown file kept safe");
                        report.ProtectedCount++;
                    }
                    report.Items.Add(ri);
                }
            }

            return report;
        }

        public static bool MatchesWildcard(string fileName, string pattern)
        {
            if (string.IsNullOrEmpty(pattern)) return false;
            string regex = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return Regex.IsMatch(fileName, regex, RegexOptions.IgnoreCase);
        }

        /* ==================== STAGING & ATOMIC ROLLBACK SWAP ==================== */
        public static void VerifyStagedFile(string partPath, string stagedDestPath, string expectedSha256)
        {
            if (!File.Exists(partPath))
                throw new FileNotFoundException(Loc.T("Временный файл загрузки отсутствует", "Downloaded temp file missing"), partPath);

            string actual = ComputeSha256(partPath);
            if (!string.IsNullOrEmpty(expectedSha256) &&
                !string.Equals(actual, expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                TryDeleteFile(partPath);
                throw new InvalidDataException(Loc.T("Не совпал SHA-256! Ожидалось ", "SHA-256 mismatch! Expected ") + expectedSha256 + ", " + Loc.T("получено ", "got ") + actual);
            }

            string dir = Path.GetDirectoryName(stagedDestPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            MoveWithRetry(partPath, stagedDestPath, 6, 150);
        }

        public static void SwapWithRollback(string installDir, string stagingDir, string[] relativeNames, string oldTag)
        {
            if (relativeNames == null || relativeNames.Length == 0) return;
            if (!Directory.Exists(installDir)) Directory.CreateDirectory(installDir);

            string safeTag = string.IsNullOrEmpty(oldTag) ? "prev" : Regex.Replace(oldTag, @"[^a-zA-Z0-9._-]", "");
            string rollbackDir = Path.Combine(installDir, ".rollback-" + safeTag + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            List<string> movedOld = new List<string>();
            List<string> movedNew = new List<string>();
            Directory.CreateDirectory(rollbackDir);

            try
            {
                // Step A: Move existing live app files to rollback folder (with retry for AV locks)
                for (int i = 0; i < relativeNames.Length; i++)
                {
                    string name = relativeNames[i];
                    string live = Path.Combine(installDir, name);
                    string bak = Path.Combine(rollbackDir, name);
                    if (File.Exists(live))
                    {
                        MoveWithRetry(live, bak, 10, 250);
                        movedOld.Add(name);
                    }
                }

                // Step B: Move ALL verified new files from staging into installDir
                for (int i = 0; i < relativeNames.Length; i++)
                {
                    string name = relativeNames[i];
                    string src = Path.Combine(stagingDir, name);
                    string dst = Path.Combine(installDir, name);
                    MoveWithRetry(src, dst, 10, 250);
                    movedNew.Add(name);
                }
            }
            catch
            {
                // Full rollback: NEVER leave mixed old + new files!
                for (int i = 0; i < movedNew.Count; i++)
                    TryDeleteFile(Path.Combine(installDir, movedNew[i]));

                for (int i = 0; i < movedOld.Count; i++)
                {
                    try
                    {
                        string bak = Path.Combine(rollbackDir, movedOld[i]);
                        string live = Path.Combine(installDir, movedOld[i]);
                        if (File.Exists(bak)) MoveWithRetry(bak, live, 6, 200);
                    }
                    catch { }
                }
                throw;
            }
            finally
            {
                try { if (Directory.Exists(rollbackDir)) Directory.Delete(rollbackDir, true); } catch { }
            }
        }

        public static void VerifyAndInstallFile(string tempPath, string destPath, string expectedSha256)
        {
            string dir = Path.GetDirectoryName(destPath);
            string name = Path.GetFileName(destPath);
            string stagingDir = Path.Combine(dir, ".staging-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(stagingDir);
            try
            {
                VerifyStagedFile(tempPath, Path.Combine(stagingDir, name), expectedSha256);
                SwapWithRollback(dir, stagingDir, new string[] { name }, "single");
            }
            finally
            {
                try { if (Directory.Exists(stagingDir)) Directory.Delete(stagingDir, true); } catch { }
            }
        }

        public static void SafeDeleteObsolete(RevisionReport report)
        {
            if (report == null) return;
            foreach (RevisionItem item in report.Items)
            {
                if (item.Action != FileActionKind.ObsoleteDelete) continue;
                TryDeleteFile(item.FullPath);
            }
        }

        public static void MoveWithRetry(string src, string dst, int attempts, int delayMs)
        {
            string parent = Path.GetDirectoryName(dst);
            if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent)) Directory.CreateDirectory(parent);
            for (int i = 1; i <= attempts; i++)
            {
                try
                {
                    if (File.Exists(dst)) File.Delete(dst);
                    File.Move(src, dst);
                    return;
                }
                catch (IOException) { if (i == attempts) throw; Thread.Sleep(delayMs); }
                catch (UnauthorizedAccessException) { if (i == attempts) throw; Thread.Sleep(delayMs); }
            }
        }

        public static void TryDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    File.Delete(path);
            }
            catch { }
        }
    }
}
