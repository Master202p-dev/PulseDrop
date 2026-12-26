using System;

namespace PulseDrop
{
    public static class Loc
    {
        private static string _lang = "ru";

        public static event Action LanguageChanged;

        public static string Current
        {
            get { return _lang; }
        }

        public static bool IsEn
        {
            get { return string.Equals(_lang, "en", StringComparison.OrdinalIgnoreCase); }
        }

        public static void SetLanguage(string code)
        {
            string normalized = string.Equals(code, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ru";
            if (_lang == normalized) return;
            _lang = normalized;
            Action handler = LanguageChanged;
            if (handler != null) handler();
        }

        public static void InitLanguage(string code)
        {
            _lang = string.Equals(code, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ru";
        }

        public static string T(string ru, string en)
        {
            return IsEn ? en : ru;
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "";
            string[] unitsRu = new string[] { "Б", "КБ", "МБ", "ГБ", "ТБ" };
            string[] unitsEn = new string[] { "B", "KB", "MB", "GB", "TB" };
            string[] units = IsEn ? unitsEn : unitsRu;
            double val = bytes;
            int idx = 0;
            while (val >= 1024.0 && idx < units.Length - 1)
            {
                val /= 1024.0;
                idx++;
            }
            if (idx >= 2)
                return string.Format("{0:0.0} {1}", val, units[idx]);
            return string.Format("{0:0} {1}", val, units[idx]);
        }
    }
}
