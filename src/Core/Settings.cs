using System;
using System.Collections.Generic;
using System.Linq;

namespace ArtCore.Browser.Core
{
    public class FilterListInfo
    {
        public string Name { get; set; } = "";
        public string Url { get; set; } = "";
        public bool Enabled { get; set; } = true;
        public DateTime Updated { get; set; }
        public int Rules { get; set; }
    }

    public class Tile
    {
        public string Title { get; set; } = "";
        public string Url { get; set; } = "";
        public string Icon { get; set; } = "";
    }

    /// <summary>Everything the user can change, stored in settings.json.</summary>
    public class Settings
    {
        // appearance
        public string Language { get; set; } = "ru";
        public string Theme { get; set; } = "system";            // system | light | dark
        public bool VerticalTabs { get; set; } = true;
        public bool VerticalTabsCollapsed { get; set; }
        public double VerticalTabsWidth { get; set; } = 260;
        public string FavoritesBar { get; set; } = "newtab";     // always | newtab | never
        public bool ShowHomeButton { get; set; }
        public string HomePage { get; set; } = "";               // empty: the new tab page
        public bool ShowFavoritesButton { get; set; } = true;
        public bool ShowHistoryButton { get; set; }
        public bool ShowDownloadsButton { get; set; } = true;

        // start
        public string Startup { get; set; } = "restore";         // newtab | restore | pages
        public List<string> StartupPages { get; set; } = new List<string>();

        // search
        public string SearchEngine { get; set; } = "google";
        public string CustomSearchUrl { get; set; } = "";
        public bool SearchSuggestions { get; set; } = true;

        // new tab page
        public List<Tile> PinnedTiles { get; set; } = new List<Tile>();
        public List<string> HiddenTiles { get; set; } = new List<string>();
        public bool NewTabShowTiles { get; set; } = true;

        // privacy
        public bool AdBlock { get; set; } = true;
        public List<FilterListInfo> FilterLists { get; set; } = FilterLists_Default();
        public List<string> AdBlockAllowSites { get; set; } = new List<string>();
        public bool DoNotTrack { get; set; } = true;               // DNT and Sec-GPC headers
        public bool BlockThirdPartyCookies { get; set; }
        public bool SavePasswords { get; set; } = true;
        public bool Autofill { get; set; } = true;                 // fill saved logins on the sign-in forms
        public bool ClearOnExit { get; set; }
        /// <summary>2.5: what goes at close (cookies, cache, history, downloads, forms) and the sites whose cookies stay.</summary>
        public List<string> ClearOnExitWhat { get; set; } = new List<string> { "cookies", "cache", "history" };
        public string ClearOnExitKeep { get; set; } = "";
        /// <summary>Efficiency mode: "" off, "battery" on battery power, "always".</summary>
        public string EfficiencyMode { get; set; } = "battery";
        public List<Workspace> Workspaces { get; set; } = new List<Workspace>();

        // downloads
        public string DownloadFolder { get; set; } = "";         // empty: the Windows Downloads folder
        public bool AskWhereToSave { get; set; }
        public bool OpenDownloadsPanel { get; set; } = true;
        /// <summary>3.1: the browser's own engine: several parts at once, continues after a restart.</summary>
        public bool FastDownloads { get; set; } = true;
        public int DownloadThreads { get; set; } = 4;               // 1–16
        public int DownloadSpeedLimitKb { get; set; }               // KB/s for all downloads together, 0 = no limit

        // ArtCore apps
        public bool TorrentsToClient { get; set; } = true;
        public bool MagnetsToClient { get; set; } = true;
        public string ClientPath { get; set; } = "";             // empty: found by the installer's record
        public string PlayerPath { get; set; } = "";
        public string MusicPath { get; set; } = "";
        public string ConvertPath { get; set; } = "";
        public int PlayerQuality { get; set; } = 1080;            // max video height for ArtCore Player (0: the best)
        public string MusicFolder { get; set; } = "";            // empty: Music\ArtCore Browser
        public bool MediaButton { get; set; } = true;             // ArtCore Player button in the address bar on video pages
        public DateTime ToolsChecked { get; set; }                // yt-dlp self-update

