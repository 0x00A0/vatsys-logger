// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using vatsys;

namespace VatsysLogger
{
    /// <summary>
    /// A flashing PAUSED over the top of the vatSys main window while playback is paused, so a
    /// still screen is not taken for a quiet sector. It takes no clicks and no focus.
    /// </summary>
    internal sealed class PausedBanner : Form
    {
        private const string Caption = "PAUSED";
        private const int FromTop = 70;
        private const int WsExTransparent = 0x20;
        private const int WsExNoActivate = 0x08000000;

        private readonly Timer _flash = new Timer { Interval = 500 };
        private bool _lit = true;

        public PausedBanner()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(150, 44);
            BackColor = Colours.GetColour(Colours.Identities.WindowBackground);
            ForeColor = Colours.GetColour(Colours.Identities.WindowEmergency);
            _flash.Tick += (s, e) =>
            {
                _lit = !_lit;
                Place();
                Invalidate();
            };
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var style = base.CreateParams;
                style.ExStyle |= WsExTransparent | WsExNoActivate;
                return style;
            }
        }

        /// <summary>Shows or hides the banner. Call on the UI thread.</summary>
        public void SetShown(bool shown)
        {
            if (shown == Visible)
            {
                return;
            }

            if (!shown)
            {
                _flash.Stop();
                Hide();
                return;
            }

            _lit = true;
            Place();
            var main = MainWindow();
            if (main != null)
            {
                Show(main);
            }
            else
            {
                Show();
            }

            _flash.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(ForeColor, 2))
            {
                e.Graphics.DrawRectangle(pen, 1, 1, ClientSize.Width - 2, ClientSize.Height - 2);
            }

            if (_lit)
            {
                TextRenderer.DrawText(e.Graphics, Caption, MMI.eurofont_lrg, ClientRectangle, ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _flash.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <summary>Keeps the banner over the top middle of the main window, also after that window moved.</summary>
        private void Place()
        {
            var main = MainWindow();
            var area = main != null ? main.Bounds : Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Left + ((area.Width - Width) / 2), area.Top + FromTop);
        }

        private static Form MainWindow()
        {
            var handle = Process.GetCurrentProcess().MainWindowHandle;
            return handle == IntPtr.Zero ? null : FromHandle(handle) as Form;
        }
    }
}
