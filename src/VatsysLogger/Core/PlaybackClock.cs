// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;

namespace VatsysLogger.Core
{
    /// <summary>
    /// The playback clock: the playback position (playback time since the first record) as a
    /// function of wall time, pause and speed. Wall time is any steadily increasing reading the
    /// caller passes in; the clock never reads a clock itself. The position never passes the
    /// last record. Not thread-safe: the caller serialises calls.
    /// </summary>
    internal sealed class PlaybackClock
    {
        // The position at _fromWall; while running, the clock runs on from there.
        private TimeSpan _fromPosition;
        private TimeSpan _fromWall;

        /// <param name="length">Playback time from the first record to the last.</param>
        public PlaybackClock(TimeSpan length)
        {
            Length = length;
        }

        /// <summary>Playback time from the first record to the last.</summary>
        public TimeSpan Length { get; }

        /// <summary><see cref="Start"/> has been called; the clock runs unless paused.</summary>
        public bool IsStarted { get; private set; }

        public bool IsPaused { get; private set; }

        /// <summary>How many times faster than recorded the clock runs.</summary>
        public int Speed { get; private set; } = 1;

        /// <summary>The playback position at wall time <paramref name="wall"/>.</summary>
        public TimeSpan PositionAt(TimeSpan wall)
        {
            if (!IsStarted || IsPaused)
            {
                return _fromPosition;
            }

            var position = _fromPosition + TimeSpan.FromTicks((wall - _fromWall).Ticks * Speed);
            return position < Length ? position : Length;
        }

        /// <summary>Runs the clock from the start position.</summary>
        public void Start(TimeSpan wall)
        {
            _fromWall = wall;
            IsStarted = true;
        }

        /// <summary>Stops the clock where it is. Does nothing before start.</summary>
        public void Pause(TimeSpan wall)
        {
            if (!IsStarted || IsPaused)
            {
                return;
            }

            RunFrom(wall);
            IsPaused = true;
        }

        /// <summary>Runs the clock on from where it was paused.</summary>
        public void Resume(TimeSpan wall)
        {
            if (!IsPaused)
            {
                return;
            }

            _fromWall = wall;
            IsPaused = false;
        }

        /// <summary>Changes the speed from the position at <paramref name="wall"/> on.</summary>
        public void SetSpeed(int speed, TimeSpan wall)
        {
            RunFrom(wall);
            Speed = speed;
        }

        /// <summary>
        /// Moves the position to <paramref name="target"/>; the clock runs on from there. Before
        /// start this sets where playback starts. Refused for a target outside the recording,
        /// and after start for a target earlier than the position: there is no rewind.
        /// </summary>
        public bool JumpTo(TimeSpan target, TimeSpan wall)
        {
            var earliest = IsStarted ? PositionAt(wall) : TimeSpan.Zero;
            if (target < earliest || target > Length)
            {
                return false;
            }

            _fromPosition = target;
            _fromWall = wall;
            return true;
        }

        /// <summary>Takes the position at <paramref name="wall"/> as the point to run on from.</summary>
        private void RunFrom(TimeSpan wall)
        {
            _fromPosition = PositionAt(wall);
            _fromWall = wall;
        }
    }
}
