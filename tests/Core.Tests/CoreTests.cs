using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ArtCore.Browser.Core;

namespace ArtCore.Browser.Tests
{
    static class UrlTests
    {
        static readonly SearchEngine G = SearchEngines.Find("google")!;

        [Test]
        static void Addresses()
        {
            A.Eq("https://example.com", UrlInput.Resolve("example.com", G));
            A.Eq("https://example.com/a?b=1#c", UrlInput.Resolve("  example.com/a?b=1#c ", G));
            A.Eq("http://localhost:3000/x", UrlInput.Resolve("localhost:3000/x", G));
            A.Eq("http://192.168.1.1", UrlInput.Resolve("192.168.1.1", G));
            A.Eq("http://[::1]:8080/", UrlInput.Resolve("[::1]:8080/", G));
            A.Eq("https://artcore-gangsta.eu/index.php", UrlInput.Resolve("artcore-gangsta.eu/index.php", G));
            A.Eq("https://пример.рф", UrlInput.Resolve("пример.рф", G));
            A.Eq("http://example.com", UrlInput.Resolve("http://example.com", G));
            A.Eq("magnet:?xt=urn:btih:abc", UrlInput.Resolve("magnet:?xt=urn:btih:abc", G));
            A.Eq("about:blank", UrlInput.Resolve("about:blank", G));
            A.Eq("file:///C:/Users/a/b.html", UrlInput.Resolve(@"C:\Users\a\b.html", G));
            A.Eq(AppInfo.NewTabUrl, UrlInput.Resolve("   ", G));
        }

        [Test]
        static void Searches()
        {
            A.Eq("https://www.google.com/search?q=hello%20world", UrlInput.Resolve("hello world", G));
            A.Eq("https://www.google.com/search?q=readme.txt", UrlInput.Resolve("readme.txt", G));
            A.Eq("https://www.google.com/search?q=1.5", UrlInput.Resolve("1.5", G));
            A.Eq("https://www.google.com/search?q=example.com", UrlInput.Resolve("?example.com", G));
            A.True(UrlInput.Resolve("javascript:alert(1)", G).StartsWith("https://www.google.com/search?q=javascript%3Aalert"));
            A.Eq("https://www.google.com/search?q=what%20is%20example.com", UrlInput.Resolve("what is example.com", G));
            A.Eq("https://www.google.com/search?q=%D0%BA%D0%BE%D1%82", UrlInput.Resolve("кот", G));
            A.Eq("https://yandex.ru/search/?text=a%2Bb", UrlInput.Resolve("a+b", SearchEngines.Find("yandex")!));
        }

        [Test]
        static void Hosts()
        {
            A.Eq("example.com", UrlInput.HostOf("https://www.Example.com/x"));
            A.Eq("", UrlInput.HostOf("about:blank"));
            A.Eq("", UrlInput.Display(AppInfo.NewTabUrl));
            A.True(UrlInput.IsNewTab("artcore://newtab"));
            A.True(UrlInput.IsSettings("artcore://settings/adblock"));
            A.False(UrlInput.IsSettings(AppInfo.NewTabUrl));
            A.True(UrlInput.IsInternal(AppInfo.SettingsUrl));
            A.Eq("bbc.co.uk", DomainUtil.Registrable("news.bbc.co.uk"));
            A.Eq("google.com", DomainUtil.Registrable("www.google.com"));
            A.Eq("user.github.io", DomainUtil.Registrable("a.user.github.io"));
            A.True(DomainUtil.IsThirdParty("ads.doubleclick.net", "news.com"));
            A.False(DomainUtil.IsThirdParty("static.news.com", "www.news.com"));
            A.True(DomainUtil.IsSubdomainOf("a.b.com", "b.com"));
            A.False(DomainUtil.IsSubdomainOf("ab.com", "b.com"));
        }

        [Test]
        static void Suggestions()
        {
            var r = SearchEngines.ParseSuggestions("[\"кот\",[\"кот в сапогах\",\"котики\",\"кот\"],[],{}]");
            A.Eq(3, r.Count);
            A.Eq("котики", r[1]);
            A.Eq(0, SearchEngines.ParseSuggestions("garbage").Count);
            A.True(SearchEngines.IsValidTemplate("https://search.example/?q=%s"));
            A.False(SearchEngines.IsValidTemplate("https://search.example/"));
            A.Eq("https://search.example/?q=a%20b", SearchEngines.Custom("https://search.example/?q=%s").UrlFor("a b"));
        }
    }