        // reading, translation
        public int ReaderFontSize { get; set; } = 20;
        public string ReaderTheme { get; set; } = "light";       // light | sepia | dark
        public bool ReaderSerif { get; set; } = true;
        public int ReaderWidth { get; set; } = 720;
        public string TranslateTo { get; set; } = "";            // empty: the interface language
        public bool OfferTranslate { get; set; } = true;
        public string CaptureFolder { get; set; } = "";          // empty: Pictures\ArtCore Browser

        // sync between PCs through a folder
        public string SyncFolder { get; set; } = "";
        public string SyncKey { get; set; } = "";                // the passphrase, DPAPI-protected, base64
        public bool SyncPasswords { get; set; } = true;
        public bool SyncHistory { get; set; } = true;            // 3.3
        public bool SyncTabs { get; set; } = true;
        /// <summary>A history that is cleared at every close stays on this PC: it neither gives nor takes.</summary>
        public bool HistoryIsSynced() => SyncHistory && !(ClearOnExit && ClearOnExitWhat.Contains("history"));
        public DateTime LastSync { get; set; }

        // updates
        public bool CheckUpdates { get; set; } = true;
        public DateTime LastUpdateCheck { get; set; }
        public string SkippedVersion { get; set; } = "";
        /// <summary>2.4: updates download by themselves and install when the browser closes (or at "Restart").</summary>
        public bool AutoInstallUpdates { get; set; } = true;
        public string ReadyUpdatePath { get; set; } = "";
        public string ReadyUpdateVersion { get; set; } = "";
        /// <summary>The next start brings the tabs back whatever "On start" says (after a restart for an update).</summary>
        public bool RestoreOnce { get; set; }

        // extensions (2.4)
        public bool ExtensionsOn { get; set; }
        public List<ExtensionInfo> Extensions { get; set; } = new List<ExtensionInfo>();

        // window
        public double WinLeft { get; set; } = double.NaN;
        public double WinTop { get; set; } = double.NaN;
        public double WinWidth { get; set; } = 1280;
        public double WinHeight { get; set; } = 820;
        public bool WinMaximized { get; set; }
        public bool ConfirmCloseTabs { get; set; } = true;

        // tabs and memory
        public bool SleepTabs { get; set; } = true;
        public bool TabPreviews { get; set; } = true;
        public List<string> ToolbarOrder { get; set; } = new List<string>();
        public Dictionary<string, string> ToolbarModes { get; set; } = new Dictionary<string, string>();
        // themes (2.4)
        public string AccentColor { get; set; } = "";
        public string NewTabBackground { get; set; } = "";    // "" | bing | image
        public string NewTabImage { get; set; } = "";
        public string BingImage { get; set; } = "";
        public string BingCopyright { get; set; } = "";
        public string BingLink { get; set; } = "";
        public DateTime BingDay { get; set; }
        /// <summary>Chromium's own media keys and the Windows media overlay (global keys; may compete with ArtCore Music).</summary>
        public bool SystemMediaControls { get; set; }
        public bool FreezeCollapsedGroups { get; set; }
        public int SleepAfterMinutes { get; set; } = 30;
        public List<string> SleepExcept { get; set; } = new List<string>();
        public bool ImportOffered { get; set; }

        // 2.3: security, forms
        public bool HttpsOnly { get; set; }
        public string DnsOverHttps { get; set; } = "";           // "" off, "automatic", "secure"
        public string DohServer { get; set; } = "https://cloudflare-dns.com/dns-query";
        public string ProxyMode { get; set; } = "system";       // system | direct | manual
        public string ProxyServer { get; set; } = "";
        public string ProxyBypass { get; set; } = "localhost;127.0.0.1";
        public bool AddressFill { get; set; } = true;
        /// <summary>2.5: what was typed into sites' fields is offered again; cards are saved and filled.</summary>
        public bool FormHistory { get; set; } = true;
        public bool SaveCards { get; set; } = true;               // addresses in the page's right-click menu
        public List<AddressProfile> Addresses { get; set; } = new List<AddressProfile>();
        public bool Spellcheck { get; set; } = true;
        public List<string> SpellLanguages { get; set; } = new List<string> { "ru", "en-US" };

