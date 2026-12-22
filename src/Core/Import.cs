using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace ArtCore.Browser.Core
{
    /// <summary>A profile of another browser on this PC that favorites and history can be taken from.</summary>
    public sealed class BrowserProfile
    {
        public string Id { get; set; } = "";            // stable key for the settings page: browser|folder
        public string Browser { get; set; } = "";
        public string Profile { get; set; } = "";       // the profile's own name ("" for the only one)
        public bool Firefox { get; set; }
        public string Dir { get; set; } = "";
        public string BookmarksFile => Firefox ? Path.Combine(Dir, "places.sqlite") : Path.Combine(Dir, "Bookmarks");
        public string HistoryFile => Firefox ? Path.Combine(Dir, "places.sqlite") : Path.Combine(Dir, "History");
        public bool HasBookmarks => File.Exists(BookmarksFile);
        public bool HasHistory => File.Exists(HistoryFile);
        public string LoginsFile => Path.Combine(Dir, "Login Data");
        public string WebDataFile => Path.Combine(Dir, "Web Data");
        /// <summary>Chromium's "Local State" with the key of saved passwords: in the folder above the profile.</summary>
        public string LocalStateFile => Path.Combine(Path.GetDirectoryName(Dir) ?? Dir, "Local State");
        public bool HasLogins => !Firefox && File.Exists(LoginsFile) && File.Exists(LocalStateFile);
        public bool HasCards => !Firefox && File.Exists(WebDataFile) && File.Exists(LocalStateFile);
        public string Title => Profile.Length > 0 ? Browser + " — " + Profile : Browser;
    }

    public static class ImportSources
    {
        static readonly (string name, string local)[] Chromium =
        {
            ("Microsoft Edge", @"Microsoft\Edge\User Data"),
            ("Google Chrome", @"Google\Chrome\User Data"),
            ("Brave", @"BraveSoftware\Brave-Browser\User Data"),
            ("Vivaldi", @"Vivaldi\User Data"),
            ("Yandex", @"Yandex\YandexBrowser\User Data"),
            ("Chromium", @"Chromium\User Data"),
        };

        static readonly (string name, string roaming)[] Opera =
        {
            ("Opera", @"Opera Software\Opera Stable"),
            ("Opera GX", @"Opera Software\Opera GX Stable"),
        };

        static readonly (string name, string roaming)[] Mozilla =
        {
            ("Firefox", @"Mozilla\Firefox\Profiles"),
            ("LibreWolf", @"librewolf\Profiles"),
            ("Waterfox", @"Waterfox\Profiles"),
        };

        static string P(string root, string rel) => Path.Combine(new[] { root }.Concat(rel.Split('\\')).ToArray());

        /// <summary>Every profile of every browser found (localAppData / roamingAppData: the Windows folders, or test folders).</summary>
        public static List<BrowserProfile> Find(string localAppData, string roamingAppData)
        {
            var r = new List<BrowserProfile>();
            foreach (var (name, rel) in Chromium)
            {
                var root = P(localAppData, rel);
                if (!Directory.Exists(root)) continue;
                var names = ProfileNames(Path.Combine(root, "Local State"));
                var dirs = Directory.GetDirectories(root)
                    .Where(d => { var n = Path.GetFileName(d); return n == "Default" || n.StartsWith("Profile ", StringComparison.Ordinal); })
                    .OrderBy(d => Path.GetFileName(d) == "Default" ? "" : Path.GetFileName(d), StringComparer.OrdinalIgnoreCase).ToList();
                foreach (var d in dirs)
                {
                    var folder = Path.GetFileName(d);
                    var p = new BrowserProfile { Id = name + "|" + folder, Browser = name, Dir = d };
                    if (!p.HasBookmarks && !p.HasHistory) continue;
                    p.Profile = names.TryGetValue(folder, out var nm) ? nm : folder == "Default" ? "" : folder;
                    r.Add(p);
                }
                // one profile only: no need to name it
                var mine = r.Where(x => x.Browser == name).ToList();
                if (mine.Count == 1) mine[0].Profile = "";
            }
            foreach (var (name, rel) in Opera)
            {
                var root = P(roamingAppData, rel);
                foreach (var d in new[] { root, Path.Combine(root, "Default") })
                {
                    var p = new BrowserProfile { Id = name + "|" + Path.GetFileName(d), Browser = name, Dir = d };
                    if (Directory.Exists(d) && (p.HasBookmarks || p.HasHistory)) { r.Add(p); break; }
                }
            }
            foreach (var (name, rel) in Mozilla)
            {
                var root = P(roamingAppData, rel);
                if (!Directory.Exists(root)) continue;
                var found = Directory.GetDirectories(root)
                    .Select(d => new BrowserProfile { Id = name + "|" + Path.GetFileName(d), Browser = name, Firefox = true, Dir = d,
                                                      Profile = FirefoxProfileName(Path.GetFileName(d)) })
                    .Where(p => p.HasBookmarks)
                    .OrderByDescending(p => File.GetLastWriteTimeUtc(p.BookmarksFile)).ToList();
                if (found.Count == 1) found[0].Profile = "";
                r.AddRange(found);
            }
            return r;
        }

        /// <summary>"abcd1234.default-release" → "default-release".</summary>
        public static string FirefoxProfileName(string folder)
        {
            int dot = folder.IndexOf('.');
            return dot >= 0 && dot < folder.Length - 1 ? folder.Substring(dot + 1) : folder;
        }

        /// <summary>The names the user gave to Chromium profiles ("Local State" → profile.info_cache).</summary>
        public static Dictionary<string, string> ProfileNames(string localState)
        {
            var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(localState)) return r;
                using (var doc = JsonDocument.Parse(File.ReadAllText(localState, Encoding.UTF8)))
                {
                    if (!doc.RootElement.TryGetProperty("profile", out var p) || !p.TryGetProperty("info_cache", out var ic)) return r;
                    foreach (var kv in ic.EnumerateObject())
                        if (kv.Value.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String) r[kv.Name] = n.GetString() ?? "";
                }
            }
            catch (Exception) { }
            return r;
        }

        /// <summary>Chromium keeps times as microseconds since 1601-01-01 UTC.</summary>
        public static DateTime ChromiumTime(long us) =>
            us <= 0 ? DateTime.MinValue : new DateTime(1601, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddTicks(Math.Min(us, 30000000000000000L) * 10);

        /// <summary>Firefox keeps times as microseconds since 1970-01-01 UTC.</summary>
        public static DateTime FirefoxTime(long us) =>
            us <= 0 ? DateTime.MinValue : new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddTicks(Math.Min(us, 20000000000000000L) * 10);
    }

    /// <summary>A row of Firefox's moz_bookmarks (with the address from moz_places).</summary>
    public sealed class FirefoxBookmark
    {
        public long Id, Parent, Position;
        public int Type;                // 1 link, 2 folder, 3 separator
        public string Title = "", Url = "", Guid = "";
    }

    public static class FirefoxBookmarks
    {
        /// <summary>Firefox's favorites as one folder: the toolbar's content at the top, the menu, "Other" and mobile ones as subfolders.</summary>
        public static BookmarkNode Tree(IEnumerable<FirefoxBookmark> rows, string folderTitle, out int count)
        {
            var all = rows.ToList();
            var kids = all.GroupBy(x => x.Parent).ToDictionary(g => g.Key, g => g.OrderBy(x => x.Position).ToList());
            int n = 0;
            void Fill(long id, BookmarkNode into, int depth)
            {
                if (depth > 30 || !kids.TryGetValue(id, out var list)) return;
                foreach (var b in list)
                {
                    if (b.Type == 1)
                    {
                        if (b.Url.Length == 0 || b.Url.StartsWith("place:", StringComparison.OrdinalIgnoreCase)) continue;
                        into.Children!.Add(BookmarkNode.Link(b.Title.Length > 0 ? b.Title : UrlInput.TitleFallback(b.Url), b.Url));
                        n++;
                    }
                    else if (b.Type == 2)
                    {
                        var f = BookmarkNode.Folder(b.Title);
                        Fill(b.Id, f, depth + 1);
                        if (f.Children!.Count > 0) into.Children!.Add(f);
                    }
                }
            }
            var target = BookmarkNode.Folder(folderTitle);
            var byGuid = all.Where(x => x.Type == 2).GroupBy(x => x.Guid).ToDictionary(g => g.Key, g => g.First());
            if (byGuid.TryGetValue("toolbar_____", out var tb)) Fill(tb.Id, target, 0);
            foreach (var g in new[] { "menu________", "unfiled_____", "mobile______" })
            {
                if (!byGuid.TryGetValue(g, out var root)) continue;
                var f = BookmarkNode.Folder(root.Title.Length > 0 ? root.Title : g.Trim('_'));
                Fill(root.Id, f, 0);
                if (f.Children!.Count > 0) target.Children!.Add(f);
            }
            count = n;
            return target;
        }
    }

    /// <summary>Passwords exported to CSV by Chrome, Edge, Opera, Brave, Firefox, Bitwarden, KeePass…</summary>
    public static class PasswordCsv
    {
        public static List<string[]> Rows(string text, char delim = ',')
        {
            var rows = new List<string[]>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                        else quoted = false;
                    }
                    else cell.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == delim) { row.Add(cell.ToString()); cell.Clear(); }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(cell.ToString());
                    cell.Clear();
                    if (row.Count > 1 || row[0].Length > 0) rows.Add(row.ToArray());
                    row = new List<string>();
                }
                else cell.Append(c);
            }
            row.Add(cell.ToString());
            if (row.Count > 1 || row[0].Length > 0) rows.Add(row.ToArray());
            return rows;
        }

        /// <summary>(address, user, password) for every line with an address and a password.</summary>
        public static List<(string url, string user, string pass)> Parse(string text)
        {
            var r = new List<(string, string, string)>();
            text = text.TrimStart('\uFEFF');
            int nl = text.IndexOf('\n');
            var first = nl < 0 ? text : text.Substring(0, nl);
            var rows = Rows(text, first.IndexOf(',') < 0 && first.IndexOf(';') >= 0 ? ';' : ',');
            if (rows.Count < 2) return r;
            var head = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
            int Col(params string[] names)
            {
                foreach (var n in names) { int i = head.IndexOf(n); if (i >= 0) return i; }
                return -1;
            }
            int u = Col("url", "login_uri", "origin", "website", "web site", "адрес"), us = Col("username", "login_username", "login", "user name", "user", "имя пользователя"),
                p = Col("password", "login_password", "пароль");
            if (u < 0 || p < 0) return r;
            foreach (var row in rows.Skip(1))
            {
                string Get(int i) => i >= 0 && i < row.Length ? row[i].Trim() : "";
                var url = Get(u);
                var pass = row.Length > p ? row[p] : "";
                if (url.Length == 0 || pass.Length == 0) continue;
                if (!url.Contains("://")) url = "https://" + url;
                if (PasswordStore.OriginOf(url).Length == 0) continue;
                r.Add((url, Get(us), pass));
            }
            return r;
        }
    }

    /// <summary>A saved set of tabs (the tabs and groups of a window), opened again later in a new window.</summary>
    public class TabSet
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 10);
        public string Name { get; set; } = "";
        public DateTime Saved { get; set; } = DateTime.UtcNow;
        public SessionWindow Window { get; set; } = new SessionWindow();
    }

    public class TabSetData
    {
        public List<TabSet> Sets { get; set; } = new List<TabSet>();
    }

    public class TabSetStore
    {
        readonly string? _path;
        public TabSetData Data { get; }

        public TabSetStore(string? path = null)
        {
            _path = path;
            Data = path != null ? JsonFile.Load<TabSetData>(path) : new TabSetData();
            if (Data.Sets == null) Data.Sets = new List<TabSet>();
        }

        public static TabSetStore Open() => new TabSetStore(AppPaths.DataFile("tabsets.json"));

        void Save() { if (_path != null) JsonFile.Save(_path, Data); }

        public TabSet Add(string name, SessionWindow w)
        {
            var s = new TabSet { Name = name, Window = w };
            Data.Sets.Insert(0, s);
            Save();
            return s;
        }

        public void Remove(string id)
        {
            if (Data.Sets.RemoveAll(s => s.Id == id) > 0) Save();
        }

        public TabSet? Get(string id) => Data.Sets.FirstOrDefault(s => s.Id == id);
    }

    public static class TabTools
    {
        /// <summary>Does the tab's preview need a new picture? Another page, or the picture is two minutes old.</summary>
        public static bool ThumbDue(string thumbUrl, string url, DateTime taken, DateTime now) =>
            thumbUrl != url || now - taken >= TimeSpan.FromMinutes(2);

        /// <summary>The same page for "close duplicate tabs": the address without #fragment and the closing slash, case of the host ignored.</summary>
        public static string Key(string url)
        {
            if (string.IsNullOrEmpty(url)) return "";
            if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return url;
            var s = u.GetLeftPart(UriPartial.Query);
            return u.Query.Length == 0 ? s.TrimEnd('/') : s;
        }

        public static readonly int[] SleepChoices = { 5, 15, 30, 60, 120, 240 };
    }
}
