using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace ArtCore.Browser.Core
{
    // ------------------------------------------------------------------ updates

    public class UpdateInfo
    {
        public string Version = "";
        public string Notes = "";
        public string Url = "";
        public long Size;
        public string Page = "";
    }

    /// <summary>The same scheme as the other ArtCore programs: GitHub Releases → Setup.exe → silent install.</summary>
    public static class Updater
    {
        public const string Api = "https://api.github.com/repos/" + AppInfo.Repo + "/releases/latest";
        public const string ReleasesPage = "https://github.com/" + AppInfo.Repo + "/releases/latest";

        public static int[] Parse(string v)
        {
            var nums = new List<int>();
            var cur = new StringBuilder();
            foreach (var c in v ?? "")
            {
                if (char.IsDigit(c)) cur.Append(c);
                else if (cur.Length > 0) { nums.Add(int.Parse(cur.ToString())); cur.Clear(); if (nums.Count == 4) break; }
            }
            if (cur.Length > 0 && nums.Count < 4) nums.Add(int.Parse(cur.ToString()));
            return nums.ToArray();
        }

        public static bool IsNewer(string candidate, string current)
        {
            var a = Parse(candidate);
            var b = Parse(current);
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                int x = i < a.Length ? a[i] : 0, y = i < b.Length ? b[i] : 0;
                if (x != y) return x > y;
            }
            return false;
        }

        /// <summary>The release from the GitHub API answer when it is newer than this build (null otherwise).</summary>
        public static UpdateInfo? FromReleaseJson(string json, string currentVersion)
        {
            using (var doc = JsonDocument.Parse(json))
            {
                var r = doc.RootElement;
                if (Bool(r, "draft") || Bool(r, "prerelease")) return null;
                var tag = Str(r, "tag_name");
                if (!IsNewer(tag, currentVersion)) return null;
                var info = new UpdateInfo { Version = tag.TrimStart('v', 'V'), Notes = Str(r, "body"), Page = Str(r, "html_url") };
                if (info.Page.Length == 0) info.Page = ReleasesPage;
                if (r.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                    foreach (var a in assets.EnumerateArray())
                    {
                        var name = Str(a, "name").ToLowerInvariant();
                        if (name.StartsWith("artcorebrowser-setup") && name.EndsWith(".exe"))
                        {
                            info.Url = Str(a, "browser_download_url");
                            info.Size = a.TryGetProperty("size", out var s) && s.ValueKind == JsonValueKind.Number ? s.GetInt64() : 0;
                            break;
                        }
                    }
                return info;
            }
        }

        static string Str(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

        static bool Bool(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

        public static HttpClient Http()
        {
            var c = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("ArtCoreBrowser/" + AppInfo.Version);
            return c;
        }

        public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default(CancellationToken))
        {
            using (var http = Http())
            {
                http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                var resp = await http.GetAsync(Api, ct).ConfigureAwait(false);
                if ((int)resp.StatusCode == 404) return null;
                resp.EnsureSuccessStatusCode();
                return FromReleaseJson(await resp.Content.ReadAsStringAsync().ConfigureAwait(false), AppInfo.Version);
            }
        }

        public static async Task<string> DownloadAsync(UpdateInfo info, IProgress<double>? progress, CancellationToken ct)
        {
            var name = Path.GetFileName(new Uri(info.Url).LocalPath);
            if (string.IsNullOrEmpty(name)) name = "ArtCoreBrowser-Setup.exe";
            var path = Path.Combine(Path.GetTempPath(), name);
            using (var http = Http())
            using (var resp = await http.GetAsync(info.Url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
            {
                resp.EnsureSuccessStatusCode();
                long total = resp.Content.Headers.ContentLength ?? info.Size;
                long done = 0;
                using (var src = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var dst = File.Create(path + ".part"))
                {
                    var buf = new byte[256 * 1024];
                    int n;
                    while ((n = await src.ReadAsync(buf, 0, buf.Length, ct).ConfigureAwait(false)) > 0)
                    {
                        await dst.WriteAsync(buf, 0, n, ct).ConfigureAwait(false);
                        done += n;
                        if (total > 0) progress?.Report((double)done / total);
                    }
                }
                if (info.Size > 0 && done != info.Size)
                {
                    File.Delete(path + ".part");
                    throw new IOException("download incomplete: " + done + " of " + info.Size + " bytes");
                }
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(path + ".part", path);
            return path;
        }

        /// <summary>Starts the silent update right after the browser exits; setup.iss starts the browser again.</summary>
        public static void RunInstaller(string path)
        {
            var inner = "ping -n 3 127.0.0.1 >nul & start \"\" \"" + path + "\" /SILENT /SP- /NOCANCEL /CLOSEAPPLICATIONS";
            Process.Start(new ProcessStartInfo("cmd.exe", "/d /s /c \"" + inner + "\"")
            {
                CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden,
            });
        }
    }

    // ------------------------------------------------------------------ filter lists

    /// <summary>Downloads the filter lists (once a week), keeps them in Data\Filters, builds the engine.</summary>
    public static class FilterLists
    {
        public static readonly TimeSpan MaxAge = TimeSpan.FromDays(7);

        public static string CacheFile(FilterListInfo l)
        {
            using (var sha = SHA1.Create())
            {
                var h = sha.ComputeHash(Encoding.UTF8.GetBytes(l.Url));
                var sb = new StringBuilder();
                for (int i = 0; i < 6; i++) sb.Append(h[i].ToString("x2"));
                return Path.Combine(AppPaths.FiltersDir, sb + ".txt");
            }
        }

        public static FilterEngine BuildFromCache(Settings s, string customRules = "")
        {
            var texts = new List<string> { BuiltInFilters.Text };
            foreach (var l in s.FilterLists)
            {
                if (!l.Enabled) continue;
                var f = CacheFile(l);
                if (File.Exists(f))
                {
                    try { texts.Add(File.ReadAllText(f, Encoding.UTF8)); } catch (IOException) { }
                }
            }
            texts.Add(customRules ?? "");
            return FilterEngine.Build(texts);
        }

        public static bool NeedUpdate(Settings s, DateTime now)
        {
            foreach (var l in s.FilterLists)
                if (l.Enabled && (now - l.Updated > MaxAge || !File.Exists(CacheFile(l)))) return true;
            return false;
        }

        /// <summary>Downloads the enabled lists that are older than a week (force: all of them). Returns the errors.</summary>
        public static async Task<List<string>> UpdateAsync(Settings s, bool force, CancellationToken ct)
        {
            var errors = new List<string>();
            Directory.CreateDirectory(AppPaths.FiltersDir);
            using (var http = Updater.Http())
            {
                foreach (var l in s.FilterLists.ToList())
                {
                    if (!l.Enabled) continue;
                    var f = CacheFile(l);
                    if (!force && DateTime.UtcNow - l.Updated < MaxAge && File.Exists(f)) continue;
                    try
                    {
                        var text = await http.GetStringAsync(l.Url).ConfigureAwait(false);
                        ct.ThrowIfCancellationRequested();
                        if (text.Length < 50 || text.TrimStart().StartsWith("<")) throw new IOException("not a filter list");
                        File.WriteAllText(f + ".tmp", text, new UTF8Encoding(false));
                        if (File.Exists(f)) File.Delete(f);
                        File.Move(f + ".tmp", f);
                        l.Updated = DateTime.UtcNow;
                        l.Rules = CountRules(text);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        errors.Add(l.Name + ": " + ex.Message);
                    }
                }
            }
            return errors;
        }

        public static int CountRules(string text)
        {
            int n = 0;
            using (var r = new StringReader(text))
            {
                string? line;
                while ((line = r.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length > 0 && line[0] != '!' && line[0] != '[' && line[0] != '#') n++;
                    else if (line.StartsWith("##")) n++;
                }
            }
            return n;
        }

        public static string CustomRulesFile => AppPaths.DataFile("my-filters.txt");

        public static string LoadCustomRules()
        {
            try { return File.Exists(CustomRulesFile) ? File.ReadAllText(CustomRulesFile, Encoding.UTF8) : ""; }
            catch (IOException) { return ""; }
        }

        public static void SaveCustomRules(string text) =>
            File.WriteAllText(CustomRulesFile, text ?? "", new UTF8Encoding(false));
    }

    // ------------------------------------------------------------------ session

    public class SessionTab
    {
        public string Url { get; set; } = "";
        public string Title { get; set; } = "";
        public bool Pinned { get; set; }
    }

    public class SessionWindow
    {
        public List<SessionTab> Tabs { get; set; } = new List<SessionTab>();
        public int Active { get; set; }
    }

    /// <summary>The open windows and their tabs (restored at the next start), plus recently closed tabs.</summary>
    public class SessionData
    {
        public List<SessionWindow> Windows { get; set; } = new List<SessionWindow>();
        public List<SessionTab> Closed { get; set; } = new List<SessionTab>();
    }

    public static class Session
    {
        public static string FilePath => AppPaths.DataFile("session.json");
        public static SessionData Load() => JsonFile.Load<SessionData>(FilePath);
        public static void Save(SessionData d) => JsonFile.Save(FilePath, d);
    }

    // ------------------------------------------------------------------ the other ArtCore programs

    public static class ArtCoreApps
    {
        public const string ClientExe = "ArtCoreClient.exe";
        public const string ClientAppId = "{EDD638BA-DFA8-4290-AE9C-56E7089265B2}_is1";
        public const string ClientName = "ArtCore Client";
        public const string ClientReleases = "https://github.com/Ruf790/artcore-torrent-client/releases/latest";

        /// <summary>ArtCoreClient.exe when ArtCore Client is installed ("" otherwise): the path from Settings, its «Open with»
        /// entry, its installer record (per user or for all users), the usual folders. ARTCORE_CLIENT overrides it (tests).</summary>
        public static string FindClient(string overridePath = "")
        {
            var env = Environment.GetEnvironmentVariable("ARTCORE_CLIENT");
            if (env != null) return env.Length > 0 && File.Exists(env) ? env : "";
            if (!string.IsNullOrEmpty(overridePath) && File.Exists(overridePath)) return overridePath;
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return "";
            var found = new List<string>();
            try
            {
                foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
                {
                    using (var k = root.OpenSubKey(@"Software\Classes\Applications\" + ClientExe + @"\shell\open\command"))
                    {
                        var cmd = k?.GetValue("") as string;
                        if (!string.IsNullOrEmpty(cmd)) found.Add(ExeFromCommand(cmd!));
                    }
                    foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                    {
                        using (var b = RegistryKey.OpenBaseKey(root == Registry.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, view))
                        using (var k = b.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + ClientAppId))
                        {
                            var loc = k?.GetValue("InstallLocation") as string;
                            if (!string.IsNullOrEmpty(loc)) found.Add(Path.Combine(loc!, ClientExe));
                        }
                    }
                }
            }
            catch (Exception) { }
            foreach (var pair in new[] { new[] { "LOCALAPPDATA", "Programs" }, new[] { "ProgramFiles", "" }, new[] { "ProgramFiles(x86)", "" } })
            {
                var b = Environment.GetEnvironmentVariable(pair[0]);
                if (!string.IsNullOrEmpty(b)) found.Add(Path.Combine(b, pair[1], ClientName, ClientExe));
            }
            foreach (var p in found)
                if (!string.IsNullOrEmpty(p) && File.Exists(p)) return p;
            return "";
        }

        public static string ExeFromCommand(string cmd)
        {
            cmd = cmd.Trim();
            if (cmd.StartsWith("\""))
            {
                int close = cmd.IndexOf('"', 1);
                return close > 1 ? cmd.Substring(1, close - 1) : cmd.Trim('"');
            }
            int sp = cmd.IndexOf(".exe ", StringComparison.OrdinalIgnoreCase);
            return sp > 0 ? cmd.Substring(0, sp + 4) : cmd;
        }

        /// <summary>Hands a magnet link or a .torrent file to ArtCore Client (an already running client takes it over).</summary>
        public static bool SendToClient(string exe, string magnetOrFile)
        {
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return false;
            var psi = new ProcessStartInfo(exe, "\"" + magnetOrFile.Replace("\"", "%22") + "\"") { UseShellExecute = false };
            psi.WorkingDirectory = Path.GetDirectoryName(exe) ?? "";
            Process.Start(psi);
            return true;
        }
    }
}
