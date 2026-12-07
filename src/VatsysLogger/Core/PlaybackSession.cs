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
    /// send to the client and the recorded controller's repeated operations. Packets carry no
    /// line terminator. The clock is playback time since the first record, not wall time.
    /// Not thread-safe: the caller serialises calls.
    /// </summary>
    internal sealed class PlaybackSession
    {
        private const string Capabilities = "ATCINFO=1:SECPOS=1:ICAOEQ=1:FASTPOS=1";

        private readonly IReadOnlyList<RecordedPacket> _recording;
        private readonly DateTime _recordingStart;
        private readonly string _recordedController;
        private readonly string _serverAddress;
        private readonly Dictionary<string, string> _flightPlans = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private int _next;

        /// <param name="serverAddress">The address the client connected to, given in answer to its IP query.</param>
        public PlaybackSession(IReadOnlyList<RecordedPacket> recording, string serverAddress)
        {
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
        /// other sent records are never sent.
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

            var position = _recordingStart + elapsed;
            for (; _next < _recording.Count && _recording[_next].Time <= position; _next++)
            {
                var packet = _recording[_next].Packet;
                if (_recording[_next].Direction == PacketDirection.Sent)
                {
                    var sent = SentPacket.Read(packet, _recordedController);
                    if (sent.Operation != null)
                    {
                        dueOperations.Add(sent.Operation);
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

                due.Add(packet);
            }

            return due;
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
    }
}
