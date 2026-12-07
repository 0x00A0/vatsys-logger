// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;

namespace VatsysLogger.Core
{
    /// <summary>
    /// vatSys works out a track's ground speed and vertical speed from two positions and the
    /// wall time between their arrival. Played at a speed above 1x the positions arrive that
    /// many times sooner, so both come out that many times too high. These put them right.
    /// </summary>
    internal static class SpeedCorrection
    {
        /// <summary>What vatSys stores when a track has no vertical speed.</summary>
        public const double NoVerticalSpeed = -9999.0;

        /// <summary>How often the network sends an aircraft's position to a controller.</summary>
        private static readonly TimeSpan PositionInterval = TimeSpan.FromSeconds(5);

        /// <summary>How many history points vatSys keeps for a track; older ones are not worth making.</summary>
        public const int MostHistoryPoints = 10;

        /// <summary>
        /// The time to measure ground speed up to: the wall time from <paramref name="previous"/>
        /// to <paramref name="arrival"/> made <paramref name="speed"/> times as long, which is
        /// the recorded time between the two positions.
        /// </summary>
        public static DateTime RecordedArrival(DateTime previous, DateTime arrival, int speed)
        {
            return previous + TimeSpan.FromTicks((arrival - previous).Ticks * speed);
        }

        /// <summary>
        /// vatSys keeps one history point per position it draws, and draws a track at most once
        /// in five seconds of wall time, so above 1x it skips recorded positions and its history
        /// points lie further apart, by one to <paramref name="speed"/> recorded positions. This
        /// is how many points are missing between two positions vatSys drew
        /// <paramref name="wallGap"/> apart: one per position interval of recorded time.
        /// </summary>
        public static int MissingHistoryPoints(TimeSpan wallGap, int speed)
        {
            var intervals = (int)Math.Round(wallGap.TotalSeconds * speed / PositionInterval.TotalSeconds);
            return Math.Max(0, intervals - 1);
        }

        /// <summary>
        /// Point <paramref name="step"/> of <paramref name="missing"/> points that fill the gap
        /// between two positions, as one coordinate on the straight line
        /// <paramref name="from"/> to <paramref name="to"/>.
        /// </summary>
        public static double HistoryFill(double from, double to, int step, int missing)
        {
            return from + ((to - from) * step / (missing + 1));
        }

        /// <summary>The vertical speed over recorded time, from the one vatSys measured over wall time.</summary>
        public static double RecordedVerticalSpeed(double measured, int speed)
        {
            return measured == NoVerticalSpeed ? measured : measured / speed;
        }
    }
}
