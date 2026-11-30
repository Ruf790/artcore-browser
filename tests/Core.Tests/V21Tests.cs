using System;
using System.Linq;
using System.Text;
using ArtCore.Browser.Core;

namespace ArtCore.Browser.Tests
{
    static partial class Program
    {
        [Test]
        static void VideoPages()
        {
            A.True(MediaSites.IsVideoPage("https://www.youtube.com/watch?v=dQw4w9WgXcQ"));
            A.True(MediaSites.IsVideoPage("https://youtu.be/dQw4w9WgXcQ"));
            A.True(MediaSites.IsVideoPage("https://www.youtube.com/shorts/abc"));
            A.True(MediaSites.IsVideoPage("https://rutube.ru/video/123abc/"));
            A.True(MediaSites.IsVideoPage("https://vk.com/video-12345_67890"));
            A.False(MediaSites.IsVideoPage("https://www.youtube.com/"));
            A.False(MediaSites.IsVideoPage("https://example.com/watch?v=1"));
            A.True(MediaSites.IsMediaFile("https://cdn.example.com/film.mp4?token=1"));
            A.False(MediaSites.IsMediaFile("https://example.com/page.html"));
            A.False(MediaSites.IsMediaFile("blob:https://youtube.com/123"));
        }

        [Test]
        static void YtDlpInfo()
        {
            var json = "{\"title\":\"Song / Live: \\\"best\\\"\",\"duration\":212.5,\"requested_formats\":[" +
                       "{\"url\":\"https://v.example/video?a=1&b=2\",\"height\":1080},{\"url\":\"https://v.example/аудио\"}]}";
            var i = YtDlp.ParseInfo(json);
            A.Eq("Song / Live: \"best\"", i.Title);
            A.Eq(2, i.Streams.Count);
            A.Eq(1080, i.Height);
            var edl = YtDlp.Edl(i);
            A.True(edl.StartsWith("# mpv EDL v0\n"), edl);
            A.True(edl.Contains("%31%https://v.example/video?a=1&b=2\n"), edl);
            A.True(edl.Contains("!new_stream\n"), edl);
            A.True(edl.Contains("%" + Encoding.UTF8.GetByteCount("https://v.example/аудио") + "%https://v.example/аудио"), edl);
            A.Eq("Song Live best", YtDlp.SafeName(i.Title).Replace("  ", " "));
            var single = YtDlp.ParseInfo("{\"title\":\"x\",\"url\":\"https://a/b.m3u8\",\"is_live\":true}");
            A.Eq(1, single.Streams.Count);
            A.True(single.IsLive);
            var pl = YtDlp.ParseInfo("{\"_type\":\"playlist\",\"entries\":[{\"title\":\"first\",\"url\":\"https://a/1.mp4\"}]}");
            A.Eq("first", pl.Title);
            A.Eq("bv*[height<=1080]+ba/b[height<=1080]/bv*+ba/b", YtDlp.PlayFormat(1080));
            A.Eq(42.3, YtDlp.Progress("[download]  42.3% of   10.00MiB at  1.00MiB/s ETA 00:05"));
            A.Eq(-1.0, YtDlp.Progress("[youtube] abc: Downloading webpage"));
            A.Eq(@"C:\Music\Song.m4a", YtDlp.Destination(@"[download] Destination: C:\Music\Song.m4a"));
            A.Eq(@"C:\Dl\Film.mkv", YtDlp.Destination(@"[Merger] Merging formats into ""C:\Dl\Film.mkv"""));
            var cookies = YtDlp.NetscapeCookies(new[] { (".youtube.com", "/", true, (DateTime?)new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc), "SID", "abc") });
            A.True(cookies.Contains(".youtube.com\tTRUE\t/\tTRUE\t1893456000\tSID\tabc"), cookies);
        }

        [Test]
        static void Translation()
        {
            var u = PageTranslate.Translated("https://en.wikipedia.org/wiki/Web-browser?x=1#h", "ru");
            A.Eq("https://en-wikipedia-org.translate.goog/wiki/Web-browser?x=1&_x_tr_sl=auto&_x_tr_tl=ru&_x_tr_hl=ru&_x_tr_pto=wapp#h", u);
            A.True(PageTranslate.IsTranslated(u));
            A.Eq("https://en.wikipedia.org/wiki/Web-browser?x=1#h", PageTranslate.Original(u));
            var dashed = PageTranslate.Translated("https://my-site.example.com/", "en");
            A.True(dashed.StartsWith("https://my--site-example-com.translate.goog/"), dashed);
            A.Eq("https://my-site.example.com/", PageTranslate.Original(dashed));
            A.Eq("", PageTranslate.Translated("artcore://newtab/", "ru"));
            A.True(PageTranslate.Differs("en-US", "ru"));
            A.False(PageTranslate.Differs("ru", "ru"));
            A.False(PageTranslate.Differs("", "ru"));
            A.False(PageTranslate.Differs("zh-CN", "zh-CN"));
            A.True(PageTranslate.ShouldOffer("", "lat", "ru"));
            A.False(PageTranslate.ShouldOffer("", "lat", "en"));
            A.True(PageTranslate.ShouldOffer("", "cyr", "en"));
            A.False(PageTranslate.ShouldOffer("", "cyr", "bg"));
            A.True(PageTranslate.ShouldOffer("de", "lat", "en"));
            A.False(PageTranslate.ShouldOffer("en-GB", "lat", "en"));
            var r = UrlInput.ReaderOf("https://example.com/a?b=1&c=2");
            A.True(UrlInput.IsReader(r));
            A.True(UrlInput.IsInternal(r));
            A.Eq("https://example.com/a?b=1&c=2", UrlInput.ReaderSource(r));
            A.Eq("", UrlInput.ReaderSource("https://example.com/"));
        }

