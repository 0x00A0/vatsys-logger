// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

namespace VatsysLogger.Core
{
    /// <summary>
    /// A packet split at its colons, with the first field split again into the three-character
    /// packet type and the sender's callsign.
    /// </summary>
    internal sealed class PacketFields
    {
        private readonly string[] _fields;

        public PacketFields(string packet)
        {
            _fields = (packet ?? string.Empty).Split(':');
            var first = _fields[0];
            Type = first.Length < 3 ? first : first.Substring(0, 3);
            Sender = first.Length < 3 ? string.Empty : first.Substring(3);
        }

        /// <summary>The packet type, such as <c>$CQ</c> or <c>#TM</c>.</summary>
        public string Type { get; }

        public string Sender { get; }

        /// <summary>How many fields there are, the first included.</summary>
        public int Count => _fields.Length;

        public string this[int index] => _fields[index];
    }
}
