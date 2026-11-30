using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ArtCore.Browser.Core
{
    /// <summary>Pages that are a video (or a track) yt-dlp can take: the address bar shows the ArtCore Player button there.</summary>
    public static class MediaSites
    {
        static readonly Regex[] VideoPages =
        {
            new Regex(@"^https?://(www\.|m\.|music\.)?youtube\.com/(watch\?|shorts/|live/|embed/)", RegexOptions.IgnoreCase),
            new Regex(@"^https?://youtu\.be/[\w-]+", RegexOptions.IgnoreCase),
            new Regex(@"^https?://(www\.)?vimeo\.com/\d+", RegexOptions.IgnoreCase),
            new Regex(@"^https?://(www\.|m\.)?twitch\.tv/(videos/\d+|[\w]+/clip/|[\w]+$)", RegexOptions.IgnoreCase),
            new Regex(@"^https?://(www\.)?rutube\.ru/(video|shorts)/", RegexOptions.IgnoreCase),
            new Regex(@"^https?://(www\.|m\.)?(vk\.com|vkvideo\.ru)/(video|clip)-?\d+_\d+", RegexOptions.IgnoreCase),
            new Regex(@"^https?://(www\.)?dailymotion\.com/video/", RegexOptions.IgnoreCase),
            new Regex(@"^https?://(www\.)?ok\.ru/video/\d+", RegexOptions.IgnoreCase),
            new Regex(@"^https?://(www\.)?bilibili\.com/video/", RegexOptions.IgnoreCase),
            new Regex(@"^https?://(www\.)?soundcloud\.com/[\w-]+/[\w-]+", RegexOptions.IgnoreCase),
            new Regex(@"^https?://([\w-]+\.)?bandcamp\.com/(track|album)/", RegexOptions.IgnoreCase),
            new Regex(@"^https?://(www\.)?(x|twitter)\.com/\w+/status/\d+", RegexOptions.IgnoreCase),
            new Regex(@"^https?://(www\.)?tiktok\.com/@[\w.]+/video/\d+", RegexOptions.IgnoreCase),
            new Regex(@"^https?://(www\.)?reddit\.com/r/\w+/comments/", RegexOptions.IgnoreCase),
        };

        static readonly string[] MediaExt = { ".mp4", ".m4v", ".webm", ".mkv", ".mov", ".avi", ".m3u8", ".mpd", ".ts", ".mp3", ".m4a", ".ogg", ".opus", ".flac", ".wav" };

        public static bool IsVideoPage(string url) => !string.IsNullOrEmpty(url) && VideoPages.Any(r => r.IsMatch(url));

        /// <summary>A direct link to a media file (mpv plays it as it is, no yt-dlp needed).</summary>
        public static bool IsMediaFile(string url)
        {
            if (!Uri.TryCreate(url ?? "", UriKind.Absolute, out var u) || (u.Scheme != "http" && u.Scheme != "https")) return false;
            var path = u.AbsolutePath.ToLowerInvariant();
            return MediaExt.Any(e => path.EndsWith(e, StringComparison.Ordinal));
        }

        public static bool IsAudioOnlySite(string url) =>
            Regex.IsMatch(url ?? "", @"^https?://((www\.)?soundcloud\.com|[\w-]+\.bandcamp\.com|music\.youtube\.com)/", RegexOptions.IgnoreCase);
    }

    /// <summary>What yt-dlp found for a page: the title and the stream addresses (one, or video + audio).</summary>
    public sealed class MediaInfo
    {
        public string Title { get; set; } = "";
        public List<string> Streams { get; } = new List<string>();
        public double Duration { get; set; }
        public bool IsLive { get; set; }
        public int Height { get; set; }
    }

    /// <summary>yt-dlp's arguments and output.</summary>
    public static class YtDlp
    {
        public static readonly int[] Qualities = { 0, 2160, 1440, 1080, 720, 480, 360 };

        /// <summary>The format for watching: best video up to the height plus best audio, or a ready file (0: the best there is).</summary>
        public static string PlayFormat(int maxHeight)
        {
            var h = maxHeight > 0 ? "[height<=" + maxHeight + "]" : "";
            return "bv*" + h + "+ba/b" + h + "/bv*+ba/b";
        }

        /// <summary>Audio only: m4a when there is one (players and tags like it), otherwise the best audio.</summary>
        public const string AudioFormat = "ba[ext=m4a]/ba/b";

        /// <summary>For ArtCore Convert: the best quality; without ffmpeg only a single ready file can be taken.</summary>
        public static string ConvertFormat(bool canMerge) => canMerge ? "bv*+ba/b" : "b";

        /// <summary>Reads «yt-dlp -J» output.</summary>
        public static MediaInfo ParseInfo(string json)
        {
            var info = new MediaInfo();
            using (var doc = JsonDocument.Parse(json))
            {
                var r = doc.RootElement;
                if (r.TryGetProperty("_type", out var tp) && tp.GetString() == "playlist" && r.TryGetProperty("entries", out var entries)
                    && entries.ValueKind == JsonValueKind.Array && entries.GetArrayLength() > 0)
                    r = entries[0];
                info.Title = Str(r, "title");
                if (r.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number) info.Duration = d.GetDouble();
                info.IsLive = r.TryGetProperty("is_live", out var l) && l.ValueKind == JsonValueKind.True;
                if (r.TryGetProperty("height", out var h) && h.ValueKind == JsonValueKind.Number) info.Height = h.GetInt32();
                if (r.TryGetProperty("requested_formats", out var rf) && rf.ValueKind == JsonValueKind.Array)
                {
                    foreach (var f in rf.EnumerateArray())
                    {
                        var u = Str(f, "url");
                        if (u.Length > 0) info.Streams.Add(u);
                        if (info.Height == 0 && f.TryGetProperty("height", out var fh) && fh.ValueKind == JsonValueKind.Number) info.Height = fh.GetInt32();
                    }
                }
                if (info.Streams.Count == 0)
                {
                    var u = Str(r, "url");
                    if (u.Length > 0) info.Streams.Add(u);
                }
            }
            return info;
        }

        static string Str(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

        /// <summary>An mpv EDL file that plays separate video and audio streams as one film (mpv's own way for YouTube).</summary>
        public static string Edl(MediaInfo info)
        {
            var sb = new StringBuilder("# mpv EDL v0\n");
            for (int i = 0; i < info.Streams.Count; i++)
            {
                if (i > 0) sb.Append("!new_stream\n");
                sb.Append("!no_clip\n");
                var u = info.Streams[i];
                sb.Append('%').Append(Encoding.UTF8.GetByteCount(u)).Append('%').Append(u).Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>A file name made of a title (no characters Windows forbids, not too long).</summary>
        public static string SafeName(string title, string fallback = "video")
        {
            var bad = new HashSet<char>(Path.GetInvalidFileNameChars().Concat(new[] { '<', '>', ':', '"', '/', '\\', '|', '?', '*' }));
            var s = new string((title ?? "").Select(c => bad.Contains(c) || char.IsControl(c) ? ' ' : c).ToArray());
            s = Regex.Replace(s, @"\s+", " ").Trim().TrimEnd('.');
            if (s.Length > 120) s = s.Substring(0, 120).Trim();
            return s.Length == 0 ? fallback : s;
        }

        /// <summary>yt-dlp's progress line («[download]  42.3% of ...») as a percentage, or -1.</summary>
        public static double Progress(string line)
        {
            var m = Regex.Match(line ?? "", @"^\[download\]\s+([\d.]+)%");
            return m.Success && double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var p) ? p : -1;
        }

        /// <summary>The file yt-dlp wrote («[download] Destination: …», «[Merger] Merging formats into "…"», «… has already been downloaded»).</summary>
        public static string Destination(string line)
        {
            line = line ?? "";
            var m = Regex.Match(line, @"^\[Merger\] Merging formats into ""(.+)""$");
            if (m.Success) return m.Groups[1].Value;
            m = Regex.Match(line, @"^\[download\] Destination: (.+)$");
            if (m.Success) return m.Groups[1].Value.Trim();
            m = Regex.Match(line, @"^\[download\] (.+) has already been downloaded");
            if (m.Success) return m.Groups[1].Value.Trim();
            return "";
        }

        /// <summary>Cookies of a site in the Netscape format yt-dlp reads (sites like YouTube want the signed-in user's cookies).</summary>
        public static string NetscapeCookies(IEnumerable<(string domain, string path, bool secure, DateTime? expires, string name, string value)> cookies)
        {
            var sb = new StringBuilder("# Netscape HTTP Cookie File\n");
            foreach (var c in cookies)
            {
                if (string.IsNullOrEmpty(c.name) || c.name.IndexOfAny(new[] { '\t', '\n' }) >= 0 || (c.value ?? "").IndexOfAny(new[] { '\t', '\n' }) >= 0) continue;
                var domain = c.domain ?? "";
                long exp = c.expires.HasValue ? Math.Max(0, (long)(c.expires.Value.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds) : 0;
                sb.Append(domain).Append('\t').Append(domain.StartsWith(".") ? "TRUE" : "FALSE").Append('\t')
                  .Append(string.IsNullOrEmpty(c.path) ? "/" : c.path).Append('\t').Append(c.secure ? "TRUE" : "FALSE").Append('\t')
                  .Append(exp).Append('\t').Append(c.name).Append('\t').Append(c.value ?? "").Append('\n');
            }
            return sb.ToString();
        }
    }

    /// <summary>Page translation through Google's translating proxy (host.translate.goog): no key, works for public pages.</summary>
    public static class PageTranslate
    {
        public static readonly string[] Languages = { "ru", "en", "bg", "uk", "de", "fr", "es", "it", "pl", "tr", "pt", "zh-CN", "ja", "ko" };

        public static bool IsTranslated(string url) => UrlInput.HostOf(url).EndsWith(".translate.goog", StringComparison.OrdinalIgnoreCase);

        /// <summary>The proxy address of a page translated into lang ("" when the page can't be translated this way).</summary>
        public static string Translated(string url, string lang)
        {
            if (!Uri.TryCreate(url ?? "", UriKind.Absolute, out var u) || (u.Scheme != "https" && u.Scheme != "http") || u.HostNameType != UriHostNameType.Dns) return "";
            if (IsTranslated(url!)) return url!;
            var host = u.Host.Replace("-", "--").Replace(".", "-");
            var q = u.Query.TrimStart('?');
            var extra = "_x_tr_sl=auto&_x_tr_tl=" + Uri.EscapeDataString(lang) + "&_x_tr_hl=" + Uri.EscapeDataString(lang) + "&_x_tr_pto=wapp";
            return "https://" + host + ".translate.goog" + u.AbsolutePath + "?" + (q.Length > 0 ? q + "&" : "") + extra + u.Fragment;
        }

        /// <summary>The original address of a translated page.</summary>
        public static string Original(string url)
        {
            if (!IsTranslated(url) || !Uri.TryCreate(url, UriKind.Absolute, out var u)) return url;
            var h = u.Host.Substring(0, u.Host.Length - ".translate.goog".Length);
            h = h.Replace("--", "\u0001").Replace("-", ".").Replace("\u0001", "-");
            var parts = u.Query.TrimStart('?').Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries)
                         .Where(p => !p.StartsWith("_x_tr_", StringComparison.Ordinal)).ToList();
            return "https://" + h + u.AbsolutePath + (parts.Count > 0 ? "?" + string.Join("&", parts) : "") + u.Fragment;
        }

        static readonly string[] NonLatin = { "ru", "bg", "uk", "zh", "ja", "ko" };

        /// <summary>Should the address bar offer to translate? The page's lang attribute decides; without one, the script of its text
        /// ("cyr" or "lat") is compared with the target language.</summary>
        public static bool ShouldOffer(string pageLang, string script, string target)
        {
            if ((pageLang ?? "").Trim().Length >= 2) return Differs(pageLang!, target);
            var tl = (target ?? "").ToLowerInvariant().Split('-')[0];
            bool targetCyr = tl == "ru" || tl == "bg" || tl == "uk";
            if (script == "lat") return Array.IndexOf(NonLatin, tl) >= 0;
            if (script == "cyr") return !targetCyr;
            return false;
        }

        /// <summary>Does a page in pageLang need translating for someone who reads uiLang? ("" or the same language: no.)</summary>
        public static bool Differs(string pageLang, string target)
        {
            var p = (pageLang ?? "").Trim().ToLowerInvariant();
            if (p.Length < 2) return false;
            var a = p.Split('-', '_')[0];
            var b = (target ?? "").ToLowerInvariant().Split('-', '_')[0];
            return a != b;
        }
    }
}
