// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;

namespace VatsysLogger.Core
{
    /// <summary>
    /// One operation the recorded controller performed (ADR-0001), recognised by
    /// <see cref="SentPacket"/>, and how the driver repeats it: the record state that shows it
    /// done, the vatSys call the record needs next, and which later operations make it
    /// pointless.
    /// </summary>
    internal abstract class RepeatedOperation
    {
        protected RepeatedOperation(string aircraft)
        {
            Aircraft = aircraft;
        }

        /// <summary>The aircraft's callsign.</summary>
        public string Aircraft { get; }

        /// <summary>Whether the record shows the operation done.</summary>
        public abstract bool IsGoal(FdrStatus status);

        /// <summary>The call the record needs next, or null when none can help.</summary>
        public abstract FdrStep NextStep(FdrStatus status);

        /// <summary>
        /// Whether <paramref name="later"/>, an operation of the same aircraft that became due
        /// together with this one and is driven, makes this one pointless.
        /// </summary>
        public abstract bool IsSupersededBy(RepeatedOperation later);

        public bool IsSameAircraft(RepeatedOperation other)
        {
            return string.Equals(Aircraft, other.Aircraft, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Accept, hand off and drop each settle who tracks the aircraft.</summary>
        protected static bool SettlesOwnership(RepeatedOperation operation) =>
            operation is AcceptOrTrackOperation || operation is HandOffOperation || operation is DropOperation;
    }

    /// <summary>
    /// The operations that bring a record forward towards CONTROLLED, one call per state:
    /// estimate below COORDINATED, hand off first at COORDINATED, accept from UNCONTROLLED,
    /// HANDOVER_FIRST, HANDOVER or INHIBITED. Nothing helps a record CONTROLLED by someone else.
    /// </summary>
    internal abstract class TowardsControlledOperation : RepeatedOperation
    {
        private static readonly FdrStep Estimate = new FdrStep(0, (fdrs, aircraft) => fdrs.Estimate(aircraft));
        private static readonly FdrStep HandOffFirst = new FdrStep(1, (fdrs, aircraft) => fdrs.HandOffFirst(aircraft));
        private static readonly FdrStep Accept = new FdrStep(2, (fdrs, aircraft) => fdrs.Accept(aircraft));

        protected TowardsControlledOperation(string aircraft)
            : base(aircraft)
        {
        }

        public override FdrStep NextStep(FdrStatus status)
        {
            switch (status.State)
            {
                case FdrState.Coordinated:
                    return HandOffFirst;
                case FdrState.Uncontrolled:
                case FdrState.HandoverFirst:
                case FdrState.Handover:
                case FdrState.Inhibited:
                    return Accept;
                case FdrState.Controlled:
                    return null;
                default:
                    return Estimate;
            }
        }
    }

    /// <summary>
    /// Activate: <c>$CQ&lt;me&gt;:@94835:EST:&lt;aircraft&gt;:&lt;point&gt;:&lt;index&gt;:&lt;type&gt;:&lt;time&gt;</c>
    /// with type 0 (estimate) or 2 (actual) and a time. Done at or beyond COORDINATED, so a
    /// repeated estimate does nothing. Never superseded.
    /// </summary>
    internal sealed class ActivateOperation : TowardsControlledOperation
    {
        public ActivateOperation(string aircraft)
            : base(aircraft)
        {
        }

        public override bool IsGoal(FdrStatus status) => status.IsActive;

        public override bool IsSupersededBy(RepeatedOperation later) => false;
    }

    /// <summary>
    /// Accept or track: <c>$CQ&lt;me&gt;:@94835:IT:&lt;aircraft&gt;</c> (track) or
    /// <c>$HA&lt;me&gt;:&lt;from&gt;:&lt;aircraft&gt;</c> (accept). Done when CONTROLLED by me.
    /// A later accept or drop supersedes it; a later hand off does not, as it needs the aircraft
    /// to be mine.
    /// </summary>
    internal sealed class AcceptOrTrackOperation : TowardsControlledOperation
    {
        public AcceptOrTrackOperation(string aircraft)
            : base(aircraft)
        {
        }

        public override bool IsGoal(FdrStatus status) => status.IsControlledByMe;

        public override bool IsSupersededBy(RepeatedOperation later) =>
            later is AcceptOrTrackOperation || later is DropOperation;
    }

    /// <summary>
    /// Hand off: <c>$HO&lt;me&gt;:&lt;to&gt;:&lt;aircraft&gt;</c>. Done when HANDOVER or not tracked by
    /// me, so it does nothing to an aircraft that is not mine. Superseded by a later accept,
    /// hand off or drop.
    /// </summary>
    internal sealed class HandOffOperation : RepeatedOperation
    {
        private readonly FdrStep _handOff;

        public HandOffOperation(string aircraft, string controller)
            : base(aircraft)
        {
            Controller = controller;
            _handOff = new FdrStep(0, (fdrs, callsign) => fdrs.HandOff(callsign, controller));
        }

        /// <summary>The callsign of the controller the aircraft goes to.</summary>
        public string Controller { get; }

        public override bool IsGoal(FdrStatus status) => status.State == FdrState.Handover || !status.IsTrackedByMe;

        public override FdrStep NextStep(FdrStatus status) => _handOff;

        public override bool IsSupersededBy(RepeatedOperation later) => SettlesOwnership(later);

        /// <summary>
        /// Whether a received packet is the target taking this aircraft from a hand off:
        /// <c>$HA&lt;to&gt;:&lt;me&gt;:&lt;aircraft&gt;</c> or <c>$CQ&lt;to&gt;:@94835:HT:&lt;aircraft&gt;:&lt;me&gt;</c>.
        /// vatSys completes a pending hand off on either; before the hand off it ignores them
        /// for ownership.
        /// </summary>
        public bool IsAnsweredBy(PacketFields received)
        {
            if (!string.Equals(received.Sender, Controller, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            int aircraft;
            if (received.Type == "$HA")
            {
                aircraft = 2;
            }
            else if (received.IsSharedState && received[2] == "HT")
            {
                aircraft = 3;
            }
            else
            {
                return false;
            }

            return received.Has(aircraft) && string.Equals(received[aircraft], Aircraft, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Drop: <c>$CQ&lt;me&gt;:@94835:DR:&lt;aircraft&gt;</c>, a hand off to none. Done when not
    /// tracked by me, so it does nothing to an aircraft that is not mine. Superseded by a later
    /// accept, hand off or drop.
    /// </summary>
    internal sealed class DropOperation : RepeatedOperation
    {
        private static readonly FdrStep Release = new FdrStep(0, (fdrs, aircraft) => fdrs.Release(aircraft));

        public DropOperation(string aircraft)
            : base(aircraft)
        {
        }

        public override bool IsGoal(FdrStatus status) => !status.IsTrackedByMe;

        public override FdrStep NextStep(FdrStatus status) => Release;

        public override bool IsSupersededBy(RepeatedOperation later) => SettlesOwnership(later);
    }

    /// <summary>
    /// Cleared level: <c>$CQ&lt;me&gt;:@94835:TA:&lt;aircraft&gt;:&lt;value&gt;</c>. Done when the
    /// record holds exactly the recorded level. Superseded by a later cleared level, and by a
    /// later drop, which clears the level in vatSys.
    /// </summary>
    internal sealed class CflOperation : RepeatedOperation
    {
        private readonly FdrStep _set;

        public CflOperation(string aircraft, ClearedLevel level)
            : base(aircraft)
        {
            Level = level;
            _set = new FdrStep(0, (fdrs, callsign) => fdrs.SetClearedLevel(callsign, level));
        }

        public ClearedLevel Level { get; }

        public override bool IsGoal(FdrStatus status) => Level.IsSetOn(status);

        public override FdrStep NextStep(FdrStatus status) => _set;

        public override bool IsSupersededBy(RepeatedOperation later) => later is CflOperation || later is DropOperation;
    }
}
