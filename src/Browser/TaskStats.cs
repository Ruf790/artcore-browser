using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    /// <summary>The task manager (Shift+Esc): per tab what its page holds in memory (JavaScript, DOM) and how busy it keeps the
    /// processor; for the whole browser the memory of all its processes.</summary>
    public static class TaskStats
    {
        sealed class Probe
        {
            public CefSharp.DevTools.DevToolsClient? Client;
            public double LastTask;
            public DateTime LastTime;
        }

        static readonly Dictionary<BrowserTab, Probe> Probes = new Dictionary<BrowserTab, Probe>();

        public static async Task Handle(MainWindow w, BrowserTab page, string type, JsonElement m)
        {
            switch (type)
            {
                case "refresh": page.PageUi?.Send(new { type = "tasks", data = await Collect() }); return;
                case "go": case "sleep": case "close":
                {
                    int wi = WebUi.Int(m, "win"), id = WebUi.Int(m, "id");
                    if (wi < 0 || wi >= App.Windows.Count) return;
                    var win = App.Windows[wi];
                    var t = win.Tabs.FirstOrDefault(x => x.Id == id);
                    if (t == null) return;
                    if (type == "go") { win.Activate(t); win.Activate(); }
                    else if (type == "sleep") { Drop(t); t.Sleep(); }
                    else { Drop(t); win.CloseTab(t); }
                    page.PageUi?.Send(new { type = "tasks", data = await Collect() });
                    return;
                }
            }
        }

        static void Drop(BrowserTab t)
        {
            if (Probes.TryGetValue(t, out var p)) { try { p.Client?.Dispose(); } catch (Exception) { } Probes.Remove(t); }
        }

        static async Task<object> Collect()
        {
            var rows = new List<object>();
            var all = App.Windows.SelectMany((w, wi) => w.Tabs.Select(t => (w, wi, t))).ToList();
            foreach (var gone in Probes.Keys.Where(k => !all.Any(a => a.t == k) || k.View == null).ToList()) Drop(gone);
            foreach (var (w, wi, t) in all)
            {
                double js = 0, nodes = 0, cpu = -1;
                if (t.View != null && t.View.IsBrowserInitialized)
                {
                    try
                    {
                        if (!Probes.TryGetValue(t, out var p))
                        {
                            p = new Probe { Client = t.View.GetBrowser().GetDevToolsClient() };
                            await p.Client.Performance.EnableAsync();
                            Probes[t] = p;
                        }
                        var r = await p.Client!.Performance.GetMetricsAsync();
                        double Get(string n) => r.Metrics.FirstOrDefault(x => x.Name == n)?.Value ?? 0;
                        js = Get("JSHeapUsedSize");
                        nodes = Get("Nodes");
                        var task = Get("TaskDuration");
                        var now = DateTime.UtcNow;
                        if (p.LastTime > DateTime.MinValue && now > p.LastTime)
                            cpu = Math.Max(0, Math.Min(100, (task - p.LastTask) / (now - p.LastTime).TotalSeconds * 100));
                        p.LastTask = task;
                        p.LastTime = now;
                    }
                    catch (Exception) { Drop(t); }
                }
                rows.Add(new
                {
                    win = wi, id = t.Id, title = t.DisplayTitle, url = t.DisplayUrl, favicon = t.DisplayFavicon, active = t == w.Active,
                    asleep = t.View == null, js = Math.Round(js / 1048576, 1), nodes = (int)nodes, cpu = Math.Round(cpu, 1), audible = t.Audible,
                });
            }
            long mem = 0;
            int procs = 0;
            try
            {
                foreach (var p in Process.GetProcessesByName("CefSharp.BrowserSubprocess").Concat(new[] { Process.GetCurrentProcess() }))
                {
                    try { mem += p.WorkingSet64; procs++; } catch (Exception) { }
                }
            }
            catch (Exception) { }
            return new { rows, mem = Math.Round(mem / 1048576.0), procs, start = Program.MarkOf("window drawn"), page = Program.MarkOf("first page") };
        }

        /// <summary>The browser's processes with their own (not shared) memory, the biggest first.</summary>
        public static List<(string name, long mb)> Processes()
        {
            var r = new List<(string name, long mb)>();
            foreach (var p in Process.GetProcessesByName("CefSharp.BrowserSubprocess").Concat(new[] { Process.GetCurrentProcess() }))
                try { r.Add((p.ProcessName.Replace("CefSharp.BrowserSubprocess", "chromium"), p.PrivateMemorySize64 / 1048576)); } catch (Exception) { }
            return r.OrderByDescending(x => x.mb).ToList();
        }
    }
}
