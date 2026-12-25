using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ArtCore.Browser.Core;

namespace ArtCore.Browser.Tests
{
    static partial class Program
    {
        static readonly DateTime T33 = new DateTime(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);

        static HistoryStore Hist(Func<DateTime> now, string? file = null)
        {
            var h = new HistoryStore(file) { TrackRemovals = true };
            h.Now = now;
            return h;
        }

        /// <summary>Through the encrypted file, as between two PCs.</summary>
        static HistoryData Sent(HistoryStore h) =>
            VisitsFile.Read(VisitsFile.Write(new SyncVisits { Machine = "X", History = h.ForSync() }, "k"), "k").History!;

        [Test]
        static void HistorySyncMerges()
        {
            var t = T33;
            var a = Hist(() => t);
            var b = Hist(() => t);
            a.AddVisit("https://a.org/", "A");
            a.AddVisit("https://a.org/", "A");
            a.AddVisit("file:///C:/private.txt", "file of this PC");
            b.AddVisit("https://b.org/", "B");
            t = t.AddMinutes(5);
            b.AddVisit("https://a.org/", "A newer");
            A.Eq((1, 0), a.Merge(Sent(b)));
            A.Eq("A newer", a.Get("https://a.org/")!.Title, "the later visit wins");
            A.Eq(2, a.Get("https://a.org/")!.Visits, "visits are not added up");
            A.Eq((0, 0), b.Merge(Sent(a)));
            A.Eq(2, b.Get("https://a.org/")!.Visits);
            A.True(b.Get("file:///C:/private.txt") == null, "files stay on their PC");
            int events = 0;
            a.Changed += () => events++;
            for (int i = 0; i < 3; i++) { a.Merge(Sent(b)); b.Merge(Sent(a)); }
            A.Eq(0, events, "again: nothing changes");
        }

        [Test]
        static void HistorySyncRemoves()
        {
            var t = T33;
            var a = Hist(() => t);
            var b = Hist(() => t);
            foreach (var u in new[] { "one", "two", "three" }) a.AddVisit("https://x.org/" + u, u);
            b.Merge(Sent(a));
            var old = Sent(b);
            t = t.AddMinutes(1);
            a.Remove("https://x.org/one");
            A.False(System.Text.Json.JsonSerializer.Serialize(Sent(a)).Contains("x.org/one"), "a removed address is not written anywhere");
            A.Eq((0, 1), b.Merge(Sent(a)));
            A.True(b.Get("https://x.org/one") == null);
            A.Eq((0, 0), a.Merge(old), "an old file doesn't bring it back");
            t = t.AddMinutes(1);
            b.AddVisit("https://x.org/one", "again");
            A.Eq((1, 0), a.Merge(Sent(b)), "visited again after that");

            // the last hour, then everything
            t = t.AddHours(5);
            b.AddVisit("https://x.org/new", "new");
            t = t.AddMinutes(10);
            b.Clear(t.AddHours(-1));
            a.AddVisit("https://x.org/later", "later");
            a.Merge(Sent(b));
            A.True(a.Get("https://x.org/two") != null && a.Get("https://x.org/new") == null, "only the last hour went");
            t = t.AddMinutes(1);
            b.Clear();
            t = t.AddMinutes(1);
            a.AddVisit("https://x.org/after", "after");
            a.Merge(Sent(b));
            A.Eq(1, a.Count, "everything before the clearing went, the visit after it stayed");
            b.Merge(Sent(a));
            A.Eq(1, b.Count);
        }

        [Test]
        static void HistoryImportSurvivesAnEarlierClearing()
        {
            var t = T33;
            var a = Hist(() => t);
            var b = Hist(() => t);
            a.Clear();
            t = t.AddMinutes(1);
            a.Import(new[] { ("https://from-chrome.org/", "Chrome", t.AddDays(-3), 4) });
            b.Merge(Sent(a));
            A.Eq(1, b.Count, "goes to the other PC");
            a.Merge(Sent(b));
            A.Eq(1, a.Count, "and doesn't get lost here");
        }

