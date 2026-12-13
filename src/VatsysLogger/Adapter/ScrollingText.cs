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
    /// Read-only text longer than its box, moved with vatSys's own scroll bar, like the text
    /// in vatSys's information windows.
    /// </summary>
    internal sealed class ScrollingText : Panel
    {
        private const int BarWidth = 20;
        private const int Gap = 4;
        private const int Inset = 6;
        private const int WheelStepLines = 3;

        private readonly InsetPanel _view = new InsetPanel();
        private readonly Panel _clip = new Panel();
        private readonly TextLabel _text = new TextLabel();
        private readonly VATSYSControls.ScrollBar _bar = new VATSYSControls.ScrollBar();

        public ScrollingText(int width, int height)
        {
            Size = new Size(width, height);

            _view.Location = new Point(0, 0);
            _view.Size = new Size(width - BarWidth - Gap, height);
            _text.AutoSize = false;
            _text.TextAlign = ContentAlignment.TopLeft;
            _text.Location = new Point(0, 0);

            // The text moves inside this panel, so it never covers the border of the view.
            _clip.Location = new Point(Inset, Inset);
            _clip.Size = new Size(_view.Width - (2 * Inset), _view.Height - (2 * Inset));
            _clip.Controls.Add(_text);
            _view.Controls.Add(_clip);

            _bar.Orientation = ScrollOrientation.VerticalScroll;
            _bar.Location = new Point(width - BarWidth, 0);
            _bar.Size = new Size(BarWidth, height);
            _bar.BackColor = Colours.GetColour(Colours.Identities.WindowButtonSelected);
            _bar.ForeColor = Colours.GetColour(Colours.Identities.WindowBackground);
            _bar.Scroll += OnScrolled;
            _bar.Scrolling += OnScrolled;

            Controls.Add(_view);
            Controls.Add(_bar);

            MouseWheel += OnWheel;
            _view.MouseWheel += OnWheel;
            _clip.MouseWheel += OnWheel;
            _text.MouseWheel += OnWheel;
            _bar.MouseWheel += OnWheel;
        }

        /// <summary>Shows this text from its start.</summary>
        public void SetText(string text)
        {
            var width = _clip.Width;
            var measured = TextRenderer.MeasureText(
                text, _text.Font, new Size(width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            _text.Size = new Size(width, measured.Height);
            _text.Text = text;

            _bar.PreferredHeight = measured.Height;
            _bar.ActualHeight = _clip.Height;
            _bar.Change = _text.Font.Height * WheelStepLines;
            _bar.Value = 0;
        }

        private void OnScrolled(object sender, EventArgs e)
        {
            try
            {
                _text.Top = -_bar.Value;
            }
            catch (Exception)
            {
                // Nothing may travel back into vatSys.
            }
        }

        private void OnWheel(object sender, MouseEventArgs e)
        {
            try
            {
                _bar.Value += e.Delta > 0 ? -_bar.Change : _bar.Change;
            }
            catch (Exception)
            {
                // Nothing may travel back into vatSys.
            }
        }
    }
}
