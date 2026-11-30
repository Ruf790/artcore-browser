using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Forms.Integration;
using ArtCore.Browser.Core;
using CefSharp;
using FormsBrowser = CefSharp.WinForms.ChromiumWebBrowser;

namespace ArtCore.Browser
{
    /// <summary>Popups of the side panel's sites open as tabs.</summary>
    sealed class SideLifeSpanHandler : CefSharp.Handler.LifeSpanHandler
    {
        readonly MainWindow _w;
        public SideLifeSpanHandler(MainWindow w) { _w = w; }

        protected override bool OnBeforePopup(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame, string targetUrl,
            string targetFrameName, WindowOpenDisposition targetDisposition, bool userGesture, IPopupFeatures popupFeatures,
            IWindowInfo windowInfo, IBrowserSettings browserSettings, ref bool noJavascriptAccess, out IWebBrowser? newBrowser)
        {
            newBrowser = null;
            if (userGesture && !string.IsNullOrEmpty(targetUrl)) _w.Dispatcher.BeginInvoke(new Action(() => _w.AddTab(targetUrl, true, _w.Active)));
            return true;
        }
    }

    public sealed partial class MainWindow
    {
        // ================================================================== split screen: two tabs side by side

        BrowserTab? _splitL, _splitR;
        double _splitRatio = 0.5;
        System.Windows.Forms.Panel? _splitBar;
        bool _splitDrag;

        public bool InSplit(BrowserTab? t) => t != null && (t == _splitL || t == _splitR);
        bool SplitShown => _splitL != null && _splitR != null && InSplit(Active);
        public BrowserTab? SplitOther(BrowserTab t) => t == _splitL ? _splitR : t == _splitR ? _splitL : null;

        /// <summary>The split button: the active tab gets a new tab next to it; pressed again, the two tabs go back to being separate.</summary>
        public void ToggleSplit()
        {
            if (InSplit(Active)) { EndSplit(); return; }
            var t = Active;
            if (t == null) return;
            EndSplit();
            var r = AddTab(null, false, t);
            StartSplit(t, r);
            Activate(r);
        }

        /// <summary>"Open link in split screen": the other half shows it.</summary>
        public void OpenSplit(string url)
        {
            var t = Active;
            if (t == null) return;
            var other = SplitOther(t);
            if (other != null) { other.Navigate(url); return; }
            EndSplit();
            var r = AddTab(url, false, t);
            StartSplit(t, r);
            Activate(t);
        }

        void StartSplit(BrowserTab l, BrowserTab r)
        {
            _splitL = l;
            _splitR = r;
            l.EnsureCreated();
            r.EnsureCreated();
            if (_splitBar == null)
            {
                _splitBar = new System.Windows.Forms.Panel { Cursor = System.Windows.Forms.Cursors.VSplit, Visible = false };
                _splitBar.MouseDown += (s, e) => { _splitDrag = true; _splitBar.Capture = true; };
                _splitBar.MouseUp += (s, e) => { _splitDrag = false; _splitBar.Capture = false; };
                _splitBar.MouseMove += (s, e) =>
                {
                    if (!_splitDrag || _panel.ClientSize.Width < 100) return;
                    _splitRatio = Math.Max(0.2, Math.Min(0.8, (_splitBar.Left + e.X) / (double)_panel.ClientSize.Width));
                    LayoutSplit();
                };
                _panel.Controls.Add(_splitBar);
                _panel.Resize += (s, e) => LayoutSplit();
            }
            _splitBar.BackColor = Theme.IsDark || IsPrivate ? System.Drawing.Color.FromArgb(60, 60, 70) : System.Drawing.Color.FromArgb(214, 214, 222);
            LayoutSplit();
            SendTabs();
        }

        public void EndSplit()
        {
            var pair = new[] { _splitL, _splitR };
            _splitL = _splitR = null;
            foreach (var x in pair)
                if (x?.View != null && !x.InPip)
                {
                    x.View.Dock = System.Windows.Forms.DockStyle.Fill;
                    x.View.Visible = x == Active;
                }
            if (_splitBar != null) _splitBar.Visible = false;
            if (pair[0] != null) SendTabs();
        }