    static class StoreTests
    {
        [Test]
        static void SettingsRoundTrip()
        {
            var s = new Settings { Theme = "dark", Language = "en", SearchEngine = "nope", VerticalTabsWidth = 5 };
            s.Normalize();
            A.Eq("google", s.SearchEngine);
            A.Eq(260.0, s.VerticalTabsWidth);
            s.SetAdBlockAllowed("www.Example.com", true);
            A.True(s.IsAdBlockAllowed("sub.example.com"));
            s.Save();
            var t = Settings.Load();
            A.Eq("dark", t.Theme);
            A.Eq("en", t.Language);
            A.True(t.IsAdBlockAllowed("example.com"));
            t.SetAdBlockAllowed("example.com", false);
            A.False(t.IsAdBlockAllowed("example.com"));
            File.WriteAllText(Settings.FilePath, "{ broken");
            A.Eq("system", Settings.Load().Theme);
        }

        [Test]
        static void Bookmarks()
        {
            var path = AppPaths.DataFile("fav-test.json");
            var b = new BookmarkStore(path);
            var a = b.Add("A", "https://a.com/");
            var f = b.AddFolder("Folder");
            var c = b.Add("", "https://c.com/x", f);
            A.Eq("c.com", c.Title);
            A.True(b.IsBookmarked("https://a.com/"));
            b.Move(a, f, 0);
            A.Eq(a, f.Children![0]);
            b.Move(f, f);   // into itself: ignored
            var re = new BookmarkStore(path);
            A.Eq(2, re.AllLinks().Count());
            re.RemoveUrl("https://a.com/");
            A.False(re.IsBookmarked("https://a.com/"));

            var html = b.ExportHtml();
            var imp = new BookmarkStore();
            A.Eq(2, imp.ImportHtml(html, "Imported"));
            var folder = imp.Bar.Children!.Last();
            A.Eq("Imported", folder.Title);
            A.True(imp.AllLinks().Any(n => n.Url == "https://c.com/x"));
            A.True(imp.AllFolders().Any(n => n.Title == "Folder"));

            var json = "{\"roots\":{\"bookmark_bar\":{\"children\":[{\"type\":\"url\",\"name\":\"YT\",\"url\":\"https://youtube.com/\"},"
                       + "{\"type\":\"folder\",\"name\":\"Dev\",\"children\":[{\"type\":\"url\",\"name\":\"GH\",\"url\":\"https://github.com/\"}]}]},"
                       + "\"other\":{\"name\":\"Other\",\"children\":[{\"type\":\"url\",\"name\":\"W\",\"url\":\"https://wikipedia.org/\"}]}}}";
            var ch = new BookmarkStore();
            A.Eq(3, ch.ImportChromium(json, "Edge"));
            var e = ch.Bar.Children!.Last();
            A.Eq("YT", e.Children![0].Title);
            A.Eq("Dev", e.Children[1].Title);
            A.Eq("Other", e.Children[2].Title);
        }

        [Test]
        static void History()
        {
            var now = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
            var h = new HistoryStore(AppPaths.DataFile("hist-test.json")) { Now = () => now };
            h.AddVisit("https://www.youtube.com/watch?v=1", "Video");
            h.AddVisit("https://www.youtube.com/", "YouTube");
            h.AddVisit("https://www.youtube.com/", "YouTube");
            h.AddVisit("https://github.com/Ruf790", "Ruf790");
            h.AddVisit(AppInfo.NewTabUrl, "new tab");
            h.AddVisit("about:blank", "");
            A.Eq(3, h.Count);
            var s = h.Suggest("you");
            A.Eq("https://www.youtube.com/", s[0].Url);
            A.Eq("https://github.com/Ruf790", h.Suggest("ruf")[0].Url);
            var top = h.TopSites(8);
            A.Eq("https://www.youtube.com/", top[0].Url);
            A.Eq("Youtube", top[0].Title);
            A.Eq(2, top.Count);
            A.Eq(1, h.TopSites(8, new[] { "youtube.com" }).Count);
            A.Eq(1, h.Search("video").Count);
            h.AddVisit("https://en.wikipedia.org/wiki/Web_browser", "Web browser");
            h.AddVisit("https://www.wikipedia.org/", "Wikipedia");
            A.Eq(1, h.TopSites(8).Count(t => t.Url.Contains("wikipedia")), "one tile per site");
            h.Save();
            now = now.AddDays(100);
            var old = new HistoryStore(AppPaths.DataFile("hist-test.json")) { Now = () => now };
            A.Eq(5, old.Count);   // loaded before the clock was set: pruned at the next big insert or explicit clear
            h.Clear();
            A.Eq(0, h.Count);
        }

