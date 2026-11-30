using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    /// <summary>ArtCoreBrowser.exe --selftest: the built program checks itself on the CI's Windows machine (Chromium, the HTML frame,
    /// new tab page, ad blocking, history, a download, tabs, settings, panels, InPrivate, passwords, the error page);
    /// --screenshot DIR also takes pictures of the window. Result: %TEMP%\artcore_browser_selftest.txt.</summary>
    static class SelfTest
    {
        static readonly StringBuilder Log = new StringBuilder();
        static bool _ok = true;

        static void Check(string name, bool cond, object? detail = null)
        {
            var d = detail?.ToString() ?? "";
            Log.AppendLine((cond ? "OK    " : "FAIL  ") + name + (d.Length > 0 ? " — " + d : ""));
            if (!cond) _ok = false;
        }

        static async Task<bool> WaitFor(Func<bool> cond, int ms)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                try { if (cond()) return true; } catch (Exception) { }
                await Task.Delay(100);
            }
            return false;
        }

        static async Task<object?> Js(IWebBrowser? b, string script)
        {
            if (b == null || !b.IsBrowserInitialized) return null;
            try
            {
                var r = await b.EvaluateScriptAsync(script, TimeSpan.FromSeconds(5));
                return r.Success ? r.Result : "error: " + r.Message;
            }
            catch (Exception ex) { return "exception: " + ex.Message; }
        }

        static async Task<bool> JsTrue(IWebBrowser? b, string script, int ms = 10000)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                if (await Js(b, script) is bool v && v) return true;
                await Task.Delay(150);
            }
            return false;
        }

        static async Task Loaded(BrowserTab t, int ms = 30000)
        {
            await WaitFor(() => t.View != null && t.View.IsBrowserInitialized, ms);
            await Task.Delay(300);
            await WaitFor(() => !t.Loading, ms);
            await Task.Delay(300);
        }

        public static async void Run(string? shotDir)
        {
            var outFile = Path.Combine(Path.GetTempPath(), "artcore_browser_selftest.txt");
            var watchdog = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
            watchdog.Tick += (s, e) =>
            {
                Check("finished in time", false);
                File.WriteAllText(outFile, Log.ToString());
                Environment.Exit(3);
            };
            watchdog.Start();
            try { await Steps(shotDir); }
            catch (Exception ex) { Check("no exception", false, ex); }
            Log.AppendLine(_ok ? "SELFTEST PASSED" : "SELFTEST FAILED");
            File.WriteAllText(outFile, Log.ToString());
            App.ShuttingDown = true;
            foreach (var w in App.Windows.ToList()) w.Close();
            await Task.Delay(500);
            try { Cef.Shutdown(); } catch (Exception) { }
            Environment.Exit(_ok ? 0 : 1);
        }

        static async Task Steps(string? shotDir)
        {
            var s = App.Settings;
            Log.AppendLine("ArtCore Browser " + AppInfo.Version + " self-test, " + DateTime.Now);
            Check("Chromium", Cef.IsInitialized == true, CefSetup.EngineVersion);
            s.ConfirmCloseTabs = false;
            s.CheckUpdates = false;
            s.OpenDownloadsPanel = false;
            s.Startup = "newtab";
            s.Theme = "light";
            s.Language = "ru";
            s.VerticalTabs = true;
            Theme.Apply(s);
            var dl = Path.Combine(AppPaths.DataDir, "dl");
            Directory.CreateDirectory(dl);
            s.DownloadFolder = dl;
            Environment.SetEnvironmentVariable("ARTCORE_CLIENT", "");
            FilterLists.SaveCustomRules("||selftest-ads.artcore.invalid^\n##.selftest-ad\n");
            WebEnv.RebuildFilters();
            Check("filters built", await WaitFor(() =>
                WebEnv.Filters.Check("https://selftest-ads.artcore.invalid/a.gif", "https://x.com/", ResType.Image).Blocked, 15000));

            var w = App.OpenWindow(false, null);
            w.WindowState = WindowState.Normal;
            w.Left = 0; w.Top = 0; w.Width = 1024; w.Height = 728;
            var tab = w.Active!;
            Check("frame (shell.html) ready", await WaitFor(() => w.Shell.Ready, 30000));
            await Loaded(tab);
            var ok = await JsTrue(tab.View, "window.__acbReady===true");
            Check("new tab page", ok, tab.Url + " · " + await Js(tab.View, "typeof CefSharp + '/' + (window.CefSharp ? typeof CefSharp.PostMessage : '-') + '/' + typeof acb"));
            Check("tabs drawn in the frame", await JsTrue(w.ShellView, "document.querySelectorAll('#vtabs .vtab').length===1"));

            // a local page: blocked image, hidden element, a download link
            var page = Path.Combine(AppPaths.DataDir, "page.html");
            File.WriteAllText(page,
                "<!doctype html><html><head><meta charset='utf-8'><title>Selftest page</title></head><body>" +
                "<h1>ArtCore Browser</h1><img src='https://selftest-ads.artcore.invalid/banner.gif'>" +
                "<div class='selftest-ad'>advert</div>" +
                "<form><input name='login' value='ruff'><input type='password' id='pw'></form>" +
                "<a id='dl' download='hello.txt' href='data:text/plain;base64,aGVsbG8='>file</a></body></html>", Encoding.UTF8);
            var pageUrl = new Uri(page).AbsoluteUri;
            tab.Navigate(pageUrl);
            await Loaded(tab);
            await WaitFor(() => tab.Blocked > 0, 5000);
            Check("ad request blocked", tab.Blocked >= 1, tab.Blocked);
            Check("ad element hidden", await JsTrue(tab.View, "getComputedStyle(document.querySelector('.selftest-ad')).display==='none'"));
            Check("history recorded", await WaitFor(() => App.History.Get(pageUrl) != null, 3000));
            Check("title", tab.DisplayTitle == "Selftest page", tab.DisplayTitle);
            w.FocusPage();
            await Task.Delay(300);
            Check("address bar shows the page", await JsTrue(w.ShellView, "document.getElementById('addrInput').value.indexOf('page.html')>0"));

            tab.View!.ExecuteScriptAsync("document.getElementById('dl').click()");
            var done = await WaitFor(() => App.Downloads.Items.Any(d => d.State == DownloadState.Completed && d.FileName.StartsWith("hello")), 20000);
            var file = App.Downloads.Items.FirstOrDefault(d => d.FileName.StartsWith("hello"))?.Path ?? "";
            Check("download", done && File.Exists(file) && File.ReadAllText(file) == "hello", file);

            // tabs: open, close, reopen, pin
            var t2 = w.AddTab(pageUrl);
            await Loaded(t2);
            Check("second tab", w.Tabs.Count == 2 && w.Active == t2);
            w.CloseTab(t2);
            Check("tab closed", w.Tabs.Count == 1 && w.Active == tab);
            w.ReopenClosed();
            Check("closed tab reopened", w.Tabs.Count == 2 && w.Active!.Url == pageUrl, w.Active?.Url);
            w.SetPinned(w.Active!, true);
            Check("pinned tab goes first", w.Tabs[0].Pinned);
            w.SetPinned(w.Tabs[0], false);

            // favorites, passwords
            App.Bookmarks.Add("ArtCore", "https://github.com/Ruf790");
            Check("favorite added", App.Bookmarks.IsBookmarked("https://github.com/Ruf790"));
            var login = App.Passwords.Save("https://example.com/login", "ruff", "secret-123");
            Check("password stored encrypted", App.Passwords.Reveal(login) == "secret-123" && !File.ReadAllText(AppPaths.DataFile("passwords.json")).Contains("secret-123"));
            App.Passwords.Remove(login.Id);

            // drop-down panel
            w.OpenFlyout("menu", default(System.Text.Json.JsonElement));
            Check("menu panel opens", await WaitFor(() => w.Flyout.IsOpen, 5000));
            await Task.Delay(800);
            w.Flyout.Hide();

            // settings page in a tab
            w.OpenSettings("adblock");
            var st = w.Active!;
            await Loaded(st);
            Check("settings page", st.IsSettings && await JsTrue(st.View, "window.__acbReady===true && document.getElementById('adblock').classList.contains('on')"));

            // error page
            var et = w.AddTab("http://selftest.artcore.invalid/");
            await WaitFor(() => et.ErrorUrl.Length > 0, 20000);
            await Loaded(et);
            Check("error page", et.ErrorUrl.Length > 0 && await JsTrue(et.View, "!!document.getElementById('retry')"), et.ErrorUrl);
            w.CloseTab(et);

            // layouts and themes
            s.VerticalTabs = false;
            App.ApplySettingsEverywhere();
            Check("horizontal tabs", await JsTrue(w.ShellView, "!document.getElementById('htabs').classList.contains('d-none')"));
            s.VerticalTabs = true;
            App.ApplySettingsEverywhere();
            Check("vertical tabs", await JsTrue(w.ShellView, "!document.getElementById('vpane').classList.contains('d-none')"));
            s.Theme = "dark";
            App.ApplyTheme();
            Check("dark theme", await JsTrue(w.ShellView, "document.documentElement.dataset.bsTheme==='dark'"));
            s.Theme = "light";
            App.ApplyTheme();

            Check("magnet without client", !w.HandleMagnet("magnet:?xt=urn:btih:0000000000000000000000000000000000000000"));

            // private window
            var p = App.OpenWindow(true, null);
            await Loaded(p.Active!);
            Check("private window", p.IsPrivate && await JsTrue(p.Active!.View, "window.__acbReady===true") && App.History.Get(AppInfo.NewTabUrl) == null);
            p.Close();

            await V21(w, pageUrl);

            if (shotDir != null) await Screenshots(w, shotDir);
        }

        static System.Text.Json.JsonElement J(object o) => System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(o)).RootElement;

        // ------------------------------------------------------------------ 2.1

        static async Task V21(MainWindow w, string pageUrl)
        {
            var s = App.Settings;
            foreach (var x in w.Tabs.Skip(1).ToList()) w.CloseTab(x);
            var tab = w.Tabs[0];
            w.Activate(tab);

            // the address bar's own edit menu (right click), paste and go
            await JsTrue(w.ShellView, "(function(){var i=document.getElementById('addrInput');i.focus();i.value='artcore';" +
                                      "i.dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,clientX:200,clientY:60}));return true;})()");
            Check("address bar edit menu", await WaitFor(() => w.Suggest.IsOpen && w.Suggest.Kind == "edit", 5000), w.Suggest.Kind);
            App.Copy(pageUrl);
            w.Command("edit", J(new { cmd = "pasteGo" }));
            await Loaded(tab);
            Check("paste and go", w.Suggest.Kind != "edit" && tab.Url == pageUrl, tab.Url);

            // page source in a tab (not in Notepad)
            w.ViewSource(tab);
            var src = w.Active!;
            await Loaded(src);
            Check("page source in a tab", src != tab && src.Url.StartsWith("view-source:") &&
                  await JsTrue(src.View, "!!document.querySelector('.line-content')&&document.body.innerText.indexOf('selftest-ad')>=0"), src.Url);
            w.CloseTab(src);
            w.Activate(tab);

            // tab groups
            var t2 = w.AddTab(pageUrl, false, tab);
            var t3 = w.AddTab(pageUrl, false, t2);
            var g = w.NewGroup(tab);
            w.JoinGroup(t2, g);
            w.Command("groupCmd", J(new { gid = g.Id, cmd = "rename", title = "Selftest" }));
            Check("tab group", g.Title == "Selftest" && tab.Group == g && t2.Group == g && t3.Group == null && w.Groups.Count == 1);
            Check("group drawn", await JsTrue(w.ShellView, "document.querySelectorAll('.vgroup .vtab').length===2&&document.querySelector('.vghead .t').textContent==='Selftest'"));
            var opened = w.AddTab(pageUrl, false, t2);
            Check("tab opened from a group joins it", opened.Group == g);
            w.CloseTab(opened);
            w.MoveTab(t3, 0);
            Check("dragged out of reach stays out", t3.Group == null && tab.Group == g);
            w.MoveTab(t3, 1);
            Check("dragged between group tabs joins", t3.Group == g, string.Join(",", w.Tabs.Select(x => x.Group?.Title ?? "-")));
            w.LeaveGroup(t3);
            Check("left the group", t3.Group == null && w.Tabs.IndexOf(t3) == w.Tabs.Count - 1);
            var snap = w.Snapshot();
            Check("groups in the session", snap.Groups.Count == 1 && snap.Tabs.Count(x => x.Group == g.Id) == 2);
            w.Command("groupCmd", J(new { gid = g.Id, cmd = "collapse" }));
            Check("collapsed group", g.Collapsed && w.Active?.Group != g);
            w.Command("groupCmd", J(new { gid = g.Id, cmd = "collapse" }));
            s.VerticalTabs = false;
            App.ApplySettingsEverywhere();
            Check("group in horizontal tabs", await JsTrue(w.ShellView, "document.querySelectorAll('.hgroup').length===1&&document.querySelectorAll('.htab.grouped').length===2"));
            s.VerticalTabs = true;
            App.ApplySettingsEverywhere();
            w.Command("groupCmd", J(new { gid = g.Id, cmd = "ungroup" }));
            Check("ungrouped", w.Groups.Count == 0 && w.Tabs.All(x => x.Group == null));
            w.CloseTab(t2);
            w.CloseTab(t3);
            w.Activate(tab);

            // an article: reading view, translation offer
            var art = Path.Combine(AppPaths.DataDir, "article.html");
            var para = string.Concat(Enumerable.Repeat("<p>Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore et dolore " +
                                                       "magna aliqua. Ut enim ad minim veniam, quis nostrud exercitation ullamco laboris nisi ut aliquip ex ea commodo.</p>", 14));
            File.WriteAllText(art, "<!doctype html><html lang='de'><head><meta charset='utf-8'><title>Selftest article</title></head><body>" +
                                   "<nav><a href='#'>Menu</a></nav><article><h1>Selftest article</h1>" + para +
                                   "<video id='v' src='clip.mp4' width='320' height='180'></video></article></body></html>", Encoding.UTF8);
            var artUrl = new Uri(art).AbsoluteUri;
            tab.Navigate(artUrl);
            await Loaded(tab);
            Check("page info (language, article, video)", await WaitFor(() => tab.PageLang == "de" && tab.Readerable && tab.HasVideo, 8000),
                  tab.PageLang + " " + tab.Readerable + " " + tab.HasVideo);
            var translated = PageTranslate.Translated("https://example.com/", "ru");
            Check("translation address", translated.StartsWith("https://example-com.translate.goog/"), translated);

            tab.ToggleReader();
            await WaitFor(() => tab.IsReader, 10000);
            await Loaded(tab);
            Check("reading view", tab.IsReader && tab.DisplayUrl == artUrl &&
                  await JsTrue(tab.View, "window.__acbReady===true&&document.getElementById('doc').contentDocument.body.innerText.indexOf('consectetur')>0"),
                  tab.Url);
            Check("reading view in the address bar", await JsTrue(w.ShellView, "document.getElementById('bReader').classList.contains('on')"));
            tab.ToggleReader();
            await WaitFor(() => !tab.IsReader, 10000);
            await Loaded(tab);
            Check("back from the reading view", tab.Url == artUrl, tab.Url);

            // screenshots
            s.CaptureFolder = Path.Combine(AppPaths.DataDir, "shots");
            await Capture.Visible(tab);
            Check("screenshot of the visible part", File.Exists(Capture.LastFile) && new FileInfo(Capture.LastFile).Length > 2000, Capture.LastFile);
            var before = Capture.LastFile;
            await Task.Delay(1100);
            await Capture.Full(tab);
            Check("screenshot of the whole page", Capture.LastFile != before && File.Exists(Capture.LastFile), Capture.LastFile);

            // picture in picture: the page moves into its own window and back
            tab.EnterPip();
            Check("picture in picture", await WaitFor(() => tab.InPip && tab.View?.Parent is PipWindow, 5000));
            tab.ExitPip();
            Check("back from picture in picture", !tab.InPip && tab.View?.Parent != null && !(tab.View.Parent is PipWindow));

            // ArtCore Player: a direct video link goes to the player as it is
            var fake = Path.Combine(AppPaths.DataDir, "fakeplayer.bat");
            var got = Path.Combine(AppPaths.DataDir, "player-args.txt");
            File.WriteAllText(fake, "@echo %~1> \"" + got + "\"\r\n");
            Environment.SetEnvironmentVariable("ARTCORE_PLAYER", fake);
            await MediaTools.Play(w, tab, "https://selftest.artcore.invalid/clip.mp4");
            Check("video handed to ArtCore Player", await WaitFor(() => File.Exists(got) && File.ReadAllText(got).Contains("clip.mp4"), 5000));
            var info = new MediaInfo { Title = "Selftest: film" };
            info.Streams.Add("https://selftest.artcore.invalid/v.mp4");
            info.Streams.Add("https://selftest.artcore.invalid/a.m4a");
            var edl = MediaTools.WriteEdl(info);
            Check("EDL for the player", File.Exists(edl) && File.ReadAllText(edl).Contains("!new_stream"), edl);
            Environment.SetEnvironmentVariable("ARTCORE_PLAYER", "");
            w.OpenFlyout("media", default(System.Text.Json.JsonElement));
            Check("video panel opens", await WaitFor(() => w.Flyout.IsOpen && w.Flyout.Kind == "media", 5000));
            w.Flyout.Hide();

            // sync through a folder: this PC's file appears, another PC's favorite comes in
            var folder = Path.Combine(AppPaths.DataDir, "SyncFolder");
            Directory.CreateDirectory(folder);
            s.SyncFolder = folder;
            SyncService.SetPassphrase("selftest-passphrase");
            await SyncService.RunAsync(true);
            Check("sync file written", File.Exists(Path.Combine(SyncService.Dir, SyncEngine.FileName(Environment.MachineName))), SyncService.Error);
            var other = new BookmarkStore();
            other.Add("From the other PC", "https://selftest.artcore.invalid/other-pc");
            File.WriteAllBytes(Path.Combine(SyncService.Dir, "OTHER-PC" + SyncEngine.Extension),
                               SyncEngine.Write(SyncEngine.Snapshot("OTHER-PC", other, null), "selftest-passphrase"));
            var r = await SyncService.RunAsync(true);
            Check("favorite synced from another PC", App.Bookmarks.IsBookmarked("https://selftest.artcore.invalid/other-pc"), SyncService.Status + " " + SyncService.Error);
            s.SyncFolder = "";
            SyncService.SetPassphrase("");
            App.Bookmarks.RemoveUrl("https://selftest.artcore.invalid/other-pc");
        }

        // ------------------------------------------------------------------ screenshots for the README and the PR

        static async Task Screenshots(MainWindow w, string dir)
        {
            Directory.CreateDirectory(dir);
            var s = App.Settings;
            s.FavoritesBar = "always";
            foreach (var x in new[]
                     {
                         new[] { "YouTube", "https://www.youtube.com/" }, new[] { "Wikipedia", "https://www.wikipedia.org/" },
                         new[] { "GitHub", "https://github.com/" }, new[] { "ArtCore Browser", AppInfo.RepoUrl },
                     })
                App.Bookmarks.Add(x[0], x[1]);
            foreach (var t in w.Tabs.ToList()) if (t != w.Active) w.CloseTab(t);
            var sites = new[] { "https://en.wikipedia.org/wiki/Web_browser", AppInfo.RepoUrl, "https://www.wikipedia.org/", "https://example.com/" };
            foreach (var u in sites)
            {
                var t = w.AddTab(u);
                await Loaded(t, 25000);
            }
            foreach (var t in w.Tabs.Where(t => t.IsSettings || t.Url.StartsWith("file:")).ToList()) w.CloseTab(t);
            w.SetPinned(w.Tabs.First(t => t.Url.StartsWith(AppInfo.RepoUrl)), true);
            var nt = w.AddTab(null);
            await Loaded(nt);
            App.ApplySettingsEverywhere();

            await Shot(w, dir, "01-light-vertical-newtab.png");

            s.Theme = "dark";
            App.ApplyTheme();
            w.Activate(w.Tabs.First(t => t.Url.Contains("wikipedia.org/wiki")));
            await Shot(w, dir, "02-dark-vertical-page.png");

            w.OpenFlyout("menu", default(System.Text.Json.JsonElement));
            await Shot(w, dir, "03-dark-menu.png");
            w.Flyout.Hide();

            s.Theme = "light";
            s.VerticalTabs = false;
            App.ApplyTheme();
            w.Activate(w.Tabs.First(t => t.Url.StartsWith("https://example.com")));
            await Task.Delay(500);
            w.OpenFlyout("downloads", default(System.Text.Json.JsonElement));
            await Shot(w, dir, "04-light-horizontal-downloads.png");
            w.Flyout.Hide();

            s.Theme = "dark";
            App.ApplyTheme();
            w.Activate(nt);
            await Shot(w, dir, "05-dark-horizontal-newtab.png");

            s.VerticalTabs = true;
            s.Theme = "light";
            App.ApplyTheme();
            w.OpenSettings("adblock");
            await Loaded(w.Active!);
            await Shot(w, dir, "06-light-settings.png");

            w.OpenFlyout("favorites", default(System.Text.Json.JsonElement));
            await Shot(w, dir, "07-light-favorites.png");
            w.Flyout.Hide();

            var p = App.OpenWindow(true, null);
            p.WindowState = WindowState.Normal;
            p.Left = 0; p.Top = 0; p.Width = 1024; p.Height = 728;
            await Loaded(p.Active!);
            await Shot(p, dir, "08-private-window.png");
            p.Close();

            // 2.1: tab groups, the group menu, the reading view, the video panel, the address bar's menu
            s.Theme = "light";
            s.VerticalTabs = true;
            App.ApplyTheme();
            foreach (var t in w.Tabs.Where(t => t.IsSettings).ToList()) w.CloseTab(t);
            var wiki = w.Tabs.First(t => t.Url.Contains("wikipedia.org/wiki"));
            var portal = w.Tabs.First(t => t.Url.StartsWith("https://www.wikipedia.org"));
            var example = w.Tabs.First(t => t.Url.StartsWith("https://example.com"));
            var g1 = w.NewGroup(wiki, "Чтение");
            w.JoinGroup(portal, g1);
            var g2 = w.NewGroup(example, "Работа");
            w.Command("groupCmd", J(new { gid = g2.Id, cmd = "color", color = "green" }));
            w.Activate(wiki);
            await Shot(w, dir, "09-light-tab-groups.png");

            w.OpenFlyout("groupmenu", J(new { gid = g1.Id, rect = new { x = 70, y = 250, w = 0, h = 0 } }));
            await Shot(w, dir, "10-light-group-menu.png");
            w.Flyout.Hide();

            w.OpenFlyout("media", default(System.Text.Json.JsonElement));
            await Shot(w, dir, "11-light-video-panel.png");
            w.Flyout.Hide();

            s.ReaderTheme = "sepia";
            wiki.ToggleReader();
            await WaitFor(() => wiki.IsReader, 15000);
            await Loaded(wiki);
            await Shot(w, dir, "12-sepia-reading-view.png");
            wiki.ToggleReader();
            await WaitFor(() => !wiki.IsReader, 10000);
            await Loaded(wiki);

            await JsTrue(w.ShellView, "(function(){var i=document.getElementById('addrInput');i.focus();i.select();" +
                                      "var r=i.getBoundingClientRect();i.dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,clientX:r.left+180,clientY:r.top+r.height/2}));return true;})()");
            await Shot(w, dir, "13-light-address-menu.png");
            w.Suggest.Hide();

            s.Theme = "dark";
            s.VerticalTabs = false;
            App.ApplyTheme();
            App.ApplySettingsEverywhere();
            await Shot(w, dir, "14-dark-horizontal-groups.png");
            s.Theme = "light";
            s.VerticalTabs = true;
            App.ApplyTheme();
        }

        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hwnd, out Rect r);

        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left, Top, Right, Bottom; }

        static async Task Shot(Window w, string dir, string name)
        {
            App.BringToFront(w);
            await Task.Delay(2000);
            try
            {
                var hwnd = new WindowInteropHelper(w).Handle;
                GetWindowRect(hwnd, out var r);
                int width = r.Right - r.Left, height = r.Bottom - r.Top;
                System.Windows.Forms.Cursor.Position = new System.Drawing.Point(r.Right + 40, r.Bottom + 40);   // no tooltips in the picture
                using (var bmp = new System.Drawing.Bitmap(width, height))
                {
                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                        g.CopyFromScreen(r.Left, r.Top, 0, 0, new System.Drawing.Size(width, height));
                    bmp.Save(Path.Combine(dir, name), System.Drawing.Imaging.ImageFormat.Png);
                }
                Log.AppendLine("shot  " + name);
            }
            catch (Exception ex) { Log.AppendLine("shot failed " + name + ": " + ex.Message); }
        }
    }
}
