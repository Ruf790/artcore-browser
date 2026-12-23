using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CefSharp;
using CefSharp.Wpf;
using CefRect = CefSharp.Structs.Rect;

namespace ArtCore.Browser
{
    /// <summary>3.2.3: the picture of the browser's frame. Most of it lies under the page and is never seen, but CefSharp's own handler keeps it
    /// whole, three times over (100 MB on a 4K screen), and copies all of it when one button changes. Here only the strips around the
    /// page are kept, and only what changed is copied.</summary>
    sealed class FrameRender : IRenderHandler
    {
        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory"), SuppressUnmanagedCodeSecurity]
        static extern void Copy(IntPtr to, IntPtr from, UIntPtr n);

        sealed class Strip
        {
            public int X, Y, W, H;
            public IntPtr Buffer;
            // what has changed since the bitmap was last written
            public int L = int.MaxValue, T = int.MaxValue, R, B;
            public WriteableBitmap? Bitmap;
            public int Stride => W * 4;

            public void Take(IntPtr source, int width, int l, int t, int r, int b)
            {
                l = Math.Max(l, X); t = Math.Max(t, Y); r = Math.Min(r, X + W); b = Math.Min(b, Y + H);
                if (r <= l || b <= t) return;
                var n = new UIntPtr((uint)((r - l) * 4));
                for (int y = t; y < b; y++)
                    Copy(new IntPtr(Buffer.ToInt64() + (long)(y - Y) * Stride + (l - X) * 4), new IntPtr(source.ToInt64() + ((long)y * width + l) * 4), n);
                L = Math.Min(L, l - X); T = Math.Min(T, t - Y); R = Math.Max(R, r - X); B = Math.Max(B, b - Y);
            }
        }

        sealed class Layout
        {
            public int W, H;
            public Int32Rect Hole;
            public readonly List<Strip> Strips = new List<Strip>();
            public double Shown;         // the scale of the screen it was made for

            public Layout(int w, int h, Int32Rect hole)
            {
                W = w; H = h; Hole = hole;
                int x = Math.Max(0, hole.X), y = Math.Max(0, hole.Y), r = Math.Min(w, hole.X + hole.Width), b = Math.Min(h, hole.Y + hole.Height);
                if (r <= x || b <= y) { Add(0, 0, w, h); return; }
                Add(0, 0, w, y);
                Add(0, y, x, b - y);
                Add(r, y, w - r, b - y);
                Add(0, b, w, h - b);
            }

            void Add(int x, int y, int w, int h)
            {
                if (w > 0 && h > 0) Strips.Add(new Strip { X = x, Y = y, W = w, H = h, Buffer = Marshal.AllocHGlobal(new IntPtr((long)w * h * 4)) });
            }

            public void Free()
            {
                foreach (var s in Strips) { Marshal.FreeHGlobal(s.Buffer); s.Buffer = IntPtr.Zero; s.Bitmap = null; }
                Strips.Clear();
            }
        }

        readonly object _lock = new object();
        readonly IRenderHandler _popups = new CefSharp.Wpf.Rendering.WritableBitmapRenderHandler(96, 96);
        Layout? _layout;
        Int32Rect _hole;
        bool _pending, _disposed;

        /// <summary>Bytes held for the frame (self-test).</summary>
        public long Bytes { get { lock (_lock) { long n = 0; if (_layout != null) foreach (var s in _layout.Strips) n += (long)s.W * s.H * 4; return n; } } }
        public int Strips { get { lock (_lock) return _layout?.Strips.Count ?? 0; } }

        /// <summary>The page covers this part of the frame (pixels of the frame). A margin stays for the round corners and the shadow, and the edges go
        /// in big steps, so that moving a splitter doesn't make new pictures all the time. True: the frame has to be painted again.</summary>
        public bool Cover(Rect page, double scale)
        {
            const int step = 64;
            var h = new Int32Rect();
            if (page.Width > 300 && page.Height > 300)
            {
                int up(double v) => (int)Math.Ceiling(v / step) * step;
                int down(double v) => (int)Math.Floor(v / step) * step;
                int x = up((page.X + 16) * scale), y = up((page.Y + 16) * scale);
                h = new Int32Rect(x, y, Math.Max(0, down((page.Right - 16) * scale) - x), Math.Max(0, down((page.Bottom - 16) * scale) - y));
            }
            lock (_lock)
            {
                if (h == _hole) return false;
                _hole = h;
                return true;
            }
        }

