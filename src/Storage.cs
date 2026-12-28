using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace PulseDrop
{
    public static class Storage
    {
        private static readonly object SyncLock = new object();

        public static string AppDataDir
        {
            get
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(root, AppInfo.Name);
            }
        }

        public static string BinDir
        {
            get { return Path.Combine(AppDataDir, "bin"); }
        }

        public static string SettingsPath
        {
            get { return Path.Combine(AppDataDir, "settings.json"); }
        }

        public static string HistoryPath
        {
            get { return Path.Combine(AppDataDir, "history.json"); }
        }

        public static string FeedsPath
        {
            get { return Path.Combine(AppDataDir, "feeds.json"); }
        }

        private static JavaScriptSerializer CreateSerializer()
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 20 * 1024 * 1024;
            return ser;
        }

        private static void WriteAtomic(string path, string content)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content, new UTF8Encoding(false));
            if (File.Exists(path))
                File.Delete(path);
            File.Move(tmp, path);
        }

        public static AppSettings LoadSettings()
        {
            lock (SyncLock)
            {
                try
                {
                    if (File.Exists(SettingsPath))
                    {
                        string raw = File.ReadAllText(SettingsPath, Encoding.UTF8);
                        AppSettings s = CreateSerializer().Deserialize<AppSettings>(raw);
                        if (s != null)
                        {
                            if (string.IsNullOrEmpty(s.DownloadDir))
                                s.DownloadDir = AppSettings.GetDefaultDownloadDir();
                            if (s.RecentDirs == null)
                                s.RecentDirs = new List<string>();
                            if (string.IsNullOrEmpty(s.Quality))
                                s.Quality = "1080p";
                            if (string.IsNullOrEmpty(s.Container))
                                s.Container = "mp4";
                            if (string.IsNullOrEmpty(s.AudioLang))
                                s.AudioLang = "auto";
                            if (string.IsNullOrEmpty(s.FilenameTemplate))
                                s.FilenameTemplate = "%(title).150s [%(id)s].%(ext)s";
                            if (string.IsNullOrEmpty(s.Lang))
                                s.Lang = "ru";
                            if (string.IsNullOrEmpty(s.Theme))
                                s.Theme = "dark";
                            if (s.InstallId == null)
                                s.InstallId = "";
                            return s;
                        }
                    }
                }
                catch { }
                AppSettings fresh = new AppSettings();
                string uiLang = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                fresh.Lang = string.Equals(uiLang, "ru", StringComparison.OrdinalIgnoreCase) ? "ru" : "en";
                return fresh;
            }
        }

        public static void SaveSettings(AppSettings settings)
        {
            lock (SyncLock)
            {
                try
                {
                    string json = FormatJson(CreateSerializer().Serialize(settings));
                    WriteAtomic(SettingsPath, json);
                }
                catch { }
            }
        }

        public static void AddRecentDir(AppSettings settings, string dir)
        {
            if (settings == null || string.IsNullOrEmpty(dir)) return;
            string norm = dir.Trim().TrimEnd('\\');
            if (norm.Length == 2 && norm[1] == ':') norm += "\\";
            if (settings.RecentDirs == null) settings.RecentDirs = new List<string>();
            for (int i = settings.RecentDirs.Count - 1; i >= 0; i--)
            {
                if (string.Equals(settings.RecentDirs[i].TrimEnd('\\'), norm.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    settings.RecentDirs.RemoveAt(i);
            }
            settings.RecentDirs.Insert(0, norm);
            while (settings.RecentDirs.Count > 6)
                settings.RecentDirs.RemoveAt(settings.RecentDirs.Count - 1);
            settings.DownloadDir = norm;
            SaveSettings(settings);
        }

        public static List<DownloadTask> LoadHistory()
        {
            lock (SyncLock)
            {
                try
                {
                    if (File.Exists(HistoryPath))
                    {
                        string raw = File.ReadAllText(HistoryPath, Encoding.UTF8);
                        List<DownloadTask> list = CreateSerializer().Deserialize<List<DownloadTask>>(raw);
                        if (list != null)
                        {
                            foreach (DownloadTask t in list)
                            {
                                if (t.Status == "queued" || t.Status == "downloading" || t.Status == "processing")
                                {
                                    t.Status = "cancelled";
                                    t.StatusText = Loc.T("Прервано при закрытии", "Interrupted on exit");
                                }
                            }
                            return list;
                        }
                    }
                }
                catch { }
                return new List<DownloadTask>();
            }
        }

        public static void SaveHistory(List<DownloadTask> tasks)
        {
            lock (SyncLock)
            {
                try
                {
                    List<DownloadTask> slice = tasks.Count > 400 ? tasks.GetRange(0, 400) : tasks;
                    string json = CreateSerializer().Serialize(slice);
                    WriteAtomic(HistoryPath, json);
                }
                catch { }
            }
        }

        public static List<FeedItem> LoadFeeds()
        {
            lock (SyncLock)
            {
                try
                {
                    if (File.Exists(FeedsPath))
                    {
                        string raw = File.ReadAllText(FeedsPath, Encoding.UTF8);
                        List<FeedItem> list = CreateSerializer().Deserialize<List<FeedItem>>(raw);
                        if (list != null) return list;
                    }
                }
                catch { }
                return new List<FeedItem>();
            }
        }

        public static void SaveFeeds(List<FeedItem> feeds)
        {
            lock (SyncLock)
            {
                try
                {
                    string json = CreateSerializer().Serialize(feeds);
                    WriteAtomic(FeedsPath, json);
                }
                catch { }
            }
        }

        public static string FormatJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return "";
            StringBuilder sb = new StringBuilder();
            int indent = 0;
            bool inString = false;
            bool escaped = false;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (escaped)
                {
                    sb.Append(ch);
                    escaped = false;
                    continue;
                }
                if (ch == '\\' && inString)
                {
                    sb.Append(ch);
                    escaped = true;
                    continue;
                }
                if (ch == '"')
                {
                    inString = !inString;
                    sb.Append(ch);
                    continue;
                }
                if (inString)
                {
                    sb.Append(ch);
                    continue;
                }
                if (ch == '{' || ch == '[')
                {
                    sb.Append(ch);
                    sb.Append("\r\n");
                    indent++;
                    sb.Append(new string(' ', indent * 2));
                }
                else if (ch == '}' || ch == ']')
                {
                    sb.Append("\r\n");
                    indent = Math.Max(0, indent - 1);
                    sb.Append(new string(' ', indent * 2));
                    sb.Append(ch);
                }
                else if (ch == ',')
                {
                    sb.Append(",\r\n");
                    sb.Append(new string(' ', indent * 2));
                }
                else if (ch == ':')
                {
                    sb.Append(": ");
                }
                else
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }
}