        // 2.3: convenience
        public List<SearchKeyword>? Keywords { get; set; }
        public Dictionary<string, string> Hotkeys { get; set; } = new Dictionary<string, string>();
        public bool MouseGestures { get; set; } = true;
        public bool DarkSites { get; set; }
        public bool HideCookieBanners { get; set; } = true;
        public List<SearchKeyword> SidebarApps { get; set; } = new List<SearchKeyword>();
        public bool SidebarButton { get; set; } = true;
        public int SidebarWidth { get; set; } = 400;
        public string ReadVoice { get; set; } = "";
        public int ReadRate { get; set; }                         // -5 … 5

        public const string CookieListUrl = "https://secure.fanboy.co.nz/fanboy-cookiemonster.txt";

        public static List<FilterListInfo> FilterLists_Default() => new List<FilterListInfo>
        {
            new FilterListInfo { Name = "EasyList", Url = "https://easylist.to/easylist/easylist.txt" },
            new FilterListInfo { Name = "AdGuard Russian", Url = "https://filters.adtidy.org/extension/ublock/filters/1.txt" },
            new FilterListInfo { Name = "EasyPrivacy", Url = "https://easylist.to/easylist/easyprivacy.txt", Enabled = false },
        };

        public static string FilePath => AppPaths.DataFile("settings.json");

        public static Settings Load()
        {
            var s = JsonFile.Load<Settings>(FilePath);
            s.Normalize();
            return s;
        }

        public void Save() => JsonFile.Save(FilePath, this);

        /// <summary>Values from an older or hand-edited file brought back into range.</summary>
        public void Normalize()
        {
            if (Language != "ru" && Language != "en") Language = "ru";
            if (Theme != "light" && Theme != "dark") Theme = "system";
            if (FavoritesBar != "always" && FavoritesBar != "never") FavoritesBar = "newtab";
            if (Startup != "newtab" && Startup != "pages") Startup = "restore";
            if (SearchEngines.Find(SearchEngine) == null && SearchEngine != "custom") SearchEngine = "google";
            if (double.IsNaN(VerticalTabsWidth) || VerticalTabsWidth < 180 || VerticalTabsWidth > 520) VerticalTabsWidth = 260;
            if (double.IsNaN(WinWidth) || WinWidth < 500) WinWidth = 1280;
            if (double.IsNaN(WinHeight) || WinHeight < 400) WinHeight = 820;
            if (FilterLists == null || FilterLists.Count == 0) FilterLists = FilterLists_Default();
            // "We use cookies" windows are hidden by a filter list of their own
            var cookieList = FilterLists.FirstOrDefault(l => l.Url == CookieListUrl);
            if (cookieList == null) FilterLists.Add(cookieList = new FilterListInfo { Name = "Fanboy Cookiemonster", Url = CookieListUrl });
            cookieList.Enabled = HideCookieBanners;
            if (StartupPages == null) StartupPages = new List<string>();
            if (PinnedTiles == null) PinnedTiles = new List<Tile>();
            if (HiddenTiles == null) HiddenTiles = new List<string>();
            if (AdBlockAllowSites == null) AdBlockAllowSites = new List<string>();
            if (Extensions == null) Extensions = new List<ExtensionInfo>();
            if (ClearOnExitWhat == null) ClearOnExitWhat = new List<string> { "cookies", "cache", "history" };
            if (Workspaces == null) Workspaces = new List<Workspace>();
            if (ClearOnExitKeep == null) ClearOnExitKeep = "";
            if (Array.IndexOf(YtDlp.Qualities, PlayerQuality) < 0) PlayerQuality = 1080;
            if (Array.IndexOf(TabTools.SleepChoices, SleepAfterMinutes) < 0) SleepAfterMinutes = 30;
            if (SleepExcept == null) SleepExcept = new List<string>();
            if (Addresses == null) Addresses = new List<AddressProfile>();
            if (SpellLanguages == null) SpellLanguages = new List<string> { "ru", "en-US" };
            if (Hotkeys == null) Hotkeys = new Dictionary<string, string>();
            if (SidebarApps == null || SidebarApps.Count == 0) SidebarApps = DefaultSidebarApps();
            if (DnsOverHttps != "automatic" && DnsOverHttps != "secure") DnsOverHttps = "";
            if (ProxyMode != "direct" && ProxyMode != "manual") ProxyMode = "system";
            SidebarWidth = Math.Max(280, Math.Min(900, SidebarWidth));
            ReadRate = Math.Max(-5, Math.Min(5, ReadRate));
            if (ReaderFontSize < 12 || ReaderFontSize > 40) ReaderFontSize = 20;
            if (ReaderTheme != "sepia" && ReaderTheme != "dark") ReaderTheme = "light";
            if (ReaderWidth < 480 || ReaderWidth > 1400) ReaderWidth = 720;
            if (TranslateTo.Length > 0 && Array.IndexOf(PageTranslate.Languages, TranslateTo) < 0) TranslateTo = "";
        }

