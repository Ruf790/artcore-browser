using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    /// <summary>A page view that runs in Chromium's "Chrome style" when extensions are on: extensions only run there.</summary>
    public sealed class PageView : CefSharp.WinForms.ChromiumWebBrowser
    {
        public PageView(string address, IRequestContext? context) : base(address, context) { }

        protected override IWindowInfo CreateBrowserWindowInfo(IntPtr handle)
        {
            var info = base.CreateBrowserWindowInfo(handle);
            if (ExtensionManager.ChromeStyle) ExtensionManager.SetChromeStyle(info);
            return info;
        }
    }

    /// <summary>Chrome extensions: installed from the Chrome Web Store (CRX) or an unpacked folder into Data\Extensions,
    /// given to Chromium at start (--load-extension). Changes need a restart.</summary>
    public static class ExtensionManager
    {
        public static string Root => Path.Combine(AppPaths.DataDir, "Extensions");

        /// <summary>Extensions are on and at least one is enabled (decided at start: Chromium reads them once).</summary>
        public static bool Loaded { get; private set; }
        /// <summary>New page views run in Chrome style (= Loaded; the self-test turns it on for one tab only).</summary>
        public static bool ChromeStyle { get; set; }

        public static List<ExtensionInfo> List => App.Settings.Extensions;

        /// <summary>The command line for Chromium.</summary>
        public static void Apply(CefSettingsBase s)
        {
            var a = App.Settings;
            var load = a.ExtensionsOn ? Extensions.LoadList(a.Extensions) : new List<string>();
            Loaded = load.Count > 0;
            ChromeStyle = Loaded && !App.SelfTestMode;
            if (!Loaded) return;
            s.CefCommandLineArgs["load-extension"] = string.Join(",", load);
            var off = s.CefCommandLineArgs.ContainsKey("disable-features") ? s.CefCommandLineArgs["disable-features"] + "," : "";
            s.CefCommandLineArgs["disable-features"] = off + "DisableLoadExtensionCommandLineSwitch,ExtensionManifestV2Unsupported,ExtensionManifestV2Disabled";
            Program.Trace("extensions: " + load.Count);
        }

        public static void SetChromeStyle(IWindowInfo info)
        {
            try
            {
                var p = info.GetType().GetProperty("RuntimeStyle");
                if (p == null || !p.PropertyType.IsEnum) return;
                foreach (var n in Enum.GetNames(p.PropertyType))
                    if (n.Equals("Chrome", StringComparison.OrdinalIgnoreCase)) { p.SetValue(info, Enum.Parse(p.PropertyType, n)); return; }
            }
            catch (Exception ex) { Program.Trace("chrome style: " + ex.Message); }
        }

        public static async Task<ExtensionInfo> InstallFromStore(string input)
        {
            var id = Extensions.IdFromInput(input);
            if (id.Length == 0) throw new ArgumentException(Loc.T("ext.badLink"));
            byte[] crx;
            using (var http = Updater.Http())
            {
                http.Timeout = TimeSpan.FromMinutes(3);
                crx = await http.GetByteArrayAsync(Extensions.CrxUrl(id, Cef.ChromiumVersion));
            }
            Directory.CreateDirectory(Root);
            var info = await Task.Run(() => Extensions.InstallCrx(Root, crx, id));
            Add(info);
            return info;
        }

        public static ExtensionInfo InstallFolder(string folder)
        {
            Directory.CreateDirectory(Root);
            var info = Extensions.InstallFolder(Root, folder);
            Add(info);
            return info;
        }

        static void Add(ExtensionInfo info)
        {
            var s = App.Settings;
            var old = s.Extensions.FirstOrDefault(x => x.Id == info.Id);
            if (old != null)
            {
                info.Enabled = old.Enabled;
                if (old.Path != info.Path) TryDelete(old.Path);
                s.Extensions.Remove(old);
            }
            s.Extensions.Add(info);
            s.ExtensionsOn = true;
            App.SaveSettings();
        }

        public static void Remove(string id)
        {
            var s = App.Settings;
            var e = s.Extensions.FirstOrDefault(x => x.Id == id);
            if (e == null) return;
            s.Extensions.Remove(e);
            App.SaveSettings();
            if (e.Path.StartsWith(Root, StringComparison.OrdinalIgnoreCase))
            {
                var dir = e.Source == "store" ? Path.GetDirectoryName(e.Path)! : e.Path;
                TryDelete(dir);
            }
        }

        public static void SetEnabled(string id, bool on)
        {
            var e = App.Settings.Extensions.FirstOrDefault(x => x.Id == id);
            if (e == null) return;
            e.Enabled = on;
            App.SaveSettings();
        }

        static void TryDelete(string dir)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch (Exception ex) { Program.Trace("extension folder: " + ex.Message); }
        }

        /// <summary>The icon as a data: URL for the panels (they can't read files).</summary>
        public static string IconData(ExtensionInfo e)
        {
            try
            {
                if (e.Icon.Length == 0) return "";
                var f = Path.Combine(e.Path, e.Icon.TrimStart('/').Replace('/', '\\'));
                if (!File.Exists(f) || new FileInfo(f).Length > 200_000) return "";
                var ext = Path.GetExtension(f).ToLowerInvariant();
                var mime = ext == ".svg" ? "image/svg+xml" : ext == ".jpg" || ext == ".jpeg" ? "image/jpeg" : "image/png";
                return "data:" + mime + ";base64," + Convert.ToBase64String(File.ReadAllBytes(f));
            }
            catch (Exception) { return ""; }
        }

        public static string PageUrl(ExtensionInfo e, string page) => "chrome-extension://" + e.Id + "/" + page.TrimStart('/');

        public static object Rows() => App.Settings.Extensions.Select(e => new
        {
            id = e.Id, name = e.Name, version = e.Version, description = e.Description, enabled = e.Enabled, source = e.Source,
            icon = IconData(e), popup = e.Popup.Length > 0, options = e.Options.Length > 0, mv = e.ManifestVersion,
            missing = !Directory.Exists(e.Path),
        }).ToList();
    }

    public sealed partial class MainWindow
    {
        /// <summary>Commands from the extensions panel and settings.</summary>
        public async void ExtensionCommand(string cmd, JsonElement m, BrowserTab? page = null)
        {
            var id = WebUi.Str(m, "id");
            var e = App.Settings.Extensions.FirstOrDefault(x => x.Id == id);
            switch (cmd)
            {
                case "popup":
                    Flyout.Hide();
                    if (e != null) OpenSideApp(ExtensionManager.PageUrl(e, e.Popup.Length > 0 ? e.Popup : e.Options));
                    break;
                case "options":
                    Flyout.Hide();
                    if (e != null && e.Options.Length > 0) AddTab(ExtensionManager.PageUrl(e, e.Options));
                    break;
                case "toggle":
                    ExtensionManager.SetEnabled(id, WebUi.Bool(m, "on"));
                    AskRestart();
                    break;
                case "remove":
                    if (e == null) break;
                    if (Dialogs.Confirm(this, Loc.T("ext.remove"), Loc.T("ext.removeAsk", e.Name), Loc.T("btn.remove"), Loc.T("btn.cancel"))?.Button != "yes") break;
                    ExtensionManager.Remove(id);
                    AskRestart();
                    break;
                case "store":
                {
                    var input = WebUi.Str(m, "url");
                    try
                    {
                        Toast(Loc.T("ext.installing"), "fa-puzzle-piece");
                        var info = await ExtensionManager.InstallFromStore(input);
                        Toast(Loc.T("ext.installed", info.Name), "fa-puzzle-piece", Loc.T("upd.restart"), App.Restart, 15);
                    }
                    catch (Exception ex) { Toast(Loc.T("ext.failed", ex.Message), "fa-triangle-exclamation", null, null, 10); }
                    break;
                }
                case "folder":
                {
                    using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = Loc.T("ext.pickFolder"), ShowNewFolderButton = false })
                    {
                        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) break;
                        try
                        {
                            var info = ExtensionManager.InstallFolder(dlg.SelectedPath);
                            Toast(Loc.T("ext.installed", info.Name), "fa-puzzle-piece", Loc.T("upd.restart"), App.Restart, 15);
                        }
                        catch (Exception ex) { Toast(Loc.T("ext.failed", ex.Message), "fa-triangle-exclamation", null, null, 10); }
                    }
                    break;
                }
                case "restart": App.Restart(); break;
            }
            App.BroadcastPages();
            SendState();
        }

        void AskRestart() => Toast(Loc.T("ext.restart"), "fa-puzzle-piece", Loc.T("upd.restart"), App.Restart, 15);

        /// <summary>A Chrome Web Store page: offer to add the extension here.</summary>
        public void OfferStoreInstall(BrowserTab t)
        {
            if (t != Active || !Extensions.IsStoreDetail(t.DisplayUrl)) return;
            var id = Extensions.IdFromInput(t.DisplayUrl);
            if (App.Settings.Extensions.Any(x => x.Id == id)) return;
            ShowInfo("ext", Loc.T("ext.storeOffer"), "fa-puzzle-piece", Loc.T("ext.add"), Loc.T("btn.no"), a =>
            {
                if (a == "yes") ExtensionCommand("store", JsonDocument.Parse(JsonSerializer.Serialize(new { url = t.DisplayUrl })).RootElement);
            });
        }
    }
}