        void LayoutSplit()
        {
            var l = _splitL;
            var r = _splitR;
            if (l == null || r == null) return;
            if (!SplitShown)
            {
                foreach (var x in new[] { l, r })
                    if (x.View != null && !x.InPip)
                    {
                        x.View.Dock = System.Windows.Forms.DockStyle.Fill;
                        x.View.Visible = x == Active;
                    }
                if (_splitBar != null) _splitBar.Visible = false;
                return;
            }
            l.EnsureCreated();
            r.EnsureCreated();
            int w = _panel.ClientSize.Width, h = _panel.ClientSize.Height;
            int lw = Math.Max(100, (int)(w * _splitRatio) - 3);
            foreach (var (x, b) in new[] { (l, new System.Drawing.Rectangle(0, 0, lw, h)), (r, new System.Drawing.Rectangle(lw + 6, 0, Math.Max(50, w - lw - 6), h)) })
            {
                if (x.View == null || x.InPip) continue;
                x.View.Dock = System.Windows.Forms.DockStyle.None;
                x.View.Bounds = b;
                x.View.Visible = true;
            }
            if (_splitBar != null)
            {
                _splitBar.Bounds = new System.Drawing.Rectangle(lw, 0, 6, h);
                _splitBar.Visible = true;
                _splitBar.BringToFront();
            }
        }

        /// <summary>A click into the other half of the split screen makes that tab the active one (address bar, back, reload follow).</summary>
        public void OnPageFocused(BrowserTab t)
        {
            if (SplitShown && InSplit(t) && t != Active) Activate(t);
        }

        // ================================================================== the side panel

        readonly WindowsFormsHost _sideHost = new WindowsFormsHost { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                                                                     Visibility = Visibility.Hidden };
        readonly System.Windows.Forms.Panel _sidePanel = new System.Windows.Forms.Panel();
        readonly Dictionary<string, FormsBrowser> _sideViews = new Dictionary<string, FormsBrowser>();
        string _sideApp = "";
        bool _sideReady;

        void InitSide()
        {
            if (_sideReady) return;
            _sideReady = true;
            _sidePanel.BackColor = Theme.PageColor(IsPrivate);
            _sideHost.Child = _sidePanel;
            _root.Children.Add(_sideHost);
        }

        public bool SidebarOpen => _sideApp.Length > 0;

        /// <summary>The shell reports where the side panel's page goes.</summary>
        void SetSideRect(Rect r)
        {
            InitSide();
            _sideHost.Margin = new Thickness(r.X, r.Y, 0, 0);
            _sideHost.Width = Math.Max(1, r.Width);
            _sideHost.Height = Math.Max(1, r.Height);
            _sideHost.Visibility = SidebarOpen && r.Width > 2 && r.Height > 2 ? Visibility.Visible : Visibility.Hidden;
        }

        public void ToggleSidebar()
        {
            if (SidebarOpen) { CloseSidebar(); return; }
            var apps = App.Settings.SidebarApps;
            var last = apps.FirstOrDefault(a => a.Url == _lastSideApp) ?? apps.FirstOrDefault();
            if (last != null) OpenSideApp(last.Url);
        }

        string _lastSideApp = "";

        public void OpenSideApp(string url)
        {
            InitSide();
            if (_sideApp == url) { CloseSidebar(); return; }
            _sideApp = _lastSideApp = url;
            if (!_sideViews.TryGetValue(url, out var b))
            {
                b = new FormsBrowser(url, IsPrivate ? App.PrivateContext : null)
                {
                    Dock = System.Windows.Forms.DockStyle.Fill,
                    LifeSpanHandler = new SideLifeSpanHandler(this),
                    KeyboardHandler = new ShortcutHandler(this, true),
                    DownloadHandler = App.Downloads,
                };
                b.BrowserSettings.BackgroundColor = Theme.IsDark || IsPrivate ? Cef.ColorSetARGB(255, 31, 31, 37) : Cef.ColorSetARGB(255, 255, 255, 255);
                if (url.StartsWith(AppInfo.Scheme + ":", StringComparison.OrdinalIgnoreCase)) WireNotes(b);
                _sideViews[url] = b;
                _sidePanel.Controls.Add(b);
            }
            foreach (var kv in _sideViews) kv.Value.Visible = kv.Key == url;
            SendSide();
        }

