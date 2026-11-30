using System;
using System.Collections.Generic;
using System.Linq;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    /// <summary>Sites asking for the camera, the microphone, the location, notifications: the answer saved for the site is used,
    /// otherwise the info strip asks (Allow / Block, remembered for the site).</summary>
    sealed class PagePermissionHandler : CefSharp.Handler.PermissionHandler
    {
        readonly BrowserTab _t;
        public PagePermissionHandler(BrowserTab t) { _t = t; }

        protected override bool OnRequestMediaAccessPermission(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame, string requestingOrigin,
                                                               MediaAccessPermissionType requestedPermissions, IMediaAccessCallback callback)
        {
            var host = UrlInput.HostOf(requestingOrigin);
            var wants = new List<string>();
            if (requestedPermissions.HasFlag(MediaAccessPermissionType.VideoCapture)) wants.Add("Camera");
            if (requestedPermissions.HasFlag(MediaAccessPermissionType.AudioCapture)) wants.Add("Microphone");
            if (wants.Count == 0) { callback.Continue(requestedPermissions); return true; }     // screen sharing: Chromium's own picker
            var known = wants.Select(w => App.Sites.Get(host, w)).ToList();
            if (known.All(k => k == "allow")) { callback.Continue(requestedPermissions); return true; }
            if (known.Any(k => k == "block")) { callback.Cancel(); return true; }
            _t.Ui(() => _t.Window.AskPermission(_t, host, wants, ok =>
            {
                if (ok) callback.Continue(requestedPermissions);
                else callback.Cancel();
            }));
            return true;
        }

        protected override bool OnShowPermissionPrompt(IWebBrowser chromiumWebBrowser, IBrowser browser, ulong promptId, string requestingOrigin,
                                                       PermissionRequestType requestedPermissions, IPermissionPromptCallback callback)
        {
            var host = UrlInput.HostOf(requestingOrigin);
            var wants = new List<string>();
            if (requestedPermissions.HasFlag(PermissionRequestType.Geolocation)) wants.Add("Location");
            if (requestedPermissions.HasFlag(PermissionRequestType.Notifications)) wants.Add("Notifications");
            if (requestedPermissions.HasFlag(PermissionRequestType.CameraStream)) wants.Add("Camera");
            if (requestedPermissions.HasFlag(PermissionRequestType.MicStream)) wants.Add("Microphone");
            if (wants.Count == 0) { callback.Continue(PermissionRequestResult.Dismiss); return true; }
            var known = wants.Select(w => App.Sites.Get(host, w)).ToList();
            if (known.All(k => k == "allow")) { callback.Continue(PermissionRequestResult.Accept); return true; }
            if (known.Any(k => k == "block")) { callback.Continue(PermissionRequestResult.Deny); return true; }
            _t.Ui(() => _t.Window.AskPermission(_t, host, wants, ok => callback.Continue(ok ? PermissionRequestResult.Accept : PermissionRequestResult.Deny)));
            return true;
        }
    }

    public static class SitePolicy
    {
        /// <summary>The per-site switches Chromium itself enforces (JavaScript, images, pop-ups, sound): set in the request context.</summary>
        public static void Apply(IRequestContext? ctx = null)
        {
            var sites = App.Sites.Data.Sites.ToList();
            Cef.UIThreadTaskFactory.StartNew(() =>
            {
                foreach (var c in new[] { ctx ?? Cef.GetGlobalRequestContext() })
                    foreach (var s in sites)
                    {
                        var url = "https://" + s.Host + "/";
                        Set(c, url, "Javascript", s.JavaScript);
                        Set(c, url, "Images", s.Images);
                        Set(c, url, "Popups", s.Popups);
                        Set(c, url.Replace("https:", "http:"), "Javascript", s.JavaScript);
                        Set(c, url.Replace("https:", "http:"), "Images", s.Images);
                    }
            });
        }

        static System.Reflection.MethodInfo? _setContent;
        static bool _lookedUp;

        /// <summary>IRequestContext.SetContentSetting by reflection: the enum names moved between CefSharp versions.</summary>
        static void Set(IRequestContext c, string url, string type, string value)
        {
            try
            {
                if (!_lookedUp)
                {
                    _lookedUp = true;
                    _setContent = typeof(IRequestContext).GetMethod("SetContentSetting");
                    if (_setContent == null) Program.Trace("content settings: not in this CefSharp");
                }
                if (_setContent == null) return;
                var ps = _setContent.GetParameters();
                if (ps.Length != 4) return;
                object Enum(Type t, params string[] names)
                {
                    foreach (var n in names)
                        foreach (var f in System.Enum.GetNames(t))
                            if (string.Equals(f, n, StringComparison.OrdinalIgnoreCase)) return System.Enum.Parse(t, f);
                    throw new ArgumentException(t.Name + " has no " + names[0]);
                }
                var tv = Enum(ps[2].ParameterType, type == "Javascript" ? new[] { "Javascript", "JavaScript" } : new[] { type });
                var vv = Enum(ps[3].ParameterType, value == "allow" ? "Allow" : value == "block" ? "Block" : "Default");
                _setContent.Invoke(c, new object[] { url, url, tv, vv });
            }
            catch (Exception ex) { Program.Trace("content setting " + type + ": " + (ex.InnerException ?? ex).Message); }
        }

        /// <summary>DNS over HTTPS, the proxy and spelling (Chromium's own preferences, set while running). Returns what didn't work.</summary>
        public static void ApplyNetwork(Action<string>? report = null)
        {
            var s = App.Settings;
            Cef.UIThreadTaskFactory.StartNew(() =>
            {
                var errors = new List<string>();
                var ctx = Cef.GetGlobalRequestContext();
                // DNS over HTTPS lives in Chromium's local state, which the global preference manager holds (newer CefSharp)
                object? global = null;
                try { global = typeof(Cef).GetMethod("GetGlobalPreferenceManager", Type.EmptyTypes)?.Invoke(null, null); } catch (Exception) { }
                bool GlobalPref(string name, object? value)
                {
                    if (global == null) return false;
                    try
                    {
                        var t = global.GetType();
                        var can = t.GetMethod("CanSetPreference", new[] { typeof(string) });
                        if (can != null && !(bool)can.Invoke(global, new object[] { name })) return false;
                        var set = t.GetMethods().FirstOrDefault(x => x.Name == "SetPreference" && x.GetParameters().Length == 3);
                        if (set == null) return false;
                        var args = new object?[] { name, value, null };
                        var ok = (bool)set.Invoke(global, args);
                        if (!ok && args[2] is string e && e.Length > 0) errors.Add(name + ": " + e);
                        return true;
                    }
                    catch (Exception ex) { errors.Add(name + ": " + (ex.InnerException ?? ex).Message); return true; }
                }
                void Pref(string name, object? value)
                {
                    try
                    {
                        if (name.StartsWith("dns_over_https.")) { GlobalPref(name, value); return; } // otherwise applied at the next start
                        if (!ctx.CanSetPreference(name)) { errors.Add(name); return; }
                        if (!ctx.SetPreference(name, value, out var err) && !string.IsNullOrEmpty(err)) errors.Add(name + ": " + err);
                    }
                    catch (Exception ex) { errors.Add(name + ": " + ex.Message); }
                }
                Pref("dns_over_https.mode", s.DnsOverHttps.Length == 0 ? "off" : s.DnsOverHttps);
                if (s.DnsOverHttps.Length > 0) Pref("dns_over_https.templates", s.DohServer);
                var proxy = new Dictionary<string, object>();
                if (s.ProxyMode == "direct") proxy["mode"] = "direct";
                else if (s.ProxyMode == "manual" && s.ProxyServer.Trim().Length > 0)
                {
                    proxy["mode"] = "fixed_servers";
                    proxy["server"] = s.ProxyServer.Trim();
                    proxy["bypass_list"] = s.ProxyBypass.Trim();
                }
                else proxy["mode"] = "system";
                Pref("proxy", proxy);
                Pref("browser.enable_spellchecking", s.Spellcheck);
                Pref("spellcheck.dictionaries", s.SpellLanguages.Cast<object>().ToList());
                if (errors.Count > 0) Program.Trace("preferences: " + string.Join("; ", errors));
                report?.Invoke(string.Join("; ", errors));
            });
        }

        // ------------------------------------------------------------------ HTTPS-only

        static bool Local(string host) =>
            host == "localhost" || host.EndsWith(".local") || host.EndsWith(".localhost") || host.EndsWith(".lan") || host.EndsWith(".home")
            || System.Net.IPAddress.TryParse(host.Trim('[', ']'), out _) || !host.Contains('.');

        /// <summary>In HTTPS-only mode an http:// page is opened as https:// (not for local addresses and sites allowed to stay on http).</summary>
        public static string Upgrade(string url)
        {
            if (!App.Settings.HttpsOnly || !url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) return "";
            var host = UrlInput.HostOf(url);
            if (host.Length == 0 || Local(host) || App.Sites.Find(host)?.HttpOk == true) return "";
            return "https://" + url.Substring(7);
        }
    }
}
