using System;
using System.IO;
using System.Threading.Tasks;
using ArtCore.Browser.Core;

namespace ArtCore.Browser.Tests
{
    static partial class Program
    {
        [Test]
        static void HistorySavesInBackground()
        {
            var f = TmpFile("history313.json");
            if (File.Exists(f)) File.Delete(f);
            var h = new HistoryStore(f);
            for (int i = 0; i < 5000; i++) h.AddVisit("https://example.org/page" + i, "Page " + i);
            var saving = h.SaveAsync();
            // the history goes on changing while the file is written
            for (int i = 5000; i < 6000; i++) h.AddVisit("https://example.org/page" + i, "Page " + i);
            h.SetTitle("https://example.org/page1", "Changed");
            saving.GetAwaiter().GetResult();
            A.Eq(5000, new HistoryStore(f).Count, "what was there when the writing began");
            A.True(h.Dirty, "the later visits still wait");
            h.Save();
            var again = new HistoryStore(f);
            A.Eq(6000, again.Count);
            A.Eq("Changed", again.Get("https://example.org/page1")!.Title);
            A.True(!h.Dirty, "all written");
        }

        [Test]
        static void HistorySaveWaitsForTheBackground()
        {
            var f = TmpFile("history313b.json");
            if (File.Exists(f)) File.Delete(f);
            var h = new HistoryStore(f);
            h.AddVisit("https://example.org/one", "One");
            var saving = h.SaveAsync();
            h.Save();                                   // as at exit: nothing new, but the file must be there
            A.True(saving.IsCompleted, "waited");
            A.Eq(1, new HistoryStore(f).Count);
            h.SaveAsync();
            h.Clear(null);
            h.Save();
            A.Eq(0, new HistoryStore(f).Count, "an older writing never comes back over a cleared history");
        }

        [Test]
        static void TabPreviewIsTakenRarely()
        {
            var t = new DateTime(2026, 12, 22, 21, 0, 0, DateTimeKind.Utc);
            A.True(TabTools.ThumbDue("", "https://a.org/", default, t), "none yet");
            A.True(!TabTools.ThumbDue("https://a.org/", "https://a.org/", t, t.AddSeconds(12)), "the same page a moment later");
            A.True(TabTools.ThumbDue("https://a.org/", "https://a.org/", t, t.AddMinutes(2)), "an old one");
            A.True(TabTools.ThumbDue("https://a.org/", "https://a.org/2", t, t.AddSeconds(1)), "another page");
        }
    }
}
