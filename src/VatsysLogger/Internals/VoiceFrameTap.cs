// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using GeoVR.Client;
using GeoVR.Shared;
using HarmonyLib;
using vatsys;
using VatsysLogger.Core;
using static VatsysLogger.Internals.TypedMember;

namespace VatsysLogger.Internals
{
    /// <summary>
    /// The two readers behind <see cref="VatsysInternals.VoiceFrames"/>.
    /// <para>
    /// Received: a patch that only reads, after the AFV library's public
    /// <c>void SoundcardSampleProvider.AddOpusSamples(IAudioDto, List&lt;RxTransceiverDto&gt;)</c>,
    /// which takes every received voice frame. It changes no argument and no result.
    /// </para>
    /// <para>
    /// Transmitted: a handler on the library's non-public event <c>Soundcard.RadioTxAvailable</c>,
    /// raised with each encoded frame while the controller transmits. Its event arguments are a
    /// non-public type with a property <c>RadioTx</c> of the public type <c>RadioTxDto</c>. The
    /// sound card is reached through vatSys's non-public <c>AFV.instance</c>, its field
    /// <c>Client</c> and its field <c>MainSoundcardIndex</c>.
    /// </para>
    /// Both run on vatSys's audio threads: they stamp the time, copy the frame and hand it over.
    /// </summary>
    internal sealed class VoiceFrameTap
    {
        private const string Id = "VatsysLogger.VoiceFrames";

        /// <summary>The controller's own voice is kept as a clean signal.</summary>
        private const float OwnDistanceRatio = 1f;

        private static volatile Action<VoiceFrame> _sink;
        private static PropertyInfo _radioTx;

        private readonly object _gate = new object();
        private readonly FieldInfo _afv;
        private readonly FieldInfo _client;
        private readonly FieldInfo _mainSoundcardIndex;
        private readonly EventInfo _transmitted;
        private readonly Delegate _onTransmitted;
        private Soundcard _subscribed;

        private VoiceFrameTap(
            FieldInfo afv, FieldInfo client, FieldInfo mainSoundcardIndex, EventInfo transmitted, Delegate onTransmitted)
        {
            _afv = afv;
            _client = client;
            _mainSoundcardIndex = mainSoundcardIndex;
            _transmitted = transmitted;
            _onTransmitted = onTransmitted;
        }

        /// <summary>Patches the library, or gives null when the members are not as expected or patching fails.</summary>
        public static VoiceFrameTap Apply()
        {
            var received = Method(
                typeof(SoundcardSampleProvider).GetMethod(
                    "AddOpusSamples", PublicInstance, null, new[] { typeof(IAudioDto), typeof(List<RxTransceiverDto>) }, null),
                typeof(void));
            var afv = Field(typeof(AFV).GetField("instance", HiddenStatic), typeof(AFV));
            var client = Field(typeof(AFV).GetField("Client", HiddenInstance), typeof(NAudioUserClient));
            var mainSoundcardIndex = Field(typeof(AFV).GetField("MainSoundcardIndex", HiddenInstance), typeof(int));
            var transmitted = typeof(Soundcard).GetEvent("RadioTxAvailable", HiddenInstance);
            if (received == null || afv == null || client == null || mainSoundcardIndex == null || transmitted == null
                || transmitted.GetAddMethod(true) == null || transmitted.GetRemoveMethod(true) == null)
            {
                return null;
            }

            var handlerType = transmitted.EventHandlerType;
            if (!handlerType.IsGenericType || handlerType.GetGenericTypeDefinition() != typeof(EventHandler<>))
            {
                return null;
            }

            var radioTx = handlerType.GetGenericArguments()[0].GetProperty("RadioTx", HiddenInstance | BindingFlags.Public);
            if (radioTx == null || radioTx.PropertyType != typeof(RadioTxDto) || !radioTx.CanRead)
            {
                return null;
            }

            // The arguments type is not public, so the handler is bound here. This throws, and
            // the target is missing, when the event no longer takes (object, EventArgs).
            var onTransmitted = Delegate.CreateDelegate(
                handlerType, typeof(VoiceFrameTap).GetMethod(nameof(OnTransmitted), HiddenStatic));
            _radioTx = radioTx;

            EmbeddedHarmony.MakeLoadable();
            Patch(received);
            return new VoiceFrameTap(afv, client, mainSoundcardIndex, transmitted, onTransmitted);
        }

        /// <summary>Starts handing every voice frame to <paramref name="sink"/>, which is called on vatSys's audio threads.</summary>
        public void Start(Action<VoiceFrame> sink)
        {
            _sink = sink;
            Renew();
        }