namespace ArtCore.Browser
{
    /// <summary>2.4: tabs between windows, dropped links, previews, grouping by site, frozen groups.</summary>
    public sealed partial class MainWindow
    {
        // ------------------------------------------------------------------ moving tabs between windows

        /// <summary>The tab with its page goes to another window (nothing reloads: the page window is moved).</summary>
        public void MoveTabTo(BrowserTab t, MainWindow target, int index = -1)
        {
            if (target == this || !Tabs.Contains(t) || target.IsPrivate != IsPrivate) return;
            bool wasActive = t == Active;
            if (InSplit(t)) EndSplit();
            if (t.InPip) t.ClosePip();
            int i = Tabs.IndexOf(t);
            if (t.Group != null) { var g = t.Group; t.Group = null; if (!Tabs.Any(x => x != t && x.Group == g)) Groups.Remove(g); }
            foreach (var x in Tabs) if (x.Opener == t) x.Opener = null;
            t.Opener = null;
            Tabs.RemoveAt(i);
            if (t.View != null) _panel.Controls.Remove(t.View);
            t.MoveToWindow(target);
            target.AdoptTab(t, index);
            if (Tabs.Count == 0)
            {
                Active = null;
                _closing = true;
                Close();
                return;
            }
            if (wasActive) { Active = null; Activate(Tabs[Math.Min(i, Tabs.Count - 1)]); }
            else SendTabs();
            App.SessionChanged();
        }

