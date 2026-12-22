using System;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using ArtCore.Browser.Core;
using CefSharp;
using WpfBrowser = CefSharp.Wpf.ChromiumWebBrowser;

namespace ArtCore.Browser
{
    /// <summary>A drop-down panel (flyout.html) in a pop-up window over the page: menus, favorites, history, downloads,
    /// site information, address suggestions. The page reports its size, the pop-up follows.</summary>
    public sealed class Flyout
    {
        readonly MainWindow _w;
        readonly bool _suggest;
        readonly Popup _popup;
        readonly WpfBrowser _view;
        readonly WebUi _ui;
        Rect _anchor;
        bool _alignRight, _atPoint;
        string _closedKind = "";
        DateTime _closedAt;

        public string Kind { get; private set; } = "";
        bool _warming;
        public bool IsOpen => _popup.IsOpen && !_warming;
        /// <summary>The panel's page (self-test).</summary>
        public CefSharp.IWebBrowser View => _view;
        public bool PageReady => _ui.Ready;

        public Flyout(MainWindow w, bool suggest)
        {
            _w = w;
            _suggest = suggest;
            _view = new WpfBrowser(AppInfo.UiUrl + "flyout.html") { Width = 380, Height = 40 };
            _view.BrowserSettings.BackgroundColor = Cef.ColorSetARGB(0, 0, 0, 0);
            _view.MenuHandler = new NoMenuHandler();
            if (suggest) _view.Focusable = false;
            _ui = new WebUi(_view);
            _view.JavascriptMessageReceived += OnMessage;
            _popup = new Popup
            {
                AllowsTransparency = true, StaysOpen = suggest, Placement = PlacementMode.Relative, Child = _view,
                Focusable = !suggest, PlacementTarget = w.ShellView,
            };
            _popup.Closed += (s, e) =>
            {
                if (_popup.IsOpen) return;      // opened again before the news of the closing came
                StopWatching();
                if (App.SelfTestMode) Program.Trace("flyout closed " + Kind + " cursor=" + System.Windows.Forms.Cursor.Position);
                _closedKind = Kind;
                _closedAt = DateTime.UtcNow;
                Kind = "";
            };
        }

