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

        // downloads
        public string DownloadFolder { get; set; } = "";         // empty: the Windows Downloads folder
        public bool AskWhereToSave { get; set; }
        public bool OpenDownloadsPanel { get; set; } = true;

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
        public DateTime LastSync { get; set; }

        // updates
        public bool CheckUpdates { get; set; } = true;
        public DateTime LastUpdateCheck { get; set; }
        public string SkippedVersion { get; set; } = "";

        // window
        public double WinLeft { get; set; } = double.NaN;
        public double WinTop { get; set; } = double.NaN;
        public double WinWidth { get; set; } = 1280;
        public double WinHeight { get; set; } = 820;
        public bool WinMaximized { get; set; }
        public bool ConfirmCloseTabs { get; set; } = true;

        // tabs and memory
        public bool SleepTabs { get; set; } = true;
        public int SleepAfterMinutes { get; set; } = 30;
        public List<string> SleepExcept { get; set; } = new List<string>();
        public bool ImportOffered { get; set; }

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
            if (StartupPages == null) StartupPages = new List<string>();
            if (PinnedTiles == null) PinnedTiles = new List<Tile>();
            if (HiddenTiles == null) HiddenTiles = new List<string>();
            if (AdBlockAllowSites == null) AdBlockAllowSites = new List<string>();
            if (Array.IndexOf(YtDlp.Qualities, PlayerQuality) < 0) PlayerQuality = 1080;
            if (Array.IndexOf(TabTools.SleepChoices, SleepAfterMinutes) < 0) SleepAfterMinutes = 30;
            if (SleepExcept == null) SleepExcept = new List<string>();
            if (ReaderFontSize < 12 || ReaderFontSize > 40) ReaderFontSize = 20;
            if (ReaderTheme != "sepia" && ReaderTheme != "dark") ReaderTheme = "light";
            if (ReaderWidth < 480 || ReaderWidth > 1400) ReaderWidth = 720;
            if (TranslateTo.Length > 0 && Array.IndexOf(PageTranslate.Languages, TranslateTo) < 0) TranslateTo = "";
        }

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
