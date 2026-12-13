// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Reflection;
using NAudio.CoreAudioApi;
using RossCarlson.Vatsim.Network;
using vatsys;
using VatsysLogger.Core;
using static VatsysLogger.Internals.TypedMember;

namespace VatsysLogger.Internals
{
    /// <summary>
    /// The targets of this namespace, the only one that looks up non-public vatSys members. Every lookup is declared
    /// here as an <see cref="InternalTarget{T}"/>, so a vatSys update that removes a member
    /// turns one feature off instead of breaking vatSys.
    /// </summary>
    internal static class VatsysInternals
    {
        /// <summary>
        /// The non-public singleton <c>Network.Instance</c>, or null. Looked up here once because
        /// more than one target uses it.
        /// </summary>
        internal static readonly FieldInfo NetworkInstance = Field(typeof(Network).GetField("Instance", HiddenStatic), typeof(Network));

        /// <summary>
        /// The non-public address of vatSys's local server entry, <c>Network.LocalServerURL</c>, or
        /// null. Looked up here once because more than one target uses it.
        /// </summary>
        internal static readonly FieldInfo LocalServerAddress = Field(typeof(Network).GetField("LocalServerURL", HiddenStatic), typeof(string));

        /// <summary>
        /// Reads the network session of the main (controlling) connection: the non-public
        /// singleton <c>Network.Instance</c>, then its <c>VATSIM</c> field. vatSys puts a new
        /// session there on every connect, so the reader is called each time. The ATIS
        /// connection keeps its own session elsewhere and is never reached through this.
        /// </summary>
        internal static readonly InternalTarget<Func<FSDSession>> MainSession = Target<Func<FSDSession>>("Recording", () =>
        {
            var instance = NetworkInstance;
            var session = Field(typeof(Network).GetField("VATSIM", HiddenInstance), typeof(FSDSession));
            if (instance == null || session == null)
            {
                return null;
            }

            return () =>
            {
                var network = instance.GetValue(null);
                return network == null ? null : session.GetValue(network) as FSDSession;
            };
        });

        /// <summary>
        /// Reads the fields of the login vatSys has just sent on its local server entry, or
        /// null when the current connection is to any other server. On that entry vatSys sends
        /// the login before it tells plugins about the connection, so it cannot be seen on the
        /// wire. Returns callsign, real name, CID and rating; the password is never read.
        /// </summary>
        internal static readonly InternalTarget<Func<Tuple<string, string, string, int>>> LocalServerLogin =
            Target<Func<Tuple<string, string, string, int>>>("Recording on the vatSys local server entry", () =>
            {
                var localAddress = LocalServerAddress;
                var realName = Field(typeof(Network).GetField("realName", HiddenStatic), typeof(string));
                var cid = Field(typeof(Network).GetField("controllerID", HiddenStatic), typeof(string));
                var rating = Field(typeof(Network).GetField("rating", HiddenStatic), typeof(NetworkRating));
                if (localAddress == null || realName == null || cid == null || rating == null)
                {
                    return null;
                }

                return () =>
                {
                    if (Network.ServerIP != localAddress.GetValue(null) as string)
                    {
                        return null;
                    }

                    return Tuple.Create(
                        Network.Callsign,
                        realName.GetValue(null) as string,
                        cid.GetValue(null) as string,
                        Convert.ToInt32(rating.GetValue(null)));
                };
            });

        /// <summary>
        /// Everything playback needs from inside vatSys, as one target: offering the Playback
        /// server in the connect window, the connect window's login fields, and the login vatSys
        /// holds and saves. See <see cref="PlaybackAccess"/> for the members.
        /// </summary>
        internal static readonly InternalTarget<PlaybackAccess> Playback = Target("Playback", PlaybackAccess.Resolve);

        /// <summary>
        /// Correct ground speed, vertical speed and history dots while playback runs faster than
        /// 1x: a patch on the non-public static <c>RDP.CalculateGroundSpeed</c> and
        /// <c>RDP.ProcessTrack</c> and on <c>RDP.RadarTrack.AddPositionHistory</c>, see
        /// <see cref="PlaybackSpeedPatch"/>. The public API only lets a plugin change a track
        /// after vatSys has drawn it and checked its alerts with speeds that are too high.
        /// When this is missing the controller can play at 1x only and is told once.
        /// </summary>
        internal static readonly InternalTarget<PlaybackSpeedPatch> PlaybackSpeed = Target("Playback faster than 1x", PlaybackSpeedPatch.Apply);

