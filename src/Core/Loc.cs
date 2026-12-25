using System;
using System.Collections.Generic;
using System.Globalization;

namespace ArtCore.Browser.Core
{
    /// <summary>All interface text in Russian and English. In code: Loc.T("key"); in XAML: {l:T key}.</summary>
    public static partial class Loc
    {
        public static string Lang { get; private set; } = "ru";
        public static CultureInfo Culture { get; private set; } = new CultureInfo("ru-RU");
        public static event Action? Changed;

        public static void SetLanguage(string lang)
        {
            lang = lang == "en" ? "en" : "ru";
            if (lang == Lang) return;
            Lang = lang;
            Culture = new CultureInfo(lang == "en" ? "en-US" : "ru-RU");
            Changed?.Invoke();
        }

        public static string T(string key)
        {
            if (S.TryGetValue(key, out var v)) return Lang == "en" ? v[1] : v[0];
            return key;
        }

        public static string T(string key, params object[] args)
        {
            try { return string.Format(Culture, T(key), args); }
            catch (FormatException) { return T(key); }
        }

        public static bool Has(string key) => S.ContainsKey(key);

        public static IEnumerable<KeyValuePair<string, string[]>> All() => S;

        static readonly Dictionary<string, string[]> S = new Dictionary<string, string[]>(StringComparer.Ordinal);

        static void Add(string key, string ru, string en)
        {
            if (S.ContainsKey(key)) throw new InvalidOperationException("duplicate key " + key);
            S[key] = new[] { ru, en };
        }

        static Loc()
        {
            Common();
            Window();
            Panels();
            SettingsPage();
            V21();
            V22();
            V23();
            V24();
            V25();
            V31();
            V32();
            V33();
        }
    }
}
