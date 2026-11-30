using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    /// <summary>What the HTML frame and the drop-down panels ask the program to do.</summary>
    public sealed partial class MainWindow
    {
        void OnUiMessage(WebUi ui, JavascriptMessageReceivedEventArgs e)
        {
            var text = e.Message as string;
            if (string.IsNullOrEmpty(text)) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    using (var doc = JsonDocument.Parse(text!))
                        OnShellMessage(WebUi.Str(doc.RootElement, "type"), doc.RootElement);
                }
                catch (JsonException) { }
            }));
        }

        void OnShellMessage(string type, JsonElement m)
        {
            var t = Active;
            switch (type)
            {
                case "ready":
                    Shell.OnReady(new { type = "init", strings = WebUi.Strings(), lang = Loc.Lang, dark = Theme.IsDark || IsPrivate, state = ShellState() });
                    SendTabs();
                    SendNav();
                    SendFavBar();
                    Shell.Send(new { type = "maximized", on = WindowState == WindowState.Maximized });
                    if (Active?.IsNewTab == true) FocusAddress("");
                    return;
                case "layout":
                    SetPageRect(new Rect(WebUi.Num(m, "x"), WebUi.Num(m, "y"), WebUi.Num(m, "w"), WebUi.Num(m, "h")));
                    return;
                case "drag": BeginDrag(); return;
                case "maxToggle": WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; return;
                case "min": WindowState = WindowState.Minimized; return;
                case "closeWindow": Close(); return;
                case "activate": { var x = TabById(m); if (x != null && x != Active) Activate(x); return; }
                case "closeTab": { var x = TabById(m); if (x != null) CloseTab(x); return; }
                case "muteTab": TabById(m)?.ToggleMute(); return;
                case "moveTab": { var x = TabById(m); if (x != null) MoveTab(x, WebUi.Int(m, "to")); return; }
                case "collapsePane":
                    App.Settings.VerticalTabsCollapsed = !App.Settings.VerticalTabsCollapsed;
                    App.SaveSettings();
                    App.ApplySettingsEverywhere();
                    return;
                case "paneWidth":
                    App.Settings.VerticalTabsWidth = Math.Max(180, Math.Min(520, WebUi.Num(m, "w")));
                    App.SaveSettings();
                    foreach (var w in App.Windows) if (w != this) w.SendState();
                    return;
                case "back": t?.GoBack(); return;
                case "forward": t?.GoForward(); return;
                case "reload": t?.Reload(); return;
                case "stop": t?.Stop(); return;
                case "home": GoHome(); return;
                case "go": Go(WebUi.Str(m, "text"), WebUi.Bool(m, "newTab")); return;
                case "addrInput": _ = UpdateSuggestions(WebUi.Str(m, "text"), WebUi.Rect(m)); return;
                case "addrKey": SuggestKey(WebUi.Str(m, "key")); return;
                case "addrBlur":
                {
                    var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
                    timer.Tick += (o, a) => { timer.Stop(); Suggest.Hide(); };
                    timer.Start();
                    return;
                }
                case "info": OnInfoAnswer(WebUi.Str(m, "id"), WebUi.Str(m, "answer")); return;
                case "find": Find(WebUi.Str(m, "text"), WebUi.Bool(m, "forward"), WebUi.Bool(m, "next")); return;
                case "findClose": CloseFind(); return;
                default: Command(type, m); return;
            }
        }

        BrowserTab? TabById(JsonElement m)
        {
            int id = WebUi.Int(m, "id", -1);
            return Tabs.FirstOrDefault(x => x.Id == id);
        }

        /// <summary>Commands shared by the frame, the panels and the keyboard.</summary>
        public void Command(string type, JsonElement m)
        {
            var t = Active;
            switch (type)
            {
                case "newTab": Flyout.Hide(); AddTab(null); break;
                case "newWindow": Flyout.Hide(); App.OpenWindow(false, null); break;
                case "newPrivate": Flyout.Hide(); App.OpenWindow(true, null); break;
                case "zoom":
                    ZoomStep(WebUi.Int(m, "step"));
                    if (Flyout.Kind == "menu") Flyout.Update(FlyoutData("menu", m));
                    break;
                case "fullscreen": Flyout.Hide(); SetFullScreen(null, !IsFullScreen); break;
                case "flyout": OpenFlyout(WebUi.Str(m, "kind"), m); break;
                case "print": Flyout.Hide(); t?.View?.Print(); break;
                case "find": Flyout.Hide(); OpenFind(); break;
                case "devtools": Flyout.Hide(); t?.View?.ShowDevTools(); break;
                case "settings": Flyout.Hide(); OpenSettings(WebUi.Str(m, "section")); break;
                case "about": Flyout.Hide(); Dialogs.About(this); break;
                case "exit": Flyout.Hide(); App.ExitAll(); break;
                case "toggleVertical": Flyout.Hide(); ToggleVertical(); break;
                case "reopen": Flyout.Hide(); ReopenClosed(WebUi.Int(m, "i", -1)); break;
                case "addAllFav": Flyout.Hide(); AddAllToFavorites(); break;
                case "tabCmd": Flyout.Hide(); TabCommand(TabById(m), WebUi.Str(m, "cmd")); break;
                case "open": Open(m); break;
                case "favAddCurrent":
                    if (t != null && !t.IsInternal && !App.Bookmarks.IsBookmarked(t.DisplayUrl)) App.Bookmarks.Add(t.DisplayTitle, t.DisplayUrl);
                    break;
                case "favAddFolder":
                {
                    Flyout.Hide();
                    var parent = FindNode(WebUi.Str(m, "id"));
                    var r = Dialogs.Input(this, Loc.T("fav.addFolder"), new[] { Loc.T("fav.name") }, new[] { Loc.T("fav.newFolder") });
                    if (r != null && r[0].Trim().Length > 0) App.Bookmarks.AddFolder(r[0].Trim(), parent != null && parent.IsFolder ? parent : null);
                    break;
                }
                case "favEdit": Flyout.Hide(); EditBookmark(FindNode(WebUi.Str(m, "id"))); break;
                case "favRemove": { var n = FindNode(WebUi.Str(m, "id")); if (n != null) App.Bookmarks.Remove(n); break; }
                case "favOpenAll":
                {
                    Flyout.Hide();
                    var n = FindNode(WebUi.Str(m, "id"));
                    if (n?.Children != null) foreach (var c in n.Children.Where(c => !c.IsFolder)) AddTab(c.Url, false, Active);
                    break;
                }
                case "copy": Flyout.Hide(); App.Copy(WebUi.Str(m, "text")); break;
                case "histRemove": App.History.Remove(WebUi.Str(m, "url")); break;
                case "dl": App.Downloads.Command(this, WebUi.Str(m, "id"), WebUi.Str(m, "cmd")); break;
                case "dlFolder": Flyout.Hide(); App.OpenFolder(Downloads.Folder()); break;
                case "dlClear": App.Downloads.ClearFinished(); break;
                case "siteAd":
                    if (t == null) break;
                    App.Settings.SetAdBlockAllowed(t.Host, !WebUi.Bool(m, "on"));
                    App.SaveSettings();
                    WebEnv.RebuildFilters();
                    Flyout.Hide();
                    t.Reload();
                    SendNav();
                    break;
                case "siteCookies": Flyout.Hide(); _ = ClearSiteCookies(); break;
                case "starSave":
                {
                    Flyout.Hide();
                    var n = _starNode;
                    if (n == null) break;
                    var title = WebUi.Str(m, "title").Trim();
                    if (title.Length > 0 && title != n.Title) App.Bookmarks.Rename(n, title);
                    var folder = FindNode(WebUi.Str(m, "folder"));
                    if (folder != null && folder.IsFolder && App.Bookmarks.ParentOf(n) != folder) App.Bookmarks.Move(n, folder);
                    _starNode = null;
                    break;
                }
                case "starRemove":
                    Flyout.Hide();
                    if (_starNode != null) App.Bookmarks.Remove(_starNode);
                    _starNode = null;
                    break;
                case "closeFlyout": Flyout.Hide(); break;
            }
        }

        // ------------------------------------------------------------------ keyboard

        public void RunShortcut(string cmd)
        {
            var t = Active;
            switch (cmd)
            {
                case "newTab": AddTab(null); break;
                case "reopen": ReopenClosed(); break;
                case "closeTab": if (t != null) CloseTab(t); break;
                case "newWindow": App.OpenWindow(false, null); break;
                case "newPrivate": App.OpenWindow(true, null); break;
                case "nextTab": CycleTab(1); break;
                case "prevTab": CycleTab(-1); break;
                case "focusAddress": FocusAddress(""); break;
                case "focusSearch": FocusAddress("?"); break;
                case "star": OpenFlyout("star", default(JsonElement)); break;
                case "favorites": OpenFlyout("favorites", default(JsonElement)); break;
                case "history": OpenFlyout("history", default(JsonElement)); break;
                case "downloads": OpenFlyout("downloads", default(JsonElement)); break;
                case "menu": OpenFlyout("menu", default(JsonElement)); break;
                case "toggleFavBar":
                    App.Settings.FavoritesBar = App.Settings.FavoritesBar == "always" ? "never" : "always";
                    App.SaveSettings();
                    App.ApplySettingsEverywhere();
                    break;
                case "toggleVertical": ToggleVertical(); break;
                case "find": OpenFind(); break;
                case "findNext": if (_findText.Length > 0) Find(_findText, true, true); else OpenFind(); break;
                case "findPrev": if (_findText.Length > 0) Find(_findText, false, true); else OpenFind(); break;
                case "print": t?.View?.Print(); break;
                case "reload": t?.Reload(); break;
                case "hardReload": t?.Reload(true); break;
                case "zoomIn": ZoomStep(1); break;
                case "zoomOut": ZoomStep(-1); break;
                case "zoomReset": ZoomStep(0); break;
                case "viewSource": if (t != null && !t.IsInternal) AddTab("view-source:" + t.DisplayUrl, true, t); break;
                case "back": t?.GoBack(); break;
                case "forward": t?.GoForward(); break;
                case "home": GoHome(); break;
                case "fullscreen": SetFullScreen(null, !IsFullScreen); break;
                case "devtools": t?.View?.ShowDevTools(); break;
                case "escape":
                    if (_findOpen) CloseFind();
                    else if (IsFullScreen && t?.View != null) t.View.ExecuteScriptAsync("document.fullscreenElement&&document.exitFullscreen()");
                    if (IsFullScreen) SetFullScreen(null, false);
                    break;
                default:
                    if (cmd.StartsWith("tab") && int.TryParse(cmd.Substring(3), out var n) && Tabs.Count > 0)
                        Activate(n == 9 ? Tabs[Tabs.Count - 1] : Tabs[Math.Min(n - 1, Tabs.Count - 1)]);
                    break;
            }
        }

        // ------------------------------------------------------------------ navigation helpers

        public void Go(string text, bool newTab)
        {
            var sel = Suggest.IsOpen && _suggSel > 0 && _suggSel < _sugg.Count ? _sugg[_suggSel].url : null;
            Suggest.Hide();
            var url = sel ?? UrlInput.Resolve(text, App.Settings.Engine());
            Navigate(url, newTab);
        }

        public void Navigate(string url, bool newTab)
        {
            if (UrlInput.IsSettings(url)) { OpenSettings(url.Substring(AppInfo.SettingsUrl.Length).Trim('/')); return; }
            if (DownloadFiles.IsMagnet(url) && HandleMagnet(url)) return;
            if (newTab || Active == null || Active.IsSettings) AddTab(url, true, Active);
            else
            {
                Active.Navigate(url);
                FocusPage();
            }
        }

        void Open(JsonElement m)
        {
            var url = WebUi.Str(m, "url");
            if (url.Length == 0) return;
            Flyout.Hide();
            Suggest.Hide();
            if (WebUi.Bool(m, "window")) App.OpenWindow(false, new[] { url });
            else if (WebUi.Bool(m, "priv")) App.OpenWindow(true, new[] { url });
            else if (WebUi.Bool(m, "newTab")) AddTab(url, !WebUi.Bool(m, "background"), Active);
            else Navigate(url, false);
        }

        public void GoHome()
        {
            var h = App.Settings.HomePage;
            Navigate(string.IsNullOrWhiteSpace(h) ? AppInfo.NewTabUrl : UrlInput.Resolve(h, App.Settings.Engine()), false);
        }

        static readonly int[] ZoomLevels = { 25, 33, 50, 67, 75, 80, 90, 100, 110, 125, 150, 175, 200, 250, 300, 400, 500 };

        public void ZoomStep(int dir)
        {
            var t = Active;
            if (t == null) return;
            int z = t.Zoom;
            int next = dir == 0 ? 100 : dir > 0 ? ZoomLevels.FirstOrDefault(v => v > z) : ZoomLevels.LastOrDefault(v => v < z);
            if (next > 0) t.SetZoom(next);
        }

        public void ToggleVertical()
        {
            App.Settings.VerticalTabs = !App.Settings.VerticalTabs;
            App.SaveSettings();
            App.ApplySettingsEverywhere();
        }

        void TabCommand(BrowserTab? x, string cmd)
        {
            if (x == null) return;
            switch (cmd)
            {
                case "newRight": AddTab(null, true, x); break;
                case "reload": x.Reload(); break;
                case "duplicate": AddTab(x.DisplayUrl, true, x); break;
                case "pin": SetPinned(x, !x.Pinned); break;
                case "mute": x.ToggleMute(); break;
                case "close": CloseTab(x); break;
                case "closeOthers": foreach (var o in Tabs.Where(o => o != x && !o.Pinned).ToList()) CloseTab(o); break;
                case "closeRight": foreach (var o in Tabs.Skip(Tabs.IndexOf(x) + 1).Where(o => !o.Pinned).ToList()) CloseTab(o); break;
                case "addFav": if (!x.IsInternal) App.Bookmarks.Add(x.DisplayTitle, x.DisplayUrl); break;
            }
        }

        void AddAllToFavorites()
        {
            var folder = App.Bookmarks.AddFolder(Loc.T("fav.tabsFolder", DateTime.Now.ToString("d", Loc.Culture)));
            foreach (var x in Tabs.Where(x => !x.IsInternal)) App.Bookmarks.Add(x.DisplayTitle, x.DisplayUrl, folder);
            Toast(Loc.T("fav.tabsSaved", folder.Title), "fa-star");
        }

        static BookmarkNode? FindNode(string id)
        {
            if (id.Length == 0) return null;
            if (id == "bar") return App.Bookmarks.Bar;
            if (id == "other") return App.Bookmarks.Other;
            foreach (var n in App.Bookmarks.AllFolders()) if (n.Id == id) return n;
            foreach (var n in App.Bookmarks.AllLinks()) if (n.Id == id) return n;
            return null;
        }

        void EditBookmark(BookmarkNode? n)
        {
            if (n == null || n == App.Bookmarks.Bar || n == App.Bookmarks.Other) return;
            var r = n.IsFolder
                ? Dialogs.Input(this, Loc.T("favm.edit"), new[] { Loc.T("fav.name") }, new[] { n.Title })
                : Dialogs.Input(this, Loc.T("favm.edit"), new[] { Loc.T("fav.name"), Loc.T("fav.url") }, new[] { n.Title, n.Url! });
            if (r == null) return;
            string? url = null;
            if (!n.IsFolder && UrlInput.TryAsAddress(r[1], out var u)) url = u;
            App.Bookmarks.Rename(n, r[0].Trim().Length > 0 ? r[0] : n.Title, url);
        }

        async Task ClearSiteCookies()
        {
            var t = Active;
            if (t == null || t.IsInternal) return;
            try
            {
                var mgr = IsPrivate ? App.PrivateContext.GetCookieManager(null) : Cef.GetGlobalCookieManager();
                var host = t.Host;
                var all = await mgr.VisitAllCookiesAsync();
                int n = 0;
                foreach (var c in all)
                {
                    var d = (c.Domain ?? "").TrimStart('.').ToLowerInvariant();
                    if (d.StartsWith("www.")) d = d.Substring(4);
                    if (DomainUtil.Registrable(d) != DomainUtil.Registrable(host)) continue;
                    await mgr.DeleteCookiesAsync((c.Secure ? "https://" : "http://") + c.Domain!.TrimStart('.') + c.Path, c.Name);
                    n++;
                }
                Toast(Loc.T("site.cookiesCleared", n), "fa-cookie-bite");
                t.Reload();
            }
            catch (Exception ex) { Toast(ex.Message, "fa-triangle-exclamation"); }
        }

        // ------------------------------------------------------------------ drop-down panels

        BookmarkNode? _starNode;

        public void OpenFlyout(string kind, JsonElement m)
        {
            Suggest.Hide();
            var t = Active;
            if (kind == "star")
            {
                if (t == null || t.IsInternal) return;
                bool isNew = !App.Bookmarks.IsBookmarked(t.DisplayUrl);
                _starNode = App.Bookmarks.FindByUrl(t.DisplayUrl) ?? App.Bookmarks.Add(t.DisplayTitle, t.DisplayUrl);
                m = JsonDocument.Parse(JsonSerializer.Serialize(new { isNew })).RootElement;
            }
            var rect = m.ValueKind == JsonValueKind.Object ? WebUi.Rect(m) : Rect.Empty;
            bool atPoint = kind == "tabmenu" || kind == "favmenu";
            if (rect.IsEmpty) rect = new Rect(ActualWidth - 60, 44, 36, 32);
            Flyout.Show(kind, FlyoutData(kind, m), rect, alignRight: !atPoint && rect.X > ActualWidth / 2, atPoint: atPoint);
        }

        public object FlyoutData(string kind, JsonElement m)
        {
            var t = Active;
            var s = App.Settings;
            switch (kind)
            {
                case "menu": return new { zoom = t?.Zoom ?? 100 };
                case "tabactions":
                    return new
                    {
                        vertical = s.VerticalTabs,
                        closed = App.Session.Closed.Take(8).Select(c => new { title = c.Title, url = c.Url, favicon = App.ClosedFavicon(c.Url) }).ToList(),
                    };
                case "tabmenu":
                {
                    var x = m.ValueKind == JsonValueKind.Object ? TabById(m) : null;
                    if (x == null) return new { };
                    return new
                    {
                        id = x.Id, pinned = x.Pinned, muted = x.Muted, count = Tabs.Count, index = Tabs.IndexOf(x), closedCount = App.Session.Closed.Count,
                        @internal = x.IsInternal, vertical = s.VerticalTabs,
                    };
                }
                case "favorites":
                    return new { canAdd = t != null && !t.IsInternal && !App.Bookmarks.IsBookmarked(t.DisplayUrl),
                                 bar = TreeOf(App.Bookmarks.Bar, Loc.T("fav.bar"), true), other = TreeOf(App.Bookmarks.Other, Loc.T("fav.other"), true) };
                case "folder":
                {
                    var n = FindNode(WebUi.Str(m, "id")) ?? App.Bookmarks.Other;
                    return new { node = TreeOf(n, n == App.Bookmarks.Other ? Loc.T("fav.other") : n.Title, false) };
                }
                case "favmenu":
                {
                    var n = FindNode(WebUi.Str(m, "id"));
                    return n == null ? (object)new { } : new { id = n.Id, folder = n.IsFolder, url = n.Url ?? "" };
                }
                case "star":
                {
                    var n = _starNode!;
                    var folders = App.Bookmarks.AllFolders().Select(f => new
                    {
                        id = f == App.Bookmarks.Bar ? "bar" : f == App.Bookmarks.Other ? "other" : f.Id,
                        title = f == App.Bookmarks.Bar ? Loc.T("fav.bar") : f == App.Bookmarks.Other ? Loc.T("fav.other") : f.Title,
                    }).ToList();
                    var parent = App.Bookmarks.ParentOf(n);
                    var pid = parent == App.Bookmarks.Bar ? "bar" : parent == App.Bookmarks.Other ? "other" : parent?.Id ?? "bar";
                    return new { isNew = WebUi.Bool(m, "isNew"), title = n.Title, folders, folderId = pid };
                }
                case "history":
                {
                    var today = DateTime.Now;
                    var items = IsPrivate ? new List<object>() : App.History.Search("", 600).Select(h =>
                    {
                        var local = h.LastVisit.ToLocalTime();
                        return (object)new
                        {
                            url = h.Url, title = h.Title.Length > 0 ? h.Title : HistoryStore.Bare(h.Url), host = HistoryStore.Bare(h.Url).TrimEnd('/'),
                            day = Format.Day(local, today), time = Format.Time(local), favicon = h.Favicon,
                        };
                    }).ToList();
                    return new { items, priv = IsPrivate };
                }
                case "downloads": return new { items = App.Downloads.Snapshot() };
                case "site":
                {
                    if (t == null) return new { };
                    return new
                    {
                        host = t.Host.Length > 0 ? t.Host : t.DisplayUrl, secure = t.IsSecure,
                        file = t.DisplayUrl.StartsWith("file:", StringComparison.OrdinalIgnoreCase),
                        adOn = s.AdBlock, adHere = s.AdBlock && !s.IsAdBlockAllowed(t.Host), blocked = t.Blocked, popups = t.Popups,
                        logins = App.Passwords.For(t.DisplayUrl).Count,
                    };
                }
            }
            return new { };
        }

        object TreeOf(BookmarkNode n, string title, bool root)
        {
            var id = n == App.Bookmarks.Bar ? "bar" : n == App.Bookmarks.Other ? "other" : n.Id;
            if (!n.IsFolder)
                return new { id, title = n.Title, url = n.Url, favicon = App.History.FaviconForHost(UrlInput.HostOf(n.Url!)) };
            return new { id, title, root, children = n.Children!.Select(c => TreeOf(c, c.Title, false)).ToList() };
        }

        // ------------------------------------------------------------------ address bar suggestions

        sealed class Sugg
        {
            public string kind = "", text = "", detail = "", url = "", icon = "";
        }

        List<Sugg> _sugg = new List<Sugg>();
        int _suggSel, _suggNo;
        Rect _addrRect;
        static readonly HttpClient SuggestHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };

        async Task UpdateSuggestions(string text, Rect addr)
        {
            if (!addr.IsEmpty) _addrRect = addr;
            int no = ++_suggNo;
            var q = text.Trim();
            if (q.Length == 0) { Suggest.Hide(); return; }
            var engine = App.Settings.Engine();
            var list = new List<Sugg>();
            if (UrlInput.TryAsAddress(q, out var url))
                list.Add(new Sugg { kind = "go", text = q, detail = Loc.T("address.open"), url = url });
            list.Add(new Sugg { kind = "search", text = q, detail = Loc.T("address.searchIn", engine.Name), url = engine.UrlFor(q) });
            var seen = new HashSet<string>(list.Select(x => x.url));
            if (!IsPrivate)
                foreach (var h in App.History.Suggest(q, 5))
                    if (seen.Add(h.Url))
                        list.Add(new Sugg { kind = "history", text = h.Title.Length > 0 ? h.Title : HistoryStore.Bare(h.Url),
                                            detail = HistoryStore.Bare(h.Url).TrimEnd('/'), url = h.Url, icon = h.Favicon });
            foreach (var b in App.Bookmarks.AllLinks().Where(b => b.Title.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                                                                  || (b.Url ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).Take(3))
                if (seen.Add(b.Url!)) list.Add(new Sugg { kind = "fav", text = b.Title, detail = HistoryStore.Bare(b.Url!).TrimEnd('/'), url = b.Url! });
            _sugg = list;
            _suggSel = 0;
            ShowSuggest();
            if (!App.Settings.SearchSuggestions || IsPrivate || engine.SuggestUrl.Length == 0 || q.Length < 2) return;
            try
            {
                var json = await SuggestHttp.GetStringAsync(engine.SuggestUrlFor(q));
                if (no != _suggNo || !Suggest.IsOpen) return;
                int added = 0;
                foreach (var s in SearchEngines.ParseSuggestions(json, 8))
                {
                    if (string.Equals(s, q, StringComparison.OrdinalIgnoreCase)) continue;
                    var u = engine.UrlFor(s);
                    if (!seen.Add(u)) continue;
                    _sugg.Add(new Sugg { kind = "search", text = s, url = u });
                    if (++added >= 5) break;
                }
                ShowSuggest();
            }
            catch (Exception) { }
        }

        void ShowSuggest()
        {
            var data = new { items = _sugg.Select(x => new { x.kind, x.text, x.detail, x.url, x.icon }).ToList(), sel = _suggSel, width = Math.Max(320, _addrRect.Width) };
            if (Suggest.IsOpen) Suggest.Update(data);
            else Suggest.Show("suggest", data, new Rect(_addrRect.X, _addrRect.Y, _addrRect.Width, _addrRect.Height), false, false);
        }

        void SuggestKey(string key)
        {
            if (key == "Escape") { Suggest.Hide(); return; }
            if (!Suggest.IsOpen || _sugg.Count == 0) return;
            _suggSel = (_suggSel + (key == "ArrowDown" ? 1 : -1) + _sugg.Count) % _sugg.Count;
            var s = _sugg[_suggSel];
            Shell.Send(new { type = "setAddress", text = s.kind == "search" ? s.text : s.url });
            ShowSuggest();
        }
    }
}
