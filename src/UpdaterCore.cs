using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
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
        private static readonly HashSet<string> ProtectedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mp4", ".mkv", ".mov", ".avi", ".webm", ".ts", ".m4v", ".flv", ".wmv", ".mpg", ".mpeg",
            ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp", ".heic", ".raw", ".psd", ".svg", ".ico",
            ".mp3", ".wav", ".flac", ".aac", ".ogg", ".m4a", ".opus", ".wma",
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".md", ".csv", ".json",
            ".zip", ".rar", ".7z", ".tar", ".gz", ".srt", ".vtt", ".ass", ".prproj", ".aep", ".veg"
        };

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

        public static AppManifest FetchOnlineManifest(string url)
        {
            string bust = url + (url.IndexOf('?') >= 0 ? "&" : "?") + "t=" + DateTime.UtcNow.Ticks.ToString();
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(bust);
            req.UserAgent = "PulseDrop/" + AppInfo.Version;
            req.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            req.Timeout = 10000;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                return ParseManifest(sr.ReadToEnd());
            }
        }

        public static bool IsNewerVersion(string candidate, string current)
        {
            try
            {
                Version v1 = new Version(candidate.Trim().TrimStart('v', 'V'));
                Version v2 = new Version(current.Trim().TrimStart('v', 'V'));
                return v1.CompareTo(v2) > 0;
            }
            catch
            {
                return false;
            }
        }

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
                // Subfolders are always protected and untouched
                string[] subdirs = Directory.GetDirectories(installDir);
                foreach (string sd in subdirs)
                {
                    RevisionItem sub = new RevisionItem();
                    sub.Name = Path.GetFileName(sd) + "\\";
                    sub.FullPath = sd;
                    sub.Action = FileActionKind.ProtectedUserFile;
                    sub.Reason = Loc.T("Подпапка защищена", "Subfolder protected");
                    report.ProtectedCount++;
                    report.Items.Add(sub);
                }

                // Classify top-level files
                string[] existingFiles = Directory.GetFiles(installDir);
                foreach (string file in existingFiles)
                {
                    string name = Path.GetFileName(file);
                    if (expectedNames.Contains(name)) continue;

                    string ext = Path.GetExtension(file);
                    RevisionItem ri = new RevisionItem();
                    ri.Name = name;
                    ri.FullPath = file;

                    // Explicit obsolete list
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

                    // Obsolete wildcard patterns scoped to PulseDrop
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

                    // Legacy exe/dll strictly matching PulseDrop ProductName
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
                        // Never touch user media, docs, archives, configs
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
                        // Fail-safe: unknown files are NEVER deleted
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

        public static void VerifyAndInstallFile(string tempPath, string destPath, string expectedSha256)
        {
            if (!File.Exists(tempPath))
                throw new FileNotFoundException("Downloaded temp file missing", tempPath);

            string actual = ComputeSha256(tempPath);
            if (!string.IsNullOrEmpty(expectedSha256) &&
                !string.Equals(actual, expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(tempPath); } catch { }
                throw new InvalidDataException("SHA-256 mismatch! Expected " + expectedSha256 + ", got " + actual);
            }

            string dir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            if (File.Exists(destPath))
            {
                string oldBackup = destPath + ".old";
                try { if (File.Exists(oldBackup)) File.Delete(oldBackup); } catch { }
                try
                {
                    File.Move(destPath, oldBackup);
                    File.Move(tempPath, destPath);
                    try { File.Delete(oldBackup); } catch { }
                    return;
                }
                catch
                {
                    if (!File.Exists(destPath) && File.Exists(oldBackup))
                        File.Move(oldBackup, destPath);
                    throw;
                }
            }
            File.Move(tempPath, destPath);
        }

        public static void SafeDeleteObsolete(RevisionReport report)
        {
            if (report == null) return;
            foreach (RevisionItem item in report.Items)
            {
                if (item.Action != FileActionKind.ObsoleteDelete) continue;
                try
                {
                    if (File.Exists(item.FullPath))
                        File.Delete(item.FullPath);
                }
                catch { }
            }
        }
    }
}
