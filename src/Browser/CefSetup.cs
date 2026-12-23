using System;
using System.IO;
using System.Net;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    /// <summary>Starts Chromium: the profile folder, the language, the artcore:// scheme of the browser's own pages.</summary>
    public static class CefSetup
    {
        public static bool Initialize()
        {
            Directory.CreateDirectory(AppPaths.ProfileDir);
            var s = new CefSharp.Wpf.CefSettings
            {
                RootCachePath = AppPaths.ProfileDir,
                CachePath = Path.Combine(AppPaths.ProfileDir, "Default"),
                Locale = Loc.Lang == "en" ? "en-US" : "ru",
                AcceptLanguageList = Loc.Lang == "en" ? "en-US,en,ru" : "ru-RU,ru,en-US,en",
                PersistSessionCookies = true,
                LogSeverity = LogSeverity.Error,
                LogFile = Path.Combine(AppPaths.DataDir, "chromium.log"),
            };
            s.RegisterScheme(new CefCustomScheme
            {
                SchemeName = AppInfo.Scheme,
                SchemeHandlerFactory = new ArtCoreSchemeFactory(),
                IsStandard = true,
                IsSecure = true,
                IsCorsEnabled = true,
                IsFetchEnabled = true,
            });
            // smooth video in the windowed pages, no Google services, no "Chrome is being controlled" bars
            // 3.2.1: Chromium's own "Sign in with Google" chooser (FedCM) looks for a Chrome window that an embedded page doesn't have and takes the
            // whole browser down (CEF issue 4373, Chromium 158). Without it sites open their ordinary sign-in window.
            s.CefCommandLineArgs["disable-features"] = "FedCm" + (App.Settings.SystemMediaControls ? "" : ",HardwareMediaKeyHandling,MediaSessionService");
            s.CefCommandLineArgs["autoplay-policy"] = "no-user-gesture-required";
            s.UserAgent = UserAgent;
            DnsOverHttps(s);
            ExtensionManager.Apply(s);
            foreach (var x in (Environment.GetEnvironmentVariable("ACB_FLAGS") ?? "").Split(';'))
                if (x.Length > 0) { var kv = x.Split(new[] { '=' }, 2); s.CefCommandLineArgs[kv[0]] = kv.Length > 1 ? (kv[0] == "disable-features" ? s.CefCommandLineArgs[kv[0]] + "," : "") + kv[1] : ""; }
            CefSharpSettings.ShutdownOnExit = false;
            return Cef.Initialize(s, performDependencyCheck: true, browserProcessHandler: null);
        }

        /// <summary>Chrome's own User-Agent with the browser's name at the end, the way Edge adds "Edg/…":
        /// sites keep treating it as Chrome, statistics (and the tracker) see ArtCore Browser.</summary>
        public static string UserAgent
        {
            get
            {
                var major = "156";
                try { var v = Cef.ChromiumVersion; if (!string.IsNullOrEmpty(v)) major = v.Split('.')[0]; } catch (Exception) { }
                return "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/" + major + ".0.0.0 Safari/537.36 " +
                       AppInfo.UserAgentToken;
            }
        }

        public static string EngineVersion
        {
            get
            {
                try { return "Chromium " + Cef.ChromiumVersion + " · CEF " + Cef.CefVersion; }
                catch (Exception) { return ""; }
            }
        }
    
        /// <summary>DNS over HTTPS is a setting of Chromium's local state, read only at start: written to "Local State"
        /// and given as the DnsOverHttps feature too (Fallback = "when available", no fallback = "always").</summary>
        static void DnsOverHttps(CefSettingsBase s)
        {
            var a = App.Settings;
            var mode = a.DnsOverHttps == "secure" ? "secure" : a.DnsOverHttps == "automatic" ? "automatic" : "off";
            try
            {
                var file = Path.Combine(AppPaths.ProfileDir, "Local State");
                System.Text.Json.Nodes.JsonObject root;
                try { root = File.Exists(file) ? System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file)) as System.Text.Json.Nodes.JsonObject ?? new System.Text.Json.Nodes.JsonObject() : new System.Text.Json.Nodes.JsonObject(); }
                catch (Exception) { root = new System.Text.Json.Nodes.JsonObject(); }
                root["dns_over_https"] = new System.Text.Json.Nodes.JsonObject { ["mode"] = mode, ["templates"] = mode == "off" ? "" : a.DohServer };
                Directory.CreateDirectory(AppPaths.ProfileDir);
                File.WriteAllText(file, root.ToJsonString());
            }
            catch (Exception ex) { Program.Trace("Local State: " + ex.Message); }
            if (mode != "off" && a.DohServer.Length > 0)
                s.CefCommandLineArgs["enable-features"] = "DnsOverHttps:Fallback/" + (mode == "automatic" ? "true" : "false") + "/Templates/" + Uri.EscapeDataString(a.DohServer);
        }
    }

    /// <summary>artcore://newtab/ and artcore://settings/… → ui\newtab.html, ui\settings.html; artcore://ui/x → ui\x.
    /// The assets (Bootstrap, Font Awesome, logo) are found the same way from every page.</summary>
    public sealed class ArtCoreSchemeFactory : ISchemeHandlerFactory
    {
        static readonly string[] SettingsSections =
            { "", "appearance", "startup", "search", "adblock", "privacy", "passwords", "downloads", "browser", "about", "artcore", "tools", "sync", "import", "sites", "security", "forms", "shortcuts", "profiles", "extensions" };

        static string ParamOf(string query, string name)
        {
            foreach (var part in (query ?? "").TrimStart('?').Split('&'))
            {
                int eq = part.IndexOf('=');
                if (eq > 0 && part.Substring(0, eq) == name)
                    try { return Uri.UnescapeDataString(part.Substring(eq + 1).Replace('+', ' ')); } catch (Exception) { return ""; }
            }
            return "";
        }

        public IResourceHandler Create(IBrowser browser, IFrame frame, string schemeName, IRequest request)
        {
            if (!Uri.TryCreate(request.Url, UriKind.Absolute, out var u))
                return ResourceHandler.ForErrorMessage("Bad address", HttpStatusCode.BadRequest);
            var host = u.Host.ToLowerInvariant();
            var path = Uri.UnescapeDataString(u.AbsolutePath).Trim('/');
            string file;
            if (host == "newtab" && path == "bg")
            {
                var img = App.Settings.NewTabImage;
                if (img.Length == 0 || !File.Exists(img)) return ResourceHandler.ForErrorMessage("Not found", HttpStatusCode.NotFound);
                var m = Cef.GetMimeType(Path.GetExtension(img).TrimStart('.'));
                return ResourceHandler.FromFilePath(img, string.IsNullOrEmpty(m) ? "image/jpeg" : m, autoDisposeStream: true);
            }
            if (host == "markup" && path == "img")
            {
                // 3.1: only pictures from the screenshots folder (the editor's address names one; nothing else on disk is served)
                var f = Capture.Allowed(ParamOf(u.Query, "f"));
                if (f.Length == 0) return ResourceHandler.ForErrorMessage("Not found", HttpStatusCode.NotFound);
                return ResourceHandler.FromFilePath(f, "image/png", autoDisposeStream: true);
            }
            if (host == "newtab" && path.Length == 0) file = "newtab.html";
            else if (host == "settings" && Array.IndexOf(SettingsSections, path.ToLowerInvariant()) >= 0) file = "settings.html";
            else if (host == "error" && path.Length == 0) file = "error.html";
            else if (host == "reader" && path.Length == 0) file = "reader.html";
            else if (host == "source" && path.Length == 0) file = "source.html";
            else if (host == "history" && path.Length == 0) file = "history.html";
            else if (host == "tasks" && path.Length == 0) file = "tasks.html";
            else if (host == "markup" && path.Length == 0) file = "markup.html";
            else if (host == "newtab" || host == "settings" || host == "ui" || host == "error" || host == "reader" || host == "source" || host == "history" || host == "tasks" || host == "markup") file = path;
            else return ResourceHandler.ForErrorMessage("Not found", HttpStatusCode.NotFound);

            var root = Path.GetFullPath(AppPaths.UiDir);
            var full = Path.GetFullPath(Path.Combine(root, file.Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
                return ResourceHandler.ForErrorMessage("Not found", HttpStatusCode.NotFound);
            var mime = Cef.GetMimeType(Path.GetExtension(full).TrimStart('.'));
            if (string.IsNullOrEmpty(mime)) mime = "application/octet-stream";
            return ResourceHandler.FromFilePath(full, mime, autoDisposeStream: true);
        }
    }
}
