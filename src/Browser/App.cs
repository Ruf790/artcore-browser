using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using ArtCore.Browser.Core;
using CefSharp;
using Microsoft.Win32;

namespace ArtCore.Browser
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Crash(e.ExceptionObject as Exception);
            Mark("process");
            // 3.2: .NET remembers which methods the start needs and compiles them on another core from the next start on
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ArtCoreBrowser", "jit");
                Directory.CreateDirectory(dir);
                System.Runtime.ProfileOptimization.SetProfileRoot(dir);
                System.Runtime.ProfileOptimization.StartProfile("start-" + AppInfo.Version);
            }
            catch (Exception) { }
            try
            {
                var app = new App();
                return app.Start(args);
            }
            catch (Exception ex)
            {
                Crash(ex);
                return 2;
            }
        }

        /// <summary>A crash before the window exists: the reason goes to %TEMP%\artcore_browser_crash.txt.</summary>
        public static void Crash(Exception? ex)
        {
            try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "artcore_browser_crash.txt"), DateTime.Now + " " + ex + Environment.NewLine); }
            catch (Exception) { }
        }

        /// <summary>The steps of the start with the time since the process began: shown on the task manager page, checked by the self-test.</summary>
        public static readonly List<KeyValuePair<string, int>> Marks = new List<KeyValuePair<string, int>>();

        public static void Mark(string step)
        {
            lock (Marks)
            {
                if (Marks.Any(m => m.Key == step)) return;
                int ms = 0;
                try { ms = (int)(DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds; } catch (Exception) { }
                Marks.Add(new KeyValuePair<string, int>(step, ms));
            }
        }

        public static int MarkOf(string step)
        {
            lock (Marks) return Marks.Where(m => m.Key == step).Select(m => m.Value).DefaultIfEmpty(-1).First();
        }

        /// <summary>Steps of the start (self-test only), to see where a start stops.</summary>
        public static void Trace(string step)
        {
            if (!App.SelfTestMode) return;
            try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "artcore_browser_start.txt"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + step + Environment.NewLine); }
            catch (Exception) { }
        }
    }

    public sealed class App : Application
    {
        public static Settings Settings { get; private set; } = new Settings();
        public static HistoryStore History { get; private set; } = new HistoryStore();
        public static BookmarkStore Bookmarks { get; private set; } = new BookmarkStore();
        public static DownloadManager Downloads { get; private set; } = null!;
        public static PasswordStore Passwords { get; private set; } = new PasswordStore(null, b => b, b => b);
        public static CardStore Cards { get; private set; } = new CardStore(null, b => b, b => b);
        public static FormHistory FormHistory { get; private set; } = new FormHistory(null);
        public static SessionData Session { get; private set; } = new SessionData();
        public static AdStats AdStats { get; private set; } = new AdStats(Path.Combine(Path.GetTempPath(), "acb-adstats.json"));
        public static TabSetStore TabSets { get; private set; } = new TabSetStore();
        public static SiteStore Sites { get; private set; } = new SiteStore();
        public static ReadingStore Reading { get; private set; } = new ReadingStore();
        public static new readonly List<MainWindow> Windows = new List<MainWindow>();
        public static MainWindow? LastActive;
        public static bool SelfTestMode, ShuttingDown;
        static readonly Dictionary<string, string> ClosedIcons = new Dictionary<string, string>();
        static DispatcherTimer? _autosave, _sessionTimer;
        static Mutex? _appMutex;
        static IRequestContext? _private;

        /// <summary>InPrivate windows: a Chromium profile in memory only, forgotten with the last InPrivate window.</summary>
        public static IRequestContext PrivateContext
        {
            get
            {
                if (_private == null)
                {
                    _private = new RequestContext(new RequestContextSettings { CachePath = "" });
                    // the scheme of the browser's own pages is registered per profile
                    _private.RegisterSchemeHandlerFactory(AppInfo.Scheme, "", new ArtCoreSchemeFactory());
                }
                return _private;
            }
        }

        sealed class StartStores
        {
            public HistoryStore History = null!;
            public BookmarkStore Bookmarks = null!;
            public FormHistory FormHistory = null!;
            public SessionData Session = null!;
            public TabSetStore TabSets = null!;
            public SiteStore Sites = null!;
            public ReadingStore Reading = null!;
            public AdStats AdStats = null!;
        }

        public int Start(string[] argv)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            DispatcherUnhandledException += OnUnhandled;
            var args = argv.ToList();
            bool selftest = args.Remove("--selftest");
            bool startTest = args.Remove("--starttest");
            string? shots = null;
            int si = args.IndexOf("--screenshot");
            if (si >= 0 && si + 1 < args.Count) { shots = args[si + 1]; args.RemoveRange(si, 2); }
            MemTest.On = args.Remove("--memtest");
            SelfTestMode = MemTest.On || selftest || startTest || shots != null;
            int pi = args.IndexOf("--profile");
            if (pi >= 0 && pi + 1 < args.Count) { AppPaths.SetProfile(args[pi + 1]); args.RemoveRange(pi, 2); }
            args.Remove("--main-profile");

            if (SelfTestMode)
            {
                var tmp = Path.Combine(Path.GetTempPath(), "artcore_browser_selftest_data");
                try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch (Exception) { }
                AppPaths.Override(tmp);
            }
            else
            {
                if (!SingleInstance.Start(args, Dispatcher, OnRemoteArgs)) return 0;
                _appMutex = new Mutex(false, "ArtCoreBrowserMutex");    // setup.iss closes the browser before updating
            }

            Program.Trace("start");
            Settings = Settings.Load();
            Loc.SetLanguage(Settings.Language);
            ClearProfileIfAsked();
            MemTest.Step("before Chromium");
            Program.Trace("settings loaded, starting Chromium " + Cef.ChromiumVersion);
            // 3.2: the browser's own files are read on another core while Chromium starts
            var stores = Task.Run(() =>
            {
                var r = new StartStores
                {
                    History = HistoryStore.Open(), Bookmarks = BookmarkStore.Open(), FormHistory = new FormHistory(AppPaths.DataFile("formhistory.json")),
                    Session = ArtCore.Browser.Core.Session.Load(), TabSets = TabSetStore.Open(), Sites = SiteStore.Open(), Reading = ReadingStore.Open(),
                    AdStats = AdStats.Open(AppPaths.DataFile("adstats.json")),
                };
                Program.Mark("files read");
                return r;
            });
            bool cefOk;
            if (SelfTestMode) SelfTest.PrepareExtension();
            try { cefOk = CefSetup.Initialize(); }
            catch (Exception ex) { Program.Crash(ex); Program.Trace("Chromium failed: " + ex.Message); throw; }
            Program.Trace("Chromium started: " + cefOk);
            Program.Mark("Chromium");
            MemTest.Step("Chromium started");
            if (!cefOk)
            {
                MessageBox.Show(Loc.T("cef.failed"), AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
            Theme.Apply(Settings);
            Program.Mark("colours");
            var st = stores.GetAwaiter().GetResult();
            History = st.History;
            Bookmarks = st.Bookmarks;
            FormHistory = st.FormHistory;
            Session = st.Session;
            TabSets = st.TabSets;
            Sites = st.Sites;
            Reading = st.Reading;
            AdStats = st.AdStats;
            Passwords = new PasswordStore(AppPaths.DataFile("passwords.json"),
                b => ProtectedData.Protect(b, null, DataProtectionScope.CurrentUser),
                b => ProtectedData.Unprotect(b, null, DataProtectionScope.CurrentUser));
            Cards = new CardStore(AppPaths.DataFile("cards.json"),
                b => ProtectedData.Protect(b, null, DataProtectionScope.CurrentUser),
                b => ProtectedData.Unprotect(b, null, DataProtectionScope.CurrentUser));
            Program.Mark("passwords");
            Downloads = new DownloadManager();
            Program.Mark("downloads");
            Sites.Changed += () => SitePolicy.Apply();
            WebEnv.RebuildFilters();
            ApplyCookiePolicy();
            SitePolicy.Apply();
            SitePolicy.ApplyNetwork();
            Program.Mark("policies");
            SystemEvents.UserPreferenceChanged += (s, a) =>
            {
                if (Settings.Theme == "system") Dispatcher.BeginInvoke(new Action(ApplyTheme));
            };
            _autosave = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _autosave.Tick += (s, a) => { _ = History.SaveAsync(); SaveSmall(); };
            _autosave.Start();
            _sessionTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _sessionTimer.Tick += (s, a) => { _sessionTimer!.Stop(); SaveSession(null); };

            if (!SelfTestMode)
            {
                Crashed = File.Exists(RunningMarker);
                try { File.WriteAllText(RunningMarker, DateTime.Now.ToString("o")); } catch (Exception) { }
                if (Settings.ReadyUpdateVersion.Length > 0 && !Updater.IsNewer(Settings.ReadyUpdateVersion, AppInfo.Version))
                {
                    try { if (File.Exists(Settings.ReadyUpdatePath)) File.Delete(Settings.ReadyUpdatePath); } catch (Exception) { }
                    Settings.ReadyUpdatePath = Settings.ReadyUpdateVersion = "";
                    SaveSettings();
                }
            }
            Program.Trace("stores loaded");
            Program.Mark("ready for a window");
            Dispatcher.BeginInvoke(new Action(() =>
            {
                Program.Trace("dispatcher running");
                if (MemTest.On) { MemTest.Run(); return; }
                if (startTest) { SelfTest.StartOnly(); return; }
                if (SelfTestMode) { SelfTest.Run(shots); return; }
                StartWindows(args);
                SyncService.Init();
                OfferImport();
                _ = UpdateFiltersLater();
                _ = UpdateLoop();
            }));
            int code = Run();
            try { Downloads?.PauseAllFast(); } catch (Exception) { }   // 3.1: they continue at the next start
            SaveData();
            if (!SelfTestMode)
            {
                try { File.Delete(RunningMarker); } catch (Exception) { }
                InstallReadyUpdateOnExit();
            }
            if (!SelfTestMode) SyncService.WriteNow();
            bool wholeProfile = false;
            if (Settings.ClearOnExit && !SelfTestMode) wholeProfile = ClearBeforeShutdown();
            Cef.Shutdown();
            if (Settings.ClearOnExit && !SelfTestMode) ClearAfterShutdown(wholeProfile);
            return code;
        }

        void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Program.Crash(e.Exception);
            try { File.AppendAllText(AppPaths.DataFile("errors.log"), DateTime.Now + " " + e.Exception + Environment.NewLine + Environment.NewLine); }
            catch (Exception) { }
            e.Handled = true;
        }

        // ------------------------------------------------------------------ windows

        static void StartWindows(List<string> args)
        {
            ParseArgs(args, out var urls, out var isPrivate, out _);
            if (isPrivate) { OpenWindow(true, urls); return; }
            var s = Settings;
            MainWindow? first = null;
            var saved = Session.Windows.Where(x => x.Tabs.Count > 0).ToList();
            bool restore = (s.Startup == "restore" || s.RestoreOnce) && saved.Count > 0;
            if (s.RestoreOnce) { s.RestoreOnce = false; SaveSettings(); }
            if (restore)
            {
                foreach (var sw in saved)
                    first = first ?? OpenWindow(false, null, sw);
            }
            else if (s.Startup == "pages" && s.StartupPages.Count > 0)
                first = OpenWindow(false, s.StartupPages.Select(p => UrlInput.Resolve(p, s.Engine())).ToList());
            if (first == null) first = OpenWindow(false, urls);
            else foreach (var u in urls) first.AddTab(u);
            if (restore) { if (Crashed) first.Toast(Loc.T("crash.restored"), "fa-life-ring", null, null, 8); return; }

            // pinned tabs come back whatever "On start" says
            var pinned = saved.SelectMany(x => x.Tabs).Where(t => t.Pinned).ToList();
            foreach (var t in pinned.AsEnumerable().Reverse()) first.AddTab(t.Url, false, null, true, t.Title);

            // the browser didn't close properly last time: offer the tabs it had
            if (Crashed && saved.Sum(x => x.Tabs.Count(t => !t.Pinned)) > 0)
            {
                var w0 = first;
                first.Toast(Loc.T("crash.ask", saved.Sum(x => x.Tabs.Count(t => !t.Pinned))), "fa-life-ring", Loc.T("crash.restore"), () =>
                {
                    bool firstWin = true;
                    foreach (var sw in saved)
                    {
                        var tabs = sw.Tabs.Where(t => !t.Pinned).ToList();
                        if (tabs.Count == 0) continue;
                        if (firstWin && Windows.Contains(w0))
                        {
                            foreach (var t in tabs) w0.AddTab(t.Url, false, null, false, t.Title);
                            firstWin = false;
                        }
                        else OpenWindow(false, null, new SessionWindow { Tabs = tabs });
                    }
                }, 60);
            }
        }

        static void ParseArgs(IEnumerable<string> args, out List<string> urls, out bool isPrivate, out bool newWindow)
        {
            urls = new List<string>();
            isPrivate = newWindow = false;
            foreach (var a0 in args)
            {
                var a = a0.Trim();
                if (a.Length == 0) continue;
                var l = a.ToLowerInvariant();
                if (l == "--private" || l == "-inprivate" || l == "--inprivate") { isPrivate = true; continue; }
                if (l == "--new-window") { newWindow = true; continue; }
                if (l.StartsWith("--")) continue;
                urls.Add(UrlInput.Resolve(a, Settings.Engine()));
            }
        }

        static void OnRemoteArgs(string[] args)
        {
            ParseArgs(args, out var urls, out var isPrivate, out var newWindow);
            if (isPrivate) { OpenWindow(true, urls); return; }
            var target = LastActive != null && !LastActive.IsPrivate && Windows.Contains(LastActive) ? LastActive : Windows.FirstOrDefault(w => !w.IsPrivate);
            if (target == null || newWindow || urls.Count == 0) { OpenWindow(false, urls); return; }
            foreach (var u in urls) target.AddTab(u);
            BringToFront(target);
        }

        public static void BringToFront(Window w)
        {
            if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
            w.Activate();
            w.Topmost = true;
            w.Topmost = false;
            w.Focus();
        }

        public static MainWindow OpenWindow(bool isPrivate, IList<string>? urls, SessionWindow? restore = null)
        {
            Program.Mark("before the window");
            var w = new MainWindow(isPrivate);
            Program.Mark("window made");
            if (restore != null && Settings.Workspaces.Any(x => x.Id == restore.Workspace)) w.WorkspaceId = restore.Workspace;
            var s = Settings;
            bool firstNormal = !isPrivate && !Windows.Any(x => !x.IsPrivate);
            w.Width = s.WinWidth;
            w.Height = s.WinHeight;
            if (firstNormal && !double.IsNaN(s.WinLeft) && OnScreen(s.WinLeft, s.WinTop, s.WinWidth, s.WinHeight))
            {
                w.WindowStartupLocation = WindowStartupLocation.Manual;
                w.Left = s.WinLeft;
                w.Top = s.WinTop;
            }
            else if (LastActive != null && Windows.Contains(LastActive) && LastActive.WindowState == WindowState.Normal)
            {
                w.WindowStartupLocation = WindowStartupLocation.Manual;
                w.Left = LastActive.Left + 32;
                w.Top = LastActive.Top + 32;
            }
            else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Windows.Add(w);
            w.Show();
            Program.Mark("window shown");
            if (firstNormal && s.WinMaximized && !SelfTestMode) w.WindowState = WindowState.Maximized;
            if (restore != null)
            {
                foreach (var t in restore.Tabs) w.AddTab(t.Url, false, null, t.Pinned, t.Title);
                if (w.Tabs.Count > 0) w.Activate(w.Tabs[Math.Max(0, Math.Min(restore.Active, w.Tabs.Count - 1))]);
                w.RestoreGroups(restore);
            }
            if (urls != null) foreach (var u in urls) w.AddTab(u);
            if (w.Tabs.Count == 0) w.AddTab(null);
            LastActive = w;
            return w;
        }

        static bool OnScreen(double left, double top, double width, double height)
        {
            var vl = SystemParameters.VirtualScreenLeft;
            var vt = SystemParameters.VirtualScreenTop;
            return left + width > vl + 80 && top >= vt - 10 && left < vl + SystemParameters.VirtualScreenWidth - 80
                   && top < vt + SystemParameters.VirtualScreenHeight - 60;
        }

        public static MainWindow? WindowOf(IWebBrowser b)
        {
            foreach (var w in Windows)
                foreach (var t in w.Tabs)
                    if (ReferenceEquals(t.View, b)) return w;
            return null;
        }

        public static void OnWindowClosing(MainWindow w)
        {
            if (w.IsPrivate) return;
            bool last = Windows.Count(x => !x.IsPrivate) == 1;
            var s = Settings;
            if (w.WindowState == WindowState.Normal)
            {
                s.WinLeft = w.Left; s.WinTop = w.Top; s.WinWidth = w.Width; s.WinHeight = w.Height;
            }
            else
            {
                var b = w.RestoreBounds;
                if (!b.IsEmpty) { s.WinLeft = b.Left; s.WinTop = b.Top; s.WinWidth = b.Width; s.WinHeight = b.Height; }
            }
            s.WinMaximized = w.WindowState == WindowState.Maximized;
            SaveSettings();
            SaveSession(last || ShuttingDown ? null : w);
        }

        public static void OnWindowClosed(MainWindow w)
        {
            Windows.Remove(w);
            if (LastActive == w) LastActive = Windows.LastOrDefault();
            if (w.IsPrivate && !Windows.Any(x => x.IsPrivate) && _private != null)
            {
                // the next InPrivate window starts with a clean profile
                _private = null;
            }
            if (Windows.Count == 0 && !SelfTestMode) Current.Shutdown();
        }

        public static void ExitAll()
        {
            ShuttingDown = true;
            SaveSession(null);
            foreach (var w in Windows.ToList()) w.Close();
            if (SelfTestMode) return;
            if (Windows.Count == 0) Current.Shutdown();
        }

        // ------------------------------------------------------------------ session, data

        public static void SessionChanged()
        {
            if (_sessionTimer == null || ShuttingDown) return;
            _sessionTimer.Stop();
            _sessionTimer.Start();
        }

        public static void SaveSession(MainWindow? except)
        {
            var normal = Windows.Where(w => !w.IsPrivate && w != except).ToList();
            if (normal.Count == 0 && except == null) return;
            Session.Windows = normal.Select(w => w.Snapshot()).Where(sw => sw.Tabs.Count > 0).ToList();
            if (normal.Any(w => w.WorkspaceId.Length > 0))
            {
                foreach (var w in normal) w.SaveWorkspace();
                SaveSettings();
            }
            try { ArtCore.Browser.Core.Session.Save(Session); } catch (Exception) { }
            SyncService.TabsChanged();
        }

        public static void RememberClosed(SessionTab t, string favicon)
        {
            Session.Closed.RemoveAll(c => c.Url == t.Url);
            Session.Closed.Insert(0, t);
            if (Session.Closed.Count > 25) Session.Closed.RemoveRange(25, Session.Closed.Count - 25);
            if (favicon.Length > 0) ClosedIcons[t.Url] = favicon;
        }

        public static string ClosedFavicon(string url) => ClosedIcons.TryGetValue(url, out var f) ? f : App.History.FaviconForHost(UrlInput.HostOf(url));

        public static SessionTab? TakeClosed(int index = -1)
        {
            if (Session.Closed.Count == 0) return null;
            if (index < 0 || index >= Session.Closed.Count) index = 0;
            var t = Session.Closed[index];
            Session.Closed.RemoveAt(index);
            return t;
        }

        static void SaveData()
        {
            try { History.Save(); } catch (Exception) { }
            SaveSmall();
        }

        static void SaveSmall()
        {
            try { Downloads?.Save(); } catch (Exception) { }
            try { AdStats?.Save(); } catch (Exception) { }
        }

        public static void SaveSettings()
        {
            try { Settings.Save(); } catch (Exception) { }
        }

        // ------------------------------------------------------------------ applying settings everywhere

        public static void ApplyTheme()
        {
            Theme.Apply(Settings);
            foreach (var w in Windows) w.ApplySettings();
        }

        /// <summary>A tab started or stopped playing: the "Now playing" button and panel follow.</summary>
        public static void MediaChanged()
        {
            foreach (var w in Windows) w.OnMediaChanged();
        }

        public static void ApplySettingsEverywhere()
        {
            foreach (var w in Windows) w.ApplySettings();
        }

        public static void RefreshAdBlockEverywhere()
        {
            WebEnv.RebuildFilters();
            foreach (var w in Windows) w.SendNav();
        }

        public static void BroadcastPages()
        {
            foreach (var w in Windows) w.Pages.BroadcastInit();
        }

        /// <summary>Third-party cookies on / off (Chromium's own preference).</summary>
        public static void ApplyCookiePolicy()
        {
            int mode = Settings.BlockThirdPartyCookies ? 1 : 0;
            Cef.UIThreadTaskFactory.StartNew(() =>
            {
                try
                {
                    Cef.GetGlobalRequestContext().SetPreference("profile.cookie_controls_mode", mode, out _);
                    Cef.GetGlobalRequestContext().SetPreference("profile.block_third_party_cookies", mode == 1, out _);
                }
                catch (Exception) { }
            });
        }

        public static async Task ClearData(int hours, bool history, bool cookies, bool cache, bool downloads, bool passwords)
        {
            DateTime? since = hours > 0 ? DateTime.UtcNow.AddHours(-hours) : (DateTime?)null;
            if (history) { History.Clear(since); History.Save(); }
            if (downloads) Downloads.ClearFinished();
            if (passwords) Passwords.Clear();
            if (cookies)
            {
                try { await Cef.GetGlobalCookieManager().DeleteCookiesAsync("", ""); } catch (Exception) { }
            }
            if (cache)
            {
                var browser = Windows.SelectMany(w => w.Tabs).Select(t => t.View).FirstOrDefault(v => v != null && v.IsBrowserInitialized)?.GetBrowser();
                if (browser != null)
                {
                    try { await browser.ExecuteDevToolsMethodAsync(0, "Network.clearBrowserCache"); } catch (Exception) { }
                }
            }
        }

        /// <summary>"Clear on exit" or a request to wipe the profile: done before Chromium starts, when nothing holds the files.</summary>
        static void ClearProfileIfAsked()
        {
            var marker = Path.Combine(AppPaths.DataDir, "clear-profile");
            if (!File.Exists(marker)) return;
            DeleteProfile();
            try { File.Delete(marker); } catch (Exception) { }
        }

        /// <summary>What "Clear at close" takes away while Chromium still runs (cookies except the kept sites, lists);
        /// true = cookies and cache go and no site is kept: the whole profile folder can go after the shutdown.</summary>
        static bool ClearBeforeShutdown()
        {
            var what = Settings.ClearOnExitWhat;
            var keep = ClearTools.KeepHosts(Settings.ClearOnExitKeep);
            if (what.Contains("history")) { History.Forget(); History.Save(); }
            if (what.Contains("downloads")) { try { Downloads.ClearFinished(); Downloads.Save(); } catch (Exception) { } }
            if (what.Contains("forms")) { FormHistory.Clear(); FormHistory.Save(); }
            if (what.Contains("cookies") && what.Contains("cache") && keep.Count == 0) return true;
            if (what.Contains("cookies"))
            {
                try { Task.Run(() => ClearTools.DeleteCookiesExcept(keep)).Wait(8000); }
                catch (Exception ex) { Program.Trace("clear cookies: " + ex.Message); }
            }
            return false;
        }

        static void ClearAfterShutdown(bool wholeProfile)
        {
            if (wholeProfile) { DeleteProfile(); return; }
            if (!Settings.ClearOnExitWhat.Contains("cache")) return;
            foreach (var d in new[] { "Cache", "Code Cache", "GPUCache", "Service Worker\\CacheStorage", "Default\\Cache", "Default\\Code Cache" })
            {
                try { var p = Path.Combine(AppPaths.ProfileDir, d); if (Directory.Exists(p)) Directory.Delete(p, true); } catch (Exception) { }
            }
        }

        static void DeleteProfile()
        {
            try
            {
                if (Directory.Exists(AppPaths.ProfileDir)) Directory.Delete(AppPaths.ProfileDir, true);
                History.Forget();
                History.Save();
            }
            catch (Exception)
            {
                try { File.WriteAllText(Path.Combine(AppPaths.DataDir, "clear-profile"), ""); } catch (Exception) { }
            }
        }

        /// <summary>The first start: favorites and history of the other browsers can come along.</summary>
        static void OfferImport()
        {
            if (Settings.ImportOffered) return;
            Settings.ImportOffered = true;
            SaveSettings();
            var w = Windows.FirstOrDefault(x => !x.IsPrivate);
            if (w == null) return;
            System.Collections.Generic.List<BrowserProfile> found;
            try { found = Importer.Profiles(); } catch (Exception) { return; }
            if (found.Count == 0) return;
            var names = string.Join(", ", found.Select(p => p.Browser).Distinct().Take(3));
            w.ShowInfo("import", Loc.T("imp.offer", names), "fa-file-import", Loc.T("imp.go"), Loc.T("btn.no"),
                       a => { if (a == "yes") w.OpenSettings("import"); });
        }

        // ------------------------------------------------------------------ small helpers

        public static void Copy(string text)
        {
            try { Clipboard.SetText(text ?? ""); } catch (Exception) { }
        }

        public static void OpenFolder(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch (Exception) { }
        }

        public static void OpenFile(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch (Exception) { }
        }

        public static void ShowInFolder(string path)
        {
            try
            {
                if (File.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else OpenFolder(Path.GetDirectoryName(path) ?? ArtCore.Browser.Downloads.Folder());
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------ background work

        static async Task UpdateFiltersLater()
        {
            await Task.Delay(TimeSpan.FromSeconds(8));
            if (!Settings.AdBlock || !FilterLists.NeedUpdate(Settings, DateTime.UtcNow)) return;
            try { await WebEnv.UpdateFiltersAsync(false); } catch (Exception) { }
        }

        public static bool Crashed { get; private set; }
        static string RunningMarker => AppPaths.DataFile("running.flag");

        /// <summary>Updates: looked for every 6 hours; an installed browser downloads them by itself and installs them when it
        /// closes (or right away with "Restart"); the portable one shows the dialog with the release page.</summary>
        static async Task UpdateLoop()
        {
            await Task.Delay(TimeSpan.FromSeconds(20));
            while (!ShuttingDown)
            {
                if (Settings.CheckUpdates && DateTime.UtcNow - Settings.LastUpdateCheck > TimeSpan.FromHours(6)) await CheckUpdateNow(false);
                await Task.Delay(TimeSpan.FromMinutes(30));
            }
        }

        public static UpdateInfo? Ready { get; private set; }

        public static async Task CheckUpdateNow(bool manual)
        {
            try
            {
                var info = await Updater.CheckAsync();
                Settings.LastUpdateCheck = DateTime.UtcNow;
                SaveSettings();
                if (info == null || (!manual && info.Version == Settings.SkippedVersion)) return;
                bool quiet = Settings.AutoInstallUpdates && !AppPaths.IsPortable && info.Url.Length > 0;
                if (!quiet) { if (LastActive != null) Dialogs.Update(LastActive, info); return; }
                if (Settings.ReadyUpdateVersion == info.Version && File.Exists(Settings.ReadyUpdatePath)) { SetReady(info); return; }
                var path = await Updater.DownloadAsync(info, null, System.Threading.CancellationToken.None);
                Settings.ReadyUpdatePath = path;
                Settings.ReadyUpdateVersion = info.Version;
                SaveSettings();
                SetReady(info);
                LastActive?.Toast(Loc.T("upd.ready", info.Version), "fa-circle-arrow-up", Loc.T("upd.restart"), RestartForUpdate, 20);
            }
            catch (Exception ex) { Program.Trace("update: " + ex.Message); if (manual) throw; }
        }

        static void SetReady(UpdateInfo info)
        {
            Ready = info;
            foreach (var w in Windows) w.SendState();
        }

        /// <summary>Installs the downloaded update now (with its progress window) and opens the tabs again afterwards.</summary>
        public static void RestartForUpdate()
        {
            var path = Settings.ReadyUpdatePath;
            if (path.Length == 0 || !File.Exists(path)) return;
            Settings.RestoreOnce = true;
            Settings.ReadyUpdatePath = Settings.ReadyUpdateVersion = "";
            SaveSettings();
            Updater.RunInstaller(path);
            ExitAll();
        }

        /// <summary>Closes the browser and starts it again with the same tabs (extensions are read at start).</summary>
        public static void Restart()
        {
            Settings.RestoreOnce = true;
            SaveSettings();
            var exe = Process.GetCurrentProcess().MainModule!.FileName;
            var args = AppPaths.Profile.Length > 0 ? " --profile \"" + AppPaths.Profile + "\"" : "";
            var inner = "ping -n 4 127.0.0.1 >nul & start \"\" \"" + exe + "\"" + args;
            Process.Start(new ProcessStartInfo("cmd.exe", "/d /s /c \"" + inner + "\"") { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
            ExitAll();
        }

        static void InstallReadyUpdateOnExit()
        {
            var path = Settings.ReadyUpdatePath;
            if (path.Length == 0 || !File.Exists(path) || !Updater.IsNewer(Settings.ReadyUpdateVersion, AppInfo.Version)) return;
            try { Updater.InstallQuietly(path); } catch (Exception) { }
        }
    }

    /// <summary>One browser process per user: later starts hand their arguments over a named pipe.</summary>
    static class SingleInstance
    {
        static Mutex? _mutex;

        static string Name
        {
            get
            {
                var user = new string(Environment.UserName.Where(char.IsLetterOrDigit).ToArray());
                var name = "ArtCoreBrowser-" + user;
                if (AppPaths.IsPortable) name += "-" + (AppPaths.AppDir.ToLowerInvariant().GetHashCode() & 0x7fffffff);
                if (AppPaths.Profile.Length > 0) name += "-p-" + new string(AppPaths.Profile.Where(char.IsLetterOrDigit).ToArray());
                return name;
            }
        }

        public static bool Start(List<string> args, Dispatcher dispatcher, Action<string[]> onRemote)
        {
            _mutex = new Mutex(true, "Local\\" + Name, out bool created);
            if (!created)
            {
                Send(args);
                return false;
            }
            var th = new Thread(() =>
            {
                while (true)
                {
                    try
                    {
                        using (var server = new NamedPipeServerStream(Name, PipeDirection.In, 1, PipeTransmissionMode.Byte))
                        {
                            server.WaitForConnection();
                            using (var r = new StreamReader(server, Encoding.UTF8))
                            {
                                var lines = r.ReadToEnd().Split('\n');
                                dispatcher.BeginInvoke(new Action(() => onRemote(lines)));
                            }
                        }
                    }
                    catch (Exception) { Thread.Sleep(300); }
                }
            }) { IsBackground = true, Name = "single-instance pipe" };
            th.Start();
            return true;
        }

        static void Send(List<string> args)
        {
            try
            {
                using (var c = new NamedPipeClientStream(".", Name, PipeDirection.Out))
                {
                    c.Connect(4000);
                    var bytes = Encoding.UTF8.GetBytes(string.Join("\n", args));
                    c.Write(bytes, 0, bytes.Length);
                    c.Flush();
                }
            }
            catch (Exception) { }
        }
    }
}
