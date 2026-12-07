// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Timers;
using HarmonyLib;
using vatsys;
using VatsysLogger.Core;
using static VatsysLogger.Internals.TypedMember;

namespace VatsysLogger.Internals
{
    /// <summary>
    /// The patch behind <see cref="VatsysInternals.PauseFreeze"/>. While playback is paused it
    /// skips four non-public methods that act on how long ago a position arrived:
    /// <list type="bullet">
    /// <item><c>void Network.EightSecondTimer_Elapsed(object, ElapsedEventArgs)</c>, which only
    /// removes aircraft without a position for 30 s and releases them from the controller.</item>
    /// <item><c>void Network.CheckForATCDeletion()</c>, which removes controllers without a
    /// position for 60 s and releases their aircraft.</item>
    /// <item><c>void RDP.CheckForStartCoast(RadarTrack)</c> and
    /// <c>void RDP.CheckForContinueCoast(RadarTrack)</c>, which move a track on without a
    /// position and cancel it after 20 s.</item>
    /// </list>
    /// The first two stay skipped for <see cref="Core.PauseFreeze.Settle"/> after a pause ends.
    /// <see cref="PlaybackSpeedPatch"/> takes the paused time out of what vatSys measures.
    /// While playback was never paused the methods run untouched.
    /// </summary>
    internal sealed class PauseFreezePatch
    {
        private const string Id = "VatsysLogger.PauseFreeze";

        private static readonly PauseFreeze Pauses = new PauseFreeze();

        private PauseFreezePatch()
        {
        }

        /// <summary>Patches vatSys, or gives null when the methods are not as expected or patching fails.</summary>
        public static PauseFreezePatch Apply()
        {
            var track = new[] { typeof(RDP.RadarTrack) };
            var targets = new[]
            {
                Method(typeof(Network).GetMethod("EightSecondTimer_Elapsed", HiddenInstance, null, new[] { typeof(object), typeof(ElapsedEventArgs) }, null), typeof(void)),
                Method(typeof(Network).GetMethod("CheckForATCDeletion", HiddenInstance, null, Type.EmptyTypes, null), typeof(void)),
                Method(typeof(RDP).GetMethod("CheckForStartCoast", HiddenStatic, null, track, null), typeof(void)),
                Method(typeof(RDP).GetMethod("CheckForContinueCoast", HiddenStatic, null, track, null), typeof(void)),
            };
            if (Array.IndexOf(targets, null) >= 0)
            {
                return null;
            }

            EmbeddedHarmony.MakeLoadable();
            return Patch(targets) ? new PauseFreezePatch() : null;
        }

        /// <summary>How much of a span of the computer's clock playback was paused.</summary>
        internal static TimeSpan PausedBetween(DateTime from, DateTime to)
        {
            return Pauses.PausedBetween(from, to);
        }

        /// <summary>
        /// Notes whether playback is paused. Off a playback connection every pause is forgotten,
        /// so nothing is skipped on the network.
        /// </summary>
        public void SetPaused(bool onPlayback, bool paused)
        {
            if (onPlayback)
            {
                Pauses.SetPaused(paused, DateTime.UtcNow);
            }
            else
            {
                Pauses.Clear();
            }
        }

        /// <summary>Kept out of <see cref="Apply"/> so that Harmony is asked for only after it is loadable.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Patch(MethodInfo[] targets)
        {
            var harmony = new Harmony(Id);
            try
            {
                harmony.Patch(targets[0], prefix: Own(nameof(BeforeRemoval)));
                harmony.Patch(targets[1], prefix: Own(nameof(BeforeRemoval)));
                harmony.Patch(targets[2], prefix: Own(nameof(BeforeCoast)));
                harmony.Patch(targets[3], prefix: Own(nameof(BeforeCoast)));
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
            return new HarmonyMethod(typeof(PauseFreezePatch).GetMethod(name, HiddenStatic));
        }

        /// <summary>Runs inside vatSys before it removes aircraft or controllers; false skips the call.</summary>
        private static bool BeforeRemoval()
        {
            return !Pauses.IsHeld(DateTime.UtcNow);
        }

        /// <summary>Runs inside vatSys before it coasts a track; false skips the call.</summary>
        private static bool BeforeCoast()
        {
            return !Pauses.IsPaused;
        }
    }
}
