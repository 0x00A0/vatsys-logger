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
        /// <summary>The address vatSys sends shared controller state to.</summary>
        public const string AllControllers = "@94835";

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

        /// <summary>Whether the field at <paramref name="index"/> is there and not empty.</summary>
        public bool Has(int index)
        {
            return _fields.Length > index && _fields[index].Length > 0;
        }

        /// <summary>
        /// Whether this is <c>$CQ&lt;sender&gt;:@94835:&lt;kind&gt;:&lt;aircraft&gt;</c>, shared
        /// state about an aircraft to all controllers.
        /// </summary>
        public bool IsSharedState => Type == "$CQ" && Has(3) && _fields[1] == AllControllers;
    }
}
