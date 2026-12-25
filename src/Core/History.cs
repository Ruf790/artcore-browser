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
        /// <summary>When it came from another browser (null: visited here). The visit itself can be older than a clearing
        /// made before the import, and must not be taken for something that was cleared.</summary>
        public DateTime? Imported { get; set; }

        public HistoryEntry Copy() => (HistoryEntry)MemberwiseClone();
    }

    /// <summary>A cleared stretch of the history: "the last hour", "everything".</summary>
    public class HistoryRange
    {
        public DateTime From { get; set; }
        public DateTime To { get; set; }
    }

    public class HistoryData
    {
        public List<HistoryEntry> Entries { get; set; } = new List<HistoryEntry>();
        /// <summary>3.3, only while the history is synced: what was removed (a hash of the address → when) and cleared,
        /// so that another PC doesn't bring it back. The addresses themselves are not kept.</summary>
        public Dictionary<string, DateTime>? Deleted { get; set; }
        public List<HistoryRange>? Cleared { get; set; }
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
            var data = JsonFile.Load<HistoryData>(path);
            foreach (var e in data.Entries)
                if (!string.IsNullOrEmpty(e.Url)) _byUrl[e.Url] = e;
            _deleted = data.Deleted ?? _deleted;
            _cleared = data.Cleared ?? _cleared;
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
            Write(Data(_byUrl.Values.ToList()), ++_saveNo);
            Dirty = false;
        }

        /// <summary>The same in the background: a long history takes a noticeable moment to write, and the pages
        /// must not wait for it (3.1.3). The entries are copied first: they go on changing.</summary>
        public Task SaveAsync()
        {
            if (_path == null || !Dirty) return Task.CompletedTask;
            var copy = new List<HistoryEntry>(_byUrl.Count);
            foreach (var e in _byUrl.Values)
                copy.Add(e.Copy());
            var data = Data(copy);
            int no = ++_saveNo;
            Dirty = false;
            return _pending = Task.Run(() =>
            {
                try { Write(data, no); }
                catch (Exception) { Dirty = true; }     // tried again next time
            });
        }

        HistoryData Data(List<HistoryEntry> entries) => new HistoryData
        {
            Entries = entries,
            Deleted = _deleted.Count > 0 ? new Dictionary<string, DateTime>(_deleted) : null,
            Cleared = _cleared.Count > 0 ? _cleared.ToList() : null,
        };

        void Write(HistoryData data, int no)
        {
            lock (_file)
            {
                if (no < _written) return;              // a newer one is on the disk already
                data.Entries = data.Entries.OrderByDescending(e => e.LastVisit).ToList();
                JsonFile.Save(_path!, data);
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
                    e = new HistoryEntry { Url = url, Title = title ?? "", LastVisit = last, Visits = Math.Max(1, visits), Imported = Now() };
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
            if (!_byUrl.Remove(url)) return;
            if (_track) { _deleted[Hash(url)] = Now(); Removals++; }
            Dirty = true;
            Changed?.Invoke();
        }

        /// <summary>Everything visited since a moment (null: everything).</summary>
        public void Clear(DateTime? since = null)
        {
            if (since == null) _byUrl.Clear();
            else foreach (var k in _byUrl.Values.Where(e => e.LastVisit >= since.Value).Select(e => e.Url).ToList()) _byUrl.Remove(k);
            if (_track)
            {
                if (since == null) { _cleared.Clear(); _deleted.Clear(); }      // the whole stretch covers them
                _cleared.Add(new HistoryRange { From = since ?? DateTime.MinValue, To = Now() });
                Removals++;
            }
            Dirty = true;
            Changed?.Invoke();
        }

        /// <summary>Empties the list on this PC only: nothing is said about it to the other PCs ("Clear at close").</summary>
        public void Forget()
        {
            _byUrl.Clear();
            Dirty = true;
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ sync (3.3)

        public const int MaxDeleted = 5000;
        Dictionary<string, DateTime> _deleted = new Dictionary<string, DateTime>();
        List<HistoryRange> _cleared = new List<HistoryRange>();
        bool _track;

        /// <summary>Counts removals and clearings: they go to the other PCs sooner than visits do.</summary>
        public int Removals { get; private set; }

        /// <summary>Whether removals are written down for the other PCs (the history is synced). Off: the notes go too.</summary>
        public bool TrackRemovals
        {
            get => _track;
            set
            {
                _track = value;
                if (value || _deleted.Count + _cleared.Count == 0) return;
                _deleted.Clear();
                _cleared.Clear();
                Dirty = true;
            }
        }

        public static string Hash(string url)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(url)), 0, 12);
        }

        /// <summary>A page of the web (not a file of this PC).</summary>
        public static bool Syncable(string? url) =>
            !string.IsNullOrEmpty(url) && (url!.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                                           || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

        /// <summary>A copy of what the other PCs may have: pages of the web and the removals.</summary>
        public HistoryData ForSync()
        {
            var d = Data(_byUrl.Values.Where(e => Syncable(e.Url)).Select(e =>
            {
                var c = e.Copy();
                if (c.Favicon.Length > 400) c.Favicon = "";                     // a picture inside the address: too long to carry
                return c;
            }).ToList());
            return d;
        }

        static bool Gone(HistoryEntry e, Dictionary<string, DateTime> deleted, List<HistoryRange> cleared)
        {
            var known = e.Imported > e.LastVisit ? e.Imported.Value : e.LastVisit;
            foreach (var r in cleared) if (e.LastVisit >= r.From && known <= r.To) return true;
            return deleted.Count > 0 && deleted.TryGetValue(Hash(e.Url), out var when) && known <= when;
        }

        /// <summary>Takes another PC's history in: new pages are added, the later visit of the same page wins, what was removed
        /// there and not visited since goes here too. Doing it again changes nothing.</summary>
        public (int added, int removed) Merge(HistoryData remote)
        {
            var now = Now();
            var cut = now - Keep;
            var ahead = now.AddDays(1);                                         // a PC with a wrong clock must not wipe the future
            var newDeleted = new Dictionary<string, DateTime>();
            foreach (var kv in remote.Deleted ?? new Dictionary<string, DateTime>())
                if (kv.Value > cut && kv.Value < ahead && (!_deleted.TryGetValue(kv.Key, out var mine) || mine < kv.Value))
                    _deleted[kv.Key] = newDeleted[kv.Key] = kv.Value;
            var newCleared = new List<HistoryRange>();
            foreach (var r in remote.Cleared ?? new List<HistoryRange>())
                if (r != null && r.To > cut && r.To < ahead && !_cleared.Any(c => c.From == r.From && c.To == r.To)) newCleared.Add(r);
            _cleared.AddRange(newCleared);

            int removed = 0, added = 0;
            bool changed = newDeleted.Count + newCleared.Count > 0;
            if (changed)
                foreach (var k in _byUrl.Values.Where(e => Syncable(e.Url) && Gone(e, newDeleted, newCleared)).Select(e => e.Url).ToList())
                {
                    _byUrl.Remove(k);
                    removed++;
                }

            foreach (var e in remote.Entries ?? new List<HistoryEntry>())
            {
                if (e == null || !Syncable(e.Url) || e.LastVisit < cut || e.LastVisit > ahead) continue;
                _byUrl.TryGetValue(e.Url, out var mine);
                if (mine != null && mine.LastVisit >= e.LastVisit && mine.Visits >= e.Visits) continue;
                if (Gone(e, _deleted, _cleared)) continue;
                changed = true;
                if (mine == null)
                {
                    var c = e.Copy();
                    c.Title = c.Title ?? "";
                    c.Favicon = c.Favicon ?? "";
                    _byUrl[e.Url] = c;
                    added++;
                    continue;
                }
                // the bigger count, not the sum: the same visits come back with every exchange
                mine.Visits = Math.Max(mine.Visits, e.Visits);
                if (e.LastVisit <= mine.LastVisit) continue;
                mine.LastVisit = e.LastVisit;
                if (!string.IsNullOrWhiteSpace(e.Title)) mine.Title = e.Title;
                if (!string.IsNullOrEmpty(e.Favicon)) mine.Favicon = e.Favicon;
            }
            if (!changed) return (0, 0);
            if (_byUrl.Count > MaxEntries) Prune();
            Dirty = true;
            Changed?.Invoke();
            return (added, removed);
        }

        void Prune()
        {
            var cut = Now() - Keep;
            foreach (var k in _byUrl.Values.Where(e => e.LastVisit < cut).Select(e => e.Url).ToList()) _byUrl.Remove(k);
            if (_byUrl.Count > MaxEntries)
                foreach (var k in _byUrl.Values.OrderByDescending(e => e.LastVisit).Skip(MaxEntries).Select(e => e.Url).ToList())
                    _byUrl.Remove(k);
            // a removal is needed only as long as another PC may still have the page
            _cleared.RemoveAll(r => r.To < cut);
            foreach (var k in _deleted.Where(x => x.Value < cut).Select(x => x.Key).ToList()) _deleted.Remove(k);
            if (_deleted.Count > MaxDeleted)
                foreach (var k in _deleted.OrderByDescending(x => x.Value).Skip(MaxDeleted).Select(x => x.Key).ToList()) _deleted.Remove(k);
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
