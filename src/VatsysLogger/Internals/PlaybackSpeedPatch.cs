// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using vatsys;
using VatsysLogger.Core;
using static VatsysLogger.Internals.TypedMember;

namespace VatsysLogger.Internals
{
    /// <summary>
    /// The patch behind <see cref="VatsysInternals.PlaybackSpeed"/>. It changes what three
    /// methods of <c>RDP</c> and <c>RDP.RadarTrack</c> work with, while a speed above 1x is set
    /// or playback was paused between two positions (<see cref="PauseFreezePatch"/>):
    /// <list type="bullet">
    /// <item><c>double CalculateGroundSpeed(Coordinate, DateTime, IList&lt;RadarTrackHistory&gt;)</c>:
    /// the time argument is moved to the recorded arrival of the position.</item>
    /// <item><c>void ProcessTrack(RadarTrack)</c>, which vatSys calls once per position right
    /// after it has set the track's vertical speed and before it checks alerts: the vertical
    /// speed is brought back to recorded time.</item>
    /// <item><c>void RadarTrack.AddPositionHistory(RadarTrackHistory)</c>: after it, the history
    /// points of the recorded positions vatSys skipped on the way to the new position are added
    /// (<see cref="SpeedCorrection.HistoryFill"/>), so the history dots follow the track as
    /// closely as at 1x.</item>
    /// </list>
    /// At 1x and without a pause the methods change nothing.
    /// </summary>
    internal sealed class PlaybackSpeedPatch
    {
        private const string Id = "VatsysLogger.PlaybackSpeed";

        private static volatile int _speed = 1;

        private PlaybackSpeedPatch()
        {
        }

        /// <summary>Patches vatSys, or gives null when the methods are not as expected or patching fails.</summary>
        public static PlaybackSpeedPatch Apply()
        {
            var groundSpeed = Method(
                typeof(RDP).GetMethod("CalculateGroundSpeed", HiddenStatic, null, new[] { typeof(Coordinate), typeof(DateTime), typeof(IList<RDP.RadarTrackHistory>) }, null),
                typeof(double));
            var processTrack = Method(
                typeof(RDP).GetMethod("ProcessTrack", HiddenStatic, null, new[] { typeof(RDP.RadarTrack) }, null),
                typeof(void));
            var addHistory = Method(
                typeof(RDP.RadarTrack).GetMethod("AddPositionHistory", PublicInstance, null, new[] { typeof(RDP.RadarTrackHistory) }, null),
                typeof(void));
            if (groundSpeed == null || processTrack == null || addHistory == null)
            {
                return null;
            }

            EmbeddedHarmony.MakeLoadable();
            return Patch(groundSpeed, processTrack, addHistory) ? new PlaybackSpeedPatch() : null;
        }

        /// <summary>The speed positions arrive at; 1 whenever vatSys is not on a playback connection.</summary>
        public void SetSpeed(int speed)
        {
            _speed = speed < 1 ? 1 : speed;
        }

        /// <summary>Kept out of <see cref="Apply"/> so that Harmony is asked for only after it is loadable.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Patch(MethodInfo groundSpeed, MethodInfo processTrack, MethodInfo addHistory)
        {
            var harmony = new Harmony(Id);
            try
            {
                harmony.Patch(groundSpeed, prefix: Own(nameof(BeforeGroundSpeed)));
                harmony.Patch(processTrack, prefix: Own(nameof(BeforeProcessTrack)));
                harmony.Patch(addHistory, postfix: Own(nameof(AfterAddHistory)));
                return true;
            }
            catch (Exception)
            {
                harmony.UnpatchAll(Id);
                throw;
            }
        }

        private static HarmonyMethod Own(string name)
        {
            return new HarmonyMethod(typeof(PlaybackSpeedPatch).GetMethod(name, HiddenStatic));
        }

        /// <summary>Runs inside vatSys before <c>CalculateGroundSpeed</c>; the arguments are taken by position.</summary>
        private static void BeforeGroundSpeed(ref DateTime __1, IList<RDP.RadarTrackHistory> __2)
        {
            try
            {
                var speed = _speed;
                if (__2 == null)
                {
                    return;
                }

                // vatSys measures from the last position that was not a coasted one.
                for (var i = __2.Count - 1; i >= 0; i--)
                {
                    if (!__2[i].IsCoast)
                    {
                        var running = __1 - PauseFreezePatch.PausedBetween(__2[i].Timestamp, __1);
                        __1 = SpeedCorrection.RecordedArrival(__2[i].Timestamp, running, speed);
                        return;
                    }
                }
            }
            catch (Exception)
            {
                // Nothing may travel back into vatSys.
            }
        }

        /// <summary>Runs inside vatSys before <c>ProcessTrack</c>.</summary>
        private static void BeforeProcessTrack(RDP.RadarTrack __0)
        {
            try
            {
                var speed = _speed;
                if (speed != 1 && __0 != null)
                {
                    __0.VerticalSpeed = SpeedCorrection.RecordedVerticalSpeed(__0.VerticalSpeed, speed);
                }
            }
            catch (Exception)
            {
                // Nothing may travel back into vatSys.
            }
        }

        /// <summary>
        /// Runs inside vatSys after <c>RadarTrack.AddPositionHistory</c>, which vatSys calls with
        /// the track's old position just before it gives the track its new one. The pilot the
        /// track belongs to already holds the new position and its arrival time, so the points
        /// vatSys skipped lie between the two. Nothing is added after a coasted point or across
        /// the date line.
        /// </summary>
        private static void AfterAddHistory(RDP.RadarTrack __instance, RDP.RadarTrackHistory __0)
        {
            try
            {
                var speed = _speed;
                var pilot = speed == 1 || __0 == null || __0.IsCoast ? null : __instance?.ActualAircraft;
                var next = pilot?.Position;
                if (next == null || Math.Abs(next.Longitude - __0.LatLong.Longitude) > 180.0)
                {
                    return;
                }

                var wall = pilot.LastUpdate - __0.Timestamp - PauseFreezePatch.PausedBetween(__0.Timestamp, pilot.LastUpdate);
                var missing = SpeedCorrection.MissingHistoryPoints(wall, speed);
                for (var step = Math.Max(1, missing - SpeedCorrection.MostHistoryPoints + 1); step <= missing; step++)
                {
                    var position = new Coordinate(
                        SpeedCorrection.HistoryFill(__0.LatLong.Latitude, next.Latitude, step, missing),
                        SpeedCorrection.HistoryFill(__0.LatLong.Longitude, next.Longitude, step, missing));
                    var time = __0.Timestamp + TimeSpan.FromTicks(wall.Ticks * step / (missing + 1));
                    __instance.PositionHistory.Enqueue(new RDP.RadarTrackHistory(position, __0.Groundspeed, __0.Heading, time, false));
                }
            }
            catch (Exception)
            {
                // Nothing may travel back into vatSys.
            }
        }
    }
}
