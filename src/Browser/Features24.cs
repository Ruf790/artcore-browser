using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    /// <summary>A page view that runs in Chromium's "Chrome style" when extensions are on: extensions only run there.</summary>
    public sealed class PageView : CefSharp.WinForms.ChromiumWebBrowser
    {
        public PageView(string address, IRequestContext? context) : base(address, context) { }

        protected override IWindowInfo CreateBrowserWindowInfo(IntPtr handle)
        {
            var info = base.CreateBrowserWindowInfo(handle);
            if (ExtensionManager.ChromeStyle) ExtensionManager.SetChromeStyle(info);
            return info;
        }
    }

    /// <summary>Chrome extensions: installed from the Chrome Web Store (CRX) or an unpacked folder into Data\Extensions,
    /// given to Chromium at start (--load-extension). Changes need a restart.</summary>
    public static class ExtensionManager
    {
        public static string Root => Path.Combine(AppPaths.DataDir, "Extensions");

        /// <summary>Extensions are on and at least one is enabled (decided at start: Chromium reads them once).</summary>
        public static bool Loaded { get; private set; }
        /// <summary>New page views run in Chrome style (= Loaded; the self-test turns it on for one tab only).</summary>
        public static bool ChromeStyle { get; set; }

        public static List<ExtensionInfo> List => App.Settings.Extensions;

        /// <summary>The command line for Chromium.</summary>
        public static void Apply(CefSettingsBase s)
        {
            var a = App.Settings;
            var load = a.ExtensionsOn ? Extensions.LoadList(a.Extensions) : new List<string>();
            Loaded = load.Count > 0;
            ChromeStyle = Loaded && !App.SelfTestMode;
            if (!Loaded) return;
            s.CefCommandLineArgs["load-extension"] = string.Join(",", load);
            var off = s.CefCommandLineArgs.ContainsKey("disable-features") ? s.CefCommandLineArgs["disable-features"] + "," : "";
            s.CefCommandLineArgs["disable-features"] = off + "DisableLoadExtensionCommandLineSwitch,ExtensionManifestV2Unsupported,ExtensionManifestV2Disabled";
            Program.Trace("extensions: " + load.Count);
        }

        public static void SetChromeStyle(IWindowInfo info)
        {
            try
            {
                var p = info.GetType().GetProperty("RuntimeStyle");
                if (p == null || !p.PropertyType.IsEnum) return;
                foreach (var n in Enum.GetNames(p.PropertyType))
                    if (n.Equals("Chrome", StringComparison.OrdinalIgnoreCase)) { p.SetValue(info, Enum.Parse(p.PropertyType, n)); return; }
            }
            catch (Exception ex) { Program.Trace("chrome style: " + ex.Message); }
        }

        public static async Task<ExtensionInfo> InstallFromStore(string input)
        {
            var id = Extensions.IdFromInput(input);
            if (id.Length == 0) throw new ArgumentException(Loc.T("ext.badLink"));
            byte[] crx;
            using (var http = Updater.Http())
            {
                http.Timeout = TimeSpan.FromMinutes(3);
                crx = await http.GetByteArrayAsync(Extensions.CrxUrl(id, Cef.ChromiumVersion));
            }
            Directory.CreateDirectory(Root);
            var info = await Task.Run(() => Extensions.InstallCrx(Root, crx, id));
            Add(info);
            return info;
        }

        public static ExtensionInfo InstallFolder(string folder)
        {
            Directory.CreateDirectory(Root);
            var info = Extensions.InstallFolder(Root, folder);
            Add(info);
            return info;
        }

        static void Add(ExtensionInfo info)
        {
            var s = App.Settings;
            var old = s.Extensions.FirstOrDefault(x => x.Id == info.Id);
            if (old != null)
            {
                info.Enabled = old.Enabled;
                if (old.Path != info.Path) TryDelete(old.Path);
                s.Extensions.Remove(old);
            }
            s.Extensions.Add(info);
            s.ExtensionsOn = true;
            App.SaveSettings();
        }

        public static void Remove(string id)
        {
            var s = App.Settings;
            var e = s.Extensions.FirstOrDefault(x => x.Id == id);
            if (e == null) return;
            s.Extensions.Remove(e);
            App.SaveSettings();
            if (e.Path.StartsWith(Root, StringComparison.OrdinalIgnoreCase))
            {
                var dir = e.Source == "store" ? Path.GetDirectoryName(e.Path)! : e.Path;
                TryDelete(dir);
            }
        }

        public static void SetEnabled(string id, bool on)
        {
            var e = App.Settings.Extensions.FirstOrDefault(x => x.Id == id);
            if (e == null) return;
            e.Enabled = on;
            App.SaveSettings();
        }

        static void TryDelete(string dir)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch (Exception ex) { Program.Trace("extension folder: " + ex.Message); }
        }

        /// <summary>The icon as a data: URL for the panels (they can't read files).</summary>
        public static string IconData(ExtensionInfo e)
        {
            try
            {
                if (e.Icon.Length == 0) return "";
                var f = Path.Combine(e.Path, e.Icon.TrimStart('/').Replace('/', '\\'));
                if (!File.Exists(f) || new FileInfo(f).Length > 200_000) return "";
                var ext = Path.GetExtension(f).ToLowerInvariant();
                var mime = ext == ".svg" ? "image/svg+xml" : ext == ".jpg" || ext == ".jpeg" ? "image/jpeg" : "image/png";
                return "data:" + mime + ";base64," + Convert.ToBase64String(File.ReadAllBytes(f));
            }
            catch (Exception) { return ""; }
        }

        public static string PageUrl(ExtensionInfo e, string page) => "chrome-extension://" + e.Id + "/" + page.TrimStart('/');

        public static object Rows() => App.Settings.Extensions.Select(e => new
        {
            id = e.Id, name = e.Name, version = e.Version, description = e.Description, enabled = e.Enabled, source = e.Source,
            icon = IconData(e), popup = e.Popup.Length > 0, options = e.Options.Length > 0, mv = e.ManifestVersion,
            missing = !Directory.Exists(e.Path),
        }).ToList();
    }

    public sealed partial class MainWindow
    {
        /// <summary>Commands from the extensions panel and settings.</summary>
        public async void ExtensionCommand(string cmd, JsonElement m, BrowserTab? page = null)
        {
            var id = WebUi.Str(m, "id");
            var e = App.Settings.Extensions.FirstOrDefault(x => x.Id == id);
            switch (cmd)
            {
                case "popup":
                    Flyout.Hide();
                    if (e != null) OpenSideApp(ExtensionManager.PageUrl(e, e.Popup.Length > 0 ? e.Popup : e.Options));
                    break;
                case "options":
                    Flyout.Hide();
                    if (e != null && e.Options.Length > 0) AddTab(ExtensionManager.PageUrl(e, e.Options));
                    break;
                case "toggle":
                    ExtensionManager.SetEnabled(id, WebUi.Bool(m, "on"));
                    AskRestart();
                    break;
                case "remove":
                    if (e == null) break;
                    if (Dialogs.Confirm(this, Loc.T("ext.remove"), Loc.T("ext.removeAsk", e.Name), Loc.T("btn.remove"), Loc.T("btn.cancel"))?.Button != "yes") break;
                    ExtensionManager.Remove(id);
                    AskRestart();
                    break;
                case "store":
                {
                    var input = WebUi.Str(m, "url");
                    try
                    {
                        Toast(Loc.T("ext.installing"), "fa-puzzle-piece");
                        var info = await ExtensionManager.InstallFromStore(input);
                        Toast(Loc.T("ext.installed", info.Name), "fa-puzzle-piece", Loc.T("upd.restart"), App.Restart, 15);
                    }
                    catch (Exception ex) { Toast(Loc.T("ext.failed", ex.Message), "fa-triangle-exclamation", null, null, 10); }
                    break;
                }
                case "folder":
                {
                    using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = Loc.T("ext.pickFolder"), ShowNewFolderButton = false })
                    {
                        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) break;
                        try
                        {
                            var info = ExtensionManager.InstallFolder(dlg.SelectedPath);
                            Toast(Loc.T("ext.installed", info.Name), "fa-puzzle-piece", Loc.T("upd.restart"), App.Restart, 15);
                        }
                        catch (Exception ex) { Toast(Loc.T("ext.failed", ex.Message), "fa-triangle-exclamation", null, null, 10); }
                    }
                    break;
                }
                case "restart": App.Restart(); break;
            }
            App.BroadcastPages();
            SendState();
        }

        void AskRestart() => Toast(Loc.T("ext.restart"), "fa-puzzle-piece", Loc.T("upd.restart"), App.Restart, 15);

        /// <summary>A Chrome Web Store page: offer to add the extension here.</summary>
        public void OfferStoreInstall(BrowserTab t)
        {
            if (t != Active || !Extensions.IsStoreDetail(t.DisplayUrl)) return;
            var id = Extensions.IdFromInput(t.DisplayUrl);
            if (App.Settings.Extensions.Any(x => x.Id == id)) return;
            ShowInfo("ext", Loc.T("ext.storeOffer"), "fa-puzzle-piece", Loc.T("ext.add"), Loc.T("btn.no"), a =>
            {
                if (a == "yes") ExtensionCommand("store", JsonDocument.Parse(JsonSerializer.Serialize(new { url = t.DisplayUrl })).RootElement);
            });
        }
    }
}