        [Test]
        static void DownloadsFiles()
        {
            var taken = new HashSet<string> { Path.Combine("d", "a.zip"), Path.Combine("d", "a (1).zip"), Path.Combine("d", "x.tar.gz") };
            A.Eq(Path.Combine("d", "a (2).zip"), DownloadFiles.UniquePath("d", "a.zip", taken.Contains));
            A.Eq(Path.Combine("d", "x (1).tar.gz"), DownloadFiles.UniquePath("d", "x.tar.gz", taken.Contains));
            A.Eq("a_b_c.txt", DownloadFiles.SafeName("a/b:c.txt"));
            A.Eq("_con.txt", DownloadFiles.SafeName("con.txt"));
            A.Eq("download", DownloadFiles.SafeName("..."));
            A.True(DownloadFiles.IsTorrent("https://t.eu/download.php?id=1", "application/x-bittorrent"));
            A.True(DownloadFiles.IsTorrent("https://t.eu/file.torrent?passkey=x"));
            A.False(DownloadFiles.IsTorrent("https://t.eu/file.torrentx"));
            A.True(DownloadFiles.IsMagnet("MAGNET:?xt=1"));
            A.Eq("512 Б", Format.Size(512));
            A.Eq("1,5 МБ", Format.Size(1572864));
            Loc.SetLanguage("en");
            A.Eq("1.5 MB", Format.Size(1572864));
            A.Eq("Yesterday", Format.Day(new DateTime(2026, 11, 29), new DateTime(2026, 11, 30, 10, 0, 0)));
            var d = new DownloadEntry { Total = 100, Received = 50, State = DownloadState.InProgress };
            A.Eq(0.5, d.Progress);
            A.Eq("50 B of 100 B", d.StatusText);
        }

        [Test]
        static void Passwords()
        {
            Func<byte[], byte[]> prot = b => b.Select(x => (byte)(x ^ 0x5a)).ToArray();
            var path = AppPaths.DataFile("pw-test.json");
            var p = new PasswordStore(path, prot, prot);
            A.True(p.NeedsSaving("https://site.com/login?x=1", "ruff", "pass1"));
            var l = p.Save("https://site.com/login", "ruff", "pass1");
            A.Eq("https://site.com", l.Origin);
            A.False(p.NeedsSaving("https://site.com/other", "ruff", "pass1"));
            A.True(p.NeedsSaving("https://site.com/other", "ruff", "pass2"));
            A.False(File.ReadAllText(path).Contains("pass1"), "stored encrypted");
            var re = new PasswordStore(path, prot, prot);
            A.Eq("pass1", re.Reveal(re.For("https://site.com/x")[0]));
            A.Eq(0, re.For("https://other.com/").Count);
            re.SetNever("https://bad.com/login");
            A.False(re.NeedsSaving("https://bad.com/", "a", "b"));
            A.Eq("", PasswordStore.OriginOf("file:///C:/x.html"));
        }

        [Test]
        static void Updates()
        {
            A.True(Updater.IsNewer("v1.0.1", "1.0.0"));
            A.True(Updater.IsNewer("1.10.0", "1.9.9"));
            A.False(Updater.IsNewer("1.0", "1.0.0"));
            A.False(Updater.IsNewer("0.9.9", "1.0.0"));
            var json = "{\"tag_name\":\"v9.1.0\",\"body\":\"notes\",\"html_url\":\"https://x/rel\",\"assets\":["
                       + "{\"name\":\"ArtCoreBrowser-portable.zip\",\"browser_download_url\":\"https://x/p.zip\",\"size\":5},"
                       + "{\"name\":\"ArtCoreBrowser-Setup-9.1.0.exe\",\"browser_download_url\":\"https://x/s.exe\",\"size\":42}]}";
            var u = Updater.FromReleaseJson(json, "1.0.0")!;
            A.Eq("9.1.0", u.Version);
            A.Eq("https://x/s.exe", u.Url);
            A.Eq(42L, u.Size);
            A.Eq(null, Updater.FromReleaseJson(json, "9.1.0"));
            A.Eq(null, Updater.FromReleaseJson(json.Replace("{\"tag", "{\"prerelease\":true,\"tag"), "1.0.0"));
        }

