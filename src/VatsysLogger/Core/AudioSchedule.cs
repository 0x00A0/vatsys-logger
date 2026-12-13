// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using System.Linq;

namespace VatsysLogger.Core
{
    /// <summary>What playback does with audio at one moment.</summary>
    internal struct AudioStep
    {
        private static readonly VoiceFrame[] None = new VoiceFrame[0];

        public AudioStep(IReadOnlyList<VoiceFrame> due, bool dropBuffered)
        {
            Due = due ?? None;
            DropBuffered = dropBuffered;
        }

        /// <summary>The voice frames to hand over now, in time order.</summary>
        public IReadOnlyList<VoiceFrame> Due { get; }

        /// <summary>
        /// Sound handed over earlier that has not been heard yet no longer belongs to the
        /// position and is to be thrown away, before <see cref="Due"/> is handed over.
        /// </summary>
        public bool DropBuffered { get; }
    }

    /// <summary>
    /// The audio schedule: which voice frames of a recording's audio playback hands over as the
    /// playback position moves. A frame is due when the position reaches its recorded time,
    /// counted from the recording's first packet. Frames are taken in time order whatever their
    /// order in the file; frames at the same time keep the file's order. A frame from before the
    /// first packet is left out. Audio is heard only at
    /// 1x, not paused, with Play audio selected; a frame the position passed while it was not
    /// heard, or in a jump, is never handed over late. Not thread-safe: the caller serialises
    /// calls.
    /// </summary>
    internal sealed class AudioSchedule
    {
        private readonly VoiceFrame[] _frames;
        private readonly DateTime _start;
        private int _next;
        // The last step was silent: the next one carries on from the position.
        private bool _comesBack;
        private bool _heard;
        private bool _drop;

        /// <param name="start">The time of the recording's first packet.</param>
        public AudioSchedule(IEnumerable<VoiceFrame> frames, DateTime start)
        {
            _frames = frames.Where(f => f.Time >= start).OrderBy(f => f.Time).ToArray();
            _start = start;
            ReceivedFrequencies = _frames
                .Where(f => f.Direction == PacketDirection.Received)
                .SelectMany(f => f.Frequencies)
                .Select(f => f.Hertz)
                .Distinct()
                .ToArray();
        }

        public bool HasFrames => _frames.Length > 0;

        /// <summary>Each frequency a received frame was heard on, once, in the order first seen.</summary>
        public IReadOnlyList<uint> ReceivedFrequencies { get; }

        /// <summary>The frames due at <paramref name="position"/>, and whether to drop buffered sound.</summary>
        public AudioStep Take(TimeSpan position, int speed, bool paused, bool playAudio)
        {
            if (paused || speed != 1 || !playAudio)
            {
                // Going silent: what is buffered would otherwise be heard after coming back.
                var stop = _heard;
                _heard = false;
                _comesBack = true;
                return new AudioStep(null, stop);
            }

            if (_comesBack)
            {
                SkipBefore(position);
                _comesBack = false;
            }

            var first = _next;
            while (_next < _frames.Length && _frames[_next].Time - _start <= position)
            {
                _next++;
            }

            var drop = _drop;
            _drop = false;
            _heard = true;
            return new AudioStep(new ArraySegment<VoiceFrame>(_frames, first, _next - first), drop);
        }

        /// <summary>The position jumps forward to <paramref name="position"/>: frames before it are dropped.</summary>
        public void JumpTo(TimeSpan position)
        {
            SkipBefore(position);
            _comesBack = false;
            _drop = true;
        }

        private void SkipBefore(TimeSpan position)
        {
            while (_next < _frames.Length && _frames[_next].Time - _start < position)
            {
                _next++;
            }
        }
    }
}
