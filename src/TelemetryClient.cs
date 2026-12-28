using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace PulseDrop
{
    /// <summary>
    /// Strict Opt-In anonymous telemetry & crash reporting client (zero secrets, strictly C# 5).
    /// When opt-in is false: 0 HTTP requests and 0 files written to telemetry/.
    /// </summary>
    public static class TelemetryClient
    {
        public const string DefaultEndpointUrl = "https://master202p-telemetry.master202p.workers.dev/v1/event";
        private const int MAX_EVENTS_PER_DAY = 20;
        private const int HTTP_TIMEOUT_MS = 4000;
        private const int MAX_PENDING_FILES = 15;
        private const int MAX_ACTION_LOG = 60;
        private const int BREADCRUMB_LIMIT = 15;

        private static readonly object _sync = new object();
        private static readonly HashSet<string> _sentFingerprints = new HashSet<string>();
        private static readonly List<string> _actionLog = new List<string>();
        private static string _appName = AppInfo.Name;
        private static string _appVersion = "1.4";
        private static string _endpointUrl = DefaultEndpointUrl;
        private static string _lang = "ru";
        private static bool _enabled;
        private static string _installId = "";
        private static int _sentToday;
        private static string _dayKey = "";
        private static int _sessionActions;
        private static DateTime _sessionStartUtc = DateTime.UtcNow;
        private static Func<Dictionary<string, object>> _contextProvider;

        public static bool IsEnabled { get { lock (_sync) { return _enabled; } } }
        public static string InstallId { get { lock (_sync) { return _installId; } } }

        public static string QueueDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    string.IsNullOrEmpty(_appName) ? AppInfo.Name : _appName,
                    "telemetry");
            }
        }

        public static string ActionLogPath
        {
            get { return Path.Combine(QueueDir, "action-log.jsonl"); }
        }

        public static void SetContextProvider(Func<Dictionary<string, object>> provider)
        {
            lock (_sync) { _contextProvider = provider; }
        }

        public static void Init(string appName, string appVersion, string endpointUrl, bool optIn, string installId, string lang)
        {
            lock (_sync)
            {
                _appName = string.IsNullOrEmpty(appName) ? AppInfo.Name : appName;
                _appVersion = NormalizeXY(appVersion);
                _endpointUrl = endpointUrl ?? "";
                _enabled = optIn;
                _installId = string.IsNullOrEmpty(installId) ? Guid.NewGuid().ToString("N") : installId;
                _lang = lang == "en" ? "en" : "ru";
                _sessionStartUtc = DateTime.UtcNow;
                _sessionActions = 0;
            }
            if (optIn)
            {
                LoadActionLogFromDisk();
                FlushPendingAsync();
            }
            else
            {
                ClearAllLocalData();
            }
        }

        public static void SetLanguage(string lang)
        {
            lock (_sync) { _lang = lang == "en" ? "en" : "ru"; }
        }

        public static void SetEnabled(bool optIn, out string newInstallId)
        {
            lock (_sync)
            {
                _enabled = optIn;
                if (!optIn)
                {
                    _installId = Guid.NewGuid().ToString("N");
                    _actionLog.Clear();
                    _sessionActions = 0;
                }
                newInstallId = _installId;
            }
            if (!optIn) ClearAllLocalData();
        }

        public static string GetSessionLabel()
        {
            TimeSpan ts = DateTime.UtcNow - _sessionStartUtc;
            int totalSec = Math.Max(0, (int)ts.TotalSeconds);
            string dur = totalSec >= 60 ? ((totalSec / 60) + "m" + (totalSec % 60).ToString("00") + "s") : (totalSec + "s");
            return dur + " / " + _sessionActions + " acts";
        }

        public static void RecordAction(string action, bool ok, long durationMs, string detail)
        {
            string cleanAct = TelemetryScrubber.Clean(action ?? "-", 36).Replace("|", "/");
            string cleanDet = TelemetryScrubber.Clean(detail ?? "", 80).Replace("|", "/");
            string line = DateTime.UtcNow.ToString("HH:mm:ss") + "Z | " + cleanAct + " | " + (ok ? "OK" : "FAIL") + " | " + Math.Max(0, durationMs) + "ms";
            if (!string.IsNullOrEmpty(cleanDet)) line += " | " + cleanDet;

            bool shouldWrite = false;
            lock (_sync)
            {
                _sessionActions++;
                _actionLog.Add(line);
                if (_actionLog.Count > MAX_ACTION_LOG)
                    _actionLog.RemoveAt(0);
                shouldWrite = _enabled;
            }

            if (shouldWrite)
            {
                try
                {
                    Directory.CreateDirectory(QueueDir);
                    File.AppendAllText(ActionLogPath, line + "\n", new UTF8Encoding(false));
                }
                catch { }
            }
        }

        public static List<string> GetActionLogSnapshot(int maxLines)
        {
            lock (_sync)
            {
                if (maxLines <= 0 || maxLines >= _actionLog.Count)
                    return new List<string>(_actionLog);
                return _actionLog.GetRange(_actionLog.Count - maxLines, maxLines);
            }
        }

        public static string BuildEventJson(string eventType, string action, Exception ex, long durationMs, bool ok, Dictionary<string, object> tools)
        {
            Dictionary<string, object> ctx = tools;
            if (ctx == null)
            {
                Func<Dictionary<string, object>> prov;
                lock (_sync) { prov = _contextProvider; }
                if (prov != null)
                {
                    try { ctx = prov(); } catch { ctx = null; }
                }
            }

            Dictionary<string, object> safeTools = new Dictionary<string, object>();
            if (ctx != null)
            {
                int count = 0;
                foreach (KeyValuePair<string, object> kv in ctx)
                {
                    if (count >= 16) break;
                    string k = TelemetryScrubber.Clean(kv.Key, 28);
                    string v = TelemetryScrubber.Clean(kv.Value != null ? kv.Value.ToString() : "", 48);
                    if (!string.IsNullOrEmpty(k)) { safeTools[k] = v; count++; }
                }
            }

            Dictionary<string, object> d = new Dictionary<string, object>();
            lock (_sync)
            {
                d["app"] = _appName;
                d["version"] = _appVersion;
                d["event"] = string.IsNullOrEmpty(eventType) ? "op" : eventType;
                d["ts_utc"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
                d["install_id"] = _installId;
                d["lang"] = _lang;
            }
            d["os_ver"] = Environment.OSVersion.Version.ToString();
            d["arch"] = Environment.Is64BitOperatingSystem ? "x64" : "x86";
            d["dotnet"] = Environment.Version.ToString();
            d["action"] = TelemetryScrubber.Clean(action, 64);
            d["duration_ms"] = Math.Max(0, durationMs);
            d["ok"] = ok;
            try { d["mem_mb"] = (int)(Process.GetCurrentProcess().WorkingSet64 / (1024 * 1024)); } catch { d["mem_mb"] = 0; }
            d["free_disk_gb"] = GetFreeDiskGb();
            if (safeTools.Count > 0) d["tools"] = safeTools;

            if (eventType == "log")
                d["action_log"] = GetActionLogSnapshot(MAX_ACTION_LOG);
            else if (eventType == "op" || eventType == "error" || eventType == "crash")
                d["action_log"] = GetActionLogSnapshot(BREADCRUMB_LIMIT);

            if (ex != null)
            {
                string excType = ex.GetType().FullName ?? "Exception";
                string msg = TelemetryScrubber.Clean(ex.Message, 400);
                string stack = TelemetryScrubber.Clean(ex.StackTrace ?? "", 2000);
                d["exc_type"] = excType;
                d["message"] = msg;
                d["stack"] = stack;
                d["fingerprint"] = ComputeFingerprint(_appName + "|" + _appVersion + "|" + excType + "|" + TopFrame(stack));
            }

            JavaScriptSerializer js = new JavaScriptSerializer();
            return js.Serialize(d);
        }

        public static string BuildSamplePayloadJson()
        {
            return BuildEventJson("start", "preview_sample", null, 0, true, null);
        }

        public static string BuildActionLogReportJson(string action)
        {
            return BuildEventJson("log", string.IsNullOrEmpty(action) ? "manual_send_logs" : action, null, 0, true, null);
        }

        public static void TrackEventAsync(string eventType, string action, Exception ex, long durationMs, bool ok, Dictionary<string, object> tools)
        {
            bool active;
            string ep;
            lock (_sync) { active = _enabled; ep = _endpointUrl; }
            if (!active || string.IsNullOrEmpty(ep)) return;

            string fp = "";
            if (ex != null)
            {
                string cleanStack = TelemetryScrubber.Clean(ex.StackTrace ?? "", 2000);
                fp = ComputeFingerprint(_appName + "|" + _appVersion + "|" + (ex.GetType().FullName ?? "Exception") + "|" + TopFrame(cleanStack));
            }
            if (!ReserveQuota(fp)) return;

            string json = BuildEventJson(eventType, action, ex, durationMs, ok, tools);
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (!TryPostJson(json)) SavePending(json);
            });
        }

        public static bool SendActionLogNow(string action)
        {
            if (string.IsNullOrEmpty(_endpointUrl)) return false;
            LoadActionLogFromDisk();
            string json = BuildActionLogReportJson(action);
            return TryPostJson(json);
        }

        public static bool SendReportNow(string json)
        {
            return TryPostJson(json);
        }

        /// <summary>Synchronous crash persistence (&lt;10 ms, no network blocking).</summary>
        public static string SaveCrashForNextLaunch(string action, Exception ex, Dictionary<string, object> tools)
        {
            RecordAction("crash:" + (action ?? "unhandled"), false, 0, ex != null ? ex.GetType().Name : "");
            string json = BuildEventJson("crash", action, ex, 0, false, tools);
            bool active;
            lock (_sync) { active = _enabled; }
            if (active) SavePending(json);
            return json;
        }

        /// <summary>Saves session summary synchronously on clean exit (&lt;5 ms) if opt-in and &gt;= 2 actions occurred.</summary>
        public static void SaveSessionSummaryOnExit()
        {
            bool active;
            int acts;
            lock (_sync) { active = _enabled; acts = _sessionActions; }
            if (!active || acts < 2) return;
            string json = BuildActionLogReportJson("session_summary");
            SavePending(json);
        }

        public static void FlushPendingAsync()
        {
            bool active;
            string ep;
            lock (_sync) { active = _enabled; ep = _endpointUrl; }
            if (!active || string.IsNullOrEmpty(ep)) return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (!Directory.Exists(QueueDir)) return;
                    string[] files = Directory.GetFiles(QueueDir, "pending-*.json");
                    Array.Sort(files);
                    for (int i = 0; i < files.Length; i++)
                    {
                        bool stillOn;
                        lock (_sync) { stillOn = _enabled; }
                        if (!stillOn) break;
                        string payload = File.ReadAllText(files[i], Encoding.UTF8);
                        if (TryPostJson(payload))
                        {
                            try { File.Delete(files[i]); } catch { }
                        }
                        else break;
                    }
                }
                catch { }
            });
        }

        private static void LoadActionLogFromDisk()
        {
            try
            {
                if (!File.Exists(ActionLogPath)) return;
                string[] lines = File.ReadAllLines(ActionLogPath, Encoding.UTF8);
                lock (_sync)
                {
                    if (_actionLog.Count > 0) return;
                    int start = Math.Max(0, lines.Length - MAX_ACTION_LOG);
                    for (int i = start; i < lines.Length; i++)
                    {
                        if (!string.IsNullOrWhiteSpace(lines[i]))
                            _actionLog.Add(lines[i].Trim());
                    }
                }
            }
            catch { }
        }

        private static bool ReserveQuota(string fp)
        {
            lock (_sync)
            {
                string today = DateTime.UtcNow.ToString("yyyy-MM-dd");
                if (_dayKey != today) { _dayKey = today; _sentToday = 0; _sentFingerprints.Clear(); }
                if (_sentToday >= MAX_EVENTS_PER_DAY) return false;
                if (!string.IsNullOrEmpty(fp) && _sentFingerprints.Contains(fp)) return false;
                _sentToday++;
                if (!string.IsNullOrEmpty(fp)) _sentFingerprints.Add(fp);
                return true;
            }
        }

        private static bool TryPostJson(string json)
        {
            string ep;
            lock (_sync) { ep = _endpointUrl; }
            if (string.IsNullOrEmpty(ep) || string.IsNullOrEmpty(json) || Encoding.UTF8.GetByteCount(json) > 16000)
                return false;
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(ep);
                req.Method = "POST";
                req.ContentType = "application/json; charset=utf-8";
                req.Timeout = HTTP_TIMEOUT_MS;
                req.ReadWriteTimeout = HTTP_TIMEOUT_MS;
                req.UserAgent = "PulseDrop-Telemetry/" + _appVersion;
                byte[] data = Encoding.UTF8.GetBytes(json);
                req.ContentLength = data.Length;
                using (Stream st = req.GetRequestStream()) st.Write(data, 0, data.Length);
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    int code = (int)resp.StatusCode;
                    return code >= 200 && code < 300;
                }
            }
            catch (Exception ex)
            {
                LogDebugSafe(ex.GetType().Name + ": " + ex.Message);
                return false;
            }
        }

        private static void LogDebugSafe(string msg)
        {
            try
            {
                bool active;
                lock (_sync) { active = _enabled; }
                if (!active) return;
                Directory.CreateDirectory(QueueDir);
                string dbg = Path.Combine(QueueDir, "telemetry-debug.log");
                File.WriteAllText(dbg, DateTime.UtcNow.ToString("o") + " " + TelemetryScrubber.Clean(msg, 200), new UTF8Encoding(false));
            }
            catch { }
        }

        private static void SavePending(string json)
        {
            try
            {
                Directory.CreateDirectory(QueueDir);
                string[] existing = Directory.GetFiles(QueueDir, "pending-*.json");
                if (existing.Length >= MAX_PENDING_FILES)
                {
                    Array.Sort(existing);
                    try { File.Delete(existing[0]); } catch { }
                }
                string path = Path.Combine(QueueDir, "pending-" + DateTime.UtcNow.Ticks + ".json");
                File.WriteAllText(path, json, new UTF8Encoding(false));
            }
            catch { }
        }

        private static void ClearAllLocalData()
        {
            try
            {
                if (!Directory.Exists(QueueDir)) return;
                string[] files = Directory.GetFiles(QueueDir, "pending-*.json");
                for (int i = 0; i < files.Length; i++)
                {
                    try { File.Delete(files[i]); } catch { }
                }
                try { if (File.Exists(ActionLogPath)) File.Delete(ActionLogPath); } catch { }
                string dbg = Path.Combine(QueueDir, "telemetry-debug.log");
                try { if (File.Exists(dbg)) File.Delete(dbg); } catch { }
            }
            catch { }
        }

        private static string NormalizeXY(string ver)
        {
            if (string.IsNullOrEmpty(ver)) return "1.4";
            string s = ver.Trim().TrimStart('v', 'V');
            string[] p = s.Split('.');
            if (p.Length >= 2) return p[0] + "." + p[1];
            return "1.4";
        }

        private static string TopFrame(string stack)
        {
            if (string.IsNullOrEmpty(stack)) return "";
            string[] lines = stack.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return lines.Length > 0 ? lines[0].Trim() : "";
        }

        private static string ComputeFingerprint(string raw)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] b = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
                StringBuilder sb = new StringBuilder(16);
                for (int i = 0; i < 8; i++) sb.Append(b[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static int GetFreeDiskGb()
        {
            try
            {
                string root = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
                DriveInfo di = new DriveInfo(root);
                return (int)(di.AvailableFreeSpace / (1024L * 1024L * 1024L));
            }
            catch { return -1; }
        }
    }
}
