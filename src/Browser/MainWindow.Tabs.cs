using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Threading;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    /// <summary>2.2: sleeping tabs, duplicate tabs, saved tab sets, the source view.</summary>
    public sealed partial class MainWindow
    {
        DispatcherTimer? _sleepTimer;

        void StartSleepTimer()
        {
            _sleepTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            _sleepTimer.Tick += (s, e) => { CheckEfficiency(); SleepIdleTabs(false); };
            _sleepTimer.Start();
        }

        public void DetachView(System.Windows.Forms.Control v) => _panel.Controls.Remove(v);

        bool CanSleep(BrowserTab t) =>
            t != Active && t.View != null && !t.InPip && !t.Audible && !t.Loading && !App.Settings.NeverSleeps(t.Host) && !t.IsSettings;

        /// <summary>Tabs not opened for the set time fall asleep (all at once with force: "Put other tabs to sleep").</summary>
        public int SleepIdleTabs(bool force)
        {
            var s = App.Settings;
            if (!force && (!(s.SleepTabs || EfficiencyActive) || App.Downloads.HasActive)) return 0;
            var cut = DateTime.UtcNow.AddMinutes(-Efficiency.SleepMinutes(s.SleepAfterMinutes, EfficiencyActive));
            int n = 0;
            foreach (var t in Tabs.ToList())
                if (CanSleep(t) && (force || t.LastActive < cut) && t.Sleep()) n++;
            return n;
        }

        /// <summary>Closes the second, third… tab with the same page (the active one and pinned ones stay).</summary>
        public int CloseDuplicates()
        {
            var keep = new System.Collections.Generic.HashSet<string>();
            if (Active != null) keep.Add(TabTools.Key(Active.DisplayUrl));
            foreach (var t in Tabs.Where(x => x.Pinned)) keep.Add(TabTools.Key(t.DisplayUrl));
            int n = 0;
            foreach (var t in Tabs.ToList())
            {
                if (t == Active || t.Pinned || t.IsNewTab) continue;
                var k = TabTools.Key(t.DisplayUrl);
                if (k.Length == 0) continue;
                if (!keep.Add(k)) { CloseTab(t); n++; }
            }
            return n;
        }

        int DuplicateCount() =>
            Tabs.Where(t => !t.IsNewTab).GroupBy(t => TabTools.Key(t.DisplayUrl)).Where(g => g.Key.Length > 0).Sum(g => g.Count() - 1);

        public TabSet SaveTabSet(string name) => App.TabSets.Add(name, Snapshot());

        public void OpenTabSet(string id)
        {
            var set = App.TabSets.Get(id);
            if (set == null || set.Window.Tabs.Count == 0) return;
            App.OpenWindow(IsPrivate, null, set.Window);
        }

        void TabsCommand(string cmd, JsonElement m)
        {
            switch (cmd)
            {
                case "groupBySite":
                {
                    Flyout.Hide();
                    int n = GroupBySite();
                    Toast(n > 0 ? Loc.T("grp.bySiteDone", n) : Loc.T("grp.bySiteNone"), "fa-layer-group");
                    break;
                }
                case "sleepOthers":
                {
                    Flyout.Hide();
                    int n = SleepIdleTabs(true);
                    Toast(Loc.T("sleep.done", n), "fa-moon");
                    break;
                }
                case "closeDuplicates":
                {
                    Flyout.Hide();
                    int n = CloseDuplicates();
                    Toast(Loc.T("tabs.dupesClosed", n), "fa-clone");
                    break;
                }
                case "saveSet":
                {
                    Flyout.Hide();
                    var r = Dialogs.Input(this, Loc.T("sets.save"), new[] { Loc.T("sets.name") },
                                          new[] { Loc.T("sets.default", DateTime.Now.ToString("g", Loc.Culture)) });
                    if (r == null) break;
                    var set = SaveTabSet(r[0].Trim().Length > 0 ? r[0].Trim() : Loc.T("sets.default", DateTime.Now.ToString("g", Loc.Culture)));
                    Toast(Loc.T("sets.saved", set.Name, set.Window.Tabs.Count), "fa-layer-group");
                    break;
                }
                case "openRemote":                                       // 3.3: all the tabs another PC has open
                {
                    Flyout.Hide();
                    var pc = SyncService.OtherPcs().FirstOrDefault(x => x.Machine == WebUi.Str(m, "set"));
                    if (pc == null) break;
                    int n = 0;
                    foreach (var x in pc.Windows!.SelectMany(w => w.Tabs)) { AddTab(x.Url, false, null, false, x.Title); n++; }
                    Toast(Loc.T("rt.opened", n), "fa-desktop");
                    break;
                }
                case "openSet": Flyout.Hide(); OpenTabSet(WebUi.Str(m, "set")); break;
                case "removeSet":
                    App.TabSets.Remove(WebUi.Str(m, "set"));
                    if (Flyout.Kind == "tabactions") Flyout.Update(FlyoutData("tabactions", m));
                    break;
                case "go":
                {
                    Flyout.Hide();
                    var t = TabById(m);
                    if (t != null) Activate(t);
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ the source view

        /// <summary>The page's source in a new tab: the original HTML as the page got it (from the cache, with its cookies),
        /// or what the page is now when that can't be had (local files).</summary>
        public async void ViewSource(BrowserTab t)
        {
            var url = t.DisplayUrl;
            if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return;
            string text = "";
            var v = t.View;
            if (v != null && v.IsBrowserInitialized && !t.IsReader)
            {
                if (url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        var r = await v.EvaluateScriptAsPromiseAsync(
                            "return fetch(location.href,{cache:'force-cache',credentials:'include'}).then(function(r){return r.ok?r.text():'';}).catch(function(){return '';});",
                            TimeSpan.FromSeconds(15));
                        if (r.Success) text = r.Result as string ?? "";
                    }
                    catch (Exception) { }
                }
                if (text.Length == 0)
                {
                    try
                    {
                        var r = await v.EvaluateScriptAsync("(document.doctype?'<!DOCTYPE '+document.doctype.name+'>\\n':'')+document.documentElement.outerHTML",
                                                            TimeSpan.FromSeconds(10));
                        if (r.Success) text = r.Result as string ?? "";
                    }
                    catch (Exception) { }
                }
            }
            var nt = AddTab(UrlInput.SourceOf(url), true, t);
            nt.SourceText = text;
        }

        /// <summary>The source view was opened without the text (a typed view-source: address, a restored tab): it is fetched here.</summary>
        public static async Task<string> FetchSource(string page)
        {
            try
            {
                if (page.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
                    return System.IO.File.ReadAllText(new Uri(page).LocalPath);
                using (var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(20) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd(CefSetup.UserAgent);
                    return await http.GetStringAsync(page);
                }
            }
            catch (Exception ex) { return "<!-- " + ex.Message + " -->"; }
        }
    }
}
