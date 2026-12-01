using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Speech.Synthesis;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    public sealed partial class MainWindow
    {
        /// <summary>Commands added in 2.3 (shortcuts, gestures, the palette, the menu).</summary>
        public void ExtraCommand(string cmd)
        {
            var t = Active;
            switch (cmd)
            {
                case "savePage": if (t != null) SavePage(t); break;
                case "printPreview": if (t != null) _ = PrintPreview(t); break;
                case "readAloud": if (t != null) ReadAloud.Toggle(this, t); break;
                case "palette": OpenFlyout("palette", default(JsonElement)); break;
                case "split": ToggleSplit(); break;
                case "sidebar": ToggleSidebar(); break;
                case "readingList": OpenFlyout("reading", default(JsonElement)); break;
                case "addReading": if (t != null) AddToReadingList(t); break;
                case "taskManager": OpenTaskManager(); break;
                case "settings": OpenSettings(""); break;
                case "qr": OpenFlyout("qr", default(JsonElement)); break;
                case "historyPage": OpenOwnPage(AppInfo.Scheme + "://history/"); break;
                case "darkSite": if (t != null) ToggleDarkSite(t); break;
                case "translate": Command("translate", default(JsonElement)); break;
                case "siteSettings": OpenFlyout("site", default(JsonElement)); break;
                case "profiles": OpenFlyout("profiles", default(JsonElement)); break;
                case "scrollTop": t?.View?.ExecuteScriptAsync("window.scrollTo({top:0,behavior:'smooth'})"); break;
                case "scrollBottom": t?.View?.ExecuteScriptAsync("window.scrollTo({top:document.documentElement.scrollHeight,behavior:'smooth'})"); break;
                case "pip": t?.EnterPip(); break;
                case "media": OpenFlyout("media", default(JsonElement)); break;
                case "sleepOthers": case "closeDuplicates": case "saveSet": TabsCommand(cmd, default(JsonElement)); break;
                case "clearData": AddTab(AppInfo.SettingsUrl + "privacy", true, t); break;
                case "mediaToggle": case "mediaNext": case "mediaPrev": case "mediaStop": MediaKey(cmd); break;
                case "alwaysOnTop": ToggleTopmost(); break;
                case "nowPlaying": OpenFlyout("nowplaying", default(JsonElement)); break;
                case "extensions": OpenSettings("extensions"); break;
                case "groupBySite": TabsCommand("groupBySite", default(JsonElement)); break;
                case "pickElement": if (t != null) PickElement(t); break;
            }
        }

        /// <summary>A browser page (journal, task manager): the open one is reused.</summary>
        void OpenOwnPage(string url)
        {
            var open = Tabs.FirstOrDefault(x => x.Url.StartsWith(url, StringComparison.OrdinalIgnoreCase));
            if (open != null) Activate(open);
            else AddTab(url, true, Active);
        }

        public void OpenTaskManager() => OpenOwnPage(AppInfo.Scheme + "://tasks/");

        // ------------------------------------------------------------------ gestures

        public void RunGesture(BrowserTab t, string strokes)
        {
            var cmd = Gestures.CommandOf(strokes);
            if (cmd.Length == 0) return;
            if (t != Active) Activate(t);
            switch (cmd)
            {
                case "back": t.GoBack(); break;
                case "forward": t.GoForward(); break;
                case "reload": t.Reload(); break;
                case "closeTab": CloseTab(t); break;
                case "newTab": AddTab(null, true, t); break;
                default: RunShortcut(cmd); break;
            }
        }

        // ------------------------------------------------------------------ site permissions

        public void AskPermission(BrowserTab t, string host, List<string> wants, Action<bool> answer)
        {
            var names = string.Join(", ", wants.Select(w => Loc.T("perm." + w)));
            if (t != Active) Activate(t);
            var icon = wants.Contains("Camera") ? "fa-video" : wants.Contains("Microphone") ? "fa-microphone" : wants.Contains("Location") ? "fa-location-dot" : "fa-bell";
            ShowInfo("perm", Loc.T("perm.ask", host, names), icon, Loc.T("perm.allow"), Loc.T("perm.block"), a =>
            {
                if (a == "yes" || a == "no")
                    foreach (var w in wants) App.Sites.Set(host, w, a == "yes" ? "allow" : "block");
                answer(a == "yes");
            });
        }

        // ------------------------------------------------------------------ saving, printing

        /// <summary>Ctrl+S: the whole page as one MHTML file, the HTML only, or a PDF.</summary>
        public async void SavePage(BrowserTab t)
        {
            var v = t.View;
            if (v == null || !(t.IsPage || t.IsReader)) return;
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                FileName = YtDlp.SafeName(t.DisplayTitle, "page"),
                Filter = Loc.T("save.mhtml") + "|*.mhtml|" + Loc.T("save.html") + "|*.html|PDF|*.pdf",
                InitialDirectory = Downloads.Folder(),
            };
            if (dlg.ShowDialog(this) != true) return;
            var path = dlg.FileName;
            try
            {
                await SavePageTo(t, path, dlg.FilterIndex == 1 ? "mhtml" : dlg.FilterIndex == 2 ? "html" : "pdf");
                Toast(Loc.T("save.done", Path.GetFileName(path)), "fa-floppy-disk", Loc.T("media.show"), () => App.ShowInFolder(path), 8);
            }
            catch (Exception ex) { Toast(Loc.T("save.failed", ex.Message), "fa-triangle-exclamation"); }
        }

        public static async Task SavePageTo(BrowserTab t, string path, string format)
        {
            var v = t.View ?? throw new InvalidOperationException("no page");
            switch (format)
            {
                case "mhtml":
                    using (var client = v.GetBrowser().GetDevToolsClient())
                    {
                        var r = await client.Page.CaptureSnapshotAsync();
                        File.WriteAllText(path, r.Data);
                    }
                    break;
                case "html":
                {
                    var r = await v.EvaluateScriptAsync("(document.doctype?'<!DOCTYPE '+document.doctype.name+'>\\n':'')+document.documentElement.outerHTML");
                    File.WriteAllText(path, r.Result as string ?? "", new System.Text.UTF8Encoding(false));
                    break;
                }
                default:
                    if (!await v.PrintToPdfAsync(path)) throw new IOException("PDF");
                    break;
            }
        }

        /// <summary>Print preview: the page as a PDF in a new tab (Chromium's PDF viewer prints it, with a preview).</summary>
        public async Task PrintPreview(BrowserTab t)
        {
            var v = t.View;
            if (v == null) return;
            var dir = Path.Combine(Path.GetTempPath(), "ArtCoreBrowser", "Print");
            Directory.CreateDirectory(dir);
            foreach (var old in Directory.GetFiles(dir, "*.pdf"))
                if ((DateTime.Now - File.GetLastWriteTime(old)).TotalHours > 6) { try { File.Delete(old); } catch (Exception) { } }
            var path = Path.Combine(dir, YtDlp.SafeName(t.DisplayTitle, "page") + " " + DateTime.Now.ToString("HHmmss") + ".pdf");
            if (await v.PrintToPdfAsync(path)) AddTab(new Uri(path).AbsoluteUri, true, t);
            else Toast(Loc.T("save.failed", "PDF"), "fa-triangle-exclamation");
        }

        // ------------------------------------------------------------------ reading list, dark sites

        public void AddToReadingList(BrowserTab t)
        {
            if (!(t.IsPage || t.IsReader)) return;
            App.Reading.Add(t.DisplayUrl, t.DisplayTitle, t.DisplayFavicon);
            Toast(Loc.T("rl.added"), "fa-glasses", Loc.T("rl.open"), () => OpenFlyout("reading", default(JsonElement)), 6);
        }

        public void ToggleDarkSite(BrowserTab t)
        {
            var host = t.Host;
            if (host.Length == 0) return;
            bool now = WebEnv.DarkFor(host);
            App.Sites.Set(host, "DarkMode", !now == App.Settings.DarkSites ? "" : (!now ? "on" : "off"));
            t.View?.ExecuteScriptAsync(WebEnv.DarkScript(!now));
        }

        public void ApplyDarkEverywhere()
        {
            foreach (var t in Tabs.Where(x => x.IsWeb && x.View != null)) t.View!.ExecuteScriptAsync(WebEnv.DarkScript(WebEnv.DarkFor(t.Host)));
        }

        // ------------------------------------------------------------------ passwords and forms

        void GeneratePassword(BrowserTab t, IFrame? f)
        {
            var pw = PasswordTools.Generate(16);
            var js = WebEnv.PasswordFillScript(pw);
            if (f != null && f.IsValid) f.ExecuteJavaScriptAsync(js);
            else t.View?.ExecuteScriptAsync(js);
            App.Copy(pw);
            Toast(Loc.T("pw.generated"), "fa-key", null, null, 8);
        }

        void Autofill(BrowserTab t, IFrame? f, string id)
        {
            var a = App.Settings.Addresses.FirstOrDefault(x => x.Id == id);
            if (a == null) { AddTab(AppInfo.SettingsUrl + "forms", true, t); return; }
            var js = WebEnv.AutofillScript(a);
            if (f != null && f.IsValid) f.ExecuteJavaScriptAsync(js);
            else t.View?.ExecuteScriptAsync(js);
        }

        // ------------------------------------------------------------------ profiles

        public void OpenProfile(string folder)
        {
            Flyout.Hide();
            if (folder == AppPaths.Profile) return;
            var exe = Process.GetCurrentProcess().MainModule?.FileName ?? Path.Combine(AppPaths.AppDir, "ArtCoreBrowser.exe");
            Process.Start(new ProcessStartInfo(exe, folder.Length > 0 ? "--profile \"" + folder + "\"" : "--main-profile") { UseShellExecute = false });
        }

        public void AddProfile()
        {
            Flyout.Hide();
            var r = Dialogs.Input(this, Loc.T("prof.add"), new[] { Loc.T("prof.name") }, new[] { "" });
            if (r == null || r[0].Trim().Length == 0) return;
            var list = Profiles.Load(AppPaths.MainDataDir, Loc.T("prof.main"));
            var p = new UserProfile { Name = r[0].Trim(), Folder = Profiles.NewFolder(list, r[0]), Color = GroupColors.Next(list.Profiles.Select(x => x.Color)) };
            list.Profiles.Add(p);
            Profiles.Save(AppPaths.MainDataDir, list);
            OpenProfile(p.Folder);
        }

        public void RemoveProfile(string folder)
        {
            Flyout.Hide();
            if (folder.Length == 0 || folder == AppPaths.Profile) return;
            var list = Profiles.Load(AppPaths.MainDataDir, Loc.T("prof.main"));
            var p = list.Profiles.FirstOrDefault(x => x.Folder == folder);
            if (p == null || Dialogs.Confirm(this, Loc.T("prof.remove"), Loc.T("prof.removeAsk", p.Name), Loc.T("btn.remove"), Loc.T("btn.cancel"))?.Button != "yes") return;
            list.Profiles.Remove(p);
            Profiles.Save(AppPaths.MainDataDir, list);
            foreach (var d in new[] { Path.Combine(AppPaths.MainDataDir, "Profiles", folder),
                                      Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ArtCoreBrowser", "Profiles", folder) })
                try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch (Exception) { }
        }
    }

    /// <summary>Reading aloud with the voices of Windows (Settings → Time &amp; language → Speech adds more).</summary>
    public static class ReadAloud
    {
        static SpeechSynthesizer? _synth;
        static MainWindow? _w;
        public static bool Speaking => _synth != null && _synth.State != SynthesizerState.Ready;

        public static List<(string name, string culture)> Voices()
        {
            try
            {
                using (var s = new SpeechSynthesizer())
                    return s.GetInstalledVoices().Where(v => v.Enabled).Select(v => (v.VoiceInfo.Name, v.VoiceInfo.Culture.Name)).ToList();
            }
            catch (Exception) { return new List<(string, string)>(); }
        }

        public static void Toggle(MainWindow w, BrowserTab t)
        {
            if (Speaking) Stop();
            else Start(w, t, null);
        }

        public static async void Start(MainWindow w, BrowserTab t, string? text)
        {
            Stop();
            var v = t.View;
            string lang = t.PageLang;
            if (text == null && v != null)
            {
                try
                {
                    // the article when there is one, otherwise the page's text
                    var js = t.IsReader
                        ? "(function(){var d=document.getElementById('doc').contentDocument;return d?d.body.innerText:'';})()"
                        : "(function(){var s=String(window.getSelection());if(s.trim().length>0)return s;var a=document.querySelector('article,main,[role=main]');" +
                          "return (a||document.body).innerText;})()";
                    var r = await v.EvaluateScriptAsync(js, TimeSpan.FromSeconds(5));
                    text = r.Success ? r.Result as string : null;
                }
                catch (Exception) { }
            }
            if (string.IsNullOrWhiteSpace(text)) { w.Toast(Loc.T("ra.nothing"), "fa-volume-high"); return; }
            try
            {
                _synth = new SpeechSynthesizer();
                _synth.SetOutputToDefaultAudioDevice();
                _synth.Rate = App.Settings.ReadRate;
                var voices = _synth.GetInstalledVoices().Where(x => x.Enabled).Select(x => x.VoiceInfo).ToList();
                var chosen = voices.FirstOrDefault(x => x.Name == App.Settings.ReadVoice);
                // the page's language decides when the chosen voice speaks another one
                var want = (lang.Length >= 2 ? lang : (text!.Count(c => c >= 'А' && c <= 'я') > text.Length / 4 ? "ru" : "en")).Substring(0, 2).ToLowerInvariant();
                if (chosen == null || !chosen.Culture.Name.StartsWith(want, StringComparison.OrdinalIgnoreCase))
                    chosen = voices.FirstOrDefault(x => x.Culture.Name.StartsWith(want, StringComparison.OrdinalIgnoreCase)) ?? chosen;
                if (chosen != null) _synth.SelectVoice(chosen.Name);
                _w = w;
                _synth.SpeakCompleted += (s, e) => w.Dispatcher.BeginInvoke(new Action(() => { if (_w == w) w.HideInfo(); }));
                _synth.SpeakAsync(text!.Length > 200000 ? text.Substring(0, 200000) : text);
                w.Toast(Loc.T("ra.reading", chosen?.Name ?? ""), "fa-volume-high", Loc.T("ra.stop"), Stop, 36000);
            }
            catch (Exception ex) { w.Toast(Loc.T("ra.failed", ex.Message), "fa-triangle-exclamation"); }
        }

        public static void Stop()
        {
            var s = _synth;
            _synth = null;
            if (s == null) return;
            try { s.SpeakAsyncCancelAll(); s.Dispose(); } catch (Exception) { }
            _w?.HideInfo();
            _w = null;
        }
    }
}

