// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using System.Windows.Forms;
using vatsys;
using VatsysLogger.Core;

namespace VatsysLogger.Internals
{
    /// <summary>
    /// One connect window: its server list with the local server entry, and its callsign,
    /// password and controller-info fields. Use on the GUI thread only.
    /// </summary>
    internal sealed class ConnectWindowFields
    {
        private readonly ConnectWindowMembers _members;
        private readonly Control _serverList;
        private readonly ComboField _callsign;
        private readonly TextField _password;
        private readonly TextField _controllerInfo;

        internal ConnectWindowFields(Form window, ConnectWindowMembers members)
        {
            Window = window;
            _members = members;
            _serverList = (Control)members.ServerList.GetValue(window);
            _callsign = (ComboField)members.Callsign.GetValue(window);
            _password = (TextField)members.Password.GetValue(window);
            _controllerInfo = (TextField)members.ControllerInfo.GetValue(window);
        }

        public Form Window { get; }

        /// <summary>Whether the local server entry, which is Playback while a recording is selected, is chosen.</summary>
        public bool LocalEntryChosen => LocalIndex >= 0 && Selected == LocalIndex;

        /// <summary>The name of the chosen server, or null when none is chosen.</summary>
        public string ChosenServer => Selected >= 0 && Selected < Entries.Count ? Entries[Selected] : null;

        private IList<string> Entries => (IList<string>)_members.Entries.GetValue(_serverList);

        private int LocalIndex
        {
            get => (int)_members.LocalIndex.GetValue(Window);
            set => _members.LocalIndex.SetValue(Window, value);
        }

        private int Selected
        {
            get => (int)_members.Selected.GetValue(_serverList);
            set => _members.Selected.SetValue(_serverList, value);
        }

        /// <summary>Reads the fields. Holds the real password: call only when the lock starts.</summary>
        public LoginFields Read()
        {
            return new LoginFields(_callsign.Text, _password.Text, _controllerInfo.Text);
        }

        /// <summary>
        /// Puts values into the fields; a field that already holds its value is not touched.
        /// Controller info goes last, because vatSys refills it when the callsign changes.
        /// </summary>
        public void Show(LoginFields fields)
        {
            if (_callsign.Text != fields.Callsign)
            {
                _callsign.Text = fields.Callsign;
            }

            if (_password.Text != fields.Password)
            {
                _password.Text = fields.Password;
            }

            if (fields.ControllerInfo != null && _controllerInfo.Text != fields.ControllerInfo)
            {
                _controllerInfo.Text = fields.ControllerInfo;
            }
        }

        /// <summary>Chooses the server with this name; does nothing when there is none.</summary>
        public void ChooseServer(string name)
        {
            var index = Entries.IndexOf(name);
            if (index >= 0)
            {
                Selected = index;
            }
        }

        /// <summary>Chooses the local server entry; false when the window has none.</summary>
        public bool ChooseLocalEntry()
        {
            if (LocalIndex < 0)
            {
                return false;
            }

            Selected = LocalIndex;
            return true;
        }

        /// <summary>
        /// Does what a press of the connect button does, when vatSys has that button enabled;
        /// false when it is disabled. The same press disconnects when vatSys is connected, so
        /// the caller checks that first.
        /// </summary>
        public bool PressConnect()
        {
            if (!((Control)_members.ConnectButton.GetValue(Window)).Enabled)
            {
                return false;
            }

            _members.ConnectPressed.Invoke(Window, new object[] { Window, EventArgs.Empty });
            return true;
        }

        public void Lock()
        {
            SetEnabled(false);
        }

        /// <summary>Enables the fields as vatSys has the server list: on unless it is connected or connecting.</summary>
        public void Unlock()
        {
            SetEnabled(_serverList.Enabled);
        }

        /// <summary>
        /// Calls <paramref name="changed"/> after anything that can change what the fields hold
        /// or whether they are enabled: another server chosen, the window shown, a field
        /// refilled or re-enabled by vatSys.
        /// </summary>
        public void Watch(EventHandler changed)
        {
            _members.ServerChosen.AddEventHandler(_serverList, changed);
            Window.VisibleChanged += changed;
            _callsign.TextChanged += changed;
            _callsign.EnabledChanged += changed;
            _password.TextChanged += changed;
            _password.EnabledChanged += changed;
        }

        public void Unwatch(EventHandler changed)
        {
            _password.EnabledChanged -= changed;
            _password.TextChanged -= changed;
            _callsign.EnabledChanged -= changed;
            _callsign.TextChanged -= changed;
            Window.VisibleChanged -= changed;
            _members.ServerChosen.RemoveEventHandler(_serverList, changed);
        }

        /// <summary>
        /// Names the local server entry, or adds one where the window itself puts it when it
        /// builds the list: before the two SweatBox entries, which it finds from the end.
        /// </summary>
        internal void ShowLocalEntry(string name)
        {
            var entries = Entries;
            var index = LocalIndex;
            var selected = Selected;
            if (index >= 0 && index < entries.Count)
            {
                entries[index] = name;
                if (selected == index)
                {
                    // Chosen again so the list shows the new name.
                    Selected = index;
                }

                return;
            }

            var at = Math.Max(0, entries.Count - 2);
            entries.Insert(at, name);
            LocalIndex = at;
            if (selected >= at)
            {
                Selected = selected + 1;
            }
        }

        /// <summary>
        /// Undoes <see cref="ShowLocalEntry"/> from what the window holds now, which also covers
        /// a window that vatSys built while the entry was offered: the entry gets vatSys's own
        /// name back, or is removed when vatSys had no local server.
        /// </summary>
        internal void HideLocalEntry(string offeredName, string originalName, bool hadLocalServer)
        {
            var entries = Entries;
            var index = LocalIndex;
            if (index < 0 || index >= entries.Count || entries[index] != offeredName)
            {
                return;
            }

            var selected = Selected;
            if (hadLocalServer)
            {
                entries[index] = originalName;
                if (selected == index)
                {
                    Selected = index;
                }

                return;
            }

            entries.RemoveAt(index);
            LocalIndex = -1;
            if (selected == index)
            {
                // No server is picked, so the connect button stays off until one is.
                Selected = -1;
                _serverList.Text = string.Empty;
            }
            else if (selected > index)
            {
                Selected = selected - 1;
            }
        }

        private void SetEnabled(bool enabled)
        {
            if (_callsign.Enabled != enabled)
            {
                _callsign.Enabled = enabled;
            }

            if (_password.Enabled != enabled)
            {
                _password.Enabled = enabled;
            }
        }
    }
}
