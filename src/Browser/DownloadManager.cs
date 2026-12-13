using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    public static class Downloads
    {
        [DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

        static readonly Guid DownloadsId = new Guid("374DE290-123F-4565-9164-39C4925E467B");

        /// <summary>The folder from Settings, otherwise the Windows Downloads folder.</summary>
        public static string Folder()
        {
            var s = App.Settings?.DownloadFolder ?? "";
            if (s.Length > 0 && Directory.Exists(s)) return s;
            try
            {
                if (SHGetKnownFolderPath(DownloadsId, 0, IntPtr.Zero, out var p) == 0)
                {
                    var r = Marshal.PtrToStringUni(p) ?? "";
                    Marshal.FreeCoTaskMem(p);
                    if (r.Length > 0) return r;
                }
            }
            catch (Exception) { }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }
    }

    /// <summary>All downloads of all windows (Chromium's download handler): the panel, pause / resume / cancel,
    /// torrents handed to ArtCore Client. Finished ones are remembered in downloads.json.</summary>
    public sealed class DownloadManager : CefSharp.Handler.DownloadHandler
    {
        public List<DownloadEntry> Items { get; } = new List<DownloadEntry>();
        readonly Dictionary<int, DownloadEntry> _byCef = new Dictionary<int, DownloadEntry>();
        readonly Dictionary<DownloadEntry, IDownloadItemCallback> _callbacks = new Dictionary<DownloadEntry, IDownloadItemCallback>();
        readonly Dictionary<DownloadEntry, string> _pending = new Dictionary<DownloadEntry, string>();
        readonly Dictionary<DownloadEntry, MainWindow> _owner = new Dictionary<DownloadEntry, MainWindow>();
        readonly HashSet<DownloadEntry> _private = new HashSet<DownloadEntry>();
        readonly HashSet<DownloadEntry> _torrent = new HashSet<DownloadEntry>();
        // Контекстное «Сохранить … как…»: адреса, чья следующая загрузка должна спросить путь, даже если в настройках это выключено.
        readonly HashSet<string> _askNext = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // 3.1: the browser's own engine (FastDownload): running jobs, where to hand a download back to Chromium
        readonly Dictionary<DownloadEntry, FastDownload> _fast = new Dictionary<DownloadEntry, FastDownload>();
        readonly Dictionary<DownloadEntry, CancellationTokenSource> _fastRun = new Dictionary<DownloadEntry, CancellationTokenSource>();
        readonly Dictionary<DownloadEntry, IWebBrowser> _origin = new Dictionary<DownloadEntry, IWebBrowser>();
        readonly Dictionary<DownloadEntry, (long bytes, DateTime at)> _speedMark = new Dictionary<DownloadEntry, (long, DateTime)>();
        readonly ConcurrentDictionary<string, string> _method = new ConcurrentDictionary<string, string>();
        readonly ConcurrentDictionary<string, byte> _letThrough = new ConcurrentDictionary<string, byte>();
        static readonly Lazy<HttpClient> FastHttp = new Lazy<HttpClient>(FastDownload.CreateClient);
        readonly Dispatcher _ui;
        readonly DispatcherTimer _refresh;
        bool _dirty;
        static string FilePath => AppPaths.DataFile("downloads.json");

        public DownloadManager()
        {
            _ui = Application.Current.Dispatcher;
            foreach (var d in JsonFile.Load<DownloadData>(FilePath).Items)
            {
                if (d.State == DownloadState.InProgress || d.State == DownloadState.Paused)
                {
                    // the browser's own downloads continue where they stopped (their part file and progress are on disk)
                    if (d.Fast && d.Resumable && File.Exists(d.Path + FastDownload.PartSuffix) && File.Exists(d.Path + FastDownload.PartSuffix + ".json"))
                    {
                        d.State = DownloadState.Paused;
                        var st = FastJobState.Load(d.Path + FastDownload.PartSuffix + ".json");
                        if (st != null) { d.Total = st.Total; d.Received = st.Segments.Sum(x => x.Done); }
                    }
                    else d.State = DownloadState.Failed;
                }
                Items.Add(d);
            }
            ApplySpeedLimit();
            _refresh = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _refresh.Tick += (s, e) => Flush();
        }

        public bool HasActive => Items.Any(d => d.IsActive);

        public static void ApplySpeedLimit() => SpeedLimiter.Shared.BytesPerSecond = Math.Max(0, App.Settings?.DownloadSpeedLimitKb ?? 0) * 1024L;

        public void Save()
        {
            // finished ones, and the browser's own unfinished ones (they continue after a restart)
            var keep = Items.Where(d => (!d.IsActive || (d.Fast && d.Resumable)) && !_private.Contains(d)).Take(200).ToList();
            try { JsonFile.Save(FilePath, new DownloadData { Items = keep }); } catch (Exception) { }
        }

        /// <summary>The list for the downloads panel.</summary>
        public object Snapshot() => Items.Select(d => new
        {
            id = d.Id, name = d.FileName.Length > 0 ? d.FileName : UrlInput.TitleFallback(d.Url), state = d.State.ToString(), status = d.StatusText,
            progress = d.Progress, sent = d.SentToClient, torrent = _torrent.Contains(d) || DownloadFiles.IsTorrent(d.Path, ""),
            fast = d.Fast, canPause = !d.Fast || d.Resumable,
        }).ToList();

        void Changed()
        {
            _dirty = true;
            if (!_refresh.IsEnabled) _refresh.Start();
        }

        void Flush()
        {
            PollFast();
            if (!_dirty) { if (!HasActive) _refresh.Stop(); return; }
            _dirty = false;
            foreach (var w in App.Windows)
            {
                w.Flyout.RefreshDownloads();
                w.SendNav();
            }
        }

        // ------------------------------------------------------------------ Chromium's side (its own threads)

        protected override bool CanDownload(IWebBrowser chromiumWebBrowser, IBrowser browser, string url, string requestMethod)
        {
            if (!string.IsNullOrEmpty(url)) _method[url] = requestMethod ?? "";
            return true;
        }

        /// <summary>3.1: a download the browser's own engine takes (GET over http(s), not a .torrent, not tiny, "ask where" off).</summary>
        bool TakeFast(string url, string name, string mime, long total)
        {
            var s = App.Settings;
            if (!s.FastDownloads || (s.AskWhereToSave && !App.SelfTestMode)) return false;
            if (_letThrough.TryRemove(url, out _)) return false;       // handed back to Chromium
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return false;
            if (_method.TryGetValue(url, out var m) && m.Length > 0 && !string.Equals(m, "GET", StringComparison.OrdinalIgnoreCase)) return false;
            if (DownloadFiles.IsTorrent(name, mime) || DownloadFiles.IsTorrent(url)) return false;
            if (total > 0 && total < 1024 * 1024) return false;           // small files: nothing to gain
            return true;
        }

        /// <summary>Контекстное «Сохранить … как…»: следующая загрузка этого адреса спросит путь, даже если в настройках выключено «спрашивать, куда сохранять».</summary>
        public void AskWhereNext(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            lock (_askNext) _askNext.Add(url);
        }

        protected override bool OnBeforeDownload(IWebBrowser chromiumWebBrowser, IBrowser browser, DownloadItem item, IBeforeDownloadCallback callback)
        {
            if (callback.IsDisposed) return false;
            var s = App.Settings;
            var name = string.IsNullOrEmpty(item.SuggestedFileName) ? "download" : item.SuggestedFileName;
            var folder = Downloads.Folder();
            Directory.CreateDirectory(folder);
            var path = DownloadFiles.UniquePath(folder, name, p => File.Exists(p) || File.Exists(p + ".crdownload") || File.Exists(p + FastDownload.PartSuffix));
            int id = item.Id;
            string url = item.Url ?? "", mime = item.MimeType ?? "";
            // «Сохранить … как…» из контекстного меню пометило адрес.
            bool forced;
            lock (_askNext) { forced = _askNext.Remove(url) | _askNext.Remove(item.OriginalUrl ?? ""); }
            bool ask = s.AskWhereToSave && !App.SelfTestMode;
            long total = item.TotalBytes;

            // Для «Сохранить … как…» спрашиваем путь СВОИМ диалогом ДО загрузки и качаем прямо в выбранный файл.
            // Так не бывает «сначала скачал в папку по умолчанию, потом спросил» (Chromium для мелких файлов успевает скачать во временный, пока открыт его диалог).
            if (forced && !App.SelfTestMode)
            {
                var w0 = App.WindowOf(chromiumWebBrowser) ?? App.LastActive;
                _ui.BeginInvoke(new Action(() =>
                {
                    string chosen = "";
                    try
                    {
                        var dlg = new Microsoft.Win32.SaveFileDialog { FileName = name, InitialDirectory = folder };
                        var ok = w0 != null ? dlg.ShowDialog(w0) : dlg.ShowDialog();
                        if (ok == true) chosen = dlg.FileName;
                    }
                    catch (Exception) { }
                    if (callback.IsDisposed) return;
                    // Отмена в диалоге: освобождаем колбэк без Continue — Chromium не начинает загрузку (как в быстром движке).
                    if (chosen.Length == 0) { try { callback.Dispose(); } catch (Exception) { } return; }
                    var entry = new DownloadEntry { Url = url, Path = chosen, State = DownloadState.InProgress, Total = Math.Max(0, total) };
                    _byCef[id] = entry;
                    Items.Insert(0, entry);
                    if (w0 != null) _owner[entry] = w0;
                    if (w0?.IsPrivate == true) _private.Add(entry);
                    if (DownloadFiles.IsTorrent(name, mime) || DownloadFiles.IsTorrent(url)) _torrent.Add(entry);
                    Changed();
                    if (w0 != null && s.OpenDownloadsPanel) w0.OpenFlyout("downloads", default(System.Text.Json.JsonElement));
                    try { callback.Continue(chosen, false); } catch (Exception) { }
                }));
                return true;
            }

            if (TakeFast(url, name, mime, total))
            {
                // Chromium's own download stops here (the callback is released without Continue); the engine fetches it instead
                string referer = "";
                ICookieManager? cookies = null;
                try { referer = browser.MainFrame?.Url ?? ""; } catch (Exception) { }
                try { cookies = browser.GetHost()?.RequestContext?.GetCookieManager(null); } catch (Exception) { }
                try { callback.Dispose(); } catch (Exception) { }
                _ui.BeginInvoke(new Action(() =>
                {
                    var w = App.WindowOf(chromiumWebBrowser) ?? App.LastActive;
                    var entry = new DownloadEntry { Url = url, Path = path, State = DownloadState.InProgress, Total = Math.Max(0, total), Fast = true,
                                                    Referer = referer.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? referer : "" };
                    Items.Insert(0, entry);
                    _origin[entry] = chromiumWebBrowser;
                    if (w != null) _owner[entry] = w;
                    if (w?.IsPrivate == true) _private.Add(entry);
                    Changed();
                    if (w != null && s.OpenDownloadsPanel)
                        w.OpenFlyout("downloads", default(System.Text.Json.JsonElement));
                    _ = StartFast(entry, cookies);
                }));
                return true;
            }
            _ui.BeginInvoke(new Action(() =>
            {
                var w = App.WindowOf(chromiumWebBrowser) ?? App.LastActive;
                var entry = new DownloadEntry { Url = url, Path = path, State = DownloadState.InProgress, Total = Math.Max(0, total) };
                _byCef[id] = entry;
                Items.Insert(0, entry);
                if (w != null) _owner[entry] = w;
                if (w?.IsPrivate == true) _private.Add(entry);
                if (DownloadFiles.IsTorrent(name, mime) || DownloadFiles.IsTorrent(url)) _torrent.Add(entry);
                Changed();
                if (w != null && s.OpenDownloadsPanel)
                    w.OpenFlyout("downloads", default(System.Text.Json.JsonElement));
            }));
            callback.Continue(path, ask);
            return true;
        }

        protected override void OnDownloadUpdated(IWebBrowser chromiumWebBrowser, IBrowser browser, DownloadItem item, IDownloadItemCallback callback)
        {
            int id = item.Id;
            bool complete = item.IsComplete, cancelled = item.IsCancelled, inProgress = item.IsInProgress;
            long received = item.ReceivedBytes, total = item.TotalBytes, speed = item.CurrentSpeed;
            string full = item.FullPath ?? "";
            _ui.BeginInvoke(new Action(() =>
            {
                if (!_byCef.TryGetValue(id, out var d)) return;
                if (!callback.IsDisposed) _callbacks[d] = callback;
                if (_pending.TryGetValue(d, out var act) && !callback.IsDisposed)
                {
                    _pending.Remove(d);
                    try
                    {
                        if (act == "pause") callback.Pause();
                        else if (act == "resume") callback.Resume();
                        else if (act == "cancel") callback.Cancel();
                    }
                    catch (Exception) { }
                }
                if (full.Length > 0 && full != d.Path) d.Path = full;
                if (total > 0) d.Total = total;
                d.Received = received;
                if (complete)
                {
                    d.State = DownloadState.Completed;
                    d.Speed = 0;
                    _callbacks.Remove(d);
                    Finished(d);
                }
                else if (cancelled)
                {
                    if (d.State != DownloadState.Cancelled) d.State = DownloadState.Cancelled;
                    d.Speed = 0;
                    _callbacks.Remove(d);
                    Save();
                }
                else if (inProgress)
                {
                    if (d.State != DownloadState.Paused) d.State = DownloadState.InProgress;
                    d.Speed = d.State == DownloadState.Paused ? 0 : speed;
                }
                else if (d.State == DownloadState.InProgress)
                {
                    d.State = DownloadState.Failed;
                    d.Error = Loc.T("dl.network");
                    d.Speed = 0;
                    Save();
                }
                Changed();
            }));
        }

        /// <summary>A finished download stays in the panel with "Open file" (like Edge); nothing opens by itself.</summary>
        void Finished(DownloadEntry d)
        {
            Save();
            _owner.TryGetValue(d, out var w);
            w = w ?? App.LastActive;
            if (w != null && App.Settings.OpenDownloadsPanel && !w.Flyout.IsOpen)
                w.OpenFlyout("downloads", default(System.Text.Json.JsonElement));
        }

        /// <summary>A .torrent goes to ArtCore Client (when installed), anything else to its own program.</summary>
        void OpenFile(MainWindow w, DownloadEntry d)
        {
            if (!File.Exists(d.Path)) { w.Toast(Loc.T("dl.missing"), "fa-triangle-exclamation"); return; }
            bool torrent = _torrent.Contains(d) || DownloadFiles.IsTorrent(d.Path, "");
            if (torrent) { SendToClient(w, d); return; }
            App.OpenFile(d.Path);
        }

        void SendToClient(MainWindow w, DownloadEntry d)
        {
            var exe = ArtCoreApps.FindClient(App.Settings.ClientPath);
            if (exe.Length == 0) { App.OpenFile(d.Path); return; }
            try
            {
                ArtCoreApps.SendToClient(exe, d.Path);
                d.SentToClient = true;
                d.RefreshTexts();
                Save();
            }
            catch (Exception ex) { w.Toast(Loc.T("client.failed", ex.Message), "fa-triangle-exclamation"); }
        }

        // ------------------------------------------------------------------ the panel's buttons

        public void Command(MainWindow w, string id, string cmd)
        {
            var d = Items.FirstOrDefault(x => x.Id == id);
            if (d == null) return;
            if (d.Fast && FastCommand(w, d, cmd)) { Changed(); Flush(); return; }
            switch (cmd)
            {
                case "pause": d.State = DownloadState.Paused; d.Speed = 0; Act(d, "pause"); break;
                case "resume": d.State = DownloadState.InProgress; Act(d, "resume"); break;
                case "cancel": d.State = DownloadState.Cancelled; d.Speed = 0; Act(d, "cancel"); Save(); break;
                case "remove": if (d.IsActive) Act(d, "cancel"); Items.Remove(d); _private.Remove(d); Save(); break;
                case "show": App.ShowInFolder(d.Path); break;
                case "open": OpenFile(w, d); w.Flyout.Hide(); break;
                case "client": if (File.Exists(d.Path)) SendToClient(w, d); else w.Toast(Loc.T("dl.missing"), "fa-triangle-exclamation"); w.Flyout.Hide(); break;
                case "player":
                case "music":
                case "convert":
                {
                    var app = MediaTools.AppByKey(cmd)!;
                    var exe = MediaTools.Exe(app);
                    if (exe.Length == 0) MediaTools.Missing(w, app);
                    else if (!File.Exists(d.Path)) w.Toast(Loc.T("dl.missing"), "fa-triangle-exclamation");
                    else ArtCoreApps.Start(exe, d.Path);
                    w.Flyout.Hide();
                    break;
                }
                case "retry":
                    Items.Remove(d);
                    Save();
                    w.Active?.View?.GetBrowserHost()?.StartDownload(d.Url);
                    break;
            }
            Changed();
            Flush();
        }

        void Act(DownloadEntry d, string action)
        {
            if (_callbacks.TryGetValue(d, out var cb) && !cb.IsDisposed)
            {
                try
                {
                    if (action == "pause") cb.Pause();
                    else if (action == "resume") cb.Resume();
                    else cb.Cancel();
                    return;
                }
                catch (Exception) { }
            }
            _pending[d] = action;
        }

        // ------------------------------------------------------------------ 3.1: the browser's own engine

        async Task StartFast(DownloadEntry d, ICookieManager? cookies)
        {
            if (_fastRun.ContainsKey(d)) return;
            var fd = new FastDownload(FastHttp.Value, d.Url, d.Path) { Threads = Math.Max(1, Math.Min(16, App.Settings.DownloadThreads)) };
            fd.Headers["User-Agent"] = CefSetup.UserAgent;
            fd.Headers["Accept"] = "*/*";
            if (d.Referer.Length > 0) fd.Headers["Referer"] = d.Referer;
            var cookie = await CookieHeader(cookies ?? SafeGlobalCookies(), d.Url);
            if (cookie.Length > 0) fd.Headers["Cookie"] = cookie;
            var cts = new CancellationTokenSource();
            _fast[d] = fd;
            _fastRun[d] = cts;
            _speedMark[d] = (fd.Received, DateTime.UtcNow);
            d.State = DownloadState.InProgress;
            d.Error = "";
            Changed();
            FastResult r;
            try { r = await Task.Run(() => fd.Run(cts.Token)); }
            catch (Exception ex) { r = FastResult.Failed; d.Error = ex.Message; }
            _fastRun.Remove(d);
            _fast.Remove(d);
            _speedMark.Remove(d);
            cts.Dispose();
            d.Streams = 0;
            d.Speed = 0;
            d.Resumable = fd.Resumable || r == FastResult.NotSupported;
            if (fd.Total > 0) d.Total = fd.Total;
            switch (r)
            {
                case FastResult.Completed:
                    d.Path = fd.FinalPath;
                    d.Received = d.Total = Math.Max(fd.Total, fd.Received);
                    d.State = DownloadState.Completed;
                    Finished(d);
                    break;
                case FastResult.Paused:
                    if (d.State == DownloadState.Cancelled) fd.Discard();
                    else
                    {
                        d.State = DownloadState.Paused;
                        d.Received = fd.Resumable ? fd.Received : 0;
                    }
                    Save();
                    break;
                case FastResult.NotSupported:
                    // the server didn't answer as expected before the first byte: Chromium downloads it its own way
                    fd.Discard();
                    Items.Remove(d);
                    _letThrough[d.Url] = 1;
                    _origin.TryGetValue(d, out var origin);
                    _origin.Remove(d);
                    _owner.TryGetValue(d, out var ow);
                    var host = origin?.GetBrowserHost() ?? (ow ?? App.LastActive)?.Active?.View?.GetBrowserHost();
                    try { host?.StartDownload(d.Url); } catch (Exception) { }
                    break;
                default:
                    d.State = DownloadState.Failed;
                    if (d.Error.Length == 0) d.Error = fd.Error.Length > 0 ? fd.Error : Loc.T("dl.network");
                    Save();
                    break;
            }
            Changed();
        }

        static ICookieManager? SafeGlobalCookies()
        {
            try { return Cef.GetGlobalCookieManager(); } catch (Exception) { return null; }
        }

        static async Task<string> CookieHeader(ICookieManager? cm, string url)
        {
            if (cm == null) return "";
            try
            {
                var list = await cm.VisitUrlCookiesAsync(url, true);
                return string.Join("; ", list.Select(c => c.Name + "=" + c.Value));
            }
            catch (Exception) { return ""; }
        }

        /// <summary>Progress and speed of the running jobs, for the panel (called by the refresh timer).</summary>
        void PollFast()
        {
            if (_fast.Count == 0) return;
            var now = DateTime.UtcNow;
            foreach (var kv in _fast.ToList())
            {
                var d = kv.Key;
                var fd = kv.Value;
                long got = fd.Received;
                if (fd.Total > 0) d.Total = fd.Total;
                d.Received = got;
                d.Streams = fd.ActiveStreams;
                if (_speedMark.TryGetValue(d, out var mark))
                {
                    var dt = (now - mark.at).TotalSeconds;
                    if (dt >= 0.9)
                    {
                        var v = Math.Max(0, got - mark.bytes) / dt;
                        d.Speed = d.Speed > 0 ? d.Speed * 0.5 + v * 0.5 : v;
                        _speedMark[d] = (got, now);
                    }
                }
            }
            _dirty = true;
        }

        /// <summary>The panel's buttons for the engine's downloads; false: the usual handling.</summary>
        bool FastCommand(MainWindow w, DownloadEntry d, string cmd)
        {
            _fastRun.TryGetValue(d, out var run);
            switch (cmd)
            {
                case "pause":
                    if (run != null) { d.State = DownloadState.Paused; run.Cancel(); }
                    return true;
                case "resume":
                case "retry":
                    if (run == null) _ = StartFast(d, null);
                    return true;
                case "cancel":
                case "remove":
                    d.State = DownloadState.Cancelled;
                    d.Speed = 0;
                    if (run != null) run.Cancel();
                    else new FastDownload(FastHttp.Value, d.Url, d.Path).Discard();
                    if (cmd == "remove") { Items.Remove(d); _private.Remove(d); }
                    Save();
                    return true;
            }
            return false;
        }

        /// <summary>Closing the browser: running jobs stop and keep their progress (they continue at the next start).</summary>
        public void PauseAllFast()
        {
            foreach (var kv in _fastRun.ToList())
            {
                kv.Key.State = DownloadState.Paused;
                try { kv.Value.Cancel(); } catch (Exception) { }
            }
            Save();
        }

        public void ClearFinished()
        {
            Items.RemoveAll(x => !x.IsActive);
            Save();
            Changed();
            Flush();
        }
    }
}
