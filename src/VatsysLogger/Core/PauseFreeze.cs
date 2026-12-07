// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;

namespace VatsysLogger.Core
{
    /// <summary>
    /// vatSys runs on the computer's clock: it removes an aircraft that sent no position for
    /// 30 s and a controller that sent none for 60 s, coasts a track after 5 s without one, and
    /// measures speed over the time between two positions. A paused playback sends nothing, so
    /// to vatSys everyone has gone. This keeps the times of the pauses, so that the checks can be
    /// held while paused and the paused time can be taken out of what vatSys measures.
    /// </summary>
    internal sealed class PauseFreeze
    {
        /// <summary>
        /// How long after a pause ends the checks stay held: by then every aircraft and
        /// controller still there has sent a position again.
        /// </summary>
        public static readonly TimeSpan Settle = TimeSpan.FromSeconds(20);

        /// <summary>Two positions are seconds apart, so only the latest pauses can lie between them.</summary>
        private const int MostPauses = 8;

        private readonly object _gate = new object();
        private readonly List<Tuple<DateTime, DateTime>> _pauses = new List<Tuple<DateTime, DateTime>>();
        private DateTime? _pausedAt;

        /// <summary>Playback is paused.</summary>
        public bool IsPaused
        {
            get
            {
                lock (_gate)
                {
                    return _pausedAt.HasValue;
                }
            }
        }

        /// <summary>Notes that playback is paused or runs, at <paramref name="now"/> on the computer's clock.</summary>
        public void SetPaused(bool paused, DateTime now)
        {
            lock (_gate)
            {
                if (paused == _pausedAt.HasValue)
                {
                    return;
                }

                if (paused)
                {
                    _pausedAt = now;
                    return;
                }

                _pauses.Add(Tuple.Create(_pausedAt.Value, now));
                _pausedAt = null;
                if (_pauses.Count > MostPauses)
                {
                    _pauses.RemoveAt(0);
                }
            }
        }

        /// <summary>Forgets every pause; nothing is held afterwards.</summary>
        public void Clear()
        {
            lock (_gate)
            {
                _pauses.Clear();
                _pausedAt = null;
            }
        }

        /// <summary>The checks that remove aircraft and controllers are held: paused, or a pause ended less than <see cref="Settle"/> ago.</summary>
        public bool IsHeld(DateTime now)
        {
            lock (_gate)
            {
                return _pausedAt.HasValue || (_pauses.Count > 0 && now - _pauses[_pauses.Count - 1].Item2 < Settle);
            }
        }

        /// <summary>How much of the time from <paramref name="from"/> to <paramref name="to"/> playback was paused.</summary>
        public TimeSpan PausedBetween(DateTime from, DateTime to)
        {
            lock (_gate)
            {
                var paused = _pausedAt.HasValue ? Overlap(from, to, _pausedAt.Value, to) : TimeSpan.Zero;
                foreach (var pause in _pauses)
                {
                    paused += Overlap(from, to, pause.Item1, pause.Item2);
                }

                return paused;
            }
        }

        private static TimeSpan Overlap(DateTime from, DateTime to, DateTime start, DateTime end)
        {
            var first = from > start ? from : start;
            var last = to < end ? to : end;
            return last > first ? last - first : TimeSpan.Zero;
        }
    }
}
