// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using vatsys;
using static VatsysLogger.Internals.TypedMember;

namespace VatsysLogger.Internals
{
    /// <summary>
    /// The non-public members of vatSys's connect window, looked up once: the window vatSys
    /// keeps in <c>MMI.ConnectWindow</c> and, on it, <c>serverDropDown</c> (its <c>Items</c>,
    /// <c>SelectedIndex</c> and <c>SelectedIndexChanged</c>), <c>localServerIndex</c>,
    /// <c>CallsignComboField</c>, <c>PasswordField</c>, <c>CNTInfo</c>, <c>ConnectButton</c>
    /// and <c>ConnectButton_Click</c>. <see cref="ConnectWindowFields"/> uses them on one window.
    /// </summary>
    /// <remarks>
    /// vatSys builds the window on first use, keeps it and hides it on close; it only makes
    /// a new one when the old one is disposed. The server list is filled once, in the
    /// constructor, with the local server entry before the two SweatBox entries.
    /// </remarks>
    internal sealed class ConnectWindowMembers
    {
        private FieldInfo _window;
        private ConstructorInfo _newWindow;

        public FieldInfo ServerList { get; private set; }

        public FieldInfo LocalIndex { get; private set; }

        public PropertyInfo Entries { get; private set; }

        public PropertyInfo Selected { get; private set; }

        public EventInfo ServerChosen { get; private set; }

        public FieldInfo Callsign { get; private set; }

        public FieldInfo Password { get; private set; }

        public FieldInfo ControllerInfo { get; private set; }

        public FieldInfo ConnectButton { get; private set; }

        public MethodInfo ConnectPressed { get; private set; }

        public static ConnectWindowMembers Resolve()
        {
            var members = new ConnectWindowMembers { _window = typeof(MMI).GetField("ConnectWindow", HiddenStatic) };
            var windowType = members._window?.FieldType;
            if (members._window == null || members._window.IsInitOnly || !typeof(Form).IsAssignableFrom(windowType))
            {
                return null;
            }

            members._newWindow = windowType.GetConstructor(PublicInstance | HiddenInstance, null, Type.EmptyTypes, null);
            members.ServerList = windowType.GetField("serverDropDown", HiddenInstance);
            members.LocalIndex = Field(windowType.GetField("localServerIndex", HiddenInstance), typeof(int));
            members.Callsign = Field(windowType.GetField("CallsignComboField", HiddenInstance), typeof(ComboField));
            members.Password = Field(windowType.GetField("PasswordField", HiddenInstance), typeof(TextField));
            members.ControllerInfo = Field(windowType.GetField("CNTInfo", HiddenInstance), typeof(TextField));
            members.ConnectButton = windowType.GetField("ConnectButton", HiddenInstance);
            members.ConnectPressed = windowType.GetMethod("ConnectButton_Click", HiddenInstance, null, new[] { typeof(object), typeof(EventArgs) }, null);
            var listType = members.ServerList?.FieldType;
            members.Entries = listType?.GetProperty("Items", PublicInstance);
            members.Selected = Property(listType?.GetProperty("SelectedIndex", PublicInstance), typeof(int));
            members.ServerChosen = listType?.GetEvent("SelectedIndexChanged", PublicInstance);

            var found = members._newWindow != null
                && typeof(Control).IsAssignableFrom(listType)
                && members.LocalIndex != null
                && members.Entries?.PropertyType == typeof(IList<string>) && members.Entries.CanRead
                && members.Selected != null
                && members.ServerChosen?.EventHandlerType == typeof(EventHandler)
                && members.Callsign != null && members.Password != null && members.ControllerInfo != null
                && typeof(Control).IsAssignableFrom(members.ConnectButton?.FieldType)
                && members.ConnectPressed != null;
            return found ? members : null;
        }

        /// <summary>The connect window vatSys has now, or null when it has none. Use on the GUI thread.</summary>
        public ConnectWindowFields Current()
        {
            var window = Existing();
            return window == null ? null : new ConnectWindowFields(window, this);
        }

        /// <summary>
        /// Makes the connect window when vatSys has none, the way its own Connect menu item
        /// does (<c>MMI.ConnectWindow = new ConnectWindow()</c>), without showing it.
        /// </summary>
        public void Ensure()
        {
            if (Existing() == null)
            {
                _window.SetValue(null, _newWindow.Invoke(null));
            }
        }

        private Form Existing()
        {
            return _window.GetValue(null) is Form window && !window.IsDisposed ? window : null;
        }
    }
}
