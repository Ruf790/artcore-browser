using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    /// <summary>What was right-clicked on a page.</summary>
    public sealed class PageMenuInfo
    {
        /// <summary>Whether the click was in the main frame. The IFrame / IBrowser objects CefSharp passes to the menu handler
        /// are disposed when it returns, so the commands look the frame up again (using a kept one threw, and no item worked).</summary>
        public bool MainFrame = true;
        public string Link = "", LinkText = "", Src = "", Media = "none", Sel = "", Misspelled = "";
        public bool Editable;
        public ContextMenuEditState Edit;
        public List<string> Suggestions = new List<string>();
        public int X, Y;
        public System.Drawing.Point Screen;
        public string FieldType = "";
    }

    public sealed partial class MainWindow
    {
        PageMenuInfo? _menu;
        BrowserTab? _menuTab;

        static readonly string[] KeyedCommands = { "back", "forward", "reload", "savePage", "print", "readAloud", "capture", "viewSource", "reader" };

        public async void ShowPageMenu(BrowserTab t, PageMenuInfo info)
        {
            if (Flyout.IsOpen) Flyout.Hide();
            _menu = info;
            _menuTab = t;
            if (info.Editable && t.View != null)
            {
                try
                {
                    var r = await t.View.EvaluateScriptAsync("(function(){var e=document.activeElement;while(e&&e.shadowRoot&&e.shadowRoot.activeElement)e=e.shadowRoot.activeElement;" +
                                                             "return e?((e.type||e.tagName)+'').toLowerCase():'';})()", TimeSpan.FromSeconds(1));
                    if (r.Success) info.FieldType = r.Result as string ?? "";
                }
                catch (Exception) { }
            }
            var s = App.Settings;
            var media = MediaSites.IsVideoPage(t.DisplayUrl) || t.HasVideo;
            var to = s.TranslateTarget();
            var keys = KeyedCommands.ToDictionary(c => c, c => Hotkeys.KeyOf(c, s.Hotkeys));
            var data = new
            {
                link = info.Link, linkText = info.LinkText, src = info.Src, media = info.Media, sel = info.Sel.Length > 40 ? info.Sel.Substring(0, 40) + "…" : info.Sel,
                hasSel = info.Sel.Length > 0, editable = info.Editable,
                undo = info.Edit.HasFlag(ContextMenuEditState.CanUndo), redo = info.Edit.HasFlag(ContextMenuEditState.CanRedo),
                cut = info.Edit.HasFlag(ContextMenuEditState.CanCut), copy = info.Edit.HasFlag(ContextMenuEditState.CanCopy),
                paste = info.Edit.HasFlag(ContextMenuEditState.CanPaste), del = info.Edit.HasFlag(ContextMenuEditState.CanDelete),
                selectAll = info.Edit.HasFlag(ContextMenuEditState.CanSelectAll),
                misspelled = info.Misspelled, suggestions = info.Suggestions,
                password = info.FieldType == "password", autofill = info.Editable && s.AddressFill && info.FieldType != "password"
                    ? s.Addresses.Select(a => new { id = a.Id, title = a.Title }).ToList() : null,
                torrent = DownloadFiles.IsMagnet(info.Link) || DownloadFiles.IsTorrent(info.Link),
                videoLink = MediaSites.IsVideoPage(info.Link) || MediaSites.IsMediaFile(info.Link),
                canBack = t.CanBack, canFwd = t.CanForward, web = t.IsWeb, page = t.IsPage || t.IsReader, videoPage = t.IsWeb && media,
                engine = s.Engine().Name, translated = PageTranslate.IsTranslated(t.DisplayUrl),
                lang = Loc.Has("lang." + to + "To") ? Loc.T("lang." + to + "To") : Loc.T("lang." + to.Replace("-", "")),
                readerable = t.Readerable || t.IsReader, reading = App.Reading.Has(t.DisplayUrl), speaking = ReadAloud.Speaking,
                dark = WebEnv.DarkFor(t.Host), keys,
            };
            var pt = PointFromScreen(new Point(info.Screen.X, info.Screen.Y));
            Flyout.Show("pagemenu", data, new Rect(pt.X, pt.Y, 0, 0), false, true);
        }

        /// <summary>Commands that open another panel: the panel is swapped in place. Closing it first and opening the next
        /// one right away lost the new panel to the real mouse click (the popup closes when the click ends).</summary>
        internal static readonly HashSet<string> OpensPanel = new HashSet<string>
        {
            "qr", "capture", "siteSettings", "palette", "readingList", "profiles", "media", "favorites", "history", "downloads", "star", "menu",
        };

        void PageMenuCommand(string cmd, JsonElement m)
        {
            if (!OpensPanel.Contains(cmd)) Flyout.Hide();
            var t = _menuTab;
            var info = _menu;
            if (App.SelfTestMode) Program.Trace("page menu: " + cmd + " tab=" + (t != null) + " info=" + (info != null) + " known=" + (t != null && Tabs.Contains(t)));
            if (t == null || info == null || !Tabs.Contains(t)) return;
            var arg = WebUi.Str(m, "arg");
            IBrowser? b = null;
            IFrame? f = null;
            try
            {
                b = t.View?.GetBrowser();
                f = b == null ? null : info.MainFrame ? b.MainFrame : (b.FocusedFrame ?? b.MainFrame);
            }
            catch (Exception ex) { Program.Trace("page menu frame: " + ex.Message); }
            bool frameOk = f != null && f.IsValid;
            switch (cmd)
            {
                // links
                case "linkTab": OpenFromPage(t, info.Link, true); break;
                case "linkWindow": App.OpenWindow(false, new[] { info.Link }); break;
                case "linkPrivate": App.OpenWindow(true, new[] { info.Link }); break;
                case "linkSplit": OpenSplit(info.Link); break;
                case "linkSave": App.Downloads.AskWhereNext(info.Link); b?.GetHost().StartDownload(info.Link); break;
                case "linkCopy": App.Copy(info.Link); break;
                case "linkReading": App.Reading.Add(info.Link, info.LinkText.Length > 0 ? info.LinkText : UrlInput.TitleFallback(info.Link), ""); Toast(Loc.T("rl.added"), "fa-glasses"); break;
                case "linkClient": SendLinkToClient(info.Link); break;
                case "linkPlayer": _ = MediaTools.Play(this, t, info.Link); break;
                case "linkVideoDl": _ = MediaTools.DownloadVideo(this, t, info.Link); break;
                case "pageVideoDl": _ = MediaTools.DownloadVideo(this, t, t.DisplayUrl); break;
                case "linkMusic": _ = MediaTools.Audio(this, t, info.Link); break;
                // images, video
                case "imageTab": OpenFromPage(t, info.Src, false); break;
                case "imageSave": case "videoSave": App.Downloads.AskWhereNext(info.Src); b?.GetHost().StartDownload(info.Src); break;
                case "imageCopy": _ = CopyImage(info.Src); break;
                case "imageCopyLink": case "videoCopyLink": App.Copy(info.Src); break;
                case "videoPlayer": _ = MediaTools.Play(this, t, MediaSites.IsMediaFile(info.Src) ? info.Src : t.DisplayUrl); break;
                case "pip": t.EnterPip(); break;
                // editing
                case "undo": if (frameOk) f!.Undo(); break;
                case "redo": if (frameOk) f!.Redo(); break;
                case "cut": if (frameOk) f!.Cut(); break;
                case "copy": if (frameOk) f!.Copy(); break;
                case "paste": if (frameOk) f!.Paste(); break;
                case "pastePlain":
                    if (frameOk)
                    {
                        string clip = "";
                        try { clip = System.Windows.Clipboard.GetText(); } catch (Exception) { }
                        f!.ExecuteJavaScriptAsync("document.execCommand('insertText',false," + System.Text.Json.JsonSerializer.Serialize(clip) + ")");
                    }
                    break;
                case "delete": if (frameOk) f!.Delete(); break;
                case "selectAll": if (frameOk) f!.SelectAll(); break;
                case "spell": b?.GetHost().ReplaceMisspelling(arg); break;
                case "addWord": b?.GetHost().AddWordToDictionary(info.Misspelled); break;
                case "genPassword": GeneratePassword(t, f); break;
                case "autofill": Autofill(t, f, arg); break;
                // selection
                case "searchSel": OpenFromPage(t, App.Settings.Engine().UrlFor(info.Sel), false); break;
                case "translateSel": OpenFromPage(t, "https://translate.google.com/?sl=auto&tl=" + App.Settings.TranslateTarget() + "&op=translate&text=" + Uri.EscapeDataString(info.Sel), false); break;
                case "readSel": ReadAloud.Start(this, t, info.Sel); break;
                // the page
                case "back": t.GoBack(); break;
                case "forward": t.GoForward(); break;
                case "reload": t.Reload(false); break;
                case "savePage": SavePage(t); break;
                case "print": Command("print", default(JsonElement)); break;
                case "printPreview": _ = PrintPreview(t); break;
                case "qr": OpenFlyout("qr", default(JsonElement)); break;
                case "readAloud": ReadAloud.Toggle(this, t); break;
                case "translate": Command("translate", default(JsonElement)); break;
                case "reader": t.ToggleReader(); break;
                case "capture": OpenFlyout("capture", default(JsonElement)); break;
                case "addReading": AddToReadingList(t); break;
                case "pagePlayer": _ = MediaTools.Play(this, t, t.DisplayUrl); break;
                case "pageMusic": _ = MediaTools.Audio(this, t, t.DisplayUrl); break;
                case "pageConvert": _ = MediaTools.ToConvert(this, t, t.DisplayUrl); break;
                case "darkSite": ToggleDarkSite(t); break;
                case "split": ToggleSplit(); break;
                case "siteSettings": OpenFlyout("site", default(JsonElement)); break;
                case "tasks": OpenTaskManager(); break;
                case "viewSource": ViewSource(t); break;
                case "inspect": b?.GetHost().ShowDevTools(null, info.X, info.Y); break;
                case "devtools": Command("devtools", default(JsonElement)); break;
            }
        }

        static async Task CopyImage(string src)
        {
            try
            {
                byte[] bytes;
                if (src.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    int comma = src.IndexOf(',');
                    bytes = Convert.FromBase64String(src.Substring(comma + 1));
                }
                else
                    using (var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(20) })
                        bytes = await http.GetByteArrayAsync(src);
                var img = new System.Windows.Media.Imaging.BitmapImage();
                using (var ms = new System.IO.MemoryStream(bytes))
                {
                    img.BeginInit();
                    img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    img.StreamSource = ms;
                    img.EndInit();
                }
                img.Freeze();
                Clipboard.SetImage(img);
            }
            catch (Exception) { App.Copy(src); }
        }
    }
}
