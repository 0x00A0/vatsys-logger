// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;

namespace VatsysLogger.Core
{
    /// <summary>
    /// Holds one copy of the login vatSys keeps and saves, taken before a playback login, and
    /// says when to write it back: when a playback connection ends and when playback stops.
    /// The copy itself stays with the caller; this class only holds what writes it back. Safe
    /// to call from any thread.
    /// </summary>
    internal sealed class SavedLoginCopy
    {
        private readonly object _gate = new object();
        private Action _writeBack;

        /// <summary>
        /// Playback is chosen in the connect window. Takes a copy unless one is held, or vatSys
        /// still holds a playback login, which is not the controller's to keep.
        /// </summary>
        /// <param name="onPlayback">Whether vatSys's current server makes a playback connection.</param>
        /// <param name="copy">Copies the saved login and returns what writes it back.</param>
        public void PlaybackChosen(bool onPlayback, Func<Action> copy)
        {
            lock (_gate)
            {
                if (_writeBack == null && !onPlayback)
                {
                    _writeBack = copy();
                }
            }
        }

        /// <summary>
        /// Another server is chosen. Nothing was saved from a playback login, so the copy is
        /// dropped, unless vatSys still holds a playback login that has not been written back.
        /// </summary>
        public void OtherServerChosen(bool onPlayback)
        {
            lock (_gate)
            {
                if (!onPlayback)
                {
                    _writeBack = null;
                }
            }
        }

        /// <summary>
        /// A connection ended. When it was a playback, the copy is written back and kept for the
        /// next playback: after the write-back vatSys holds exactly the copied values, and a new
        /// copy taken while the fields are locked would hold the range and controller info vatSys
        /// works out from the recorded callsign instead of the controller's.
        /// </summary>
        public void ConnectionEnded(bool wasPlayback)
        {
            if (!wasPlayback)
            {
                return;
            }

            lock (_gate)
            {
                _writeBack?.Invoke();
            }
        }

        /// <summary>Playback stops: the copy, if one is held, is written back once and dropped.</summary>
        public void PlaybackStopped()
        {
            // Under the gate, so no new copy is taken while the old one is half written back.
            lock (_gate)
            {
                var writeBack = _writeBack;
                _writeBack = null;
                writeBack?.Invoke();
            }
        }
    }
}
