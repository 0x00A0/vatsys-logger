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
        public const BindingFlags PublicStatic = BindingFlags.Public | BindingFlags.Static;
        public const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;

        /// <summary>A writable field of exactly this type, or null.</summary>
        public static FieldInfo Field(FieldInfo field, Type type)
        {
            return field != null && field.FieldType == type && !field.IsInitOnly ? field : null;
        }

        /// <summary>A readable and writable property of exactly this type, or null.</summary>
        public static PropertyInfo Property(PropertyInfo property, Type type)
        {
            return property != null && property.PropertyType == type && property.CanRead && property.CanWrite ? property : null;
        }

        /// <summary>A method with exactly this return type, or null.</summary>
        public static MethodInfo Method(MethodInfo method, Type returnType)
        {
            return method != null && method.ReturnType == returnType ? method : null;
        }
    }
}
