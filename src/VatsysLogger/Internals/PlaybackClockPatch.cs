// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using HarmonyLib;
using vatsys;
using static VatsysLogger.Internals.TypedMember;

namespace VatsysLogger.Internals
{
    /// <summary>
    /// The patch behind <see cref="VatsysInternals.PlaybackClock"/>. During playback it puts
    /// the recorded time where vatSys shows the time of the computer's clock:
    /// <list type="bullet">
    /// <item>After the constructor <c>GenericMessage(string, bool, string)</c> it writes the
    /// non-public field <c>GenericMessage._timestamp</c>. Every private, controller, broadcast
    /// and radio message is built there, so each one shows the time it had in the recording.</item>
    /// <item>After the non-public <c>void MainForm.UpdateClock(bool)</c> it writes the text of
    /// the non-public field <c>MainForm.clockToolStripMenuItem</c>, the clock in the menu bar.</item>
    /// </list>
    /// Off playback both run untouched.
    /// </summary>
    internal sealed class PlaybackClockPatch
    {
        private const string Id = "VatsysLogger.PlaybackClock";

        private static volatile Func<DateTime> _recordedNow;
        private static FieldInfo _timestamp;
        private static FieldInfo _clock;

        private PlaybackClockPatch()
        {
        }

        /// <summary>Patches vatSys, or gives null when the members are not as expected or patching fails.</summary>
        public static PlaybackClockPatch Apply()
        {
            var mainForm = typeof(Network).Assembly.GetType("vatsys.MainForm");
            var message = typeof(GenericMessage).GetConstructor(PublicInstance, null, new[] { typeof(string), typeof(bool), typeof(string) }, null);
            var updateClock = Method(mainForm?.GetMethod("UpdateClock", HiddenInstance, null, new[] { typeof(bool) }, null), typeof(void));
            _timestamp = Field(typeof(GenericMessage).GetField("_timestamp", HiddenInstance), typeof(DateTime));
            _clock = Field(mainForm?.GetField("clockToolStripMenuItem", HiddenInstance), typeof(ToolStripMenuItem));
            if (message == null || updateClock == null || _timestamp == null || _clock == null)
            {
                return null;
            }

            EmbeddedHarmony.MakeLoadable();
            return Patch(message, updateClock) ? new PlaybackClockPatch() : null;
        }

        /// <summary>Gives the recorded time of the playback position, or null off playback.</summary>
        public void SetSource(Func<DateTime> recordedNow)
        {
            _recordedNow = recordedNow;
        }

        /// <summary>Kept out of <see cref="Apply"/> so that Harmony is asked for only after it is loadable.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Patch(MethodBase message, MethodBase updateClock)
        {
            var harmony = new Harmony(Id);
            try
            {
                harmony.Patch(message, postfix: Own(nameof(AfterMessage)));
                harmony.Patch(updateClock, postfix: Own(nameof(AfterClock)));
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
            return new HarmonyMethod(typeof(PlaybackClockPatch).GetMethod(name, HiddenStatic));
        }

        /// <summary>Runs inside vatSys after it builds a message.</summary>
        private static void AfterMessage(GenericMessage __instance)
        {
            var now = _recordedNow;
            if (now != null)
            {
                _timestamp.SetValue(__instance, now());
            }
        }

        /// <summary>Runs inside vatSys after it writes its clock.</summary>
        private static void AfterClock(object __instance)
        {
            var now = _recordedNow;
            if (now != null && _clock.GetValue(__instance) is ToolStripMenuItem clock && !clock.IsDisposed)
            {
                clock.Text = now().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            }
        }
    }
}
