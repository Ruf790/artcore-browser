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
            t.Window.Toast(Loc.T("cap.saved", name), "fa-camera", Loc.T("cap.open"), () => App.OpenFile(path), 8);
        }

        /// <summary>The last picture taken (the self-test checks it).</summary>
        public static string LastFile { get; private set; } = "";
    }
}
