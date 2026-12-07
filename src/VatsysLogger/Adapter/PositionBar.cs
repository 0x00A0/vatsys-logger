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
    /// A flat bar showing the playback position within a recording, drawn in vatSys window
    /// colours. A click asks for the position under the mouse; the window decides what to do.
    /// A disabled bar still shows the position but takes no clicks.
    /// </summary>
    internal sealed class PositionBar : Control
    {
        private const int Border = 2;
        private const int MarkerWidth = 2;

        private readonly Color _played = Colours.GetColour(Colours.Identities.WindowButtonSelected);
        private readonly Color _marker = Colours.GetColour(Colours.Identities.InteractiveText);
        private TimeSpan _length;
        private TimeSpan _position;

        public PositionBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Colours.GetColour(Colours.Identities.WindowBackground);
            TabStop = false;
        }

        /// <summary>The position under the mouse when the bar is clicked, from zero to <see cref="Length"/>.</summary>
        public event Action<TimeSpan> PositionClicked;

        /// <summary>Playback time from the first record to the last.</summary>
        public TimeSpan Length
        {
            get => _length;
            set
            {
                _length = value;
                Invalidate();
            }
        }

        /// <summary>Playback time since the first record.</summary>
        public TimeSpan Position
        {
            get => _position;
            set
            {
                if (_position == value)
                {
                    return;
                }

                _position = value;
                Invalidate();
            }
        }

        private Rectangle Inside => Rectangle.Inflate(ClientRectangle, -Border, -Border);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var inside = Inside;
            using (var back = new SolidBrush(BackColor))
            {
                g.FillRectangle(back, ClientRectangle);
            }

            if (_length > TimeSpan.Zero && inside.Width > 0)
            {
                var fraction = Math.Max(0, Math.Min(1, (double)_position.Ticks / _length.Ticks));
                var x = inside.Left + (int)Math.Round(fraction * inside.Width);
                using (var played = new SolidBrush(_played))
                using (var marker = new SolidBrush(_marker))
                {
                    g.FillRectangle(played, inside.Left, inside.Top, x - inside.Left, inside.Height);
                    g.FillRectangle(marker, Math.Min(x, inside.Right - MarkerWidth), inside.Top, MarkerWidth, inside.Height);
                }
            }

            ControlPaint.DrawBorder3D(g, ClientRectangle, Border3DStyle.Sunken);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            var inside = Inside;
            if (e.Button != MouseButtons.Left || inside.Width <= 0)
            {
                return;
            }

            var fraction = Math.Max(0, Math.Min(1, (double)(e.X - inside.Left) / inside.Width));
            PositionClicked?.Invoke(TimeSpan.FromTicks((long)(fraction * _length.Ticks)));
        }
    }
}
