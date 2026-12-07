// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using vatsys;
using VatsysLogger.Core;

namespace VatsysLogger.Internals
{
    /// <summary>
    /// The targets of this namespace, the only one that looks up non-public vatSys members. Every lookup is declared
    /// here as an <see cref="InternalTarget{T}"/>, so a vatSys update that removes a member
    /// turns one feature off instead of breaking vatSys.
    /// </summary>
    internal static class VatsysInternals
    {
        internal static void Report(string message)
        {
            try
            {
                Errors.Add(new Exception(message), PluginInfo.DisplayName);
            }
            catch (Exception)
            {
                // Nothing may travel back into vatSys.
            }
        }
    }
}
