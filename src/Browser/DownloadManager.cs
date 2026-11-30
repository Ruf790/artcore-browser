using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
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
        readonly Dispatcher _ui;
        readonly DispatcherTimer _refresh;
        bool _dirty;
        static string FilePath => AppPaths.DataFile("downloads.json");

        public DownloadManager()
        {
            _ui = Application.Current.Dispatcher;
            foreach (var d in JsonFile.Load<DownloadData>(FilePath).Items)
            {
                if (d.State == DownloadState.InProgress || d.State == DownloadState.Paused) d.State = DownloadState.Failed;
                Items.Add(d);
            }
            _refresh = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _refresh.Tick += (s, e) => Flush();
        }

        public bool HasActive => Items.Any(d => d.IsActive);

        public void Save()
        {
            var keep = Items.Where(d => !d.IsActive && !_private.Contains(d)).Take(200).ToList();
            try { JsonFile.Save(FilePath, new DownloadData { Items = keep }); } catch (Exception) { }
        }

        /// <summary>The list for the downloads panel.</summary>
        public object Snapshot() => Items.Select(d => new
        {
            id = d.Id, name = d.FileName.Length > 0 ? d.FileName : UrlInput.TitleFallback(d.Url), state = d.State.ToString(), status = d.StatusText,
            progress = d.Progress, sent = d.SentToClient, torrent = _torrent.Contains(d) || DownloadFiles.IsTorrent(d.Path, ""),
        }).ToList();

        void Changed()
        {
            _dirty = true;
            if (!_refresh.IsEnabled) _refresh.Start();
        }

        void Flush()
        {
            if (!_dirty) { if (!HasActive) _refresh.Stop(); return; }
            _dirty = false;
            foreach (var w in App.Windows)
            {
                w.Flyout.RefreshDownloads();
                w.SendNav();
            }
        }

        // ------------------------------------------------------------------ Chromium's side (its own threads)

        protected override bool CanDownload(IWebBrowser chromiumWebBrowser, IBrowser browser, string url, string requestMethod) => true;

        protected override bool OnBeforeDownload(IWebBrowser chromiumWebBrowser, IBrowser browser, DownloadItem item, IBeforeDownloadCallback callback)
        {
            if (callback.IsDisposed) return false;
            var s = App.Settings;
            var name = string.IsNullOrEmpty(item.SuggestedFileName) ? "download" : item.SuggestedFileName;
            var folder = Downloads.Folder();
            Directory.CreateDirectory(folder);
            var path = DownloadFiles.UniquePath(folder, name);
            bool ask = s.AskWhereToSave && !App.SelfTestMode;
            int id = item.Id;
            string url = item.Url ?? "", mime = item.MimeType ?? "";
            long total = item.TotalBytes;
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

        public void ClearFinished()
        {
            Items.RemoveAll(x => !x.IsActive);
            Save();
            Changed();
            Flush();
        }
    }
}
