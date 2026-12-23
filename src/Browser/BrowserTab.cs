using System;
using System.Text.Json;
using System.Threading;
using System.Windows.Threading;
using ArtCore.Browser.Core;
using CefSharp;
using FormsBrowser = CefSharp.WinForms.ChromiumWebBrowser;

namespace ArtCore.Browser
{
    /// <summary>One tab: a Chromium window (made when the tab is first shown, like Edge's restored tabs).</summary>
    public sealed class BrowserTab
    {
        static int _ids;
        public int Id { get; } = Interlocked.Increment(ref _ids);
        public MainWindow Window { get; private set; }
        internal void MoveToWindow(MainWindow w) => Window = w;
        public FormsBrowser? View { get; private set; }
        public WebUi? PageUi { get; private set; }     // our own pages (new tab, settings) in this tab
        public string Url { get; private set; }
        public string Title { get; private set; }
        public string Favicon { get; private set; } = "";
        public bool Loading { get; private set; }
        public bool Pinned { get; set; }
        public bool Muted { get; private set; }
        public bool Audible { get; private set; }
        /// <summary>The page has a paused video or song (the "Now playing" panel shows it).</summary>
        public bool MediaPaused { get; private set; }
        public DateTime LastPlayed { get; set; }
        public bool CanBack { get; private set; }
        public bool CanForward { get; private set; }
        public int Zoom { get; private set; } = 100;
        public BrowserTab? Opener { get; set; }
        /// <summary>The failed address while the error page is shown (the address bar keeps it).</summary>
        public string ErrorUrl { get; private set; } = "";
        public string PendingUrl { get; private set; }
        public string PendingOrUrl() => DisplayUrl.Length > 0 ? DisplayUrl : PendingUrl;
        public TabGroup? Group { get; set; }

        // what the page script reported (main frame): language, an article to read, a video
        public string PageLang { get; private set; } = "";
        public string PageScript { get; private set; } = "";
        /// <summary>3.1: the "can't play this video" offer was shown for this page.</summary>
        public bool NoCodecShown { get; set; }
        public bool Readerable { get; private set; }
        public bool HasVideo { get; private set; }
        /// <summary>The article for the reading view (JSON from Readability), kept while the tab shows it.</summary>
        public string ReaderArticle { get; set; } = "";
        public bool AwaitingCapture { get; set; }
        /// <summary>HTTPS-only mode opened this host as https:// instead of http:// (an error then offers http).</summary>
        public string HttpsTried { get; set; } = "";
        /// <summary>The page's own zoom was set from the site's saved zoom (so it isn't saved back as the user's choice).</summary>
        public bool ZoomFromSite { get; set; }

        int _blocked, _popups;
        volatile string _pageUrl;
        bool _blockedDirty;
        string _pwUser = "", _pwPass = "", _pwUrl = "";

        public BrowserTab(MainWindow w, string url, string title = "")
        {
            Window = w;
            PendingUrl = string.IsNullOrEmpty(url) ? AppInfo.NewTabUrl : UrlInput.Canonical(url);
            Url = PendingUrl;
            _pageUrl = PendingUrl;
            Title = title;
        }

        public bool IsCreated => View != null;
        /// <summary>A sleeping tab: its page was closed to free memory; it loads again when the tab is opened.</summary>
        public bool Asleep { get; private set; }
        public DateTime LastActive { get; set; } = DateTime.UtcNow;
        /// <summary>A small JPEG of the page (data: URL) for the hover preview on the tab.</summary>
        public string Thumb { get; set; } = "";
        /// <summary>The page the preview shows and when it was taken.</summary>
        public string ThumbUrl { get; set; } = "";
        public DateTime ThumbAt { get; set; }
        bool _restoreState;
        public bool IsNewTab => UrlInput.IsNewTab(Url);
        public bool IsSettings => UrlInput.IsSettings(Url);
        public bool IsInternal => UrlInput.IsInternal(Url) && ErrorUrl.Length == 0;
        public bool IsReader => UrlInput.IsReader(Url) && ErrorUrl.Length == 0;
        public bool IsSource => UrlInput.IsSource(Url) && ErrorUrl.Length == 0;
        /// <summary>The page's source for the source view (kept while the tab shows it).</summary>
        public string SourceText { get; set; } = "";
        public bool IsWeb => !IsInternal && DisplayUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase);
        /// <summary>A web page or a local HTML file (the reading view and screenshots work for both).</summary>
        public bool IsPage => IsWeb || (!IsInternal && DisplayUrl.StartsWith("file:", StringComparison.OrdinalIgnoreCase));
        public string Host => UrlInput.HostOf(DisplayUrl);
        public string DisplayUrl => ErrorUrl.Length > 0 ? ErrorUrl : IsReader ? UrlInput.ReaderSource(Url)
                                    : IsSource ? "view-source:" + UrlInput.SourcePage(Url) : Url;
        public bool IsSecure => DisplayUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && ErrorUrl.Length == 0;
        public int Blocked => _blocked;
        public int Popups => _popups;
        public string PageUrl => _pageUrl;

