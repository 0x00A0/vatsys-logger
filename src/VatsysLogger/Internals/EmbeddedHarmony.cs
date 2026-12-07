// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.IO;
using System.Reflection;

namespace VatsysLogger.Internals
{
    /// <summary>
    /// Makes the Harmony library loadable from the copy embedded in this assembly. It is not a
    /// file beside the plugin because vatSys loads every DLL in the plugin folder as a plugin.
    /// This class must not name a Harmony type: the runtime asks for the library the first
    /// time a method that names one is compiled.
    /// </summary>
    internal static class EmbeddedHarmony
    {
        private const string AssemblyName = "0Harmony";
        private static readonly object Gate = new object();
        private static bool _registered;
        private static Assembly _loaded;

        public static void MakeLoadable()
        {
            lock (Gate)
            {
                if (!_registered)
                {
                    _registered = true;
                    AppDomain.CurrentDomain.AssemblyResolve += Resolve;
                }
            }
        }

        private static Assembly Resolve(object sender, ResolveEventArgs args)
        {
            try
            {
                if (new AssemblyName(args.Name).Name != AssemblyName)
                {
                    return null;
                }

                lock (Gate)
                {
                    return _loaded ?? (_loaded = Load());
                }
            }
            catch (Exception)
            {
                // Nothing may travel back into vatSys; the patch then counts as missing.
                return null;
            }
        }

        private static Assembly Load()
        {
            using (var resource = typeof(EmbeddedHarmony).Assembly.GetManifestResourceStream(AssemblyName + ".dll"))
            using (var bytes = new MemoryStream())
            {
                if (resource == null)
                {
                    return null;
                }

                resource.CopyTo(bytes);
                return Assembly.Load(bytes.ToArray());
            }
        }
    }
}
