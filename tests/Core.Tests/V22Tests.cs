using System;
using System.IO;
using System.Linq;
using ArtCore.Browser.Core;

namespace ArtCore.Browser.Tests
{
    static partial class Program
    {
        [Test]
        static void ImportProfiles()
        {
            var root = Path.Combine(Path.GetTempPath(), "acb-import-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            var local = Path.Combine(root, "Local");
            var roaming = Path.Combine(root, "Roaming");
            void Touch(params string[] parts)
            {
                var f = Path.Combine(parts);
                Directory.CreateDirectory(Path.GetDirectoryName(f)!);
                File.WriteAllText(f, "{}");
            }
            Touch(local, "Google", "Chrome", "User Data", "Default", "Bookmarks");
            Touch(local, "Google", "Chrome", "User Data", "Profile 2", "History");
            Touch(local, "Google", "Chrome", "User Data", "System Profile", "Bookmarks");          // not a user profile
            File.WriteAllText(Path.Combine(local, "Google", "Chrome", "User Data", "Local State"),
                "{\"profile\":{\"info_cache\":{\"Default\":{\"name\":\"Ruff\"},\"Profile 2\":{\"name\":\"Работа\"}}}}");
            Touch(local, "Microsoft", "Edge", "User Data", "Default", "Bookmarks");
            Touch(roaming, "Opera Software", "Opera Stable", "Default", "Bookmarks");
            Touch(roaming, "Mozilla", "Firefox", "Profiles", "ab12cd.default-release", "places.sqlite");
            Touch(roaming, "Mozilla", "Firefox", "Profiles", "zz99.empty", "prefs.js");
            var found = ImportSources.Find(local, roaming);
            try
            {
                A.Eq("Microsoft Edge|Google Chrome|Google Chrome|Opera|Firefox", string.Join("|", found.Select(p => p.Browser)));
                A.Eq("Google Chrome — Ruff", found[1].Title);
                A.Eq("Google Chrome — Работа", found[2].Title);
                A.True(found[2].HasHistory && !found[2].HasBookmarks);
                A.Eq("Microsoft Edge", found[0].Title, "single profile: no name");
                A.True(found[4].Firefox && found[4].Title == "Firefox");
                A.Eq("default-release", ImportSources.FirefoxProfileName("ab12cd.default-release"));
            }
            finally { try { Directory.Delete(root, true); } catch (Exception) { } }

            A.Eq(new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc), ImportSources.FirefoxTime(1796040000000000));
            A.Eq(new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc), ImportSources.ChromiumTime(13440513600000000));
        }

        [Test]
        static void FirefoxTree()
        {
            var rows = new[]
            {
                new FirefoxBookmark { Id = 1, Parent = 0, Type = 2, Guid = "root________" },
                new FirefoxBookmark { Id = 2, Parent = 1, Type = 2, Title = "menu", Guid = "menu________" },
                new FirefoxBookmark { Id = 3, Parent = 1, Type = 2, Title = "toolbar", Guid = "toolbar_____" },
                new FirefoxBookmark { Id = 5, Parent = 1, Type = 2, Title = "unfiled", Guid = "unfiled_____" },
                new FirefoxBookmark { Id = 10, Parent = 3, Position = 1, Type = 1, Title = "Wiki", Url = "https://www.wikipedia.org/" },
                new FirefoxBookmark { Id = 11, Parent = 3, Position = 0, Type = 1, Title = "GitHub", Url = "https://github.com/" },
                new FirefoxBookmark { Id = 12, Parent = 3, Position = 2, Type = 2, Title = "Музыка" },
                new FirefoxBookmark { Id = 13, Parent = 12, Type = 1, Title = "", Url = "https://soundcloud.com/" },
                new FirefoxBookmark { Id = 14, Parent = 2, Type = 1, Title = "Smart", Url = "place:sort=8" },
                new FirefoxBookmark { Id = 15, Parent = 5, Type = 1, Title = "Other", Url = "https://example.com/" },
            };
            var f = FirefoxBookmarks.Tree(rows, "Из Firefox", out int n);
            A.Eq(4, n);
            A.Eq("GitHub|Wiki|Музыка|unfiled", string.Join("|", f.Children!.Select(c => c.Title)));
            A.Eq("soundcloud.com", f.Children![2].Children![0].Title);
            var store = new BookmarkStore();
            A.Eq(4, store.AddImported(f));
            A.Eq(0, store.AddImported(FirefoxBookmarks.Tree(rows, "Из Firefox", out _)), "the same import again adds nothing");
        }

        [Test]
        static void PasswordCsvImport()
        {
            var chrome = "name,url,username,password,note\r\nexample.com,https://example.com/login,ruff,\"se,cr\"\"et\",\r\nempty,https://x.com/,u,,\r\n";
            var r = PasswordCsv.Parse(chrome);
            A.Eq(1, r.Count);
            A.Eq("https://example.com/login", r[0].url);
            A.Eq("ruff", r[0].user);
            A.Eq("se,cr\"et", r[0].pass);
            var firefox = "\"url\",\"username\",\"password\",\"httpRealm\"\n\"https://a.org\",\"me\",\"p\nw\",\"\"\n";
            var f = PasswordCsv.Parse(firefox);
            A.Eq(1, f.Count);
            A.Eq("p\nw", f[0].pass);
            var semi = "﻿url;username;password\nsite.bg;ivan;123\n";
            var s = PasswordCsv.Parse(semi);
            A.Eq("https://site.bg", s[0].url);
            A.Eq(0, PasswordCsv.Parse("a,b\n1,2\n").Count, "no address/password columns");
        }

        [Test]
        static void HistoryImportAndTabs()
        {
            var h = new HistoryStore();
            var now = DateTime.UtcNow;
            h.AddVisit("https://example.com/", "Example");
            int added = h.Import(new[]
            {
                ("https://example.com/", "", now.AddDays(-1), 4),
                ("https://new.org/", "New", now.AddHours(-2), 2),
                ("https://old.org/", "Old", now.AddDays(-400), 9),
                ("chrome://settings/", "x", now, 1),
            });
            A.Eq(1, added);
            A.Eq(5, h.Get("https://example.com/")!.Visits);
            A.Eq("New", h.Get("https://new.org/")!.Title);
            A.True(h.Get("https://old.org/") == null);

            A.Eq(TabTools.Key("https://Example.com/a/#top"), TabTools.Key("https://example.com/a"));
            A.False(TabTools.Key("https://example.com/a?x=1") == TabTools.Key("https://example.com/a?x=2"));

            var src = UrlInput.Canonical("view-source:https://example.com/?a=1&b=2");
            A.True(UrlInput.IsSource(src) && UrlInput.IsInternal(src));
            A.Eq("https://example.com/?a=1&b=2", UrlInput.SourcePage(src));
            A.Eq("https://example.com/", UrlInput.Canonical("https://example.com/"));

            var sets = new TabSetStore();
            var w = new SessionWindow();
            w.Tabs.Add(new SessionTab { Url = "https://example.com/", Group = "g1" });
            w.Groups.Add(new SessionGroup { Id = "g1", Title = "Work" });
            var set = sets.Add("Работа", w);
            A.Eq("Work", sets.Get(set.Id)!.Window.Groups[0].Title);
            sets.Remove(set.Id);
            A.Eq(0, sets.Data.Sets.Count);

            var st = new Settings { SleepExcept = { "youtube.com" } };
            A.True(st.NeverSleeps("music.youtube.com"));
            A.False(st.NeverSleeps("example.com"));
        }
    }
}
