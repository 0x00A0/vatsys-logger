// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System.Globalization;

namespace VatsysLogger.Core
{
    /// <summary>
    /// A cleared level as vatSys sends it in <c>TA</c>, read into the two levels vatSys stores.
    /// The levels are the recorded numbers: never converted between feet and metres, never
    /// rounded. The recorded forms are:
    /// <list type="bullet">
    /// <item><c>0</c>: the requested level.</item>
    /// <item><c>-1</c>: no cleared level.</item>
    /// <item>a positive number: that level.</item>
    /// <item><c>(lower &lt;&lt; 32) + upper</c>: a block from lower to upper.</item>
    /// </list>
    /// </summary>
    internal sealed class ClearedLevel
    {
        /// <summary>What vatSys stores for no level.</summary>
        public const int None = -1;

        private ClearedLevel(bool isRequestedLevel, int lower, int upper)
        {
            IsRequestedLevel = isRequestedLevel;
            Lower = lower;
            Upper = upper;
        }

        /// <summary>The cleared level is the flight's requested level, whatever it is then.</summary>
        public bool IsRequestedLevel { get; }

        /// <summary>The lower level of a block, or -1.</summary>
        public int Lower { get; }

        /// <summary>The level, or the upper level of a block; -1 for none and for the requested level.</summary>
        public int Upper { get; }

        /// <summary>The upper level to set on a record whose requested level is <paramref name="requestedLevel"/>.</summary>
        public int UpperOn(int requestedLevel)
        {
            return IsRequestedLevel ? requestedLevel : Upper;
        }

        /// <summary>
        /// The cleared level a recorded <c>TA</c> value stands for, or null when the value is
        /// none of the forms vatSys sends. A block whose lower level is above its upper level is
        /// not one vatSys sends.
        /// </summary>
        public static ClearedLevel Parse(string recorded)
        {
            if (!long.TryParse(recorded, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
            {
                return null;
            }

            if (value == 0)
            {
                return new ClearedLevel(true, None, None);
            }

            if (value == None || (value > 0 && value <= int.MaxValue))
            {
                return new ClearedLevel(false, None, (int)value);
            }

            if (value > int.MaxValue)
            {
                // Undoes vatSys's block encoding; the two halves are the levels as stored.
                var lower = value >> 32;
                var upper = value & 0xFFFFFFFFL;
                if (lower <= upper && upper <= int.MaxValue)
                {
                    return new ClearedLevel(false, (int)lower, (int)upper);
                }
            }

            return null;
        }

        /// <summary>Whether a flight data record holds exactly this cleared level.</summary>
        public bool IsSetOn(FdrStatus record)
        {
            return record.ClearedLower == Lower && record.ClearedUpper == UpperOn(record.RequestedLevel);
        }
    }
}
