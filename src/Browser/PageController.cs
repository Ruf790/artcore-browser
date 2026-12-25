using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    /// <summary>The browser's own pages inside tabs: the new tab page, settings, the error page.</summary>
    public sealed class PageController
    {
        readonly MainWindow _w;
        public PageController(MainWindow w)
        {
            _w = w;
            SyncService.Changed += OnSyncChanged;
        }

        public void Detach() => SyncService.Changed -= OnSyncChanged;

        void OnSyncChanged()
        {
            foreach (var t in _w.Tabs.Where(x => x.IsSettings && x.PageUi?.Ready == true)) Reply(t);
        }

        static string Kind(BrowserTab t)
        {
            if (t.ErrorUrl.Length > 0) return "error";
            if (t.IsReader) return "reader";
            if (t.IsSource) return "source";
            if (t.Url.StartsWith(AppInfo.Scheme + "://history", StringComparison.OrdinalIgnoreCase)) return "history";
            if (t.Url.StartsWith(AppInfo.Scheme + "://tasks", StringComparison.OrdinalIgnoreCase)) return "tasks";
            if (Capture.IsMarkup(t.Url)) return "markup";
            if (t.IsNewTab) return "newtab";
            if (t.IsSettings) return "settings";
            if (t.Url.StartsWith(AppInfo.Scheme + "://error", StringComparison.OrdinalIgnoreCase)) return "error";
            return "";
        }

        public void OnActivated(BrowserTab t) { }

        public void Handle(BrowserTab t, string type, JsonElement m)
        {
            var ui = t.PageUi;
            if (ui == null) return;
            var kind = Kind(t);
            Program.Trace("page message " + type + " kind=" + kind + " url=" + t.Url);
            if (type == "ready") { ui.Reset(); ui.OnReady(Init(t, kind)); Program.Mark("first page"); return; }
            switch (kind)
            {
                case "newtab": NewTab(t, type, m); break;
                case "settings": Settings(t, type, m); break;
                case "error":
                    if (type == "retry") t.Navigate(WebUi.Str(m, "url"));
                    if (type == "http")
                    {
                        var u = WebUi.Str(m, "url");
                        if (u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                        {
                            App.Sites.SetHttpOk(UrlInput.HostOf(u), true);
                            t.HttpsTried = "";
                            t.Navigate("http://" + u.Substring(8));
                        }
                    }
                    break;
                case "reader": Reader(t, type, m); break;
                case "history": HistoryPage(t, type, m); break;
                case "tasks": _ = TaskStats.Handle(_w, t, type, m); break;
                case "markup": Markup(t, type, m); break;
                case "source":
                    if (type == "open") { var p = UrlInput.SourcePage(t.Url); if (p.Length > 0) _w.AddTab(p, true, t); }
                    break;
            }
        }

        object Init(BrowserTab t, string kind)
        {
            var s = App.Settings;
            switch (kind)
            {
                case "newtab":
                    return new
                    {
                        type = "init", strings = WebUi.Strings(), lang = Loc.Lang, accent = Theme.Accent, dark = Theme.IsDark || _w.IsPrivate, priv = _w.IsPrivate,
                        engine = s.Engine().Name, showTiles = s.NewTabShowTiles && !_w.IsPrivate, tiles = Tiles(), bg = _w.IsPrivate ? null : NewTabLook.Background(),
                    };
                case "settings":
                    var section = t.Url.Length > AppInfo.SettingsUrl.Length ? t.Url.Substring(AppInfo.SettingsUrl.Length).Trim('/') : "";
                    return new { type = "init", strings = WebUi.Strings(), lang = Loc.Lang, accent = Theme.Accent, dark = Theme.IsDark, settings = Values(), extra = Extra(), section };
                case "reader":
                {
                    object? article = null;
                    if (t.ReaderArticle.Length > 0)
                    {
                        try { using (var doc = JsonDocument.Parse(t.ReaderArticle)) article = doc.RootElement.Clone(); } catch (Exception) { }
                    }
                    return new
                    {
                        type = "init", strings = WebUi.Strings(), lang = Loc.Lang, accent = Theme.Accent, dark = Theme.IsDark || _w.IsPrivate, article, source = t.DisplayUrl,
                        prefs = new { size = s.ReaderFontSize, theme = s.ReaderTheme, serif = s.ReaderSerif, width = s.ReaderWidth },
                    };
                }
                case "history": return new { type = "init", strings = WebUi.Strings(), lang = Loc.Lang, accent = Theme.Accent, dark = Theme.IsDark || _w.IsPrivate, entries = HistoryEntries() };
                case "tasks": return new { type = "init", strings = WebUi.Strings(), lang = Loc.Lang, accent = Theme.Accent, dark = Theme.IsDark || _w.IsPrivate };
                case "markup":
                {
                    var p = Capture.Allowed(Capture.PathOf(t.Url));
                    return new { type = "init", strings = WebUi.Strings(), lang = Loc.Lang, accent = Theme.Accent, dark = Theme.IsDark || _w.IsPrivate,
                                 path = p, file = System.IO.Path.GetFileName(p), img = p.Length > 0 ? AppInfo.MarkupUrl + "img?f=" + Uri.EscapeDataString(p) : "" };
                }
                case "source":
                {
                    var page = UrlInput.SourcePage(t.Url);
                    if (t.SourceText.Length == 0) _ = LoadSource(t, page);
                    return new { type = "init", strings = WebUi.Strings(), lang = Loc.Lang, accent = Theme.Accent, dark = Theme.IsDark || _w.IsPrivate, page,
                                 text = t.SourceText, loading = t.SourceText.Length == 0 };
                }
                default:
                    return new { type = "init", strings = WebUi.Strings(), lang = Loc.Lang, accent = Theme.Accent, dark = Theme.IsDark || _w.IsPrivate };
            }
        }

        /// <summary>3.1: the screenshot notes editor's buttons.</summary>
        void Markup(BrowserTab t, string type, JsonElement m)
        {
            var path = Capture.Allowed(Capture.PathOf(t.Url));
            if (type == "show") { if (path.Length > 0) App.ShowInFolder(path); return; }
            byte[] png;
            try { png = Convert.FromBase64String(WebUi.Str(m, "data")); }
            catch (FormatException) { return; }
            if (png.Length == 0) return;
            if (type == "copy") { Capture.ToClipboard(png); _w.Toast(Loc.T("mk.copied"), "fa-copy"); return; }
            if (type != "save") return;
            // Без этого «Сохранить» молча не срабатывал, когда снимка нет в папке скриншотов (или его перенесли).
            if (path.Length == 0) { _w.Toast(Loc.T("mk.cantSave"), "fa-triangle-exclamation"); return; }
            try
            {
                var saved = Capture.SaveMarkup(path, png, WebUi.Bool(m, "copy"));
                Capture.ToClipboard(png);
                t.PageUi?.Send(new { type = "saved", file = System.IO.Path.GetFileName(saved) });
                _w.Toast(Loc.T("mk.saved", System.IO.Path.GetFileName(saved)), "fa-floppy-disk", Loc.T("cap.open"), () => App.OpenFile(saved), 8);
            }
            catch (Exception ex) { _w.Toast(Loc.T("cap.failed", ex.Message), "fa-triangle-exclamation"); }
        }

        async Task LoadSource(BrowserTab t, string page)
        {
            var text = await MainWindow.FetchSource(page);
            if (!t.IsSource || UrlInput.SourcePage(t.Url) != page) return;
            t.SourceText = text;
            t.PageUi?.Send(new { type = "source", text });
        }

        // ------------------------------------------------------------------ the history page

        static object HistoryEntries() =>
            App.History.Search("", 20000).Select(h => new
            {
                url = h.Url, title = h.Title, favicon = h.Favicon, visits = h.Visits, host = UrlInput.HostOf(h.Url),
                t = (long)(h.LastVisit.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds,
            }).ToList();

        void HistoryPage(BrowserTab t, string type, JsonElement m)
        {
            switch (type)
            {
                case "open": _w.OpenFromPage(t, WebUi.Str(m, "url"), WebUi.Bool(m, "newTab")); return;
                case "remove":
                    if (m.TryGetProperty("urls", out var urls) && urls.ValueKind == JsonValueKind.Array)
                        foreach (var u in urls.EnumerateArray()) App.History.Remove(u.GetString() ?? "");
                    break;
                case "removeSite":
                {
                    var host = WebUi.Str(m, "host");
                    foreach (var e in App.History.Search("", 100000).Where(e => UrlInput.HostOf(e.Url) == host).ToList()) App.History.Remove(e.Url);
                    break;
                }
                case "clear":
                {
                    var hours = WebUi.Int(m, "hours");
                    App.History.Clear(hours > 0 ? DateTime.UtcNow.AddHours(-hours) : (DateTime?)null);
                    break;
                }
                default: return;
            }
            App.History.Save();
            t.PageUi?.Send(new { type = "entries", entries = HistoryEntries() });
        }

        // ------------------------------------------------------------------ reading view

        void Reader(BrowserTab t, string type, JsonElement m)
        {
            var s = App.Settings;
            switch (type)
            {
                case "readerPrefs":
                    s.ReaderFontSize = WebUi.Int(m, "size", s.ReaderFontSize);
                    s.ReaderTheme = WebUi.Str(m, "theme");
                    s.ReaderSerif = WebUi.Bool(m, "serif");
                    s.ReaderWidth = WebUi.Int(m, "width", s.ReaderWidth);
                    s.Normalize();
                    App.SaveSettings();
                    break;
                case "original":
                    var src = t.DisplayUrl;
                    if (src.StartsWith("http", StringComparison.OrdinalIgnoreCase)) t.Navigate(src);
                    break;
            }
        }

        /// <summary>Theme, language, tiles changed: every open page of ours gets its data again.</summary>
        public void BroadcastInit()
        {
            foreach (var t in _w.Tabs)
            {
                var kind = Kind(t);
                if (kind.Length > 0 && t.PageUi?.Ready == true) t.PageUi.Send(Init(t, kind));
            }
            _w.Flyout.Reinit();
            _w.Suggest.Reinit();
        }

        public void ShowSection(BrowserTab t, string section) => t.PageUi?.Send(new { type = "section", section });

        // ------------------------------------------------------------------ new tab page

        List<object> Tiles()
        {
            var s = App.Settings;
            var tiles = new List<Tile>();
            foreach (var p in s.PinnedTiles) tiles.Add(new Tile { Title = p.Title, Url = p.Url, Icon = App.History.FaviconForHost(UrlInput.HostOf(p.Url)) });
            var hidden = new HashSet<string>(s.HiddenTiles);
            foreach (var x in App.History.TopSites(20, hidden))
            {
                if (tiles.Count >= 9) break;
                if (!tiles.Exists(y => DomainUtil.Registrable(UrlInput.HostOf(y.Url)) == DomainUtil.Registrable(UrlInput.HostOf(x.Url)))) tiles.Add(x);
            }
            if (tiles.Count == 0)
                foreach (var d in DefaultTiles)
                    if (!hidden.Contains(UrlInput.HostOf(d.Url))) tiles.Add(d);
            return tiles.Select(x => (object)new { title = x.Title, url = x.Url, icon = x.Icon }).ToList();
        }

        static readonly Tile[] DefaultTiles =
        {
            new Tile { Title = "YouTube", Url = "https://www.youtube.com/" },
            new Tile { Title = "Google", Url = "https://www.google.com/" },
            new Tile { Title = "Wikipedia", Url = "https://www.wikipedia.org/" },
            new Tile { Title = "GitHub", Url = "https://github.com/" },
            new Tile { Title = "ArtCore", Url = "https://github.com/Ruf790" },
        };

        void NewTab(BrowserTab t, string type, JsonElement m)
        {
            var s = App.Settings;
            switch (type)
            {
                case "search":
                    var q = WebUi.Str(m, "q");
                    if (q.Trim().Length > 0) _w.Navigate(UrlInput.Resolve(q, s.Engine()), false);
                    break;
                case "hideTile":
                    var url = WebUi.Str(m, "url");
                    s.PinnedTiles.RemoveAll(x => x.Url == url);
                    var host = UrlInput.HostOf(url);
                    if (host.Length > 0 && !s.HiddenTiles.Contains(host)) s.HiddenTiles.Add(host);
                    App.SaveSettings();
                    App.BroadcastPages();
                    break;
                case "addTile":
                    var r = Dialogs.Input(_w, Loc.T("newtab.addTitle"), new[] { Loc.T("fav.name"), Loc.T("fav.url") }, new[] { "", "" });
                    if (r == null || !UrlInput.TryAsAddress(r[1], out var u)) break;
                    s.PinnedTiles.Add(new Tile { Title = r[0].Trim().Length > 0 ? r[0].Trim() : HistoryStore.SiteTitle(UrlInput.HostOf(u)), Url = u });
                    s.HiddenTiles.Remove(UrlInput.HostOf(u));
                    App.SaveSettings();
                    App.BroadcastPages();
                    break;
                case "settings":
                    _w.OpenSettings(WebUi.Str(m, "section"));
                    break;
            }
        }

        // ------------------------------------------------------------------ settings page

        static Dictionary<string, object> Values()
        {
            var s = App.Settings;
            return new Dictionary<string, object>
            {
                ["Theme"] = s.Theme, ["Language"] = s.Language, ["VerticalTabs"] = s.VerticalTabs, ["VerticalTabsCollapsed"] = s.VerticalTabsCollapsed,
                ["ConfirmCloseTabs"] = s.ConfirmCloseTabs, ["FavoritesBar"] = s.FavoritesBar, ["ShowHomeButton"] = s.ShowHomeButton,
                ["HomePage"] = s.HomePage, ["ShowFavoritesButton"] = s.ShowFavoritesButton, ["ShowHistoryButton"] = s.ShowHistoryButton,
                ["ShowDownloadsButton"] = s.ShowDownloadsButton, ["NewTabShowTiles"] = s.NewTabShowTiles, ["Startup"] = s.Startup,
                ["StartupPages"] = s.StartupPages, ["SearchEngine"] = s.SearchEngine, ["CustomSearchUrl"] = s.CustomSearchUrl,
                ["SearchSuggestions"] = s.SearchSuggestions, ["AdBlock"] = s.AdBlock, ["DoNotTrack"] = s.DoNotTrack,
                ["BlockThirdPartyCookies"] = s.BlockThirdPartyCookies, ["ClearOnExit"] = s.ClearOnExit, ["SavePasswords"] = s.SavePasswords,
                ["Autofill"] = s.Autofill, ["AskWhereToSave"] = s.AskWhereToSave, ["OpenDownloadsPanel"] = s.OpenDownloadsPanel,
                ["FastDownloads"] = s.FastDownloads, ["DownloadThreads"] = s.DownloadThreads.ToString(), ["DownloadSpeedLimitKb"] = s.DownloadSpeedLimitKb.ToString(),
                ["TorrentsToClient"] = s.TorrentsToClient, ["MagnetsToClient"] = s.MagnetsToClient, ["CheckUpdates"] = s.CheckUpdates, ["AutoInstallUpdates"] = s.AutoInstallUpdates, ["ExtensionsOn"] = s.ExtensionsOn, ["TabPreviews"] = s.TabPreviews, ["SystemMediaControls"] = s.SystemMediaControls, ["NewTabBackground"] = s.NewTabBackground, ["SaveCards"] = s.SaveCards, ["FormHistory"] = s.FormHistory, ["EfficiencyMode"] = s.EfficiencyMode, ["ClearOnExitKeep"] = s.ClearOnExitKeep, ["FreezeCollapsedGroups"] = s.FreezeCollapsedGroups,
                ["MediaButton"] = s.MediaButton, ["PlayerQuality"] = s.PlayerQuality.ToString(), ["TranslateTo"] = s.TranslateTo,
                ["OfferTranslate"] = s.OfferTranslate, ["SyncPasswords"] = s.SyncPasswords, ["SyncHistory"] = s.SyncHistory, ["SyncTabs"] = s.SyncTabs,
                ["SleepTabs"] = s.SleepTabs, ["HttpsOnly"] = s.HttpsOnly, ["DnsOverHttps"] = s.DnsOverHttps, ["DohServer"] = s.DohServer,
                ["ProxyMode"] = s.ProxyMode, ["ProxyServer"] = s.ProxyServer, ["ProxyBypass"] = s.ProxyBypass, ["AddressFill"] = s.AddressFill,
                ["Spellcheck"] = s.Spellcheck, ["MouseGestures"] = s.MouseGestures, ["DarkSites"] = s.DarkSites, ["HideCookieBanners"] = s.HideCookieBanners,
                ["SidebarButton"] = s.SidebarButton, ["ReadVoice"] = s.ReadVoice, ["ReadRate"] = s.ReadRate.ToString(), ["SleepAfterMinutes"] = s.SleepAfterMinutes.ToString(), ["SleepExcept"] = s.SleepExcept,
            };
        }

        static Dictionary<string, object> Extra()
        {
            var s = App.Settings;
            var f = WebEnv.Filters;
            var builtIn = Core.Settings.FilterLists_Default().Select(x => x.Url).ToList();
            return new Dictionary<string, object>
            {
                ["engines"] = SearchEngines.All.Select(e => new { id = e.Id, name = e.Name }).ToList(),
                ["ad"] = new { network = f.NetworkRules, cosmetic = f.CosmeticRules },
                ["lists"] = s.FilterLists.Select(l => new
                {
                    name = l.Name, url = l.Url, enabled = l.Enabled, rules = l.Rules, builtIn = builtIn.Contains(l.Url),
                    updated = l.Updated > DateTime.MinValue.AddDays(1) ? l.Updated.ToLocalTime().ToString("g", Loc.Culture) : "",
                }).ToList(),
                ["myFilters"] = FilterLists.LoadCustomRules(),
                ["allowed"] = s.AdBlockAllowSites.ToList(),
                ["dlFolder"] = Downloads.Folder(),
                ["client"] = ArtCoreApps.FindClient(s.ClientPath),
                ["extensions"] = ExtensionManager.Rows(),
                ["accent"] = Theme.Accent,
                ["toolbar"] = Toolbar.Layout(s).Select(x => new { x.id, x.mode, auto = Toolbar.CanAuto(x.id) }).ToList(),
                ["adStats2"] = new
                {
                    total = App.AdStats.Data.Total.ToString("N0", Loc.Culture), since = App.AdStats.Data.Since.ToLocalTime().ToString("d", Loc.Culture),
                    top = App.AdStats.Top(10).Select(x => new { x.host, x.count }).ToList(),
                },
                ["profiles"] = SafeProfiles().Select(p => new { id = p.Id, title = p.Title, browser = p.Browser, fav = p.HasBookmarks, hist = p.HasHistory, firefox = p.Firefox, pw = p.HasLogins, cards = p.HasCards }).ToList(),
                ["sleepChoices"] = TabTools.SleepChoices.Select(x => new { value = x.ToString(), name = x < 60 ? Loc.T("sleep.min", x) : Loc.T("sleep.hours", x / 60) }).ToList(),
                ["about"] = new { version = AppInfo.Version, engine = CefSetup.EngineVersion, data = AppPaths.DataDir, portable = AppPaths.IsPortable },
                ["passwords"] = PasswordRows(),
                ["cards"] = App.Cards.Data.Cards.Select(c => new { id = c.Id, masked = CardTools.Masked(c), name = c.Name, exp = CardTools.Expiry(c), nick = c.Nickname }).ToList(),
                ["formHistory"] = App.FormHistory.Data.Entries.Count,
                ["leakStatus"] = LeakStatus,
                ["clearWhat"] = s.ClearOnExitWhat,
                ["sites"] = App.Sites.Data.Sites.OrderBy(x => x.Host).Select(x => new
                {
                    host = x.Host, zoom = x.Zoom, dark = x.DarkMode, httpOk = x.HttpOk,
                    perms = SiteSetting.Permissions.Select(p => new { key = p, value = x.Get(p) }).ToList(),
                }).ToList(),
                ["permNames"] = SiteSetting.Permissions.ToDictionary(p => p, p => Loc.T("perm." + p)),
                ["addresses"] = s.Addresses,
                ["hotkeys"] = Hotkeys.Commands.Select(c => new { cmd = c.cmd, name = Loc.T("cmd." + c.cmd), key = Hotkeys.KeyOf(c.cmd, s.Hotkeys),
                                                                  custom = s.Hotkeys.ContainsKey(c.cmd), def = c.key }).ToList(),
                ["gestures"] = Gestures.Map.Select(g => new { strokes = g.strokes, name = Loc.T("cmd." + g.cmd) }).ToList(),
                ["keywords"] = s.KeywordList(),
                ["voices"] = ReadAloud.Voices().Select(v => new { name = v.name, culture = v.culture }).ToList(),
                ["spellLangs"] = new[] { "ru", "en-US", "en-GB", "bg", "uk", "de", "fr", "es", "it", "pl" }
                    .Select(l => new { code = l, name = Loc.Has("lang." + l.Replace("-", "")) ? Loc.T("lang." + l.Replace("-", "")) : l, on = s.SpellLanguages.Contains(l) }).ToList(),
                ["sidebarApps"] = s.SidebarApps.Select(a => new { name = a.Keyword == "notes" ? Loc.T("side.notes") : a.Name, url = a.Url }).ToList(),
                ["never"] = App.Passwords.Data.Never.ToList(),
                ["apps"] = new[] { ("player", ArtCoreApps.Player), ("music", ArtCoreApps.Music), ("convert", ArtCoreApps.Convert) }
                    .Select(a => new { key = a.Item1, name = a.Item2.Name, path = MediaTools.Exe(a.Item2) }).ToList(),
                ["qualities"] = YtDlp.Qualities.Select(q => new { value = q.ToString(), name = q == 0 ? Loc.T("media.best") : q + "p" }).ToList(),
                ["ytdlp"] = MediaTools.HasYtDlp,
                ["musicFolder"] = MediaTools.MusicFolder(),
                ["captureFolder"] = Capture.Folder(),
                ["langs"] = PageTranslate.Languages.Select(l => new { code = l, name = Loc.T("lang." + l.Replace("-", "")) }).ToList(),
                ["uiLang"] = Loc.T("lang." + s.Language),
                ["sync"] = new
                {
                    historyOff = s.SyncHistory && !s.HistoryIsSynced(),
                    folder = s.SyncFolder, hasKey = s.SyncKey.Length > 0, machines = SyncService.Machines, status = SyncService.Status, error = SyncService.Error,
                    last = s.LastSync > DateTime.MinValue.AddDays(1) ? s.LastSync.ToLocalTime().ToString("g", Loc.Culture) : "",
                },
            };
        }

        /// <summary>Logins whose password was found in known leaks (the last check; kept while the browser runs).</summary>
        public static HashSet<string> Leaked = new HashSet<string>();
        public static string LeakStatus = "";

        /// <summary>Have I Been Pwned, k-anonymity: only the first 5 letters of each password's SHA-1 leave the computer.</summary>
        async void CheckLeaks(BrowserTab t)
        {
            LeakStatus = Loc.T("leak.checking");
            Reply(t);
            var found = new HashSet<string>();
            int failed = 0;
            try
            {
                var byPrefix = App.Passwords.Data.Logins.Select(l => (l, h: PwnedPasswords.Split(App.Passwords.Reveal(l)))).GroupBy(x => x.h.prefix).ToList();
                using (var http = Updater.Http())
                {
                    http.DefaultRequestHeaders.Add("Add-Padding", "true");
                    foreach (var g in byPrefix)
                    {
                        try
                        {
                            var answer = await http.GetStringAsync(PwnedPasswords.RangeUrl + g.Key);
                            foreach (var x in g) if (PwnedPasswords.Count(answer, x.h.suffix) > 0) found.Add(x.l.Id);
                        }
                        catch (Exception) { failed++; }
                    }
                }
                Leaked = found;
                LeakStatus = failed > 0 && failed == byPrefix.Count ? Loc.T("leak.failed")
                           : found.Count == 0 ? Loc.T("leak.none", App.Passwords.Data.Logins.Count) : "";
            }
            catch (Exception ex) { LeakStatus = Loc.T("leak.failed") + " " + ex.Message; }
            Reply(t);
        }

        static object PasswordRows()
        {
            var logins = App.Passwords.Data.Logins.OrderBy(l => l.Origin).ToList();
            var (weak, reused) = PasswordTools.Health(logins.Select(l => (l.Id, l.Origin, App.Passwords.Reveal(l))));
            return logins.Select(l => new
            {
                id = l.Id, origin = l.Origin, user = l.User, favicon = App.History.FaviconForHost(UrlInput.HostOf(l.Origin)), shown = "",
                weak = weak.Contains(l.Id), reused = reused.Contains(l.Id), leaked = Leaked.Contains(l.Id),
            }).ToList();
        }

        static List<BrowserProfile> SafeProfiles()
        {
            try { return Importer.Profiles(); } catch (Exception) { return new List<BrowserProfile>(); }
        }

        void Reply(BrowserTab t, bool extra = true) =>
            t.PageUi?.Send(extra ? (object)new { type = "settings", settings = Values(), extra = Extra() } : new { type = "settings", settings = Values() });

        void Status(BrowserTab t, string key, string text)
        {
            var d = new Dictionary<string, object> { ["type"] = "status", [key] = text };
            t.PageUi?.Send(d);
        }

        void Settings(BrowserTab t, string type, JsonElement m)
        {
            if (type == "set") { Set(t, WebUi.Str(m, "key"), m.GetProperty("value")); return; }
            if (type == "action") { _ = Action(t, WebUi.Str(m, "a"), m); return; }
        }

        void Set(BrowserTab t, string key, JsonElement v)
        {
            var s = App.Settings;
            string str = v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
            bool b = v.ValueKind == JsonValueKind.True;
            switch (key)
            {
                case "Theme": s.Theme = str; break;
                case "Language": s.Language = str; break;
                case "VerticalTabs": s.VerticalTabs = b; break;
                case "VerticalTabsCollapsed": s.VerticalTabsCollapsed = b; break;
                case "ConfirmCloseTabs": s.ConfirmCloseTabs = b; break;
                case "FavoritesBar": s.FavoritesBar = str; break;
                case "ShowHomeButton": s.ShowHomeButton = b; break;
                case "HomePage": s.HomePage = str.Trim(); break;
                case "ShowFavoritesButton": s.ShowFavoritesButton = b; break;
                case "ShowHistoryButton": s.ShowHistoryButton = b; break;
                case "ShowDownloadsButton": s.ShowDownloadsButton = b; break;
                case "NewTabShowTiles": s.NewTabShowTiles = b; break;
                case "Startup": s.Startup = str; break;
                case "StartupPages":
                    s.StartupPages = v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList() : new List<string>();
                    break;
                case "SearchEngine": s.SearchEngine = str; break;
                case "CustomSearchUrl": s.CustomSearchUrl = str.Trim(); break;
                case "SearchSuggestions": s.SearchSuggestions = b; break;
                case "AdBlock": s.AdBlock = b; break;
                case "DoNotTrack": s.DoNotTrack = b; break;
                case "BlockThirdPartyCookies": s.BlockThirdPartyCookies = b; break;
                case "ClearOnExit": s.ClearOnExit = b; SyncService.Options(); break;
                case "SavePasswords": s.SavePasswords = b; break;
                case "Autofill": s.Autofill = b; break;
                case "AskWhereToSave": s.AskWhereToSave = b; break;
                case "OpenDownloadsPanel": s.OpenDownloadsPanel = b; break;
                case "FastDownloads": s.FastDownloads = b; break;
                case "DownloadThreads": if (int.TryParse(str, out var th)) s.DownloadThreads = Math.Max(1, Math.Min(16, th)); break;
                case "DownloadSpeedLimitKb":
                    if (int.TryParse(str.Trim().Length == 0 ? "0" : str.Trim(), out var kb)) { s.DownloadSpeedLimitKb = Math.Max(0, Math.Min(10_000_000, kb)); DownloadManager.ApplySpeedLimit(); }
                    break;
                case "TorrentsToClient": s.TorrentsToClient = b; break;
                case "MagnetsToClient": s.MagnetsToClient = b; break;
                case "CheckUpdates": s.CheckUpdates = b; break;
                case "AutoInstallUpdates": s.AutoInstallUpdates = b; break;
                case "TabPreviews": s.TabPreviews = b; break;
                case "SaveCards": s.SaveCards = b; break;
                case "EfficiencyMode": s.EfficiencyMode = str == "battery" || str == "always" ? str : ""; foreach (var w in App.Windows) w.SendState(); break;
                case "ClearOnExitKeep": s.ClearOnExitKeep = str; break;
                case "FormHistory": s.FormHistory = b; break;
                case "NewTabBackground":
                    s.NewTabBackground = str == "bing" || str == "image" ? str : "";
                    if (s.NewTabBackground == "image" && !File.Exists(s.NewTabImage)) { s.NewTabBackground = ""; App.SaveSettings(); NewTabLook.PickImage(_w); }
                    App.BroadcastPages();
                    break;
                case "SystemMediaControls": s.SystemMediaControls = b; _w.Toast(Loc.T("ext.restartAny"), "fa-rotate", Loc.T("upd.restart"), App.Restart, 15); break;
                case "FreezeCollapsedGroups": s.FreezeCollapsedGroups = b; break;
                case "ExtensionsOn": s.ExtensionsOn = b; _w.Toast(Loc.T("ext.restart"), "fa-puzzle-piece", Loc.T("upd.restart"), App.Restart, 15); break;
                case "MediaButton": s.MediaButton = b; break;
                case "PlayerQuality": s.PlayerQuality = int.TryParse(str, out var q) ? q : 1080; break;
                case "TranslateTo": s.TranslateTo = str; break;
                case "OfferTranslate": s.OfferTranslate = b; break;
                case "SyncPasswords": s.SyncPasswords = b; break;
                case "SyncHistory": s.SyncHistory = b; SyncService.Options(); _ = SyncService.RunAsync(false, true); break;
                case "SyncTabs": s.SyncTabs = b; SyncService.Options(); _ = SyncService.RunAsync(false, true); break;
                case "SleepTabs": s.SleepTabs = b; break;
                case "HttpsOnly": s.HttpsOnly = b; break;
                case "DnsOverHttps": s.DnsOverHttps = str; break;
                case "DohServer": s.DohServer = str.Trim(); break;
                case "ProxyMode": s.ProxyMode = str; break;
                case "ProxyServer": s.ProxyServer = str.Trim(); break;
                case "ProxyBypass": s.ProxyBypass = str.Trim(); break;
                case "AddressFill": s.AddressFill = b; break;
                case "Spellcheck": s.Spellcheck = b; break;
                case "SpellLanguages":
                    s.SpellLanguages = v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList() : s.SpellLanguages;
                    break;
                case "MouseGestures": s.MouseGestures = b; break;
                case "DarkSites": s.DarkSites = b; break;
                case "HideCookieBanners": s.HideCookieBanners = b; break;
                case "SidebarButton": s.SidebarButton = b; break;
                case "ReadVoice": s.ReadVoice = str; break;
                case "ReadRate": s.ReadRate = int.TryParse(str, out var rr) ? rr : v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0; break;
                case "SleepAfterMinutes": s.SleepAfterMinutes = int.TryParse(str, out var sm) ? sm : 30; break;
                case "SleepExcept":
                    s.SleepExcept = v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => (x.GetString() ?? "").Trim()).Where(x => x.Length > 0).ToList() : new List<string>();
                    break;
                default: return;
            }
            s.Normalize();
            App.SaveSettings();
            switch (key)
            {
                case "Theme": App.ApplyTheme(); break;
                case "Language": Loc.SetLanguage(s.Language); break;
                case "AdBlock": App.RefreshAdBlockEverywhere(); break;
                case "BlockThirdPartyCookies": App.ApplyCookiePolicy(); break;
                case "DnsOverHttps": case "DohServer": case "ProxyMode": case "ProxyServer": case "ProxyBypass": case "Spellcheck": case "SpellLanguages":
                    SitePolicy.ApplyNetwork(err => _w.Dispatcher.BeginInvoke(new Action(() => Status(t, "net", err.Length == 0 ? Loc.T("net.applied") : Loc.T("net.failed", err)))));
                    break;
                case "DarkSites": foreach (var w in App.Windows) w.ApplyDarkEverywhere(); break;
                case "HideCookieBanners": WebEnv.RebuildFilters(); _ = WebEnv.UpdateFiltersAsync(false); break;
                case "SidebarButton": App.ApplySettingsEverywhere(); foreach (var w in App.Windows) w.SendSide(); break;
                case "SearchEngine": case "CustomSearchUrl": case "NewTabShowTiles": App.BroadcastPages(); break;
                default: App.ApplySettingsEverywhere(); break;
            }
            Reply(t, key == "Language");
        }

        async Task Action(BrowserTab t, string a, JsonElement m)
        {
            var s = App.Settings;
            switch (a)
            {
                case "resetTiles":
                    s.PinnedTiles.Clear();
                    s.HiddenTiles.Clear();
                    App.SaveSettings();
                    App.BroadcastPages();
                    break;
                case "useOpenPages":
                    s.StartupPages = _w.Tabs.Where(x => !x.IsInternal).Select(x => x.DisplayUrl).ToList();
                    s.Startup = "pages";
                    App.SaveSettings();
                    Reply(t, false);
                    break;
                case "updateLists":
                    Status(t, "lists", Loc.T("set.listsUpdating"));
                    try
                    {
                        var errors = await WebEnv.UpdateFiltersAsync(true);
                        Status(t, "lists", errors.Count == 0 ? Loc.T("set.listsUpdated") : string.Join("; ", errors));
                    }
                    catch (Exception ex) { Status(t, "lists", ex.Message); }
                    await Task.Delay(1500);
                    Reply(t);
                    break;
                case "addList":
                {
                    var url = WebUi.Str(m, "url").Trim();
                    if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || (u.Scheme != "https" && u.Scheme != "http") || s.FilterLists.Any(l => l.Url == url)) break;
                    var name = Path.GetFileNameWithoutExtension(u.LocalPath);
                    s.FilterLists.Add(new FilterListInfo { Name = u.Host + (name.Length > 0 ? " · " + name : ""), Url = url });
                    App.SaveSettings();
                    Reply(t);
                    await Action(t, "updateLists", m);
                    break;
                }
                case "removeList":
                {
                    int i = WebUi.Int(m, "i", -1);
                    if (i < 0 || i >= s.FilterLists.Count) break;
                    s.FilterLists.RemoveAt(i);
                    App.SaveSettings();
                    WebEnv.RebuildFilters();
                    Reply(t);
                    break;
                }
                case "toggleList":
                {
                    int i = WebUi.Int(m, "i", -1);
                    if (i < 0 || i >= s.FilterLists.Count) break;
                    s.FilterLists[i].Enabled = WebUi.Bool(m, "on");
                    App.SaveSettings();
                    if (s.FilterLists[i].Enabled && !File.Exists(FilterLists.CacheFile(s.FilterLists[i]))) await Action(t, "updateLists", m);
                    else { WebEnv.RebuildFilters(); await Task.Delay(1500); Reply(t); }
                    break;
                }
                case "saveFilters":
                    FilterLists.SaveCustomRules(WebUi.Str(m, "text"));
                    WebEnv.RebuildFilters();
                    Status(t, "lists", Loc.T("set.filtersSaved"));
                    await Task.Delay(1000);
                    Reply(t);
                    break;
                case "removeAllowed":
                    s.SetAdBlockAllowed(WebUi.Str(m, "site"), false);
                    App.SaveSettings();
                    WebEnv.RebuildFilters();
                    Reply(t);
                    break;
                case "clearData":
                    await App.ClearData(WebUi.Int(m, "hours"), WebUi.Bool(m, "history"), WebUi.Bool(m, "cookies"), WebUi.Bool(m, "cache"),
                                        WebUi.Bool(m, "downloads"), WebUi.Bool(m, "passwords"));
                    Status(t, "clear", Loc.T("set.cleared"));
                    Reply(t);
                    break;
                case "pickFolder":
                    using (var dlg = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = Downloads.Folder(), ShowNewFolderButton = true })
                    {
                        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        {
                            s.DownloadFolder = dlg.SelectedPath;
                            App.SaveSettings();
                        }
                    }
                    Reply(t);
                    break;
                case "pickClient":
                {
                    var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "ArtCoreClient.exe|ArtCoreClient.exe|*.exe|*.exe", FileName = ArtCoreApps.ClientExe };
                    if (dlg.ShowDialog(_w) == true)
                    {
                        s.ClientPath = dlg.FileName;
                        App.SaveSettings();
                    }
                    Reply(t);
                    break;
                }
                case "getClient": _w.AddTab(ArtCoreApps.ClientReleases, true, t); break;
                case "getApp":
                {
                    var app = MediaTools.AppByKey(WebUi.Str(m, "app"));
                    if (app != null) _w.AddTab(app.Releases, true, t);
                    break;
                }
                case "pickApp":
                {
                    var app = MediaTools.AppByKey(WebUi.Str(m, "app"));
                    if (app == null) break;
                    var dlg = new Microsoft.Win32.OpenFileDialog { Filter = app.Exe + "|" + app.Exe + "|*.exe|*.exe", FileName = app.Exe };
                    if (dlg.ShowDialog(_w) == true)
                    {
                        if (app == ArtCoreApps.Player) s.PlayerPath = dlg.FileName;
                        else if (app == ArtCoreApps.Music) s.MusicPath = dlg.FileName;
                        else if (app == ArtCoreApps.Convert) s.ConvertPath = dlg.FileName;
                        App.SaveSettings();
                    }
                    Reply(t);
                    break;
                }
                case "pickMusicFolder":
                case "pickCaptureFolder":
                case "pickSyncFolder":
                {
                    var cur = a == "pickMusicFolder" ? MediaTools.MusicFolder() : a == "pickCaptureFolder" ? Capture.Folder() : s.SyncFolder;
                    using (var dlg = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = Directory.Exists(cur) ? cur : "", ShowNewFolderButton = true })
                    {
                        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        {
                            if (a == "pickMusicFolder") s.MusicFolder = dlg.SelectedPath;
                            else if (a == "pickCaptureFolder") s.CaptureFolder = dlg.SelectedPath;
                            else { SyncService.RemoveVisits(); s.SyncFolder = dlg.SelectedPath; SyncService.Options(); }
                            App.SaveSettings();
                        }
                    }
                    Reply(t);
                    if (a == "pickSyncFolder" && SyncService.Configured) await SyncService.RunAsync(true);
                    break;
                }
                case "setSyncKey":
                {
                    var key = WebUi.Str(m, "key");
                    if (key.Length < 8) { Status(t, "sync", Loc.T("set.syncKeyShort")); break; }
                    SyncService.SetPassphrase(key);
                    Reply(t);
                    if (SyncService.Configured) { Status(t, "sync", Loc.T("set.syncRunning")); await SyncService.RunAsync(true); }
                    break;
                }
                case "syncNow":
                    Status(t, "sync", Loc.T("set.syncRunning"));
                    await SyncService.RunAsync(true);
                    break;
                case "syncOff":
                    SyncService.RemoveVisits();
                    s.SyncFolder = "";
                    SyncService.SetPassphrase("");
                    Reply(t);
                    break;
                case "makeDefault":
                    try { Process.Start(new ProcessStartInfo("ms-settings:defaultapps?registeredAppUser=" + Uri.EscapeDataString(AppInfo.Name)) { UseShellExecute = true }); }
                    catch (Exception)
                    {
                        try { Process.Start(new ProcessStartInfo("ms-settings:defaultapps") { UseShellExecute = true }); } catch (Exception) { }
                    }
                    break;
                case "siteSet": App.Sites.Set(WebUi.Str(m, "host"), WebUi.Str(m, "perm"), WebUi.Str(m, "value")); Reply(t); break;
                case "siteReset": App.Sites.Reset(WebUi.Str(m, "host")); Reply(t); break;
                case "extStore": _w.ExtensionCommand("store", m, t); break;
                case "extFolder": _w.ExtensionCommand("folder", m, t); break;
                case "extOptions": _w.ExtensionCommand("options", m, t); break;
                case "extRemove": _w.ExtensionCommand("remove", m, t); break;
                case "extToggle": _w.ExtensionCommand("toggle", m, t); break;
                case "extRestart": App.Restart(); break;
                case "adStatsReset": App.AdStats.Reset(); Reply(t); break;
                case "pwLeaks": CheckLeaks(t); break;
                case "coeWhat":
                    s.ClearOnExitWhat = m.TryGetProperty("what", out var wh) && wh.ValueKind == JsonValueKind.Array
                        ? wh.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList() : new List<string>();
                    App.SaveSettings();
                    SyncService.Options();
                    break;
                case "fhClear": App.FormHistory.Clear(); App.FormHistory.Save(); Reply(t); break;
                case "cardRemove": App.Cards.Remove(WebUi.Str(m, "id")); Reply(t); break;
                case "cardSave":
                {
                    var id = WebUi.Str(m, "id");
                    var number = CardTools.Digits(WebUi.Str(m, "number"));
                    var (mo, yr) = CardTools.ParseExpiry(WebUi.Str(m, "exp"));
                    string err = "";
                    if (id.Length == 0 || number.Length > 0) { if (!CardTools.Luhn(number)) err = Loc.T("card.badNumber"); }
                    if (WebUi.Str(m, "exp").Trim().Length > 0 && mo == 0) err = Loc.T("card.badExp");
                    if (err.Length == 0)
                    {
                        var old = App.Cards.Data.Cards.FirstOrDefault(c => c.Id == id);
                        App.Cards.Save(number.Length > 0 ? number : (old != null ? App.Cards.Reveal(old) : ""), WebUi.Str(m, "name"), mo, yr, id, WebUi.Str(m, "nick"));
                    }
                    t.PageUi?.Send(new { type = "cardSaved", ok = err.Length == 0, error = err });
                    if (err.Length == 0) Reply(t);
                    break;
                }
                case "accent":
                    s.AccentColor = WebUi.Str(m, "v");
                    App.SaveSettings();
                    App.ApplyTheme();
                    break;
                case "ntbPick": NewTabLook.PickImage(_w); Reply(t); break;
                case "tbMode": Toolbar.SetMode(s, WebUi.Str(m, "id"), WebUi.Str(m, "mode")); App.SaveSettings(); App.ApplySettingsEverywhere(); break;
                case "tbMove": Toolbar.Move(s, WebUi.Str(m, "id"), WebUi.Int(m, "d")); App.SaveSettings(); App.ApplySettingsEverywhere(); break;
                case "tbReset": Toolbar.Reset(s); App.SaveSettings(); App.ApplySettingsEverywhere(); break;
                case "extOpenStore": _w.AddTab("https://chromewebstore.google.com/"); break;
                case "siteZoomReset":
                    App.Sites.SetZoom(WebUi.Str(m, "host"), 100);
                    Reply(t);
                    break;
                case "addressSave":
                {
                    if (!m.TryGetProperty("address", out var av) || av.ValueKind != JsonValueKind.Object) break;
                    var addr = JsonSerializer.Deserialize<AddressProfile>(av.GetRawText(), JsonFile.Options) ?? new AddressProfile();
                    var i = s.Addresses.FindIndex(x => x.Id == addr.Id);
                    if (i >= 0) s.Addresses[i] = addr; else s.Addresses.Add(addr);
                    App.SaveSettings();
                    Reply(t);
                    break;
                }
                case "addressRemove": s.Addresses.RemoveAll(x => x.Id == WebUi.Str(m, "id")); App.SaveSettings(); Reply(t); break;
                case "hotkeySet":
                {
                    var cmd = WebUi.Str(m, "cmd");
                    var key = Hotkeys.Normalize(WebUi.Str(m, "key"));
                    if (key.Length > 0)
                        foreach (var other in s.Hotkeys.Where(kv => kv.Key != cmd && Hotkeys.Normalize(kv.Value) == key).Select(kv => kv.Key).ToList())
                            s.Hotkeys[other] = "";      // the key moves: the other command loses it
                    var def = Hotkeys.Commands.FirstOrDefault(c => c.cmd == cmd).key ?? "";
                    if (Hotkeys.Normalize(def) == key) s.Hotkeys.Remove(cmd); else s.Hotkeys[cmd] = key;
                    if (key.Length > 0)
                        foreach (var c in Hotkeys.Commands.Where(c => c.cmd != cmd && !s.Hotkeys.ContainsKey(c.cmd) && Hotkeys.Normalize(c.key) == key))
                            s.Hotkeys[c.cmd] = "";
                    App.SaveSettings();
                    Reply(t);
                    break;
                }
                case "hotkeyReset": s.Hotkeys.Remove(WebUi.Str(m, "cmd")); App.SaveSettings(); Reply(t); break;
                case "hotkeysResetAll": s.Hotkeys.Clear(); App.SaveSettings(); Reply(t); break;
                case "keywordsSave":
                    if (m.TryGetProperty("list", out var kl) && kl.ValueKind == JsonValueKind.Array)
                    {
                        s.Keywords = JsonSerializer.Deserialize<List<SearchKeyword>>(kl.GetRawText(), JsonFile.Options)?
                            .Where(k => k.Keyword.Trim().Length > 0 && k.Url.Contains("%s")).ToList();
                        App.SaveSettings();
                    }
                    Reply(t);
                    break;
                case "keywordsReset": s.Keywords = null; App.SaveSettings(); Reply(t); break;
                case "genPassword": Status(t, "gen", PasswordTools.Generate(WebUi.Int(m, "length", 16), WebUi.Bool(m, "symbols"))); break;
                case "copyText": App.Copy(WebUi.Str(m, "text")); break;
                case "readTest":
                    if (_w.Active != null) ReadAloud.Start(_w, _w.Active, Loc.T("ra.sample"));
                    break;
                case "sideRemove":
                    s.SidebarApps.RemoveAll(a => a.Url == WebUi.Str(m, "url"));
                    App.SaveSettings();
                    foreach (var w in App.Windows) w.SendSide();
                    Reply(t);
                    break;
                case "importProfile":
                {
                    var p = SafeProfiles().FirstOrDefault(x => x.Id == WebUi.Str(m, "id"));
                    if (p == null) break;
                    Status(t, "import", Loc.T("imp.running", p.Title));
                    var parts = new List<string>();
                    try
                    {
                        if (WebUi.Bool(m, "fav") && p.HasBookmarks) parts.Add(Loc.T("imp.favDone", await Task.Run(() => Importer.Favorites(p))));
                        if (WebUi.Bool(m, "hist") && p.HasHistory) parts.Add(Loc.T("imp.histDone", await Task.Run(() => Importer.History(p))));
                        if (WebUi.Bool(m, "pw") && p.HasLogins)
                        {
                            var (n, locked) = await Task.Run(() => Importer.ChromiumPasswords(p));
                            parts.Add(Loc.T("imp.pwFromProfile", n) + (locked > 0 ? " " + Loc.T("imp.locked", locked) : ""));
                        }
                        if (WebUi.Bool(m, "cards") && p.HasCards)
                        {
                            var (n, locked) = await Task.Run(() => Importer.ChromiumCards(p));
                            parts.Add(Loc.T("imp.cardsDone", n) + (locked > 0 ? " " + Loc.T("imp.locked", locked) : ""));
                        }
                        Status(t, "import", p.Title + ": " + (parts.Count > 0 ? string.Join(", ", parts) : Loc.T("set.syncNothing")));
                    }
                    catch (Exception ex) { Status(t, "import", p.Title + ": " + ex.Message); }
                    break;
                }
                case "importPasswords":
                {
                    var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "CSV|*.csv|*.*|*.*" };
                    if (dlg.ShowDialog(_w) != true) break;
                    try
                    {
                        int n = Importer.Passwords(dlg.FileName);
                        Status(t, "pwImport", Loc.T("imp.pwDone", n));
                        Reply(t);
                    }
                    catch (Exception ex) { Status(t, "pwImport", ex.Message); }
                    break;
                }
                case "importHtml":
                {
                    var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "HTML|*.html;*.htm" };
                    if (dlg.ShowDialog(_w) != true) break;
                    try
                    {
                        int n = App.Bookmarks.ImportHtml(File.ReadAllText(dlg.FileName, Encoding.UTF8), Loc.T("set.importedFile"));
                        Status(t, "import", Loc.T("set.imported", n));
                    }
                    catch (Exception ex) { Status(t, "import", ex.Message); }
                    break;
                }
                case "exportHtml":
                {
                    var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "HTML|*.html", FileName = "favorites_" + DateTime.Now.ToString("yyyy_MM_dd") + ".html" };
                    if (dlg.ShowDialog(_w) != true) break;
                    try
                    {
                        File.WriteAllText(dlg.FileName, App.Bookmarks.ExportHtml(), new UTF8Encoding(false));
                        Status(t, "import", Loc.T("set.exported", dlg.FileName));
                    }
                    catch (Exception ex) { Status(t, "import", ex.Message); }
                    break;
                }
                case "checkUpdate":
                    Status(t, "update", Loc.T("update.checking"));
                    try
                    {
                        var info = await Updater.CheckAsync();
                        s.LastUpdateCheck = DateTime.UtcNow;
                        App.SaveSettings();
                        Status(t, "update", info == null ? Loc.T("update.none") : "");
                        if (info != null) Dialogs.Update(_w, info);
                    }
                    catch (Exception ex) { Status(t, "update", Loc.T("update.failed", ex.Message)); }
                    break;
                case "revealPw":
                {
                    var l = App.Passwords.Data.Logins.FirstOrDefault(x => x.Id == WebUi.Str(m, "id"));
                    if (l != null) t.PageUi?.Send(new { type = "password", id = l.Id, value = App.Passwords.Reveal(l) });
                    break;
                }
                case "copyPw":
                {
                    var l = App.Passwords.Data.Logins.FirstOrDefault(x => x.Id == WebUi.Str(m, "id"));
                    if (l != null) { App.Copy(App.Passwords.Reveal(l)); _w.Toast(Loc.T("set.pwCopied"), "fa-key"); }
                    break;
                }
                case "removePw":
                    App.Passwords.Remove(WebUi.Str(m, "id"));
                    Reply(t);
                    break;
                case "removeNever":
                    App.Passwords.RemoveNever(WebUi.Str(m, "origin"));
                    Reply(t);
                    break;
            }
        }
    }
}