        public void CloseSidebar()
        {
            _sideApp = "";
            foreach (var v in _sideViews.Values) v.Visible = false;
            _sideHost.Visibility = Visibility.Hidden;
            SendSide();
        }

        public void SendSide()
        {
            var s = App.Settings;
            var cur = s.SidebarApps.FirstOrDefault(a => a.Url == _sideApp);
            Shell.Send(new
            {
                type = "side", open = SidebarOpen, app = _sideApp, title = cur == null ? "" : AppName(cur), width = s.SidebarWidth, show = s.SidebarButton,
                apps = s.SidebarApps.Select(a => new { url = a.Url, name = AppName(a), key = a.Keyword }).ToList(),
            });
        }

        static string AppName(SearchKeyword a) => a.Keyword == "notes" ? Loc.T("side.notes") : a.Name;

        void SideCommand(string cmd, JsonElement m)
        {
            var s = App.Settings;
            switch (cmd)
            {
                case "open": OpenSideApp(WebUi.Str(m, "url")); break;
                case "close": CloseSidebar(); break;
                case "toTab":
                    if (_sideViews.TryGetValue(_sideApp, out var v)) AddTab(v.Address ?? _sideApp, true, Active);
                    break;
                case "width":
                    s.SidebarWidth = Math.Max(280, Math.Min(900, WebUi.Int(m, "w", s.SidebarWidth)));
                    App.SaveSettings();
                    break;
                case "add":
                {
                    var r = Dialogs.Input(this, Loc.T("side.add"), new[] { Loc.T("side.name"), Loc.T("side.url") },
                                          new[] { Active?.IsWeb == true ? Active.DisplayTitle : "", Active?.IsWeb == true ? Active.DisplayUrl : "https://" });
                    if (r == null || r[1].Trim().Length < 8) break;
                    var url = UrlInput.Resolve(r[1].Trim(), s.Engine());
                    s.SidebarApps.Add(new SearchKeyword { Keyword = "app" + DateTime.UtcNow.Ticks % 100000, Name = r[0].Trim().Length > 0 ? r[0].Trim() : UrlInput.HostOf(url), Url = url });
                    App.SaveSettings();
                    App.ApplySettingsEverywhere();
                    OpenSideApp(url);
                    break;
                }
                case "remove":
                {
                    var url = WebUi.Str(m, "url");
                    s.SidebarApps.RemoveAll(a => a.Url == url);
                    if (_sideViews.TryGetValue(url, out var b)) { _sideViews.Remove(url); _sidePanel.Controls.Remove(b); b.Dispose(); }
                    if (_sideApp == url) _sideApp = "";
                    App.SaveSettings();
                    App.ApplySettingsEverywhere();
                    break;
                }
            }
        }

        void DisposeSide()
        {
            foreach (var b in _sideViews.Values) { try { b.Dispose(); } catch (Exception) { } }
            _sideViews.Clear();
        }

        // ------------------------------------------------------------------ notes (a page of the side panel)

        public static string NotesFile => AppPaths.DataFile("notes.json");

        void WireNotes(FormsBrowser b)
        {
            var ui = new WebUi(b);
            b.JavascriptMessageReceived += (s, e) =>
            {
                var text = e.Message as string;
                if (string.IsNullOrEmpty(text)) return;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    try
                    {
                        using (var doc = JsonDocument.Parse(text!))
                        {
                            var m = doc.RootElement;
                            var type = WebUi.Str(m, "type");
                            if (type == "ready")
                            {
                                ui.Reset();
                                string notes = "";
                                try { if (File.Exists(NotesFile)) notes = JsonSerializer.Deserialize<NotesData>(File.ReadAllText(NotesFile))?.Text ?? ""; } catch (Exception) { }
                                ui.OnReady(new { type = "init", strings = WebUi.Strings(), lang = Loc.Lang, dark = Theme.IsDark || IsPrivate, notes });
                            }
                            else if (type == "save")
                                File.WriteAllText(NotesFile, JsonSerializer.Serialize(new NotesData { Text = WebUi.Str(m, "text"), Saved = DateTime.UtcNow }));
                        }
                    }
                    catch (Exception) { }
                }));
            };
        }

        sealed class NotesData
        {
            public string Text { get; set; } = "";
            public DateTime Saved { get; set; }
        }
    }
}
