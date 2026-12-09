// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace VatsysLogger.Core
{
    /// <summary>
    /// The recording file layout. Each record is a header line
    /// <c>[yyyy-MM-dd HH:mm:ss.fff TX|RX]</c> (UTC) followed by the packet line.
    /// </summary>
    internal static class RecordingFormat
    {
        private const string TimeFormat = "yyyy-MM-dd HH:mm:ss.fff";
        private const string NewLine = "\r\n";

        /// <summary>The text of one record, ending with a line terminator.</summary>
        public static string Write(RecordedPacket packet)
        {
            return WriteHeader(packet.Time, packet.Direction) + NewLine + packet.Packet + NewLine;
        }

        /// <summary>The header <c>[yyyy-MM-dd HH:mm:ss.fff TX|RX]</c>. An audio file uses the same one.</summary>
        public static string WriteHeader(DateTime time, PacketDirection direction)
        {
            return "[" + time.ToString(TimeFormat, CultureInfo.InvariantCulture) + " "
                + (direction == PacketDirection.Sent ? "TX" : "RX") + "]";
        }

        /// <summary>
        /// Reads the records of a recording file's text. A record cut short at the end of the
        /// text is left out. Returns false, with no records, when the text is not a recording.
        /// </summary>
        public static bool TryRead(string text, out IReadOnlyList<RecordedPacket> packets)
        {
            packets = Array.Empty<RecordedPacket>();
            var result = new List<RecordedPacket>();
            // A file that passed through a tool that rewrote its line endings still reads.
            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length - 1; i++)
            {
                lines[i] = lines[i].TrimEnd('\r');
            }

            // The text after the last terminator is a line a crash cut short; it never counts.
            var completeLines = lines.Length - 1;
            for (var i = 0; i + 1 < completeLines; i += 2)
            {
                if (!TryReadHeader(lines[i], out var time, out var direction))
                {
                    return false;
                }

                result.Add(new RecordedPacket(time, direction, lines[i + 1]));
            }

            if (result.Count == 0)
            {
                return false;
            }

            packets = result;
            return true;
        }

        /// <summary>
        /// The callsign in the first login (<c>#AA</c>) the client sent, or null when it sent none.
        /// </summary>
        public static string RecordedControllerCallsign(IEnumerable<RecordedPacket> packets)
        {
            foreach (var packet in packets)
            {
                if (Login.IsOwnLogin(packet.Direction, packet.Packet))
                {
                    return Login.Callsign(packet.Packet);
                }
            }

            return null;
        }

        /// <summary>
        /// Playback time from the first record to the latest one. The latest is not always the
        /// last: the system clock may have been set back while recording.
        /// </summary>
        public static TimeSpan Length(IReadOnlyList<RecordedPacket> recording)
        {
            var latest = recording[0].Time;
            foreach (var packet in recording)
            {
                if (packet.Time > latest)
                {
                    latest = packet.Time;
                }
            }

            return latest - recording[0].Time;
        }

        /// <summary>
        /// The file name for a recording: <c>yyyyMMdd_HHmm_&lt;callsign&gt;.txt</c> from the UTC time of
        /// its first record, with <c>_2</c>, <c>_3</c> and so on added when the name is taken.
        /// </summary>
        public static string FileName(DateTime firstRecordTime, string callsign, Func<string, bool> isTaken)
        {
            // A callsign comes from the network; keep only what is safe in a file name.
            var safeCallsign = new char[callsign.Length];
            for (var i = 0; i < callsign.Length; i++)
            {
                var c = callsign[i];
                safeCallsign[i] = char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.' ? c : '_';
            }

            var stem = firstRecordTime.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture)
                + "_" + new string(safeCallsign);
            var name = stem + ".txt";
            for (var suffix = 2; isTaken(name); suffix++)
            {
                name = stem + "_" + suffix.ToString(CultureInfo.InvariantCulture) + ".txt";
            }

            return name;
        }

        /// <summary>The number of characters in a header.</summary>
        public const int HeaderLength = 28;

        public static bool TryReadHeader(string header, out DateTime time, out PacketDirection direction)
        {
            time = default;
            direction = default;

            // "[" + time + " " + "TX" + "]"
            if (header.Length != HeaderLength || header[0] != '[' || header[header.Length - 1] != ']'
                || header[TimeFormat.Length + 1] != ' ')
            {
                return false;
            }

            switch (header.Substring(TimeFormat.Length + 2, 2))
            {
                case "TX":
                    direction = PacketDirection.Sent;
                    break;
                case "RX":
                    direction = PacketDirection.Received;
                    break;
                default:
                    return false;
            }

            return DateTime.TryParseExact(
                header.Substring(1, TimeFormat.Length),
                TimeFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out time);
        }
    }
}
