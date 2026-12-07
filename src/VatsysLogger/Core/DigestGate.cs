// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;

namespace VatsysLogger.Core
{
    /// <summary>
    /// Holds repeated operations until vatSys has read the packets sent before them. After a
    /// jump vatSys needs many seconds to read what became due at once, and an operation done
    /// before that finds no record or an old state. vatSys answers a capabilities query when it
    /// reads it, so the query goes out after the packets and its answer lets the operations go.
    /// Not thread-safe: the caller serialises calls.
    /// </summary>
    internal sealed class DigestGate
    {
        private const string Server = "SERVER";
        private const string Query = "CAPS";

        private readonly string _controller;
        private readonly Queue<IReadOnlyList<RepeatedOperation>> _held = new Queue<IReadOnlyList<RepeatedOperation>>();

        /// <param name="controller">The callsign the client is logged in with.</param>
        public DigestGate(string controller)
        {
            _controller = controller;
        }

        /// <summary>Holds the operations and gives the packet to send after the packets due with them.</summary>
        public string Hold(IReadOnlyList<RepeatedOperation> operations)
        {
            _held.Enqueue(operations);
            return "$CQ" + Server + ":" + _controller + ":" + Query;
        }

        /// <summary>
        /// The operations a packet from the client lets go: the longest held ones when the
        /// packet is <c>$CR&lt;me&gt;:SERVER:CAPS:...</c>, otherwise none.
        /// </summary>
        public IReadOnlyList<RepeatedOperation> Release(string packet)
        {
            var fields = new PacketFields(packet);
            var isAnswer = fields.Type == "$CR" && fields.Sender == _controller && fields.Count > 2
                && fields[1] == Server && fields[2] == Query;
            return isAnswer && _held.Count > 0 ? _held.Dequeue() : Array.Empty<RepeatedOperation>();
        }
    }
}
