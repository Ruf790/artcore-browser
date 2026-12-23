using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Forms.Integration;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using ArtCore.Browser.Core;
using CefSharp;
using WpfBrowser = CefSharp.Wpf.ChromiumWebBrowser;

namespace ArtCore.Browser
{
    /// <summary>A browser window: the HTML frame (shell) drawn by Chromium, the page of the active tab over its #page area,
    /// drop-down panels in pop-ups.</summary>
    public sealed partial class MainWindow : Window
    {
        public bool IsPrivate { get; }
        public List<BrowserTab> Tabs { get; } = new List<BrowserTab>();
        public BrowserTab? Active { get; private set; }
        public PageController Pages { get; }

        readonly Grid _root = new Grid();
        public WpfBrowser ShellView { get; }
        readonly FrameRender _frame = new FrameRender();
        internal FrameRender Frame => _frame;
        public WebUi Shell { get; }
        readonly WindowsFormsHost _host = new WindowsFormsHost { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        readonly System.Windows.Forms.Panel _panel = new System.Windows.Forms.Panel { Dock = System.Windows.Forms.DockStyle.Fill };
        readonly Popup _status = new Popup { AllowsTransparency = true, Placement = PlacementMode.Relative, IsHitTestVisible = false, Focusable = false };
        readonly TextBlock _statusText = new TextBlock { FontSize = 12, Padding = new Thickness(8, 3, 8, 3) };
        readonly System.Windows.Forms.Label _pipLabel = new System.Windows.Forms.Label
        {
            Dock = System.Windows.Forms.DockStyle.Fill, Visible = false, Cursor = System.Windows.Forms.Cursors.Hand,
            TextAlign = System.Drawing.ContentAlignment.MiddleCenter, Font = new System.Drawing.Font("Segoe UI", 12f),
        };
        public Flyout Flyout { get; }
        public Flyout Suggest { get; }
        Rect _pageRect = new Rect(0, 120, 800, 600);
        bool _fullScreen, _closing, _cleared;
        WindowState _stateBeforeFull;

        public MainWindow(bool isPrivate)
        {
            IsPrivate = isPrivate;
            Pages = new PageController(this);
            Title = IsPrivate ? Loc.T("private.windowTitle") : AppInfo.Name;
            Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri(System.IO.Path.Combine(AppPaths.UiDir, "logo.png")));
            Width = 1280;
            Height = 820;
            MinWidth = 560;
            MinHeight = 400;
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 0, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0, 0, 0, 1),
                UseAeroCaptionButtons = false, CornerRadius = new CornerRadius(0),
            });
            Background = new SolidColorBrush(Theme.FrameColor(IsPrivate));

            ShellView = new WpfBrowser(AppInfo.UiUrl + "shell.html");
            ShellView.BrowserSettings.BackgroundColor = Theme.CefFrameColor(IsPrivate);
            if (!MemTest.Old) ShellView.RenderHandler = _frame;
            ShellView.KeyboardHandler = new ShortcutHandler(this, false);
            ShellView.MenuHandler = new NoMenuHandler();
            Shell = new WebUi(ShellView);
            ShellView.JavascriptMessageReceived += (s, e) => OnUiMessage(Shell, e);
            _root.Children.Add(ShellView);

            _panel.BackColor = Theme.PageColor(IsPrivate);
            _pipLabel.Click += (s, e) => Active?.ExitPip();
            _panel.SizeChanged += (s, e) => RoundPage();
            _panel.Controls.Add(_pipLabel);
            _host.Child = _panel;
            _host.FocusVisualStyle = null;      // 3.2: WPF's dashed focus frame showed as dark dots at the card's round corners
            _host.Visibility = Visibility.Hidden;
            _root.Children.Add(_host);

            var sb = new Border { CornerRadius = new CornerRadius(0, 6, 0, 0), Child = _statusText, BorderThickness = new Thickness(0, 1, 1, 0) };
            sb.SetResourceReference(Border.BackgroundProperty, "Status.Bg");
            sb.SetResourceReference(Border.BorderBrushProperty, "Status.Border");
            _statusText.SetResourceReference(TextBlock.ForegroundProperty, "Status.Fg");
            _status.Child = sb;
            _status.PlacementTarget = _root;

            Content = _root;
            Flyout = new Flyout(this, false);
            Suggest = new Flyout(this, true);

            SourceInitialized += (s, e) => Theme.ApplyWindow(this, IsPrivate);
            StateChanged += (s, e) => OnStateChanged();
            Deactivated += (s, e) => { Suggest.Hide(); };
            LocationChanged += (s, e) => { Flyout.Hide(); Suggest.Hide(); _status.IsOpen = false; };
            SizeChanged += (s, e) => { Flyout.Hide(); Suggest.Hide(); };
            Deactivated += (s, e) => MemoryCare.Away(true);
            Activated += (s, e) => { MemoryCare.Away(false); App.LastActive = this; SyncService.Look(); };
            StartSleepTimer();
            StartThumbTimer();
            Closing += OnClosing;
            App.Bookmarks.Changed += OnBookmarksChanged;
            Loc.Changed += OnLanguage;
        }

        // ------------------------------------------------------------------ layout

        void OnStateChanged()
        {
            if (_fullScreen) { _root.Margin = new Thickness(0); return; }
            if (WindowState == WindowState.Maximized)
            {
                var b = SystemParameters.WindowResizeBorderThickness;
                _root.Margin = new Thickness(b.Left + 2, b.Top + 2, b.Right + 2, b.Bottom + 2);
            }
            else _root.Margin = new Thickness(0);
            Shell.Send(new { type = "maximized", on = WindowState == WindowState.Maximized });
        }

        /// <summary>The shell reports where #page is: the page window goes exactly there.</summary>
        void SetPageRect(Rect r)
        {
            _pageRect = r;
            _host.Margin = new Thickness(r.X, r.Y, 0, 0);
            _host.Width = Math.Max(1, r.Width);
            _host.Height = Math.Max(1, r.Height);
            _host.Visibility = r.Width > 2 && r.Height > 2 ? Visibility.Visible : Visibility.Hidden;
            if (_frame.Cover(_host.Visibility == Visibility.Visible ? r : Rect.Empty, VisualTreeHelper.GetDpi(ShellView).DpiScaleX))
                try { if (ShellView.IsBrowserInitialized) ShellView.GetBrowserHost()?.Invalidate(PaintElementType.View); } catch (Exception) { }
            RoundPage();
        }

        /// <summary>The page is a card with rounded corners (Edge): its native window gets a rounded region.
        /// Child windows (the tabs' Chromium views) are clipped by it too.</summary>
        void RoundPage()
        {
            try
            {
                int w = _panel.Width, h = _panel.Height;
                if (w < 4 || h < 4) return;
                var old = _panel.Region;
                if (_fullScreen) { _panel.Region = null; old?.Dispose(); if (_host.Handle != IntPtr.Zero) SetWindowRgn(_host.Handle, IntPtr.Zero, true); return; }
                double dpi = _panel.DeviceDpi > 0 ? _panel.DeviceDpi / 96.0 : 1.0;
                int d = Math.Max(2, (int)Math.Round(Theme.PageCorner * 2 * dpi));
                var rgn = CreateRoundRectRgn(0, 0, w + 1, h + 1, d, d);
                _panel.Region = System.Drawing.Region.FromHrgn(rgn);
                DeleteObject(rgn);
                old?.Dispose();
                // the host window under the panel is white: it gets the same corners, or they show as white dots
                if (_host.Handle != IntPtr.Zero) SetWindowRgn(_host.Handle, CreateRoundRectRgn(0, 0, w + 1, h + 1, d, d), true);
            }
            catch (Exception) { /* a square page is fine too */ }
        }

        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr hwnd, IntPtr rgn, bool redraw);   // the window owns the region afterwards

        public void AttachView(BrowserTab t)
        {
            if (t.View == null) return;
            _panel.Controls.Add(t.View);
            t.View.Visible = t == Active;
        }

        /// <summary>A tab went into picture in picture or came back: the page area says where the video is.</summary>
        public void OnPipChanged(BrowserTab t)
        {
            UpdatePipPlaceholder();
            OnTabChanged(t);
        }

        void UpdatePipPlaceholder()
        {
            bool on = Active?.InPip == true;
            _pipLabel.Text = Loc.T("media.pipPlaceholder");
            _pipLabel.BackColor = Theme.PageColor(IsPrivate);
            _pipLabel.ForeColor = Theme.IsDark || IsPrivate ? System.Drawing.Color.FromArgb(200, 200, 210) : System.Drawing.Color.FromArgb(90, 90, 100);
            _pipLabel.Visible = on;
            if (on) _pipLabel.BringToFront();
        }

        public void ShowStatus(BrowserTab t, string text)
        {
            if (t != Active || string.IsNullOrEmpty(text)) { _status.IsOpen = false; return; }
            _statusText.Text = text.Length > 120 ? text.Substring(0, 117) + "…" : text;
            _statusText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            _status.HorizontalOffset = _pageRect.X;
            _status.VerticalOffset = _pageRect.Bottom - _statusText.DesiredSize.Height - 2;
            _status.IsOpen = true;
        }

        // ------------------------------------------------------------------ tabs

        public BrowserTab AddTab(string? url, bool activate = true, BrowserTab? after = null, bool pinned = false, string title = "")
        {
            var t = new BrowserTab(this, url ?? AppInfo.NewTabUrl, title) { Pinned = pinned };
            int index;
            int pinnedCount = Tabs.Count(x => x.Pinned);
            if (pinned) index = pinnedCount;
            else if (after != null && Tabs.Contains(after))
            {
                index = Tabs.IndexOf(after) + 1;
                while (index < Tabs.Count && Tabs[index].Opener == after) index++;
                t.Opener = after;
                // a tab opened from a grouped tab goes into the group (not past its end)
                if (after.Group != null)
                {
                    index = Math.Min(index, Tabs.FindLastIndex(x => x.Group == after.Group) + 1);
                    t.Group = after.Group;
                }
            }
            else index = Tabs.Count;
            Tabs.Insert(Math.Max(pinned ? 0 : pinnedCount, Math.Min(index, Tabs.Count)), t);
            if (pinned) t.Group = null;
            if (activate) Activate(t);
            else SendTabs();
            App.SessionChanged();
            return t;
        }

        public void Activate(BrowserTab t)
        {
            if (!Tabs.Contains(t)) return;
            if (t != Active && AutofillOpen) HideAutofill();
            if (Active != null && Active != t && Active.View != null && !Active.InPip && !(InSplit(Active) && InSplit(t))) Active.View.Visible = false;
            if (Active != null) Active.LastActive = DateTime.UtcNow;
            Active = t;
            t.LastActive = DateTime.UtcNow;
            if (t.Group != null && t.Group.Collapsed) t.Group.Collapsed = false;
            t.EnsureCreated();
            t.View!.Visible = true;
            t.View.BringToFront();
            UpdatePipPlaceholder();
            LayoutSplit();
            _status.IsOpen = false;
            Suggest.Hide();
            SendTabs();
            SendNav();
            Pages.OnActivated(t);
            if (t.IsNewTab) FocusAddress("");
            else FocusPage();
            App.SessionChanged();
        }

        public void FocusPage()
        {
            var v = Active?.View;
            if (v == null) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (Active?.View != v) return;
                _host.Focus();
                v.Focus();
            }), DispatcherPriority.Input);
        }

        public void FocusAddress(string text)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                ShellView.Focus();
                Keyboard.Focus(ShellView);
                Shell.Send(new { type = "focusAddress", text });
            }), DispatcherPriority.Input);
        }

        /// <summary>A page closed before Chromium finished creating its window must stay parented until it has one:
        /// destroying the parent mid-creation makes Chromium stop the whole browser (hwnd_util CHECK).</summary>
        void RetireView(BrowserTab t)
        {
            var v = t.View;
            if (v == null || v.IsDisposed || v.IsBrowserInitialized) { if (v != null) _panel.Controls.Remove(v); t.Dispose(); return; }
            t.Detach();
            v.Visible = false;
            bool done = false;
            void Finish()
            {
                if (done) return;
                done = true;
                try { _panel.Controls.Remove(v); v.Dispose(); } catch (Exception) { }
            }
            v.IsBrowserInitializedChanged += (o, e) => Dispatcher.BeginInvoke(new Action(Finish));
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            timer.Tick += (o, e) => { timer.Stop(); Finish(); };
            timer.Start();
        }

        public void CloseTab(BrowserTab t)
        {
            int i = Tabs.IndexOf(t);
            if (i < 0) return;
            if (InSplit(t)) EndSplit();
            if (!IsPrivate && !t.IsNewTab && !t.IsSettings && t.DisplayUrl.Length > 0)
                App.RememberClosed(new SessionTab { Url = t.DisplayUrl, Title = t.DisplayTitle, Pinned = t.Pinned }, t.Favicon);
            RetireView(t);
            foreach (var x in Tabs) if (x.Opener == t) x.Opener = null;
            Tabs.RemoveAt(i);
            if (t.Group != null) Groups.RemoveAll(g => g == t.Group && !Tabs.Any(x => x.Group == g));
            if (Tabs.Count == 0)
            {
                Active = null;
                _closing = true;
                Close();
                return;
            }
            if (Active == t)
            {
                Active = null;
                Activate(t.Opener != null && Tabs.Contains(t.Opener) ? t.Opener : Tabs[Math.Min(i, Tabs.Count - 1)]);
            }
            else SendTabs();
            App.SessionChanged();
        }

        public void MoveTab(BrowserTab t, int to)
        {
            int from = Tabs.IndexOf(t);
            if (from < 0) return;
            to = Math.Max(0, Math.Min(Tabs.Count - 1, to));
            Tabs.RemoveAt(from);
            Tabs.Insert(to, t);
            FixGroupAfterMove(t);
            App.SessionChanged();
        }

        public void SetPinned(BrowserTab t, bool pinned)
        {
            t.Pinned = pinned;
            if (pinned && t.Group != null) { t.Group = null; Groups.RemoveAll(g => !Tabs.Any(x => x.Group == g)); }
            Tabs.Remove(t);
            int pinnedCount = Tabs.Count(x => x.Pinned);
            Tabs.Insert(pinned ? pinnedCount : Math.Min(Tabs.Count, pinnedCount), t);
            SendTabs();
            App.SessionChanged();
        }

        public void ReopenClosed(int index = -1)
        {
            var c = App.TakeClosed(index);
            if (c != null) AddTab(c.Url, true, null, c.Pinned, c.Title);
        }

        public void CycleTab(int d)
        {
            if (Active == null || Tabs.Count < 2) return;
            Activate(Tabs[(Tabs.IndexOf(Active) + d + Tabs.Count) % Tabs.Count]);
        }

        public void OpenSettings(string section = "")
        {
            var t = Tabs.FirstOrDefault(x => x.IsSettings);
            if (t == null) t = AddTab(AppInfo.SettingsUrl + section, true, Active);
            else
            {
                Activate(t);
                if (section.Length > 0) Pages.ShowSection(t, section);
            }
        }

        /// <summary>A link the page opens in a new tab (middle click, target=_blank, window.open).</summary>
        public void OpenFromPage(BrowserTab from, string url, bool background)
        {
            if (DownloadFiles.IsMagnet(url) && HandleMagnet(url)) return;
            AddTab(url, !background, from);
        }

        // ------------------------------------------------------------------ state to the shell

        object TabInfo(BrowserTab t) => new
        {
            id = t.Id, title = t.DisplayTitle, url = t.DisplayUrl, favicon = t.DisplayFavicon, loading = t.Loading && !t.IsInternal,
            pinned = t.Pinned, active = t == Active, audible = t.Audible && !t.Muted, muted = t.Muted, group = t.Group?.Id ?? "", pip = t.InPip,
            asleep = t.Asleep, split = t == _splitL ? "L" : t == _splitR ? "R" : "",
        };

        public void SendTabs() => Shell.Send(new { type = "tabs", tabs = Tabs.Select(TabInfo).ToList(), groups = Groups.Select(GroupInfo).ToList() });

        public void SendNav()
        {
            var t = Active;
            if (t == null) return;
            var s = App.Settings;
            bool adOn = s.AdBlock && !s.IsAdBlockAllowed(t.Host);
            bool translated = PageTranslate.IsTranslated(t.DisplayUrl);
            Shell.Send(new
            {
                type = "nav",
                nav = new
                {
                    url = t.DisplayUrl, display = UrlInput.Display(t.IsNewTab ? "" : t.DisplayUrl),
                    @internal = t.IsInternal, newTab = t.IsNewTab, secure = t.IsSecure, canBack = t.CanBack, canFwd = t.CanForward,
                    loading = t.Loading, blocked = t.Blocked, adOn, starred = (!t.IsInternal || t.IsReader) && App.Bookmarks.IsBookmarked(t.DisplayUrl),
                    zoom = t.Zoom, engine = s.Engine().Name, dlActive = App.Downloads.HasActive,
                    reader = t.Readerable && t.IsPage, readerOn = t.IsReader,
                    media = s.MediaButton && t.IsWeb && (MediaSites.IsVideoPage(t.DisplayUrl) || t.HasVideo),
                    translate = translated || (s.OfferTranslate && t.IsWeb && PageTranslate.ShouldOffer(t.PageLang, t.PageScript, s.TranslateTarget())),
                    translated,
                },
            });
            var title = t.IsNewTab ? "" : t.DisplayTitle;
            var app = IsPrivate ? Loc.T("private.windowTitle") : AppInfo.Name;
            Title = title.Length > 0 ? title + " — " + app : app;
        }

        public void SendState()
        {
            var s = App.Settings;
            Shell.Send(new { type = "state", state = ShellState() });
        }

        static object? ProfileBadge()
        {
            try
            {
                // 3.0: the profile picture is always in the title bar, as in Edge (a letter on the profile's colour)
                var list = Profiles.Load(AppPaths.MainDataDir, Loc.T("prof.main"));
                var me = list.Profiles.FirstOrDefault(p => p.Folder == AppPaths.Profile);
                return me == null ? new { name = Loc.T("prof.main"), color = "", multi = list.Profiles.Count > 1 }
                                  : new { name = me.Name, color = GroupColors.Hex(me.Color), multi = list.Profiles.Count > 1 };
            }
            catch (Exception) { return null; }
        }

        object ShellState()
        {
            var s = App.Settings;
            return new
            {
                vertical = s.VerticalTabs, collapsed = s.VerticalTabsCollapsed, paneWidth = s.VerticalTabsWidth, favBar = s.FavoritesBar,
                home = s.ShowHomeButton, favBtn = s.ShowFavoritesButton, histBtn = s.ShowHistoryButton, dlBtn = s.ShowDownloadsButton, priv = IsPrivate,
                profile = ProfileBadge(), sideBtn = s.SidebarButton, update = App.Ready?.Version ?? "", media = MediaTabs().Count > 0, onTop = Topmost,
                ext = ExtensionManager.Loaded && s.Extensions.Any(x => x.Enabled),
                eff = EfficiencyActive,
                ws = CurrentWorkspace is Workspace cw ? new { name = cw.Name, color = cw.Color } : null,
                wsAny = s.Workspaces.Count > 0,
                toolbar = Toolbar.Layout(s).Select(x => new { x.id, x.mode }).ToList(),
            };
        }

        public void SendFavBar()
        {
            var items = App.Bookmarks.Bar.Children!.Select(n => new
            {
                id = n.Id, title = n.Title, url = n.Url ?? "", folder = n.IsFolder,
                favicon = n.IsFolder ? "" : App.History.FaviconForHost(UrlInput.HostOf(n.Url!)),
            }).ToList();
            Shell.Send(new { type = "favbar", items, other = App.Bookmarks.Other.Children!.Count > 0 });
        }

        public void OnTabChanged(BrowserTab t)
        {
            if (!Tabs.Contains(t)) return;
            SendTabs();
            if (t == Active) SendNav();
            App.SessionChanged();
        }

        void OnBookmarksChanged()
        {
            SendFavBar();
            SendNav();
            Flyout.RefreshFavorites();
        }

        void OnLanguage()
        {
            Shell.Send(new { type = "init", strings = WebUi.Strings(), lang = Loc.Lang, accent = Theme.Accent, dark = Theme.IsDark || IsPrivate, state = ShellState() });
            SendTabs();
            SendNav();
            SendFavBar();
            Pages.BroadcastInit();
        }

        public void ApplySettings()
        {
            SendState();
            SendNav();
            Pages.BroadcastInit();
            Theme.ApplyWindow(this, IsPrivate);
            Background = new SolidColorBrush(Theme.FrameColor(IsPrivate));
            _panel.BackColor = Theme.PageColor(IsPrivate);
            Shell.Send(new { type = "init", accent = Theme.Accent, dark = Theme.IsDark || IsPrivate });
            Flyout.Reinit();
            Suggest.Reinit();
        }

        // ------------------------------------------------------------------ full screen

        public void SetFullScreen(BrowserTab? t, bool on)
        {
            if (t != null && t != Active) return;
            if (on == _fullScreen) return;
            _fullScreen = on;
            var chrome = WindowChrome.GetWindowChrome(this);
            if (on)
            {
                _stateBeforeFull = WindowState;
                chrome.ResizeBorderThickness = new Thickness(0);
                ResizeMode = ResizeMode.NoResize;
                if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
                WindowState = WindowState.Maximized;
                _root.Margin = new Thickness(0);
            }
            else
            {
                chrome.ResizeBorderThickness = new Thickness(6);
                ResizeMode = ResizeMode.CanResize;
                WindowState = _stateBeforeFull == WindowState.Maximized ? WindowState.Maximized : WindowState.Normal;
                OnStateChanged();
            }
            Shell.Send(new { type = "fullscreen", on });
        }

        public bool IsFullScreen => _fullScreen;

        // ------------------------------------------------------------------ magnets → ArtCore Client

        string _lastMagnet = "";
        DateTime _lastMagnetTime;

        /// <summary>A magnet link goes to ArtCore Client when it is installed and the setting is on (false: not handled).</summary>
        public bool HandleMagnet(string uri)
        {
            if (!App.Settings.MagnetsToClient) return false;
            if (uri == _lastMagnet && (DateTime.UtcNow - _lastMagnetTime).TotalSeconds < 3) return true;
            var exe = ArtCoreApps.FindClient(App.Settings.ClientPath);
            if (exe.Length == 0) return false;
            _lastMagnet = uri;
            _lastMagnetTime = DateTime.UtcNow;
            try
            {
                ArtCoreApps.SendToClient(exe, uri);
                Toast(Loc.T("client.magnetSent"), "fa-magnet");
            }
            catch (Exception ex) { Toast(Loc.T("client.failed", ex.Message), "fa-triangle-exclamation"); }
            return true;
        }

        public void SendLinkToClient(string link)
        {
            if (DownloadFiles.IsMagnet(link))
            {
                if (!HandleMagnet(link)) Toast(Loc.T("client.notFound"), "fa-magnet", Loc.T("client.get"), () => AddTab(ArtCoreApps.ClientReleases));
            }
            else Active?.View?.GetBrowserHost()?.StartDownload(link);
        }

        // ------------------------------------------------------------------ info strip: toasts, password saving

        string _infoId = "";
        Action<string>? _infoAnswer;
        readonly DispatcherTimer _infoTimer = new DispatcherTimer();

        /// <summary>A short message in the strip under the toolbar (optionally with a button).</summary>
        /// <summary>3.1: a video on the page is in a format this Chromium has no codec for (H.264/AAC): offer ArtCore Player.</summary>
        public void OnNoCodec(BrowserTab t, string src)
        {
            if (t != Active || IsPrivate) return;
            Toast(Loc.T("codec.msg"), "fa-film", Loc.T("codec.play"), () => PlayNoCodec(t, src), 15);
        }

        DateTime _noCodecPlayed;
        /// <summary>The last address the button asked for (self-test).</summary>
        public string NoCodecAsked { get; private set; } = "";

        /// <summary>3.2: the button drawn in place of the video. The page's script reports it, so a page could pretend: only the tab in
        /// front, only a page where such a video was found, and not more often than every three seconds.</summary>
        public void PlayNoCodec(BrowserTab t, string src)
        {
            if (t != Active || !t.NoCodecShown || (DateTime.UtcNow - _noCodecPlayed).TotalSeconds < 3) return;
            _noCodecPlayed = DateTime.UtcNow;
            NoCodecAsked = src;
            var url = src.StartsWith("http", StringComparison.OrdinalIgnoreCase) && MediaSites.IsMediaFile(src) ? src : t.Url;
            // a film on this computer opened in the browser: the player takes the file itself
            if (t.Url.StartsWith("file:", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(src, UriKind.Absolute, out var u) && u.IsFile && System.IO.File.Exists(u.LocalPath)) url = u.LocalPath;
            _ = MediaTools.Play(this, t, url);
        }

        public void Toast(string text, string icon = "fa-circle-info", string? button = null, Action? onButton = null, int seconds = 5)
        {
            ShowInfo("toast", text, icon, button, null, a => { if (a == "yes") onButton?.Invoke(); });
            _infoTimer.Stop();
            _infoTimer.Interval = TimeSpan.FromSeconds(seconds);
            _infoTimer.Tick -= InfoTimeout;
            _infoTimer.Tick += InfoTimeout;
            _infoTimer.Start();
        }

        void InfoTimeout(object? sender, EventArgs e)
        {
            _infoTimer.Stop();
            if (_infoId == "toast") HideInfo();
        }

        public void ShowInfo(string id, string text, string icon, string? yes, string? no, Action<string> answer)
        {
            _infoId = id;
            _infoAnswer = answer;
            Shell.Send(new { type = "info", id, text, icon, yes = yes ?? "", no = no ?? "" });
        }

        public void HideInfo()
        {
            _infoId = "";
            _infoAnswer = null;
            Shell.Send(new { type = "info", id = "", text = "" });
        }

        void OnInfoAnswer(string id, string answer)
        {
            if (id != _infoId) return;
            var a = _infoAnswer;
            HideInfo();
            a?.Invoke(answer);
        }

        public void AskSavePassword(BrowserTab t, string origin, string user)
        {
            var site = origin.Replace("https://", "").Replace("http://", "");
            // the same account with another password: offer to update it (like Edge)
            bool update = App.Passwords.Data.Logins.Any(l => l.Origin == origin && l.User == user);
            if (update)
            {
                ShowInfo("pw", Loc.T("pw.askUpdate", site, user), "fa-key", Loc.T("pw.update"), Loc.T("btn.no"), a => t.AnswerPassword(a == "yes" ? "yes" : "skip"));
                return;
            }
            ShowInfo("pw", Loc.T(user.Length > 0 ? "pw.ask" : "pw.askNoUser", site, user), "fa-key", Loc.T("pw.save"), Loc.T("pw.never"),
                     a => t.AnswerPassword(a));
        }

        // ------------------------------------------------------------------ find on page

        string _findText = "";
        bool _findOpen;

        public void OpenFind()
        {
            _findOpen = true;
            ShellView.Focus();
            Shell.Send(new { type = "find", visible = true, focus = true });
        }

        public void Find(string text, bool forward, bool next)
        {
            var v = Active?.View;
            if (v == null) return;
            if (text.Length == 0) { v.StopFinding(true); _findText = ""; Shell.Send(new { type = "find", visible = true, count = 0, index = 0 }); return; }
            v.Find(text, forward, false, next && text == _findText);
            _findText = text;
        }

        public void CloseFind()
        {
            _findOpen = false;
            Active?.View?.StopFinding(true);
            _findText = "";
            Shell.Send(new { type = "find", visible = false });
            FocusPage();
        }

        public void OnFindResult(BrowserTab t, int count, int index)
        {
            if (t != Active || !_findOpen) return;
            Shell.Send(new { type = "find", visible = true, count, index });
        }

        // ------------------------------------------------------------------ closing

        void OnClosing(object? sender, CancelEventArgs e)
        {
            if (!_closing && !App.ShuttingDown && App.Settings.ConfirmCloseTabs && Tabs.Count > 1 && !App.SelfTestMode)
            {
                var r = Dialogs.Confirm(this, Loc.T("close.title"), Loc.T("close.text", Tabs.Count), Loc.T("close.yes"), Loc.T("btn.cancel"),
                                        Loc.T("close.dontAsk"));
                if (r == null || r.Button != "yes") { e.Cancel = true; return; }
                if (r.Check) { App.Settings.ConfirmCloseTabs = false; App.SaveSettings(); }
            }
            _closing = true;
            if (WorkspaceId.Length > 0) { SaveWorkspace(); App.SaveSettings(); }
            _sleepTimer?.Stop();
            DisposeSide();
            Flyout.Close();
            Suggest.Close();
            _status.IsOpen = false;
            App.OnWindowClosing(this);
            foreach (var t in Tabs) t.Dispose();
            App.Bookmarks.Changed -= OnBookmarksChanged;
            Loc.Changed -= OnLanguage;
            Pages.Detach();
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            try { ShellView.Dispose(); } catch (Exception) { }
            App.OnWindowClosed(this);
        }

        public SessionWindow Snapshot() => new SessionWindow
        {
            Tabs = Tabs.Select(t => t.ToSession()).ToList(),
            Groups = GroupsSnapshot(),
            Active = Active != null ? Tabs.IndexOf(Active) : 0,
            Workspace = WorkspaceId,
        };

        // ------------------------------------------------------------------ moving the window from the HTML title bar

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        public void BeginDrag()
        {
            if (Mouse.LeftButton != MouseButtonState.Pressed && (System.Windows.Forms.Control.MouseButtons & System.Windows.Forms.MouseButtons.Left) == 0) return;
            Mouse.Capture(null);
            ReleaseCapture();
            SendMessage(new WindowInteropHelper(this).Handle, 0xA1 /* WM_NCLBUTTONDOWN */, (IntPtr)2 /* HTCAPTION */, IntPtr.Zero);
        }
    }

    /// <summary>No right-click menu in the browser's own frame (inputs still have the page's own menu).</summary>
    sealed class NoMenuHandler : IContextMenuHandler
    {
        public void OnBeforeContextMenu(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame, IContextMenuParams parameters, IMenuModel model)
        {
            if (!parameters.IsEditable) model.Clear();
        }
        public bool OnContextMenuCommand(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame, IContextMenuParams parameters,
                                         CefMenuCommand commandId, CefEventFlags eventFlags) => false;
        public void OnContextMenuDismissed(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame) { }
        public bool RunContextMenu(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame, IContextMenuParams parameters,
                                   IMenuModel model, IRunContextMenuCallback callback) => false;
    }
}
