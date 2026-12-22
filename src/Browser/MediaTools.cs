using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    /// <summary>Video and audio of a page in the other ArtCore programs: ArtCore Player plays it (yt-dlp finds the streams,
    /// an mpv EDL file joins separate video and audio into one film), ArtCore Music gets the audio, ArtCore Convert the video.
    /// yt-dlp (and deno, which YouTube needs) are downloaded on first use and keep themselves up to date.</summary>
    public static class MediaTools
    {
        const string YtDlpUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";
        const string DenoUrl = "https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip";

        static string YtDlpExe => Path.Combine(AppPaths.ToolsDir, "yt-dlp.exe");
        static string DenoExe => Path.Combine(AppPaths.ToolsDir, "deno.exe");
        public static bool HasYtDlp => File.Exists(YtDlpExe);

        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);

        static MediaTools()
        {
            Http.DefaultRequestHeaders.UserAgent.ParseAdd(AppInfo.Name.Replace(" ", "") + "/" + AppInfo.Version);
        }

        public static ArtCoreApp? AppByKey(string key)
        {
            switch (key)
            {
                case "player": return ArtCoreApps.Player;
                case "music": return ArtCoreApps.Music;
                case "convert": return ArtCoreApps.Convert;
                case "client": return ArtCoreApps.Client;
            }
            return null;
        }

        public static string Exe(ArtCoreApp a)
        {
            var s = App.Settings;
            var path = a == ArtCoreApps.Player ? s.PlayerPath : a == ArtCoreApps.Music ? s.MusicPath : a == ArtCoreApps.Convert ? s.ConvertPath : s.ClientPath;
            return ArtCoreApps.Find(a, path);
        }

        public static void Missing(MainWindow w, ArtCoreApp a) =>
            w.Toast(Loc.T("media.notInstalled", a.Name), "fa-circle-info", Loc.T("media.get", a.Name), () => w.AddTab(a.Releases, true, w.Active), 10);

        public static string MusicFolder()
        {
            var f = App.Settings.MusicFolder;
            return string.IsNullOrWhiteSpace(f) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), AppInfo.Name) : f;
        }

        // ------------------------------------------------------------------ yt-dlp and deno

        public static async Task<bool> EnsureTools(MainWindow w)
        {
            await Gate.WaitAsync();
            try
            {
                Directory.CreateDirectory(AppPaths.ToolsDir);
                if (!File.Exists(YtDlpExe)) await Fetch(w, YtDlpUrl, YtDlpExe, false);
                if (!File.Exists(DenoExe))
                {
                    try { await Fetch(w, DenoUrl, DenoExe, true); }
                    catch (Exception ex) { Program.Trace("deno: " + ex.Message); }    // yt-dlp still works for most sites without it
                }
                return File.Exists(YtDlpExe);
            }
            catch (Exception ex)
            {
                w.Toast(Loc.T("media.toolsFailed", ex.Message), "fa-triangle-exclamation", null, null, 12);
                return false;
            }
            finally { Gate.Release(); }
        }

        static async Task Fetch(MainWindow w, string url, string dest, bool zipped)
        {
            var tmp = dest + ".part";
            using (var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            {
                resp.EnsureSuccessStatusCode();
                long total = resp.Content.Headers.ContentLength ?? -1;
                using (var src = await resp.Content.ReadAsStreamAsync())
                using (var f = File.Create(tmp))
                {
                    var buf = new byte[1 << 16];
                    long got = 0;
                    var last = DateTime.MinValue;
                    int n;
                    while ((n = await src.ReadAsync(buf, 0, buf.Length)) > 0)
                    {
                        await f.WriteAsync(buf, 0, n);
                        got += n;
                        if ((DateTime.UtcNow - last).TotalMilliseconds < 400) continue;
                        last = DateTime.UtcNow;
                        var pct = total > 0 ? (got * 100 / total) + "%" : Format.Size(got);
                        w.Toast(Loc.T("media.tools", pct), "fa-download", null, null, 120);
                    }
                }
            }
            if (zipped)
            {
                using (var zs = File.OpenRead(tmp))
                using (var z = new ZipArchive(zs, ZipArchiveMode.Read))
                {
                    var e = z.Entries.FirstOrDefault(x => x.Name.Equals(Path.GetFileName(dest), StringComparison.OrdinalIgnoreCase))
                            ?? throw new InvalidDataException(Path.GetFileName(dest) + " not in the archive");
                    using (var s = e.Open())
                    using (var o = File.Create(dest + ".new")) await s.CopyToAsync(o);
                }
                File.Delete(tmp);
                tmp = dest + ".new";
            }
            if (File.Exists(dest)) File.Delete(dest);
            File.Move(tmp, dest);
        }

        /// <summary>yt-dlp updates itself every few days (sites change, and yt-dlp follows them).</summary>
        static void MaybeUpdate()
        {
            var s = App.Settings;
            if (!File.Exists(YtDlpExe) || (DateTime.UtcNow - s.ToolsChecked).TotalDays < 3) return;
            s.ToolsChecked = DateTime.UtcNow;
            App.SaveSettings();
            _ = Task.Run(() => Run(new[] { "-U" }, null, CancellationToken.None));
        }

        sealed class Result
        {
            public int Code = -1;
            public string Out = "";
            public string Error = "";
        }

        static string Quote(string a)
        {
            if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return a;
            var sb = new StringBuilder("\"");
            int slashes = 0;
            foreach (var c in a)
            {
                if (c == '\\') { slashes++; continue; }
                if (c == '"') { sb.Append('\\', slashes * 2 + 1); sb.Append('"'); }
                else { sb.Append('\\', slashes); sb.Append(c); }
                slashes = 0;
            }
            sb.Append('\\', slashes * 2).Append('"');
            return sb.ToString();
        }

        static Task<Result> Run(IEnumerable<string> args, Action<string>? onLine, CancellationToken ct)
        {
            return Task.Run(() =>
            {
                var r = new Result();
                var psi = new ProcessStartInfo(YtDlpExe, string.Join(" ", args.Select(Quote)))
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, WorkingDirectory = AppPaths.ToolsDir,
                };
                psi.EnvironmentVariables["PATH"] = AppPaths.ToolsDir + ";" + Environment.GetEnvironmentVariable("PATH");
                psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
                psi.EnvironmentVariables["PYTHONUTF8"] = "1";
                var output = new StringBuilder();
                var errors = new List<string>();
                using (var p = new Process { StartInfo = psi })
                {
                    p.OutputDataReceived += (s, e) =>
                    {
                        if (e.Data == null) return;
                        lock (output) output.Append(e.Data).Append('\n');
                        onLine?.Invoke(e.Data);
                    };
                    p.ErrorDataReceived += (s, e) =>
                    {
                        if (e.Data == null) return;
                        lock (errors) errors.Add(e.Data);
                        onLine?.Invoke(e.Data);
                    };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    using (ct.Register(() => { try { if (!p.HasExited) p.Kill(); } catch (Exception) { } }))
                        p.WaitForExit();
                    r.Code = p.ExitCode;
                }
                r.Out = output.ToString();
                lock (errors)
                {
                    var e = errors.LastOrDefault(x => x.StartsWith("ERROR", StringComparison.Ordinal)) ?? errors.LastOrDefault() ?? "";
                    r.Error = e.StartsWith("ERROR: ", StringComparison.Ordinal) ? e.Substring(7) : e;
                }
                return r;
            });
        }

        /// <summary>The page's cookies for yt-dlp (signed-in YouTube, age checks), in a temporary file ("" when there are none).</summary>
        static async Task<string> CookieFile(MainWindow w, string url)
        {
            try
            {
                var mgr = w.IsPrivate ? App.PrivateContext.GetCookieManager(null) : Cef.GetGlobalCookieManager();
                var list = await mgr.VisitUrlCookiesAsync(url, true);
                if (list == null || list.Count == 0) return "";
                var dir = Path.Combine(Path.GetTempPath(), "ArtCoreBrowser");
                Directory.CreateDirectory(dir);
                var f = Path.Combine(dir, "cookies-" + Guid.NewGuid().ToString("N") + ".txt");
                File.WriteAllText(f, YtDlp.NetscapeCookies(list.Select(c => (c.Domain, c.Path, c.Secure, c.Expires, c.Name, c.Value))), new UTF8Encoding(false));
                return f;
            }
            catch (Exception) { return ""; }
        }

        static void Delete(string f)
        {
            try { if (f.Length > 0 && File.Exists(f)) File.Delete(f); } catch (Exception) { }
        }

        static void PausePage(BrowserTab t)
        {
            try { t.View?.ExecuteScriptAsync("document.querySelectorAll('video,audio').forEach(function(m){try{m.pause()}catch(e){}})"); }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------ ArtCore Player

        public static async Task Play(MainWindow w, BrowserTab t, string url)
        {
            var exe = Exe(ArtCoreApps.Player);
            if (exe.Length == 0) { Missing(w, ArtCoreApps.Player); return; }
            string target, title = t.DisplayTitle;
            if (MediaSites.IsMediaFile(url) || (Path.IsPathRooted(url) && File.Exists(url))) target = url;
            else
            {
                if (!await EnsureTools(w)) return;
                w.Toast(Loc.T("media.preparing"), "fa-circle-play", null, null, 90);
                var cookies = await CookieFile(w, url);
                var args = new List<string> { "-J", "--no-playlist", "--no-warnings", "-f", YtDlp.PlayFormat(App.Settings.PlayerQuality) };
                if (cookies.Length > 0) { args.Add("--cookies"); args.Add(cookies); }
                args.Add("--");
                args.Add(url);
                var r = await Run(args, null, CancellationToken.None);
                Delete(cookies);
                MediaInfo? info = null;
                try { if (r.Code == 0) info = YtDlp.ParseInfo(r.Out); } catch (Exception) { }
                if (info == null || info.Streams.Count == 0)
                {
                    w.Toast(Loc.T("media.failed", r.Error.Length > 0 ? r.Error : Loc.T("media.noStreams")), "fa-triangle-exclamation", null, null, 12);
                    return;
                }
                if (info.Title.Length > 0) title = info.Title;
                target = info.IsLive && info.Streams.Count == 1 ? info.Streams[0] : WriteEdl(info);
            }
            ArtCoreApps.Start(exe, target);
            PausePage(t);
            w.Toast(Loc.T("media.opened", title), "fa-circle-play");
            MaybeUpdate();
        }

        /// <summary>The film as an mpv EDL file named after its title (the player shows the name).</summary>
        public static string WriteEdl(MediaInfo info)
        {
            var dir = Path.Combine(Path.GetTempPath(), "ArtCoreBrowser", "Player");
            Directory.CreateDirectory(dir);
            foreach (var old in Directory.GetFiles(dir, "*.edl"))
                if ((DateTime.Now - File.GetLastWriteTime(old)).TotalDays > 2) Delete(old);
            var path = Path.Combine(dir, YtDlp.SafeName(info.Title) + ".edl");
            File.WriteAllText(path, YtDlp.Edl(info), new UTF8Encoding(false));
            return path;
        }

        // ------------------------------------------------------------------ downloads with yt-dlp (audio, video)

        static async Task<string> Download(MainWindow w, List<string> args, string url, string progressKey)
        {
            if (!await EnsureTools(w)) return "";
            var cts = new CancellationTokenSource();
            Action cancel = () => cts.Cancel();
            w.Toast(Loc.T(progressKey, "…"), "fa-download", Loc.T("btn.cancel"), cancel, 3600);
            var cookies = await CookieFile(w, url);
            if (cookies.Length > 0) { args.Add("--cookies"); args.Add(cookies); }
            args.Add("--");
            args.Add(url);
            string dest = "";
            var last = DateTime.MinValue;
            var r = await Run(args, line =>
            {
                var d = YtDlp.Destination(line);
                if (d.Length > 0) dest = d;
                var p = YtDlp.Progress(line);
                if (p < 0 || (DateTime.UtcNow - last).TotalMilliseconds < 700) return;
                last = DateTime.UtcNow;
                w.Dispatcher.BeginInvoke(new Action(() => { if (!cts.IsCancellationRequested) w.Toast(Loc.T(progressKey, p.ToString("0") + "%"), "fa-download", Loc.T("btn.cancel"), cancel, 3600); }));
            }, cts.Token);
            Delete(cookies);
            if (cts.IsCancellationRequested) { w.HideInfo(); return ""; }
            if (r.Code != 0 || dest.Length == 0 || !File.Exists(dest))
            {
                w.Toast(Loc.T("media.failed", r.Error.Length > 0 ? r.Error : Loc.T("media.noStreams")), "fa-triangle-exclamation", null, null, 12);
                return "";
            }
            MaybeUpdate();
            return dest;
        }

        public static async Task Audio(MainWindow w, BrowserTab t, string url)
        {
            var folder = MusicFolder();
            Directory.CreateDirectory(folder);
            var args = new List<string> { "--no-playlist", "--no-warnings", "--newline", "--no-mtime", "-f", YtDlp.AudioFormat,
                                          "-o", Path.Combine(folder, "%(title)s.%(ext)s") };
            var dest = await Download(w, args, url, "media.audioProgress");
            if (dest.Length == 0) return;
            var exe = Exe(ArtCoreApps.Music);
            if (exe.Length > 0)
            {
                try { ArtCoreApps.Start(exe, "--add", dest); } catch (Exception) { }
                w.Toast(Loc.T("media.audioDone", Path.GetFileName(dest)), "fa-music", Loc.T("media.show"), () => App.ShowInFolder(dest), 8);
            }
            else w.Toast(Loc.T("media.saved", Path.GetFileName(dest)), "fa-music", Loc.T("media.show"), () => App.ShowInFolder(dest), 8);
        }

        /// <summary>ArtCore Convert's ffmpeg (it brings its own): yt-dlp needs it to join separate video and audio.</summary>
        static string FfmpegDir(string convertExe)
        {
            if (convertExe.Length == 0) return "";
            var dir = Path.GetDirectoryName(convertExe) ?? "";
            foreach (var d in new[] { Path.Combine(dir, "ffmpeg"), dir })
                if (File.Exists(Path.Combine(d, "ffmpeg.exe"))) return d;
            return "";
        }

        static Task<string> VideoFile(MainWindow w, string url, string convertExe)
        {
            var ff = FfmpegDir(convertExe);
            var args = new List<string> { "--no-playlist", "--no-warnings", "--newline", "--no-mtime", "-f", YtDlp.ConvertFormat(ff.Length > 0),
                                          "-o", Path.Combine(Downloads.Folder(), "%(title)s.%(ext)s") };
            if (ff.Length > 0) { args.Add("--ffmpeg-location"); args.Add(ff); args.Add("--merge-output-format"); args.Add("mkv"); }
            return Download(w, args, url, "media.videoProgress");
        }

        public static async Task ToConvert(MainWindow w, BrowserTab t, string url)
        {
            var exe = Exe(ArtCoreApps.Convert);
            if (exe.Length == 0) { Missing(w, ArtCoreApps.Convert); return; }
            var dest = await VideoFile(w, url, exe);
            if (dest.Length == 0) return;
            try { ArtCoreApps.Start(exe, dest); } catch (Exception) { }
            w.Toast(Loc.T("media.toConvert", Path.GetFileName(dest)), "fa-film", Loc.T("media.show"), () => App.ShowInFolder(dest), 8);
        }

        public static async Task DownloadVideo(MainWindow w, BrowserTab t, string url)
        {
            var dest = await VideoFile(w, url, Exe(ArtCoreApps.Convert));
            if (dest.Length == 0) return;
            w.Toast(Loc.T("media.saved", Path.GetFileName(dest)), "fa-download", Loc.T("media.show"), () => App.ShowInFolder(dest), 8);
        }
    }
}
