// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;

namespace VatsysLogger.Core
{
    /// <summary>
    /// One playback of a recording to one client. The caller hands in the packets the client
    /// sends and advances the playback clock; the session gives back, in order, the packets to
    /// send to the client, the recorded controller's repeated operations and the text messages
    /// vatSys shows by a call (<see cref="TakeMessages"/>). Packets carry no
    /// line terminator. The clock is playback time since the first record, not wall time.
    /// <para>
    /// A hand off is only done in vatSys when the driver gets to it, which can be after the
    /// target's acceptance was due; vatSys ignores an acceptance of an aircraft it has not handed
    /// off yet. So the received packets that answer a hand off the session gave out
    /// (<see cref="HandOffOperation.IsAnsweredBy"/>) are held back until the caller reports that
    /// hand off finished (<see cref="Finished"/>), done or dropped, and then come first out of the
    /// next advance, in recorded order.
    /// </para>
    /// Not thread-safe: the caller serialises calls.
    /// </summary>
    internal sealed class PlaybackSession
    {
        private const string Capabilities = "ATCINFO=1:SECPOS=1:ICAOEQ=1:FASTPOS=1";

        private readonly IReadOnlyList<RecordedPacket> _recording;
        private readonly DateTime _recordingStart;
        private readonly string _recordedController;
        private readonly string _serverAddress;
        private readonly Func<DateTime> _utcNow;
        private readonly Dictionary<string, string> _flightPlans = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<PendingHandOff> _pendingHandOffs = new List<PendingHandOff>();
        private readonly List<string> _released = new List<string>();
        private readonly List<PlaybackMessage> _messages = new List<PlaybackMessage>();
        private int _next;

        /// <param name="serverAddress">The address the client connected to, given in answer to its IP query.</param>
        /// <param name="utcNow">
        /// The clock of the client. Estimates are sent with their times moved from the recorded
        /// time of the position to this clock (<see cref="EstimateTime"/>). Without it they are
        /// sent as recorded.
        /// </param>
        public PlaybackSession(IReadOnlyList<RecordedPacket> recording, string serverAddress, Func<DateTime> utcNow = null)
        {
            _utcNow = utcNow;
            _serverAddress = serverAddress;
            _recording = recording;
            _recordingStart = recording[0].Time;
            _recordedController = RecordingFormat.RecordedControllerCallsign(recording);
        }

        /// <summary>The client has logged in as the recorded controller.</summary>
        public bool IsLoggedIn { get; private set; }

        /// <summary>The client tried to log in as someone else; the caller closes the connection.</summary>
        public bool IsRefused { get; private set; }

        /// <summary>
        /// Playback has passed the last record. The connection stays open and the client is
        /// still answered.
        /// </summary>
        public bool IsFinished => _next >= _recording.Count;

        /// <summary>The packets to send in answer to one packet from the client.</summary>
        public IReadOnlyList<string> FromClient(string packet)
        {
            if (IsRefused)
            {
                return Array.Empty<string>();
            }

            if (Login.IsOwnLogin(PacketDirection.Sent, packet))
            {
                // Only the callsign is read; the password field is never kept.
                var callsign = Login.Callsign(packet);
                if (callsign == _recordedController)
                {
                    IsLoggedIn = true;
                    return Array.Empty<string>();
                }

                IsRefused = true;
                // vatSys shows the text and disconnects on error 002 (callsign invalid).
                return new[] { "$ERSERVER:" + callsign + ":002:" + callsign + ":This recording plays only to " + _recordedController };
            }

            if (!IsLoggedIn)
            {
                return Array.Empty<string>();
            }

            return AnswerServerQuery(packet);
        }

