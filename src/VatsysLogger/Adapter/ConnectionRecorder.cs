// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Threading;
using RossCarlson.Vatsim.Network;
using vatsys;
using VatsysLogger.Core;
using VatsysLogger.Internals;

namespace VatsysLogger
{
    /// <summary>
    /// Records every connection of the main network session, one recording per connection.
    /// </summary>
    /// <remarks>
    /// vatSys raises <see cref="Network.Connected"/> on the network thread from inside the
    /// session's own connected callback, before the session starts reading from the socket.
    /// On a server that is not vatSys's local server, the login (<c>#AA</c>) is only sent in
    /// answer to the server's first packet, so subscribing here is in place before it.
    /// </remarks>
    internal sealed class ConnectionRecorder
    {
        private readonly object _gate = new object();
        private readonly Action<string> _saved;
        private readonly Func<bool> _playbackOffered;
        private FSDSession _session;
        private LiveRecording _recording;
        private RecordingFileWriter _writer;
        private VoiceFrameTap _voiceFrames;
        private AudioFileWriter _audioWriter;
        private int _reported;
        private int _audioReported;
        private volatile bool _enabled = true;
        private volatile bool _audioEnabled;

        /// <param name="saved">
        /// Called on a background thread with the full path of each recording once its file is
        /// closed. Not called for a connection that wrote no record.
        /// </param>
        /// <param name="playbackOffered">Whether Playback is offered now; read on the network thread.</param>
        public ConnectionRecorder(Action<string> saved, Func<bool> playbackOffered)
        {
            _saved = saved;
            _playbackOffered = playbackOffered;
        }

        /// <summary>
        /// Whether new connections are recorded. It is read only at connect: turning recording
        /// off during a connection lets the current recording finish, and the change takes
        /// effect at the next connect.
        /// </summary>
        public bool Enabled
        {
            get => _enabled;
            set => _enabled = value;
        }

        /// <summary>
        /// Whether the audio of new recordings is kept. Read only at connect, like
        /// <see cref="Enabled"/>.
        /// </summary>
        public bool AudioEnabled
        {
            get => _audioEnabled;
            set => _audioEnabled = value;
        }

        public void Start()
        {
            // Look the session up now so a missing target is reported at start, not at connect.
            VatsysInternals.MainSession.TryGet(out _);
            Network.Connected += OnConnected;
            AFV.Connected += OnVoiceConnected;
        }

        private void OnConnected(object sender, EventArgs e)
        {
            try
            {
                if (!VatsysInternals.MainSession.TryGet(out var mainSession))
                {
                    return;
                }

                var session = mainSession();
                if (session == null)
                {
                    return;
                }

                lock (_gate)
                {
                    if (ReferenceEquals(session, _session))
                    {
                        return;
                    }

                    Stop();

                    // vatSys has set its server for this connection by now. A playback is never recorded.
                    if (!_enabled || PlaybackServerEndpoint.IsPlaybackConnection(Network.ServerIP, _playbackOffered()))
                    {
                        return;
                    }

                    _session = session;
                    _recording = new LiveRecording();
                    _writer = new RecordingFileWriter(ReportOnce, _saved);
                    session.RawDataSent += OnSent;
                    session.RawDataReceived += OnReceived;
                    session.NetworkDisconnected += OnDisconnected;

                    // On its local server entry vatSys has already sent the login by now.
                    if (VatsysInternals.LocalServerLogin.TryGet(out var localServerLogin))
                    {
                        var login = localServerLogin();
                        if (login != null)
                        {
                            _writer.Enqueue(_recording.AddMissedLogin(
                                DateTime.UtcNow, login.Item1, login.Item2, login.Item3, login.Item4));
                        }
                    }

                    StartAudio();
                }
            }
            catch (Exception ex)
            {
                ReportOnce("Recording could not start: " + ex.Message);
            }
        }

        /// <summary>
        /// Starts keeping the audio of the recording that has just started. Called with the gate
        /// held. A failure here leaves the recording itself running.
        /// </summary>
        private void StartAudio()
        {
            try
            {
                // Looked up only when audio is wanted, so nothing is patched for anyone else.
                if (!_audioEnabled || !VatsysInternals.VoiceFrames.TryGet(out var voiceFrames))
                {
                    return;
                }

                var recording = _writer;
                var audio = new AudioFileWriter(() => recording.FilePath, ReportAudioOnce);
                _audioWriter = audio;
                _voiceFrames = voiceFrames;
                voiceFrames.Start(audio.Enqueue);
            }
            catch (Exception ex)
            {
                ReportAudioOnce("Audio could not be recorded: " + ex.Message);
            }
        }

        /// <summary>vatSys may have a new sound card by the time its voice client connects.</summary>
        private void OnVoiceConnected(object sender, EventArgs e)
        {
            try
            {
                lock (_gate)
                {
                    _voiceFrames?.Renew();
                }
            }
            catch (Exception)
            {
                // Nothing may travel back into vatSys.
            }
        }

        private void ReportAudioOnce(string message)
        {
            if (Interlocked.Exchange(ref _audioReported, 1) == 0)
            {
                VatsysInternals.Report(message);
            }
        }

        /// <summary>Tells the controller about a recording failure, once per vatSys run.</summary>
        private void ReportOnce(string message)
        {
            if (Interlocked.Exchange(ref _reported, 1) == 0)
            {
                VatsysInternals.Report(message);
            }
        }

        private void OnSent(object sender, RawDataEventArgs e)
        {
            Take(sender, PacketDirection.Sent, e);
        }

        private void OnReceived(object sender, RawDataEventArgs e)
        {
            Take(sender, PacketDirection.Received, e);
        }

        /// <summary>Runs on the network thread: timestamp, redact and queue, nothing more.</summary>
        private void Take(object sender, PacketDirection direction, RawDataEventArgs e)
        {
            try
            {
                lock (_gate)
                {
                    if (!ReferenceEquals(sender, _session) || e?.Data == null)
                    {
                        return;
                    }

                    foreach (var record in _recording.Add(DateTime.UtcNow, direction, e.Data))
                    {
                        _writer.Enqueue(record);
                    }
                }
            }
            catch (Exception)
            {
                // Nothing may travel back into vatSys.
            }
        }

        private void OnDisconnected(object sender, NetworkEventArgs e)
        {
            try
            {
                lock (_gate)
                {
                    if (ReferenceEquals(sender, _session))
                    {
                        Stop();
                    }
                }
            }
            catch (Exception)
            {
                // Nothing may travel back into vatSys.
            }
        }

        /// <summary>Ends the current recording, if any. Called with the gate held.</summary>
        private void Stop()
        {
            if (_session == null)
            {
                return;
            }

            _session.RawDataSent -= OnSent;
            _session.RawDataReceived -= OnReceived;
            _session.NetworkDisconnected -= OnDisconnected;
            _writer.Complete();
            StopAudio();
            _session = null;
            _recording = null;
            _writer = null;
        }

        private void StopAudio()
        {
            try
            {
                _voiceFrames?.Stop();
            }
            catch (Exception)
            {
                // The sound card is gone; there is nothing left to take the handler off.
            }

            _audioWriter?.Complete();
            _voiceFrames = null;
            _audioWriter = null;
        }
    }
}
