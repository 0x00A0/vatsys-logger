// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Drawing;
using System.Windows.Forms;
using vatsys;

namespace VatsysLogger
{
    /// <summary>
    /// The shared look of the plugin's windows: a fixed size, a left margin, rows of
    /// left-aligned text and one row of buttons, like vatSys's own small dialogs. Also how
    /// they are shown and how their controls' actions are guarded.
    /// </summary>
    internal static class WindowLayout
    {
        public const int Margin = 12;
        public const int RowHeight = 22;
        public const int ButtonHeight = 28;
        public const int BarHeight = 16;

        /// <summary>Makes a window a fixed-size dialog that opens in the middle of the screen.</summary>
        public static void FixedDialog(BaseForm window, string title, string name, int clientWidth, int clientHeight)
        {
            window.Text = title;
            window.Name = name;
            window.AutoScaleMode = AutoScaleMode.None;
            window.FormBorderStyle = FormBorderStyle.FixedSingle;
            window.Resizeable = false;
            window.HasMaximizeButton = false;
            window.HasMinimizeButton = false;
            window.StartPosition = FormStartPosition.CenterScreen;
            window.ClientSize = new Size(clientWidth, clientHeight);
        }

        /// <summary>
        /// Shows a plugin window above the vatSys main window, or brings it forward when it is
        /// already open. The main window is the parent on purpose: a window opened under
        /// whichever window happens to be active closes together with that window.
        /// </summary>
        public static void ShowOrBringForward(Form window)
        {
            if (!window.Visible)
            {
                window.Show(MainWindow());
                return;
            }

            if (window.WindowState == FormWindowState.Minimized)
            {
                window.WindowState = FormWindowState.Normal;
            }

            window.Activate();
        }

        /// <summary>Runs a UI action and shows a failure in <paramref name="status"/>; nothing may travel back into vatSys.</summary>
        public static void Guard(TextLabel status, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                try
                {
                    status.Text = "Error: " + ex.Message;
                }
                catch (Exception)
                {
                    // The window is already gone.
                }
            }
        }

        /// <summary>One line of left-aligned text. Text too long for the line ends in "...".</summary>
        public static TextLabel Line(Control parent, int x, int y, int width, string text = "")
        {
            return Text(parent, x, y, width, RowHeight, text);
        }

        /// <summary>Left-aligned text that wraps inside the given box.</summary>
        public static TextLabel Text(Control parent, int x, int y, int width, int height, string text = "")
        {
            var label = new TextLabel
            {
                AutoSize = false,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.TopLeft,
                Location = new Point(x, y),
                Size = new Size(width, height),
                Text = text,
            };
            parent.Controls.Add(label);
            return label;
        }

        /// <summary>One line of left-aligned text placed beside a row of buttons, centred on them.</summary>
        public static TextLabel ButtonCaption(Control parent, int x, int y, int width, string text)
        {
            var label = Text(parent, x, y, width, ButtonHeight, text);
            label.TextAlign = ContentAlignment.MiddleLeft;
            return label;
        }

        public static GenericButton Button(Control parent, int x, int y, int width, string text)
        {
            return Add(parent, new GenericButton(), x, y, width, text);
        }

        /// <summary>A button that shows whether it is the selected one of a group.</summary>
        public static ChoiceButton Choice(Control parent, int x, int y, int width, string text)
        {
            return Add(parent, new ChoiceButton(), x, y, width, text);
        }

        /// <summary>A button that shows a media-player icon.</summary>
        public static IconButton Icon(Control parent, int x, int y, int width, PlayerIcon icon)
        {
            var button = Add(parent, new IconButton(), x, y, width, string.Empty);
            button.Icon = icon;
            return button;
        }

        /// <summary>A bar showing the playback position, centred on a row.</summary>
        public static PositionBar PositionBar(Control parent, int x, int y, int width)
        {
            var bar = new PositionBar
            {
                Location = new Point(x, y + ((RowHeight - BarHeight) / 2)),
                Size = new Size(width, BarHeight),
            };
            parent.Controls.Add(bar);
            return bar;
        }

        private static Form MainWindow()
        {
            foreach (Form open in Application.OpenForms)
            {
                if (open.GetType().Name == "MainForm")
                {
                    return open;
                }
            }

            return null;
        }

        private static T Add<T>(Control parent, T button, int x, int y, int width, string text)
            where T : GenericButton
        {
            button.Location = new Point(x, y);
            button.Size = new Size(width, ButtonHeight);
            button.Text = text;
            parent.Controls.Add(button);
            return button;
        }
    }
}
