// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using VatsysLogger.Core;

namespace VatsysLogger.Tests
{
    /// <summary>
    /// Flight data records as the driver sees them. A call changes the record the way vatSys
    /// does, unless <see cref="Reacts"/> is off. Of the controllers, vatSys knows those in
    /// <see cref="Known"/>.
    /// </summary>
    internal sealed class FakeFdrs : IFdrControl
    {
        private readonly Dictionary<string, Fdr> _fdrs = new Dictionary<string, Fdr>();

        public List<string> Steps { get; } = new List<string>();

        /// <summary>Every aircraft whose record was asked for, failed reads included.</summary>
        public List<string> Reads { get; } = new List<string>();

        public HashSet<string> Known { get; } = new HashSet<string> { "ZZZZ_CTR" };

        public bool Reacts { get; set; } = true;

        /// <summary>The aircraft whose calls throw.</summary>
        public string FailingSteps { get; set; }

        /// <summary>How many of the next reads throw.</summary>
        public int FailingReads { get; set; }

        /// <summary>Sets the state and who tracks it; the levels stay.</summary>
        public void Set(string aircraft, FdrState state, bool trackedByMe = false)
        {
            var fdr = Get(aircraft);
            fdr.State = state;
            fdr.Mine = trackedByMe;
        }

        public void SetCleared(string aircraft, int lower, int upper)
        {
            var fdr = Get(aircraft);
            fdr.Lower = lower;
            fdr.Upper = upper;
        }

        public void SetRequested(string aircraft, int level)
        {
            Get(aircraft).Requested = level;
        }

        public void SetRoute(string aircraft, string route)
        {
            Called(aircraft, "SetRoute " + route).Route = route;
        }

        public void SetRequestedLevel(string aircraft, int level)
        {
            Called(aircraft, "SetRequestedLevel " + level).Requested = level;
        }

        public FdrStatus? Read(string aircraft)
        {
            Reads.Add(aircraft);
            if (FailingReads > 0)
            {
                FailingReads--;
                throw new InvalidOperationException("Test failure: the list changed.");
            }

            return _fdrs.TryGetValue(aircraft, out var fdr)
                ? new FdrStatus(fdr.State, fdr.Mine, fdr.Lower, fdr.Upper, fdr.Requested, fdr.Route)
                : (FdrStatus?)null;
        }

        public void Estimate(string aircraft)
        {
            var fdr = Called(aircraft, "Estimate");
            if (fdr.State < FdrState.Coordinated)
            {
                fdr.State = FdrState.Coordinated;
            }
        }

        public void HandOffFirst(string aircraft)
        {
            var fdr = Called(aircraft, "HandOffFirst");
            if (fdr.State != FdrState.Inhibited)
            {
                fdr.State = FdrState.HandoverFirst;
            }
        }

        public void Accept(string aircraft)
        {
            var fdr = Called(aircraft, "Accept");
            if (fdr.State == FdrState.Uncontrolled || fdr.State == FdrState.Inhibited || fdr.State == FdrState.Controlled
                || fdr.State == FdrState.Handover || fdr.State == FdrState.HandoverFirst)
            {
                fdr.State = FdrState.Controlled;
                fdr.Mine = true;
            }
        }

        public void Release(string aircraft)
        {
            var fdr = Called(aircraft, "Release");
            fdr.State = fdr.State > FdrState.Coordinated ? FdrState.Uncontrolled : fdr.State;
            fdr.Mine = false;
            fdr.Lower = -1;
            fdr.Upper = -1;
        }

        public void HandOff(string aircraft, string controller)
        {
            var fdr = Called(aircraft, "HandOff " + controller);
            if (Known.Contains(controller) && fdr.Mine && fdr.State > FdrState.Coordinated)
            {
                fdr.State = FdrState.Handover;
            }
        }

        public void SetClearedLevel(string aircraft, ClearedLevel level)
        {
            var fdr = Called(aircraft, "SetClearedLevel " + (level.IsRequestedLevel ? "requested" : level.Lower + " " + level.Upper));
            fdr.Lower = level.Lower;
            fdr.Upper = level.UpperOn(fdr.Requested);
        }

        /// <summary>
        /// Notes a call and throws for <see cref="FailingSteps"/>. Gives the record the call
        /// changes; when records do not react, a copy that nobody reads.
        /// </summary>
        private Fdr Called(string aircraft, string call)
        {
            Steps.Add(aircraft + " " + call);
            if (aircraft == FailingSteps)
            {
                throw new InvalidOperationException("Test failure.");
            }

            var fdr = Get(aircraft);
            return Reacts ? fdr : fdr.Copy();
        }

        private Fdr Get(string aircraft)
        {
            if (!_fdrs.TryGetValue(aircraft, out var fdr))
            {
                fdr = new Fdr();
                _fdrs.Add(aircraft, fdr);
            }

            return fdr;
        }

        private sealed class Fdr
        {
            public FdrState State { get; set; }

            public bool Mine { get; set; }

            public int Lower { get; set; } = -1;

            public int Upper { get; set; } = -1;

            public int Requested { get; set; } = -1;

            public string Route { get; set; }

            public Fdr Copy() => (Fdr)MemberwiseClone();
        }
    }
}
