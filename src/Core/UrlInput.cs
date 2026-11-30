using System;
using System.Globalization;
using System.IO;
using System.Net;

namespace ArtCore.Browser.Core
{
    /// <summary>What the address bar does with typed text: open it as an address or search for it.</summary>
    public static class UrlInput
    {
        static readonly string[] Schemes =
        {
            "http:", "https:", "file:", "about:", "data:", "view-source:", "magnet:", "ftp:", "edge:",
            "artcore:", "mailto:", "blob:", "chrome:", "ws:", "wss:",
        };

        /// <summary>The address to navigate to for what the user typed.</summary>
        public static string Resolve(string text, SearchEngine engine)
        {
            var s = (text ?? "").Trim();
            if (s.Length == 0) return AppInfo.NewTabUrl;
            if (s.StartsWith("?")) return engine.UrlFor(s.Substring(1));
            return TryAsAddress(s, out var url) ? url : engine.UrlFor(s);
        }

        /// <summary>True when the text is an address (with or without http://); url gets the full form.</summary>
        public static bool TryAsAddress(string text, out string url)
        {
            url = "";
            var s = (text ?? "").Trim();
            if (s.Length == 0) return false;

            // Windows paths: C:\folder\file.html, \\server\share\file
            if ((s.Length >= 3 && char.IsLetter(s[0]) && s[1] == ':' && (s[2] == '\\' || s[2] == '/')) || s.StartsWith(@"\\"))
            {
                try { url = new Uri(s).AbsoluteUri; return true; }
                catch (UriFormatException) { return false; }
            }

            var lower = s.ToLowerInvariant();
            foreach (var sc in Schemes)
            {
                if (lower.StartsWith(sc))
                {
                    if (sc == "javascript:") return false;
                    url = s;
                    return true;
                }
            }
            if (s.IndexOf(' ') >= 0 || s.IndexOf('\t') >= 0) return false;

            // host[:port][/path][?query][#hash]
            int end = s.Length;
            foreach (var c in new[] { '/', '?', '#' })
            {
                int i = s.IndexOf(c);
                if (i >= 0 && i < end) end = i;
            }
            var hostPort = s.Substring(0, end);
            var rest = s.Substring(end);
            if (hostPort.IndexOf('@') >= 0) hostPort = hostPort.Substring(hostPort.LastIndexOf('@') + 1);
            string host = hostPort;
            if (host.StartsWith("["))
            {
                int close = host.IndexOf(']');
                if (close < 0) return false;
                var ip6 = host.Substring(1, close - 1);
                if (!IPAddress.TryParse(ip6, out _)) return false;
                if (!PortOk(host.Substring(close + 1))) return false;
                url = "http://" + s;
                return true;
            }
            int colon = host.LastIndexOf(':');
            if (colon >= 0)
            {
                if (!PortOk(host.Substring(colon))) return false;
                host = host.Substring(0, colon);
            }
            if (host.Length == 0) return false;
            var hl = host.ToLowerInvariant();

            if (hl == "localhost" || hl.EndsWith(".localhost") || IsIPv4(hl))
            {
                url = "http://" + s;
                return true;
            }
            if (!IsHostName(hl)) return false;
            // "file.txt" or "1.5" are not addresses: the last label has to look like a top-level domain
            var tld = hl.Substring(hl.LastIndexOf('.') + 1);
            if (!LooksLikeTld(tld)) return false;
            if (rest.Length == 0 && colon < 0 && KnownFileExtension(tld)) return false;
            url = "https://" + s;
            return true;
        }