        public string DisplayTitle
        {
            get
            {
                if (IsSettings) return Loc.T("settings.title");
                if (IsNewTab) return Loc.T("tab.new");
                if (ErrorUrl.Length > 0) return UrlInput.TitleFallback(ErrorUrl);
                if (!string.IsNullOrWhiteSpace(Title)) return Title;
                return UrlInput.TitleFallback(Url);
            }
        }

        public string DisplayFavicon => UrlInput.IsInternal(Url) && ErrorUrl.Length == 0 ? AppInfo.UiUrl + "logo.png" : Favicon;

        /// <summary>Runs on the WPF thread (Chromium's events come on its own threads).</summary>
        public void Ui(Action a)
        {
            if (Window.Dispatcher.CheckAccess()) a();
            else Window.Dispatcher.BeginInvoke(a);
        }

        // ------------------------------------------------------------------ creation

        public void EnsureCreated()
        {
            if (View != null) return;
            if (Asleep) { Asleep = false; _restoreState = Zoom != 100 || Muted; }
            var b = new PageView(PendingUrl, Window.IsPrivate ? App.PrivateContext : null)
            {
                Dock = System.Windows.Forms.DockStyle.Fill,
                Visible = false,
                RequestHandler = new PageRequestHandler(this),
                LifeSpanHandler = new PageLifeSpanHandler(this),
                DisplayHandler = new PageDisplayHandler(this),
                KeyboardHandler = new ShortcutHandler(Window, true),
                FindHandler = new PageFindHandler(this),
                MenuHandler = new PageMenuHandler(this),
                PermissionHandler = new PagePermissionHandler(this),
                DownloadHandler = App.Downloads,
            };
            b.BrowserSettings.BackgroundColor = Theme.IsDark || Window.IsPrivate ? Cef.ColorSetARGB(255, 31, 31, 37) : Cef.ColorSetARGB(255, 255, 255, 255);
            b.AddressChanged += (s, e) => Ui(() => OnAddress(e.Address));
            b.TitleChanged += (s, e) => Ui(() => OnTitle(e.Title));
            b.LoadingStateChanged += (s, e) => Ui(() => OnLoading(e.IsLoading, e.CanGoBack, e.CanGoForward));
            b.FrameLoadStart += OnFrameLoadStart;
            b.FrameLoadEnd += OnFrameLoadEnd;
            b.LoadError += OnLoadError;
            b.StatusMessage += (s, e) => Ui(() => Window.ShowStatus(this, e.Value));
            b.JavascriptMessageReceived += OnMessage;
            if (App.SelfTestMode)
                b.ConsoleMessage += (s, e) => Program.Trace("console tab" + Id + " " + e.Level + " " + e.Source + ":" + e.Line + " " + e.Message);
            View = b;
            PageUi = new WebUi(b);
            Window.AttachView(this);
        }

        /// <summary>Puts the tab to sleep: the page (and its Chromium process memory) goes away, address, title and icon stay.</summary>
        public bool Sleep()
        {
            if (View == null || InPip || Audible || this == Window.Active) return false;
            PendingUrl = IsReader || IsSource ? Url : DisplayUrl;     // the article / the source text stay in memory
            ErrorUrl = "";
            var v = View;
            View = null;
            PageUi = null;
            Loading = false;
            Window.DetachView(v);
            try { v.Dispose(); } catch (Exception) { }
            Asleep = true;
            Window.OnTabChanged(this);
            return true;
        }

        /// <summary>Lets go of the page without disposing it (the window disposes it once Chromium is ready).</summary>
        public void Detach()
        {
            ClosePip();
            View = null;
        }

