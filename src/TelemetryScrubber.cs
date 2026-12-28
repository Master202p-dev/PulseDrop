using System;
using System.Text.RegularExpressions;

namespace PulseDrop
{
    /// <summary>
    /// Client-side PII scrubber for opt-in anonymous diagnostics (strictly C# 5).
    /// Removes URLs, emails, secrets, user names/paths, and IP addresses before saving or sending.
    /// </summary>
    public static class TelemetryScrubber
    {
        private static readonly Regex RxUserWin = new Regex(@"(?i)([a-z]:\\Users\\)[^\\/\r\n""']+", RegexOptions.Compiled);
        private static readonly Regex RxUserPosix = new Regex(@"(?i)(/(?:home|users)/)[^/\r\n""']+", RegexOptions.Compiled);
        private static readonly Regex RxUrl = new Regex(@"(?i)\b(?:https?|ftp)://[^\s""'<>]+", RegexOptions.Compiled);
        private static readonly Regex RxEmail = new Regex(@"(?i)\b[\w.+-]+@[\w-]+\.[\w.-]+\b", RegexOptions.Compiled);
        private static readonly Regex RxIpv4 = new Regex(@"\b(?:\d{1,3}\.){3}\d{1,3}\b", RegexOptions.Compiled);
        private static readonly Regex RxSecret = new Regex(@"(?i)(token|apikey|api_key|password|secret|cookie|authorization|webhook)\s*[:=]\s*[^\s;,&""']+", RegexOptions.Compiled);
        private static readonly Regex RxWinPath = new Regex(@"(?i)\b[a-z]:\\(?:[^\\/:*?""|\r\n]+\\)+[^\\/:*?""<>|\r\n""']*", RegexOptions.Compiled);

        public static string Clean(string input, int maxLen)
        {
            if (string.IsNullOrEmpty(input)) return "";
            string s = input;
            s = RxUrl.Replace(s, "<URL>");
            s = RxEmail.Replace(s, "<EMAIL>");
            s = RxSecret.Replace(s, "$1=<REDACTED>");
            s = RxUserWin.Replace(s, "$1<USER>");
            s = RxUserPosix.Replace(s, "$1<USER>");
            s = RxIpv4.Replace(s, "<IP>");
            s = RxWinPath.Replace(s, delegate (Match m)
            {
                string val = m.Value;
                if (val.IndexOf("<USER>", StringComparison.OrdinalIgnoreCase) >= 0) return "<USER_PATH>";
                if (val.IndexOf("\\Windows\\", StringComparison.OrdinalIgnoreCase) >= 0) return val;
                return "<PATH>";
            });
            if (maxLen > 0 && s.Length > maxLen) s = s.Substring(0, maxLen) + "...";
            return s;
        }
    }
}
