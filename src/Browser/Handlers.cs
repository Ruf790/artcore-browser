using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using ArtCore.Browser.Core;
using CefSharp;
using CefSharp.Structs;

namespace ArtCore.Browser
{
    /// <summary>Navigation of a tab: magnet links, links opened in new tabs, the ad blocker for every request.</summary>
    sealed class PageRequestHandler : CefSharp.Handler.RequestHandler
    {
        readonly BrowserTab _t;
        readonly PageResourceHandler _res;

        public PageRequestHandler(BrowserTab t)
        {
            _t = t;
            _res = new PageResourceHandler(t);
        }

        protected override bool OnBeforeBrowse(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame, IRequest request,
                                               bool userGesture, bool isRedirect)
        {
            var url = request.Url ?? "";
            if (DownloadFiles.IsMagnet(url))
            {
                if (!App.Settings.MagnetsToClient || ArtCoreApps.FindClient(App.Settings.ClientPath).Length == 0) return false;
                _t.Ui(() => _t.Window.HandleMagnet(url));
                return true;
            }
            try { if (frame.IsValid && frame.IsMain) _t.OnMainNavigation(url, isRedirect); } catch (Exception) { }
            return false;
        }

        protected override IResourceRequestHandler GetResourceRequestHandler(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame,
            IRequest request, bool isNavigation, bool isDownload, string requestInitiator, ref bool disableDefaultHandling) => _res;

        // middle click / Ctrl+click on a link
        protected override bool OnOpenUrlFromTab(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame, string targetUrl,
                                                 WindowOpenDisposition targetDisposition, bool userGesture)
        {
            switch (targetDisposition)
            {
                case WindowOpenDisposition.NewBackgroundTab:
                case WindowOpenDisposition.NewForegroundTab:
                case WindowOpenDisposition.NewWindow:
                case WindowOpenDisposition.NewPopup:
                    var bg = targetDisposition == WindowOpenDisposition.NewBackgroundTab;
                    _t.Ui(() => _t.Window.OpenFromPage(_t, targetUrl, bg));
                    return true;
            }
            return false;
        }
    }

    /// <summary>Every request of a page: "do not track" headers and the ad blocker (runs on Chromium's IO thread).</summary>
    sealed class PageResourceHandler : CefSharp.Handler.ResourceRequestHandler
    {
        readonly BrowserTab _t;
        public PageResourceHandler(BrowserTab t) { _t = t; }

        protected override CefReturnValue OnBeforeResourceLoad(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame,
                                                               IRequest request, IRequestCallback callback)
        {
            var s = App.Settings;
            if (s.DoNotTrack)
            {
                try
                {
                    request.SetHeaderByName("DNT", "1", true);
                    request.SetHeaderByName("Sec-GPC", "1", true);
                }
                catch (Exception) { }
            }
            if (!s.AdBlock || request.ResourceType == ResourceType.MainFrame) return CefReturnValue.Continue;
            var page = _t.PageUrl;
            if (UrlInput.IsInternal(page) || s.IsAdBlockAllowed(UrlInput.HostOf(page))) return CefReturnValue.Continue;
            var r = WebEnv.Filters.Check(request.Url, page, TypeOf(request.ResourceType));
            if (!r.Blocked) return CefReturnValue.Continue;
            _t.CountBlocked();
            return CefReturnValue.Cancel;
        }

        static ResType TypeOf(ResourceType t)
        {
            switch (t)
            {
                case ResourceType.SubFrame: return ResType.Subdocument;
                case ResourceType.Stylesheet: return ResType.Stylesheet;
                case ResourceType.Script: return ResType.Script;
                case ResourceType.Image: case ResourceType.Favicon: return ResType.Image;
                case ResourceType.FontResource: return ResType.Font;
                case ResourceType.Object: case ResourceType.PluginResource: return ResType.Object;
                case ResourceType.Media: return ResType.Media;
                case ResourceType.Xhr: return ResType.XmlHttpRequest;
                case ResourceType.Ping: case ResourceType.CspReport: return ResType.Ping;
                default: return ResType.Other;
            }
        }
    }

    /// <summary>Pop-up windows of a page open as tabs; the ones a page opens without a click are blocked.</summary>
    sealed class PageLifeSpanHandler : CefSharp.Handler.LifeSpanHandler
    {
        readonly BrowserTab _t;
        public PageLifeSpanHandler(BrowserTab t) { _t = t; }

