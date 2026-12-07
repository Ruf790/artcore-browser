using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using ArtCore.Browser.Core;
using CefSharp;
using CefSharp.DevTools.Page;

namespace ArtCore.Browser
{
    /// <summary>Screenshots of a page (Ctrl+Shift+S): the visible part, the whole page, an area selected with the mouse.
    /// Chromium draws them itself (DevTools protocol), so the page doesn't have to be on screen. The picture goes to the
    /// clipboard and into Pictures\ArtCore Browser.</summary>
    public static class Capture
    {
        const double MaxHeight = 16384;     // Chromium's limit for one picture

        public static string Folder()
        {
            var f = App.Settings.CaptureFolder;
            if (!string.IsNullOrWhiteSpace(f)) return f;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), AppInfo.Name);
        }

        public static Task Visible(BrowserTab t) => Shot(t, null, false);

        public static async Task Full(BrowserTab t)
        {
            var v = t.View;
            if (v == null) return;
            try
            {
                using (var client = v.GetBrowser().GetDevToolsClient())
                {
                    var m = await client.Page.GetLayoutMetricsAsync();
                    var size = m.CssContentSize;
                    double w = Math.Max(1, size.Width), h = Math.Min(MaxHeight, Math.Max(1, size.Height));
                    await Shot(t, new Viewport { X = 0, Y = 0, Width = w, Height = h, Scale = 1 }, true);
                }
            }
            catch (Exception ex) { t.Window.Toast(Loc.T("cap.failed", ex.Message), "fa-triangle-exclamation"); }
        }

        /// <summary>The rectangle the page reported (page coordinates; w = 0: cancelled).</summary>
        public static async Task Area(BrowserTab t, double x, double y, double w, double h)
        {
            if (w < 2 || h < 2) return;
            await Task.Delay(120);              // the overlay is gone from the screen
            await Shot(t, new Viewport { X = x, Y = y, Width = w, Height = Math.Min(MaxHeight, h), Scale = 1 }, true);
        }

        static async Task Shot(BrowserTab t, Viewport? clip, bool beyond)
        {
            var v = t.View;
            if (v == null || !v.IsBrowserInitialized) return;
            try
            {
                byte[] png;
                using (var client = v.GetBrowser().GetDevToolsClient())
                {
                    var r = await client.Page.CaptureScreenshotAsync(CaptureScreenshotFormat.Png, null, clip, null, beyond);
                    png = r.Data;
                }
                Save(t, png);
            }
            catch (Exception ex) { t.Window.Toast(Loc.T("cap.failed", ex.Message), "fa-triangle-exclamation"); }
        }

        static void Save(BrowserTab t, byte[] png)
        {
            var dir = Folder();
            Directory.CreateDirectory(dir);
            var name = YtDlp.SafeName(t.DisplayTitle, "ArtCore") + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".png";
            var path = Path.Combine(dir, name);
            File.WriteAllBytes(path, png);
            LastFile = path;
            try
            {
                var img = new BitmapImage();
                using (var ms = new MemoryStream(png))
                {
                    img.BeginInit();
                    img.CacheOption = BitmapCacheOption.OnLoad;
                    img.StreamSource = ms;
                    img.EndInit();
                }
                img.Freeze();
                Clipboard.SetImage(img);
            }
            catch (Exception) { }
            // 3.1: the button opens the notes editor (pen, arrow, text, hiding, cropping), like Edge's web capture
            var w = t.Window;
            w.Toast(Loc.T("cap.saved", name), "fa-camera", Loc.T("mk.open"), () => w.AddTab(MarkupOf(path), true, t), 10);
        }

        public static string MarkupOf(string path) => AppInfo.MarkupUrl + "?f=" + Uri.EscapeDataString(path);

        public static bool IsMarkup(string url) =>
            !string.IsNullOrEmpty(url) && url.StartsWith(AppInfo.MarkupUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

        /// <summary>The picture a markup address names, only when it is a .png/.jpg in the screenshots folder ("" otherwise).</summary>
        public static string Allowed(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return "";
                var full = Path.GetFullPath(path);
                var root = Path.GetFullPath(Folder()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                var ext = Path.GetExtension(full).ToLowerInvariant();
                if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || (ext != ".png" && ext != ".jpg" && ext != ".jpeg")) return "";
                return File.Exists(full) ? full : "";
            }
            catch (Exception) { return ""; }
        }

        public static string PathOf(string markupUrl)
        {
            int q = markupUrl.IndexOf("?f=", StringComparison.Ordinal);
            if (q < 0) return "";
            var v = markupUrl.Substring(q + 3);
            int amp = v.IndexOf('&');
            if (amp >= 0) v = v.Substring(0, amp);
            try { return Uri.UnescapeDataString(v); } catch (Exception) { return ""; }
        }

        /// <summary>The editor's picture: over the original, or a new file "… (notes).png" next to it.</summary>
        public static string SaveMarkup(string original, byte[] png, bool asCopy)
        {
            var target = original;
            if (asCopy)
            {
                var dir = Path.GetDirectoryName(original) ?? Folder();
                var stem = Path.GetFileNameWithoutExtension(original);
                target = DownloadFiles.UniquePath(dir, stem + " (" + Loc.T("mk.suffix") + ").png");
            }
            else if (!original.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) target = Path.ChangeExtension(original, ".png");
            File.WriteAllBytes(target, png);
            return target;
        }

        public static void ToClipboard(byte[] png)
        {
            try
            {
                var img = new BitmapImage();
                using (var ms = new MemoryStream(png))
                {
                    img.BeginInit();
                    img.CacheOption = BitmapCacheOption.OnLoad;
                    img.StreamSource = ms;
                    img.EndInit();
                }
                img.Freeze();
                Clipboard.SetImage(img);
            }
            catch (Exception) { }
        }

        /// <summary>The last picture taken (the self-test checks it).</summary>
        public static string LastFile { get; private set; } = "";
    }
}