        void AdoptTab(BrowserTab t, int index)
        {
            Tabs.Insert(index < 0 || index > Tabs.Count ? Tabs.Count : index, t);
            if (t.View != null)
            {
                t.View.KeyboardHandler = new ShortcutHandler(this, true);
                t.View.Visible = false;
                _panel.Controls.Add(t.View);
            }
            Activate(t);
            App.BringToFront(this);
        }

        /// <summary>A tab dragged out of the strip: into another window's strip, or into a new window where it was dropped.</summary>
        public void TearOff(int id, double sx, double sy)
        {
            var cur = System.Windows.Forms.Cursor.Position;       // device pixels, like PointToScreen
            sx = cur.X;
            sy = cur.Y;
            var t = Tabs.FirstOrDefault(x => x.Id == id);
            if (t == null) return;
            var target = App.Windows.FirstOrDefault(w => w != this && w.IsPrivate == IsPrivate && w.StripContains(sx, sy));
            if (target != null) { MoveTabTo(t, target, target.StripIndexAt(sx)); return; }
            if (StripContains(sx, sy, 60)) return;          // dropped back on its own strip
            if (Tabs.Count == 1) { Left = sx - 120; Top = sy - 16; return; }    // the only tab: the window follows
            var nw = App.OpenWindow(IsPrivate, new List<string>());
            nw.WindowState = WindowState.Normal;
            nw.Left = Math.Max(0, sx - 120);
            nw.Top = Math.Max(0, sy - 16);
            nw.Width = Math.Max(800, ActualWidth * 0.8);
            nw.Height = Math.Max(560, ActualHeight * 0.8);
            var blank = nw.Tabs.ToList();
            MoveTabTo(t, nw);
            foreach (var b in blank) if (b.IsNewTab) nw.CloseTab(b);
        }

        /// <summary>The point (screen pixels) is on this window's tab strip (the title bar row; the whole pane with vertical tabs).</summary>
        public bool StripContains(double sx, double sy, double slack = 0)
        {
            if (!IsVisible || WindowState == WindowState.Minimized) return false;
            try
            {
                var tl = PointToScreen(new Point(0, 0));
                var br = PointToScreen(new Point(ActualWidth, ActualHeight));
                if (sx < tl.X || sx > br.X || sy < tl.Y - slack || sy > br.Y) return false;
                double scale = (br.X - tl.X) / Math.Max(1, ActualWidth);
                if (App.Settings.VerticalTabs) return sx < tl.X + (App.Settings.VerticalTabsCollapsed ? 60 : App.Settings.VerticalTabsWidth) * scale;
                return sy < tl.Y + (44 + slack) * scale;
            }
            catch (InvalidOperationException) { return false; }
        }