        protected override bool OnBeforePopup(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame, string targetUrl,
            string targetFrameName, WindowOpenDisposition targetDisposition, bool userGesture, IPopupFeatures popupFeatures,
            IWindowInfo windowInfo, IBrowserSettings browserSettings, ref bool noJavascriptAccess, out IWebBrowser? newBrowser)
        {
            newBrowser = null;
            if (!userGesture && targetDisposition == WindowOpenDisposition.NewPopup)
            {
                _t.CountPopup();
                return true;
            }
            var bg = targetDisposition == WindowOpenDisposition.NewBackgroundTab;
            var url = targetUrl;
            _t.Ui(() => _t.Window.OpenFromPage(_t, url, bg));
            return true;
        }
    }

    /// <summary>Site icon and full screen (videos).</summary>
    sealed class PageDisplayHandler : CefSharp.Handler.DisplayHandler
    {
        readonly BrowserTab _t;
        public PageDisplayHandler(BrowserTab t) { _t = t; }

        protected override void OnFaviconUrlChange(IWebBrowser chromiumWebBrowser, IBrowser browser, IList<string> urls)
        {
            var f = urls?.FirstOrDefault() ?? "";
            _t.Ui(() => _t.SetFavicon(f));
        }

        protected override void OnFullscreenModeChange(IWebBrowser chromiumWebBrowser, IBrowser browser, bool fullscreen)
        {
            // in picture in picture the video fills the small window; the browser window stays as it is
            _t.Ui(() =>
            {
                if (_t.PipFullscreen)
                {
                    if (!fullscreen) _t.PipFullscreen = false;
                    else if (!_t.InPip) _t.View?.ExecuteScriptAsync("document.fullscreenElement&&document.exitFullscreen()");
                    return;
                }
                if (!_t.InPip) _t.Window.SetFullScreen(_t, fullscreen);
            });
        }
    }

    /// <summary>Keyboard shortcuts of the browser, in the pages and in the frame.</summary>
    sealed class ShortcutHandler : IKeyboardHandler
    {
        readonly MainWindow _w;
        readonly bool _isPage;
        public ShortcutHandler(MainWindow w, bool isPage) { _w = w; _isPage = isPage; }

        public bool OnPreKeyEvent(IWebBrowser chromiumWebBrowser, IBrowser browser, KeyType type, int windowsKeyCode, int nativeKeyCode,
                                  CefEventFlags modifiers, bool isSystemKey, ref bool isKeyboardShortcut)
        {
            if (type != KeyType.RawKeyDown) return false;
            var cmd = Shortcuts.Find((Keys)windowsKeyCode, (modifiers & CefEventFlags.ControlDown) != 0,
                                     (modifiers & CefEventFlags.ShiftDown) != 0, (modifiers & CefEventFlags.AltDown) != 0, _isPage);
            if (cmd == null) return false;
            _w.Dispatcher.BeginInvoke(new Action(() => _w.RunShortcut(cmd)));
            return true;
        }

        public bool OnKeyEvent(IWebBrowser chromiumWebBrowser, IBrowser browser, KeyType type, int windowsKeyCode, int nativeKeyCode,
                               CefEventFlags modifiers, bool isSystemKey) => false;
    }

    public static class Shortcuts
    {
        /// <summary>The browser command for a key (null: the key belongs to the page).</summary>
        public static string? Find(Keys k, bool ctrl, bool shift, bool alt, bool inPage)
        {
            if (ctrl && !alt)
            {
                switch (k)
                {
                    case Keys.T: return shift ? "reopen" : "newTab";
                    case Keys.W: case Keys.F4: return "closeTab";
                    case Keys.N: return shift ? "newPrivate" : "newWindow";
                    case Keys.Tab: return shift ? "prevTab" : "nextTab";
                    case Keys.PageDown: return "nextTab";
                    case Keys.PageUp: return "prevTab";
                    case Keys.L: return "focusAddress";
                    case Keys.E: case Keys.K: return shift ? null : "focusSearch";
                    case Keys.D: return shift ? null : "star";
                    case Keys.O: return shift ? "favorites" : null;
                    case Keys.H: return "history";
                    case Keys.J: return "downloads";
                    case Keys.B: return shift ? "toggleFavBar" : null;
                    case Keys.Oemcomma: return shift ? "toggleVertical" : null;
                    case Keys.F: return "find";
                    case Keys.G: return shift ? "findPrev" : "findNext";
                    case Keys.P: return shift ? null : "print";
                    case Keys.R: return shift ? "hardReload" : "reload";
                    case Keys.Oemplus: case Keys.Add: return "zoomIn";
                    case Keys.OemMinus: case Keys.Subtract: return "zoomOut";
                    case Keys.D0: case Keys.NumPad0: return "zoomReset";
                    case Keys.D9: case Keys.NumPad9: return "tab9";
                    case Keys.U: return shift ? null : "viewSource";
                    case Keys.S: return shift ? "capture" : null;
                }
                if (k >= Keys.D1 && k <= Keys.D8) return "tab" + (k - Keys.D0);
                if (k >= Keys.NumPad1 && k <= Keys.NumPad8) return "tab" + (k - Keys.NumPad0);
                return null;
            }
            if (alt && !ctrl)
            {
                switch (k)
                {
                    case Keys.Left: return "back";
                    case Keys.Right: return "forward";
                    case Keys.Home: return "home";
                    case Keys.D: return "focusAddress";
                    case Keys.F: return "menu";
                }
                return null;
            }
            if (!ctrl && !alt)
            {
                switch (k)
                {
                    case Keys.F5: return shift ? "hardReload" : "reload";
                    case Keys.F6: return "focusAddress";
                    case Keys.F11: return "fullscreen";
                    case Keys.F12: return "devtools";
                    case Keys.F9: return "reader";
                    case Keys.F3: return shift ? "findPrev" : "findNext";
                    case Keys.BrowserBack: return "back";
                    case Keys.BrowserForward: return "forward";
                    case Keys.Escape: return inPage ? "escape" : null;
                }
            }
            return null;
        }
    }

