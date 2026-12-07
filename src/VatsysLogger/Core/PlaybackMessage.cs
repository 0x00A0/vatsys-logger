// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace VatsysLogger.Core
{
    /// <summary>Where a text message went.</summary>
    internal enum PlaybackMessageKind
    {
        /// <summary>To one callsign.</summary>
        Private,

        /// <summary>On radio frequencies.</summary>
        Frequency,

        /// <summary>To all controllers.</summary>
        AllControllers,
    }

    /// <summary>
    /// A text message that playback has vatSys show by a call, not by a packet:
    /// <list type="bullet">
    /// <item>One the recorded controller sent, <c>#TM&lt;me&gt;:&lt;to&gt;:&lt;text&gt;</c>. vatSys
    /// sends it again and so shows it as sent; an echo would show as a message received from
    /// the controller's own callsign. <c>#TM&lt;me&gt;:FP:</c> is not one: vatSys sends those
    /// itself to ask for and release squawk codes.</item>
    /// <item>One received on radio frequencies, <c>#TM&lt;from&gt;:@&lt;f&gt;&amp;@&lt;f&gt;:&lt;text&gt;</c>.
    /// vatSys drops such a packet unless it listens on one of the frequencies, and playback
    /// selects no frequency.</item>
    /// </list>
    /// </summary>
    internal sealed class PlaybackMessage
    {
        private const string Type = "#TM";
        private const string AllControllersAddress = "@49999";

        private PlaybackMessage(PlaybackMessageKind kind, string from, string to, IReadOnlyList<int> frequencies, string text)
        {
            Kind = kind;
            From = from;
            To = to;
            Frequencies = frequencies;
            Text = text;
        }

        public PlaybackMessageKind Kind { get; }

        /// <summary>The callsign a received message came from; null when the recorded controller sent it.</summary>
        public string From { get; }

        /// <summary>The callsign a private message went to; null for the other kinds.</summary>
        public string To { get; }

        /// <summary>The frequencies as on the wire (<c>@28300</c> is 28300); null for the other kinds.</summary>
        public IReadOnlyList<int> Frequencies { get; }

        public string Text { get; }

        /// <summary>The message in <paramref name="packet"/>, or null when playback leaves the packet as it is.</summary>
        public static PlaybackMessage Read(string packet, string recordedController)
        {
            if (packet == null || !packet.StartsWith(Type, StringComparison.Ordinal))
            {
                return null;
            }

            var toAt = packet.IndexOf(':') + 1;
            var textAt = toAt == 0 ? 0 : packet.IndexOf(':', toAt) + 1;
            if (toAt == Type.Length + 1 || textAt <= toAt + 1 || textAt == packet.Length)
            {
                return null;
            }

            var from = packet.Substring(Type.Length, toAt - 1 - Type.Length);
            var to = packet.Substring(toAt, textAt - 1 - toAt);
            var text = packet.Substring(textAt);
            var isSent = from == recordedController;
            if (to[0] == '@' && to != AllControllersAddress)
            {
                var frequencies = Frequency(to);
                return frequencies == null ? null : new PlaybackMessage(PlaybackMessageKind.Frequency, isSent ? null : from, null, frequencies, text);
            }

            if (!isSent || to == "FP")
            {
                return null;
            }

            return to == AllControllersAddress
                ? new PlaybackMessage(PlaybackMessageKind.AllControllers, null, null, null, text)
                : new PlaybackMessage(PlaybackMessageKind.Private, null, to, null, text);
        }

        /// <summary>The frequencies in <c>@28300&amp;@20350</c>, or null when it is not such an address.</summary>
        private static IReadOnlyList<int> Frequency(string address)
        {
            var frequencies = new List<int>();
            foreach (var one in address.Split('&'))
            {
                if (one.Length < 2 || one[0] != '@'
                    || !int.TryParse(one.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out var frequency))
                {
                    return null;
                }

                frequencies.Add(frequency);
            }

            return frequencies;
        }
    }
}