        [Test]
        static void HistorySyncBadClock()
        {
            var t = T33;
            var a = Hist(() => t);
            a.AddVisit("https://a.org/", "A");
            var bad = new HistoryData { Cleared = new List<HistoryRange> { new HistoryRange { From = DateTime.MinValue, To = t.AddYears(3) } } };
            bad.Entries.Add(new HistoryEntry { Url = "https://future.org/", Title = "F", LastVisit = t.AddYears(3), Visits = 1 });
            bad.Entries.Add(new HistoryEntry { Url = "javascript:alert(1)", Title = "J", LastVisit = t, Visits = 1 });
            A.Eq((0, 0), a.Merge(bad));
            A.Eq(1, a.Count);
        }

        [Test]
        static void HistoryRemovalsAreKeptOnlyForSync()
        {
            var f = TmpFile("history33.json");
            if (File.Exists(f)) File.Delete(f);
            var h = new HistoryStore(f);
            h.AddVisit("https://a.org/", "A");
            h.Remove("https://a.org/");
            h.Clear();
            h.Save();
            A.False(File.ReadAllText(f).Contains("Deleted") || File.ReadAllText(f).Contains("Cleared"), "sync is off: no notes");
            h.TrackRemovals = true;
            h.AddVisit("https://a.org/", "A");
            h.Remove("https://a.org/");
            h.Save();
            A.Eq(1, new HistoryStore(f).ForSync().Deleted!.Count, "kept over a restart");
            h.Forget();
            A.True(h.ForSync().Cleared == null, "clearing at close is not told to the others");
            h.TrackRemovals = false;
            h.Save();
            A.True(new HistoryStore(f).ForSync().Deleted == null);
        }

        [Test]
        static void SyncedTabsAreWebPagesOnly()
        {
            var w = new SessionWindow { Workspace = "w1" };
            w.Tabs.Add(new SessionTab { Url = "https://a.org/", Title = "A", Pinned = true, Group = "g" });
            w.Tabs.Add(new SessionTab { Url = AppInfo.SettingsUrl, Title = "Settings" });
            w.Tabs.Add(new SessionTab { Url = "file:///C:/x.txt" });
            var empty = new SessionWindow();
            empty.Tabs.Add(new SessionTab { Url = AppInfo.NewTabUrl });
            var data = VisitsFile.Write(new SyncVisits { Machine = "PC", Windows = new List<SessionWindow> { w, empty } }, "k");
            var got = VisitsFile.Read(data, "k");
            A.Eq(1, got.Windows!.Count);
            A.Eq("https://a.org/", got.Windows[0].Tabs.Single().Url);
            A.True(got.History == null, "this PC doesn't sync its history");
            bool wrong = false;
            try { VisitsFile.Read(data, "other"); } catch (SyncCrypto.WrongPassphraseException) { wrong = true; }
            A.True(wrong);
        }

        [Test]
        static void HistoryClearedAtCloseIsNotSynced()
        {
            var s = new Settings();
            A.True(s.HistoryIsSynced());
            s.ClearOnExit = true;
            A.False(s.HistoryIsSynced());
            s.ClearOnExitWhat = new List<string> { "cookies" };
            A.True(s.HistoryIsSynced());
        }

        [Test]
        static void HistorySyncIsFastEnough()
        {
            var t = T33;
            var a = Hist(() => t);
            for (int i = 0; i < 30000; i++) a.AddVisit("https://example.org/some/longer/path/page" + i, "Page number " + i);
            a.Remove("https://example.org/some/longer/path/page7");
            var data = VisitsFile.Write(new SyncVisits { History = a.ForSync() }, "k");
            var b = Hist(() => t);
            var got = VisitsFile.Read(data, "k").History!;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            A.Eq((29999, 0), b.Merge(got));
            Console.WriteLine($"     30 000 pages: file {data.Length / 1024} KB, merged in {sw.ElapsedMilliseconds} ms");
            A.True(sw.ElapsedMilliseconds < 3000, "too slow");
        }
    }
}
