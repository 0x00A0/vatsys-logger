// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

namespace VatsysLogger.Core
{
    /// <summary>Where the playback server listens and what the connect window calls it.</summary>
    internal static class PlaybackServerEndpoint
    {
        /// <summary>The server name the controller picks in the vatSys connect window.</summary>
        public const string Name = "Playback";

        /// <summary>
        /// vatSys itself and other local tools already hold <c>0.0.0.0:6809</c> and
        /// <c>127.0.0.1:6809</c>; a bind on this address coexists with both.
        /// </summary>
        public const string Address = "127.0.0.2";

        /// <summary>vatSys always connects to this port on its local server entry.</summary>
        public const int Port = 6809;

        /// <summary>
        /// The fixed value the connect window's password field holds while Playback is chosen,
        /// so the controller's real password is never sent to the playback server.
        /// </summary>
        public const string Password = "playback";

        /// <summary>
        /// Whether a connection to this server address is a playback: the address is the playback
        /// address and the plugin is offering Playback (a recording is selected and its server
        /// runs). A profile whose own local server has the same address is not a playback while
        /// no recording is selected.
        /// </summary>
        public static bool IsPlaybackConnection(string serverAddress, bool playbackOffered)
        {
            return playbackOffered && serverAddress == Address;
        }
    }
}
