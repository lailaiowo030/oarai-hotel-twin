using System.Collections.Generic;

namespace Oarai.Core
{
    /// <summary>Very small localisation table: Traditional Chinese, Japanese, English, Korean.</summary>
    public static class Loc
    {
        public static readonly string[] Languages = { "zh", "ja", "en", "ko" };
        public static readonly string[] LanguageNames = { "繁體中文", "日本語", "English", "한국어" };

        static readonly Dictionary<string, string[]> s_Table = new Dictionary<string, string[]>();
        public static string Language { get; private set; } = "zh";

        public static void SetLanguage(string lang)
        {
            if (System.Array.IndexOf(Languages, lang) < 0) lang = "zh";
            if (lang == Language) return;
            Language = lang;
            EventBus.Publish(new LanguageChanged { Language = lang });
        }

        public static void Add(string key, string zh, string ja, string en, string ko) =>
            s_Table[key] = new[] { zh, ja, en, ko };

        public static bool Has(string key) => key != null && s_Table.ContainsKey(key);

        /// <summary>Text for the key in the current language (falls back to Japanese, then the key itself).</summary>
        public static string T(string key)
        {
            if (key == null) return string.Empty;
            if (!s_Table.TryGetValue(key, out var row)) return key;
            int i = System.Array.IndexOf(Languages, Language);
            var s = i >= 0 && i < row.Length ? row[i] : null;
            return string.IsNullOrEmpty(s) ? (row.Length > 1 && !string.IsNullOrEmpty(row[1]) ? row[1] : key) : s;
        }

        public static string Pick(string zh, string ja, string en, string ko)
        {
            switch (Language)
            {
                case "ja": return string.IsNullOrEmpty(ja) ? zh : ja;
                case "en": return string.IsNullOrEmpty(en) ? ja : en;
                case "ko": return string.IsNullOrEmpty(ko) ? en : ko;
                default: return string.IsNullOrEmpty(zh) ? ja : zh;
            }
        }
    }
}
