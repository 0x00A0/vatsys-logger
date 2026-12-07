// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System.Globalization;

namespace VatsysLogger.Core
{
    /// <summary>
    /// What playback does with one packet the recorded controller sent: repeat it as an
    /// operation, echo it back to vatSys, both for a route amendment, or neither. The packets are the ones vatSys itself
    /// sends. Echoed are the shared-state changes that are no operation, each checked against
    /// how vatSys handles it from its own callsign:
    /// <list type="bullet">
    /// <item><c>$CQ&lt;me&gt;:@94835:</c> <c>SC</c>, <c>BC</c>, <c>GD</c> or <c>FA</c>: label data, SSR code, global data, requested level.</item>
    /// <item><c>$CQ&lt;me&gt;:@94835:EST:</c> with a type that activates nothing: pilot estimate, finish, cancel.</item>
    /// <item><c>$AM&lt;me&gt;:SERVER:&lt;aircraft&gt;:...</c>: flight plan amendment, which vatSys takes for an aircraft not tracked by me.</item>
    /// <item><c>#PC&lt;me&gt;:&lt;to&gt;:CCP:</c> <c>SC</c>, <c>BC</c>, <c>GD</c> or <c>TA</c>: the same shared state sent to one controller.</item>
    /// </list>
    /// Not echoed: <c>HT</c> and <c>#PC ... IH</c>, because from vatSys's own callsign they make
    /// an online-controller entry with that callsign track the aircraft, and vatSys deletes the
    /// entry after 60 s without a position and releases its aircraft; <c>#TM ...:FP:</c>, which
    /// vatSys shows as a message from itself; the other <c>#PC</c> kinds, which vatSys ignores
    /// or which open voice lines; queries, answers and session packets; text messages, which
    /// vatSys sends again (<see cref="PlaybackMessage"/>).
    /// </summary>
    internal sealed class SentPacket
    {
        private static readonly SentPacket Neither = new SentPacket(null, false);
        private static readonly SentPacket Echoed = new SentPacket(null, true);

        private SentPacket(RepeatedOperation operation, bool isEchoed)
        {
            Operation = operation;
            IsEchoed = isEchoed;
        }

        /// <summary>The operation the packet stands for, or null.</summary>
        public RepeatedOperation Operation { get; }

        /// <summary>The packet is sent back to vatSys unchanged.</summary>
        public bool IsEchoed { get; }

        public static SentPacket Read(string packet, string recordedController)
        {
            var fields = new PacketFields(packet);
            if (fields.Sender != recordedController)
            {
                return Neither;
            }

            switch (fields.Type)
            {
                case "$HO":
                    return fields.Has(1) && fields.Has(2) ? Repeat(new HandOffOperation(fields[2], fields[1])) : Neither;
                case "$HA":
                    return fields.Has(2) ? Repeat(new AcceptOrTrackOperation(fields[2])) : Neither;
                case "$AM":
                    return fields.Has(2) && fields[1] == "SERVER" ? FromAmendment(fields) : Neither;
                case "$CQ":
                    return fields.IsSharedState ? FromSharedState(fields) : Neither;
                case "#PC":
                    return fields.Has(4) && fields[2] == "CCP" && (IsLabelState(fields[3]) || fields[3] == "TA") ? Echoed : Neither;
                default:
                    return Neither;
            }
        }

        private static SentPacket FromSharedState(PacketFields fields)
        {
            var aircraft = fields[3];
            switch (fields[2])
            {
                case "IT":
                    return Repeat(new AcceptOrTrackOperation(aircraft));
                case "DR":
                    return Repeat(new DropOperation(aircraft));
                case "TA":
                    var level = fields.Has(4) ? ClearedLevel.Parse(fields[4]) : null;
                    return level == null ? Neither : Repeat(new CflOperation(aircraft, level));
                case "EST":
                    // Types: 0 estimate, 1 pilot estimate, 2 actual, 3 finish; a cancelled
                    // estimate has no time. vatSys ignores an estimate without its type.
                    if (!fields.Has(6))
                    {
                        return Neither;
                    }

                    return fields.Has(7) && (fields[6] == "0" || fields[6] == "2") ? Repeat(new ActivateOperation(aircraft)) : Echoed;
                case "FA":
                    return Echoed;
                default:
                    return IsLabelState(fields[2]) ? Echoed : Neither;
            }
        }

        /// <summary>
        /// The amendment is echoed; with a route, the last of the eighteen fields vatSys sends,
        /// it is an operation too.
        /// </summary>
        private static SentPacket FromAmendment(PacketFields fields)
        {
            const int requestedLevel = 9;
            const int route = 17;
            if (fields.Count != route + 1 || !fields.Has(route))
            {
                return Echoed;
            }

            var level = int.TryParse(fields[requestedLevel], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : (int?)null;
            return new SentPacket(new AmendOperation(fields[2], fields[route], level), true);
        }

        /// <summary>Label data, SSR code and global data, which vatSys sets from any sender.</summary>
        private static bool IsLabelState(string kind)
        {
            return kind == "SC" || kind == "BC" || kind == "GD";
        }

        private static SentPacket Repeat(RepeatedOperation operation)
        {
            return new SentPacket(operation, false);
        }
    }
}