        /// <summary>Where a tab dropped at this x lands (from the shell's last report of tab positions, else the end).</summary>
        public int StripIndexAt(double sx)
        {
            try
            {
                var tl = PointToScreen(new Point(0, 0));
                var br = PointToScreen(new Point(ActualWidth, 0));
                double scale = (br.X - tl.X) / Math.Max(1, ActualWidth);
                double x = (sx - tl.X) / scale;
                int i = 0;
                foreach (var c in _tabCentres) { if (x < c) return i; i++; }
            }
            catch (InvalidOperationException) { }
            return -1;
        }

        List<double> _tabCentres = new List<double>();

        // ------------------------------------------------------------------ dropped links and text

        /// <summary>A link, address or text dropped on the tab strip opens in a new tab (text is searched).</summary>
        public void DropOpen(string text, int beforeId)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return;
            var first = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0 && !l.StartsWith("#")) ?? text;
            var url = UrlInput.Resolve(first.Length > 2000 ? first.Substring(0, 2000) : first, App.Settings.Engine());
            var before = Tabs.FirstOrDefault(x => x.Id == beforeId);
            var t = AddTab(url, true, null);
            if (before != null)
            {
                int to = Tabs.IndexOf(before);
                if (to >= 0) MoveTab(t, to);
            }
        }

        // ------------------------------------------------------------------ tab previews

        public void ShowTabPreview(int id, JsonElement m)
        {
            var t = Tabs.FirstOrDefault(x => x.Id == id);
            if (t == null || !App.Settings.TabPreviews || Flyout.IsOpen) return;
            var rect = WebUi.Rect(m);
            Suggest.Show("preview", new
            {
                title = t.DisplayTitle, url = UrlInput.Display(t.IsNewTab ? "" : t.DisplayUrl), img = t == Active ? "" : t.Thumb,
                asleep = t.Asleep, mem = "",
            }, rect, false, false);
        }

        public void HideTabPreview()
        {
            if (Suggest.Kind == "preview") Suggest.Hide();
        }

        /// <summary>A small picture of the active page for the previews (taken while the page is on screen).</summary>
        public async Task CaptureThumb(BrowserTab t)
        {
            var v = t.View;
            if (v == null || !v.IsBrowserInitialized || !v.Visible || t.IsNewTab || t.IsInternal && !t.IsReader) return;
            try
            {
                using (var client = v.GetBrowser().GetDevToolsClient())
                {
                    var r = await client.Page.CaptureScreenshotAsync(CefSharp.DevTools.Page.CaptureScreenshotFormat.Jpeg, 55,
                        new CefSharp.DevTools.Page.Viewport { X = 0, Y = 0, Width = Math.Max(1, v.Width), Height = Math.Max(1, v.Height), Scale = 280.0 / Math.Max(280, v.Width) });
                    t.Thumb = "data:image/jpeg;base64," + Convert.ToBase64String(r.Data);
                }
            }
            catch (Exception) { }
        }

        System.Windows.Threading.DispatcherTimer? _thumbTimer;

        void StartThumbTimer()
        {
            _thumbTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
            _thumbTimer.Tick += (s, e) => { if (Active != null && IsActive) _ = CaptureThumb(Active); };
            _thumbTimer.Start();
        }

        // ------------------------------------------------------------------ grouping by site, frozen groups

        /// <summary>Tabs of the same site (two or more, not in a group yet) go into a group named after the site.</summary>
        public int GroupBySite()
        {
            int made = 0;
            var bySite = Tabs.Where(x => x.Group == null && !x.Pinned && x.IsWeb)
                             .GroupBy(x => SiteName(x.Host)).Where(g => g.Key.Length > 0 && g.Count() >= 2).ToList();
            foreach (var site in bySite)
            {
                var list = site.ToList();
                var g = NewGroup(list[0], site.Key);
                foreach (var t in list.Skip(1)) JoinGroup(t, g);
                made++;
            }
            if (made > 0) { SendTabs(); App.SessionChanged(); }
            return made;
        }

        static string SiteName(string host)
        {
            host = (host ?? "").ToLowerInvariant();
            if (host.StartsWith("www.")) host = host.Substring(4);
            if (host.StartsWith("m.")) host = host.Substring(2);
            return host;
        }

        /// <summary>All tabs of the group fall asleep (except the active one): a frozen group takes no memory.</summary>
        public int FreezeGroup(TabGroup g)
        {
            int n = 0;
            foreach (var t in Tabs.Where(x => x.Group == g).ToList())
                if (t != Active && t.Sleep()) n++;
            SendTabs();
            return n;
        }
    }
}