namespace ArtCore.Browser
{
    public sealed partial class MainWindow
    {
        // ------------------------------------------------------------------ Ctrl+Q: commands, tabs, favorites, history in one search

        static readonly string[] PaletteCommands =
        {
            "newTab", "newWindow", "newPrivate", "reopen", "savePage", "print", "printPreview", "capture", "readAloud", "reader", "translate",
            "split", "sidebar", "readingList", "addReading", "qr", "darkSite", "siteSettings", "taskManager", "historyPage", "downloads", "favorites",
            "settings", "profiles", "media", "pip", "sleepOthers", "closeDuplicates", "saveSet", "toggleVertical", "fullscreen", "devtools", "viewSource",
            "clearData", "zoomIn", "zoomOut", "zoomReset", "find", "alwaysOnTop", "nowPlaying", "groupBySite", "pickElement", "extensions",
        };

        object PaletteData()
        {
            var s = App.Settings;
            return new
            {
                commands = PaletteCommands.Select(c => new { cmd = c, name = Loc.T("cmd." + c), key = Hotkeys.KeyOf(c, s.Hotkeys) }).ToList(),
                tabs = App.Windows.SelectMany(w => w.Tabs.Select(x => new { id = x.Id, win = App.Windows.IndexOf(w), title = x.DisplayTitle, url = x.DisplayUrl, favicon = x.DisplayFavicon })).ToList(),
                favs = App.Bookmarks.AllLinks().Take(3000).Select(b => new { title = b.Title, url = b.Url }).ToList(),
                hist = App.History.Search("", 400).Select(h => new { title = h.Title, url = h.Url }).ToList(),
            };
        }

