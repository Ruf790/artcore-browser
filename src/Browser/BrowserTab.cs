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
        public MainWindow Window { get; }
        public FormsBrowser? View { get; private set; }
        public WebUi? PageUi { get; private set; }     // our own pages (new tab, settings) in this tab
        public string Url { get; private set; }
        public string Title { get; private set; }
        public string Favicon { get; private set; } = "";
        public bool Loading { get; private set; }
        public bool Pinned { get; set; }
        public bool Muted { get; private set; }
        public bool Audible { get; private set; }
        public bool CanBack { get; private set; }
        public bool CanForward { get; private set; }
        public int Zoom { get; private set; } = 100;
        public BrowserTab? Opener { get; set; }
        /// <summary>The failed address while the error page is shown (the address bar keeps it).</summary>
        public string ErrorUrl { get; private set; } = "";
        public string PendingUrl { get; private set; }

        int _blocked, _popups;
        volatile string _pageUrl;
        bool _blockedDirty;
        string _pwUser = "", _pwPass = "", _pwUrl = "";

        public BrowserTab(MainWindow w, string url, string title = "")
        {
            Window = w;
            PendingUrl = string.IsNullOrEmpty(url) ? AppInfo.NewTabUrl : url;
            Url = PendingUrl;
            _pageUrl = PendingUrl;
            Title = title;
        }

        public bool IsCreated => View != null;
        public bool IsNewTab => UrlInput.IsNewTab(Url);
        public bool IsSettings => UrlInput.IsSettings(Url);
        public bool IsInternal => UrlInput.IsInternal(Url) && ErrorUrl.Length == 0;
        public string Host => UrlInput.HostOf(DisplayUrl);
        public string DisplayUrl => ErrorUrl.Length > 0 ? ErrorUrl : Url;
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
            var b = new FormsBrowser(PendingUrl, Window.IsPrivate ? App.PrivateContext : null)
            {
                Dock = System.Windows.Forms.DockStyle.Fill,
                Visible = false,
                RequestHandler = new PageRequestHandler(this),
                LifeSpanHandler = new PageLifeSpanHandler(this),
                DisplayHandler = new PageDisplayHandler(this),
                KeyboardHandler = new ShortcutHandler(Window, true),
                FindHandler = new PageFindHandler(this),
                MenuHandler = new PageMenuHandler(this),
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

        public void Dispose()
        {
            var v = View;
            View = null;
            if (v == null) return;
            try { v.Dispose(); } catch (Exception) { }
        }

        // ------------------------------------------------------------------ navigation

        public void Navigate(string url)
        {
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
                if (url.StartsWith("artcore:", StringComparison.OrdinalIgnoreCase)) PageUi?.Reset();
                Audible = false;
                if (Favicon.Length > 0 && UrlInput.HostOf(url) != UrlInput.HostOf(Url)) Ui(() => { Favicon = ""; Window.OnTabChanged(this); });
            }
            var script = WebEnv.HidingScript(url);
            if (script.Length > 0) e.Frame.ExecuteJavaScriptAsync(script);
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
            if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return;
            e.Frame.ExecuteJavaScriptAsync(WebEnv.AudioWatchScript);
            var s = App.Settings;
            if (Window.IsPrivate) return;
            if (s.SavePasswords) e.Frame.ExecuteJavaScriptAsync(WebEnv.PasswordWatchScript);
            if (s.Autofill)
            {
                var logins = App.Passwords.For(url);
                if (logins.Count > 0)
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
            Ui(() =>
            {
                ErrorUrl = failed;
                Window.OnTabChanged(this);
                View?.Load(AppInfo.Scheme + "://error/?u=" + Uri.EscapeDataString(failed) + "&c=" + Uri.EscapeDataString(code)
                           + "&t=" + Uri.EscapeDataString(errText));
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
            Ui(() =>
            {
                try
                {
                    using (var doc = JsonDocument.Parse(text!))
                    {
                        var m = doc.RootElement;
                        var type = WebUi.Str(m, "type");
                        // what any web page may tell us: sound playing, a sign-in to save
                        if (type == "acb-audio") { Audible = WebUi.Bool(m, "on"); Window.OnTabChanged(this); return; }
                        if (type == "acb-pw") { OnSignIn(frameUrl, WebUi.Str(m, "user"), WebUi.Str(m, "pass")); return; }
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

        public SessionTab ToSession() => new SessionTab { Url = IsCreated ? DisplayUrl : PendingUrl, Title = DisplayTitle, Pinned = Pinned };
    }
}
