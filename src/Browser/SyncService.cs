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
    /// a change, when a window is activated (at most once a minute: only the files' dates are looked at) and at exit.</summary>
    public static class SyncService
    {
        static DispatcherTimer? _debounce;
        static bool _merging, _running, _again;
        static DateTime _lastLook;
        static readonly Dictionary<string, DateTime> Seen = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        public static string Status { get; private set; } = "";
        public static string Error { get; private set; } = "";
        public static List<string> Machines { get; private set; } = new List<string>();
        public static event Action? Changed;

        public static string Dir => Path.Combine(App.Settings.SyncFolder, SyncEngine.FolderName);
        static string OwnFile => Path.Combine(Dir, SyncEngine.FileName(Environment.MachineName));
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
        }

        public static void Init()
        {
            App.Bookmarks.Changed += Schedule;
            App.Passwords.Changed += Schedule;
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
                bool news = Directory.GetFiles(Dir, "*" + SyncEngine.Extension)
                    .Any(f => !f.Equals(own, StringComparison.OrdinalIgnoreCase) && (!Seen.TryGetValue(f, out var t) || t != File.GetLastWriteTimeUtc(f)));
                if (news) _ = RunAsync(false);
            }
            catch (Exception) { }
        }

        /// <summary>Reads the other PCs' files (new ones, or all with force), merges them, writes this PC's file.</summary>
        public static async Task<SyncResult?> RunAsync(bool force)
        {
            if (!Configured) return null;
            if (_running) { _again = true; return null; }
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
                s.LastSync = DateTime.UtcNow;
                App.SaveSettings();
                Machines = machines.Prepend(Environment.MachineName).ToList();
                Error = string.Join(" ", errors);
                Status = total.Any ? Loc.T("set.syncResult", total.FavoritesAdded, total.FavoritesChanged, total.FavoritesRemoved,
                                          total.LoginsAdded, total.LoginsChanged, total.LoginsRemoved) : Loc.T("set.syncNothing");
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
                WriteFile(OwnFile, SyncEngine.Write(snap, Passphrase()));
            }
            catch (Exception) { }
        }
    }
}
