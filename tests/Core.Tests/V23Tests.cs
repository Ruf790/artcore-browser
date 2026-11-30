using System;
using System.Collections.Generic;
using System.Linq;
using ArtCore.Browser.Core;

namespace ArtCore.Browser.Tests
{
    static partial class Program
    {
        [Test]
        static void SiteSettings()
        {
            var s = new SiteStore();
            s.Set("www.Example.com", "Camera", "allow");
            A.Eq("allow", s.Get("example.com", "Camera"));
            A.Eq("allow", s.Get("video.example.com", "Camera"), "subdomains follow the site");
            A.Eq("", s.Get("example.com", "Microphone"));
            s.SetZoom("example.com", 125);
            A.Eq(125, s.Zoom("example.com"));
            s.Set("example.com", "Camera", "");
            s.SetZoom("example.com", 100);
            A.Eq(0, s.Data.Sites.Count, "empty settings go away");
            s.Set("a.org", "Popups", "nonsense");
            A.Eq(0, s.Data.Sites.Count);
        }

        [Test]
        static void PasswordGeneratorAndHealth()
        {
            var seen = new HashSet<string>();
            for (int i = 0; i < 50; i++)
            {
                var p = PasswordTools.Generate(16);
                A.Eq(16, p.Length);
                A.True(p.Any(char.IsLower) && p.Any(char.IsUpper) && p.Any(char.IsDigit) && p.Any(c => !char.IsLetterOrDigit(c)), p);
                A.False(p.IndexOfAny("lIO01".ToCharArray()) >= 0, p);
                A.True(PasswordTools.Strength(p) >= 3, p);
                seen.Add(p);
            }
            A.Eq(50, seen.Count);
            A.True(PasswordTools.IsWeak("qwerty123"));
            A.True(PasswordTools.IsWeak("aaaaaaaaaaaa"));
            A.True(PasswordTools.IsWeak("short"));
            A.False(PasswordTools.IsWeak("Tr0ub4dor&3-horse"));
            var (weak, reused) = PasswordTools.Health(new[]
            {
                ("1", "https://a.com", "Same-Pass-2026!"), ("2", "https://b.com", "Same-Pass-2026!"), ("3", "https://c.com", "123456"),
                ("4", "https://a.com", "Other-Strong-99?"),
            });
            A.Eq("3", string.Join(",", weak));
            A.Eq("1,2", string.Join(",", reused.OrderBy(x => x)));
        }

        [Test]
        static void KeywordsHotkeysGestures()
        {
            var kw = SearchKeywords.Defaults("ru");
            var r = SearchKeywords.Expand("w Пушкин", kw);
            A.True(r != null && r.Value.url == "https://ru.wikipedia.org/w/index.php?search=%D0%9F%D1%83%D1%88%D0%BA%D0%B8%D0%BD", r?.url ?? "");
            A.True(SearchKeywords.Expand("w", kw) == null);
            A.True(SearchKeywords.Expand("what is it", kw) == null);
            A.True(SearchKeywords.Expand("Y cats", kw)?.kw.Name == "YouTube");

            A.Eq("Ctrl+Shift+K", Hotkeys.Normalize("shift+control+k"));
            A.Eq("Ctrl+Plus", Hotkeys.Normalize("Ctrl++"));
            var custom = new Dictionary<string, string> { ["palette"] = "Ctrl+Shift+P" };
            A.Eq("palette", Hotkeys.CommandOf("Ctrl+Shift+P", custom));
            A.Eq("", Hotkeys.CommandOf("Ctrl+Q", custom), "the default is replaced");
            A.Eq("newTab", Hotkeys.CommandOf("ctrl+t", custom));
            A.Eq("Ctrl+Shift+P", Hotkeys.KeyOf("palette", custom));
            A.Eq("Ctrl+T", Hotkeys.KeyOf("newTab", custom));
            A.True(Hotkeys.Commands.Select(c => c.cmd).Distinct().Count() == Hotkeys.Commands.Length);
            foreach (var (cmd, _) in Hotkeys.Commands) A.True(Loc.Has("cmd." + cmd), "cmd." + cmd);

            A.Eq("back", Gestures.CommandOf("L"));
            A.Eq("closeTab", Gestures.CommandOf("DR"));
            A.Eq("", Gestures.CommandOf("LRLR"));
        }

        [Test]
        static void ReadingListAndProfiles()
        {
            var r = new ReadingStore();
            var a = r.Add("https://example.com/a", "A", "");
            r.Add("https://example.com/b", "B", "", "Рецепты");
            r.Add("https://example.com/a", "A", "");
            A.Eq(2, r.Data.Items.Count);
            A.Eq("Рецепты", r.Data.Collections.Single());
            r.SetRead(a.Id, true);
            A.True(r.Data.Items.First(i => i.Id == a.Id).Read);
            r.RemoveCollection("Рецепты");
            A.True(r.Data.Items.All(i => i.Collection == ""));
            r.Remove(a.Id);
            A.Eq(1, r.Data.Items.Count);

            var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "acb-prof-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            System.IO.Directory.CreateDirectory(dir);
            var l = Profiles.Load(dir, "Основной");
            A.Eq(1, l.Profiles.Count);
            var f = Profiles.NewFolder(l, "Работа 1");
            A.Eq("1", f, "latin letters and digits only");
            l.Profiles.Add(new UserProfile { Folder = Profiles.NewFolder(l, "Work"), Name = "Work" });
            A.Eq("Work2", Profiles.NewFolder(l, "Work"));
            Profiles.Save(dir, l);
            A.Eq(2, Profiles.Load(dir, "x").Profiles.Count);
            System.IO.Directory.Delete(dir, true);
        }
    }
}