        void RunPalette(JsonElement m)
        {
            switch (WebUi.Str(m, "kind"))
            {
                case "cmd":
                {
                    var c = WebUi.Str(m, "cmd");
                    var known = new[] { "newTab", "newWindow", "newPrivate", "reopen", "reader", "downloads", "favorites", "toggleVertical", "fullscreen",
                                        "devtools", "viewSource", "zoomIn", "zoomOut", "zoomReset", "find", "capture", "print" };
                    if (known.Contains(c)) RunShortcut(c); else ExtraCommand(c);
                    break;
                }
                case "tab":
                {
                    int wi = WebUi.Int(m, "win"), id = WebUi.Int(m, "id");
                    if (wi < 0 || wi >= App.Windows.Count) break;
                    var w = App.Windows[wi];
                    var t = w.Tabs.FirstOrDefault(x => x.Id == id);
                    if (t == null) break;
                    w.Activate(t);
                    w.Activate();
                    break;
                }
                case "url": Navigate(WebUi.Str(m, "url"), false); break;
                case "search": Navigate(UrlInput.Resolve(WebUi.Str(m, "text"), App.Settings.Engine()), false); break;
            }
        }

        // ------------------------------------------------------------------ the reading list panel

        void ReadingCommand(string cmd, JsonElement m)
        {
            var id = WebUi.Str(m, "id");
            switch (cmd)
            {
                case "open":
                {
                    Flyout.Hide();
                    var it = App.Reading.Data.Items.FirstOrDefault(i => i.Id == id);
                    if (it == null) break;
                    App.Reading.SetRead(id, true);
                    if (Active?.IsNewTab == true) Active.Navigate(it.Url); else AddTab(it.Url, true, Active);
                    return;
                }
                case "add": if (Active != null) { App.Reading.Add(Active.DisplayUrl, Active.DisplayTitle, Active.DisplayFavicon, WebUi.Str(m, "collection")); } break;
                case "read": App.Reading.SetRead(id, WebUi.Bool(m, "on")); break;
                case "remove": App.Reading.Remove(id); break;
                case "move": App.Reading.Move(id, WebUi.Str(m, "collection")); break;
                case "newCollection":
                {
                    var r = Dialogs.Input(this, Loc.T("rl.newCollection"), new[] { Loc.T("rl.collectionName") }, new[] { "" });
                    if (r != null && r[0].Trim().Length > 0)
                    {
                        App.Reading.AddCollection(r[0]);
                        if (id.Length > 0) App.Reading.Move(id, r[0]);
                    }
                    break;
                }
                case "removeCollection": App.Reading.RemoveCollection(WebUi.Str(m, "collection")); break;
            }
            if (Flyout.Kind == "reading") Flyout.Update(FlyoutData("reading", m));
        }
    }
}