        /// <summary>
        /// Moves the handler for transmitted frames to vatSys's current sound card. vatSys makes
        /// a new one whenever it restarts its audio client.
        /// </summary>
        public void Renew()
        {
            lock (_gate)
            {
                if (_sink == null)
                {
                    return;
                }

                var current = CurrentSoundcard();
                if (ReferenceEquals(current, _subscribed))
                {
                    return;
                }

                Unsubscribe();
                if (current != null)
                {
                    _transmitted.GetAddMethod(true).Invoke(current, new object[] { _onTransmitted });
                    _subscribed = current;
                }
            }
        }

        /// <summary>Stops handing frames over and takes the handler off the sound card.</summary>
        public void Stop()
        {
            lock (_gate)
            {
                _sink = null;
                Unsubscribe();
            }
        }

        private Soundcard CurrentSoundcard()
        {
            var afv = _afv.GetValue(null);
            var client = afv == null ? null : _client.GetValue(afv) as NAudioUserClient;
            if (client == null)
            {
                return null;
            }

            var soundcards = client.Soundcards;
            var index = (int)_mainSoundcardIndex.GetValue(afv);
            return index >= 0 && index < soundcards.Length ? soundcards[index] : null;
        }

        /// <summary>Called with the gate held.</summary>
        private void Unsubscribe()
        {
            if (_subscribed != null)
            {
                _transmitted.GetRemoveMethod(true).Invoke(_subscribed, new object[] { _onTransmitted });
                _subscribed = null;
            }
        }

        /// <summary>Kept out of <see cref="Apply"/> so that Harmony is asked for only after it is loadable.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Patch(MethodInfo received)
        {
            new Harmony(Id).Patch(
                received, postfix: new HarmonyMethod(typeof(VoiceFrameTap).GetMethod(nameof(AfterAddOpusSamples), HiddenStatic)));
        }

        /// <summary>Runs inside vatSys after <c>AddOpusSamples</c>. Reads its arguments, changes nothing.</summary>
        private static void AfterAddOpusSamples(IAudioDto audioDto, List<RxTransceiverDto> rxTransceivers)
        {
            try
            {
                var sink = _sink;
                if (sink == null || audioDto?.Audio == null || rxTransceivers == null)
                {
                    return;
                }

                var time = DateTime.UtcNow;
                var heard = new List<VoiceFrequency>(rxTransceivers.Count);
                foreach (var transceiver in rxTransceivers)
                {
                    heard.Add(new VoiceFrequency(transceiver.Frequency, transceiver.DistanceRatio));
                }

                Hand(sink, time, PacketDirection.Received, audioDto.Callsign, audioDto, VoiceFrequency.Kept(heard, AtisMonitorHertz()));
            }
            catch (Exception)
            {
                // Nothing may travel back into vatSys.
            }
        }

        /// <summary>Runs inside vatSys while the controller transmits.</summary>
        private static void OnTransmitted(object sender, EventArgs e)
        {
            try
            {
                var sink = _sink;
                if (sink == null || !(_radioTx.GetValue(e) is RadioTxDto frame) || frame.Audio == null)
                {
                    return;
                }

                var time = DateTime.UtcNow;
                var selected = new List<VoiceFrequency>();
                foreach (var frequency in Audio.VSCSFrequencies)
                {
                    if (frequency.Transmit)
                    {
                        selected.Add(new VoiceFrequency(frequency.Frequency, OwnDistanceRatio));
                    }
                }

                Hand(sink, time, PacketDirection.Sent, Network.Callsign, frame, VoiceFrequency.Kept(selected, null));
            }
            catch (Exception)
            {
                // Nothing may travel back into vatSys.
            }
        }

        private static void Hand(
            Action<VoiceFrame> sink, DateTime time, PacketDirection direction, string callsign, IAudioDto frame,
            IReadOnlyList<VoiceFrequency> frequencies)
        {
            if (frequencies.Count == 0)
            {
                return;
            }

            // The library may use its buffer again, so the bytes are copied.
            sink(new VoiceFrame(
                time, direction, callsign, frame.SequenceCounter, frame.LastPacket, frequencies, (byte[])frame.Audio.Clone()));
        }

        /// <summary>The frequency of vatSys's ATIS monitor, or null when it listens to none.</summary>
        private static uint? AtisMonitorHertz()
        {
            var monitor = Audio.VSCSATISMonitor;
            return monitor == null || ReferenceEquals(monitor, VSCSFrequency.None) ? (uint?)null : monitor.Frequency;
        }
    }
}
