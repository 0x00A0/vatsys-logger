// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;

namespace VatsysLogger.Core
{
    /// <summary>What the connect window's callsign, password and controller-info fields hold.</summary>
    internal sealed class LoginFields
    {
        /// <param name="controllerInfo">The controller-info text; null leaves that field as vatSys fills it.</param>
        public LoginFields(string callsign, string password, string controllerInfo)
        {
            Callsign = callsign;
            Password = password;
            ControllerInfo = controllerInfo;
        }

        public string Callsign { get; }

        public string Password { get; }

        public string ControllerInfo { get; }
    }

    /// <summary>
    /// Decides what the connect window's login fields hold while a recording is selected. With
    /// Playback chosen they hold the recorded controller's callsign and the fixed password and
    /// are locked; when the lock ends they get back what the controller had there, and the
    /// server list gets back the server the controller had chosen before Playback.
    /// </summary>
    internal sealed class LoginFieldLock
    {
        private readonly string _recordedCallsign;
        private string _lastServer;

        public LoginFieldLock(string recordedCallsign)
        {
            _recordedCallsign = recordedCallsign;
        }

        /// <summary>Whether the fields are locked.</summary>
        public bool IsLocked => ControllersFields != null;

        /// <summary>What the controller had in the fields when the lock started; null when not locked.</summary>
        public LoginFields ControllersFields { get; private set; }

        /// <summary>The server the controller had chosen before Playback; null when there was none.</summary>
        public string ControllersServer { get; private set; }

        /// <summary>A server other than Playback is chosen, or none (null).</summary>
        public void ServerSeen(string serverName)
        {
            _lastServer = serverName;
        }

        /// <summary>
        /// Playback is chosen: returns what the fields must hold. The controller's values are read
        /// only when the lock starts; what vatSys puts into the fields later is not theirs.
        /// </summary>
        public LoginFields Lock(Func<LoginFields> readControllers)
        {
            if (ControllersFields == null)
            {
                ControllersFields = readControllers();
                ControllersServer = _lastServer;
            }

            return new LoginFields(_recordedCallsign, PlaybackServerEndpoint.Password, null);
        }

        /// <summary>The controller's values have been shown back: the lock is over.</summary>
        public void Unlocked()
        {
            ControllersFields = null;
            ControllersServer = null;
        }
    }
}
