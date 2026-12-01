using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ArtCore.Browser.Core
{
    /// <summary>A Chrome extension installed in the browser: an unpacked folder in Data\Extensions loaded at start.</summary>
    public class ExtensionInfo
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Version { get; set; } = "";
        public string Description { get; set; } = "";
        public string Path { get; set; } = "";
        public bool Enabled { get; set; } = true;
        /// <summary>"store" (Chrome Web Store), "folder" (an unpacked folder the user picked).</summary>
        public string Source { get; set; } = "store";
        public string Popup { get; set; } = "";
        public string Options { get; set; } = "";
        public string Icon { get; set; } = "";
        public int ManifestVersion { get; set; }
        public DateTime Installed { get; set; } = DateTime.UtcNow;
    }

    public static class Extensions
    {
        static readonly Regex IdRx = new Regex("^[a-p]{32}$");

        /// <summary>The extension ID in a Chrome Web Store link (or the ID itself).</summary>
        public static string IdFromInput(string input)
        {
            input = (input ?? "").Trim();
            if (IdRx.IsMatch(input)) return input;
            var m = Regex.Match(input, "(?:chromewebstore\\.google\\.com|chrome\\.google\\.com/webstore)/detail/(?:[^/?#]+/)?([a-p]{32})", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.ToLowerInvariant() : "";
        }

        public static bool IsStoreDetail(string url) => IdFromInput(url).Length > 0 && !IdRx.IsMatch((url ?? "").Trim());

        public static string CrxUrl(string id, string chromiumVersion) =>
            "https://clients2.google.com/service/update2/crx?response=redirect&prodversion=" + Uri.EscapeDataString(chromiumVersion) +
            "&acceptformat=crx2,crx3&x=id%3D" + id + "%26uc";

        /// <summary>Chrome's extension ID: the first 16 bytes of SHA-256, each nibble written as a letter a..p.</summary>
        public static string IdFromBytes(byte[] data)
        {
            using (var sha = SHA256.Create())
            {
                var h = sha.ComputeHash(data);
                var sb = new StringBuilder(32);
                for (int i = 0; i < 16; i++)
                {
                    sb.Append((char)('a' + (h[i] >> 4)));
                    sb.Append((char)('a' + (h[i] & 15)));
                }
                return sb.ToString();
            }
        }

        /// <summary>The ID Chrome gives an unpacked extension without a "key": from its path (UTF-16, drive letter in capitals).</summary>
        public static string IdFromPath(string path)
        {
            var p = System.IO.Path.GetFullPath(path).TrimEnd('\\', '/');
            if (p.Length > 1 && p[1] == ':') p = char.ToUpperInvariant(p[0]) + p.Substring(1);
            return IdFromBytes(Encoding.Unicode.GetBytes(p));
        }

        // ------------------------------------------------------------------ CRX

        /// <summary>A CRX file (version 2 or 3): the public keys of its header and the zip after it.</summary>
        public static (List<byte[]> keys, byte[] zip) ReadCrx(byte[] crx)
        {
            if (crx.Length < 16 || crx[0] != (byte)'C' || crx[1] != (byte)'r' || crx[2] != (byte)'2' || crx[3] != (byte)'4')
            {
                if (crx.Length > 4 && crx[0] == (byte)'P' && crx[1] == (byte)'K') return (new List<byte[]>(), crx);     // a plain zip
                throw new InvalidDataException("not a CRX file");
            }
            int version = BitConverter.ToInt32(crx, 4);
            var keys = new List<byte[]>();
            if (version == 2)
            {
                int keyLen = BitConverter.ToInt32(crx, 8), sigLen = BitConverter.ToInt32(crx, 12);
                keys.Add(Slice(crx, 16, keyLen));
                int start = 16 + keyLen + sigLen;
                return (keys, Slice(crx, start, crx.Length - start));
            }
            if (version != 3) throw new InvalidDataException("CRX version " + version);
            int headerLen = BitConverter.ToInt32(crx, 8);
            var header = Slice(crx, 12, headerLen);
            // CrxFileHeader: 2 = sha256_with_rsa, 3 = sha256_with_ecdsa (AsymmetricKeyProof: 1 = public_key)
            foreach (var (field, value) in Proto(header))
                if (field == 2 || field == 3)
                    foreach (var (f2, v2) in Proto(value))
                        if (f2 == 1) keys.Add(v2);
            int zipStart = 12 + headerLen;
            return (keys, Slice(crx, zipStart, crx.Length - zipStart));
        }

        static byte[] Slice(byte[] a, int start, int len)
        {
            if (start < 0 || len < 0 || start + len > a.Length) throw new InvalidDataException("broken CRX");
            var r = new byte[len];
            Buffer.BlockCopy(a, start, r, 0, len);
            return r;
        }

        /// <summary>The length-delimited fields of a protobuf message (enough for the CRX header).</summary>
        static IEnumerable<(int field, byte[] value)> Proto(byte[] b)
        {
            int i = 0;
            while (i < b.Length)
            {
                ulong tag = Varint(b, ref i);
                int field = (int)(tag >> 3), wire = (int)(tag & 7);
                if (wire == 2)
                {
                    int len = (int)Varint(b, ref i);
                    if (len < 0 || i + len > b.Length) yield break;
                    var v = new byte[len];
                    Buffer.BlockCopy(b, i, v, 0, len);
                    i += len;
                    yield return (field, v);
                }
                else if (wire == 0) Varint(b, ref i);
                else if (wire == 5) i += 4;
                else if (wire == 1) i += 8;
                else yield break;
            }
        }

        static ulong Varint(byte[] b, ref int i)
        {
            ulong r = 0;
            int shift = 0;
            while (i < b.Length)
            {
                byte x = b[i++];
                r |= (ulong)(x & 0x7f) << shift;
                if ((x & 0x80) == 0) break;
                shift += 7;
                if (shift > 63) break;
            }
            return r;
        }

        // ------------------------------------------------------------------ installing

        /// <summary>Unpacks a CRX (or zip) into root\id\version. The store ID is kept: the matching public key goes
        /// into the manifest as "key", so the extension keeps its ID (and its storage) like in Chrome.</summary>
        public static ExtensionInfo InstallCrx(string root, byte[] crx, string expectedId)
        {
            var (keys, zip) = ReadCrx(crx);
            string id = expectedId;
            byte[]? key = keys.FirstOrDefault(k => IdFromBytes(k) == expectedId) ?? keys.FirstOrDefault();
            if (key != null && id.Length == 0) id = IdFromBytes(key);
            if (id.Length == 0) throw new InvalidDataException("no extension ID");
            var tmp = System.IO.Path.Combine(root, id + ".tmp");
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            Directory.CreateDirectory(tmp);
            using (var ms = new MemoryStream(zip))
            using (var z = new ZipArchive(ms, ZipArchiveMode.Read))
                foreach (var e in z.Entries)
                {
                    var name = e.FullName.Replace('\\', '/');
                    if (name.EndsWith("/") || name.Length == 0) continue;
                    var dest = System.IO.Path.GetFullPath(System.IO.Path.Combine(tmp, name));
                    if (!dest.StartsWith(System.IO.Path.GetFullPath(tmp), StringComparison.OrdinalIgnoreCase)) continue;     // no ../
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(dest)!);
                    using (var src = e.Open())
                    using (var dst = File.Create(dest))
                        src.CopyTo(dst);
                }
            if (!File.Exists(System.IO.Path.Combine(tmp, "manifest.json"))) { Directory.Delete(tmp, true); throw new InvalidDataException("no manifest.json"); }
            if (key != null) SetKey(System.IO.Path.Combine(tmp, "manifest.json"), Convert.ToBase64String(key));
            // Chrome refuses an unpacked extension with a _metadata folder of the store (verified_contents)
            var meta = System.IO.Path.Combine(tmp, "_metadata");
            if (Directory.Exists(meta)) Directory.Delete(meta, true);
            var info = ReadManifest(tmp);
            var dir = System.IO.Path.Combine(root, id, Safe(info.Version.Length > 0 ? info.Version : "0"));
            var parent = System.IO.Path.Combine(root, id);
            if (Directory.Exists(parent)) Directory.Delete(parent, true);
            Directory.CreateDirectory(parent);
            Directory.Move(tmp, dir);
            info.Path = dir;
            info.Id = id;
            info.Source = "store";
            return info;
        }

        /// <summary>Copies an unpacked extension folder into root\local-…; its ID is then the one of that copy's path
        /// (or of its "key").</summary>
        public static ExtensionInfo InstallFolder(string root, string folder)
        {
            if (!File.Exists(System.IO.Path.Combine(folder, "manifest.json"))) throw new InvalidDataException("no manifest.json");
            var probe = ReadManifest(folder);
            var dir = System.IO.Path.Combine(root, "local-" + Safe(probe.Name).ToLowerInvariant() + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            CopyDir(folder, dir);
            var info = ReadManifest(dir);
            info.Path = dir;
            info.Source = "folder";
            info.Id = KeyOf(dir) is string k ? IdFromBytes(Convert.FromBase64String(k)) : IdFromPath(dir);
            return info;
        }

        static string? KeyOf(string dir)
        {
            try
            {
                var j = JsonNode.Parse(File.ReadAllText(System.IO.Path.Combine(dir, "manifest.json")), null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                var k = j?["key"]?.GetValue<string>();
                return string.IsNullOrWhiteSpace(k) ? null : k;
            }
            catch (Exception) { return null; }
        }

        static void SetKey(string manifest, string key)
        {
            var opts = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            var text = File.ReadAllText(manifest);
            if (text.Length > 0 && text[0] == '﻿') text = text.Substring(1);
            var j = JsonNode.Parse(text, null, opts) as JsonObject ?? throw new InvalidDataException("manifest.json");
            j["key"] = key;
            File.WriteAllText(manifest, j.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        }

        /// <summary>Name, version, popup, options page and icon from manifest.json ("__MSG_x__" names from _locales).</summary>
        public static ExtensionInfo ReadManifest(string dir)
        {
            var opts = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            var text = File.ReadAllText(System.IO.Path.Combine(dir, "manifest.json"));
            if (text.Length > 0 && text[0] == '﻿') text = text.Substring(1);
            var j = JsonNode.Parse(text, null, opts) as JsonObject ?? throw new InvalidDataException("manifest.json");
            string S(JsonNode? n) { try { return n?.GetValue<string>() ?? ""; } catch (Exception) { return ""; } }
            var info = new ExtensionInfo
            {
                Name = S(j["name"]), Version = S(j["version"]), Description = S(j["description"]),
                ManifestVersion = j["manifest_version"] is JsonNode mv && int.TryParse(mv.ToString(), out var v) ? v : 2,
                Popup = S(j["action"]?["default_popup"]) is string p1 && p1.Length > 0 ? p1 : S(j["browser_action"]?["default_popup"]),
                Options = S(j["options_ui"]?["page"]) is string o1 && o1.Length > 0 ? o1 : S(j["options_page"]),
            };
            if (j["icons"] is JsonObject icons)
            {
                var best = icons.Select(kv => (size: int.TryParse(kv.Key, out var n) ? n : 0, path: S(kv.Value))).Where(x => x.path.Length > 0)
                                .OrderBy(x => Math.Abs(x.size - 32)).ThenByDescending(x => x.size).FirstOrDefault();
                info.Icon = best.path ?? "";
            }
            var locale = S(j["default_locale"]);
            info.Name = Localize(dir, locale, info.Name);
            info.Description = Localize(dir, locale, info.Description);
            if (info.Name.Length == 0) info.Name = new DirectoryInfo(dir).Name;
            return info;
        }

        static string Localize(string dir, string defaultLocale, string s)
        {
            var m = Regex.Match(s, "^__MSG_(\\w+)__$");
            if (!m.Success) return s;
            var key = m.Groups[1].Value;
            foreach (var loc in new[] { Loc.Lang == "en" ? "en" : "ru", defaultLocale, "en" }.Where(x => x.Length > 0).Distinct())
            {
                var f = System.IO.Path.Combine(dir, "_locales", loc, "messages.json");
                if (!File.Exists(f)) continue;
                try
                {
                    var j = JsonNode.Parse(File.ReadAllText(f), null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject;
                    var hit = j?.FirstOrDefault(kv => string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)).Value;
                    var msg = hit?["message"]?.GetValue<string>();
                    if (!string.IsNullOrEmpty(msg)) return msg!;
                }
                catch (Exception) { }
            }
            return key;
        }

        static string Safe(string s)
        {
            var sb = new StringBuilder();
            foreach (var c in s) sb.Append(char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_' ? c : '-');
            var r = sb.ToString().Trim('-');
            return r.Length == 0 ? "ext" : r.Length > 40 ? r.Substring(0, 40) : r;
        }

        static void CopyDir(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from)) File.Copy(f, System.IO.Path.Combine(to, System.IO.Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(from))
            {
                var n = System.IO.Path.GetFileName(d);
                if (n == ".git" || n == "_metadata") continue;
                CopyDir(d, System.IO.Path.Combine(to, n));
            }
        }

        /// <summary>The folders to give Chromium (--load-extension): the enabled ones that are still there.</summary>
        public static List<string> LoadList(IEnumerable<ExtensionInfo> list) =>
            list.Where(e => e.Enabled && Directory.Exists(e.Path) && File.Exists(System.IO.Path.Combine(e.Path, "manifest.json"))).Select(e => e.Path).ToList();
    }

    /// <summary>How much the blocker stopped: in all and per site (the page's site, not the ad's), kept in adstats.json.</summary>
    public class AdStatsData
    {
        public long Total { get; set; }
        public DateTime Since { get; set; } = DateTime.UtcNow;
        public Dictionary<string, long> Sites { get; set; } = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class AdStats
    {
        readonly object _lock = new object();
        readonly string _file;
        bool _dirty;
        public AdStatsData Data { get; private set; } = new AdStatsData();

        public AdStats(string file) { _file = file; }

        public static AdStats Open(string file)
        {
            var s = new AdStats(file);
            try { if (File.Exists(file)) s.Data = JsonSerializer.Deserialize<AdStatsData>(File.ReadAllText(file)) ?? new AdStatsData(); }
            catch (Exception) { }
            if (s.Data.Sites == null) s.Data.Sites = new Dictionary<string, long>();
            s.Data.Sites = new Dictionary<string, long>(s.Data.Sites, StringComparer.OrdinalIgnoreCase);
            return s;
        }

        public void Count(string host)
        {
            host = (host ?? "").ToLowerInvariant();
            if (host.StartsWith("www.")) host = host.Substring(4);
            if (host.Length == 0) return;      // files and the browser's own pages
            lock (_lock)
            {
                Data.Total++;
                Data.Sites[host] = (Data.Sites.TryGetValue(host, out var n) ? n : 0) + 1;
                _dirty = true;
            }
        }

        public long Site(string host)
        {
            host = (host ?? "").ToLowerInvariant();
            if (host.StartsWith("www.")) host = host.Substring(4);
            lock (_lock) return Data.Sites.TryGetValue(host, out var n) ? n : 0;
        }

        public List<(string host, long count)> Top(int n)
        {
            lock (_lock) return Data.Sites.OrderByDescending(kv => kv.Value).Take(n).Select(kv => (kv.Key, kv.Value)).ToList();
        }

        public void Reset()
        {
            lock (_lock) { Data = new AdStatsData(); _dirty = true; }
            Save();
        }

        public void Save()
        {
            string json;
            lock (_lock)
            {
                if (!_dirty) return;
                _dirty = false;
                // the sites with the most, so the file stays small
                if (Data.Sites.Count > 2000)
                    Data.Sites = Data.Sites.OrderByDescending(kv => kv.Value).Take(1000).ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
                json = JsonSerializer.Serialize(Data);
            }
            try { File.WriteAllText(_file, json); } catch (Exception) { }
        }
    }

    public static class ElementPicker
    {
        /// <summary>The filter line that hides an element on a site ("example.com##.ad-box"), "" if the selector is unusable.</summary>
        public static string Rule(string host, string selector)
        {
            host = (host ?? "").Trim().ToLowerInvariant();
            if (host.StartsWith("www.")) host = host.Substring(4);
            selector = (selector ?? "").Trim().Replace("\r", " ").Replace("\n", " ");
            if (host.Length == 0 || selector.Length == 0 || selector.Length > 500 || selector.Contains("##") || selector.Contains("#@#")) return "";
            return host + "##" + selector;
        }

        /// <summary>Adds a line to the user's own filters unless it is there.</summary>
        public static string AddLine(string rules, string line)
        {
            var lines = (rules ?? "").Replace("\r\n", "\n").Split('\n').ToList();
            if (lines.Any(l => l.Trim() == line)) return rules ?? "";
            var text = (rules ?? "").TrimEnd();
            return (text.Length > 0 ? text + "\n" : "") + line + "\n";
        }
    }

    public static class BingDaily
    {
        /// <summary>The picture of the day from Bing's HPImageArchive answer: full address, credit, link ("" when it can't be read).</summary>
        public static (string img, string credit, string link) Parse(string json)
        {
            try
            {
                using (var doc = JsonDocument.Parse(json))
                {
                    if (!doc.RootElement.TryGetProperty("images", out var images) || images.ValueKind != JsonValueKind.Array || images.GetArrayLength() == 0) return ("", "", "");
                    var i = images[0];
                    string S(string n) => i.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
                    var url = S("url");
                    if (url.Length == 0) return ("", "", "");
                    if (url.StartsWith("/")) url = "https://www.bing.com" + url;
                    var link = S("copyrightlink");
                    return (url, S("copyright"), link.StartsWith("http") ? link : "");
                }
            }
            catch (Exception) { return ("", "", ""); }
        }
    }

    /// <summary>The buttons right of the address bar: their order and whether they show (show, hide, auto = when there is something).</summary>
    public static class Toolbar
    {
        public static readonly string[] Ids = { "split", "read", "fav", "hist", "now", "ext", "capture", "top", "dl" };
        static readonly string[] AutoIds = { "now", "ext", "dl" };

        public static bool CanAuto(string id) => Array.IndexOf(AutoIds, id) >= 0;

        static string DefaultMode(Settings s, string id)
        {
            switch (id)
            {
                case "fav": return s.ShowFavoritesButton ? "show" : "hide";
                case "hist": return s.ShowHistoryButton ? "show" : "hide";
                case "dl": return s.ShowDownloadsButton ? "show" : "auto";
                case "now": case "ext": return "auto";
                case "capture": case "top": return "hide";
                default: return "show";
            }
        }

        public static List<(string id, string mode)> Layout(Settings s)
        {
            var order = (s.ToolbarOrder ?? new List<string>()).Where(i => Array.IndexOf(Ids, i) >= 0).Distinct().ToList();
            foreach (var i in Ids) if (!order.Contains(i)) order.Insert(Math.Min(order.Count, Array.IndexOf(Ids, i)), i);
            return order.Select(i => (i, Mode(s, i))).ToList();
        }

        public static string Mode(Settings s, string id)
        {
            if (s.ToolbarModes != null && s.ToolbarModes.TryGetValue(id, out var m) && (m == "show" || m == "hide" || m == "auto" && CanAuto(id))) return m;
            return DefaultMode(s, id);
        }

        public static void SetMode(Settings s, string id, string mode)
        {
            if (Array.IndexOf(Ids, id) < 0 || !(mode == "show" || mode == "hide" || mode == "auto" && CanAuto(id))) return;
            if (s.ToolbarModes == null) s.ToolbarModes = new Dictionary<string, string>();
            s.ToolbarModes[id] = mode;
            if (id == "fav") s.ShowFavoritesButton = mode == "show";
            if (id == "hist") s.ShowHistoryButton = mode == "show";
            if (id == "dl") s.ShowDownloadsButton = mode == "show";
        }

        public static void Move(Settings s, string id, int dir)
        {
            var order = Layout(s).Select(x => x.id).ToList();
            int i = order.IndexOf(id), j = i + dir;
            if (i < 0 || j < 0 || j >= order.Count) return;
            order[i] = order[j];
            order[j] = id;
            s.ToolbarOrder = order;
        }

        public static void Reset(Settings s)
        {
            s.ToolbarOrder = new List<string>();
            s.ToolbarModes = new Dictionary<string, string>();
            s.ShowFavoritesButton = true;
            s.ShowHistoryButton = false;
            s.ShowDownloadsButton = true;
        }
    }
}
