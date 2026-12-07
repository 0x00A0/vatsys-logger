// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;

namespace VatsysLogger.Core
{
    /// <summary>Which way a packet travelled, seen from the recorded controller's client.</summary>
    internal enum PacketDirection
    {
        Sent,
        Received,
    }

    /// <summary>One packet of a recording with the UTC time it was seen.</summary>
    internal sealed class RecordedPacket
    {
        public RecordedPacket(DateTime time, PacketDirection direction, string packet)
        {
            Time = time;
            Direction = direction;
            Packet = packet;
        }

        public DateTime Time { get; }

        public PacketDirection Direction { get; }

        /// <summary>The packet without its line terminator.</summary>
        public string Packet { get; }
    }
}