        /// <summary>
        /// Moves playback to <paramref name="elapsed"/> playback time after the first record and
        /// gives the packets that became due, in recorded order, and the repeated operations whose
        /// sent record became due, in recorded order. The caller sends the packets first, then
        /// performs the operations. The packets are the received records and, in their place
        /// among them, the sent records that are echoed (<see cref="SentPacket.IsEchoed"/>);
        /// other sent records are never sent. Packets released by <see cref="Finished"/> come first.
        /// </summary>
        public IReadOnlyList<string> AdvanceTo(TimeSpan elapsed, out IReadOnlyList<RepeatedOperation> operations)
        {
            var due = new List<string>();
            var dueOperations = new List<RepeatedOperation>();
            operations = dueOperations;
            if (!IsLoggedIn)
            {
                return due;
            }

            due.AddRange(_released);
            _released.Clear();
            var position = _recordingStart + elapsed;
            for (; _next < _recording.Count && _recording[_next].Time <= position; _next++)
            {
                var packet = _recording[_next].Packet;
                var message = PlaybackMessage.Read(packet, _recordedController);
                if (message != null)
                {
                    _messages.Add(message);
                    continue;
                }

                if (_recording[_next].Direction == PacketDirection.Sent)
                {
                    var sent = SentPacket.Read(packet, _recordedController);
                    if (sent.Operation != null)
                    {
                        dueOperations.Add(sent.Operation);
                        if (sent.Operation is HandOffOperation handOff)
                        {
                            _pendingHandOffs.Add(new PendingHandOff(handOff));
                        }
                    }
                    else if (sent.IsEchoed)
                    {
                        due.Add(packet);
                    }

                    continue;
                }

                var fields = new PacketFields(packet);
                if (IsWithheld(fields))
                {
                    continue;
                }

                if (fields.Type == "$FP")
                {
                    _flightPlans[fields.Sender] = packet;
                }

                var answered = _pendingHandOffs.Find(pending => pending.HandOff.IsAnsweredBy(fields));
                if (answered != null)
                {
                    answered.Held.Add(packet);
                    continue;
                }

                due.Add(packet);
            }

            if (_utcNow != null)
            {
                var later = _utcNow() - position;
                for (var i = 0; i < due.Count; i++)
                {
                    due[i] = EstimateTime.Shift(due[i], later);
                }
            }

            return due;
        }

        /// <summary>
        /// Takes the text messages (<see cref="PlaybackMessage"/>) whose record became due since
        /// the last call, in recorded order. The caller has vatSys show them.
        /// </summary>
        public IReadOnlyList<PlaybackMessage> TakeMessages()
        {
            var taken = _messages.ToArray();
            _messages.Clear();
            return taken;
        }

        /// <summary>
        /// The caller has finished these operations: done, dropped, superseded or cleared. The
        /// packets held back for a hand off among them come first out of the next advance.
        /// </summary>
        public void Finished(IEnumerable<RepeatedOperation> operations)
        {
            foreach (var operation in operations)
            {
                var pending = _pendingHandOffs.Find(p => p.HandOff == operation);
                if (pending != null)
                {
                    _pendingHandOffs.Remove(pending);
                    _released.AddRange(pending.Held);
                }
            }
        }

        /// <summary>
        /// Answers <c>$CQ&lt;me&gt;:SERVER:&lt;query&gt;[:&lt;argument&gt;]</c> for the queries vatSys
        /// needs at login. Every other packet gets no answer.
        /// </summary>
        private IReadOnlyList<string> AnswerServerQuery(string packet)
        {
            var fields = new PacketFields(packet);
            if (fields.Type != "$CQ" || fields.Count < 3 || fields[1] != "SERVER")
            {
                return Array.Empty<string>();
            }

            var me = fields.Sender;
            var answer = "$CRSERVER:" + me + ":" + fields[2] + ":";
            switch (fields[2])
            {
                case "ATC":
                    // Every controller in a recording was a valid controller at the time.
                    return new[] { answer + "Y:" + (fields.Count > 3 ? fields[3] : me) };
                case "IP":
                    return new[] { answer + _serverAddress };
                case "CAPS":
                    return new[] { answer + Capabilities };
                case "FP":
                    // The flight plan is sent as recorded, not as a query answer.
                    return fields.Count > 3 && _flightPlans.TryGetValue(fields[3], out var plan)
                        ? new[] { plan }
                        : Array.Empty<string>();
                default:
                    return Array.Empty<string>();
            }
        }

        /// <summary>
        /// Received packets that belong to the original connection and must not reach the client:
        /// <c>$DI</c> makes vatSys log in again, and <c>$ZC</c> asks for an auth response that
        /// vatSys has no state for on its local server entry, which crashes vatSys.
        /// </summary>
        private static bool IsWithheld(PacketFields packet)
        {
            return packet.Type == "$DI" || packet.Type == "$ZC";
        }

        /// <summary>A hand off given out and not reported finished, with the received packets that answer it.</summary>
        private sealed class PendingHandOff
        {
            public PendingHandOff(HandOffOperation handOff)
            {
                HandOff = handOff;
            }

            public HandOffOperation HandOff { get; }

            public List<string> Held { get; } = new List<string>();
        }
    }
}
