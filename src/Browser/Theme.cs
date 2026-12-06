using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using CefSharp;
using Microsoft.Win32;

namespace ArtCore.Browser
{
    /// <summary>Light / dark: the HTML pages switch Bootstrap's theme; the few native parts take these colours.</summary>
    public static class Theme
    {
        public static bool IsDark { get; private set; }
        /// <summary>The accent colour chosen in Settings ("#rrggbb"), "" = the standard one.</summary>
        public static string Accent => System.Text.RegularExpressions.Regex.IsMatch(App.Settings?.AccentColor ?? "", "^#[0-9a-fA-F]{6}$") ? App.Settings!.AccentColor : "";

        public static bool SystemPrefersDark()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
            }
            catch (Exception) { return false; }
        }

        public static void Apply(Core.Settings s)
        {
            IsDark = s.Theme == "dark" || (s.Theme == "system" && SystemPrefersDark());
            var r = Application.Current.Resources;
            r["Status.Bg"] = Brush(IsDark ? "#FF2B2B33" : "#FFF3F4F8");
            r["Status.Border"] = Brush(IsDark ? "#FF3A3A43" : "#FFD5D8E0");
            r["Status.Fg"] = Brush(IsDark ? "#FFD8D9E0" : "#FF3A3C46");
        }

        static SolidColorBrush Brush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        // the frame of fluent.css (3.0, the look of Edge): --ac-frame, --ac-bar, --ac-page
        public static Color FrameColor(bool priv) => IsDark || priv ? Color.FromRgb(0x1c, 0x1c, 0x1c) : Color.FromRgb(0xef, 0xf1, 0xf5);
        public static uint CefFrameColor(bool priv) => IsDark || priv ? Cef.ColorSetARGB(255, 0x1c, 0x1c, 0x1c) : Cef.ColorSetARGB(255, 0xef, 0xf1, 0xf5);
        public static uint CefBarColor() => IsDark ? Cef.ColorSetARGB(255, 0x1c, 0x1c, 0x1c) : Cef.ColorSetARGB(255, 0xef, 0xf1, 0xf5);
        public static System.Drawing.Color PageColor(bool priv) =>
            IsDark || priv ? System.Drawing.Color.FromArgb(0x23, 0x23, 0x23) : System.Drawing.Color.White;

        /// <summary>Radius of the page card's corners (device-independent pixels), as in Edge; 0 in full screen.</summary>
        public const double PageCorner = 8;

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        /// <summary>Dark window border and rounded corners of Windows 11.</summary>
        public static void ApplyWindow(Window w, bool forceDark)
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return;
            int dark = IsDark || forceDark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref dark, 4);
            int round = 2;
            DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, 4);
        }
    }
}
