// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System.Windows.Forms;
using vatsys;

namespace VatsysLogger
{
    /// <summary>
    /// A vatSys button that stays pressed while selected, like vatSys's own toggle buttons:
    /// the depressed fill and a sunken border.
    /// </summary>
    internal sealed class ChoiceButton : GenericButton
    {
        private bool _selected;

        public bool Selected
        {
            get => _selected;
            set
            {
                if (_selected == value)
                {
                    return;
                }

                _selected = value;
                BackColor = Colours.GetColour(value ? Colours.Identities.WindowButtonDepressed : Colours.Identities.WindowBackground);
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs pe)
        {
            base.OnPaint(pe);
            if (_selected)
            {
                ControlPaint.DrawBorder3D(pe.Graphics, ClientRectangle, Border3DStyle.Sunken);
            }
        }
    }
}
