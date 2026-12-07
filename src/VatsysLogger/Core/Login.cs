// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Globalization;

namespace VatsysLogger.Core
{
    /// <summary>
    /// The controller's own login packet:
    /// <c>#AA&lt;callsign&gt;:SERVER:&lt;name&gt;:&lt;cid&gt;:&lt;password or token&gt;:&lt;rating&gt;:&lt;protocol&gt;</c>.
    /// On a VATSIM server the credential field holds a token, elsewhere the password in clear.
    /// </summary>
    internal static class Login
    {
        private const string Prefix = "#AA";
        private const string Redacted = "[REDACTED]";

        /// <summary>True for a login the recorded controller's client sent.</summary>
        public static bool IsOwnLogin(PacketDirection direction, string packet)
        {
            return direction == PacketDirection.Sent && packet.StartsWith(Prefix, StringComparison.Ordinal);
        }

        /// <summary>A classic-protocol login with its password already redacted.</summary>
        public static string Classic(string callsign, string realName, string cid, int rating)
        {
            const int classicProtocol = 9;
            return Prefix + callsign + ":SERVER:" + realName + ":" + cid + ":" + Redacted + ":"
                + rating.ToString(CultureInfo.InvariantCulture) + ":"
                + classicProtocol.ToString(CultureInfo.InvariantCulture);
        }

        public static string Callsign(string login)
        {
            var end = login.IndexOf(':');
            return end < 0 ? login.Substring(Prefix.Length) : login.Substring(Prefix.Length, end - Prefix.Length);
        }

        /// <summary>
        /// Replaces the password or token with <c>[REDACTED]</c>. vatSys strips colons from the
        /// callsign, name and CID but not from the password, so the credential is whatever lies
        /// between the fourth colon and the second-last one. A login without the two trailing
        /// fields keeps nothing after the CID.
        /// </summary>
        public static string Redact(string login)
        {
            var start = 0;
            for (var i = 0; i < 4; i++)
            {
                start = login.IndexOf(':', start) + 1;
                if (start == 0)
                {
                    return login;
                }
            }

            var end = login.LastIndexOf(':');
            end = end >= start ? login.LastIndexOf(':', end - 1) : -1;
            var tail = end >= start ? login.Substring(end) : string.Empty;
            return login.Substring(0, start) + Redacted + tail;
        }
    }
}
