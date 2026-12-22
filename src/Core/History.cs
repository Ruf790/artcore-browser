using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ArtCore.Browser.Core
{
    public class HistoryEntry
    {
        public string Url { get; set; } = "";
        public string Title { get; set; } = "";
        public DateTime LastVisit { get; set; }
        public int Visits { get; set; }
        /// <summary>The site's icon address (shown in the panels and on the new tab page).</summary>
        public string Favicon { get; set; } = "";
    }

    public class HistoryData
    {
        public List<HistoryEntry> Entries { get; set; } = new List<HistoryEntry>();
    }

    /// <summary>Visited pages: the history panel, address bar suggestions and the new tab tiles.
    /// Kept 90 days, at most 30 000 addresses.</summary>
    public class HistoryStore
    {
        public const int MaxEntries = 30000;
        public static readonly TimeSpan Keep = TimeSpan.FromDays(90);

        readonly Dictionary<string, HistoryEntry> _byUrl = new Dictionary<string, HistoryEntry>(StringComparer.Ordinal);
        readonly string? _path;
        public bool Dirty { get; private set; }
        public event Action? Changed;
        /// <summary>The clock (tests set it).</summary>
        public Func<DateTime> Now = () => DateTime.UtcNow;

        public HistoryStore(string? path = null)
        {
            _path = path;
            if (path == null) return;
            foreach (var e in JsonFile.Load<HistoryData>(path).Entries)
                if (!string.IsNullOrEmpty(e.Url)) _byUrl[e.Url] = e;
            Prune();
            Dirty = false;
        }

        public static HistoryStore Open() => new HistoryStore(AppPaths.DataFile("history.json"));

        public int Count => _byUrl.Count;

        readonly object _file = new object();
        int _saveNo, _written;
        Task _pending = Task.CompletedTask;

        public void Save()
        {
            _pending.Wait();                            // at exit the background writing must get to its end
            if (_path == null || !Dirty) return;
            Write(_byUrl.Values.ToList(), ++_saveNo);
            Dirty = false;
        }

        /// <summary>The same in the background: a long history takes a noticeable moment to write, and the pages
        /// must not wait for it (3.1.3). The entries are copied first: they go on changing.</summary>
        public Task SaveAsync()
        {
            if (_path == null || !Dirty) return Task.CompletedTask;
            var copy = new List<HistoryEntry>(_byUrl.Count);
            foreach (var e in _byUrl.Values)
                copy.Add(new HistoryEntry { Url = e.Url, Title = e.Title, LastVisit = e.LastVisit, Visits = e.Visits, Favicon = e.Favicon });
            int no = ++_saveNo;
            Dirty = false;
            return _pending = Task.Run(() =>
            {
                try { Write(copy, no); }
                catch (Exception) { Dirty = true; }     // tried again next time
            });
        }

        void Write(List<HistoryEntry> entries, int no)
        {
            lock (_file)
            {
                if (no < _written) return;              // a newer one is on the disk already
                JsonFile.Save(_path!, new HistoryData { Entries = entries.OrderByDescending(e => e.LastVisit).ToList() });
                _written = no;
            }
        }

        public static bool Recordable(string url) =>
            !string.IsNullOrEmpty(url) && !UrlInput.IsInternal(url)
            && (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("file:", StringComparison.OrdinalIgnoreCase));

        public void AddVisit(string url, string title)
        {
            if (!Recordable(url)) return;
            if (!_byUrl.TryGetValue(url, out var e))
            {
                e = new HistoryEntry { Url = url };
                _byUrl[url] = e;
                if (_byUrl.Count > MaxEntries + 500) Prune();
            }
            e.Visits++;
            e.LastVisit = Now();
            if (!string.IsNullOrWhiteSpace(title)) e.Title = title;
            Dirty = true;
            Changed?.Invoke();
        }

        /// <summary>Visits from another browser: new addresses are added, known ones get the later date and the visits added up.
        /// Older than the kept period: skipped. Returns how many addresses were new.</summary>
        public int Import(IEnumerable<(string url, string title, DateTime lastVisit, int visits)> items)
        {
            var cut = Now() - Keep;
            int added = 0;
            foreach (var (url, title, last, visits) in items)
            {
                if (!Recordable(url) || last < cut || last > Now().AddDays(1)) continue;
                if (!_byUrl.TryGetValue(url, out var e))
                {
                    e = new HistoryEntry { Url = url, Title = title ?? "", LastVisit = last, Visits = Math.Max(1, visits) };
                    _byUrl[url] = e;
                    added++;
                }
                else
                {
                    if (last > e.LastVisit) e.LastVisit = last;
                    e.Visits += Math.Max(0, visits);
                    if (e.Title.Length == 0 && !string.IsNullOrWhiteSpace(title)) e.Title = title;
                }
            }
            if (_byUrl.Count > MaxEntries) Prune();
            Dirty = true;
            Changed?.Invoke();
            return added;
        }

        public void SetTitle(string url, string title)
        {
            if (string.IsNullOrWhiteSpace(title) || !_byUrl.TryGetValue(url, out var e) || e.Title == title) return;
            e.Title = title;
            Dirty = true;
            Changed?.Invoke();
        }

        public void SetFavicon(string url, string favicon)
        {
            if (string.IsNullOrEmpty(favicon) || !_byUrl.TryGetValue(url, out var e) || e.Favicon == favicon) return;
            e.Favicon = favicon;
            Dirty = true;
        }

        /// <summary>The newest icon known for a site (any page of it).</summary>
        public string FaviconForHost(string host)
        {
            if (string.IsNullOrEmpty(host)) return "";
            HistoryEntry? best = null;
            foreach (var e in _byUrl.Values)
                if (e.Favicon.Length > 0 && UrlInput.HostOf(e.Url) == host && (best == null || e.LastVisit > best.LastVisit)) best = e;
            return best?.Favicon ?? "";
        }

        public void Remove(string url)
        {
            if (_byUrl.Remove(url)) { Dirty = true; Changed?.Invoke(); }
        }

        /// <summary>Everything visited since a moment (null: everything).</summary>
        public void Clear(DateTime? since = null)
        {
            if (since == null) _byUrl.Clear();
            else foreach (var k in _byUrl.Values.Where(e => e.LastVisit >= since.Value).Select(e => e.Url).ToList()) _byUrl.Remove(k);
            Dirty = true;
            Changed?.Invoke();
        }

        void Prune()
        {
            var cut = Now() - Keep;
            foreach (var k in _byUrl.Values.Where(e => e.LastVisit < cut).Select(e => e.Url).ToList()) _byUrl.Remove(k);
            if (_byUrl.Count > MaxEntries)
                foreach (var k in _byUrl.Values.OrderByDescending(e => e.LastVisit).Skip(MaxEntries).Select(e => e.Url).ToList())
                    _byUrl.Remove(k);
            Dirty = true;
        }

        public HistoryEntry? Get(string url) => _byUrl.TryGetValue(url, out var e) ? e : null;

        /// <summary>The newest first, filtered by text in the title or the address.</summary>
        public List<HistoryEntry> Search(string text, int limit = 200)
        {
            var q = (text ?? "").Trim();
            IEnumerable<HistoryEntry> all = _byUrl.Values;
            if (q.Length > 0)
                all = all.Where(e => e.Url.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                                     || e.Title.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
            return all.OrderByDescending(e => e.LastVisit).Take(limit).ToList();
        }

        /// <summary>Address bar: pages whose address (without http://www.) or title starts with / contains the text.</summary>
        public List<HistoryEntry> Suggest(string text, int limit = 6)
        {
            var q = (text ?? "").Trim().ToLowerInvariant();
            if (q.Length == 0) return new List<HistoryEntry>();
            var now = Now();
            return _byUrl.Values
                .Select(e => new { e, score = Score(e, q, now) })
                .Where(x => x.score > 0)
                .OrderByDescending(x => x.score)
                .Take(limit)
                .Select(x => x.e)
                .ToList();
        }

        static double Score(HistoryEntry e, string q, DateTime now)
        {
            var bare = Bare(e.Url);
            double s;
            if (bare.StartsWith(q)) s = 100;
            else if (HostStartsWith(bare, q)) s = 60;
            else if (e.Title.ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) >= 0) s = 30;
            else if (bare.IndexOf(q, StringComparison.Ordinal) >= 0) s = 15;
            else return 0;
            s += Math.Min(e.Visits, 50) * 2;
            var days = (now - e.LastVisit).TotalDays;
            s += days < 1 ? 20 : days < 7 ? 10 : 0;
            if (bare.TrimEnd('/').IndexOf('/') < 0) s += 10;     // a site's main page before its deep pages
            return s;
        }

        static bool HostStartsWith(string bare, string q)
        {
            int slash = bare.IndexOf('/');
            var host = slash < 0 ? bare : bare.Substring(0, slash);
            foreach (var label in host.Split('.'))
                if (label.StartsWith(q)) return true;
            return false;
        }

        /// <summary>The address without the scheme and "www." — what people type.</summary>
        public static string Bare(string url)
        {
            var u = url.ToLowerInvariant();
            int i = u.IndexOf("://", StringComparison.Ordinal);
            if (i >= 0) u = u.Substring(i + 3);
            if (u.StartsWith("www.")) u = u.Substring(4);
            return u;
        }

        /// <summary>The most visited sites for the new tab page, one tile per site.</summary>
        public List<Tile> TopSites(int count, ICollection<string>? hidden = null)
        {
            var now = Now();
            var r = new List<Tile>();
            var seen = new HashSet<string>();
            var bySite = _byUrl.Values
                .Where(e => e.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                .GroupBy(e => DomainUtil.Registrable(UrlInput.HostOf(e.Url)))
                .Where(g => g.Key.Length > 0)
                .Select(g => new
                {
                    host = g.Key,
                    score = g.Sum(e => e.Visits * Recency(now - e.LastVisit)),
                    best = g.OrderByDescending(e => e.Visits).ThenBy(e => Bare(e.Url).TrimEnd('/').Length).First(),
                })
                .OrderByDescending(x => x.score);
            foreach (var x in bySite)
            {
                var bestHost = UrlInput.HostOf(x.best.Url);
                if (hidden != null && (hidden.Contains(x.host) || hidden.Contains(bestHost) || hidden.Contains(x.best.Url))) continue;
                if (!seen.Add(x.host)) continue;
                var root = RootOf(x.best.Url);
                r.Add(new Tile { Url = root, Title = SiteTitle(x.host), Icon = x.best.Favicon });
                if (r.Count >= count) break;
            }
            return r;
        }

        static double Recency(TimeSpan age) =>
            age.TotalDays < 3 ? 1.0 : age.TotalDays < 14 ? 0.7 : age.TotalDays < 31 ? 0.4 : 0.2;

        static string RootOf(string url) =>
            Uri.TryCreate(url, UriKind.Absolute, out var u) ? u.Scheme + "://" + u.Authority + "/" : url;

        /// <summary>"youtube.com" → "YouTube"-like short names: the first label, capitalised.</summary>
        public static string SiteTitle(string host)
        {
            var reg = DomainUtil.Registrable(host);
            var name = reg.IndexOf('.') > 0 ? reg.Substring(0, reg.IndexOf('.')) : reg;
            return name.Length == 0 ? host : char.ToUpperInvariant(name[0]) + name.Substring(1);
        }
    }
}
