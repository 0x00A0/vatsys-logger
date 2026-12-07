// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using VatsysLogger.Internals;

namespace VatsysLogger
{
    /// <summary>
    /// What playback changes in vatSys besides sending packets: the patches for speed, alerts,
    /// pause and the clock, and the PAUSED banner. Each patch may be missing on a vatSys the plugin cannot
    /// patch. Everything is off whenever vatSys is not on a playback connection.
    /// </summary>
    internal sealed class PlaybackEffects : IDisposable
    {
        private readonly PlaybackSpeedPatch _speed;
        private readonly AlertSuppressionPatch _alerts;
        private readonly PauseFreezePatch _pause;
        private readonly PlaybackClockPatch _clock;
        private readonly PausedBanner _banner = new PausedBanner();

        public PlaybackEffects()
        {
            VatsysInternals.PlaybackSpeed.TryGet(out _speed);
            VatsysInternals.AlertSuppression.TryGet(out _alerts);
            VatsysInternals.PauseFreeze.TryGet(out _pause);
            VatsysInternals.PlaybackClock.TryGet(out _clock);
        }

        /// <summary>False when playback can run at 1x only.</summary>
        public bool CanChangeSpeed => _speed != null;

        public bool CanSuppressAlerts => _alerts != null;

        /// <summary>
        /// Brings vatSys in line with the playback. Call on the UI thread.
        /// <paramref name="recordedNow"/> gives the recorded time of the playback position and
        /// is called on vatSys's threads.
        /// </summary>
        public void Apply(bool onPlayback, int speed, bool suppressAlerts, bool paused, Func<DateTime> recordedNow)
        {
            _clock?.SetSource(onPlayback ? recordedNow : null);
            _speed?.SetSpeed(onPlayback ? speed : 1);
            _alerts?.SetSuppressed(onPlayback && suppressAlerts);
            _pause?.SetPaused(onPlayback, paused);
            _banner.SetShown(onPlayback && paused);
        }

        /// <summary>Puts vatSys back as it is without playback.</summary>
        public void Reset()
        {
            Apply(false, 1, false, false, null);
        }

        public void Dispose()
        {
            Reset();
            _banner.Dispose();
        }
    }
}