        public void Dispose()
        {
            ClosePip();
            var v = View;
            View = null;
            if (v == null) return;
            try { v.Dispose(); } catch (Exception) { }
        }

        // ------------------------------------------------------------------ navigation

        public void Navigate(string url)
        {
            url = UrlInput.Canonical(url);
            ErrorUrl = "";
            if (View == null)
            {
                PendingUrl = url;
                Url = url;
                _pageUrl = url;
                return;
            }
            if (DownloadFiles.IsMagnet(url) && Window.HandleMagnet(url)) return;
            View.Load(url);
        }

        public void GoBack() { if (View?.CanGoBack == true) View.Back(); }
        public void GoForward() { if (View?.CanGoForward == true) View.Forward(); }
        public void Reload(bool hard = false)
        {
            if (ErrorUrl.Length > 0) { Navigate(ErrorUrl); return; }
            View?.Reload(hard);
        }
        public void Stop() { View?.Stop(); }

        public void ToggleMute()
        {
            var host = View?.GetBrowserHost();
            if (host == null) return;
            Muted = !Muted;
            host.SetAudioMuted(Muted);
            Window.OnTabChanged(this);
        }

        public void SetZoom(int percent)
        {
            Zoom = Math.Max(25, Math.Min(500, percent));
            View?.SetZoomLevel(Math.Log(Zoom / 100.0) / Math.Log(1.2));
            Window.OnTabChanged(this);
        }

        /// <summary>Chromium starts loading a page in the main frame (IO thread).</summary>
        public void OnMainNavigation(string url, bool redirect)
        {
            _pageUrl = url;
            if (!redirect)
            {
                Interlocked.Exchange(ref _blocked, 0);
                Interlocked.Exchange(ref _popups, 0);
            }
        }

        public void CountBlocked()
        {
            Interlocked.Increment(ref _blocked);
            if (!Window.IsPrivate) App.AdStats.Count(Host);
            if (_blockedDirty) return;
            _blockedDirty = true;
            // at most a few updates a second for pages with hundreds of ads
            Ui(() => Window.Dispatcher.BeginInvoke(new Action(() =>
            {
                _blockedDirty = false;
                Window.OnTabChanged(this);
            }), DispatcherPriority.Background));
        }

        public void CountPopup()
        {
            Interlocked.Increment(ref _popups);
            Ui(() => Window.OnTabChanged(this));
        }

        void OnAddress(string address)
        {
            if (address.StartsWith("artcore://error", StringComparison.OrdinalIgnoreCase)) return;
            if (ErrorUrl.Length > 0 && address != ErrorUrl) ErrorUrl = "";
            Url = address;
            _pageUrl = address;
            if (!UrlInput.IsInternal(address)) PageUi?.Reset();
            Window.OnTabChanged(this);
        }

        void OnTitle(string title)
        {
            if (Url.StartsWith("artcore://error", StringComparison.OrdinalIgnoreCase)) return;
            Title = title ?? "";
            if (!Window.IsPrivate) App.History.SetTitle(Url, Title);
            Window.OnTabChanged(this);
        }

        public void SetFavicon(string f)
        {
            Favicon = f ?? "";
            if (!Window.IsPrivate && Favicon.Length > 0) App.History.SetFavicon(Url, Favicon);
            Window.OnTabChanged(this);
        }

        void OnLoading(bool loading, bool back, bool fwd)
        {
            bool finished = Loading && !loading;
            Loading = loading;
            if (finished && _restoreState && View != null)
            {
                // a woken tab gets back its zoom and mute
                _restoreState = false;
                if (Zoom != 100) View.SetZoomLevel(Math.Log(Zoom / 100.0) / Math.Log(1.2));
                if (Muted) View.GetBrowserHost()?.SetAudioMuted(true);
            }
            CanBack = back;
            CanForward = fwd;
            if (loading && !UrlInput.IsInternal(Url)) { }
            if (finished && !Window.IsPrivate && ErrorUrl.Length == 0) App.History.AddVisit(Url, Title);
            Window.OnTabChanged(this);
        }

        void OnFrameLoadStart(object? sender, FrameLoadStartEventArgs e)
        {
            try { FrameLoadStart(e); }
            catch (Exception) { /* the frame went away meanwhile */ }
        }

