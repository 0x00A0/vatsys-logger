// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using vatsys;
using static VatsysLogger.Internals.TypedMember;

namespace VatsysLogger.Internals
{
    /// <summary>
    /// The patch behind <see cref="VatsysInternals.AlertSuppression"/>. Every alert vatSys raises
    /// goes through <c>void Alerts.AddAlert(Alert)</c> of the non-public class <c>Alerts</c>;
    /// while suppression is on, that call is skipped, so no alert is shown and none sounds.
    /// Turning it on also clears the alerts vatSys holds, with <c>Alerts.ClearAllAlerts()</c>.
    /// While it is off the method runs untouched.
    /// </summary>
    internal sealed class AlertSuppressionPatch
    {
        private const string Id = "VatsysLogger.AlertSuppression";

        private static volatile bool _suppressed;

        private readonly FieldInfo _instance;
        private readonly MethodInfo _clear;

        private AlertSuppressionPatch(FieldInfo instance, MethodInfo clear)
        {
            _instance = instance;
            _clear = clear;
        }

        /// <summary>Patches vatSys, or gives null when the members are not as expected or patching fails.</summary>
        public static AlertSuppressionPatch Apply()
        {
            var alerts = typeof(Network).Assembly.GetType("vatsys.Alerts");
            var alert = typeof(Network).Assembly.GetType("vatsys.Alert");
            if (alerts == null || alert == null)
            {
                return null;
            }

            var instance = alerts.GetField("Instance", PublicStatic);
            var add = Method(alerts.GetMethod("AddAlert", PublicInstance, null, new[] { alert }, null), typeof(void));
            var clear = Method(alerts.GetMethod("ClearAllAlerts", PublicInstance, null, Type.EmptyTypes, null), typeof(void));
            if (instance == null || instance.FieldType != alerts || add == null || clear == null)
            {
                return null;
            }

            EmbeddedHarmony.MakeLoadable();
            Patch(add);
            return new AlertSuppressionPatch(instance, clear);
        }

        /// <summary>Whether alerts are suppressed; false whenever vatSys is not on a playback connection.</summary>
        public void SetSuppressed(bool suppressed)
        {
            if (_suppressed == suppressed)
            {
                return;
            }

            _suppressed = suppressed;
            if (suppressed)
            {
                var alerts = _instance.GetValue(null);
                if (alerts != null)
                {
                    _clear.Invoke(alerts, null);
                }
            }
        }

        /// <summary>Kept out of <see cref="Apply"/> so that Harmony is asked for only after it is loadable.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Patch(MethodInfo add)
        {
            new Harmony(Id).Patch(add, prefix: new HarmonyMethod(typeof(AlertSuppressionPatch).GetMethod(nameof(BeforeAddAlert), HiddenStatic)));
        }

        /// <summary>Runs inside vatSys before <c>Alerts.AddAlert</c>; false skips the call.</summary>
        private static bool BeforeAddAlert()
        {
            return !_suppressed;
        }
    }
}
