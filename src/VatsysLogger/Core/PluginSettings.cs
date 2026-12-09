// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Globalization;

namespace VatsysLogger.Core
{
    /// <summary>The plugin's own settings.</summary>
    internal sealed class PluginSettings
    {
        private const string RecordConnectionsKey = "RecordConnections";
        private const string RecordAudioKey = "RecordAudio";
        private const string AgreedPrivacyPolicyVersionKey = "AgreedPrivacyPolicyVersion";

        /// <summary>Whether each new connection is recorded.</summary>
        public bool RecordConnections { get; set; } = true;

        /// <summary>Whether the controller asked for the audio of a recording to be kept.</summary>
        public bool RecordAudio { get; set; }

        /// <summary>The version of the privacy policy the controller agreed to, or 0 for none.</summary>
        public int AgreedPrivacyPolicyVersion { get; set; }

        /// <summary>
        /// Whether a new connection's audio is recorded: both options are on and the controller
        /// agreed to the privacy policy as it is now.
        /// </summary>
        public bool RecordsAudio(int currentPolicyVersion)
        {
            return RecordConnections && RecordAudio && AgreedPrivacyPolicyVersion == currentPolicyVersion;
        }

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
                if (Is(key, RecordConnectionsKey) && bool.TryParse(value, out var recordConnections))
                {
                    settings.RecordConnections = recordConnections;
                }
                else if (Is(key, RecordAudioKey) && bool.TryParse(value, out var recordAudio))
                {
                    settings.RecordAudio = recordAudio;
                }
                else if (Is(key, AgreedPrivacyPolicyVersionKey)
                    && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var agreedVersion))
                {
                    settings.AgreedPrivacyPolicyVersion = agreedVersion;
                }
            }

            return settings;
        }

        public string Write()
        {
            return RecordConnectionsKey + "=" + (RecordConnections ? "true" : "false") + "\r\n"
                + RecordAudioKey + "=" + (RecordAudio ? "true" : "false") + "\r\n"
                + AgreedPrivacyPolicyVersionKey + "=" + AgreedPrivacyPolicyVersion.ToString(CultureInfo.InvariantCulture) + "\r\n";
        }

        private static bool Is(string key, string name)
        {
            return string.Equals(key, name, StringComparison.OrdinalIgnoreCase);
        }
    }
}
