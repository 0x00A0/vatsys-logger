// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using vatsys;

namespace VatsysLogger
{
    /// <summary>What an <see cref="IconButton"/> shows.</summary>
    internal enum PlayerIcon
    {
        Play,
        Pause,
        Forward,
    }

    /// <summary>
    /// A vatSys button that shows a media-player icon instead of text. The icon is drawn by
    /// the plugin, so it does not depend on the glyphs in vatSys's font.
    /// </summary>
    internal sealed class IconButton : GenericButton
    {
        private const int IconSize = 12;

        private PlayerIcon _icon;

        public PlayerIcon Icon
        {
            get => _icon;
            set
            {
                if (_icon != value)
                {
                    _icon = value;
                    Invalidate();
                }
            }
        }

        protected override void OnPaint(PaintEventArgs pe)
        {
            base.OnPaint(pe);

            var left = (ClientSize.Width - IconSize) / 2;
            var top = (ClientSize.Height - IconSize) / 2;
            var graphics = pe.Graphics;
            var smoothing = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var brush = new SolidBrush(Enabled ? ForeColor : SystemColors.GrayText))
            {
                switch (_icon)
                {
                    case PlayerIcon.Play:
                        graphics.FillPolygon(brush, Triangle(left + 1, top, IconSize - 2));
                        break;
                    case PlayerIcon.Pause:
                        graphics.FillRectangle(brush, left + 1, top, 4, IconSize);
                        graphics.FillRectangle(brush, left + 7, top, 4, IconSize);
                        break;
                    case PlayerIcon.Forward:
                        graphics.FillPolygon(brush, Triangle(left - 1, top, IconSize / 2 + 1));
                        graphics.FillPolygon(brush, Triangle(left + (IconSize / 2), top, IconSize / 2 + 1));
                        break;
                }
            }

            graphics.SmoothingMode = smoothing;
        }

        /// <summary>A triangle pointing right, as tall as the icon.</summary>
        private static Point[] Triangle(int left, int top, int width)
        {
            return new[]
            {
                new Point(left, top),
                new Point(left + width, top + (IconSize / 2)),
                new Point(left, top + IconSize),
            };
        }
    }
}
