// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Reflection;

namespace VatsysLogger.Internals
{
    /// <summary>
    /// Checks the shape of a vatSys member that was found by name, so a member that changed
    /// type in a vatSys update counts as missing.
    /// </summary>
    internal static class TypedMember
    {
        public const BindingFlags HiddenStatic = BindingFlags.NonPublic | BindingFlags.Static;
        public const BindingFlags HiddenInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        /// <summary>A writable field of exactly this type, or null.</summary>
        public static FieldInfo Field(FieldInfo field, Type type)
        {
            return field != null && field.FieldType == type && !field.IsInitOnly ? field : null;
        }
    }
}