        void OnMessage(object? sender, JavascriptMessageReceivedEventArgs e)
        {
            var text = e.Message as string;
            if (string.IsNullOrEmpty(text)) return;
            _w.Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    using (var doc = JsonDocument.Parse(text!))
                    {
                        var m = doc.RootElement;
                        var type = WebUi.Str(m, "type");
                        if (type == "ready") { _ui.OnReady(Init()); EndPrepare(true); Program.Mark(_suggest ? "suggestions page" : "menus page"); return; }
                        if (type == "size") { Resize(WebUi.Num(m, "w"), WebUi.Num(m, "h")); return; }
                        _w.Command(type, m);
                    }
                }
                catch (JsonException) { }
            }));
        }

        /// <summary>3.2: the panel's page is loaded soon after the window, not at the first click on a menu: a WPF Chromium view waits for
        /// its pop-up to open, and the first menu came up late. So the pop-up opens once unseen (wholly transparent, clicks go through
        /// it) and closes when the page is there. CreateBrowser without a pop-up was tried: nothing got painted afterwards.</summary>
        public void Prepare()
        {
            if (_ui.Ready || _popup.IsOpen) return;
            _warming = true;
            _view.Opacity = 0;
            _view.IsHitTestVisible = false;
            _popup.StaysOpen = true;
            _popup.IsOpen = true;
        }

        void EndPrepare(bool close)
        {
            if (!_warming) return;
            _warming = false;
            if (close) _popup.IsOpen = false;
            _view.Opacity = 1;
            _view.IsHitTestVisible = true;
            _popup.StaysOpen = _suggest;
        }

        object Init() => new { type = "init", strings = WebUi.Strings(), lang = Loc.Lang, accent = Theme.Accent, dark = Theme.IsDark || _w.IsPrivate };

        /// <summary>Theme or language changed.</summary>
        public void Reinit()
        {
            if (_ui.Ready) _ui.Send(Init());
        }

        // A menu opened from the page itself: Chromium's page window lives on another thread and takes the mouse capture back,
        // so a popup that closes by itself (StaysOpen = false) shut on the first click inside it before the item got it.
        // Such a menu stays open and closes on a click outside it, another program in front, or Escape.
        DispatcherTimer? _watch;
        bool _wasDown = true;

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

        void WatchOutside()
        {
            _popup.StaysOpen = true;
            _wasDown = true;     // the right button that opened the menu may still be down
            if (_watch == null)
            {
                _watch = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(40) };
                _watch.Tick += (s, e) => CheckOutside();
            }
            _watch.Start();
        }

        void StopWatching()
        {
            _watch?.Stop();
            if (!_suggest) _popup.StaysOpen = false;
        }

        void CheckOutside()
        {
            if (!_popup.IsOpen) { StopWatching(); return; }
            GetWindowThreadProcessId(GetForegroundWindow(), out var pid);
            if (pid != (uint)System.Diagnostics.Process.GetCurrentProcess().Id) { Hide(); return; }
            bool down = (GetAsyncKeyState(0x01) & 0x8000) != 0 || (GetAsyncKeyState(0x02) & 0x8000) != 0 || (GetAsyncKeyState(0x04) & 0x8000) != 0;
            if (down && !_wasDown)
            {
                var c = System.Windows.Forms.Cursor.Position;
                bool inside = false;
                try
                {
                    var tl = _view.PointToScreen(new Point(0, 0));
                    var br = _view.PointToScreen(new Point(_view.ActualWidth, _view.ActualHeight));
                    inside = c.X >= tl.X && c.X < br.X && c.Y >= tl.Y && c.Y < br.Y;
                }
                catch (InvalidOperationException) { }
                if (!inside) Hide();
            }
            _wasDown = down;
        }

        public void Show(string kind, object data, Rect anchor, bool alignRight, bool atPoint)
        {
            // a second click on the button that opened the panel closes it (the click itself already closed it)
            if (!_suggest && kind == _closedKind && (DateTime.UtcNow - _closedAt).TotalMilliseconds < 350 && kind != "tabmenu" && kind != "favmenu" && kind != "groupmenu")
            {
                _closedKind = "";
                return;
            }
            EndPrepare(false);
            Kind = kind;
            _anchor = anchor;
            _alignRight = alignRight;
            _atPoint = atPoint;
            _ui.Send(new { type = "show", kind, data, max = Room().max });
            Position();
            bool fromPage = kind == "pagemenu" || (_popup.IsOpen && _popup.StaysOpen && !_suggest);
            if (fromPage && !_suggest) WatchOutside();
            if (!_popup.IsOpen) _popup.IsOpen = true;
            if (!_suggest) _w.Dispatcher.BeginInvoke(new Action(() => _view.Focus()), DispatcherPriority.Input);
        }

        public void Update(object data)
        {
            if (!_popup.IsOpen || Kind.Length == 0) return;
            _ui.Send(new { type = "update", kind = Kind, data });
        }

        public void RefreshFavorites()
        {
            if (Kind == "favorites" || Kind == "folder") Update(_w.FlyoutData(Kind, default(JsonElement)));
        }

        public void RefreshDownloads()
        {
            if (Kind == "downloads") Update(_w.FlyoutData("downloads", default(JsonElement)));
        }

        void Resize(double w, double h)
        {
            if (w > 0) _view.Width = w;
            if (h > 0) _view.Height = Math.Min(h, Room().max);
            Position();
        }

        /// <summary>3.2: how much room a panel has, in the frame's coordinates: down to the bottom of the screen, not of the window
        /// (a small window cut the menus). A menu opened at the mouse may move up as well. What still doesn't fit scrolls.</summary>
        (double top, double bottom, double max) Room()
        {
            double top = 0, bottom = _w.ShellView.ActualHeight;
            try
            {
                var a = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(_w).Handle).WorkingArea;
                top = _w.ShellView.PointFromScreen(new Point(a.Left, a.Top)).Y;
                bottom = _w.ShellView.PointFromScreen(new Point(a.Left, a.Bottom)).Y;
            }
            catch (InvalidOperationException) { }
            double max = _atPoint ? bottom - top : bottom - _anchor.Bottom - 2;
            return (top, bottom, Math.Max(200, max));
        }

        void Position()
        {
            double width = _view.Width;
            double x = _atPoint ? _anchor.X - 12 : _alignRight ? _anchor.Right - width + 12 : _anchor.X - 12;
            double y = _atPoint ? _anchor.Y + _anchor.Height : _anchor.Bottom + 2;
            double maxX = _w.ShellView.ActualWidth - width + 12;
            if (x > maxX) x = maxX;
            if (x < -12) x = -12;
            if (_atPoint)
            {
                var room = Room();
                // inside the window when it fits there, otherwise as low as the screen allows
                double low = _view.Height <= _w.ShellView.ActualHeight ? Math.Min(_w.ShellView.ActualHeight, room.bottom) : room.bottom;
                if (y + _view.Height > low) y = Math.Max(room.top, low - _view.Height);
            }
            _popup.HorizontalOffset = x;
            _popup.VerticalOffset = y;
        }

        public void Hide()
        {
            if (App.SelfTestMode && _popup.IsOpen)
                Program.Trace("flyout hide " + Kind + " cursor=" + System.Windows.Forms.Cursor.Position + " at " +
                              string.Join(" < ", new System.Diagnostics.StackTrace().GetFrames().Skip(1).Take(4).Select(f => f.GetMethod()?.Name)));
            EndPrepare(true);
            if (_popup.IsOpen) _popup.IsOpen = false;
        }

        public void Close()
        {
            Hide();
            try { _view.Dispose(); } catch (Exception) { }
        }
    }
}
