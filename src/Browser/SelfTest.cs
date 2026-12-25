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
using System.Text.Json;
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
            Program.Trace("check " + (cond ? "ok " : "FAIL ") + name);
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

        /// <summary>Looks at a spot of the page on the screen, as often as it can, while something runs: how many looks saw another colour.</summary>
        static async Task<(int changed, int total)> WatchPage(BrowserTab t, Func<Task> work)
        {
            var spot = t.View!.PointToScreen(new System.Drawing.Point(t.View.Width * 3 / 4, t.View.Height * 3 / 4));
            bool stop = false;
            var watch = Task.Run(() =>
            {
                int changed = 0, total = 0;
                int? first = null;
                using (var bmp = new System.Drawing.Bitmap(2, 2))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                    while (!System.Threading.Volatile.Read(ref stop))
                    {
                        g.CopyFromScreen(spot.X, spot.Y, 0, 0, bmp.Size);
                        int c = bmp.GetPixel(0, 0).ToArgb();
                        first ??= c;
                        total++;
                        if (c != first) changed++;
                    }
                return (changed, total);
            });
            await Task.Delay(200);
            await work();
            await Task.Delay(200);
            System.Threading.Volatile.Write(ref stop, true);
            return await watch;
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
            var watchdog = new DispatcherTimer { Interval = TimeSpan.FromMinutes(9) };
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

        /// <summary>--starttest: only the start of the browser, with its times, to %TEMP%\artcore_browser_starttest.txt (run several times
        /// in a row: from the second start on Windows and .NET know the program).</summary>
        public static async void StartOnly()
        {
            App.Settings.CheckUpdates = false;
            var w = App.OpenWindow(false, null);
            await WaitFor(() => Program.MarkOf("first page") > 0 && w.Flyout.PageReady && w.Suggest.PageReady, 30000);
            File.AppendAllText(Path.Combine(Path.GetTempPath(), "artcore_browser_starttest.txt"),
                string.Join(", ", Program.Marks.Select(m => m.Key + " " + m.Value)) + " | " + TaskStats.Processes().Sum(p => p.mb) + " MB" + Environment.NewLine);
            Environment.Exit(0);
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
            // 3.2: how long the start takes, how much memory the browser takes with one new tab, how soon the first menu is there
            Check("the menus' pages are loaded before the first click", await WaitFor(() => w.Flyout.PageReady && w.Suggest.PageReady, 15000));
            Log.AppendLine("      start, ms: " + string.Join(", ", Program.Marks.Select(m => m.Key + " " + m.Value)));
            Log.AppendLine("      memory: " + string.Join(", ", TaskStats.Processes().Select(x => x.name + " " + x.mb + " MB")));
            var first = Stopwatch.StartNew();
            w.OpenFlyout("menu", default(System.Text.Json.JsonElement));
            await JsTrue(w.Flyout.View, "document.querySelectorAll('#box .dropdown-item').length>5");
            Log.AppendLine("      first menu: " + first.ElapsedMilliseconds + " ms");
            Check("the first menu opens at once", first.ElapsedMilliseconds < 1500, first.ElapsedMilliseconds + " ms");
            w.Flyout.Hide();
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
            await V22(w, pageUrl);
            await V23(w, pageUrl);
            await V24(w, pageUrl);
            await V25(w, pageUrl);
            await V32(w, pageUrl);
            await V321(w, pageUrl);

            if (shotDir != null) await Screenshots(w, shotDir);
        }

        static System.Text.Json.JsonElement J(object o) => System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(o)).RootElement;

        // ------------------------------------------------------------------ 3.2.1: signing in through a small window

        static async Task V321(MainWindow w, string pageUrl)
        {
            foreach (var x in w.Tabs.Skip(1).ToList()) w.CloseTab(x);
            var tab = w.Tabs[0];
            w.Activate(tab);
            var dir = AppPaths.DataDir;
            File.WriteAllText(Path.Combine(dir, "signin.html"), "<!doctype html><meta charset='utf-8'><title>Site</title><script>addEventListener('message',function(e){document.title=e.data;});</script><h1>Site</h1>");
            File.WriteAllText(Path.Combine(dir, "account.html"), "<!doctype html><meta charset='utf-8'><title>Account</title><h1>Account</h1><script>setTimeout(function(){opener.postMessage('signed in','*');close();},2500);</script>");
            tab.Navigate(new Uri(Path.Combine(dir, "signin.html")).AbsoluteUri);
            await Loaded(tab);
            // 3.2.3: what lies under the page is not kept
            long whole = (long)(w.ShellView.ActualWidth * w.ShellView.ActualHeight * 4);
            Check("only the strips around the page are kept of the frame", await WaitFor(() => w.Frame.Strips == 4 && w.Frame.Bytes < whole * 6 / 10, 5000), w.Frame.Strips + " strips, " + w.Frame.Bytes / 1024 + " of " + whole / 1024 + " KB");

            // 3.2.2: a click into the page lets go of the address
            App.BringToFront(w);
            w.FocusAddress("");
            Check("the address is selected for typing", await JsTrue(w.ShellView, "document.activeElement.id==='addrInput'&&document.getElementById('addrInput').selectionEnd>0"));
            var mid = tab.View!.PointToScreen(new System.Drawing.Point(tab.View.Width / 2, tab.View.Height / 2));
            await RealClick(new System.Windows.Point(mid.X, mid.Y), false);
            Check("a click into the page: nothing is selected in the address", await JsTrue(w.ShellView,
                "(function(){var i=document.getElementById('addrInput');return document.activeElement!==i&&i.selectionStart===i.selectionEnd&&i.value.indexOf('signin.html')>0;})()", 4000),
                await Js(w.ShellView, "(function(){var i=document.getElementById('addrInput');return document.activeElement.id+' '+i.selectionStart+'-'+i.selectionEnd+' '+i.value;})()"));
            w.FocusAddress("");
            Check("and it can be selected again", await JsTrue(w.ShellView, "document.activeElement.id==='addrInput'&&document.getElementById('addrInput').selectionEnd>0"));
            w.FocusPage();
            Check("no FedCM: it takes this Chromium down", await JsTrue(tab.View, "isSecureContext && typeof IdentityCredential==='undefined'"), await Js(tab.View, "isSecureContext+' '+typeof IdentityCredential"));
            int tabs = w.Tabs.Count;
            await WebEnv.RunWithUserGesture(tab.View!, "window.__p=window.open('account.html','login','width=480,height=600');!!window.__p");
            Check("a sign-in opens a window, not a tab", await WaitFor(() => PopupWindows.Open == 1, 8000) && w.Tabs.Count == tabs, PopupWindows.Open + " " + w.Tabs.Count);
            await Task.Delay(1200);
            Check("the window has its page, the tab keeps its own", tab.DisplayTitle == "Site" && tab.Url.EndsWith("signin.html"), tab.DisplayTitle + " " + tab.Url);
            Check("the page hears from the window", await WaitFor(() => tab.DisplayTitle == "signed in", 10000), tab.DisplayTitle);
            Check("the window has closed itself, the browser is alive", await WaitFor(() => PopupWindows.Open == 0, 8000) && await JsTrue(tab.View, "window.__p.closed===true"), PopupWindows.Open);
            await WebEnv.RunWithUserGesture(tab.View!, "window.open('account.html','_blank')");
            Check("a page without a size still opens as a tab", await WaitFor(() => w.Tabs.Count == tabs + 1, 8000) && PopupWindows.Open == 0, w.Tabs.Count);
            foreach (var x in w.Tabs.Skip(1).ToList()) w.CloseTab(x);
            w.Activate(tab);
            await Task.Delay(300);
        }

        // ------------------------------------------------------------------ 3.2

        // an MPEG-4 Part 2 film of one second: no Chromium plays it, with or without H.264
        const string OddVideo = "AAAAHGZ0eXBpc29tAAACAGlzb21pc28ybXA0MQAAA0Ftb292AAAAbG12aGQAAAAAAAAAAAAAAAAAAAPoAAAAyAABAAABAAAAAAAAAAAAAAAAAQAAAAAAAAAAAAAAAAAAAAEAAAAAAAAAAAAAAAAAAEAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAACAAACa3RyYWsAAABcdGtoZAAAAAMAAAAAAAAAAAAAAAEAAAAAAAAAyAAAAAAAAAAAAAAAAAAAAAAAAQAAAAAAAAAAAAAAAAAAAAEAAAAAAAAAAAAAAAAAAEAAAAAAQAAAACQAAAAAACRlZHRzAAAAHGVsc3QAAAAAAAAAAQAAAMgAAAAAAAEAAAAAAeNtZGlhAAAAIG1kaGQAAAAAAAAAAAAAAAAAACgAAAAIAFXEAAAAAAAtaGRscgAAAAAAAAAAdmlkZQAAAAAAAAAAAAAAAFZpZGVvSGFuZGxlcgAAAAGObWluZgAAABR2bWhkAAAAAQAAAAAAAAAAAAAAJGRpbmYAAAAcZHJlZgAAAAAAAAABAAAADHVybCAAAAABAAABTnN0YmwAAADqc3RzZAAAAAAAAAABAAAA2m1wNHYAAAAAAAAAAQAAAAAAAAAAAAAAAAAAAAAAQAAkAEgAAABIAAAAAAAAAAETTGF2YzYwLjMxLjEwMiBtcGVnNAAAAAAAAAAAAAAAAAAY//8AAABgZXNkcwAAAAADgICATwABAASAgIBBIBEAAAAAAw1AAAA3oAWAgIAvAAABsAEAAAG1iRMAAAEAAAABIADEjYgALQIEBJRDAAABskxhdmM2MC4zMS4xMDIGgICAAQIAAAAQcGFzcAAAAAEAAAABAAAAFGJ0cnQAAAAAAAMNQAAAN6AAAAAYc3R0cwAAAAAAAAABAAAAAQAACAAAAAAcc3RzYwAAAAAAAAABAAAAAQAAAAEAAAABAAAAFHN0c3oAAAAAAAABZAAAAAEAAAAUc3RjbwAAAAAAAAABAAADbQAAAGJ1ZHRhAAAAWm1ldGEAAAAAAAAAIWhkbHIAAAAAAAAAAG1kaXJhcHBsAAAAAAAAAAAAAAAALWlsc3QAAAAlqXRvbwAAAB1kYXRhAAAAAQAAAABMYXZmNjAuMTYuMTAwAAAACGZyZWUAAAFsbWRhdAAAAbMAEAcAAAG2EYozhfHyv4iQZgOBwpZy3ttJzN3k4TiipVG2c2omu0Cd4oDKvY0haLmDX8gD4fAVAkDBOxhwFjYFD8gBZHwFQJAwTsGgr8IsQIyUHQMhQGEqn/Cz//I1G7nTfKeBq2cvScGNMzftFlBkCKkmoBlwMCB/AAClDSF8Ngz+l/iDBeEtqVyAmpv6i4NRMuT+XRr8QGgTWkWC01G6KhqCn+awXhKDA2XMwOAYajiQuZxT1QvwRRS0hwFhDyrNQ6LgkIAaziPRcEgKPx2mBUgw0CtoGWUlpIiXJ2sWhkTgwdqwYNWwcpfTxaCq9V7rdtR3sBgkDQc42NujQHVjYwpUkiJcnQAAxQzhfHSuB500CY8yBajIM3IInxQNA8J/4lwK8GCRjwtbBy+QDI+AqBIGCdjDgLGwKH5ACyPgKgSBgnZU09XkJD4+pON4GgYvYOAFfiYMMBwKZIUNgwUv";

        static System.Drawing.Bitmap Look(MainWindow w)
        {
            var b = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            var bmp = new System.Drawing.Bitmap(b.Width, b.Height);
            using (var g = System.Drawing.Graphics.FromImage(bmp)) g.CopyFromScreen(0, 0, 0, 0, bmp.Size);
            return bmp;
        }

        /// <summary>The panel stands whole on the screen and nothing in it is cut off (unless it scrolls).</summary>
        static async Task<string> Fits(MainWindow w, string kind, JsonElement m)
        {
            w.Flyout.Hide();
            await Task.Delay(400);
            var before = Look(w);
            w.OpenFlyout(kind, m);
            if (!await WaitFor(() => w.Flyout.IsOpen && w.Flyout.Kind == kind, 5000)) return kind + ": did not open";
            await Task.Delay(500);
            var r = await Js(w.Flyout.View, "(function(){var b=document.getElementById('box'),r=b.getBoundingClientRect(),o=[];" +
                "if(b.scrollHeight>b.clientHeight+1&&getComputedStyle(b).overflowY!=='auto')o.push('cut');if(r.bottom>innerHeight+1)o.push('box '+Math.round(r.bottom)+' of '+innerHeight);" +
                "b.querySelectorAll('.kbd').forEach(function(k){if(k.getBoundingClientRect().right>r.right+1)o.push('keys '+k.textContent);});" +
                "if(b.scrollHeight>b.clientHeight+1){b.scrollTop=99999;var a=b.querySelectorAll('.dropdown-item');if(a.length&&a[a.length-1].getBoundingClientRect().bottom>innerHeight)o.push('last item');b.scrollTop=0;}" +
                "return o.join('; ');})()");
            var v = (FrameworkElement)w.Flyout.View;
            var tl = v.PointToScreen(new System.Windows.Point(0, 0));
            var br = v.PointToScreen(new System.Windows.Point(v.ActualWidth, v.ActualHeight - 16));
            var scr = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            var res = r as string ?? "?";
            // really painted, not only there for the scripts
            using (var after = Look(w))
            {
                int differ = 0, all = 0;
                for (int x = (int)tl.X + 20; x < (int)br.X - 20 && x < after.Width; x += 3)
                    for (int y = (int)tl.Y + 6; y < (int)br.Y - 6 && y < after.Height; y += 3)
                        if (x >= 0 && y >= 0) { all++; if (before.GetPixel(x, y) != after.GetPixel(x, y)) differ++; }
                if (all == 0 || differ < 20) res += " not painted (" + differ + " of " + all + ")";
            }
            before.Dispose();
            if (tl.Y < scr.Top - 1 || br.Y > scr.Bottom + 1) res += " off the screen: " + tl.Y + "…" + br.Y + " of " + scr.Bottom;
            w.Flyout.Hide();
            return res.Length > 0 ? kind + ": " + res : "";
        }

        static async Task V32(MainWindow w, string pageUrl)
        {
            foreach (var x in w.Tabs.Skip(1).ToList()) w.CloseTab(x);
            var tab = w.Tabs[0];
            w.Activate(tab);
            tab.Navigate(pageUrl);
            await Loaded(tab);
            App.BringToFront(w);

            var bad = new System.Collections.Generic.List<string>();
            foreach (var k in new[] { "menu", "tabactions", "favorites", "history", "downloads", "site", "media", "translate", "capture", "reading", "profiles", "extensions", "nowplaying", "workspaces", "palette" })
                bad.Add(await Fits(w, k, default(JsonElement)));
            bad.Add(await Fits(w, "tabmenu", J(new { id = tab.Id, rect = new { x = 60, y = 200, w = 0, h = 0 } })));
            foreach (var y in new[] { 200, 690 })
            {
                w.Flyout.Hide();
                w.ShowPageMenu(tab, new PageMenuInfo { Screen = new System.Drawing.Point((int)w.Left + 400, (int)w.Top + y) });
                await WaitFor(() => w.Flyout.IsOpen, 3000);
                await Task.Delay(500);
                var v = (FrameworkElement)w.Flyout.View;
                var br = v.PointToScreen(new System.Windows.Point(0, v.ActualHeight - 16));
                var last = await Js(w.Flyout.View, "(function(){var b=document.getElementById('box'),a=b.querySelectorAll('.dropdown-item');return b.scrollHeight<=b.clientHeight+1&&a[a.length-1].getBoundingClientRect().bottom<=innerHeight;})()");
                if (!(last is bool lb && lb) || br.Y > System.Windows.Forms.Screen.PrimaryScreen.Bounds.Bottom + 1) bad.Add("pagemenu at " + y + ": bottom " + br.Y + " whole " + last);
            }
            w.Flyout.Hide();
            bad.RemoveAll(x => x.Length == 0);
            Check("every menu and panel is whole", bad.Count == 0, string.Join(" | ", bad));

            // the main menu: "More tools" and back, the user's own keys
            App.Settings.Hotkeys["history"] = "Ctrl+Alt+H";
            w.OpenFlyout("menu", default(JsonElement));
            await WaitFor(() => w.Flyout.IsOpen, 3000);
            Check("main menu shows the user's own keys", await JsTrue(w.Flyout.View, "document.querySelector('[data-k=history] .kbd').textContent==='Ctrl+Alt+H'", 3000));
            App.Settings.Hotkeys.Remove("history");
            Check("main menu: more tools", await JsTrue(w.Flyout.View, "(function(){var e=document.querySelector('[data-c=menuMore]');if(e)e.click();return !!document.querySelector('[data-c=devtools]')&&!!document.querySelector('[data-c=menuBack]');})()", 3000));
            w.Flyout.Hide();

            // the round corners of the page: no dark dots (WPF's focus frame) after the page got the keyboard
            w.OpenSettings("appearance");
            await Loaded(w.Active!);
            w.FocusPage();
            System.Windows.Forms.SendKeys.SendWait("{TAB}");
            await Task.Delay(700);
            var pr = await Js(w.ShellView, "(function(){var r=document.querySelector('.page').getBoundingClientRect();return r.left+','+r.top+','+r.right;})()") as string ?? "0,0,0";
            var n = pr.Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            int dots = 0;
            using (var bmp = new System.Drawing.Bitmap(9, 9))
            using (var g = System.Drawing.Graphics.FromImage(bmp))
                foreach (var cx in new[] { n[0] - 1, n[2] - 8 })
                {
                    var o = w.ShellView.PointToScreen(new System.Windows.Point(cx, n[1] - 1));
                    g.CopyFromScreen((int)o.X, (int)o.Y, 0, 0, bmp.Size);
                    for (int x = 0; x < 9; x++) for (int y = 0; y < 9; y++) if (bmp.GetPixel(x, y).GetBrightness() < 0.6) dots++;
                }
            Check("clean corners of the page", dots == 0, dots + " dark dots, page " + pr);
            w.CloseTab(w.Active!);

            // a video without a codec: the button in its place, a real click opens ArtCore Player
            var mp4 = Path.Combine(AppPaths.DataDir, "odd.mp4");
            File.WriteAllBytes(mp4, Convert.FromBase64String(OddVideo));
            var vp = Path.Combine(AppPaths.DataDir, "video.html");
            File.WriteAllText(vp, "<!doctype html><html lang='en'><head><meta charset='utf-8'><title>Film</title></head><body style='margin:0;font-family:sans-serif'>" +
                "<h2 style='margin:16px 24px'>Film</h2><div style='position:relative;margin:0 24px;width:560px'><video id='v' src='odd.mp4' controls width='560' height='315' style='background:#000'></video></div></body></html>", Encoding.UTF8);
            var fake = Path.Combine(AppPaths.DataDir, "fakeplayer2.bat");
            var got = Path.Combine(AppPaths.DataDir, "player-args2.txt");
            File.WriteAllText(fake, "@echo %~1> \"" + got + "\"\r\n");
            Environment.SetEnvironmentVariable("ARTCORE_PLAYER", fake);
            tab.Navigate(new Uri(vp).AbsoluteUri);
            await Loaded(tab);
            Check("ArtCore Player button in place of a video that can't play", await JsWait(tab, "document.querySelectorAll('.acb-nocodec').length===1&&document.querySelector('.acb-nocodec').getBoundingClientRect().width===560", 8000)
                  && tab.NoCodecShown, await Js(tab.View, "var v=document.getElementById('v');(v.error?v.error.code+' '+v.error.message:'no error')+' '+v.networkState"));
            App.BringToFront(w);
            await Task.Delay(600);
            var click = tab.View!.PointToScreen(new System.Drawing.Point((int)(304 * tab.View.DeviceDpi / 96.0), 0));
            var by = await Js(tab.View, "(function(){var r=document.getElementById('v').getBoundingClientRect();return Math.round((r.top+r.height/2+36)*devicePixelRatio);})()");
            await RealClick(new System.Windows.Point(click.X, click.Y + Convert.ToInt32(by)), false);
            Check("the button reaches the player command", await WaitFor(() => File.Exists(got) && File.ReadAllText(got).Contains("odd.mp4"), 6000), w.NoCodecAsked);
            Environment.SetEnvironmentVariable("ARTCORE_PLAYER", "");
            w.HideInfo();

            // a page without colours of its own stays black on white in the dark theme
            App.Settings.Theme = "dark";
            App.ApplyTheme();
            var plain = w.AddTab(pageUrl);
            await Loaded(plain);
            Check("a page without a background is white in the dark theme", await JsWait(plain, "getComputedStyle(document.documentElement).backgroundColor==='rgb(255, 255, 255)'", 4000));
            w.CloseTab(plain);
            App.Settings.Theme = "light";
            App.ApplyTheme();
            w.Activate(tab);

            // the switch for dark sites is in the main menu (the page itself is a file here, so it is off)
            w.OpenFlyout("menu", default(JsonElement));
            await WaitFor(() => w.Flyout.IsOpen, 3000);
            Check("dark mode for the site is in the main menu", await JsTrue(w.Flyout.View, "!!document.querySelector('[data-c=darkSite] input[type=checkbox]')", 3000));
            w.Flyout.Hide();

            // a black icon on the dark frame is turned light
            Check("a black site icon is seen in the dark theme", await JsTrue(w.ShellView,
                "(function(){if(!window.__acbLook){var c=document.createElement('canvas');c.width=c.height=16;var g=c.getContext('2d');g.beginPath();g.arc(8,8,6,0,7);g.fill();" +
                "var d=document.createElement('div');d.style.cssText='position:fixed;left:-99px';d.innerHTML=acb.icon(c.toDataURL(),'x','https://x.org',16);document.body.appendChild(d);window.__acbLook=d.firstChild;}" +
                "return window.__acbLook.dataset.look==='dark';})()", 4000));
            tab.Navigate(pageUrl);
            await Loaded(tab);
        }

        // ------------------------------------------------------------------ 2.5

        const string FormHtml =
            "<h2>Sign in</h2><form id='f1' action='#'><input name='email' id='e'><input name='login' id='u'><input type='password' id='p'><button type='button'>Go</button></form>" +
            "<form id='f2' action='#'><input autocomplete='cc-name' id='cn'><input autocomplete='cc-number' id='cc'><input autocomplete='cc-exp' id='cx'><input autocomplete='cc-csc' id='cv'></form>" +
            "<form id='f3' action='#'><input name='fullname' id='fn'><input type='password' autocomplete='new-password' id='np'><input type='password' id='np2' name='confirm'></form>" +
            "<form id='f4' action='#'><input name='city' id='ct'></form>";

        static async Task<bool> AutofillShows(MainWindow w, BrowserTab t, string id, string kind)
        {
            // the page gets the keyboard first (its last field reports itself then), the list of that field goes away
            if (w.Active == t) { App.BringToFront(w); w.FocusPage(); await Task.Delay(400); }
            w.HideAutofill();
            await Task.Delay(100);
            await JsTrue(t.View, "(function(){document.activeElement&&document.activeElement.blur();document.getElementById('" + id + "').focus();return true;})()");
            return await WaitFor(() => w.AutofillOpen && w.AutofillKind == kind, 4000);
        }

        static async Task V25(MainWindow w, string pageUrl)
        {
            foreach (var x in w.Tabs.Skip(1).ToList()) w.CloseTab(x);
            var tab = w.Tabs[0];
            w.Activate(tab);
            tab.Navigate("https://example.com/");
            await Loaded(tab);
            if (tab.Url.StartsWith("https://example.com"))
            {
                await Task.Delay(1500);
                await JsTrue(tab.View, "(function(){document.body.innerHTML=" + JsonSerializer.Serialize(FormHtml) + ";return true;})()");
                App.Passwords.Save("https://example.com/", "alice", "pw-alice");
                App.Passwords.Save("https://example.com/", "bob", "pw-bob");
                App.FormHistory.Add("city", "Pleven");
                var card = App.Cards.Save("4111111111111111", "IVAN PETROV", 12, 2029);

                // two accounts: the list under the field, pick the second
                Check("autofill list under the login field", await AutofillShows(w, tab, "u", "user") && w.AutofillCount >= 3, w.AutofillCount);
                w.AutofillCommand(JsonDocument.Parse("{\"i\":1}").RootElement);
                Check("the chosen account is filled in", await JsWait(tab, "document.getElementById('u').value==='bob'&&document.getElementById('p').value==='pw-bob'"));

                // what was typed before; the keyboard works the list
                Check("form history under the field", await AutofillShows(w, tab, "ct", "text"));
                await JsWait(tab, "window.__acbAfOpen===true", 3000);
                await JsTrue(tab.View, "(function(){document.getElementById('ct').dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowDown',bubbles:true,cancelable:true}));return true;})()");
                Check("arrow down marks a suggestion", await WaitFor(() => w.AutofillSelected == 0, 3000), w.AutofillSelected);
                await JsTrue(tab.View, "(function(){document.getElementById('ct').dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true,cancelable:true}));return true;})()");
                Check("arrow and Enter pick a suggestion", await JsWait(tab, "document.getElementById('ct').value==='Pleven'"));

                // a card (never the code)
                Check("card in the list", await AutofillShows(w, tab, "cc", "cc-number"));
                w.AutofillCommand(JsonDocument.Parse("{\"i\":0}").RootElement);
                Check("card filled in, CVC left empty", await JsWait(tab, "document.getElementById('cc').value==='4111111111111111'&&document.getElementById('cx').value==='12/29'" +
                                                                         "&&document.getElementById('cn').value==='IVAN PETROV'&&document.getElementById('cv').value===''"));

                // a strong password on a sign-up form
                Check("strong password offered", await AutofillShows(w, tab, "np", "newpassword"));
                w.AutofillCommand(JsonDocument.Parse("{\"i\":0}").RootElement);
                Check("strong password in both fields", await JsWait(tab, "document.getElementById('np').value.length===16&&document.getElementById('np2').value===document.getElementById('np').value"));

                // sent forms are remembered
                await JsTrue(tab.View, "(function(){document.getElementById('fn').value='Ivan Selftest';document.getElementById('f3').dispatchEvent(new Event('submit',{bubbles:true,cancelable:true}));return true;})()");
                Check("form history remembers what was sent", await WaitFor(() => App.FormHistory.Suggest("fullname", "Ivan").Contains("Ivan Selftest"), 3000));
                w.HideAutofill();
                await Task.Delay(500);
                w.HideInfo();

                App.Passwords.Remove(App.Passwords.Data.Logins.First(l => l.User == "alice").Id);
                App.Passwords.Remove(App.Passwords.Data.Logins.First(l => l.User == "bob").Id);
                App.Cards.Remove(card.Id);
            }
            else Program.Trace("autofill checks skipped: " + tab.Url);

            Check("kept sites for clearing at close", string.Join(",", ClearTools.KeepHosts("artcore-gangsta.eu, https://www.rutracker.org/\nlocalhost")) == "artcore-gangsta.eu,rutracker.org,localhost");

            // efficiency mode
            App.Settings.EfficiencyMode = "always";
            foreach (var x in App.Windows) x.SendState();
            Check("efficiency mode: leaf on the toolbar", MainWindow.EfficiencyActive && await JsTrue(w.ShellView, "!document.getElementById('bEff').classList.contains('d-none')", 3000));
            App.Settings.EfficiencyMode = "";
            foreach (var x in App.Windows) x.SendState();

            // workspaces: a window of its own, its tabs kept when it closes
            int wins = App.Windows.Count;
            w.NewWorkspace("Selftest area", false);
            var ws = App.Settings.Workspaces.LastOrDefault();
            var ww = App.Windows.FirstOrDefault(x => ws != null && x.WorkspaceId == ws.Id);
            Check("workspace opens a window", ws != null && ww != null && App.Windows.Count == wins + 1);
            if (ww != null && ws != null)
            {
                ww.AddTab("https://example.org/ws-test");
                await Task.Delay(800);
                ww.Close();
                await Task.Delay(800);
                Check("workspace keeps its tabs", ws.Tabs.Any(x => x.Url.Contains("example.org/ws-test")), string.Join(",", ws.Tabs.Select(x => x.Url)));
                w.OpenWorkspace(ws.Id);
                await Task.Delay(800);
                var again = App.Windows.FirstOrDefault(x => x.WorkspaceId == ws.Id);
                Check("workspace opens again with its tabs", again != null && again.Tabs.Any(x => x.PendingOrUrl().Contains("example.org/ws-test")));
                again?.Close();
                App.Settings.Workspaces.Remove(ws);
            }
            App.BringToFront(w);

            // passwords and cards of Chromium browsers on this computer (often none on a build server)
            foreach (var p in Importer.Profiles().Where(x => x.HasLogins))
            {
                try { var r = Importer.ChromiumPasswords(p); Program.Trace("import passwords " + p.Title + ": " + r.imported + " locked " + r.locked); }
                catch (Exception ex) { Program.Trace("import passwords " + p.Title + ": " + ex.Message); }
            }
            tab.Navigate(pageUrl);
            await Loaded(tab);
        }

        // ------------------------------------------------------------------ 2.4

        static async Task V24(MainWindow w, string pageUrl)
        {
            foreach (var x in w.Tabs.Skip(1).ToList()) w.CloseTab(x);
            var tab = w.Tabs[0];
            w.Activate(tab);

            await RealMouseTabDrag(w, pageUrl);

            // the browser's name in the User-Agent
            Check("User-Agent names ArtCore Browser", await JsTrue(tab.View, "/Chrome\\/\\d+\\.0\\.0\\.0 Safari\\/537\\.36 ArtCore\\/" + AppInfo.Version.Replace(".", "\\.") + "$/.test(navigator.userAgent)", 3000));

            // extensions: loaded at start; a tab in Chrome style runs the content script
            Check("extension installed", App.Settings.Extensions.Count == 1 && ExtensionManager.Loaded, App.Settings.Extensions.Count + " " + ExtensionManager.Loaded);
            ExtensionManager.ChromeStyle = true;
            var et = w.AddTab(pageUrl);
            ExtensionManager.ChromeStyle = false;
            await Loaded(et);
            await Task.Delay(1500);
            var ran = await JsWait(et, "document.documentElement.getAttribute('data-acb-ext')==='1'", 6000);
            Program.Trace("extension content script in Chrome style: " + ran);
            Check("extension runs in a Chrome-style tab", ran);
            Check("Chrome-style tab still talks to the browser", await JsWait(et, "typeof CefSharp!=='undefined'", 3000) && et.Title.Length > 0, et.Title);
            // our page menu in a Chrome-style tab (real mouse)
            {
                App.BringToFront(w);
                await Task.Delay(800);
                var v = et.View!;
                var c = v.PointToScreen(new System.Drawing.Point(v.Width / 3, v.Height / 2));
                await RealClick(new System.Windows.Point(c.X, c.Y), true);
                var pm = await WaitFor(() => w.Flyout.IsOpen && w.Flyout.Kind == "pagemenu", 4000);
                Program.Trace("page menu in Chrome style: " + pm);
                Check("page menu in a Chrome-style tab", pm);
                w.Flyout.Hide();
                // the keyboard shortcuts reach the browser from a Chrome-style page
                int n0 = w.Tabs.Count;
                v.Focus();
                await Task.Delay(300);
                System.Windows.Forms.SendKeys.SendWait("^t");
                var kb = await WaitFor(() => w.Tabs.Count == n0 + 1, 3000);
                Check("Ctrl+T from a Chrome-style page", kb, w.Tabs.Count + " tabs");
                if (kb) w.CloseTab(w.Active!);
            }
            w.CloseTab(et);
            w.Activate(tab);

            // address bar: @tabs, @history, @favorites
            var other = w.AddTab(pageUrl, false);
            await Task.Delay(500);
            var sc = w.ScopedFor("@");
            Check("address bar: scopes offered", sc.Count == 3 && sc.All(x => x.StartsWith("scope ")), string.Join(" | ", sc));
            var tabsFound = w.ScopedFor(Loc.Lang == "en" ? "@tabs" : "@вкладки");
            Check("address bar: @tabs finds the other tab", tabsFound.Any(x => x.StartsWith("tab acb-tab:0:" + other.Id)), string.Join(" | ", tabsFound));
            w.OpenSuggestion("acb-tab:0:" + other.Id);
            Check("switch to tab from the address bar", w.Active == other);
            App.Bookmarks.Add("Selftest favourite", "https://example.org/selftest-fav");
            Check("address bar: @favorites", w.ScopedFor("@f selftest").Any(x => x.Contains("selftest-fav")));
            w.Activate(tab);

            // dropping a link on the tab strip
            int before = w.Tabs.Count;
            w.DropOpen("https://example.org/dropped\r\n", other.Id);
            Check("link dropped on the strip opens a tab", w.Tabs.Count == before + 1 && w.Active!.PendingOrUrl().Contains("example.org/dropped")
                  && w.Tabs.IndexOf(w.Active!) == w.Tabs.IndexOf(other) - 1, w.Active!.PendingOrUrl());
            w.CloseTab(w.Active!);

            // tab preview
            w.Activate(other);
            await Loaded(other);
            await Task.Delay(800);
            // 3.1.3: taking the picture must not be seen: a coloured page is watched on the screen meanwhile
            await Js(other.View, "(function(){var d=document.createElement('div');d.id='acbflash';d.style.cssText='position:fixed;inset:0;background:#c0208a;z-index:2147483647';document.body.appendChild(d);return 1;})()");
            await Task.Delay(700);
            var seen = await WatchPage(other, async () =>
            {
                for (int i = 0; i < 10; i++) { await w.CaptureThumb(other); await Task.Delay(60); }
            });
            Check("tab preview: the page does not flash", seen.total > 20 && seen.changed == 0, seen.changed + " of " + seen.total + " looks differed");
            await Js(other.View, "(function(){document.getElementById('acbflash').remove();return 1;})()");
            await w.CaptureThumb(other);
            Check("tab preview picture", other.Thumb.StartsWith("data:image/jpeg;base64,") && other.Thumb.Length > 1000, other.Thumb.Length);
            w.Activate(tab);
            w.ShowTabPreview(other.Id, JsonDocument.Parse("{\"rect\":{\"x\":200,\"y\":40,\"w\":200,\"h\":0}}").RootElement);
            Check("tab preview shows", await WaitFor(() => w.Suggest.IsOpen && w.Suggest.Kind == "preview", 3000));
            w.HideTabPreview();

            // a tab into a new window and back, without reloading
            await JsTrue(other.View, "(function(){window.__acbMoved=1;return true;})()");
            var o = w.PointToScreen(new System.Windows.Point(w.ActualWidth / 2, w.ActualHeight - 60));
            SetCursorPos((int)o.X, (int)o.Y);
            w.TearOff(other.Id, 0, 0);
            await Task.Delay(1500);
            var w2 = App.Windows.FirstOrDefault(x => x != w && x.Tabs.Contains(other));
            Check("tab torn off into a new window", w2 != null && !w.Tabs.Contains(other) && w2.Tabs.Count == 1 && other.Window == w2, App.Windows.Count);
            if (w2 != null)
            {
                Check("the page moved without reloading", await JsTrue(other.View, "window.__acbMoved===1", 3000));
                w2.MoveTabTo(other, w);
                await Task.Delay(1500);
                Check("tab moved back, its window closed", w.Tabs.Contains(other) && !App.Windows.Contains(w2) && await JsTrue(other.View, "window.__acbMoved===1", 3000));
            }
            App.BringToFront(w);

            // group by site, freeze
            var a1 = w.AddTab("https://example.com/?a", false);
            var a2 = w.AddTab("https://example.com/?b", false);
            await Task.Delay(500);
            int made = w.GroupBySite();
            Check("group by site", made >= 1 && a1.Group != null && a1.Group == a2.Group && a1.Group.Title == "example.com", a1.Group?.Title);
            if (a1.Group != null)
            {
                a1.EnsureCreated();
                a2.EnsureCreated();
                await Task.Delay(2500);
                w.FreezeGroup(a1.Group);
                Check("frozen group sleeps", a1.Asleep && a2.Asleep);
            }
            w.CloseTab(a1);
            w.CloseTab(a2);
            w.CloseTab(other);

            // always on top
            w.ToggleTopmost();
            Check("always on top", w.Topmost);
            w.ToggleTopmost();
            Check("always on top off", !w.Topmost);

            // toolbar buttons, accent colour
            var s = App.Settings;
            Toolbar.SetMode(s, "capture", "show");
            Toolbar.Move(s, "capture", -1);
            s.AccentColor = "#d13438";
            App.ApplyTheme();
            Check("toolbar button shown", await JsTrue(w.ShellView, "!document.getElementById('bCap').classList.contains('d-none')", 4000));
            Check("accent colour in the shell", await JsTrue(w.ShellView, "getComputedStyle(document.documentElement).getPropertyValue('--bs-primary').indexOf('209')>=0", 4000));
            Toolbar.Reset(s);
            s.AccentColor = "";
            App.ApplyTheme();
            Check("toolbar back to normal", await JsTrue(w.ShellView, "document.getElementById('bCap').classList.contains('d-none')", 4000));

            // new tab background (own picture)
            var png = Path.Combine(AppPaths.DataDir, "bg-test.png");
            using (var bmp = new System.Drawing.Bitmap(64, 36))
            {
                using (var g = System.Drawing.Graphics.FromImage(bmp)) g.Clear(System.Drawing.Color.SteelBlue);
                bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
            }
            s.NewTabImage = png;
            s.NewTabBackground = "image";
            var nt = w.AddTab(null);
            await Loaded(nt);
            Check("new tab background picture", await JsWait(nt, "document.body.classList.contains('has-bg')&&getComputedStyle(document.body).backgroundImage.indexOf('newtab/bg')>=0", 6000));
            s.NewTabBackground = "";
            w.CloseTab(nt);

            // hide an element on a page (needs the network)
            w.Activate(tab);
            tab.Navigate("https://example.com/");
            await Loaded(tab);
            if (tab.Url.StartsWith("https://example.com"))
            {
                var rulesBefore = FilterLists.LoadCustomRules();
                await Task.Delay(4000);      // the page settles (it may report itself once more)
                w.PickElement(tab);
                await Task.Delay(500);
                await JsTrue(tab.View, "(function(){var p=document.querySelector('h1,p,a,div');if(!p)return false;window.__acbTarget=p;p.dispatchEvent(new MouseEvent('mousemove',{bubbles:true,clientX:p.getBoundingClientRect().left+5,clientY:p.getBoundingClientRect().top+5}));" +
                                       "p.dispatchEvent(new MouseEvent('click',{bubbles:true,cancelable:true}));return true;})()");
                Check("element hidden by a site rule", await WaitFor(() => FilterLists.LoadCustomRules().Contains("example.com##"), 4000) && await JsTrue(tab.View, "getComputedStyle(window.__acbTarget).display==='none'", 3000),
                      FilterLists.LoadCustomRules());
                FilterLists.SaveCustomRules(rulesBefore);
                WebEnv.RebuildFilters();
                Check("blocker statistics count", App.AdStats.Data.Total >= 0);
            }
            tab.Navigate(pageUrl);
            await Loaded(tab);
        }

        // ------------------------------------------------------------------ 2.3

        static async Task V23(MainWindow w, string pageUrl)
        {
            var s = App.Settings;
            foreach (var x in w.Tabs.Skip(1).ToList()) w.CloseTab(x);
            var tab = w.Tabs[0];
            w.Activate(tab);

            // a form page: password generator, address filling
            var form = Path.Combine(AppPaths.DataDir, "form.html");
            File.WriteAllText(form, "<!doctype html><html lang='en'><head><meta charset='utf-8'><title>Form</title></head><body><form>" +
                "<input name='fullname' id='n'><input type='email' name='email' id='e'><input name='city' id='c'>" +
                "<input type='password' name='password' id='p'><input type='password' name='password_confirm' id='p2'></form></body></html>", Encoding.UTF8);
            tab.Navigate(new Uri(form).AbsoluteUri);
            await Loaded(tab);

            // the page's own menu
            w.ShowPageMenu(tab, new PageMenuInfo { Screen = new System.Drawing.Point((int)w.Left + 300, (int)w.Top + 300) });
            Check("page menu", await WaitFor(() => w.Flyout.IsOpen && w.Flyout.Kind == "pagemenu", 5000), w.Flyout.Kind);
            w.Command("pm", J(new { cmd = "addReading" }));
            Check("added to reading list", App.Reading.Has(tab.DisplayUrl));
            App.Reading.Remove(App.Reading.Data.Items.First().Id);

            await JsTrue(tab.View, "(function(){document.getElementById('p').focus();return true;})()");
            w.Command("pm", J(new { cmd = "genPassword" }));
            Check("strong password filled in", await JsWait(tab, "document.getElementById('p').value.length===16&&document.getElementById('p2').value===document.getElementById('p').value"));
            s.Addresses.Clear();
            s.Addresses.Add(new AddressProfile { Id = "a1", Name = "Ivan Petrov", Email = "ivan@example.com", City = "Pleven" });
            await JsTrue(tab.View, "(function(){document.getElementById('n').focus();return true;})()");
            w.Command("pm", J(new { cmd = "autofill", arg = "a1" }));
            Check("address filled in", await JsWait(tab, "document.getElementById('n').value==='Ivan Petrov'&&document.getElementById('e').value==='ivan@example.com'&&document.getElementById('c').value==='Pleven'"));
            s.Addresses.Clear();

            // saving the page, print preview
            var mht = Path.Combine(AppPaths.DataDir, "page.mhtml");
            var pdf = Path.Combine(AppPaths.DataDir, "page.pdf");
            await MainWindow.SavePageTo(tab, mht, "mhtml");
            await MainWindow.SavePageTo(tab, pdf, "pdf");
            Check("page saved as MHTML and PDF", File.Exists(mht) && File.ReadAllText(mht).Contains("MIME") && File.Exists(pdf) && new FileInfo(pdf).Length > 1000);

            // split screen
            w.ToggleSplit();
            var right = w.Active!;
            Check("split screen", w.InSplit(tab) && w.InSplit(right) && tab.View!.Visible && right.View!.Visible && tab.View.Right < right.View.Left + 10,
                  tab.View?.Bounds + " | " + right.View?.Bounds);
            w.Activate(tab);
            Check("both halves stay", right.View!.Visible && tab.View!.Visible);
            w.ToggleSplit();
            Check("split ended", !w.InSplit(tab) && !right.View!.Visible);
            w.CloseTab(right);

            // side panel with notes
            w.OpenSideApp("artcore://ui/notes.html");
            Check("side panel", await WaitFor(() => w.SidebarOpen, 3000));
            await Task.Delay(1500);
            w.CloseSidebar();
            Check("side panel closed", !w.SidebarOpen);

            // command palette, keyword search, gestures, shortcuts
            w.OpenFlyout("palette", default(System.Text.Json.JsonElement));
            Check("command palette", await WaitFor(() => w.Flyout.IsOpen && w.Flyout.Kind == "palette", 5000));
            w.Flyout.Hide();
            var kw = SearchKeywords.Expand("w test", s.KeywordList());
            Check("search keyword", kw != null && kw.Value.url.Contains("wikipedia.org/w/index.php?search=test"));
            int before = w.Tabs.Count;
            w.RunGesture(tab, "U");
            Check("gesture: new tab", w.Tabs.Count == before + 1);
            w.CloseTab(w.Active!);
            s.Hotkeys["palette"] = "Ctrl+Shift+P";
            Check("own shortcut", Shortcuts.Find(System.Windows.Forms.Keys.P, true, true, false, true) == "palette"
                  && Shortcuts.Find(System.Windows.Forms.Keys.Q, true, false, false, true) == null
                  && Shortcuts.Find(System.Windows.Forms.Keys.S, true, false, false, true) == "savePage");
            s.Hotkeys.Clear();

            // pages: history, task manager
            w.ExtraCommand("historyPage");
            var hp = w.Active!;
            await Loaded(hp);
            Check("history page", await JsWait(hp, "window.__acbReady===true&&document.querySelectorAll('.row-h').length>0"), hp.Url);
            w.CloseTab(hp);
            w.OpenTaskManager();
            var tm = w.Active!;
            await Loaded(tm);
            Check("task manager", await JsWait(tm, "window.__acbReady===true&&document.querySelectorAll('#rows tr').length>=2", 12000), tm.Url);
            w.CloseTab(tm);

            // site settings: zoom remembered, dark mode, HTTPS-only (needs the network)
            w.Activate(tab);
            tab.Navigate("https://example.com/");
            await Loaded(tab);
            if (tab.Url.StartsWith("https://example.com"))
            {
                w.ZoomStep(1);
                Check("zoom remembered for the site", App.Sites.Zoom("example.com") == 110, App.Sites.Zoom("example.com"));
                w.ToggleDarkSite(tab);
                Check("dark mode for the site", await JsWait(tab, "!!document.getElementById('acb-dark')") && App.Sites.Find("example.com")?.DarkMode == "on");
                App.Sites.Reset("example.com");
                tab.SetZoom(100);
                s.HttpsOnly = true;
                tab.Navigate("http://example.com/");
                await Loaded(tab);
                Check("HTTPS-only", tab.Url.StartsWith("https://example.com"), tab.Url);
                s.HttpsOnly = false;
            }
            else Program.Trace("network checks skipped: " + tab.Url);
            App.Sites.Set("example.org", "Camera", "block");
            Check("site permission saved", App.Sites.Get("www.example.org", "Camera") == "block");
            App.Sites.Reset("example.org");

            // DNS over HTTPS / proxy preferences (logged: what this Chromium accepts)
            s.DnsOverHttps = "automatic";
            var netDone = new TaskCompletionSource<string>();
            SitePolicy.ApplyNetwork(r => netDone.TrySetResult(r));
            var netRes = await Task.WhenAny(netDone.Task, Task.Delay(5000)) == netDone.Task ? netDone.Task.Result : "timeout";
            Program.Trace("network preferences: " + (netRes.Length == 0 ? "all applied" : netRes));
            Check("proxy and spelling applied", !netRes.Contains("proxy") && !netRes.Contains("spell"), netRes);
            s.DnsOverHttps = "";
            SitePolicy.ApplyNetwork();

            // the screenshot through the real buttons: "…" menu → Screenshot → Visible part; page menu → Screenshot → Whole page
            {
                var before0 = Capture.LastFile;
                w.OpenFlyout("menu", default(System.Text.Json.JsonElement));
                await WaitFor(() => w.Flyout.IsOpen && w.Flyout.Kind == "menu", 5000);
                await Task.Delay(600);
                var c1 = await JsTrue(w.Flyout.View, "(function(){var e=document.querySelector('[data-k=capture]');if(!e)return false;e.click();return true;})()", 4000);
                var open1 = await WaitFor(() => w.Flyout.IsOpen && w.Flyout.Kind == "capture", 4000);
                Program.Trace("capture via menu: clicked=" + c1 + " kind=" + w.Flyout.Kind + " open=" + w.Flyout.IsOpen);
                await Task.Delay(600);
                var c2 = await JsTrue(w.Flyout.View, "(function(){var e=document.querySelector('[data-mode=visible]');if(!e||e.classList.contains('disabled'))return false;e.click();return true;})()", 4000);
                Check("screenshot from the … menu", open1 && c2 && await WaitFor(() => Capture.LastFile != before0 && File.Exists(Capture.LastFile), 8000),
                      "open=" + open1 + " item=" + c2 + " file=" + Capture.LastFile);
                var before1 = Capture.LastFile;
                w.ShowPageMenu(tab, new PageMenuInfo { Screen = new System.Drawing.Point((int)w.Left + 300, (int)w.Top + 300) });
                await WaitFor(() => w.Flyout.IsOpen && w.Flyout.Kind == "pagemenu", 5000);
                await Task.Delay(600);
                var c3 = await JsTrue(w.Flyout.View, "(function(){var e=document.querySelector('[data-cmd=capture]');if(!e)return false;e.click();return true;})()", 4000);
                var open2 = await WaitFor(() => w.Flyout.IsOpen && w.Flyout.Kind == "capture", 4000);
                await Task.Delay(600);
                var c4 = await JsTrue(w.Flyout.View, "(function(){var e=document.querySelector('[data-mode=full]');if(!e||e.classList.contains('disabled'))return false;e.click();return true;})()", 4000);
                Check("screenshot from the page menu", c3 && open2 && c4 && await WaitFor(() => Capture.LastFile != before1 && File.Exists(Capture.LastFile), 10000),
                      "clicked=" + c3 + " open=" + open2 + " item=" + c4 + " file=" + Capture.LastFile);
                w.Flyout.Hide();

                // area: the menu item, then a drag with the mouse on the page
                var before2 = Capture.LastFile;
                w.OpenFlyout("capture", default(System.Text.Json.JsonElement));
                await WaitFor(() => w.Flyout.IsOpen && w.Flyout.Kind == "capture", 4000);
                await Task.Delay(600);
                var c5 = await JsTrue(w.Flyout.View, "(function(){var e=document.querySelector('[data-mode=area]');if(!e||e.classList.contains('disabled'))return false;e.click();return true;})()", 4000);
                var overlay = await JsWait(tab, "window.__acbShot===1", 4000);
                var host = tab.View!.GetBrowserHost();
                host.SendMouseMoveEvent(40, 40, false, CefEventFlags.None);
                host.SendMouseClickEvent(40, 40, MouseButtonType.Left, false, 1, CefEventFlags.None);
                for (int i = 1; i <= 10; i++) { host.SendMouseMoveEvent(40 + i * 20, 40 + i * 12, false, CefEventFlags.LeftMouseButton); await Task.Delay(30); }
                host.SendMouseClickEvent(240, 160, MouseButtonType.Left, true, 1, CefEventFlags.None);
                Check("screenshot of an area", c5 && overlay && await WaitFor(() => Capture.LastFile != before2 && File.Exists(Capture.LastFile), 8000),
                      "item=" + c5 + " overlay=" + overlay + " file=" + Capture.LastFile);
            }

            // the page menu with the real mouse (2.3.3): right-click on the page, click an item
            await RealMousePageMenu(w, tab);

            // a favorites-bar folder: subfolders open (2.3.1)
            var bf = App.Bookmarks.AddFolder("Selftest bar folder", App.Bookmarks.Bar);
            var sub = App.Bookmarks.AddFolder("Selftest subfolder", bf);
            App.Bookmarks.Add("Inside", "https://example.org/inside", sub);
            w.OpenFlyout("folder", J(new { id = bf.Id }));
            Check("bar folder menu", await WaitFor(() => w.Flyout.IsOpen && w.Flyout.Kind == "folder", 5000));
            await Task.Delay(800);
            await JsTrue(w.Flyout.View, "(function(){var r=document.querySelector('[data-c=toggleFolder]');if(!r)return false;r.click();return true;})()", 4000);
            Check("subfolder opens in the bar folder menu", await JsTrue(w.Flyout.View, "document.body.innerText.indexOf('Inside')>=0", 4000));
            w.Flyout.Hide();
            App.Bookmarks.Remove(bf);

            // read aloud (voices of the machine; a server may have no sound device)
            Program.Trace("voices: " + string.Join(", ", ReadAloud.Voices().Select(v => v.name)));
            ReadAloud.Start(w, tab, "test");
            await Task.Delay(500);
            ReadAloud.Stop();
            Check("read aloud stops", !ReadAloud.Speaking);
            tab.Navigate(pageUrl);
            await Loaded(tab);
        }

        static async Task<bool> JsWait(BrowserTab t, string js, int ms = 6000)
        {
            var end = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < end)
            {
                if (t.View != null && await JsTrue(t.View, js)) return true;
                await Task.Delay(250);
            }
            return false;
        }

        // ------------------------------------------------------------------ 2.2

        static void Sql(string file, params string[] commands)
        {
            using (var c = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + file + ";Pooling=False"))
            {
                c.Open();
                foreach (var sql in commands)
                    using (var cmd = c.CreateCommand()) { cmd.CommandText = sql; cmd.ExecuteNonQuery(); }
            }
        }

        static async Task V22(MainWindow w, string pageUrl)
        {
            foreach (var x in w.Tabs.Skip(1).ToList()) w.CloseTab(x);
            var tab = w.Tabs[0];
            w.Activate(tab);

            // sleeping tabs
            var t2 = w.AddTab(pageUrl, true, tab);
            await Loaded(t2);
            w.Activate(tab);
            int slept = w.SleepIdleTabs(true);
            Check("tab put to sleep", slept >= 1 && t2.Asleep && t2.View == null && !tab.Asleep);
            Check("sleeping tab drawn", await JsTrue(w.ShellView, "document.querySelectorAll('.vtab.asleep').length===1"));
            w.Activate(t2);
            await Loaded(t2);
            Check("sleeping tab wakes up", !t2.Asleep && t2.View != null && t2.Url == pageUrl, t2.Url);

            // duplicates, tab sets
            w.AddTab(pageUrl, false, t2);
            w.AddTab(pageUrl + "#again", false, t2);
            int closed = w.CloseDuplicates();
            Check("duplicate tabs closed", closed == 2 && w.Tabs.Count(x => x.DisplayUrl.StartsWith(pageUrl)) == 1, closed);
            var set = w.SaveTabSet("Selftest set");
            w.OpenTabSet(set.Id);
            var sw = App.Windows.Last();
            Check("tab set opens in a new window", sw != w && sw.Tabs.Count == w.Tabs.Count, sw.Tabs.Count + " / " + w.Tabs.Count);
            sw.Close();
            App.TabSets.Remove(set.Id);
            w.Activate(tab);

            // import: a Chromium profile (favorites + history), a Firefox profile, passwords from CSV
            var dir = Path.Combine(AppPaths.DataDir, "import");
            var chrome = Path.Combine(dir, "Chrome", "Default");
            var fox = Path.Combine(dir, "Firefox", "x.default-release");
            Directory.CreateDirectory(chrome);
            Directory.CreateDirectory(fox);
            File.WriteAllText(Path.Combine(chrome, "Bookmarks"),
                "{\"roots\":{\"bookmark_bar\":{\"children\":[{\"type\":\"url\",\"name\":\"Chrome fav\",\"url\":\"https://selftest.artcore.invalid/chrome\"}]}}}");
            long chromeNow = (DateTime.UtcNow - new DateTime(1601, 1, 1, 0, 0, 0, DateTimeKind.Utc)).Ticks / 10;
            Sql(Path.Combine(chrome, "History"),
                "CREATE TABLE urls(id INTEGER PRIMARY KEY, url TEXT, title TEXT, visit_count INTEGER, typed_count INTEGER, last_visit_time INTEGER, hidden INTEGER)",
                "INSERT INTO urls(url,title,visit_count,typed_count,last_visit_time,hidden) VALUES('https://selftest.artcore.invalid/chrome-history','From Chrome',3,0," + chromeNow + ",0)");
            long foxNow = (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).Ticks / 10;
            Sql(Path.Combine(fox, "places.sqlite"),
                "CREATE TABLE moz_places(id INTEGER PRIMARY KEY, url TEXT, title TEXT, visit_count INTEGER, hidden INTEGER, last_visit_date INTEGER)",
                "CREATE TABLE moz_bookmarks(id INTEGER PRIMARY KEY, type INTEGER, fk INTEGER, parent INTEGER, position INTEGER, title TEXT, guid TEXT)",
                "INSERT INTO moz_places VALUES(1,'https://selftest.artcore.invalid/firefox','Fox',2,0," + foxNow + ")",
                "INSERT INTO moz_bookmarks VALUES(1,2,NULL,0,0,'','root________')",
                "INSERT INTO moz_bookmarks VALUES(3,2,NULL,1,1,'toolbar','toolbar_____')",
                "INSERT INTO moz_bookmarks VALUES(10,1,1,3,0,'Firefox fav','abcdefabcdef')");
            var pc = new BrowserProfile { Id = "Chrome|Default", Browser = "Google Chrome", Dir = chrome };
            var pf = new BrowserProfile { Id = "Firefox|x", Browser = "Firefox", Firefox = true, Dir = fox };
            int favC = Importer.Favorites(pc), histC = Importer.History(pc), favF = Importer.Favorites(pf), histF = Importer.History(pf);
            Check("import from Chrome", favC == 1 && histC == 1 && App.Bookmarks.IsBookmarked("https://selftest.artcore.invalid/chrome")
                  && App.History.Get("https://selftest.artcore.invalid/chrome-history") != null, favC + " " + histC);
            Check("import from Firefox", favF == 1 && histF == 1 && App.Bookmarks.IsBookmarked("https://selftest.artcore.invalid/firefox"), favF + " " + histF);
            Check("import again doubles nothing", Importer.Favorites(pc) == 0);
            var csv = Path.Combine(dir, "passwords.csv");
            File.WriteAllText(csv, "name,url,username,password\nselftest,https://selftest.artcore.invalid/login,ruff,csv-secret\n");
            int pw = Importer.Passwords(csv);
            var got = App.Passwords.For("https://selftest.artcore.invalid/");
            Check("passwords from CSV", pw == 1 && got.Count == 1 && App.Passwords.Reveal(got[0]) == "csv-secret", pw);
            App.Passwords.Remove(got.FirstOrDefault()?.Id ?? "");
            foreach (var u in new[] { "https://selftest.artcore.invalid/chrome", "https://selftest.artcore.invalid/firefox" }) App.Bookmarks.RemoveUrl(u);
            foreach (var f in App.Bookmarks.Bar.Children!.Where(c => c.IsFolder && c.Children!.Count == 0).ToList()) App.Bookmarks.Remove(f);
        }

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
            await WaitFor(() => w.Active != tab, 10000);
            var src = w.Active!;
            await Loaded(src);
            Check("page source in a tab", src.IsSource && src.DisplayUrl == "view-source:" + pageUrl &&
                  await JsTrue(src.View, "window.__acbReady===true&&document.querySelectorAll('#code .l').length>3&&document.body.innerText.indexOf('selftest-ad')>=0"),
                  src.Url);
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
            SyncService.Init();                                          // follows the changes from here on, as in a real start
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

            // 3.3: history and tabs, in a file of their own
            var visits = Path.Combine(SyncService.Dir, VisitsFile.FileName(Environment.MachineName));
            Check("history and tabs written", File.Exists(visits), SyncService.Error);
            var mine = VisitsFile.Read(File.ReadAllBytes(visits), "selftest-passphrase");
            Check("they hold this PC's own", mine.History != null && mine.Windows != null);
            var hist = new HistoryStore();
            hist.AddVisit("https://selftest.artcore.invalid/from-other-pc", "Visited on the other PC");
            File.WriteAllBytes(Path.Combine(SyncService.Dir, "OTHER-PC" + VisitsFile.Extension), OtherPcFile(hist));
            await SyncService.RunAsync(false);
            Check("history synced from another PC", App.History.Get("https://selftest.artcore.invalid/from-other-pc") != null, SyncService.Error);
            w.OpenFlyout("tabactions", J(new { rect = new { x = 4, y = 4, w = 34, h = 34 } }));
            Check("tabs of the other PC in the tabs menu", await JsTrue(w.Flyout.View, "!!document.querySelector('[data-c=\"remotePc\"]')", 5000));
            await Js(w.Flyout.View, "document.querySelector('[data-c=\"remotePc\"]').click()");
            Check("they unfold", await JsTrue(w.Flyout.View, "document.querySelectorAll('#remoteTabs [data-c=\"open\"]').length===2", 3000));
            int tabsBefore = w.Tabs.Count;
            await Js(w.Flyout.View, "document.querySelector('[data-cmd=\"openRemote\"]').click()");
            Check("all of them open", await WaitFor(() => w.Tabs.Count == tabsBefore + 2, 5000), w.Tabs.Count + " after " + tabsBefore);
            foreach (var x in w.Tabs.Where(x => x.DisplayUrl.Contains("selftest.artcore.invalid/other-tab")).ToList()) w.CloseTab(x);
            App.History.Remove("https://selftest.artcore.invalid/from-other-pc");
            var removedHash = HistoryStore.Hash("https://selftest.artcore.invalid/from-other-pc");
            Check("the removal goes to the other PCs by itself in a few seconds", await WaitFor(() =>
            {
                try { return VisitsFile.Read(File.ReadAllBytes(visits), "selftest-passphrase").History?.Deleted?.ContainsKey(removedHash) == true; }
                catch (IOException) { return false; }
            }, 20000), SyncService.Error);
            SyncService.RemoveVisits();
            Check("turned off: the history doesn't stay in the folder", !File.Exists(visits));

            s.SyncFolder = "";
            SyncService.SetPassphrase("");
            App.Bookmarks.RemoveUrl("https://selftest.artcore.invalid/other-pc");
        }

        /// <summary>What a second PC would put into the sync folder: its history and two open tabs.</summary>
        static byte[] OtherPcFile(HistoryStore? hist)
        {
            var win = new SessionWindow();
            win.Tabs.Add(new SessionTab { Url = "https://selftest.artcore.invalid/other-tab-1", Title = "Вкладка с ноутбука" });
            win.Tabs.Add(new SessionTab { Url = "https://selftest.artcore.invalid/other-tab-2", Title = "Ещё одна вкладка" });
            return VisitsFile.Write(new SyncVisits { Machine = "NOUTBUK", Written = DateTime.UtcNow, History = hist?.ForSync(),
                                                     Windows = new System.Collections.Generic.List<SessionWindow> { win } }, "selftest-passphrase");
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

            // 2.2: the tabs panel (search, sleeping tabs, sets), the source view
            App.ApplySettingsEverywhere();
            w.Activate(wiki);
            w.SleepIdleTabs(true);
            App.TabSets.Add("Вечерний YouTube", w.Snapshot());
            App.TabSets.Add("Работа — трекер", w.Snapshot());
            w.OpenFlyout("tabactions", J(new { rect = new { x = 4, y = 4, w = 34, h = 34 } }));
            await Shot(w, dir, "15-light-tabs-panel.png");
            w.Flyout.Hide();
            var syncDir = Path.Combine(AppPaths.DataDir, "SyncShots");
            Directory.CreateDirectory(Path.Combine(syncDir, SyncEngine.FolderName));
            App.Settings.SyncFolder = syncDir;
            SyncService.SetPassphrase("selftest-passphrase");
            File.WriteAllBytes(Path.Combine(SyncService.Dir, "NOUTBUK" + VisitsFile.Extension), OtherPcFile(null));
            await SyncService.RunAsync(true);
            w.OpenFlyout("tabactions", J(new { rect = new { x = 4, y = 4, w = 34, h = 34 } }));
            await JsTrue(w.Flyout.View, "!!document.querySelector('[data-c=\"remotePc\"]')", 5000);
            await Js(w.Flyout.View, "document.querySelector('[data-c=\"remotePc\"]').click()");
            await Task.Delay(300);
            await Shot(w, dir, "42-light-other-pcs.png");
            w.Flyout.Hide();
            w.OpenSettings("sync");
            await Task.Delay(1500);
            await Shot(w, dir, "43-light-settings-sync.png");
            App.Settings.SyncFolder = "";
            SyncService.SetPassphrase("");
            w.ViewSource(example);
            await WaitFor(() => w.Active != null && w.Active.IsSource, 10000);
            await Loaded(w.Active!);
            await Shot(w, dir, "16-light-source-view.png");

            // 2.3: the page menu, split screen, side panel, site permissions, palette, history page, task manager, security settings
            foreach (var x in w.Tabs.Where(x => x.IsSource).ToList()) w.CloseTab(x);
            w.Activate(wiki);
            await Loaded(wiki);
            var c = w.PointToScreen(new System.Windows.Point(w.ActualWidth * 0.55, w.ActualHeight * 0.42));
            w.ShowPageMenu(wiki, new PageMenuInfo { Screen = new System.Drawing.Point((int)c.X, (int)c.Y) });
            await Shot(w, dir, "17-light-page-menu.png");
            w.Flyout.Hide();

            w.OpenSplit("https://example.com/");
            await Task.Delay(2500);
            await Shot(w, dir, "18-light-split-screen.png");
            var half = w.SplitOther(wiki);
            w.EndSplit();
            if (half != null) w.CloseTab(half);
            w.Activate(wiki);

            w.OpenSideApp("artcore://ui/notes.html");
            await Task.Delay(1500);
            App.Sites.Set("en.wikipedia.org", "Camera", "allow");
            w.OpenFlyout("site", default(System.Text.Json.JsonElement));
            await Shot(w, dir, "19-light-side-panel-site.png");
            w.Flyout.Hide();
            w.CloseSidebar();

            w.OpenFlyout("palette", default(System.Text.Json.JsonElement));
            await Shot(w, dir, "20-light-palette.png");
            w.Flyout.Hide();

            w.ExtraCommand("historyPage");
            await Loaded(w.Active!);
            await Task.Delay(800);
            await Shot(w, dir, "21-light-history-page.png");
            w.CloseTab(w.Active!);

            w.OpenTaskManager();
            await Loaded(w.Active!);
            await Task.Delay(4500);
            await Shot(w, dir, "22-light-task-manager.png");
            w.CloseTab(w.Active!);

            w.OpenSettings("security");
            await Loaded(w.Active!);
            await Task.Delay(800);
            await Shot(w, dir, "23-light-settings-security.png");

            // 2.4: extensions, address bar scopes, tab preview, appearance (accent, toolbar), new tab background, blocking statistics
            w.OpenSettings("extensions");
            await Loaded(w.Active!);
            await Task.Delay(800);
            await Shot(w, dir, "24-light-settings-extensions.png");
            w.CloseTab(w.Active!);

            w.Activate(wiki);
            var gh = w.AddTab("https://github.com/", false);
            await Task.Delay(300);
            w.FocusAddress(Loc.Lang == "en" ? "@tabs " : "@вкладки ");
            await Task.Delay(1500);
            await Shot(w, dir, "25-light-address-tabs.png");
            w.Suggest.Hide();
            w.ShowTabPreview(gh.Id, JsonDocument.Parse("{\"rect\":{\"x\":330,\"y\":38,\"w\":200,\"h\":0}}").RootElement);
            await Task.Delay(400);
            await Shot(w, dir, "26-light-tab-preview.png");
            w.HideTabPreview();
            w.CloseTab(gh);

            App.Settings.AccentColor = "#7a3cf0";
            Toolbar.SetMode(App.Settings, "capture", "show");
            Toolbar.SetMode(App.Settings, "top", "show");
            App.ApplyTheme();
            w.OpenSettings("appearance");
            await Loaded(w.Active!);
            await Task.Delay(800);
            await JsTrue(w.Active!.View, "(function(){var e=document.getElementById('tbList');if(e)e.scrollIntoView();return true;})()");
            await Shot(w, dir, "27-light-settings-appearance.png");
            w.CloseTab(w.Active!);

            App.Settings.NewTabBackground = "bing";
            await NewTabLook.RefreshBing();
            var ntab = w.AddTab(null);
            await Loaded(ntab);
            await Task.Delay(3000);
            await Shot(w, dir, "28-light-newtab-bing.png");
            w.CloseTab(ntab);
            App.Settings.NewTabBackground = "";
            App.Settings.AccentColor = "";
            Toolbar.Reset(App.Settings);
            App.ApplyTheme();

            w.OpenSettings("adblock");
            await Loaded(w.Active!);
            await Task.Delay(800);
            await JsTrue(w.Active!.View, "(function(){var e=document.getElementById('stTotal');if(e)e.scrollIntoView();return true;})()");
            await Shot(w, dir, "29-light-adblock-stats.png");
            w.CloseTab(w.Active!);

            // 2.5: the list under a field, workspaces, cards and form suggestions, leak check
            w.HideInfo();
            w.Activate(wiki);
            wiki.Navigate("https://example.com/");
            await Loaded(wiki);
            if (wiki.Url.StartsWith("https://example.com"))
            {
                await Task.Delay(1500);
                await JsTrue(wiki.View, "(function(){document.body.innerHTML=" + JsonSerializer.Serialize("<div style='font:15px Segoe UI;margin:40px auto;width:360px'><h2>Sign in</h2>" +
                    "<form><input name='login' id='u' placeholder='Login' style='width:100%;padding:8px;margin:6px 0'><input type='password' id='p' placeholder='Password' style='width:100%;padding:8px'></form></div>") + ";return true;})()");
                App.Passwords.Save("https://example.com/", "ruffneck", "x1");
                App.Passwords.Save("https://example.com/", "ruffneck-uploads", "x2");
                await AutofillShows(w, wiki, "u", "user");
                w.KeepAutofill = true;
                await Task.Delay(500);
                await Shot(w, dir, "30-light-autofill.png");
                w.KeepAutofill = false;
                w.HideAutofill();
                foreach (var l in App.Passwords.Data.Logins.Where(l => l.Origin == "https://example.com").ToList()) App.Passwords.Remove(l.Id);
            }
            App.Settings.Workspaces.Add(new Workspace { Name = "Трекер", Color = "#c239b3", Tabs = { new SessionTab { Url = "https://artcore-gangsta.eu/" } } });
            App.Settings.Workspaces.Add(new Workspace { Name = "Музыка", Color = "#107c10" });
            App.Settings.Workspaces.Add(new Workspace { Name = "ИИ", Color = "#ca5010" });
            foreach (var x in App.Windows) x.SendState();
            w.OpenFlyout("workspaces", default(JsonElement));
            await Task.Delay(700);
            await Shot(w, dir, "31-light-workspaces.png");
            w.Flyout.Hide();
            App.Settings.Workspaces.Clear();
            foreach (var x in App.Windows) x.SendState();

            var card2 = App.Cards.Save("5500000000000004", "RUFFNECK", 8, 2028, "", "Основная");
            w.OpenSettings("forms");
            await Loaded(w.Active!);
            await Task.Delay(800);
            await JsTrue(w.Active!.View, "(function(){var e=document.getElementById('cardList');if(e)e.scrollIntoView();return true;})()");
            await Shot(w, dir, "32-light-settings-cards.png");

            // 3.2: the dark theme of the pages that had only light pictures, the video button, the menus
            s.Theme = "dark";
            App.ApplyTheme();
            int no = 33;
            foreach (var sec in new[] { "appearance", "startup", "search", "adblock", "privacy", "sites", "forms", "shortcuts", "downloads", "artcore", "sync", "about" })
            {
                w.OpenSettings(sec);
                await Loaded(w.Active!);
                await Shot(w, dir, no++ + "-dark-settings-" + sec + ".png");
            }
            foreach (var x in w.Tabs.Where(x => x.IsSettings).ToList()) w.CloseTab(x);
            w.ExtraCommand("taskManager");
            await Loaded(w.Active!);
            await Task.Delay(1500);
            await Shot(w, dir, "45-dark-task-manager.png");
            w.CloseTab(w.Active!);
            w.ExtraCommand("historyPage");
            await Loaded(w.Active!);
            await Shot(w, dir, "46-dark-history.png");
            w.CloseTab(w.Active!);
            var film = w.AddTab(new Uri(Path.Combine(AppPaths.DataDir, "video.html")).AbsoluteUri);
            await Loaded(film);
            await Shot(w, dir, "47-dark-video-button.png");
            w.CloseTab(film);
            var ex2 = w.AddTab("https://en.wikipedia.org/wiki/Web_browser");
            await Loaded(ex2);
            w.ToggleDarkSite(ex2);
            await Task.Delay(500);
            w.OpenFlyout("menu", default(JsonElement));
            await Shot(w, dir, "48-dark-site-and-menu.png");
            await JsTrue(w.Flyout.View, "(function(){var e=document.querySelector('[data-c=menuMore]');if(!e)return false;e.click();return true;})()", 3000);
            await Shot(w, dir, "49-dark-menu-more.png");
            w.Flyout.Hide();
            w.ToggleDarkSite(ex2);
            w.CloseTab(ex2);
            w.CloseTab(w.Active!);
            App.Cards.Remove(card2.Id);
        }

        /// <summary>A tiny extension with a content script, installed before Chromium starts.</summary>
        public static void PrepareExtension()
        {
            try
            {
                var src = Path.Combine(Path.GetTempPath(), "acb-selftest-ext");
                if (Directory.Exists(src)) Directory.Delete(src, true);
                Directory.CreateDirectory(src);
                File.WriteAllText(Path.Combine(src, "manifest.json"),
                    "{\"manifest_version\": 3, \"name\": \"Selftest extension\", \"version\": \"1.0\", \"action\": {\"default_popup\": \"popup.html\"}," +
                    "\"content_scripts\": [{\"matches\": [\"<all_urls>\"], \"js\": [\"c.js\"], \"run_at\": \"document_end\"}]}");
                File.WriteAllText(Path.Combine(src, "c.js"), "document.documentElement.setAttribute('data-acb-ext', '1');");
                File.WriteAllText(Path.Combine(src, "popup.html"), "<!doctype html><title>Popup</title><body>Selftest popup</body>");
                App.Settings.Extensions.Clear();
                ExtensionManager.InstallFolder(src);
            }
            catch (Exception ex) { Program.Trace("selftest extension: " + ex.Message); }
        }

        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);

        static async Task RealClick(System.Windows.Point screen, bool right)
        {
            SetCursorPos((int)screen.X, (int)screen.Y);
            await Task.Delay(150);
            mouse_event(right ? 0x0008u : 0x0002u, 0, 0, 0, UIntPtr.Zero);
            await Task.Delay(60);
            mouse_event(right ? 0x0010u : 0x0004u, 0, 0, 0, UIntPtr.Zero);
            await Task.Delay(300);
        }

        /// <summary>A real drag with the left button: down at one point, moving in steps, up at another.</summary>
        static async Task RealDrag(System.Windows.Point from, System.Windows.Point to, int steps = 14)
        {
            SetCursorPos((int)from.X, (int)from.Y);
            await Task.Delay(200);
            mouse_event(0x0002u, 0, 0, 0, UIntPtr.Zero);
            await Task.Delay(120);
            for (int i = 1; i <= steps; i++)
            {
                SetCursorPos((int)(from.X + (to.X - from.X) * i / steps), (int)(from.Y + (to.Y - from.Y) * i / steps));
                await Task.Delay(40);
                if (i == steps / 2 && MidDrag != null) await MidDrag();
            }
            await Task.Delay(150);
            mouse_event(0x0004u, 0, 0, 0, UIntPtr.Zero);
            await Task.Delay(500);
            // a drag and drop of Chromium's own that is still going would hold the mouse: Escape ends it
            keybd_event(0x1B, 0, 0, UIntPtr.Zero);
            keybd_event(0x1B, 0, 2, UIntPtr.Zero);
            await Task.Delay(200);
        }

        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

        /// <summary>Run halfway through a RealDrag (the self-test looks at the strip while the tab is dragged).</summary>
        static Func<Task>? MidDrag;

        static async Task<System.Windows.Point?> ShellPoint(MainWindow w, string selector)
        {
            var r = await w.ShellView.EvaluateScriptAsync("(function(){var e=document.querySelector(" + JsonSerializer.Serialize(selector) +
                                                          ");if(!e)return '';var b=e.getBoundingClientRect();return (b.left+b.width/2)+','+(b.top+b.height/2);})()");
            var v = r.Success ? r.Result as string : null;
            if (string.IsNullOrEmpty(v)) return null;
            var a = v!.Split(',');
            return w.ShellView.PointToScreen(new System.Windows.Point(double.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture),
                                                                       double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture)));
        }

        /// <summary>Reordering tabs with the real mouse, horizontal and vertical (2.4.2).</summary>
        static async Task RealMouseTabDrag(MainWindow w, string pageUrl)
        {
            var s = App.Settings;
            bool wasVertical = s.VerticalTabs;
            foreach (var (vertical, max, chrome, fav) in new[] { (false, false, false, false), (true, false, false, false), (false, true, true, false),
                                                                 (false, false, false, true), (true, false, false, true) })
            {
                s.VerticalTabs = vertical;
                App.ApplySettingsEverywhere();
                w.WindowState = max ? WindowState.Maximized : WindowState.Normal;
                foreach (var x in w.Tabs.Skip(1).ToList()) w.CloseTab(x);
                foreach (var g in w.Groups.ToList()) { foreach (var t0 in w.Tabs) t0.Group = null; w.Groups.Remove(g); }
                var a = w.Tabs[0];
                ExtensionManager.ChromeStyle = chrome;
                var b = w.AddTab(fav ? "https://en.wikipedia.org/wiki/Main_Page" : chrome ? "https://example.com/" : pageUrl);
                ExtensionManager.ChromeStyle = false;
                await Loaded(b);
                App.BringToFront(w);
                await Task.Delay(1200);
                await w.ShellView.EvaluateScriptAsync("window.__acbTrace=1");
                if (fav) await Task.Delay(2500);
                var pb = await ShellPoint(w, "[data-id='" + b.Id + "']" + (fav ? " img" : ""));
                if (fav && pb == null) { Program.Trace("tab drag: no favicon picture, skipped"); w.CloseTab(b); continue; }
                var pa = await ShellPoint(w, "[data-id='" + a.Id + "']");
                if (pa == null || pb == null) { Check("tab drag (" + (vertical ? "vertical" : "horizontal") + "): tabs found", false); continue; }
                var to = vertical ? new System.Windows.Point(pa.Value.X, pa.Value.Y - 12) : new System.Windows.Point(pa.Value.X - 40, pa.Value.Y);
                bool follows = false;
                MidDrag = async () =>
                {
                    var r = await w.ShellView.EvaluateScriptAsync("(function(){var e=document.querySelector('.tab-dragging');return !!e&&e.style.transform.indexOf('translate')===0;})()");
                    follows = r.Success && r.Result is bool ok && ok;
                };
                await RealDrag(pb.Value, to);
                MidDrag = null;
                Check("the dragged tab follows the mouse (" + (vertical ? "vertical" : "horizontal") + ")", follows);
                Check("real mouse: drag a tab before another (" + (vertical ? "vertical" : "horizontal") + (max ? ", maximized" : "") + (chrome ? ", Chrome style" : "") + (fav ? ", from the favicon" : "") + ")", w.Tabs.IndexOf(b) < w.Tabs.IndexOf(a),
                      string.Join(",", w.Tabs.Select(x => x.Id)) + " a=" + a.Id + " b=" + b.Id + " windows=" + App.Windows.Count);
                foreach (var extra in App.Windows.Where(x => x != w).ToList()) extra.Close();
                if (w.Tabs.Contains(b)) w.CloseTab(b);
            }
            s.VerticalTabs = wasVertical;
            w.WindowState = WindowState.Normal;
            App.ApplySettingsEverywhere();
        }

        static async Task<System.Windows.Point?> FlyoutItem(MainWindow w, string selector)
        {
            var r = await w.Flyout.View.EvaluateScriptAsync("(function(){var e=document.querySelector(" + System.Text.Json.JsonSerializer.Serialize(selector) +
                                                            ");if(!e)return '';var b=e.getBoundingClientRect();return (b.left+b.width/2)+','+(b.top+b.height/2);})()");
            var v = r.Success ? r.Result as string : null;
            if (string.IsNullOrEmpty(v)) return null;
            var a = v!.Split(',');
            var pt = new System.Windows.Point(double.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture), double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture));
            return ((UIElement)w.Flyout.View).PointToScreen(pt);
        }

        static async Task RealMousePageMenu(MainWindow w, BrowserTab tab)
        {
            App.BringToFront(w);
            await Task.Delay(1000);
            var v = tab.View!;
            var centre = v.PointToScreen(new System.Drawing.Point(v.Width / 3, v.Height / 2));
            var at = new System.Windows.Point(centre.X, centre.Y);

            // an item that opens another panel
            await RealClick(at, true);
            var open = await WaitFor(() => w.Flyout.IsOpen && w.Flyout.Kind == "pagemenu", 4000);
            await Task.Delay(700);
            var qr = open ? await FlyoutItem(w, "[data-cmd=qr]") : null;
            try
            {
                var tl = ((UIElement)w.Flyout.View).PointToScreen(new System.Windows.Point(0, 0));
                Program.Trace("pagemenu at " + tl + " size " + ((FrameworkElement)w.Flyout.View).ActualWidth + "x" + ((FrameworkElement)w.Flyout.View).ActualHeight + " item " + qr);
            }
            catch (Exception ex) { Program.Trace("pagemenu pos: " + ex.Message); }
            await w.Flyout.View.EvaluateScriptAsync("document.addEventListener('mousedown',function(e){CefSharp.PostMessage(JSON.stringify({type:'trace',text:'flyout mousedown '+e.clientX+','+e.clientY}));},true)");
            if (qr != null) await RealClick(qr.Value, false);
            Check("real mouse: page menu → QR code", open && qr != null && await WaitFor(() => w.Flyout.IsOpen && w.Flyout.Kind == "qr", 4000),
                  "menu=" + open + " item=" + qr + " kind=" + w.Flyout.Kind + " open=" + w.Flyout.IsOpen);
            w.Flyout.Hide();
            await Task.Delay(500);

            // an item that acts on the page
            await JsTrue(v, "(function(){window.__acbMark=1;return true;})()");
            await RealClick(at, true);
            open = await WaitFor(() => w.Flyout.IsOpen && w.Flyout.Kind == "pagemenu", 4000);
            await Task.Delay(700);
            var reload = open ? await FlyoutItem(w, "[data-cmd=reload]") : null;
            if (reload != null) await RealClick(reload.Value, false);
            Check("real mouse: page menu → Refresh", open && reload != null && await JsWait(tab, "window.__acbMark===undefined", 6000),
                  "menu=" + open + " item=" + reload + " open=" + w.Flyout.IsOpen);
            await Loaded(tab);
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
