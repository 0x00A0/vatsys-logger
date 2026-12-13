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
    /// The audio file layout. The first line names the file and its format version. After it,
    /// each transmission starts with a line that holds what its voice frames share: the header a
    /// recording uses, then the callsign, the sequence counter of the first frame and the
    /// frequencies as <c>hertz:distance ratio</c> joined by commas. Each line below it is one
    /// voice frame: the milliseconds since the transmission's line and the voice in Base64, then
    /// <c>1</c> when it is the last frame of the transmission. Fields have a space between.
    /// </summary>
    internal static class AudioFormat
    {
        /// <summary>The first line of every audio file this version writes and reads.</summary>
        public const string FirstLine = "vatSys Logger audio 1" + NewLine;

        private const string NewLine = "\r\n";
        private const string Extension = ".audio";
        private const string RecordingExtension = ".txt";
        private const string LastFrameMark = "1";

        /// <summary>
        /// Writes the voice frames of one audio file, in the order given. A frame that does not
        /// carry on from the one before it starts a new transmission line.
        /// </summary>
        public sealed class Writer
        {
            private VoiceFrame _first;
            private VoiceFrame _previous;

            /// <summary>The text of one voice frame, ending with a line terminator.</summary>
            public string Write(VoiceFrame frame)
            {
                var text = new StringBuilder();
                if (!CarriesOn(frame))
                {
                    _first = frame;
                    text.Append(RecordingFormat.WriteHeader(frame.Time, frame.Direction));
                    text.Append(' ').Append(SafeCallsign(frame.Callsign));
                    text.Append(' ').Append(frame.SequenceCounter.ToString(CultureInfo.InvariantCulture));
                    for (var i = 0; i < frame.Frequencies.Count; i++)
                    {
                        text.Append(i == 0 ? ' ' : ',');
                        text.Append(frame.Frequencies[i].Hertz.ToString(CultureInfo.InvariantCulture));
                        text.Append(':');
                        text.Append(frame.Frequencies[i].DistanceRatio.ToString("R", CultureInfo.InvariantCulture));
                    }

                    text.Append(NewLine);
                }

                _previous = frame;
                text.Append(Milliseconds(frame.Time - _first.Time).ToString(CultureInfo.InvariantCulture));
                text.Append(' ').Append(Convert.ToBase64String(frame.Opus));
                if (frame.IsLast)
                {
                    text.Append(' ').Append(LastFrameMark);
                }

                return text.Append(NewLine).ToString();
            }

            /// <summary>
            /// True when the frame is the next one of the transmission being written: the same
            /// speaker on the same frequencies, with the next sequence counter.
            /// </summary>
            private bool CarriesOn(VoiceFrame frame)
            {
                if (_previous == null || _previous.IsLast
                    || frame.Direction != _previous.Direction
                    || SafeCallsign(frame.Callsign) != SafeCallsign(_previous.Callsign)
                    || frame.SequenceCounter != unchecked(_previous.SequenceCounter + 1)
                    || frame.SequenceCounter == 0
                    || frame.Time < _first.Time
                    || frame.Frequencies.Count != _previous.Frequencies.Count)
                {
                    return false;
                }

                for (var i = 0; i < frame.Frequencies.Count; i++)
                {
                    if (frame.Frequencies[i].Hertz != _previous.Frequencies[i].Hertz)
                    {
                        return false;
                    }
                }

                return true;
            }

            private static long Milliseconds(TimeSpan span)
            {
                return span.Ticks / TimeSpan.TicksPerMillisecond;
            }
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
            Transmission transmission = null;
            for (var i = 1; i < completeLines; i++)
            {
                var line = lines[i].TrimEnd('\r');
                if (line.StartsWith("[", StringComparison.Ordinal))
                {
                    // A transmission line that cannot be read takes its frames with it.
                    transmission = TryReadTransmission(line, out var started) ? started : null;
                }
                else if (transmission != null)
                {
                    if (TryReadFrame(line, transmission, out var frame))
                    {
                        result.Add(frame);
                    }

                    // A line that is not a voice frame still stood where one was.
                    transmission.NextSequenceCounter = unchecked(transmission.NextSequenceCounter + 1);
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

        private static bool TryReadTransmission(string line, out Transmission transmission)
        {
            transmission = null;
            if (line.Length <= RecordingFormat.HeaderLength
                || !RecordingFormat.TryReadHeader(line.Substring(0, RecordingFormat.HeaderLength), out var time, out var direction))
            {
                return false;
            }

            // The header is followed by a space, so the first part is empty.
            var fields = line.Substring(RecordingFormat.HeaderLength).Split(' ');
            if (fields.Length != 4 || fields[0].Length != 0 || fields[1].Length == 0
                || !uint.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var sequenceCounter)
                || !TryReadFrequencies(fields[3], out var frequencies))
            {
                return false;
            }

            transmission = new Transmission
            {
                Time = time,
                Direction = direction,
                Callsign = fields[1],
                NextSequenceCounter = sequenceCounter,
                Frequencies = frequencies,
            };
            return true;
        }

        private static bool TryReadFrame(string line, Transmission transmission, out VoiceFrame frame)
        {
            frame = null;
            var fields = line.Split(' ');
            if (fields.Length < 2 || fields.Length > 3
                || !uint.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds)
                || !TryReadBase64(fields[1], out var opus)
                || (fields.Length == 3 && fields[2] != LastFrameMark))
            {
                return false;
            }

            frame = new VoiceFrame(
                transmission.Time.AddMilliseconds(milliseconds), transmission.Direction, transmission.Callsign,
                transmission.NextSequenceCounter, fields.Length == 3, transmission.Frequencies, opus);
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

        /// <summary>What the voice frames below one transmission line share.</summary>
        private sealed class Transmission
        {
            public DateTime Time;
            public PacketDirection Direction;
            public string Callsign;
            public uint NextSequenceCounter;
            public List<VoiceFrequency> Frequencies;
        }
    }
}
