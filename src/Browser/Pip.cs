using System;
using System.Drawing;
using System.Windows.Forms;
using ArtCore.Browser.Core;

namespace ArtCore.Browser
{
    /// <summary>The picture-in-picture window: small, on top of all windows, in the corner of the screen. The tab's page lives in it
    /// while it is open; closing it puts the page back into the tab.</summary>
    public sealed class PipWindow : Form
    {
        readonly BrowserTab _t;

        public PipWindow(BrowserTab t)
        {
            _t = t;
            Text = Loc.T("media.pip") + " — " + t.DisplayTitle;
            TopMost = true;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            BackColor = Color.Black;
            StartPosition = FormStartPosition.Manual;
            MinimumSize = new Size(240, 160);
            try { Icon = Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetEntryAssembly()!.Location); } catch (Exception) { }
            var area = Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(t.Window).Handle).WorkingArea;
            int w = Math.Max(320, area.Width / 4);
            ClientSize = new Size(w, w * 9 / 16);
            Location = new Point(area.Right - Width - 24, area.Bottom - Height - 24);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            _t.ExitPip();
        }
    }
}
