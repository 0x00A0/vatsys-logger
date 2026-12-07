// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Linq;
using vatsys;
using VatsysLogger.Core;

namespace VatsysLogger
{
    /// <summary>
    /// The vatSys flight data records, read and changed through the public vatSys API for the
    /// repeated-operation driver. Use on the GUI thread only. A change is refused (it throws, so
    /// the driver drops the operation) unless vatSys is on a playback connection.
    /// </summary>
    internal sealed class VatsysFdrControl : IFdrControl
    {
        private readonly Func<bool> _onPlayback;

        /// <param name="onPlayback">Whether vatSys is connected to the playback server and its client plays.</param>
        public VatsysFdrControl(Func<bool> onPlayback)
        {
            _onPlayback = onPlayback;
        }

        public FdrStatus? Read(string aircraft)
        {
            var fdr = Find(aircraft);
            return fdr == null
                ? (FdrStatus?)null
                : new FdrStatus(StateOf(fdr.State), fdr.IsTrackedByMe, fdr.CFLLower, fdr.CFLUpper, fdr.RFL, fdr.Route);
        }

        public void Estimate(string aircraft)
        {
            // Moves the record to COORDINATED without sending the estimate. With automatic SSR
            // assignment on, vatSys may send the code it assigns; that goes to the playback
            // server, which ignores it.
            Change(aircraft, fdr => FDP2.EstFDR(fdr));
        }

        public void HandOffFirst(string aircraft)
        {
            Change(aircraft, FDP2.HandoffFirst);
        }

        public void Accept(string aircraft)
        {
            Change(aircraft, TakeJurisdiction);
        }

        public void Release(string aircraft)
        {
            // Sends DR and the release text for an aircraft of mine; both go to the playback
            // server, which ignores them. Clears the cleared level.
            Change(aircraft, MMI.HandoffToNone);
        }

        /// <summary>
        /// Hands off as the controller's own hand off does, to the sector with the recorded
        /// controller's callsign, found the way vatSys finds the sector of a controller. The
        /// controller must be online too: to an offline sector vatSys would drop the track
        /// instead. What vatSys sends for it goes to the playback server, which ignores it.
        /// </summary>
        public void HandOff(string aircraft, string controller)
        {
            Change(aircraft, fdr =>
            {
                var sector = SectorsVolumes.Sectors.FirstOrDefault(s => IsCallsign(s.Callsign, controller));
                if (sector != null && (Network.GetOnlineATCs?.Any(a => IsCallsign(a.Callsign, controller)) ?? false))
                {
                    MMI.HandoffJurisdiction(fdr, sector);
                }
            });
        }

        /// <summary>
        /// Sets the levels exactly as given, as vatSys does for a received <c>TA</c>: the
        /// requested level is the record's own, and the visual flag is kept. Nothing is sent.
        /// </summary>
        public void SetClearedLevel(string aircraft, ClearedLevel level)
        {
            Change(aircraft, fdr => FDP2.SetCFL(fdr, level.Lower, level.UpperOn(fdr.RFL), fdr.CFLVisual, sendMessage: false));
        }

        /// <summary>
        /// Sets the route as the controller's own route change does. What vatSys sends for it
        /// goes to the playback server, which ignores it.
        /// </summary>
        public void SetRoute(string aircraft, string route)
        {
            Change(aircraft, fdr => FDP2.ModifyRoute(fdr, route));
        }

        public void SetRequestedLevel(string aircraft, int level)
        {
            Change(aircraft, fdr => fdr.RFL = level);
        }

        /// <summary>
        /// Changes the record of an aircraft, if vatSys has one; throws unless vatSys is on a
        /// playback connection.
        /// </summary>
        private void Change(string aircraft, Action<FDP2.FDR> change)
        {
            if (!_onPlayback())
            {
                throw new InvalidOperationException("vatSys is not connected to " + PlaybackServerEndpoint.Name + ".");
            }

            var fdr = Find(aircraft);
            if (fdr != null)
            {
                change(fdr);
            }
        }

        /// <summary>
        /// Accepts as the controller's own accept does: starts tracking an untracked aircraft or
        /// takes a handoff from another controller. What vatSys sends for it goes to the playback
        /// server, which ignores it. An aircraft already tracked by me is only given the state.
        /// An aircraft someone else tracks without a handoff is first handed to my sector here:
        /// the handoff to me was in the recording, but vatSys refuses one that reaches it before
        /// the flight is active, as happens when a jump makes an hour of packets due at once.
        /// </summary>
        private static void TakeJurisdiction(FDP2.FDR fdr)
        {
            var mine = MMI.SectorsControlled.FirstOrDefault();
            if (fdr.IsTrackedByMe)
            {
                var sector = fdr.ControllingSector ?? mine;
                if (sector != null)
                {
                    FDP2.AcceptJurisdiction(fdr, sector);
                }

                return;
            }

            if (fdr.IsTracked && !fdr.IsHandoff && mine != null)
            {
                FDP2.Handoff(fdr, mine);
            }

            MMI.AcceptJurisdiction(fdr);
        }

        private static FDP2.FDR Find(string aircraft)
        {
            return FDP2.GetFDRs.FirstOrDefault(f => IsCallsign(f.Callsign, aircraft));
        }

        /// <summary>Callsigns are compared ignoring case, as the driver compares them.</summary>
        private static bool IsCallsign(string callsign, string wanted)
        {
            return string.Equals(callsign, wanted, StringComparison.OrdinalIgnoreCase);
        }

        private static FdrState StateOf(FDP2.FDR.FDRStates state)
        {
            switch (state)
            {
                case FDP2.FDR.FDRStates.STATE_FINISHED:
                    return FdrState.Finished;
                case FDP2.FDR.FDRStates.STATE_SUSPENDED:
                    return FdrState.Suspended;
                case FDP2.FDR.FDRStates.STATE_INACTIVE:
                    return FdrState.Inactive;
                case FDP2.FDR.FDRStates.STATE_PREACTIVE:
                    return FdrState.Preactive;
                case FDP2.FDR.FDRStates.STATE_COORDINATED:
                    return FdrState.Coordinated;
                case FDP2.FDR.FDRStates.STATE_UNCONTROLLED:
                    return FdrState.Uncontrolled;
                case FDP2.FDR.FDRStates.STATE_HANDOVER_FIRST:
                    return FdrState.HandoverFirst;
                case FDP2.FDR.FDRStates.STATE_CONTROLLED:
                    return FdrState.Controlled;
                case FDP2.FDR.FDRStates.STATE_HANDOVER:
                    return FdrState.Handover;
                case FDP2.FDR.FDRStates.STATE_INHIBITED:
                    return FdrState.Inhibited;
                default:
                    return FdrState.Null;
            }
        }
    }
}
