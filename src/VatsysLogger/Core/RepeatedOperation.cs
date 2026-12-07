// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

namespace VatsysLogger.Core
{
    /// <summary>
    /// One operation the recorded controller performed (ADR-0001), recognised by
    /// <see cref="SentPacket"/>.
    /// </summary>
    internal abstract class RepeatedOperation
    {
        protected RepeatedOperation(string aircraft)
        {
            Aircraft = aircraft;
        }

        /// <summary>The aircraft's callsign.</summary>
        public string Aircraft { get; }
    }

    /// <summary>
    /// Activate: <c>$CQ&lt;me&gt;:@94835:EST:&lt;aircraft&gt;:&lt;point&gt;:&lt;index&gt;:&lt;type&gt;:&lt;time&gt;</c>
    /// with type 0 (estimate) or 2 (actual) and a time.
    /// </summary>
    internal sealed class ActivateOperation : RepeatedOperation
    {
        public ActivateOperation(string aircraft)
            : base(aircraft)
        {
        }
    }

    /// <summary>
    /// Accept or track: <c>$CQ&lt;me&gt;:@94835:IT:&lt;aircraft&gt;</c> (track) or
    /// <c>$HA&lt;me&gt;:&lt;from&gt;:&lt;aircraft&gt;</c> (accept).
    /// </summary>
    internal sealed class AcceptOrTrackOperation : RepeatedOperation
    {
        public AcceptOrTrackOperation(string aircraft)
            : base(aircraft)
        {
        }
    }

    /// <summary>Hand off: <c>$HO&lt;me&gt;:&lt;to&gt;:&lt;aircraft&gt;</c>.</summary>
    internal sealed class HandOffOperation : RepeatedOperation
    {
        public HandOffOperation(string aircraft, string controller)
            : base(aircraft)
        {
            Controller = controller;
        }

        /// <summary>The callsign of the controller the aircraft goes to.</summary>
        public string Controller { get; }
    }

    /// <summary>Drop: <c>$CQ&lt;me&gt;:@94835:DR:&lt;aircraft&gt;</c>, a hand off to none.</summary>
    internal sealed class DropOperation : RepeatedOperation
    {
        public DropOperation(string aircraft)
            : base(aircraft)
        {
        }
    }

    /// <summary>Cleared level: <c>$CQ&lt;me&gt;:@94835:TA:&lt;aircraft&gt;:&lt;value&gt;</c>.</summary>
    internal sealed class CflOperation : RepeatedOperation
    {
        public CflOperation(string aircraft, ClearedLevel level)
            : base(aircraft)
        {
            Level = level;
        }

        public ClearedLevel Level { get; }
    }
}
