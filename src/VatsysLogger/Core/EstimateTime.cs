// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Globalization;

namespace VatsysLogger.Core
{
    /// <summary>
    /// The time in an estimate, <c>$CQ&lt;from&gt;:&lt;to&gt;:EST:&lt;aircraft&gt;:&lt;point&gt;:&lt;index&gt;:&lt;type&gt;:&lt;time&gt;</c>.
    /// It is a UTC date and time, and vatSys compares the times it works out from it with its
    /// own clock: a flight whose last point lies more than ten minutes back and that has no
    /// track is finished. A recording is played later than it was made, so the times are moved
    /// by as much as the clock has moved on since.
    /// </summary>
    internal static class EstimateTime
    {
        private const int Time = 7;

        // What vatSys writes: seven fractional digits, trailing zeros left out.
        private const string Format = "yyyy-MM-ddTHH:mm:ss.FFFFFFFZ";

        /// <summary>
        /// The packet with its estimate time moved by <paramref name="offset"/>; any packet that
        /// is no estimate, has no time or a time that cannot be read comes back unchanged.
        /// </summary>
        public static string Shift(string packet, TimeSpan offset)
        {
            var fields = new PacketFields(packet);
            if (fields.Type != "$CQ" || !fields.Has(Time) || fields[2] != "EST")
            {
                return packet;
            }

            // The time has colons of its own, so it is everything after the seventh.
            var start = 0;
            for (var colon = 0; colon < Time; colon++)
            {
                start = packet.IndexOf(':', start) + 1;
            }

            var read = DateTime.TryParse(
                packet.Substring(start),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var time);
            return read
                ? packet.Substring(0, start) + (time + offset).ToString(Format, CultureInfo.InvariantCulture)
                : packet;
        }
    }
}