    /// <summary>Find on page: the counter in the find strip.</summary>
    sealed class PageFindHandler : IFindHandler
    {
        readonly BrowserTab _t;
        public PageFindHandler(BrowserTab t) { _t = t; }

        public void OnFindResult(IWebBrowser chromiumWebBrowser, IBrowser browser, int identifier, int count, Rect selectionRect,
                                 int activeMatchOrdinal, bool finalUpdate)
        {
            _t.Ui(() => _t.Window.OnFindResult(_t, count, activeMatchOrdinal));
        }
    }

    /// <summary>The right-click menu of a page: Chromium's own items plus links / images in new tabs, search for the selection.</summary>
    sealed class PageMenuHandler : IContextMenuHandler
    {
        const CefMenuCommand LinkTab = CefMenuCommand.UserFirst + 1, LinkWindow = CefMenuCommand.UserFirst + 2,
            LinkPrivate = CefMenuCommand.UserFirst + 3, LinkCopy = CefMenuCommand.UserFirst + 4, ImageTab = CefMenuCommand.UserFirst + 5,
            ImageSave = CefMenuCommand.UserFirst + 6, ImageCopyUrl = CefMenuCommand.UserFirst + 7, SearchSel = CefMenuCommand.UserFirst + 8,
            Inspect = CefMenuCommand.UserFirst + 9, LinkSave = CefMenuCommand.UserFirst + 10, ToClient = CefMenuCommand.UserFirst + 11,
            Player = CefMenuCommand.UserFirst + 12, Music = CefMenuCommand.UserFirst + 13, ToConvert = CefMenuCommand.UserFirst + 14,
            Pip = CefMenuCommand.UserFirst + 15, Translate = CefMenuCommand.UserFirst + 16, Shot = CefMenuCommand.UserFirst + 17,
            Reader = CefMenuCommand.UserFirst + 18;

        readonly BrowserTab _t;
        public PageMenuHandler(BrowserTab t) { _t = t; }

