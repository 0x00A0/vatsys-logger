// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VatsysLogger.Core
{
    /// <summary>
    /// The audio file layout. The first line names the file and its format version. Each line
    /// after it is one voice frame: the header a recording uses, then the callsign, the sequence
    /// counter, 1 or 0 for the last frame of a transmission, the frequencies as
    /// <c>hertz:distance ratio</c> joined by commas, and the voice in Base64, with a space between.
    /// </summary>
    internal static class AudioFormat
    {
        /// <summary>The first line of every audio file this version writes and reads.</summary>
        public const string FirstLine = "vatSys Logger audio 1" + NewLine;

        private const string NewLine = "\r\n";
        private const string Extension = ".audio";
        private const string RecordingExtension = ".txt";
        private const int FieldCount = 5;

        /// <summary>The text of one voice frame, ending with a line terminator.</summary>
        public static string Write(VoiceFrame frame)
        {
            var line = new StringBuilder(RecordingFormat.WriteHeader(frame.Time, frame.Direction));
            line.Append(' ').Append(SafeCallsign(frame.Callsign));
            line.Append(' ').Append(frame.SequenceCounter.ToString(CultureInfo.InvariantCulture));
            line.Append(' ').Append(frame.IsLast ? '1' : '0');
            for (var i = 0; i < frame.Frequencies.Count; i++)
            {
                line.Append(i == 0 ? ' ' : ',');
                line.Append(frame.Frequencies[i].Hertz.ToString(CultureInfo.InvariantCulture));
                line.Append(':');
                line.Append(frame.Frequencies[i].DistanceRatio.ToString("R", CultureInfo.InvariantCulture));
            }

            return line.Append(' ').Append(Convert.ToBase64String(frame.Opus)).Append(NewLine).ToString();
        }

        /// <summary>
        /// Reads the voice frames of an audio file's text, in file order. A line that is not a
        /// voice frame is skipped, and so is a line cut short at the end of the text. Returns
        /// false, with no frames, when the text does not start with <see cref="FirstLine"/>.
        /// </summary>
        public static bool TryRead(string text, out IReadOnlyList<VoiceFrame> frames)
        {
            frames = Array.Empty<VoiceFrame>();
            // A file that passed through a tool that rewrote its line endings still reads.
            var lines = text.Split('\n');
            // The text after the last terminator is a line a crash cut short; it never counts.
            var completeLines = lines.Length - 1;
            if (completeLines < 1 || lines[0].TrimEnd('\r') + NewLine != FirstLine)
            {
                return false;
            }

            var result = new List<VoiceFrame>();
            for (var i = 1; i < completeLines; i++)
            {
                if (TryReadFrame(lines[i].TrimEnd('\r'), out var frame))
                {
                    result.Add(frame);
                }
            }

            frames = result;
            return true;
        }

        /// <summary>The audio file's name for a recording file's name: the same, ending in <c>.audio</c>.</summary>
        public static string FileName(string recordingFileName)
        {
            var stem = recordingFileName.EndsWith(RecordingExtension, StringComparison.OrdinalIgnoreCase)
                ? recordingFileName.Substring(0, recordingFileName.Length - RecordingExtension.Length)
                : recordingFileName;
            return stem + Extension;
        }

        /// <summary>A callsign comes from the network; it must stay one field of the line.</summary>
        private static string SafeCallsign(string callsign)
        {
            if (string.IsNullOrEmpty(callsign))
            {
                return "_";
            }

            var safe = callsign.ToCharArray();
            for (var i = 0; i < safe.Length; i++)
            {
                if (char.IsWhiteSpace(safe[i]) || char.IsControl(safe[i]))
                {
                    safe[i] = '_';
                }
            }

            return new string(safe);
        }

        private static bool TryReadFrame(string line, out VoiceFrame frame)
        {
            frame = null;
            if (line.Length <= RecordingFormat.HeaderLength
                || !RecordingFormat.TryReadHeader(line.Substring(0, RecordingFormat.HeaderLength), out var time, out var direction))
            {
                return false;
            }

            // The header is followed by a space, so the first part is empty.
            var fields = line.Substring(RecordingFormat.HeaderLength).Split(' ');
            if (fields.Length != FieldCount + 1 || fields[0].Length != 0 || fields[1].Length == 0
                || !uint.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var sequenceCounter)
                || (fields[3] != "0" && fields[3] != "1")
                || !TryReadFrequencies(fields[4], out var frequencies)
                || !TryReadBase64(fields[5], out var opus))
            {
                return false;
            }

            frame = new VoiceFrame(time, direction, fields[1], sequenceCounter, fields[3] == "1", frequencies, opus);
            return true;
        }

        private static bool TryReadFrequencies(string field, out List<VoiceFrequency> frequencies)
        {
            frequencies = new List<VoiceFrequency>();
            foreach (var pair in field.Split(','))
            {
                var separator = pair.IndexOf(':');
                if (separator < 0
                    || !uint.TryParse(pair.Substring(0, separator), NumberStyles.None, CultureInfo.InvariantCulture, out var hertz)
                    || !float.TryParse(pair.Substring(separator + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var distanceRatio)
                    || float.IsNaN(distanceRatio) || float.IsInfinity(distanceRatio))
                {
                    return false;
                }

                frequencies.Add(new VoiceFrequency(hertz, distanceRatio));
            }

            return true;
        }

        private static bool TryReadBase64(string field, out byte[] bytes)
        {
            bytes = null;
            if (field.Length == 0)
            {
                return false;
            }

            try
            {
                bytes = Convert.FromBase64String(field);
                return true;
            }
            catch (FormatException)
            {
                // Not Base64: the line is not a voice frame.
                return false;
            }
        }
    }
}
