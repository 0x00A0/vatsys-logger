// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

namespace VatsysLogger.Core
{
    /// <summary>The plugin's own settings.</summary>
    internal sealed class PluginSettings
    {
        private const string RecordConnectionsKey = "RecordConnections";

        /// <summary>Whether each new connection is recorded.</summary>
        public bool RecordConnections { get; set; } = true;

        public static PluginSettings Read(string text)
        {
            var settings = new PluginSettings();
            foreach (var line in (text ?? string.Empty).Split('\n'))
            {
                var separator = line.IndexOf('=');
                if (separator < 0)
                {
                    continue;
                }

                var key = line.Substring(0, separator).Trim();
                var value = line.Substring(separator + 1).Trim();
                if (string.Equals(key, RecordConnectionsKey, System.StringComparison.OrdinalIgnoreCase) && bool.TryParse(value, out var recordConnections))
                {
                    settings.RecordConnections = recordConnections;
                }
            }

            return settings;
        }

        public string Write()
        {
            return RecordConnectionsKey + "=" + (RecordConnections ? "true" : "false") + "\r\n";
        }
    }
}