        void FrameLoadStart(FrameLoadStartEventArgs e)
        {
            if (e.Frame == null || !e.Frame.IsValid) return;
            var url = e.Frame.Url ?? "";
            if (e.Frame.IsMain)
            {
                _pageUrl = url;
                PageLang = PageScript = "";
                Readerable = HasVideo = NoCodecShown = false;
                if (url.StartsWith("artcore:", StringComparison.OrdinalIgnoreCase)) PageUi?.Reset();
                Audible = false;
                if (Favicon.Length > 0 && UrlInput.HostOf(url) != UrlInput.HostOf(Url)) Ui(() => { Favicon = ""; Window.OnTabChanged(this); });
            }
            if (!MemTest.Old && WebEnv.Hides(url) && WebEnv.GenericScript.Length > 0) e.Frame.ExecuteJavaScriptAsync(WebEnv.GenericScript);
            var script = WebEnv.HidingScript(url);
            if (script.Length > 0) e.Frame.ExecuteJavaScriptAsync(script);
            if (e.Frame.IsMain && (Theme.IsDark || Window.IsPrivate) && !url.StartsWith("artcore:", StringComparison.OrdinalIgnoreCase))
                e.Frame.ExecuteJavaScriptAsync(WebEnv.PaperScript);
            if (e.Frame.IsMain && url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                if (WebEnv.DarkFor(UrlInput.HostOf(url))) e.Frame.ExecuteJavaScriptAsync(WebEnv.DarkScript(true));
                if (App.Settings.MouseGestures) e.Frame.ExecuteJavaScriptAsync(WebEnv.GestureScript);
                e.Frame.ExecuteJavaScriptAsync(WebEnv.FocusScript);
            }
        }

        void OnFrameLoadEnd(object? sender, FrameLoadEndEventArgs e)
        {
            try { FrameLoadEnd(e); }
            catch (Exception) { /* the frame went away meanwhile */ }
        }