        public void OnBeforeContextMenu(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame, IContextMenuParams p, IMenuModel model)
        {
            int at = 0;
            var link = p.LinkUrl ?? "";
            if (link.Length > 0)
            {
                if (DownloadFiles.IsMagnet(link) || DownloadFiles.IsTorrent(link))
                    model.InsertItemAt(at++, ToClient, Loc.T("ctx.toClient"));
                else
                {
                    model.InsertItemAt(at++, LinkTab, Loc.T("ctx.linkTab"));
                    model.InsertItemAt(at++, LinkWindow, Loc.T("ctx.linkWindow"));
                    model.InsertItemAt(at++, LinkPrivate, Loc.T("ctx.linkPrivate"));
                    model.InsertItemAt(at++, LinkSave, Loc.T("ctx.linkSave"));
                    if (MediaSites.IsVideoPage(link) || MediaSites.IsMediaFile(link))
                    {
                        model.InsertItemAt(at++, Player, Loc.T("media.player"));
                        model.InsertItemAt(at++, Music, Loc.T("media.music"));
                    }
                }
                model.InsertItemAt(at++, LinkCopy, Loc.T("ctx.linkCopy"));
                model.InsertSeparatorAt(at++);
            }
            if (p.MediaType == ContextMenuMediaType.Image && !string.IsNullOrEmpty(p.SourceUrl))
            {
                model.InsertItemAt(at++, ImageTab, Loc.T("ctx.imageTab"));
                model.InsertItemAt(at++, ImageSave, Loc.T("ctx.imageSave"));
                model.InsertItemAt(at++, ImageCopyUrl, Loc.T("ctx.imageCopy"));
                model.InsertSeparatorAt(at++);
            }
            if (p.MediaType == ContextMenuMediaType.Video)
            {
                model.InsertItemAt(at++, Player, Loc.T("media.player"));
                model.InsertItemAt(at++, Pip, Loc.T("media.pip"));
                model.InsertSeparatorAt(at++);
            }
            bool plain = link.Length == 0 && !p.IsEditable && p.MediaType == ContextMenuMediaType.None;
            if (plain && _t.IsWeb && (MediaSites.IsVideoPage(_t.DisplayUrl) || _t.HasVideo))
            {
                model.InsertItemAt(at++, Player, Loc.T("media.player"));
                model.InsertItemAt(at++, Music, Loc.T("media.music"));
                model.InsertItemAt(at++, ToConvert, Loc.T("media.convert"));
                model.InsertSeparatorAt(at++);
            }
            var sel = (p.SelectionText ?? "").Trim();
            if (sel.Length > 0)
            {
                var shown = sel.Length > 30 ? sel.Substring(0, 30) + "…" : sel;
                model.InsertItemAt(at++, SearchSel, Loc.T("ctx.search", App.Settings.Engine().Name, shown));
                model.InsertSeparatorAt(at++);
            }
            model.AddSeparator();
            if (plain && sel.Length == 0 && (_t.IsPage || _t.IsReader))
            {
                if (_t.IsWeb)
                {
                    var to = App.Settings.TranslateTarget();
                    var name = Loc.Has("lang." + to + "To") ? Loc.T("lang." + to + "To") : Loc.T("lang." + to.Replace("-", ""));
                    model.AddItem(Translate, PageTranslate.IsTranslated(_t.DisplayUrl) ? Loc.T("tr.original") : Loc.T("ctx.translate", name));
                }
                if (_t.Readerable || _t.IsReader) model.AddItem(Reader, Loc.T("menu.reader"));
                model.AddItem(Shot, Loc.T("menu.capture"));
                model.AddSeparator();
            }
            model.AddItem(Inspect, Loc.T("ctx.inspect"));
        }

        public bool OnContextMenuCommand(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame, IContextMenuParams p,
                                         CefMenuCommand commandId, CefEventFlags eventFlags)
        {
            var link = p.LinkUrl ?? "";
            var src = p.SourceUrl ?? "";
            var sel = (p.SelectionText ?? "").Trim();
            var w = _t.Window;
            switch (commandId)
            {
                case LinkTab: _t.Ui(() => w.OpenFromPage(_t, link, true)); return true;
                case LinkWindow: _t.Ui(() => App.OpenWindow(false, new[] { link })); return true;
                case LinkPrivate: _t.Ui(() => App.OpenWindow(true, new[] { link })); return true;
                case LinkCopy: _t.Ui(() => App.Copy(link)); return true;
                case LinkSave: browser.GetHost().StartDownload(link); return true;
                case ToClient: _t.Ui(() => w.SendLinkToClient(link)); return true;
                case ImageTab: _t.Ui(() => w.OpenFromPage(_t, src, false)); return true;
                case ImageSave: browser.GetHost().StartDownload(src); return true;
                case ImageCopyUrl: _t.Ui(() => App.Copy(src)); return true;
                case SearchSel: _t.Ui(() => w.OpenFromPage(_t, App.Settings.Engine().UrlFor(sel), false)); return true;
                case Player: case Music: case ToConvert:
                {
                    var url = link.Length > 0 ? link : MediaSites.IsMediaFile(src) ? src : _t.DisplayUrl;
                    var cmd = commandId;
                    _t.Ui(() =>
                    {
                        if (cmd == Player) _ = MediaTools.Play(w, _t, url);
                        else if (cmd == Music) _ = MediaTools.Audio(w, _t, url);
                        else _ = MediaTools.ToConvert(w, _t, url);
                    });
                    return true;
                }
                case Pip: _t.Ui(() => _t.EnterPip()); return true;
                // Chromium's own "view page source" writes a temp file and opens Notepad: a tab, as in Chrome, instead
                case CefMenuCommand.ViewSource: _t.Ui(() => w.ViewSource(_t)); return true;
                case Translate: _t.Ui(() => w.Command("translate", default(System.Text.Json.JsonElement))); return true;
                case Reader: _t.Ui(() => _t.ToggleReader()); return true;
                case Shot: _t.Ui(() => w.OpenFlyout("capture", default(System.Text.Json.JsonElement))); return true;
                case Inspect:
                    int x = p.XCoord, y = p.YCoord;
                    browser.GetHost().ShowDevTools(null, x, y);
                    return true;
            }
            return false;
        }

        public void OnContextMenuDismissed(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame) { }

        public bool RunContextMenu(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame, IContextMenuParams parameters,
                                   IMenuModel model, IRunContextMenuCallback callback) => false;
    }
}
