using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Threading;
using ArtCore.Browser.Core;

namespace ArtCore.Browser
{
    /// <summary>Sync of favorites and passwords through a folder (Dropbox, OneDrive, a USB stick): at start, a few seconds after
    /// a change, when a window is activated (at most once a minute: only the files' dates are looked at) and at exit.
    /// 3.3: history and open tabs too, in a file of their own that is written at most once in five minutes.</summary>
    public static class SyncService
    {
        static DispatcherTimer? _debounce;
        static bool _merging, _running, _again;
        static DateTime _lastLook;
        static readonly TimeSpan VisitsPause = TimeSpan.FromMinutes(5);
        static DispatcherTimer? _visitsTimer;
        static bool _visitsDirty = true;                                 // this PC's history or tabs are not in the folder yet
        static DateTime _visitsWritten;
        static int _removalsWritten;
        static readonly Dictionary<string, SyncVisits> Others = new Dictionary<string, SyncVisits>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, DateTime> Seen = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        public static string Status { get; private set; } = "";
        public static string Error { get; private set; } = "";
        public static List<string> Machines { get; private set; } = new List<string>();
        public static event Action? Changed;

        public static string Dir => Path.Combine(App.Settings.SyncFolder, SyncEngine.FolderName);
        static string OwnFile => Path.Combine(Dir, SyncEngine.FileName(Environment.MachineName));
        static string OwnVisits => Path.Combine(Dir, VisitsFile.FileName(Environment.MachineName));
        static bool VisitsOn => App.Settings.HistoryIsSynced() || App.Settings.SyncTabs;
        public static bool Configured => App.Settings.SyncFolder.Length > 0 && App.Settings.SyncKey.Length > 0;

