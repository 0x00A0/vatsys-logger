// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using vatsys;
using VatsysLogger.Core;
using static VatsysLogger.Internals.TypedMember;

namespace VatsysLogger.Internals
{
    /// <summary>
    /// Has vatSys show a <see cref="PlaybackMessage"/>. The public API has no call for either kind.
    /// <list type="bullet">
    /// <item>A message of the recorded controller is sent again through the non-public
    /// <c>Network.SendTextMessage</c>, <c>Network.SendATCMessage</c> and
    /// <c>Network.SendRadioMessage</c>: vatSys puts it in its message windows as sent and writes
    /// the packet to its connection. The caller shows messages only while vatSys is on a
    /// playback connection, where the packet goes to the playback server and no further.</item>
    /// <item>A message received on radio frequencies is added the way vatSys adds one it
    /// listens to: to the non-public list <c>Network.radioMessages</c> under
    /// <c>Network.netLock</c>, then the event <c>Network.NewRadioMessage</c> is raised.</item>
    /// </list>
    /// </summary>
    internal static class PlaybackMessageDisplay
    {
        /// <summary>The call that shows a message, or null when a member is missing or has another shape.</summary>
        public static Action<PlaybackMessage> Resolve()
        {
            var instance = VatsysInternals.NetworkInstance;
            var toCallsign = Find("SendTextMessage", typeof(string), typeof(string));
            var toControllers = Find("SendATCMessage", typeof(string));
            var onFrequencies = Find("SendRadioMessage", typeof(IList<int>), typeof(string), typeof(string), typeof(bool), typeof(RadioMessage), typeof(bool), typeof(bool));
            var heard = Field(typeof(Network).GetField("radioMessages", HiddenInstance), typeof(List<RadioMessage>));
            var heardLock = typeof(Network).GetField("netLock", HiddenStatic);
            var heardEvent = typeof(Network).GetField("NewRadioMessage", HiddenStatic);
            if (instance == null || toCallsign == null || toControllers == null || onFrequencies == null || heard == null
                || heardLock == null || heardLock.FieldType != typeof(object)
                || heardEvent == null || heardEvent.FieldType != typeof(EventHandler<RadioMessageEventArgs>))
            {
                return null;
            }

            return message =>
            {
                var network = instance.GetValue(null);
                if (network == null)
                {
                    return;
                }

                switch (message.Kind)
                {
                    case PlaybackMessageKind.Private:
                        toCallsign.Invoke(network, new object[] { message.To, message.Text });
                        break;
                    case PlaybackMessageKind.AllControllers:
                        toControllers.Invoke(network, new object[] { message.Text });
                        break;
                    case PlaybackMessageKind.Frequency when message.From == null:
                        // To no callsign: the recorded text already starts with the one it was for.
                        onFrequencies.Invoke(network, new object[] { message.Frequencies.ToList(), string.Empty, message.Text, false, null, false, false });
                        break;
                    default:
                        // The text as vatSys keeps one it hears: trimmed, in capitals.
                        var radio = new RadioMessage(message.From, string.Empty, message.Frequencies.ToList(), message.Text.Trim().ToUpperInvariant(), false, false, false, null);
                        lock (heardLock.GetValue(null))
                        {
                            ((List<RadioMessage>)heard.GetValue(network)).Add(radio);
                        }

                        ((EventHandler<RadioMessageEventArgs>)heardEvent.GetValue(null))?.Invoke(null, new RadioMessageEventArgs(radio));
                        break;
                }
            };
        }

        private static MethodInfo Find(string name, params Type[] parameters)
        {
            return Method(typeof(Network).GetMethod(name, HiddenInstance, null, parameters, null), typeof(void));
        }
    }
}