        void FrameLoadEnd(FrameLoadEndEventArgs e)
        {
            if (e.Frame == null || !e.Frame.IsValid || !e.Frame.IsMain) return;
            var url = e.Frame.Url ?? "";
            bool http = url.StartsWith("http", StringComparison.OrdinalIgnoreCase);
            if (!http && !url.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return;
            e.Frame.ExecuteJavaScriptAsync(WebEnv.AudioWatchScript);
            e.Frame.ExecuteJavaScriptAsync(WebEnv.NoCodecScript());
            e.Frame.ExecuteJavaScriptAsync(WebEnv.PageInfoScript);
            if (http)
            {
                // the zoom saved for the site
                var z = App.Sites.Zoom(UrlInput.HostOf(url));
                if (z > 0 && z != Zoom) Ui(() => SetZoom(z));
                // sound turned off for the site
                if (App.Sites.Get(UrlInput.HostOf(url), "Sound") == "block") Ui(() => { if (!Muted) ToggleMute(); });
            }
            if (!http) return;
            Ui(() => Window.OfferStoreInstall(this));
            if (App.Settings.Autofill || App.Settings.AddressFill || App.Settings.FormHistory || App.Settings.SaveCards || App.Settings.SavePasswords)
                e.Frame.ExecuteJavaScriptAsync(WebEnv.FieldScript);
            var s = App.Settings;
            if (Window.IsPrivate) return;
            if (s.SavePasswords) e.Frame.ExecuteJavaScriptAsync(WebEnv.PasswordWatchScript);
            if (s.Autofill)
            {
                // one account for the site: filled right away; several: the list under the field lets you choose
                var logins = App.Passwords.For(url);
                if (logins.Count == 1)
                {
                    var l = logins[0];
                    e.Frame.ExecuteJavaScriptAsync(WebEnv.FillScript(l.User, App.Passwords.Reveal(l)));
                }
            }
        }

        void OnLoadError(object? sender, LoadErrorEventArgs e)
        {
            try
            {
                if (e.Frame == null || !e.Frame.IsValid || !e.Frame.IsMain || e.ErrorCode == CefErrorCode.Aborted) return;
            }
            catch (Exception) { return; }
            var failed = e.FailedUrl ?? "";
            if (failed.StartsWith("artcore:", StringComparison.OrdinalIgnoreCase)) return;
            var code = e.ErrorCode.ToString();
            var errText = e.ErrorText ?? "";
            bool httpsTried = HttpsTried.Length > 0 && failed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && UrlInput.HostOf(failed) == HttpsTried;
            Ui(() =>
            {
                ErrorUrl = failed;
                Window.OnTabChanged(this);
                View?.Load(AppInfo.Scheme + "://error/?u=" + Uri.EscapeDataString(failed) + "&c=" + Uri.EscapeDataString(code)
                           + "&t=" + Uri.EscapeDataString(errText) + (httpsTried ? "&h=1" : ""));
            });
        }

        // ------------------------------------------------------------------ messages from the page

        void OnMessage(object? sender, JavascriptMessageReceivedEventArgs e)
        {
            var text = e.Message as string;
            Program.Trace("message tab" + Id + " " + (e.Message?.GetType().Name ?? "null") + " " + (text ?? "").Substring(0, Math.Min(80, (text ?? "").Length)));
            if (string.IsNullOrEmpty(text)) return;
            // the frame is not always usable here; the tab's address tells who speaks: no web page lives at artcore://
            string frameUrl = _pageUrl;
            try { if (e.Frame != null && e.Frame.IsValid) frameUrl = e.Frame.Url ?? frameUrl; } catch (Exception) { }
            bool own = _pageUrl.StartsWith(AppInfo.Scheme + "://", StringComparison.OrdinalIgnoreCase)
                       && frameUrl.StartsWith(AppInfo.Scheme + "://", StringComparison.OrdinalIgnoreCase);
            bool main = true;
            try { main = e.Frame == null || !e.Frame.IsValid || e.Frame.IsMain; } catch (Exception) { }
            Ui(() =>
            {
                try
                {
                    using (var doc = JsonDocument.Parse(text!))
                    {
                        var m = doc.RootElement;
                        var type = WebUi.Str(m, "type");
                        // what any web page may tell us: sound playing, a sign-in to save
                        if (type == "acb-audio")
                        {
                            Audible = WebUi.Bool(m, "on");
                            MediaPaused = WebUi.Bool(m, "paused");
                            if (Audible) LastPlayed = DateTime.UtcNow;
                            Window.OnTabChanged(this);
                            App.MediaChanged();
                            return;
                        }
                        if (type == "acb-pw") { OnSignIn(frameUrl, WebUi.Str(m, "user"), WebUi.Str(m, "pass")); return; }
                        if (type == "acb-nocodec")
                        {
                            // a video big enough has the button in its own place, the others get the strip under the toolbar
                            if (!NoCodecShown) { NoCodecShown = true; if (!WebUi.Bool(m, "over")) Window.OnNoCodec(this, WebUi.Str(m, "src")); }
                            return;
                        }
                        if (type == "acb-nocodec-play" && main) { Window.PlayNoCodec(this, WebUi.Str(m, "src")); return; }
                        if (type == "acb-focus" && main) { Window.OnPageFocused(this); return; }
                        if (type == "acb-pick" && main) { Window.OnPicked(this, WebUi.Str(m, "sel")); return; }
                        if (type == "acb-field" && main) { Window.OnField(this, m); return; }
                        if (type == "acb-field-blur" && main) { Window.OnFieldBlur(this, WebUi.Bool(m, "scroll")); return; }
                        if (type == "acb-field-key" && main) { Window.OnFieldKey(this, WebUi.Str(m, "key")); return; }
                        if (type == "acb-form") { Window.OnFormSent(this, m); return; }
                        if (type == "acb-gesture" && main) { Window.RunGesture(this, WebUi.Str(m, "g")); return; }
                        if (type == "acb-page" && main)
                        {
                            PageLang = WebUi.Str(m, "lang");
                            PageScript = WebUi.Str(m, "script");
                            Readerable = WebUi.Bool(m, "reader");
                            HasVideo = WebUi.Bool(m, "video");
                            Window.OnTabChanged(this);
                            return;
                        }
                        if (type == "acb-shot" && main && AwaitingCapture)
                        {
                            AwaitingCapture = false;
                            _ = Capture.Area(this, WebUi.Num(m, "x"), WebUi.Num(m, "y"), WebUi.Num(m, "w"), WebUi.Num(m, "h"));
                            return;
                        }
                        if (own) Window.Pages.Handle(this, type, m);
                    }
                }
                catch (JsonException) { }
            });
        }

        void OnSignIn(string url, string user, string pass)
        {
            if (Window.IsPrivate || !App.Settings.SavePasswords || pass.Length == 0) return;
            if (!App.Passwords.NeedsSaving(url, user, pass)) return;
            _pwUrl = url;
            _pwUser = user;
            _pwPass = pass;
            Window.AskSavePassword(this, PasswordStore.OriginOf(url), user);
        }

        public void AnswerPassword(string answer)
        {
            if (_pwPass.Length == 0) return;
            if (answer == "yes") App.Passwords.Save(_pwUrl, _pwUser, _pwPass);
            else if (answer == "no") App.Passwords.SetNever(_pwUrl);
            _pwPass = _pwUser = _pwUrl = "";
        }

        public SessionTab ToSession() => new SessionTab
        {
            Url = IsCreated ? DisplayUrl : PendingUrl, Title = DisplayTitle, Pinned = Pinned, Group = Group?.Id ?? "",
        };

        // ------------------------------------------------------------------ reading view

        /// <summary>F9 / the book button: the article of the page in the reading view (or back to the page).</summary>
        public async void ToggleReader()
        {
            if (IsReader)
            {
                var src = DisplayUrl;
                if (CanBack) GoBack(); else Navigate(src);
                return;
            }
            if (View == null || !View.IsBrowserInitialized || !IsPage) return;
            string json = "";
            try
            {
                var r = await View.EvaluateScriptAsync(WebEnv.ReaderScript(), TimeSpan.FromSeconds(15));
                if (r.Success) json = r.Result as string ?? "";
            }
            catch (Exception) { }
            if (json.Length < 20) { Window.Toast(Loc.T("reader.failed"), "fa-book-open"); return; }
            ReaderArticle = json;
            Navigate(UrlInput.ReaderOf(DisplayUrl));
        }

        // ------------------------------------------------------------------ picture in picture

        PipWindow? _pip;
        bool _pipClosing;
        public bool InPip => _pip != null;
        /// <summary>The page's full screen was asked for by picture in picture (not by the user): the browser window must not follow it.</summary>
        public bool PipFullscreen { get; set; }

        /// <summary>The page itself moves into a small window on top of everything, its biggest video shown full size there.
        /// Playback doesn't stop: it is the same page.</summary>
        public async void EnterPip()
        {
            if (View == null || !View.IsBrowserInitialized || _pip != null) return;
            object? found = null;
            try
            {
                var r = await View.EvaluateScriptAsync(WebEnv.PipPickScript, TimeSpan.FromSeconds(5));
                if (r.Success) found = r.Result;
            }
            catch (Exception) { }
            if (!(found is bool b && b)) { Window.Toast(Loc.T("media.noVideo"), "fa-circle-play"); return; }
            _pip = new PipWindow(this);
            View.Parent = _pip;
            View.Visible = true;
            _pip.Show();
            Window.OnPipChanged(this);
            await System.Threading.Tasks.Task.Delay(400);
            if (_pip == null || View == null) return;
            PipFullscreen = true;
            await WebEnv.RunWithUserGesture(View, "window.__acbPipVideo&&window.__acbPipVideo.requestFullscreen&&window.__acbPipVideo.requestFullscreen()");
        }

        /// <summary>Back into the browser window (the PiP window closed or "Back to the page").</summary>
        public void ExitPip()
        {
            if (_pip == null || _pipClosing) return;
            _pipClosing = true;
            var p = _pip;
            _pip = null;
            try { View?.ExecuteScriptAsync("document.fullscreenElement&&document.exitFullscreen()"); } catch (Exception) { }
            // a late "full screen" from the PiP window is still ignored for a moment, then the user's own full screen works again
            var clear = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            clear.Tick += (o, a) => { clear.Stop(); PipFullscreen = false; };
            clear.Start();
            if (View != null)
            {
                p.Controls.Remove(View);
                Window.AttachView(this);
            }
            try { if (!p.IsDisposed) p.Close(); } catch (Exception) { }
            _pipClosing = false;
            Window.OnPipChanged(this);
        }

        internal void ClosePip()
        {
            if (_pip == null) return;
            var p = _pip;
            _pip = null;
            _pipClosing = true;
            try { p.Close(); } catch (Exception) { }
        }
    }
}
