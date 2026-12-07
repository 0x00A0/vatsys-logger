// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;

namespace VatsysLogger.Core
{
    /// <summary>
    /// Turns the raw data one connection sends and receives into the records of its recording.
    /// The recording starts at the controller's own login (<c>#AA</c>), whose password or token
    /// is replaced with <c>[REDACTED]</c>. Not thread-safe: the caller serialises calls.
    /// </summary>
    internal sealed class LiveRecording
    {
        private bool _started;

        /// <summary>
        /// The records to queue for one piece of raw data seen at <paramref name="time"/> (UTC).
        /// The network library hands over whole packets with their terminator, normally one at a
        /// time; raw data holding several packets still gives one record per packet.
        /// </summary>
        public IReadOnlyList<RecordedPacket> Add(DateTime time, PacketDirection direction, string rawData)
        {
            var records = new List<RecordedPacket>();
            foreach (var line in rawData.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var packet = line;
                if (Login.IsOwnLogin(direction, packet))
                {
                    _started = true;
                    packet = Login.Redact(packet);
                }

                if (_started)
                {
                    records.Add(new RecordedPacket(time, direction, packet));
                }
            }

            return records;
        }

        /// <summary>
        /// The login record for a connection whose login was sent before recording could start.
        /// vatSys does this on its local server entry: it sends a classic login the moment the
        /// connection opens. The record is written from the same fields vatSys used, with the
        /// password already redacted. Call before any raw data is added.
        /// </summary>
        public RecordedPacket AddMissedLogin(DateTime time, string callsign, string realName, string cid, int rating)
        {
            _started = true;
            return new RecordedPacket(time, PacketDirection.Sent, Login.Classic(callsign, realName, cid, rating));
        }
    }
}
