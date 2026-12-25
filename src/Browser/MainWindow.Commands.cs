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
                    Program.Mark("window drawn");
                    PrepareFlyouts();
                    SendTabs();
                    SendNav();
                    SendFavBar();
                    SendSide();
                    Shell.Send(new { type = "maximized", on = WindowState == WindowState.Maximized });
                    if (Active?.IsNewTab == true) FocusAddress("");
                    return;
                case "layout":
                    SetPageRect(new Rect(WebUi.Num(m, "x"), WebUi.Num(m, "y"), WebUi.Num(m, "w"), WebUi.Num(m, "h")));
                    if (m.TryGetProperty("side", out var side) && side.ValueKind == JsonValueKind.Object)
                        SetSideRect(new Rect(WebUi.Num(side, "x"), WebUi.Num(side, "y"), WebUi.Num(side, "w"), WebUi.Num(side, "h")));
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
                case "editMenu": ShowEditMenu(m); return;
                case "editMenuClose": if (Suggest.Kind == "edit") Suggest.Hide(); return;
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
                case "restartUpdate": Flyout.Hide(); App.RestartForUpdate(); break;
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
                case "tabCmd": Flyout.Hide(); TabCommand(TabById(m), WebUi.Str(m, "cmd"), WebUi.Str(m, "gid")); break;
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
                case "edit": Suggest.Hide(); EditCommand(WebUi.Str(m, "cmd")); break;
                case "groupCmd": GroupCommand(WebUi.Str(m, "gid"), WebUi.Str(m, "cmd"), m); break;
                case "reader": Flyout.Hide(); t?.ToggleReader(); break;
                case "translate": Flyout.Hide(); TranslatePage(WebUi.Str(m, "to")); break;
                case "translateOffer":
                    App.Settings.OfferTranslate = WebUi.Bool(m, "on");
                    App.SaveSettings();
                    SendNav();
                    break;
                case "media": Flyout.Hide(); MediaAction(WebUi.Str(m, "cmd")); break;
                case "mediaQuality":
                    App.Settings.PlayerQuality = WebUi.Int(m, "q", 1080);
                    App.Settings.Normalize();
                    App.SaveSettings();
                    break;
                case "getApp":
                {
                    Flyout.Hide();
                    var app = MediaTools.AppByKey(WebUi.Str(m, "app"));
                    if (app != null) AddTab(app.Releases, true, Active);
                    break;
                }
                case "capture": Flyout.Hide(); CaptureCommand(WebUi.Str(m, "mode")); break;
                case "tabs": TabsCommand(WebUi.Str(m, "cmd"), m); break;
                case "trace": if (App.SelfTestMode) Program.Trace(WebUi.Str(m, "text")); break;
                case "ext": ExtensionCommand(WebUi.Str(m, "cmd"), m); break;
                case "np": MediaCommand(m); break;
                case "af": AutofillCommand(m); break;
                case "ws": WorkspaceCommand(m); break;
                case "onTop": Flyout.Hide(); ToggleTopmost(); break;
                case "tearOff": TearOff(WebUi.Int(m, "id"), WebUi.Num(m, "sx"), WebUi.Num(m, "sy")); break;
                case "dropOpen": DropOpen(WebUi.Str(m, "text"), WebUi.Int(m, "before")); break;
                case "tabPreview": ShowTabPreview(WebUi.Int(m, "id"), m); break;
                case "tabPreviewHide": HideTabPreview(); break;
                case "tabCentres":
                    _tabCentres = m.TryGetProperty("xs", out var xs) && xs.ValueKind == JsonValueKind.Array
                        ? xs.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetDouble()).ToList() : new List<double>();
                    break;
                case "pm": PageMenuCommand(WebUi.Str(m, "cmd"), m); break;
                case "side": SideCommand(WebUi.Str(m, "cmd"), m); break;
                case "run": if (!(WebUi.Str(m, "kind") == "cmd" && OpensPanel.Contains(WebUi.Str(m, "cmd")))) Flyout.Hide(); RunPalette(m); break;
                case "reading": ReadingCommand(WebUi.Str(m, "cmd"), m); break;
                case "profile":
                    switch (WebUi.Str(m, "cmd"))
                    {
                        case "open": OpenProfile(WebUi.Str(m, "folder")); break;
                        case "add": AddProfile(); break;
                        case "remove": RemoveProfile(WebUi.Str(m, "folder")); break;
                    }
                    break;
                case "sitePerm":
                {
                    var host = Active?.Host ?? "";
                    if (host.Length == 0) break;
                    var perm = WebUi.Str(m, "perm");
                    if (perm == "DarkMode") { if (Active != null) ToggleDarkSite(Active); }
                    else if (perm == "reset") App.Sites.Reset(host);
                    else App.Sites.Set(host, perm, WebUi.Str(m, "value"));
                    if (Flyout.Kind == "site" && perm != "DarkMode") Flyout.Update(FlyoutData("site", m));
                    break;
                }
            }
        }

        /// <summary>The menus' pages load once the first page had its time.</summary>
        async void PrepareFlyouts()
        {
            await System.Threading.Tasks.Task.Delay(1500);
            if (_closing) return;
            Flyout.Prepare();
            await System.Threading.Tasks.Task.Delay(400);
            if (!_closing) Suggest.Prepare();
        }

        // ------------------------------------------------------------------ 2.1: edit menu, translation, video, screenshots

        void ShowEditMenu(JsonElement m)
        {
            Flyout.Hide();
            string clip = "";
            try { if (Clipboard.ContainsText()) clip = Clipboard.GetText().Trim(); } catch (Exception) { }
            var data = new
            {
                addr = WebUi.Bool(m, "addr"), sel = WebUi.Bool(m, "sel"), text = WebUi.Bool(m, "text"),
                paste = clip.Length > 0, pasteSearch = clip.Length > 0 && !UrlInput.TryAsAddress(clip, out _),
            };
            Suggest.Show("edit", data, WebUi.Rect(m), false, true);
        }

        /// <summary>The edit menu's commands act on the focused field of the frame (the address bar, the find box).</summary>
        void EditCommand(string cmd)
        {
            IFrame? f = null;
            try { f = ShellView.GetBrowser()?.FocusedFrame ?? ShellView.GetBrowser()?.MainFrame; } catch (Exception) { }
            if (f == null) return;
            switch (cmd)
            {
                case "undo": f.Undo(); break;
                case "redo": f.Redo(); break;
                case "cut": f.Cut(); break;
                case "copy": f.Copy(); break;
                case "paste": f.Paste(); break;
                case "delete": f.Delete(); break;
                case "selectAll": f.SelectAll(); break;
                case "pasteGo":
                {
                    string clip = "";
                    try { if (Clipboard.ContainsText()) clip = Clipboard.GetText().Trim(); } catch (Exception) { }
                    if (clip.Length > 0) Navigate(UrlInput.Resolve(clip, App.Settings.Engine()), false);
                    break;
                }
            }
        }

        void TranslatePage(string to)
        {
            var t = Active;
            if (t == null) return;
            if (PageTranslate.IsTranslated(t.DisplayUrl)) { t.Navigate(PageTranslate.Original(t.DisplayUrl)); return; }
            var s = App.Settings;
            if (to.Length == 0 || Array.IndexOf(PageTranslate.Languages, to) < 0) to = s.TranslateTarget();
            var u = t.IsWeb ? PageTranslate.Translated(t.DisplayUrl, to) : "";
            if (u.Length == 0) { Toast(Loc.T("tr.cant"), "fa-language"); return; }
            var remember = to == s.Language ? "" : to;
            if (remember != s.TranslateTo) { s.TranslateTo = remember; App.SaveSettings(); }
            t.Navigate(u);
        }

        void MediaAction(string cmd)
        {
            var t = Active;
            if (t == null || !t.IsWeb) return;
            var url = t.DisplayUrl;
            switch (cmd)
            {
                case "player": _ = MediaTools.Play(this, t, url); break;
                case "pip": t.EnterPip(); break;
                case "music": _ = MediaTools.Audio(this, t, url); break;
                case "convert": _ = MediaTools.ToConvert(this, t, url); break;
                case "video": _ = MediaTools.DownloadVideo(this, t, url); break;
            }
        }

        void CaptureCommand(string mode)
        {
            var t = Active;
            if (t?.View == null || !t.View.IsBrowserInitialized) return;
            switch (mode)
            {
                case "area":
                    t.AwaitingCapture = true;
                    t.View.ExecuteScriptAsync(WebEnv.CaptureAreaScript(Loc.T("cap.areaHint")));
                    FocusPage();
                    break;
                case "visible": _ = Capture.Visible(t); break;
                case "full": _ = Capture.Full(t); break;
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
                case "capture": OpenFlyout("capture", default(JsonElement)); break;
                case "reader": t?.ToggleReader(); break;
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
                case "viewSource": if (t != null) ViewSource(t); break;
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
                    else ExtraCommand(cmd);
                    break;
            }
        }

        // ------------------------------------------------------------------ navigation helpers

        public void Go(string text, bool newTab)
        {
            var sel = Suggest.IsOpen && Suggest.Kind == "suggest" && _suggSel > 0 && _suggSel < _sugg.Count ? _sugg[_suggSel].url : null;
            Suggest.Hide();
            if (sel != null && OpenSpecial(sel)) return;
            if (sel == null && text.Trim().StartsWith("@") && _sugg.Count > 0 && OpenSpecial(_sugg[0].url)) return;
            var kw = sel == null ? SearchKeywords.Expand(text, App.Settings.KeywordList()) : null;
            var url = sel ?? (kw != null ? kw.Value.url : UrlInput.Resolve(text, App.Settings.Engine()));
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
            if (OpenSpecial(url)) return;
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
            if (next > 0)
            {
                t.SetZoom(next);
                if (t.IsWeb && !IsPrivate) App.Sites.SetZoom(t.Host, next);   // remembered for the site
            }
        }

        public void ToggleVertical()
        {
            App.Settings.VerticalTabs = !App.Settings.VerticalTabs;
            App.SaveSettings();
            App.ApplySettingsEverywhere();
        }

        void TabCommand(BrowserTab? x, string cmd, string gid = "")
        {
            if (x == null) return;
            switch (cmd)
            {
                case "newGroup":
                {
                    var g = NewGroup(x);
                    Shell.Send(new { type = "editGroup", gid = g.Id });
                    break;
                }
                case "toGroup": { var g = GroupById(gid); if (g != null) JoinGroup(x, g); break; }
                case "ungroupTab": LeaveGroup(x); break;
                case "sleep": x.Sleep(); break;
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
                if (t == null || (t.IsInternal && !t.IsReader)) return;
                bool isNew = !App.Bookmarks.IsBookmarked(t.DisplayUrl);
                _starNode = App.Bookmarks.FindByUrl(t.DisplayUrl) ?? App.Bookmarks.Add(t.DisplayTitle, t.DisplayUrl);
                m = JsonDocument.Parse(JsonSerializer.Serialize(new { isNew })).RootElement;
            }
            var rect = m.ValueKind == JsonValueKind.Object ? WebUi.Rect(m) : Rect.Empty;
            bool atPoint = kind == "tabmenu" || kind == "favmenu" || kind == "groupmenu";
            if (kind == "palette" && rect.IsEmpty) { rect = new Rect(Math.Max(0, (ShellView.ActualWidth - 560) / 2 + 12), 46, 0, 0); atPoint = true; }
            if (rect.IsEmpty) rect = new Rect(ActualWidth - 60, 44, 36, 32);
            Flyout.Show(kind, FlyoutData(kind, m), rect, alignRight: !atPoint && rect.X > ActualWidth / 2, atPoint: atPoint);
        }

        /// <summary>The keys of every command as they are now (the user may have changed them): written at the right of the menus.</summary>
        static Dictionary<string, string> Keys() => Hotkeys.Commands.ToDictionary(c => c.cmd, c => Hotkeys.KeyOf(c.cmd, App.Settings.Hotkeys));

        public object FlyoutData(string kind, JsonElement m)
        {
            var t = Active;
            var s = App.Settings;
            switch (kind)
            {
                case "menu": return new { zoom = t?.Zoom ?? 100, web = t?.IsWeb == true, canRead = t != null && (t.IsPage || t.IsReader), update = App.Ready?.Version ?? "",
                                          onTop = Topmost, dark = t != null && WebEnv.DarkFor(t.Host), keys = Keys() };
                case "groupmenu":
                {
                    var g = GroupById(WebUi.Str(m, "gid"));
                    if (g == null) return new { };
                    return new
                    {
                        id = g.Id, title = g.Title, color = g.Color, collapsed = g.Collapsed,
                        colors = GroupColors.Names.Select(c => new { name = c, hex = GroupColors.Hex(c), title = Loc.T("grp.color." + c) }).ToList(),
                    };
                }
                case "media":
                {
                    object App_(ArtCoreApp a, string path) => new { found = ArtCoreApps.Find(a, path).Length > 0, name = a.Name };
                    return new
                    {
                        title = t?.IsWeb == true ? t.DisplayTitle : "", web = t?.IsWeb == true, quality = s.PlayerQuality, qualities = YtDlp.Qualities,
                        player = App_(ArtCoreApps.Player, s.PlayerPath), music = App_(ArtCoreApps.Music, s.MusicPath), convert = App_(ArtCoreApps.Convert, s.ConvertPath),
                    };
                }
                case "translate":
                {
                    var to = s.TranslateTarget();
                    return new
                    {
                        translated = t != null && PageTranslate.IsTranslated(t.DisplayUrl), to, toName = Loc.T("lang." + to.Replace("-", "")),
                        offer = s.OfferTranslate, can = t?.IsWeb == true,
                        langs = PageTranslate.Languages.Select(l => new { code = l, name = Loc.T("lang." + l.Replace("-", "")) }).ToList(),
                    };
                }
                case "capture": return new { web = t?.View != null };
                case "tabactions":
                    return new
                    {
                        vertical = s.VerticalTabs, dupes = DuplicateCount(), asleep = Tabs.Count(x => x.Asleep || !x.IsCreated),
                        awake = Tabs.Count(x => x.View != null && x != Active),
                        tabs = Tabs.Select(x => new { id = x.Id, title = x.DisplayTitle, url = x.DisplayUrl, favicon = x.DisplayFavicon, active = x == Active,
                                                      asleep = x.Asleep || !x.IsCreated }).ToList(),
                        sets = App.TabSets.Data.Sets.Select(x => new { id = x.Id, name = x.Name, count = x.Window.Tabs.Count,
                                                                      date = x.Saved.ToLocalTime().ToString("g", Loc.Culture) }).ToList(),
                        remote = IsPrivate ? null : SyncService.OtherPcs().Select(pc => new
                        {
                            name = pc.Machine, date = pc.Written.ToLocalTime().ToString("g", Loc.Culture),
                            tabs = pc.Windows!.SelectMany(x => x.Tabs).Take(200)
                                     .Select(x => new { title = x.Title.Length > 0 ? x.Title : HistoryStore.Bare(x.Url), url = x.Url, favicon = App.ClosedFavicon(x.Url) }).ToList(),
                        }).ToList(),
                        closed = App.Session.Closed.Take(8).Select(c => new { title = c.Title, url = c.Url, favicon = App.ClosedFavicon(c.Url) }).ToList(),
                    };
                case "tabmenu":
                {
                    var x = m.ValueKind == JsonValueKind.Object ? TabById(m) : null;
                    if (x == null) return new { };
                    return new
                    {
                        id = x.Id, pinned = x.Pinned, muted = x.Muted, count = Tabs.Count, index = Tabs.IndexOf(x), closedCount = App.Session.Closed.Count,
                        @internal = x.IsInternal, vertical = s.VerticalTabs, group = x.Group?.Id ?? "",
                        canSleep = x != Active && x.View != null && !x.InPip && !x.Audible,
                        groups = Groups.Where(g => g != x.Group).Select(g => new { id = g.Id, title = g.Title, color = GroupColors.Hex(g.Color) }).ToList(),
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
                        adOn = s.AdBlock, adHere = s.AdBlock && !s.IsAdBlockAllowed(t.Host), blocked = t.Blocked, popups = t.Popups, blockedSite = App.AdStats.Site(t.Host),
                        logins = App.Passwords.For(t.DisplayUrl).Count,
                        web = t.IsWeb, dark = WebEnv.DarkFor(t.Host), zoom = App.Sites.Zoom(t.Host),
                        perms = SiteSetting.Permissions.Select(p => new { key = p, value = App.Sites.Get(t.Host, p), name = Loc.T("perm." + p) }).ToList(),
                    };
                }
                case "qr": return new { url = t?.DisplayUrl ?? "", title = t?.DisplayTitle ?? "" };
                case "extensions": return new { list = ExtensionManager.Rows() };
                case "nowplaying": return NowPlayingData();
                case "workspaces": return WorkspacesData();
                case "reading":
                    return new
                    {
                        collections = App.Reading.Data.Collections,
                        items = App.Reading.Data.Items.Select(i => new { id = i.Id, url = i.Url, title = i.Title, favicon = i.Favicon, read = i.Read,
                                                                          collection = i.Collection, date = i.Added.ToLocalTime().ToString("d", Loc.Culture) }).ToList(),
                        canAdd = t != null && (t.IsPage || t.IsReader) && !App.Reading.Has(t.DisplayUrl),
                    };
                case "palette": return PaletteData();
                case "profiles":
                {
                    var list = Profiles.Load(AppPaths.MainDataDir, Loc.T("prof.main"));
                    return new
                    {
                        current = AppPaths.Profile,
                        profiles = list.Profiles.Select(p => new { folder = p.Folder, name = p.Name, color = GroupColors.Hex(p.Color) }).ToList(),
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
            if (q.StartsWith("@"))
            {
                ScopedSuggestions(q, list);
                _sugg = list;
                _suggSel = 0;
                if (list.Count == 0) Suggest.Hide(); else ShowSuggest();
                return;
            }
            var kw = SearchKeywords.Expand(q, App.Settings.KeywordList());
            if (kw != null)
                list.Add(new Sugg { kind = "search", text = q.Substring(q.IndexOf(' ') + 1), detail = Loc.T("address.searchIn", kw.Value.kw.Name), url = kw.Value.url });
            if (UrlInput.TryAsAddress(q, out var url))
                list.Add(new Sugg { kind = "go", text = q, detail = Loc.T("address.open"), url = url });
            list.Add(new Sugg { kind = "search", text = q, detail = Loc.T("address.searchIn", engine.Name), url = engine.UrlFor(q) });
            var seen = new HashSet<string>(list.Select(x => x.url));
            foreach (var s in TabMatches(q, 2)) { list.Add(s); seen.Add(s.detail); }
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
                if (no != _suggNo || !Suggest.IsOpen || Suggest.Kind != "suggest") return;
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
            if (Suggest.IsOpen && Suggest.Kind == "suggest") Suggest.Update(data);
            else Suggest.Show("suggest", data, new Rect(_addrRect.X, _addrRect.Y, _addrRect.Width, _addrRect.Height), false, false);
        }

        void SuggestKey(string key)
        {
            if (key == "Escape") { Suggest.Hide(); return; }
            if (!Suggest.IsOpen || Suggest.Kind != "suggest" || _sugg.Count == 0) return;
            _suggSel = (_suggSel + (key == "ArrowDown" ? 1 : -1) + _sugg.Count) % _sugg.Count;
            var s = _sugg[_suggSel];
            Shell.Send(new { type = "setAddress", text = s.kind == "search" ? s.text : s.url });
            ShowSuggest();
        }
    }
}
