// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.IO;
using System.Text;
using VatsysLogger.Core;
using VatsysLogger.Internals;

namespace VatsysLogger
{
    /// <summary>
    /// The plugin's own settings file, <c>VatsysLogger.settings.txt</c> next to the plugin.
    /// A file that cannot be read or written leaves the defaults in place, and the controller is told.
    /// </summary>
    internal sealed class SettingsFile
    {
        private const string FileName = "VatsysLogger.settings.txt";

        private static string FilePath =>
            Path.Combine(Path.GetDirectoryName(typeof(SettingsFile).Assembly.Location), FileName);

        /// <summary>Reads the settings, or the defaults when there is no file yet.</summary>
        public PluginSettings Load()
        {
            try
            {
                var path = FilePath;
                return PluginSettings.Read(File.Exists(path) ? File.ReadAllText(path) : null);
            }
            catch (Exception ex)
            {
                VatsysInternals.Report("Settings could not be read: " + ex.Message);
                return new PluginSettings();
            }
        }

        /// <summary>Reads the settings and writes the file when there is none yet.</summary>
        public PluginSettings LoadOrCreate()
        {
            var settings = Load();
            try
            {
                if (!File.Exists(FilePath))
                {
                    Save(settings);
                }
            }
            catch (Exception ex)
            {
                VatsysInternals.Report("Settings could not be saved: " + ex.Message);
            }

            return settings;
        }

        public void Save(PluginSettings settings)
        {
            try
            {
                File.WriteAllText(FilePath, settings.Write(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                VatsysInternals.Report("Settings could not be saved: " + ex.Message);
            }
        }
    }
}
