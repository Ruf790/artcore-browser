using System;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;
using ArtCore.Browser.Core;
using CefSharp;
using WpfBrowser = CefSharp.Wpf.ChromiumWebBrowser;

namespace ArtCore.Browser
{
    public sealed class DialogResultData
    {
        public string Button = "";
        public string[] Values = new string[0];
        public bool Check;
    }

    /// <summary>A small window with dialog.html: questions, text input, About, the update offer.</summary>
    sealed class DialogWindow : Window
    {
        readonly WpfBrowser _view;
        readonly WebUi _ui;
        readonly string _kind;
        readonly object _data;
        public DialogResultData? Result { get; private set; }
        /// <summary>A button was pressed: true closes the dialog (About's "check for updates" keeps it open).</summary>
        public Func<DialogResultData, bool>? OnButton;
        bool _sized;

        public DialogWindow(Window? owner, string kind, object data, double width = 460)
        {
            _kind = kind;
            _data = data;
            Owner = owner;
            Title = AppInfo.Name;
            Width = width;
            Height = 220;
            Opacity = 0;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = owner == null;
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(0), GlassFrameThickness = new Thickness(0, 0, 0, 1) });
            Background = new SolidColorBrush(Theme.FrameColor(false));
            _view = new WpfBrowser(AppInfo.UiUrl + "dialog.html");
            _view.BrowserSettings.BackgroundColor = Theme.CefBarColor();
            _view.MenuHandler = new NoMenuHandler();
            _ui = new WebUi(_view);
            _view.JavascriptMessageReceived += OnMessage;
            var border = new Border { BorderThickness = new Thickness(1), Child = _view };
            border.BorderBrush = new SolidColorBrush(Theme.IsDark ? Color.FromRgb(0x45, 0x45, 0x4f) : Color.FromRgb(0xd3, 0xd6, 0xde));
            Content = border;
            SourceInitialized += (s, e) => Theme.ApplyWindow(this, false);
            Closed += (s, e) => { try { _view.Dispose(); } catch (Exception) { } };
        }

        void OnMessage(object? sender, JavascriptMessageReceivedEventArgs e)
        {
            var text = e.Message as string;
            if (string.IsNullOrEmpty(text)) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    using (var doc = JsonDocument.Parse(text!))
                    {
                        var m = doc.RootElement;
                        switch (WebUi.Str(m, "type"))
                        {
                            case "ready":
                                _ui.OnReady(new { type = "init", strings = WebUi.Strings(), lang = Loc.Lang, accent = Theme.Accent, dark = Theme.IsDark });
                                _ui.Send(new { type = "show", kind = _kind, data = _data });
                                break;
                            case "size":
                                var h = WebUi.Num(m, "h") + 2;
                                if (h > 20)
                                {
                                    var oldH = Height;
                                    Height = h;
                                    if (_sized || Owner == null) Top += (oldH - h) / 2;
                                    else if (Owner != null) Top = Owner.Top + (Owner.ActualHeight - h) / 2;
                                    _sized = true;
                                    Opacity = 1;
                                }
                                break;
                            case "drag":
                                try { DragMove(); } catch (InvalidOperationException) { }
                                break;
                            case "result":
                                var r = new DialogResultData
                                {
                                    Button = WebUi.Str(m, "button"), Check = WebUi.Bool(m, "check"),
                                    Values = m.TryGetProperty("values", out var v) && v.ValueKind == JsonValueKind.Array
                                        ? v.EnumerateArray().Select(x => x.GetString() ?? "").ToArray() : new string[0],
                                };
                                if (r.Button == "repo") { Process.Start(new ProcessStartInfo(AppInfo.RepoUrl) { UseShellExecute = true }); break; }
                                if (OnButton == null || OnButton(r))
                                {
                                    Result = r;
                                    Close();
                                }
                                break;
                        }
                    }
                }
                catch (JsonException) { }
            }));
        }

        public void Status(string text, double? progress = null, string? disable = null, string? enable = null) =>
            _ui.Send(new { type = "status", text, progress, disable, enable });
    }

    public static class Dialogs
    {
        public static DialogResultData? Confirm(Window? owner, string title, string text, string yes, string? no = null, string? check = null,
                                                string icon = "")
        {
            var d = new DialogWindow(owner, "confirm", new { title, text, yes, no, check, icon });
            d.ShowDialog();
            return d.Result;
        }

        public static string[]? Input(Window? owner, string title, string[] labels, string[] values)
        {
            var fields = labels.Select((l, i) => new { label = l, value = i < values.Length ? values[i] : "" }).ToList();
            var d = new DialogWindow(owner, "input", new { title, fields });
            d.ShowDialog();
            return d.Result?.Button == "ok" ? d.Result.Values : null;
        }

        public static void About(Window owner)
        {
            var d = new DialogWindow(owner, "about", new { version = AppInfo.Version, engine = CefSetup.EngineVersion, repo = AppInfo.RepoUrl }, 500);
            d.OnButton = r =>
            {
                if (r.Button != "check") return true;
                d.Status(Loc.T("update.checking"), disable: "check");
                CheckNow(d, owner);
                return false;
            };
            d.ShowDialog();
        }

        static async void CheckNow(DialogWindow d, Window owner)
        {
            try
            {
                var info = await Updater.CheckAsync();
                App.Settings.LastUpdateCheck = DateTime.UtcNow;
                App.SaveSettings();
                if (info == null) d.Status(Loc.T("update.none"), enable: "check");
                else
                {
                    d.Close();
                    Update(owner, info);
                }
            }
            catch (Exception ex) { d.Status(Loc.T("update.failed", ex.Message), enable: "check"); }
        }

        public static void Update(Window? owner, UpdateInfo info)
        {
            bool canSelf = !AppPaths.IsPortable && info.Url.Length > 0;
            var d = new DialogWindow(owner, "update", new { version = info.Version, current = AppInfo.Version, notes = info.Notes, canSelf }, 580);
            var cts = new CancellationTokenSource();
            d.Closed += (s, e) => cts.Cancel();
            d.OnButton = r =>
            {
                switch (r.Button)
                {
                    case "skip":
                        App.Settings.SkippedVersion = info.Version;
                        App.SaveSettings();
                        return true;
                    case "install":
                        if (!canSelf)
                        {
                            if (owner is MainWindow mw) mw.AddTab(info.Page);
                            return true;
                        }
                        Install(d, info, cts.Token);
                        return false;
                    default:
                        return true;
                }
            };
            d.ShowDialog();
        }

        static async void Install(DialogWindow d, UpdateInfo info, CancellationToken ct)
        {
            d.Status(Loc.T("update.downloading"), 0, disable: "install");
            try
            {
                var path = await Updater.DownloadAsync(info, new Progress<double>(p => d.Status(Loc.T("update.downloading"), p)), ct);
                d.Status(Loc.T("update.starting"), 1);
                Updater.RunInstaller(path);
                App.ExitAll();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { d.Status(Loc.T("update.failed", ex.Message), enable: "install"); }
        }
    }
}