        [Test]
        static void GroupColorsPick()
        {
            A.Eq("blue", GroupColors.Next(new string[0]));
            A.Eq("red", GroupColors.Next(new[] { "blue" }));
            A.Eq("#d93025", GroupColors.Hex("red"));
            A.Eq("#1a73e8", GroupColors.Hex("nonsense"));
        }

        static PasswordStore Pw() => new PasswordStore(null, b => b.Reverse().ToArray(), b => b.Reverse().ToArray());

        [Test]
        static void SyncEncryption()
        {
            var data = Encoding.UTF8.GetBytes("избранное и пароли");
            var enc = SyncCrypto.Encrypt("пароль фраза", data);
            A.False(Encoding.UTF8.GetString(enc).Contains("пароли"));
            A.Eq("избранное и пароли", Encoding.UTF8.GetString(SyncCrypto.Decrypt("пароль фраза", enc)));
            bool wrong = false;
            try { SyncCrypto.Decrypt("другая", enc); } catch (SyncCrypto.WrongPassphraseException) { wrong = true; }
            A.True(wrong, "wrong passphrase detected");
            enc[enc.Length - 40] ^= 1;
            bool damaged = false;
            try { SyncCrypto.Decrypt("пароль фраза", enc); } catch (SyncCrypto.WrongPassphraseException) { damaged = true; }
            A.True(damaged, "damaged file detected");
        }

        [Test]
        static void SyncMerge()
        {
            // PC A: a folder with a link, a login
            var favA = new BookmarkStore();
            var pwA = Pw();
            var folder = favA.AddFolder("Работа");
            favA.Add("ArtCore", "https://github.com/Ruf790", folder);
            favA.Add("Wiki", "https://www.wikipedia.org/");
            pwA.Save("https://example.com/login", "ruff", "secret");

            // PC B: has Wiki already (another id), nothing else
            var favB = new BookmarkStore();
            var pwB = Pw();
            favB.Add("Wikipedia", "https://www.wikipedia.org/");

            var snapA = SyncEngine.Read(SyncEngine.Write(SyncEngine.Snapshot("A", favA, pwA), "k"), "k");
            var r = SyncEngine.Merge(snapA, favB, pwB);
            A.Eq(2, r.FavoritesAdded, "folder + link (Wiki is not duplicated)");
            A.Eq(1, r.LoginsAdded);
            A.Eq(1, favB.AllLinks().Count(l => l.Url == "https://www.wikipedia.org/"));
            var bFolder = favB.AllFolders().First(f => f.Title == "Работа");
            A.Eq("https://github.com/Ruf790", bFolder.Children![0].Url);
            A.Eq("secret", pwB.Reveal(pwB.For("https://example.com/")[0]));

            // merging the same again changes nothing
            A.False(SyncEngine.Merge(snapA, favB, pwB).Any, "second merge is a no-op");

            // B renames the link and removes the login; A takes it
            System.Threading.Thread.Sleep(20);
            var link = favB.AllLinks().First(l => l.Url == "https://github.com/Ruf790");
            favB.Rename(link, "ArtCore на GitHub");
            pwB.Remove(pwB.Data.Logins[0].Id);
            var snapB = SyncEngine.Snapshot("B", favB, pwB);
            var r2 = SyncEngine.Merge(snapB, favA, pwA);
            A.Eq(1, r2.FavoritesChanged);
            A.Eq(1, r2.LoginsRemoved);
            A.Eq("ArtCore на GitHub", favA.AllLinks().First(l => l.Url == "https://github.com/Ruf790").Title);
            A.Eq(0, pwA.Data.Logins.Count);
            A.Eq(1, favA.AllLinks().Count(l => l.Url == "https://www.wikipedia.org/"), "B's own Wiki not added next to A's");

            // A removes the folder; B removes it too, and it doesn't come back from an old snapshot
            System.Threading.Thread.Sleep(20);
            favA.Remove(favA.AllFolders().First(f => f.Title == "Работа"));
            var r3 = SyncEngine.Merge(SyncEngine.Snapshot("A", favA, pwA), favB, pwB);
            A.True(r3.FavoritesRemoved >= 1, "folder removed on B");
            A.False(favB.AllFolders().Any(f => f.Title == "Работа"));
            SyncEngine.Merge(snapA, favB, pwB);
            A.False(favB.AllFolders().Any(f => f.Title == "Работа"), "old snapshot doesn't resurrect it");

            // a PC that doesn't sync passwords
            var noPw = SyncEngine.Snapshot("C", favA, null);
            A.True(noPw.Logins == null);
            A.False(SyncEngine.Merge(noPw, favB, pwB).LoginsRemoved > 0);
        }
    }
}
