// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;

namespace VatsysLogger.Core
{
    /// <summary>A frequency a voice frame was on, and how well it was received there.</summary>
    internal struct VoiceFrequency
    {
        public VoiceFrequency(uint hertz, float distanceRatio)
        {
            Hertz = hertz;
            DistanceRatio = distanceRatio;
        }

        public uint Hertz { get; }

        /// <summary>As the voice network gave it: 1 is a clean signal, smaller is weaker.</summary>
        public float DistanceRatio { get; }

        /// <summary>
        /// What is kept of the frequencies one voice frame was heard on: each frequency once,
        /// with its best signal, in the order first seen. The ATIS monitor's frequency is left
        /// out, so a frame heard only there keeps nothing.
        /// </summary>
        public static IReadOnlyList<VoiceFrequency> Kept(IEnumerable<VoiceFrequency> heard, uint? atisMonitorHertz)
        {
            var kept = new List<VoiceFrequency>();
            foreach (var frequency in heard)
            {
                if (frequency.Hertz == atisMonitorHertz)
                {
                    continue;
                }

                var index = kept.FindIndex(k => k.Hertz == frequency.Hertz);
                if (index < 0)
                {
                    kept.Add(frequency);
                }
                else if (frequency.DistanceRatio > kept[index].DistanceRatio)
                {
                    kept[index] = frequency;
                }
            }

            return kept;
        }
    }

    /// <summary>One voice frame of a recording's audio with the UTC time it was seen.</summary>
    internal sealed class VoiceFrame
    {
        public VoiceFrame(
            DateTime time,
            PacketDirection direction,
            string callsign,
            uint sequenceCounter,
            bool isLast,
            IReadOnlyList<VoiceFrequency> frequencies,
            byte[] opus)
        {
            Time = time;
            Direction = direction;
            Callsign = callsign;
            SequenceCounter = sequenceCounter;
            IsLast = isLast;
            Frequencies = frequencies;
            Opus = opus;
        }

        public DateTime Time { get; }

        /// <summary>Sent when the recorded controller transmitted it, received otherwise.</summary>
        public PacketDirection Direction { get; }

        /// <summary>The callsign that spoke.</summary>
        public string Callsign { get; }

        /// <summary>The speaker's own count of its frames, as the voice network carried it.</summary>
        public uint SequenceCounter { get; }

        /// <summary>Whether this frame ends a transmission.</summary>
        public bool IsLast { get; }

        /// <summary>One or more.</summary>
        public IReadOnlyList<VoiceFrequency> Frequencies { get; }

        /// <summary>The encoded voice, exactly as it was seen.</summary>
        public byte[] Opus { get; }
    }
}
