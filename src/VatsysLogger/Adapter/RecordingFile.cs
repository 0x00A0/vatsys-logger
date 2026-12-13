// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using System.IO;
using VatsysLogger.Core;

namespace VatsysLogger
{
    /// <summary>Reads a recording's file for playback.</summary>
    internal static class RecordingFile
    {
        /// <summary>Reads a recording. Returns null, or why the file cannot be played.</summary>
        public static string TryLoad(string path, out IReadOnlyList<RecordedPacket> recording)
        {
            recording = null;
            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return "The file could not be read: " + ex.Message;
            }

            if (!RecordingFormat.TryRead(text, out var packets) || RecordingFormat.RecordedControllerCallsign(packets) == null)
            {
                return "This file is not a " + PluginInfo.DisplayName + " recording.";
            }

            recording = packets;
            return null;
        }
    }
}