        [Test]
        static void Apps()
        {
            A.Eq(@"C:\P\ArtCore Client\ArtCoreClient.exe", ArtCoreApps.ExeFromCommand("\"C:\\P\\ArtCore Client\\ArtCoreClient.exe\" \"%1\""));
            A.Eq(@"C:\P\x.exe", ArtCoreApps.ExeFromCommand(@"C:\P\x.exe %1"));
            var fake = AppPaths.DataFile("ArtCoreClient.exe");
            File.WriteAllText(fake, "");
            Environment.SetEnvironmentVariable("ARTCORE_CLIENT", fake);
            A.Eq(fake, ArtCoreApps.FindClient());
            Environment.SetEnvironmentVariable("ARTCORE_CLIENT", "");
            A.Eq("", ArtCoreApps.FindClient());
            Environment.SetEnvironmentVariable("ARTCORE_CLIENT", null);
        }

        [Test]
        static void Version()
        {
            var root = Program.Root();
            var iss = File.ReadAllText(Path.Combine(root, "setup.iss"));
            A.Eq(AppInfo.Version, Regex.Match(iss, "#define AppVersion\\s+\"([^\"]+)\"").Groups[1].Value, "setup.iss");
            var props = File.ReadAllText(Path.Combine(root, "src", "Browser", "ArtCoreBrowser.csproj"));
            A.Eq(AppInfo.Version, Regex.Match(props, "<Version>([^<]+)</Version>").Groups[1].Value, "csproj");
        }

        [Test]
        static void Strings()
        {
            foreach (var kv in Loc.All())
            {
                A.True(kv.Value[0].Length > 0 && kv.Value[1].Length > 0, kv.Key);
                A.Eq(Regex.Matches(kv.Value[0], @"\{\d\}").Count, Regex.Matches(kv.Value[1], @"\{\d\}").Count, "placeholders " + kv.Key);
            }
            // every key used in the program exists
            var root = Program.Root();
            var missing = new List<string>();
            foreach (var f in Directory.GetFiles(Path.Combine(root, "src"), "*.*", SearchOption.AllDirectories))
            {
                if (!(f.EndsWith(".cs") || f.EndsWith(".xaml"))) continue;
                var text = File.ReadAllText(f);
                foreach (Match m in Regex.Matches(text, @"(?:Loc\.T|\bT)\(""([a-zA-Z0-9_.]+)""|\{l:T ([a-zA-Z0-9_.]+)\}"))
                {
                    var key = m.Groups[1].Success && m.Groups[1].Value.Length > 0 ? m.Groups[1].Value : m.Groups[2].Value;
                    if (key != "key" && !Known(key)) missing.Add(Path.GetFileName(f) + ": " + key);
                }
            }
            // and in the HTML interface: data-t / data-tp / data-tt attributes, t('key') calls
            foreach (var f in Directory.GetFiles(Path.Combine(root, "ui"), "*.*"))
            {
                if (!(f.EndsWith(".html") || f.EndsWith(".js")) || f.EndsWith("mockup.html")) continue;
                var text = File.ReadAllText(f);
                foreach (Match m in Regex.Matches(text, @"data-t[pt]?=""([a-zA-Z0-9_.]+)""|\bt\('([a-zA-Z0-9_.]+)'"))
                {
                    var key = m.Groups[1].Success && m.Groups[1].Value.Length > 0 ? m.Groups[1].Value : m.Groups[2].Value;
                    if (key != "key" && !Known(key)) missing.Add(Path.GetFileName(f) + ": " + key);
                }
            }
            A.Eq("", string.Join(", ", missing.Distinct()), "missing strings");
            // keys made in code from a prefix: every value has its text
            foreach (var l in PageTranslate.Languages) A.True(Loc.Has("lang." + l.Replace("-", "")), "lang." + l);
            foreach (var c in GroupColors.Names) A.True(Loc.Has("grp.color." + c), "grp.color." + c);
        }

        /// <summary>A key, or a prefix ("lang.") that keys are made from in code.</summary>
        static bool Known(string key) =>
            Loc.Has(key) || (key.EndsWith(".") && Loc.All().Any(kv => kv.Key.StartsWith(key, StringComparison.Ordinal)));
    }
}
