using System;
using System.Runtime.InteropServices;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    /// <summary>A small window that a page opens itself ("Sign in with Google", payment). It must be a real pop-up: the page and the window
    /// talk to each other (window.opener), a tab of its own would lose that and the sign-in would never end.
    /// Everything here runs on Chromium's UI thread, the thread of these windows.</summary>
    static class PopupWindows
    {
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint what);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetWindowText(IntPtr h, string text);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        static System.Drawing.Icon? _icon;

        /// <summary>For the self-test: windows open now.</summary>
        public static int Open;

        /// <summary>The size the page asked for (at least one that a sign-in fits in), in the middle of the browser window.</summary>
        public static void Place(IBrowser opener, IPopupFeatures f, IWindowInfo info)
        {
            try
            {
                var top = GetAncestor(opener.GetHost().GetWindowHandle(), 2 /* the root window */);
                if (top == IntPtr.Zero || !GetWindowRect(top, out var r)) return;
                double k = 1;
                try { var d = GetDpiForWindow(top); if (d > 0) k = d / 96.0; } catch (EntryPointNotFoundException) { }
                var area = System.Windows.Forms.Screen.FromHandle(top).WorkingArea;
                // the frame and the title are added to the size of the page
                int w = Math.Min(area.Width, (int)((Math.Max(f.Width ?? 0, 420) + 16) * k)), h = Math.Min(area.Height, (int)((Math.Max(f.Height ?? 0, 560) + 39) * k));
                info.Width = w;
                info.Height = h;
                info.X = Math.Max(area.Left, Math.Min(area.Right - w, (r.Left + r.Right - w) / 2));
                info.Y = Math.Max(area.Top, Math.Min(area.Bottom - h, (r.Top + r.Bottom - h) / 2));
            }
            catch (Exception ex) { Program.Trace("pop-up place: " + ex.Message); }
        }

        public static void Created(IBrowser b)
        {
            System.Threading.Interlocked.Increment(ref Open);
            try
            {
                var h = b.GetHost().GetWindowHandle();
                if (h == IntPtr.Zero) return;
                _icon ??= System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
                if (_icon != null) { SendMessage(h, 0x80 /* WM_SETICON */, IntPtr.Zero, _icon.Handle); SendMessage(h, 0x80, new IntPtr(1), _icon.Handle); }
                int dark = Theme.IsDark ? 1 : 0;
                DwmSetWindowAttribute(h, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref dark, 4);
            }
            catch (Exception ex) { Program.Trace("pop-up: " + ex.Message); }
        }

        public static void Closed() => System.Threading.Interlocked.Decrement(ref Open);

        /// <summary>There is no address bar: the title begins with the site, so that a password is typed where it should be.</summary>
        public static void ShowTitle(IBrowser b, string title)
        {
            try
            {
                var host = UrlInput.HostOf(b.MainFrame?.Url ?? "");
                SetWindowText(b.GetHost().GetWindowHandle(), host.Length > 0 && title.Length > 0 && title != host ? host + "  —  " + title : host + (host.Length == 0 ? title : ""));
            }
            catch (Exception ex) { Program.Trace("pop-up title: " + ex.Message); }
        }
    }
}
