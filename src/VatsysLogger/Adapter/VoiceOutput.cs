// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using Concentus.Structs;
using GeoVR.Client;
using GeoVR.Shared;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using VatsysLogger.Core;

namespace VatsysLogger
{
    /// <summary>
    /// Makes recorded voice frames heard. Received frames go to an instance of our own of the
    /// AFV library's mixing class, with one receiver per frequency, so decoding and every radio
    /// effect are the library's. Frames the recorded controller transmitted are decoded with the
    /// decoder the library uses and mixed in unchanged, without radio effects. The sum plays on
    /// an output of our own. vatSys's AFV client is not touched and nothing is sent anywhere.
    /// Not thread-safe: one thread feeds it.
    /// </summary>
    internal sealed class VoiceOutput : IDisposable
    {
        private const int SampleRate = 48000;
        private const int FrameSamples = 960;
        private const int OutputLatencyMilliseconds = 100;

        /// <summary>
        /// Silence put before the controller's own voice when none is waiting, so a frame that
        /// is fed a little late does not leave a gap in the middle of a word.
        /// </summary>
        private const int OwnVoiceLeadMilliseconds = 60;

        private readonly SoundcardSampleProvider _radio;
        private readonly Dictionary<uint, ushort> _receivers = new Dictionary<uint, ushort>();
        private readonly BufferedWaveProvider _ownVoice;
        private readonly OpusDecoder _decoder = new OpusDecoder(SampleRate, 1);
        private readonly short[] _decoded = new short[FrameSamples];
        private readonly float[] _samples = new float[FrameSamples];
        private readonly byte[] _bytes = new byte[FrameSamples * sizeof(float)];
        private readonly VolumeSampleProvider _volume;
        private readonly WasapiOut _output;

        /// <param name="frequencies">Each frequency, in Hz, a received frame can be on.</param>
        /// <param name="device">The device to play on, or null for the Windows default device.</param>
        public VoiceOutput(IReadOnlyList<uint> frequencies, MMDevice device)
        {
            var tuned = new List<TransceiverDto>();
            foreach (var hertz in frequencies)
            {
                var id = (ushort)(_receivers.Count + 1);
                _receivers[hertz] = id;
                tuned.Add(new TransceiverDto { ID = id, Frequency = hertz });
            }

            _radio = new SoundcardSampleProvider(SampleRate, new List<ushort>(_receivers.Values), (s, e) => { });
            _radio.UpdateTransceivers(tuned);

            _ownVoice = new BufferedWaveProvider(_radio.WaveFormat) { DiscardOnBufferOverflow = true };
            var mix = new MixingSampleProvider(new[] { _radio, _ownVoice.ToSampleProvider() });
            _volume = new VolumeSampleProvider(mix);

            _output = device == null
                ? new WasapiOut(AudioClientShareMode.Shared, true, OutputLatencyMilliseconds)
                : new WasapiOut(device, AudioClientShareMode.Shared, true, OutputLatencyMilliseconds);
            try
            {
                _output.Init(new MonoToStereoSampleProvider(_volume));
                _output.Play();
            }
            catch (Exception)
            {
                _output.Dispose();
                throw;
            }
        }

        /// <summary>How loud, in decibels as vatSys keeps its AFV volume: 0 leaves the sound as it is.</summary>
        public float VolumeDecibels
        {
            set => _volume.Volume = (float)Math.Pow(10, value / 20);
        }

        public void Add(VoiceFrame frame)
        {
            if (frame.Direction == PacketDirection.Sent)
            {
                AddOwnVoice(frame.Opus);
                return;
            }

            var heard = new List<RxTransceiverDto>(frame.Frequencies.Count);
            foreach (var frequency in frame.Frequencies)
            {
                if (_receivers.TryGetValue(frequency.Hertz, out var id))
                {
                    heard.Add(new RxTransceiverDto { ID = id, Frequency = frequency.Hertz, DistanceRatio = frequency.DistanceRatio });
                }
            }

            _radio.AddOpusSamples(new Heard(frame), heard);
        }

        public void Dispose()
        {
            _output.Dispose();
        }

        private void AddOwnVoice(byte[] opus)
        {
            var count = _decoder.Decode(opus, 0, opus.Length, _decoded, 0, FrameSamples);
            for (var i = 0; i < count; i++)
            {
                _samples[i] = _decoded[i] / 32768f;
            }

            if (_ownVoice.BufferedBytes == 0)
            {
                var lead = new byte[SampleRate / 1000 * OwnVoiceLeadMilliseconds * sizeof(float)];
                _ownVoice.AddSamples(lead, 0, lead.Length);
            }

            Buffer.BlockCopy(_samples, 0, _bytes, 0, count * sizeof(float));
            _ownVoice.AddSamples(_bytes, 0, count * sizeof(float));
        }

        /// <summary>A recorded frame in the shape the library takes.</summary>
        private sealed class Heard : IAudioDto
        {
            public Heard(VoiceFrame frame)
            {
                Callsign = frame.Callsign;
                SequenceCounter = frame.SequenceCounter;
                Audio = frame.Opus;
                LastPacket = frame.IsLast;
            }

            public string Callsign { get; set; }

            public uint SequenceCounter { get; set; }

            public byte[] Audio { get; set; }

            public bool LastPacket { get; set; }
        }
    }
}
