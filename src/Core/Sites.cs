using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ArtCore.Browser.Core
{
    // ====================================================================== settings of one site

    /// <summary>What the user decided for one site. "" = ask / the default, "allow", "block".</summary>
    public class SiteSetting
    {
        public string Host { get; set; } = "";
        public string Camera { get; set; } = "";
        public string Microphone { get; set; } = "";
        public string Location { get; set; } = "";
        public string Notifications { get; set; } = "";
        public string Popups { get; set; } = "";
        public string JavaScript { get; set; } = "";
        public string Images { get; set; } = "";
        public string Sound { get; set; } = "";
        public int Zoom { get; set; }                    // 0: the default zoom
        public string DarkMode { get; set; } = "";       // "" follows the global switch, "on", "off"
        public bool HttpOk { get; set; }                 // HTTPS-only mode: this site may stay on http
        public DateTime Changed { get; set; } = DateTime.UtcNow;

        public static readonly string[] Permissions = { "Camera", "Microphone", "Location", "Notifications", "Popups", "JavaScript", "Images", "Sound" };

        public string Get(string name)
        {
            switch (name)
            {
                case "Camera": return Camera;
                case "Microphone": return Microphone;
                case "Location": return Location;
                case "Notifications": return Notifications;
                case "Popups": return Popups;
                case "JavaScript": return JavaScript;
                case "Images": return Images;
                case "Sound": return Sound;
                case "DarkMode": return DarkMode;
            }
            return "";
        }

        public void Set(string name, string value)
        {
            value = value == "allow" || value == "block" || value == "on" || value == "off" ? value : "";
            switch (name)
            {
                case "Camera": Camera = value; break;
                case "Microphone": Microphone = value; break;
                case "Location": Location = value; break;
                case "Notifications": Notifications = value; break;
                case "Popups": Popups = value; break;
                case "JavaScript": JavaScript = value; break;
                case "Images": Images = value; break;
                case "Sound": Sound = value; break;
                case "DarkMode": DarkMode = value; break;
            }
            Changed = DateTime.UtcNow;
        }

        public bool IsEmpty => Permissions.All(p => Get(p).Length == 0) && Zoom == 0 && DarkMode.Length == 0 && !HttpOk;
    }

    public class SiteData
    {
        public List<SiteSetting> Sites { get; set; } = new List<SiteSetting>();
    }

    public class SiteStore
    {
        readonly string? _path;
        public SiteData Data { get; }
        public event Action? Changed;

        public SiteStore(string? path = null)
        {
            _path = path;
            Data = path != null ? JsonFile.Load<SiteData>(path) : new SiteData();
            if (Data.Sites == null) Data.Sites = new List<SiteSetting>();
        }

        public static SiteStore Open() => new SiteStore(AppPaths.DataFile("sites.json"));

        public static string Norm(string host) => (host ?? "").Trim().ToLowerInvariant().TrimEnd('.').Replace("www.", "");

        /// <summary>The site's settings ("" or unknown: null). A setting for example.com covers its subdomains too.</summary>
        public SiteSetting? Find(string host)
        {
            host = Norm(host);
            if (host.Length == 0) return null;
            return Data.Sites.FirstOrDefault(s => s.Host == host)
                   ?? Data.Sites.Where(s => host.EndsWith("." + s.Host, StringComparison.Ordinal)).OrderByDescending(s => s.Host.Length).FirstOrDefault();
        }

        public string Get(string host, string permission) => Find(host)?.Get(permission) ?? "";
        public int Zoom(string host) => Find(host)?.Zoom ?? 0;

        public SiteSetting For(string host)
        {
            host = Norm(host);
            var s = Data.Sites.FirstOrDefault(x => x.Host == host);
            if (s == null) { s = new SiteSetting { Host = host }; Data.Sites.Add(s); }
            return s;
        }

        public void Set(string host, string permission, string value)
        {
            if (Norm(host).Length == 0) return;
            For(host).Set(permission, value);
            Done();
        }

        public void SetZoom(string host, int zoom)
        {
            if (Norm(host).Length == 0) return;
            var s = For(host);
            if (s.Zoom == (zoom == 100 ? 0 : zoom)) return;
            s.Zoom = zoom == 100 ? 0 : zoom;
            Done();
        }

        public void SetHttpOk(string host, bool ok)
        {
            if (Norm(host).Length == 0) return;
            For(host).HttpOk = ok;
            Done();
        }

        public void Reset(string host)
        {
            host = Norm(host);
            if (Data.Sites.RemoveAll(s => s.Host == host) > 0) { Save(); Changed?.Invoke(); }
        }

        void Done()
        {
            Data.Sites.RemoveAll(s => s.IsEmpty);
            Save();
            Changed?.Invoke();
        }

        public void Save() { if (_path != null) JsonFile.Save(_path, Data); }
    }

    // ====================================================================== passwords: generator, health

    public static class PasswordTools
    {
        const string Lower = "abcdefghijkmnopqrstuvwxyz", Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ", Digits = "23456789", Symbols = "!#$%&*+-=?@^_";

        /// <summary>A strong password: letters both cases, digits, symbols, no look-alike characters (l, I, O, 0, 1).</summary>
        public static string Generate(int length = 16, bool symbols = true)
        {
            length = Math.Max(8, Math.Min(64, length));
            var sets = symbols ? new[] { Lower, Upper, Digits, Symbols } : new[] { Lower, Upper, Digits };
            var all = string.Concat(sets);
            var chars = new char[length];
            using (var rng = RandomNumberGenerator.Create())
            {
                int Next(int max)
                {
                    var b = new byte[4];
                    uint limit = uint.MaxValue - uint.MaxValue % (uint)max;
                    uint v;
                    do { rng.GetBytes(b); v = BitConverter.ToUInt32(b, 0); } while (v >= limit);
                    return (int)(v % (uint)max);
                }
                for (int i = 0; i < length; i++) chars[i] = all[Next(all.Length)];
                // every kind at least once, at random places
                var places = Enumerable.Range(0, length).OrderBy(_ => Next(1000)).Take(sets.Length).ToList();
                for (int k = 0; k < sets.Length; k++) chars[places[k]] = sets[k][Next(sets[k].Length)];
            }
            return new string(chars);
        }

        static readonly string[] Common = { "password", "qwerty", "123456", "111111", "abc123", "iloveyou", "admin", "welcome", "letmein", "monkey",
                                            "dragon", "football", "baseball", "master", "пароль", "йцукен", "1q2w3e", "zaq1", "qazwsx" };

        /// <summary>0 very weak … 4 strong.</summary>
        public static int Strength(string pw)
        {
            if (string.IsNullOrEmpty(pw)) return 0;
            var low = pw.ToLowerInvariant();
            if (Common.Any(c => low.Contains(c)) && pw.Length < 14) return 0;
            int kinds = (Regex.IsMatch(pw, "[a-zа-яё]") ? 1 : 0) + (Regex.IsMatch(pw, "[A-ZА-ЯЁ]") ? 1 : 0) + (Regex.IsMatch(pw, "[0-9]") ? 1 : 0)
                        + (Regex.IsMatch(pw, "[^a-zA-Zа-яА-ЯёЁ0-9]") ? 1 : 0);
            if (pw.Distinct().Count() <= 3) return 0;
            int score = pw.Length >= 16 ? 3 : pw.Length >= 12 ? 2 : pw.Length >= 8 ? 1 : 0;
            score += kinds >= 3 ? 1 : 0;
            if (kinds == 1 && pw.Length < 12) score = Math.Min(score, 1);
            return Math.Max(0, Math.Min(4, score));
        }

        public static bool IsWeak(string pw) => Strength(pw) <= 1;

        /// <summary>Login ids with a weak password, and with a password used on another site too.</summary>
        public static (HashSet<string> weak, HashSet<string> reused) Health(IEnumerable<(string id, string origin, string password)> logins)
        {
            var list = logins.Where(l => l.password.Length > 0).ToList();
            var weak = new HashSet<string>(list.Where(l => IsWeak(l.password)).Select(l => l.id));
            var reused = new HashSet<string>(list.GroupBy(l => l.password).Where(g => g.Select(x => x.origin).Distinct().Count() > 1)
                                                 .SelectMany(g => g.Select(x => x.id)));
            return (weak, reused);
        }
    }

    // ====================================================================== addresses for forms

    public class AddressProfile
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
        public string Label { get; set; } = "";
        public string Name { get; set; } = "";
        public string Company { get; set; } = "";
        public string Email { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Street { get; set; } = "";
        public string City { get; set; } = "";
        public string Region { get; set; } = "";
        public string Zip { get; set; } = "";
        public string Country { get; set; } = "";

        public string Title => Label.Length > 0 ? Label : new[] { Name, Email, City }.FirstOrDefault(x => x.Length > 0) ?? "—";

        public static readonly string[] Fields = { "Name", "Company", "Email", "Phone", "Street", "City", "Region", "Zip", "Country" };
    }

    // ====================================================================== reading list and collections

    public class ReadingItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 10);
        public string Url { get; set; } = "";
        public string Title { get; set; } = "";
        public string Favicon { get; set; } = "";
        public string Collection { get; set; } = "";
        public string Note { get; set; } = "";
        public bool Read { get; set; }
        public DateTime Added { get; set; } = DateTime.UtcNow;
    }

    public class ReadingData
    {
        public List<ReadingItem> Items { get; set; } = new List<ReadingItem>();
        public List<string> Collections { get; set; } = new List<string>();
    }

    public class ReadingStore
    {
        readonly string? _path;
        public ReadingData Data { get; }
        public event Action? Changed;

        public ReadingStore(string? path = null)
        {
            _path = path;
            Data = path != null ? JsonFile.Load<ReadingData>(path) : new ReadingData();
            if (Data.Items == null) Data.Items = new List<ReadingItem>();
            if (Data.Collections == null) Data.Collections = new List<string>();
        }

        public static ReadingStore Open() => new ReadingStore(AppPaths.DataFile("reading.json"));

        void Done()
        {
            if (_path != null) JsonFile.Save(_path, Data);
            Changed?.Invoke();
        }

        public bool Has(string url) => Data.Items.Any(i => i.Url == url);

        public ReadingItem Add(string url, string title, string favicon, string collection = "")
        {
            var it = Data.Items.FirstOrDefault(i => i.Url == url);
            if (it == null)
            {
                it = new ReadingItem { Url = url, Title = title, Favicon = favicon };
                Data.Items.Insert(0, it);
            }
            it.Collection = collection.Trim();
            if (it.Collection.Length > 0 && !Data.Collections.Contains(it.Collection)) Data.Collections.Add(it.Collection);
            it.Read = false;
            Done();
            return it;
        }

        public void SetRead(string id, bool read)
        {
            var it = Data.Items.FirstOrDefault(i => i.Id == id);
            if (it == null) return;
            it.Read = read;
            Done();
        }

        public void Move(string id, string collection)
        {
            var it = Data.Items.FirstOrDefault(i => i.Id == id);
            if (it == null) return;
            it.Collection = collection.Trim();
            if (it.Collection.Length > 0 && !Data.Collections.Contains(it.Collection)) Data.Collections.Add(it.Collection);
            Done();
        }

        public void Remove(string id)
        {
            if (Data.Items.RemoveAll(i => i.Id == id) > 0) Done();
        }

        public void AddCollection(string name)
        {
            name = name.Trim();
            if (name.Length == 0 || Data.Collections.Contains(name)) return;
            Data.Collections.Add(name);
            Done();
        }

        /// <summary>The collection goes; its pages stay, without a collection.</summary>
        public void RemoveCollection(string name)
        {
            Data.Collections.Remove(name);
            foreach (var i in Data.Items.Where(i => i.Collection == name)) i.Collection = "";
            Done();
        }
    }

    // ====================================================================== keywords in the address bar

    public class SearchKeyword
    {
        public string Keyword { get; set; } = "";
        public string Name { get; set; } = "";
        public string Url { get; set; } = "";       // %s = the query
    }

    public static class SearchKeywords
    {
        public static List<SearchKeyword> Defaults(string lang) => new List<SearchKeyword>
        {
            new SearchKeyword { Keyword = "w", Name = "Wikipedia", Url = "https://" + (lang == "ru" ? "ru" : "en") + ".wikipedia.org/w/index.php?search=%s" },
            new SearchKeyword { Keyword = "y", Name = "YouTube", Url = "https://www.youtube.com/results?search_query=%s" },
            new SearchKeyword { Keyword = "g", Name = "Google", Url = "https://www.google.com/search?q=%s" },
            new SearchKeyword { Keyword = "d", Name = "DuckDuckGo", Url = "https://duckduckgo.com/?q=%s" },
            new SearchKeyword { Keyword = "ya", Name = "Яндекс", Url = "https://yandex.ru/search/?text=%s" },
            new SearchKeyword { Keyword = "gh", Name = "GitHub", Url = "https://github.com/search?q=%s" },
            new SearchKeyword { Keyword = "tr", Name = "Google Translate", Url = "https://translate.google.com/?sl=auto&tl=" + lang + "&text=%s" },
            new SearchKeyword { Keyword = "maps", Name = "OpenStreetMap", Url = "https://www.openstreetmap.org/search?query=%s" },
        };

        /// <summary>"w пушкин" → the Wikipedia search address; null when the text doesn't start with a keyword.</summary>
        public static (SearchKeyword kw, string url)? Expand(string input, IEnumerable<SearchKeyword> list)
        {
            input = (input ?? "").Trim();
            int sp = input.IndexOf(' ');
            if (sp <= 0 || sp == input.Length - 1) return null;
            var key = input.Substring(0, sp);
            var q = input.Substring(sp + 1).Trim();
            var kw = list.FirstOrDefault(k => string.Equals(k.Keyword, key, StringComparison.OrdinalIgnoreCase) && k.Url.Contains("%s"));
            if (kw == null) return null;
            return (kw, kw.Url.Replace("%s", Uri.EscapeDataString(q)));
        }
    }

    // ====================================================================== keyboard shortcuts and mouse gestures

    public static class Hotkeys
    {
        /// <summary>The commands that can have a shortcut, with the default one.</summary>
        public static readonly (string cmd, string key)[] Commands =
        {
            ("newTab", "Ctrl+T"), ("newWindow", "Ctrl+N"), ("newPrivate", "Ctrl+Shift+N"), ("closeTab", "Ctrl+W"), ("reopen", "Ctrl+Shift+T"),
            ("nextTab", "Ctrl+Tab"), ("prevTab", "Ctrl+Shift+Tab"), ("reload", "F5"), ("hardReload", "Ctrl+F5"), ("back", "Alt+Left"), ("forward", "Alt+Right"),
            ("home", "Alt+Home"), ("focusAddress", "Ctrl+L"), ("find", "Ctrl+F"), ("print", "Ctrl+P"), ("savePage", "Ctrl+S"), ("star", "Ctrl+D"),
            ("favorites", "Ctrl+Shift+O"), ("history", "Ctrl+H"), ("downloads", "Ctrl+J"), ("zoomIn", "Ctrl+Plus"), ("zoomOut", "Ctrl+Minus"),
            ("zoomReset", "Ctrl+0"), ("fullscreen", "F11"), ("devtools", "F12"), ("viewSource", "Ctrl+U"), ("capture", "Ctrl+Shift+S"),
            ("reader", "F9"), ("readAloud", "Ctrl+Shift+U"), ("palette", "Ctrl+Q"), ("split", "Ctrl+Shift+2"), ("sidebar", "Ctrl+Shift+E"),
            ("readingList", "Ctrl+Shift+R"), ("taskManager", "Shift+Esc"), ("toggleVertical", "Ctrl+Shift+,"), ("settings", ""), ("qr", ""),
            ("addReading", ""), ("historyPage", ""), ("darkSite", ""), ("alwaysOnTop", "Ctrl+Alt+T"), ("nowPlaying", ""), ("groupBySite", ""),
            ("pickElement", ""),
        };

        static readonly string[] Mods = { "Ctrl", "Shift", "Alt" };

        /// <summary>A key combination written the usual way: modifiers in a fixed order ("shift+ctrl+k" → "Ctrl+Shift+K").</summary>
        public static string Normalize(string combo)
        {
            if (string.IsNullOrWhiteSpace(combo)) return "";
            var parts = combo.Split('+').Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
            if (combo.EndsWith("++")) parts.Add("Plus");
            var mods = Mods.Where(m => parts.Any(p => string.Equals(p, m, StringComparison.OrdinalIgnoreCase)
                                                    || (m == "Ctrl" && string.Equals(p, "Control", StringComparison.OrdinalIgnoreCase)))).ToList();
            var key = parts.LastOrDefault(p => !Mods.Any(m => string.Equals(m, p, StringComparison.OrdinalIgnoreCase)) && !string.Equals(p, "Control", StringComparison.OrdinalIgnoreCase));
            if (key == null) return "";
            if (key.Length == 1) key = key.ToUpperInvariant();
            else key = char.ToUpperInvariant(key[0]) + key.Substring(1);
            return string.Join("+", mods.Concat(new[] { key }));
        }

        /// <summary>The shortcut of a command: the user's own, otherwise the default ("" = none).</summary>
        public static string KeyOf(string cmd, IDictionary<string, string> custom) =>
            custom.TryGetValue(cmd, out var k) ? k : Commands.FirstOrDefault(c => c.cmd == cmd).key ?? "";

        /// <summary>The command a combination runs with the user's changes ("" = none).</summary>
        public static string CommandOf(string combo, IDictionary<string, string> custom)
        {
            combo = Normalize(combo);
            if (combo.Length == 0) return "";
            foreach (var kv in custom) if (Normalize(kv.Value) == combo) return kv.Key;
            foreach (var (cmd, key) in Commands)
                if (!custom.ContainsKey(cmd) && Normalize(key) == combo) return cmd;
            return "";
        }
    }

    public static class Gestures
    {
        /// <summary>Right button held and moved: L back, R forward, U new tab, D (then) R close tab, U D reload, D U reopen closed tab, L U
        /// previous tab, R U next tab… the page's script reports the strokes, this decides.</summary>
        public static readonly (string strokes, string cmd)[] Map =
        {
            ("L", "back"), ("R", "forward"), ("U", "newTab"), ("DR", "closeTab"), ("UD", "reload"), ("DU", "reopen"),
            ("UL", "prevTab"), ("UR", "nextTab"), ("D", "scrollBottom"), ("RU", "scrollTop"),
        };

        public static string CommandOf(string strokes) => Map.FirstOrDefault(m => m.strokes == strokes).cmd ?? "";
    }

    // ====================================================================== user profiles

    public class UserProfile
    {
        public string Folder { get; set; } = "";         // "" = the main profile
        public string Name { get; set; } = "";
        public string Color { get; set; } = "blue";
    }

    public class ProfileList
    {
        public List<UserProfile> Profiles { get; set; } = new List<UserProfile>();
    }

    /// <summary>Profiles live side by side: each has its own data folder (favorites, history, passwords, settings) and its own Chromium
    /// profile (cookies, cache). The list is kept with the main profile's data.</summary>
    public static class Profiles
    {
        public static string ListFile(string mainDataDir) => Path.Combine(mainDataDir, "profiles.json");

        public static ProfileList Load(string mainDataDir, string mainName)
        {
            var l = File.Exists(ListFile(mainDataDir)) ? JsonFile.Load<ProfileList>(ListFile(mainDataDir)) : new ProfileList();
            if (l.Profiles == null) l.Profiles = new List<UserProfile>();
            if (!l.Profiles.Any(p => p.Folder == "")) l.Profiles.Insert(0, new UserProfile { Folder = "", Name = mainName, Color = "blue" });
            return l;
        }

        public static void Save(string mainDataDir, ProfileList l) => JsonFile.Save(ListFile(mainDataDir), l);

        /// <summary>A folder name for a new profile: latin letters and digits of the name, made unique.</summary>
        public static string NewFolder(ProfileList l, string name)
        {
            var b = new string((name ?? "").Where(c => c < 128 && char.IsLetterOrDigit(c)).ToArray());
            if (b.Length == 0) b = "Profile";
            var f = b;
            int i = 2;
            while (l.Profiles.Any(p => string.Equals(p.Folder, f, StringComparison.OrdinalIgnoreCase))) f = b + i++;
            return f;
        }
    }
}