        public void OnAcceleratedPaint(bool isPopup, CefRect dirtyRect, AcceleratedPaintInfo acceleratedPaintInfo) { }

        /// <summary>Chromium's thread; the buffer lives only as long as this call.</summary>
        public void OnPaint(bool isPopup, CefRect dirty, IntPtr buffer, int width, int height, Image image)
        {
            if (isPopup) { _popups.OnPaint(true, dirty, buffer, width, height, image); return; }
            if (image.Dispatcher.HasShutdownStarted) return;
            lock (_lock)
            {
                if (_disposed) return;
                if (_layout == null || _layout.W != width || _layout.H != height || _layout.Hole != _hole)
                {
                    _layout?.Free();
                    _layout = new Layout(width, height, _hole);
                    foreach (var s in _layout.Strips) s.Take(buffer, width, 0, 0, width, height);
                }
                else foreach (var s in _layout.Strips) s.Take(buffer, width, dirty.X, dirty.Y, dirty.X + dirty.Width, dirty.Y + dirty.Height);
                if (_pending) return;
                _pending = true;
            }
            image.Dispatcher.BeginInvoke(new Action(() => Show(image)), DispatcherPriority.Render);
        }

        void Show(Image image)
        {
            lock (_lock)
            {
                _pending = false;
                var k = _layout;
                if (_disposed || k == null) return;
                double scale = VisualTreeHelper.GetDpi(image).DpiScaleX;
                if (scale <= 0) scale = 1;
                foreach (var s in k.Strips)
                {
                    if (k.Shown != scale) { s.Bitmap = null; s.L = s.T = 0; s.R = s.W; s.B = s.H; }
                    s.Bitmap ??= new WriteableBitmap(s.W, s.H, 96 * scale, 96 * scale, PixelFormats.Pbgra32, null);
                    if (s.R <= s.L || s.B <= s.T) continue;
                    s.Bitmap.WritePixels(new Int32Rect(s.L, s.T, s.R - s.L, s.B - s.T), s.Buffer, s.Stride * s.H, s.Stride, s.L, s.T);
                    s.L = s.T = int.MaxValue;
                    s.R = s.B = 0;
                }
                if (k.Shown == scale) return;
                k.Shown = scale;
                var g = new DrawingGroup();
                RenderOptions.SetBitmapScalingMode(g, BitmapScalingMode.NearestNeighbor);
                RenderOptions.SetEdgeMode(g, EdgeMode.Aliased);
                // the size of the whole frame, whatever is left out of it
                g.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, k.W / scale, k.H / scale))));
                foreach (var s in k.Strips) g.Children.Add(new ImageDrawing(s.Bitmap, new Rect(s.X / scale, s.Y / scale, s.W / scale, s.H / scale)));
                image.Source = new DrawingImage(g);
            }
            MemoryCare.Soon();          // the pictures of the last layout
        }

        public void Dispose()
        {
            lock (_lock) { _disposed = true; _layout?.Free(); _layout = null; }
            _popups.Dispose();
        }
    }

    /// <summary>.NET leaves what it no longer needs where it is until it needs the room itself, and an idle browser never does. So it is asked
    /// to tidy up after the moments that leave much behind, once things are quiet.</summary>
    static class MemoryCare
    {
        static DispatcherTimer? _soon;
        static DispatcherTimer? _idle;

        /// <summary>In a few seconds; asked again meanwhile, the time starts anew.</summary>
        public static void Soon()
        {
            var ui = Application.Current?.Dispatcher;
            if (ui == null) return;
            if (!ui.CheckAccess()) { ui.BeginInvoke(new Action(Soon)); return; }
            if (_soon == null)
            {
                _soon = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromSeconds(4) };
                _soon.Tick += (s, e) => { _soon!.Stop(); Tidy(); };
            }
            _soon.Stop();
            _soon.Start();
        }

        /// <summary>No window of the browser is in front: tidied once, after a minute.</summary>
        public static void Away(bool away)
        {
            if (_idle == null)
            {
                _idle = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromMinutes(1) };
                _idle.Tick += (s, e) => { _idle!.Stop(); Tidy(); };
            }
            _idle.Stop();
            if (away) _idle.Start();
        }

        public static int LastMs;

        static void Tidy()
        {
            var t = System.Diagnostics.Stopwatch.StartNew();
            System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true, true);
            LastMs = (int)t.ElapsedMilliseconds;
            Program.Trace("tidied in " + LastMs + " ms");
        }
    }
}
