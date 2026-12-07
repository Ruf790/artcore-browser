using System;
using System.IO;

namespace ArtCore.Browser.Core
{
    /// <summary>Name, version and the places where the browser keeps its files.</summary>
    public static class AppInfo
    {
        public const string Name = "ArtCore Browser";
        public const string Version = "3.1.0";
        /// <summary>The browser's name in the User-Agent: "ArtCore/2.4.1".</summary>
        public const string UserAgentToken = "ArtCore/" + Version;
        public const string Repo = "Ruf790/artcore-browser";
        public const string ExeName = "ArtCoreBrowser.exe";
        public const string RepoUrl = "https://github.com/" + Repo;

        /// <summary>The browser's own pages, served from the ui folder by the artcore:// scheme.</summary>
        public const string Scheme = "artcore";
        public const string NewTabUrl = "artcore://newtab/";
        public const string SettingsUrl = "artcore://settings/";
        public const string UiUrl = "artcore://ui/";
        public const string ReaderUrl = "artcore://reader/";
        public const string SourceUrl = "artcore://source/";
        /// <summary>3.1: notes on a screenshot: artcore://markup/?f=&lt;the picture's path&gt;</summary>
        public const string MarkupUrl = "artcore://markup/";

        public static int[] VersionParts()
        {
            var parts = Version.Split('.');
            var r = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++) r[i] = int.Parse(parts[i]);
            return r;
        }
    }

    /// <summary>Where settings, bookmarks, history and the WebView2 profile live.
    /// portable.ini next to the exe keeps everything in .\Data; ARTCORE_BROWSER_DATA overrides (tests, self-test).</summary>
    public static class AppPaths
    {
        static string? _override = Environment.GetEnvironmentVariable("ARTCORE_BROWSER_DATA");

        public static void Override(string? dir) => _override = string.IsNullOrEmpty(dir) ? null : dir;

        public static string AppDir => AppDomain.CurrentDomain.BaseDirectory;

        public static bool IsPortable => _override == null && File.Exists(Path.Combine(AppDir, "portable.ini"));

        /// <summary>The user profile this process runs ("" = the main one); each has its own data and Chromium folders.</summary>
        public static string Profile { get; private set; } = "";

        public static void SetProfile(string? folder) => Profile = folder ?? "";

        static string Sub(string dir) => Profile.Length == 0 ? dir : Path.Combine(dir, "Profiles", Profile);

        /// <summary>The main profile's data folder (the list of profiles lives there).</summary>
        public static string MainDataDir
        {
            get
            {
                if (_override != null) return _override;
                if (IsPortable) return Path.Combine(AppDir, "Data");
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ArtCoreBrowser");
            }
        }

        public static string DataDir => Sub(MainDataDir);

        /// <summary>The Chromium profile (cookies, cache, local storage). Kept in Local AppData: it is big.</summary>
        public static string ProfileDir
        {
            get
            {
                if (_override != null) return Path.Combine(Sub(_override), "Profile");
                if (IsPortable) return Path.Combine(Sub(Path.Combine(AppDir, "Data")), "Profile");
                return Path.Combine(Sub(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ArtCoreBrowser")), "Profile");
            }
        }

        public static string FiltersDir => Path.Combine(DataDir, "Filters");

        /// <summary>yt-dlp and deno, downloaded on first use (they update themselves often, so not in the installer).</summary>
        public static string ToolsDir
        {
            get
            {
                if (_override != null) return Path.Combine(_override, "Tools");
                if (IsPortable) return Path.Combine(AppDir, "Data", "Tools");
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ArtCoreBrowser", "Tools");
            }
        }

        /// <summary>The interface (HTML, Bootstrap, Font Awesome) next to the exe.</summary>
        public static string UiDir => Path.Combine(AppDir, "ui");

        public static string DataFile(string name)
        {
            Directory.CreateDirectory(DataDir);
            return Path.Combine(DataDir, name);
        }
    }
}
