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
            try
            {
                if (frame.IsValid && frame.IsMain)
                {
                    var up = SitePolicy.Upgrade(url);
                    if (up.Length > 0)
                    {
                        if (!browser.IsPopup) _t.HttpsTried = UrlInput.HostOf(url);
                        frame.LoadUrl(up);
                        return true;
                    }
                    if (!browser.IsPopup) _t.OnMainNavigation(url, isRedirect);
                }
            }
            catch (Exception) { }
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
            try { if (browser != null && browser.IsPopup) page = browser.MainFrame?.Url ?? page; } catch (Exception) { }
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

    /// <summary>Pages opened by a page come as tabs, small windows (sign-in) as real pop-ups; the ones opened without a click are blocked.</summary>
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
            if (targetDisposition == WindowOpenDisposition.NewPopup && !DownloadFiles.IsMagnet(targetUrl ?? ""))
            {
                PopupWindows.Place(browser, popupFeatures, windowInfo);
                return false;
            }
            var bg = targetDisposition == WindowOpenDisposition.NewBackgroundTab;
            var url = targetUrl;
            _t.Ui(() => _t.Window.OpenFromPage(_t, url, bg));
            return true;
        }

        protected override void OnAfterCreated(IWebBrowser chromiumWebBrowser, IBrowser browser)
        {
            if (browser.IsPopup) PopupWindows.Created(browser);
        }

        protected override void OnBeforeClose(IWebBrowser chromiumWebBrowser, IBrowser browser)
        {
            if (browser.IsPopup) PopupWindows.Closed();
        }
    }

    /// <summary>Site icon and full screen (videos).</summary>
    sealed class PageDisplayHandler : CefSharp.Handler.DisplayHandler
    {
        readonly BrowserTab _t;
        public PageDisplayHandler(BrowserTab t) { _t = t; }

        protected override void OnFaviconUrlChange(IWebBrowser chromiumWebBrowser, IBrowser browser, IList<string> urls)
        {
            if (browser.IsPopup) return;
            var f = urls?.FirstOrDefault() ?? "";
            _t.Ui(() => _t.SetFavicon(f));
        }

        protected override void OnTitleChanged(IWebBrowser chromiumWebBrowser, TitleChangedEventArgs e)
        {
            if (e.Browser != null && e.Browser.IsPopup) PopupWindows.ShowTitle(e.Browser, e.Title ?? "");
        }

        protected override void OnFullscreenModeChange(IWebBrowser chromiumWebBrowser, IBrowser browser, bool fullscreen)
        {
            if (browser.IsPopup) return;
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
            if (browser.IsPopup)
            {
                // the commands of the browser are not for a small window, except closing it and reading it again
                bool ctrl = (modifiers & CefEventFlags.ControlDown) != 0;
                if (ctrl && ((Keys)windowsKeyCode == Keys.W || (Keys)windowsKeyCode == Keys.F4)) { browser.CloseBrowser(false); return true; }
                if ((Keys)windowsKeyCode == Keys.F5 || ctrl && (Keys)windowsKeyCode == Keys.R) { browser.Reload(); return true; }
                return false;
            }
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
        /// <summary>The browser command for a key (null: the key belongs to the page). The user's own shortcuts (Settings → Shortcuts)
        /// come first; a command given another key no longer answers to its old one.</summary>
        public static string? Find(Keys k, bool ctrl, bool shift, bool alt, bool inPage)
        {
            var fixedCmd = FindFixed(k, ctrl, shift, alt, inPage);
            if (fixedCmd == "escape" && shift) fixedCmd = null;
            var combo = Combo(k, ctrl, shift, alt);
            if (combo.Length == 0) return fixedCmd;
            var custom = App.Settings.Hotkeys;
            foreach (var kv in custom)
                if (Hotkeys.Normalize(kv.Value) == combo) return kv.Key;
            if (fixedCmd != null && custom.ContainsKey(fixedCmd)) fixedCmd = null;
            if (fixedCmd != null) return fixedCmd;
            var cmd = Hotkeys.CommandOf(combo, custom);
            return cmd.Length > 0 ? cmd : null;
        }

        /// <summary>A key with its modifiers, written as in Settings ("Ctrl+Shift+K").</summary>
        public static string Combo(Keys k, bool ctrl, bool shift, bool alt)
        {
            string key;
            if (k >= Keys.A && k <= Keys.Z) key = k.ToString();
            else if (k >= Keys.D0 && k <= Keys.D9) key = ((int)(k - Keys.D0)).ToString();
            else if (k >= Keys.F1 && k <= Keys.F24) key = k.ToString();
            else
                switch (k)
                {
                    case Keys.Oemplus: case Keys.Add: key = "Plus"; break;
                    case Keys.OemMinus: case Keys.Subtract: key = "Minus"; break;
                    case Keys.Oemcomma: key = ","; break;
                    case Keys.OemPeriod: key = "."; break;
                    case Keys.Escape: key = "Esc"; break;
                    case Keys.Left: key = "Left"; break;
                    case Keys.Right: key = "Right"; break;
                    case Keys.Up: key = "Up"; break;
                    case Keys.Down: key = "Down"; break;
                    case Keys.Home: key = "Home"; break;
                    case Keys.End: key = "End"; break;
                    case Keys.Tab: key = "Tab"; break;
                    case Keys.Space: key = "Space"; break;
                    case Keys.Delete: key = "Delete"; break;
                    case Keys.Insert: key = "Insert"; break;
                    case Keys.PageUp: key = "PageUp"; break;
                    case Keys.PageDown: key = "PageDown"; break;
                    default: return "";
                }
            if (!ctrl && !alt && !shift && !(k >= Keys.F1 && k <= Keys.F24)) return "";
            return Hotkeys.Normalize((ctrl ? "Ctrl+" : "") + (shift ? "Shift+" : "") + (alt ? "Alt+" : "") + key);
        }

        static string? FindFixed(Keys k, bool ctrl, bool shift, bool alt, bool inPage)
        {
            switch (k)
            {
                case Keys.MediaPlayPause: return App.Settings.SystemMediaControls ? null : "mediaToggle";
                case Keys.MediaNextTrack: return App.Settings.SystemMediaControls ? null : "mediaNext";
                case Keys.MediaPreviousTrack: return App.Settings.SystemMediaControls ? null : "mediaPrev";
                case Keys.MediaStop: return App.Settings.SystemMediaControls ? null : "mediaStop";
            }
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
    /// <summary>The page's right-click menu is the browser's own (like Edge's): Chromium only tells what was clicked.</summary>
    sealed class PageMenuHandler : IContextMenuHandler
    {
        readonly BrowserTab _t;
        public PageMenuHandler(BrowserTab t) { _t = t; }

        public void OnBeforeContextMenu(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame, IContextMenuParams p, IMenuModel model) { }

        public bool OnContextMenuCommand(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame, IContextMenuParams p,
                                         CefMenuCommand commandId, CefEventFlags eventFlags) => false;

        public void OnContextMenuDismissed(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame) { }

        public bool RunContextMenu(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame, IContextMenuParams p,
                                   IMenuModel model, IRunContextMenuCallback callback)
        {
            if (browser.IsPopup) return false;
            var info = new PageMenuInfo
            {
                MainFrame = frame == null || frame.IsMain, Link = p.LinkUrl ?? "", LinkText = "", Src = p.SourceUrl ?? "",
                Media = p.MediaType.ToString().ToLowerInvariant(), Sel = (p.SelectionText ?? "").Trim(), Editable = p.IsEditable,
                Edit = p.EditStateFlags, Misspelled = p.MisspelledWord ?? "", Suggestions = (p.DictionarySuggestions ?? new List<string>()).Take(5).ToList(),
                X = p.XCoord, Y = p.YCoord, Screen = System.Windows.Forms.Cursor.Position,
            };
            callback.Cancel();
            _t.Ui(() => _t.Window.ShowPageMenu(_t, info));
            return true;
        }
    }
}