        /// <summary>
        /// Showing the recorded controller's own text messages and the text received on radio
        /// frequencies during playback, see <see cref="PlaybackMessageDisplay"/>. When this is
        /// missing playback shows only the messages vatSys takes from a packet.
        /// </summary>
        internal static readonly InternalTarget<Action<PlaybackMessage>> SendMessage =
            Target("Text messages in playback", PlaybackMessageDisplay.Resolve);

        /// <summary>
        /// The Suppress alerts option of playback: a patch on <c>Alerts.AddAlert</c>, see
        /// <see cref="AlertSuppressionPatch"/>. The public API has no call that keeps vatSys
        /// from raising alerts. When this is missing the option cannot be selected.
        /// </summary>
        internal static readonly InternalTarget<AlertSuppressionPatch> AlertSuppression =
            Target("Suppressing alerts in playback", AlertSuppressionPatch.Apply);

        /// <summary>
        /// Keeping the picture as it is while playback is paused: a patch that skips the vatSys
        /// methods which remove aircraft and controllers and coast tracks when no position
        /// arrives, see <see cref="PauseFreezePatch"/>. vatSys runs them on its own timers and
        /// the public API cannot hold them. When this is missing, aircraft leave the screen and
        /// the controller's own aircraft are released during a pause of more than 30 s.
        /// </summary>
        internal static readonly InternalTarget<PauseFreezePatch> PauseFreeze =
            Target("Keeping aircraft during a paused playback", PauseFreezePatch.Apply);

        /// <summary>
        /// The recorded time on messages and on the menu bar clock during playback: a patch
        /// after the <c>GenericMessage</c> constructor and <c>MainForm.UpdateClock</c>, see
        /// <see cref="PlaybackClockPatch"/>. vatSys reads the computer's clock in both and the
        /// public API cannot change either. When this is missing both show the time of playing.
        /// </summary>
        internal static readonly InternalTarget<PlaybackClockPatch> PlaybackClock =
            Target("Recorded time in playback", PlaybackClockPatch.Apply);

        /// <summary>
        /// Reading the voice frames heard and spoken on the radio frequencies while recording:
        /// a patch that only reads on the AFV library's <c>SoundcardSampleProvider.AddOpusSamples</c>
        /// and a handler on its non-public event <c>Soundcard.RadioTxAvailable</c>, see
        /// <see cref="VoiceFrameTap"/>. The public API tells a plugin who is speaking on which
        /// frequency but hands out no voice. When this is missing no audio is recorded; the
        /// recording itself is made as usual.
        /// </summary>
        internal static readonly InternalTarget<VoiceFrameTap> VoiceFrames = Target("Recording audio", VoiceFrameTap.Apply);

        /// <summary>
        /// Reads the main output device chosen in vatSys's audio settings: the non-public
        /// singleton <c>Audio.Instance</c>, its non-public property <c>OutputDevice</c> and that
        /// device's <c>MMDevice</c>. The reader gives null while vatSys has no device. The
        /// public API does not say which device the controller chose. When this is missing a
        /// recording's audio plays on the Windows default device.
        /// </summary>
        internal static readonly InternalTarget<Func<MMDevice>> OutputDevice = Target<Func<MMDevice>>("Playing audio on vatSys's output device", () =>
        {
            var instance = Field(typeof(Audio).GetField("Instance", HiddenStatic), typeof(Audio));
            var chosen = typeof(Audio).GetProperty("OutputDevice", HiddenInstance);
            var device = chosen?.PropertyType.GetProperty("MMDevice", HiddenInstance | BindingFlags.Public);
            if (instance == null || device == null || !chosen.CanRead || !device.CanRead || device.PropertyType != typeof(MMDevice))
            {
                return null;
            }

            return () =>
            {
                var audio = instance.GetValue(null);
                var output = audio == null ? null : chosen.GetValue(audio);
                return output == null ? null : (MMDevice)device.GetValue(output);
            };
        });

        internal static void Report(string message)
        {
            try
            {
                Errors.Add(new Exception(message), PluginInfo.DisplayName);
            }
            catch (Exception)
            {
                // Nothing may travel back into vatSys.
            }
        }

        private static InternalTarget<T> Target<T>(string feature, Func<T> resolve) where T : class
        {
            return new InternalTarget<T>(feature, resolve, Report);
        }
    }
}