        public List<SearchKeyword> KeywordList() => Keywords ?? SearchKeywords.Defaults(Language);

        public static List<SearchKeyword> DefaultSidebarApps() => new List<SearchKeyword>
        {
            new SearchKeyword { Keyword = "notes", Name = "Notes", Url = "artcore://ui/notes.html" },
            new SearchKeyword { Keyword = "telegram", Name = "Telegram", Url = "https://web.telegram.org/a/" },
            new SearchKeyword { Keyword = "chatgpt", Name = "ChatGPT", Url = "https://chatgpt.com/" },
            new SearchKeyword { Keyword = "whatsapp", Name = "WhatsApp", Url = "https://web.whatsapp.com/" },
            new SearchKeyword { Keyword = "ytmusic", Name = "YouTube Music", Url = "https://music.youtube.com/" },
            new SearchKeyword { Keyword = "translate", Name = "Google Translate", Url = "https://translate.google.com/" },
        };

        public bool NeverSleeps(string host)
        {
            host = (host ?? "").ToLowerInvariant();
            return SleepExcept.Any(s => { var a = s.Trim().ToLowerInvariant(); return a.Length > 0 && (host == a || host.EndsWith("." + a)); });
        }

        public string TranslateTarget() => TranslateTo.Length > 0 ? TranslateTo : Language;


        public SearchEngine Engine()
        {
            if (SearchEngine == "custom" && SearchEngines.IsValidTemplate(CustomSearchUrl))
                return SearchEngines.Custom(CustomSearchUrl);
            return SearchEngines.Find(SearchEngine) ?? SearchEngines.All[0];
        }

        public bool IsAdBlockAllowed(string host)
        {
            host = (host ?? "").ToLowerInvariant();
            if (host.StartsWith("www.")) host = host.Substring(4);
            foreach (var s in AdBlockAllowSites)
            {
                var a = s.ToLowerInvariant();
                if (host == a || host.EndsWith("." + a)) return true;
            }
            return false;
        }

        public void SetAdBlockAllowed(string host, bool allowed)
        {
            host = (host ?? "").ToLowerInvariant();
            if (host.StartsWith("www.")) host = host.Substring(4);
            if (host.Length == 0) return;
            AdBlockAllowSites.RemoveAll(s => string.Equals(s, host, StringComparison.OrdinalIgnoreCase));
            if (allowed) AdBlockAllowSites.Add(host);
        }
    }
}