        static bool PortOk(string p)
        {
            if (p.Length == 0) return true;
            if (p[0] != ':' || p.Length == 1) return false;
            return int.TryParse(p.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0 && n < 65536;
        }

        static bool IsIPv4(string h)
        {
            var parts = h.Split('.');
            if (parts.Length != 4) return false;
            foreach (var p in parts)
                if (!int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n > 255 || p.Length == 0) return false;
            return true;
        }

        static bool IsHostName(string h)
        {
            if (h.IndexOf('.') <= 0 || h.EndsWith(".") || h.Length > 253) return false;
            foreach (var label in h.Split('.'))
            {
                if (label.Length == 0 || label.Length > 63) return false;
                if (label[0] == '-' || label[label.Length - 1] == '-') return false;
                foreach (var c in label)
                    if (!(char.IsLetterOrDigit(c) || c == '-' || c == '_')) return false;
            }
            return true;
        }

        static bool LooksLikeTld(string tld)
        {
            if (tld.Length < 2 || tld.Length > 24) return false;
            if (tld.StartsWith("xn--")) return true;
            foreach (var c in tld) if (!char.IsLetter(c)) return false;
            return true;
        }

        // "readme.md" or "photo.jpg" typed alone is more likely a search than a site
        static bool KnownFileExtension(string tld)
        {
            switch (tld)
            {
                case "txt": case "jpg": case "jpeg": case "png": case "gif": case "exe": case "dll": case "zip":
                case "rar": case "pdf": case "doc": case "docx": case "mp3": case "mp4": case "mkv": case "avi":
                case "torrent": case "html": case "htm": case "bat": case "cmd": case "py": case "cs": case "js":
                case "json": case "xml": case "ini": case "log": case "flac": case "wav": case "iso":
                    return true;
            }
            return false;
        }

        /// <summary>What the address bar shows for a page address (the new tab page shows nothing).</summary>
        public static string Display(string url)
        {
            if (string.IsNullOrEmpty(url) || IsNewTab(url) || url == "about:blank") return "";
            return url;
        }

        public static bool IsNewTab(string url) =>
            !string.IsNullOrEmpty(url) && url.TrimEnd('/').Equals(AppInfo.NewTabUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

        public static bool IsSettings(string url) =>
            !string.IsNullOrEmpty(url) && url.StartsWith(AppInfo.SettingsUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

        public static bool IsReader(string url) =>
            !string.IsNullOrEmpty(url) && url.StartsWith(AppInfo.ReaderUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

        /// <summary>The reading view of a page: artcore://reader/?src=…</summary>
        public static string ReaderOf(string source) => AppInfo.ReaderUrl + "?src=" + Uri.EscapeDataString(source ?? "");

        /// <summary>The page shown in a reading view ("" when it is not one).</summary>
        public static string ReaderSource(string url) => IsReader(url) ? SrcParam(url) : "";

        public static bool IsSource(string url) =>
            !string.IsNullOrEmpty(url) && url.StartsWith(AppInfo.SourceUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

        /// <summary>The source view of a page: artcore://source/?src=… (what "view-source:" becomes).</summary>
        public static string SourceOf(string page) => AppInfo.SourceUrl + "?src=" + Uri.EscapeDataString(page ?? "");

        public static string SourcePage(string url) => IsSource(url) ? SrcParam(url) : "";

        /// <summary>Addresses the browser shows its own way: view-source:X opens the source view.</summary>
        public static string Canonical(string url)
        {
            if (url != null && url.StartsWith("view-source:", StringComparison.OrdinalIgnoreCase)) return SourceOf(url.Substring(12));
            return url ?? "";
        }

        static string SrcParam(string url)
        {
            int q = url.IndexOf("?src=", StringComparison.Ordinal);
            if (q < 0) return "";
            var v = url.Substring(q + 5);
            int amp = v.IndexOf('&');
            if (amp >= 0) v = v.Substring(0, amp);
            try { return Uri.UnescapeDataString(v); } catch (Exception) { return ""; }
        }

        public static bool IsInternal(string url) =>
            string.IsNullOrEmpty(url) || url.StartsWith("artcore:", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("about:", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("chrome:", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("devtools:", StringComparison.OrdinalIgnoreCase);

        /// <summary>The host of an address, without "www.", lower case ("" when there is none).</summary>
        public static string HostOf(string url)
        {
            if (!Uri.TryCreate(url ?? "", UriKind.Absolute, out var u) || string.IsNullOrEmpty(u.Host)) return "";
            var h = u.Host.ToLowerInvariant();
            return h.StartsWith("www.") ? h.Substring(4) : h;
        }

        /// <summary>A name for a downloaded file or a page without a title.</summary>
        public static string TitleFallback(string url)
        {
            var h = HostOf(url);
            if (h.Length > 0) return h;
            if (Uri.TryCreate(url ?? "", UriKind.Absolute, out var u) && u.IsFile) return Path.GetFileName(u.LocalPath);
            return url ?? "";
        }
    }

    /// <summary>"First party" for ads and tracking: the registrable domain (example.co.uk, not a.b.example.co.uk).</summary>
    public static class DomainUtil
    {
        static readonly string[] SecondLevel =
        {
            "co.uk", "org.uk", "ac.uk", "gov.uk", "me.uk", "ltd.uk", "plc.uk", "net.uk",
            "com.au", "net.au", "org.au", "co.nz", "co.za", "co.jp", "ne.jp", "or.jp", "co.kr", "co.in", "co.il",
            "com.br", "com.ar", "com.mx", "com.tr", "com.ua", "kiev.ua", "org.ua", "com.cn", "com.tw", "com.hk",
            "com.sg", "com.my", "com.pl", "com.ru", "spb.ru", "msk.ru", "com.by", "co.id", "com.vn", "co.th",
            "com.eg", "com.sa", "github.io", "blogspot.com", "appspot.com", "herokuapp.com", "cloudfront.net",
            "azurewebsites.net", "vercel.app", "netlify.app", "pages.dev", "workers.dev", "web.app", "firebaseapp.com",
        };

        public static string Registrable(string host)
        {
            host = (host ?? "").ToLowerInvariant().TrimEnd('.');
            if (host.Length == 0 || host.IndexOf('.') < 0 || host.StartsWith("[")) return host;
            if (IPAddress.TryParse(host, out _)) return host;
            var labels = host.Split('.');
            if (labels.Length <= 2) return host;
            var lastTwo = labels[labels.Length - 2] + "." + labels[labels.Length - 1];
            foreach (var s in SecondLevel)
                if (lastTwo == s)
                    return labels[labels.Length - 3] + "." + lastTwo;
            return lastTwo;
        }

        public static bool IsThirdParty(string requestHost, string pageHost)
        {
            if (string.IsNullOrEmpty(pageHost)) return false;
            return Registrable(requestHost) != Registrable(pageHost);
        }

        /// <summary>host is domain or a subdomain of it.</summary>
        public static bool IsSubdomainOf(string host, string domain) =>
            host == domain || (host.Length > domain.Length && host.EndsWith(domain) && host[host.Length - domain.Length - 1] == '.');
    }
}