        public static string Passphrase()
        {
            try
            {
                var k = App.Settings.SyncKey;
                return k.Length == 0 ? "" : Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(k), null, DataProtectionScope.CurrentUser));
            }
            catch (Exception) { return ""; }
        }

        public static void SetPassphrase(string p)
        {
            App.Settings.SyncKey = p.Length == 0 ? "" :
                Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(p), null, DataProtectionScope.CurrentUser));
            App.SaveSettings();
            Seen.Clear();
            Options();
        }

        /// <summary>The other PCs' open tabs, the PC used last first.</summary>
        public static List<SyncVisits> OtherPcs() =>
            !Configured || !App.Settings.SyncTabs ? new List<SyncVisits>()
                : Others.Values.Where(o => o.Windows != null && o.Windows.Count > 0).OrderByDescending(o => o.Written).ToList();

        /// <summary>The folder, the passphrase or one of the switches changed.</summary>
        public static void Options()
        {
            App.History.TrackRemovals = Configured && App.Settings.HistoryIsSynced();
            _visitsDirty = true;
            if (!Configured) { Others.Clear(); _visitsTimer?.Stop(); }
        }

        /// <summary>Sync is being turned off: the history of this PC doesn't stay in the folder.</summary>
        public static void RemoveVisits()
        {
            try { if (App.Settings.SyncFolder.Length > 0 && File.Exists(OwnVisits)) File.Delete(OwnVisits); } catch (Exception) { }
        }

        public static void TabsChanged()
        {
            if (App.Settings.SyncTabs) VisitsChanged();
        }

        static void HistoryChanged()
        {
            if (!_merging && App.Settings.HistoryIsSynced()) VisitsChanged();
        }

        static void VisitsChanged()
        {
            if (!Configured) return;
            _visitsDirty = true;
            // a removal goes out in a few seconds, visits and tabs together once in a while
            bool soon = App.History.Removals != _removalsWritten;
            var wait = soon ? TimeSpan.FromSeconds(6) : _visitsWritten + VisitsPause - DateTime.UtcNow;
            if (!soon && wait < TimeSpan.FromSeconds(20)) wait = TimeSpan.FromSeconds(20);
            if (_visitsTimer == null)
            {
                _visitsTimer = new DispatcherTimer();
                _visitsTimer.Tick += (s, e) => { _visitsTimer!.Stop(); _ = RunAsync(false, true); };
            }
            if (_visitsTimer.IsEnabled && (!soon || _visitsTimer.Interval <= wait)) return;
            _visitsTimer.Stop();
            _visitsTimer.Interval = wait;
            _visitsTimer.Start();
        }

        public static void Init()
        {
            App.Bookmarks.Changed += Schedule;
            App.Passwords.Changed += Schedule;
            App.History.Changed += HistoryChanged;
            Options();
            if (Configured) _ = RunAsync(true);
        }

        static void Schedule()
        {
            if (_merging || !Configured) return;
            if (_debounce == null)
            {
                _debounce = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
                _debounce.Tick += (s, e) => { _debounce!.Stop(); _ = RunAsync(false); };
            }
            _debounce.Stop();
            _debounce.Start();
        }

        /// <summary>A window came to the front: has another PC written something?</summary>
        public static void Look()
        {
            if (!Configured || (DateTime.UtcNow - _lastLook).TotalSeconds < 60) return;
            _lastLook = DateTime.UtcNow;
            try
            {
                if (!Directory.Exists(Dir)) return;
                var own = OwnFile;
                bool news = Directory.GetFiles(Dir, "*" + SyncEngine.Extension).Concat(VisitsOn ? Directory.GetFiles(Dir, "*" + VisitsFile.Extension) : new string[0])
                    .Any(f => !f.Equals(own, StringComparison.OrdinalIgnoreCase) && !f.Equals(OwnVisits, StringComparison.OrdinalIgnoreCase) && (!Seen.TryGetValue(f, out var t) || t != File.GetLastWriteTimeUtc(f)));
                if (news) _ = RunAsync(false);
            }
            catch (Exception) { }
        }

        /// <summary>History and tabs: takes the other PCs' files in, writes this PC's when it has something new.</summary>
        static async Task<(int added, int removed)> RunVisits(bool force, string key, List<string> errors)
        {
            var s = App.Settings;
            var dir = Dir;
            var own = OwnVisits;
            if (!VisitsOn)
            {
                Others.Clear();
                RemoveVisits();
                return (0, 0);
            }
            var files = new List<string>();
            var read = await Task.Run(() =>
            {
                Directory.CreateDirectory(dir);
                var list = new List<(string file, DateTime time, SyncVisits visits)>();
                foreach (var f in Directory.GetFiles(dir, "*" + VisitsFile.Extension))
                {
                    if (f.Equals(own, StringComparison.OrdinalIgnoreCase)) continue;
                    files.Add(f);
                    var name = Path.GetFileNameWithoutExtension(f);
                    var time = File.GetLastWriteTimeUtc(f);
                    if (!force && Seen.TryGetValue(f, out var seen) && seen == time) continue;
                    try { list.Add((f, time, VisitsFile.Read(File.ReadAllBytes(f), key))); }
                    catch (SyncCrypto.WrongPassphraseException) { errors.Add(Loc.T("set.syncWrongKey", name)); }
                    catch (Exception ex) { errors.Add(name + ": " + ex.Message); }
                }
                return list;
            });
            foreach (var gone in Others.Keys.Where(f => !files.Contains(f, StringComparer.OrdinalIgnoreCase)).ToList()) Others.Remove(gone);
            int added = 0, removed = 0;
            _merging = true;
            try
            {
                foreach (var r in read)
                {
                    if (r.visits.History != null && s.HistoryIsSynced())
                    {
                        var got = App.History.Merge(r.visits.History);
                        added += got.added;
                        removed += got.removed;
                    }
                    r.visits.History = null;                             // only the tabs are kept in memory
                    if (string.IsNullOrEmpty(r.visits.Machine)) r.visits.Machine = Path.GetFileNameWithoutExtension(r.file);
                    Others[r.file] = r.visits;
                    Seen[r.file] = r.time;
                }
            }
            finally { _merging = false; }
            if (!force && !_visitsDirty && App.History.Removals == _removalsWritten) return (added, removed);
            _visitsDirty = false;
            int removals = App.History.Removals;
            var mine = OwnVisitsNow();
            try { await Task.Run(() => WriteFile(own, VisitsFile.Write(mine, key))); }
            catch (Exception) { _visitsDirty = true; throw; }
            _visitsWritten = DateTime.UtcNow;
            _removalsWritten = removals;
            return (added, removed);
        }

        static SyncVisits OwnVisitsNow() => new SyncVisits
        {
            Machine = Environment.MachineName,
            Written = DateTime.UtcNow,
            History = App.Settings.HistoryIsSynced() ? App.History.ForSync() : null,
            Windows = App.Settings.SyncTabs ? VisitsFile.Tabs(App.Session.Windows) : null,
        };

        /// <summary>Reads the other PCs' files (new ones, or all with force), merges them, writes this PC's file.
        /// visitsOnly: just the history and the tabs.</summary>
        public static async Task<SyncResult?> RunAsync(bool force, bool visitsOnly = false)
        {
            if (!Configured) return null;
            if (_running) { if (visitsOnly) VisitsChanged(); else _again = true; return null; }
            _running = true;
            var total = new SyncResult();
            try
            {
                var s = App.Settings;
                if (!Directory.Exists(s.SyncFolder))
                {
                    Error = Loc.T("set.syncNoFolder", s.SyncFolder);
                    return null;
                }
                var key = Passphrase();
                var dir = Dir;
                var own = OwnFile;
                var errors = new List<string>();
                if (visitsOnly)
                {
                    await RunVisits(false, key, errors);
                    if (errors.Count > 0) Error = string.Join(" ", errors);
                    return total;
                }
                var machines = new List<string>();
                var read = await Task.Run(() =>
                {
                    Directory.CreateDirectory(dir);
                    var list = new List<(string file, DateTime time, SyncSnapshot snap)>();
                    foreach (var f in Directory.GetFiles(dir, "*" + SyncEngine.Extension))
                    {
                        if (f.Equals(own, StringComparison.OrdinalIgnoreCase)) continue;
                        var name = Path.GetFileNameWithoutExtension(f);
                        machines.Add(name);
                        var time = File.GetLastWriteTimeUtc(f);
                        if (!force && Seen.TryGetValue(f, out var seen) && seen == time) continue;
                        try { list.Add((f, time, SyncEngine.Read(File.ReadAllBytes(f), key))); }
                        catch (SyncCrypto.WrongPassphraseException) { errors.Add(Loc.T("set.syncWrongKey", name)); }
                        catch (Exception ex) { errors.Add(name + ": " + ex.Message); }
                    }
                    return list;
                });
                _merging = true;
                try
                {
                    foreach (var r in read)
                    {
                        var got = SyncEngine.Merge(r.snap, App.Bookmarks, s.SyncPasswords ? App.Passwords : null);
                        total.FavoritesAdded += got.FavoritesAdded;
                        total.FavoritesChanged += got.FavoritesChanged;
                        total.FavoritesRemoved += got.FavoritesRemoved;
                        total.LoginsAdded += got.LoginsAdded;
                        total.LoginsChanged += got.LoginsChanged;
                        total.LoginsRemoved += got.LoginsRemoved;
                        Seen[r.file] = r.time;
                    }
                }
                finally { _merging = false; }
                var snap = SyncEngine.Snapshot(Environment.MachineName, App.Bookmarks, s.SyncPasswords ? App.Passwords : null);
                await Task.Run(() => WriteFile(own, SyncEngine.Write(snap, key)));
                var (histAdded, histRemoved) = await RunVisits(force, key, errors);
                s.LastSync = DateTime.UtcNow;
                App.SaveSettings();
                Machines = machines.Prepend(Environment.MachineName).ToList();
                Error = string.Join(" ", errors.Distinct());
                Status = total.Any ? Loc.T("set.syncResult", total.FavoritesAdded, total.FavoritesChanged, total.FavoritesRemoved,
                                          total.LoginsAdded, total.LoginsChanged, total.LoginsRemoved) : Loc.T("set.syncNothing");
                if (histAdded + histRemoved > 0) Status = (total.Any ? Status + " " : "") + Loc.T("set.syncResultHistory", histAdded, histRemoved);
                return total;
            }
            catch (Exception ex)
            {
                Error = ex.Message;
                return null;
            }
            finally
            {
                _running = false;
                Changed?.Invoke();
                if (_again) { _again = false; Schedule(); }
            }
        }

        static void WriteFile(string path, byte[] data)
        {
            var tmp = path + ".tmp";
            File.WriteAllBytes(tmp, data);
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }

        /// <summary>At exit: this PC's latest state goes into the folder (no merging, quickly).</summary>
        public static void WriteNow()
        {
            if (!Configured) return;
            try
            {
                if (!Directory.Exists(App.Settings.SyncFolder)) return;
                Directory.CreateDirectory(Dir);
                var snap = SyncEngine.Snapshot(Environment.MachineName, App.Bookmarks, App.Settings.SyncPasswords ? App.Passwords : null);
                var key = Passphrase();
                WriteFile(OwnFile, SyncEngine.Write(snap, key));
                if (VisitsOn && _visitsDirty) WriteFile(OwnVisits, VisitsFile.Write(OwnVisitsNow(), key));
            }
            catch (Exception) { }
        }
    }
}
