using System;
using System.Linq;
using ArtCore.Browser.Core;

namespace ArtCore.Browser.Tests
{
    static class AdBlockTests
    {
        static FilterEngine E(params string[] lines) => FilterEngine.Build(new[] { string.Join("\n", lines) });

        static bool B(FilterEngine e, string url, string page = "https://site.com/", ResType t = ResType.Script) =>
            e.Check(url, page, t).Blocked;

        [Test]
        static void HostRules()
        {
            var e = E("||ads.example.com^", "||tracker.net^", "! comment", "[Adblock Plus 2.0]");
            A.True(B(e, "https://ads.example.com/x.js"));
            A.True(B(e, "https://a.b.tracker.net:8080/p"));
            A.False(B(e, "https://example.com/ads.js"));
            A.False(B(e, "https://notracker.net/"));
            A.False(B(e, "https://tracker.network/"));
            A.Eq(2, e.NetworkRules);
        }

        [Test]
        static void Patterns()
        {
            var e = E("/banner/*/img^", "|https://start.com/ad", ".swf|", "||cdn.com/ads/*.gif", "&ad_box_");
            A.True(B(e, "https://x.com/banner/123/img?x=1", t: ResType.Image));
            A.True(B(e, "https://x.com/banner/1/2/img", t: ResType.Image));
            A.False(B(e, "https://x.com/banner/123/imgs", t: ResType.Image));
            A.True(B(e, "https://start.com/ad/1"));
            A.False(B(e, "https://x.com/?u=https://start.com/ad"));
            A.True(B(e, "https://x.com/movie.swf"));
            A.False(B(e, "https://x.com/movie.swf?x"));
            A.True(B(e, "https://cdn.com/ads/a/b.gif"));
            A.False(B(e, "https://cdn.com/img/b.gif"));
            A.True(B(e, "https://x.com/p?a=1&ad_box_=2"));
        }

        [Test]
        static void Options()
        {
            var e = E("||cdn.com^$third-party", "/pixel.$image", "||w.com/a.js$script,domain=news.com|~sub.news.com",
                      "||x.com/f$~script", "||r.com$redirect=noopjs", "||p.com^$popup");
            A.True(B(e, "https://cdn.com/a.js", "https://news.com/"));
            A.False(B(e, "https://cdn.com/a.js", "https://www.cdn.com/"));
            A.True(B(e, "https://a.com/pixel.gif", t: ResType.Image));
            A.False(B(e, "https://a.com/pixel.gif", t: ResType.Script));
            A.True(B(e, "https://w.com/a.js", "https://www.news.com/"));
            A.False(B(e, "https://w.com/a.js", "https://sub.news.com/"));
            A.False(B(e, "https://w.com/a.js", "https://other.com/"));
            A.True(B(e, "https://x.com/f", t: ResType.Image));
            A.False(B(e, "https://x.com/f", t: ResType.Script));
            A.False(B(e, "https://r.com/x.js"));     // redirect rules are skipped
            A.False(B(e, "https://p.com/"));         // popup rules too
        }

        [Test]
        static void Exceptions()
        {
            var e = E("||ads.com^", "@@||ads.com/ok/", "||bad.com^$important", "@@||bad.com^", "/ad.js",
                      "@@||good.com^$document", "@@||ads2.com^", "||ads2.com/x");
            A.True(B(e, "https://ads.com/a"));
            A.False(B(e, "https://ads.com/ok/a"));
            A.True(B(e, "https://bad.com/a"));
            A.False(B(e, "https://ads.com/a", "https://good.com/page"));
            A.True(e.IsPageAllowed("https://www.good.com/"));
            A.False(B(e, "https://ads2.com/x"));
        }

        [Test]
        static void RegexAndHosts()
        {
            var e = E(@"/^https?:\/\/[a-z]+\.ads\d+\.com\//", "0.0.0.0 tracking.org", "127.0.0.1 localhost");
            A.True(B(e, "https://foo.ads42.com/x"));
            A.False(B(e, "https://foo.ads.com/x"));
            A.True(B(e, "https://tracking.org/t"));
        }

        [Test]
        static void Cosmetic()
        {
            var e = E("##.ad-banner", "###sidebar-ad", "news.com##.promo", "~news.com##.wide", "news.com#@#.ad-banner",
                      "shop.com,blog.com##div.sponsored", "site.com#?#div:has-text(Ad)", "site.com##+js(nobab)",
                      "site.com#$#body{x:y}", "##^script:has-text(ad)", "@@||nohide.com^$generichide", "#@#.ad-banner2", "##.ad-banner2");
            var gen = e.GenericSelectors();
            A.True(gen.Contains(".ad-banner"));
            A.True(gen.Contains("#sidebar-ad"));
            A.True(gen.Contains(".wide"));
            A.False(gen.Contains(".ad-banner2"), "globally unhidden");
            A.Eq(".promo", string.Join(",", e.SpecificSelectors("https://www.news.com/")));
            A.Eq("div.sponsored", string.Join(",", e.SpecificSelectors("https://blog.com/")));
            var exc = e.GenericExceptions();
            A.True(exc["news.com"].Contains(".ad-banner"));
            A.True(exc["news.com"].Contains(".wide"));
            A.True(e.NoGenericHideHosts().Contains("nohide.com"));
            A.True(e.Skipped >= 4, "unsupported lines skipped: " + e.Skipped);
            var js = e.DocumentStartScript(new[] { "Allowed.com" });
            A.True(js.Contains("allowed.com"));
            A.True(js.Contains("#sidebar-ad"));
            A.Eq(".a{display:none!important}\n.b{display:none!important}\n", FilterEngine.Css(new[] { ".a", ".b" }));
        }

        [Test]
        static void BuiltIn()
        {
            var e = FilterEngine.Build(new[] { BuiltInFilters.Text });
            A.True(B(e, "https://pagead2.googlesyndication.com/pagead/js/adsbygoogle.js"));
            A.True(B(e, "https://www.youtube.com/pagead/adview?x", "https://www.youtube.com/", ResType.XmlHttpRequest));
            A.False(B(e, "https://www.youtube.com/watch?v=1", "https://www.youtube.com/", ResType.XmlHttpRequest));
            A.True(e.GenericSelectors().Contains(".adsbygoogle"));
        }

        [Test]
        static void Speed()
        {
            // 20 000 rules, 2 000 requests: has to stay well under a second
            var lines = Enumerable.Range(0, 10000).Select(i => "||ads" + i + ".net^")
                .Concat(Enumerable.Range(0, 10000).Select(i => "/banner" + i + "/*.gif$image"));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var e = FilterEngine.Build(new[] { string.Join("\n", lines) });
            var build = sw.ElapsedMilliseconds;
            sw.Restart();
            int blocked = 0;
            for (int i = 0; i < 2000; i++)
                if (B(e, "https://cdn" + i + ".com/banner" + i + "/x/y.gif?q=" + i, t: ResType.Image)) blocked++;
            A.Eq(2000, blocked);
            A.True(sw.ElapsedMilliseconds < 1000, "match " + sw.ElapsedMilliseconds + " ms");
            A.True(build < 5000, "build " + build + " ms");
        }
    }
}
