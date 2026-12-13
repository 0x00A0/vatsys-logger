// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using NAudio.CoreAudioApi;
using vatsys;
using VatsysLogger.Core;
using VatsysLogger.Internals;
using VatsysLogger.Transport;

namespace VatsysLogger
{
    /// <summary>
    /// Plays the audio of the selected recording in step with its playback server. A thread of
    /// its own asks the audio schedule every few milliseconds which voice frames are due at the
    /// server's position and hands them to the output. The output is open only while audio is
    /// heard: at 1x, playing, with Play audio selected. Each time it opens it takes the output
    /// device vatSys is set to at that moment. Nothing here can throw into vatSys; a
    /// failure leaves playback silent and is told once through <see cref="TakeNotice"/>.
    /// </summary>
    internal sealed class PlaybackAudio : IDisposable
    {
        /// <summary>Short enough that 20 ms frames are handed over without gaps.</summary>
        private const int StepMilliseconds = 5;

        private const string Unsupported = "Audio is off: this vatSys version is not supported.";

        private readonly object _gate = new object();
        private readonly AudioSchedule _schedule;
        private readonly PlaybackServer _server;
        private readonly Func<MMDevice> _device;
        private readonly Thread _thread;
        private volatile bool _selected = true;
        private volatile bool _stopped;
        private volatile string _notice;

        // Used on the audio thread only.
        private VoiceOutput _output;
        private bool _failed;

        private PlaybackAudio(AudioSchedule schedule, PlaybackServer server)
        {
            _schedule = schedule;
            _server = server;
            // Looked up here, on the GUI thread; without it the Windows default device is used.
            VatsysInternals.OutputDevice.TryGet(out _device);
            _thread = new Thread(Run) { IsBackground = true, Name = PluginInfo.DisplayName + " playback audio" };
            _thread.Start();
        }

        /// <summary>Whether Play audio is selected. Set on any thread.</summary>
        public bool Selected
        {
            get => _selected;
            set => _selected = value;
        }

        /// <summary>
        /// Reads the audio file beside the recording and starts playing it with the server.
        /// Returns null when there is no audio to play; <paramref name="notice"/> then says why
        /// if the controller should know.
        /// </summary>
        /// <param name="start">The time of the recording's first packet.</param>
        public static PlaybackAudio TryStart(string recordingPath, DateTime start, PlaybackServer server, out string notice)
        {
            notice = null;
            var path = AudioFileWriter.PathFor(recordingPath);
            if (!File.Exists(path))
            {
                return null;
            }

            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                notice = "The audio file could not be read: " + ex.Message;
                return null;
            }

            if (!AudioFormat.TryRead(text, out var frames))
            {
                notice = "The audio file is not " + PluginInfo.DisplayName + " audio; playback is silent.";
                return null;
            }

            var schedule = new AudioSchedule(frames, start);
            return schedule.HasFrames ? new PlaybackAudio(schedule, server) : null;
        }

        /// <summary>The server's position jumped forward to <paramref name="position"/>.</summary>
        public void JumpTo(TimeSpan position)
        {
            lock (_gate)
            {
                _schedule.JumpTo(position);
            }
        }

        /// <summary>What went wrong since the last call, or null. Audio stays silent after it.</summary>
        public string TakeNotice()
        {
            var notice = _notice;
            if (notice != null)
            {
                _notice = null;
            }

            return notice;
        }

        /// <summary>Stops the audio thread and closes the output.</summary>
        public void Dispose()
        {
            _stopped = true;
            _thread.Join(1000);
        }

        private void Run()
        {
            while (!_stopped)
            {
                try
                {
                    Step();
                }
                catch (Exception ex)
                {
                    Fail(ex);
                }

                Thread.Sleep(StepMilliseconds);
            }

            Fail(null);
        }

        private void Step()
        {
            var silent = _server.State != PlaybackServerState.Playing || _server.IsPaused;
            var speed = _server.Speed;
            var selected = _selected;
            AudioStep step;
            lock (_gate)
            {
                step = _schedule.Take(_server.Position, speed, silent, selected);
            }

            if (step.DropBuffered)
            {
                Close();
            }

            if (_failed || silent || speed != 1 || !selected)
            {
                return;
            }

            if (_output == null)
            {
                _output = Open();
            }

            _output.VolumeDecibels = VatsysVolume();
            foreach (var frame in step.Due)
            {
                _output.Add(frame);
            }
        }

        /// <summary>Closes the output for good; with an exception, also tells the controller once.</summary>
        private void Fail(Exception ex)
        {
            try
            {
                Close();
            }
            catch (Exception)
            {
                // Nothing more can be done with an output that will not close.
            }

            if (ex == null || _failed)
            {
                return;
            }

            _failed = true;
            _notice = ex is TypeLoadException || ex is MissingMemberException || ex is FileNotFoundException
                ? Unsupported
                : "Audio could not be played: " + ex.Message;
        }

        // Not inlined, so a library type that is not as expected fails here, inside Step's caller.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private VoiceOutput Open()
        {
            MMDevice device = null;
            try
            {
                device = _device?.Invoke();
            }
            catch (Exception)
            {
                // vatSys's device cannot be read right now: the Windows default device plays.
            }

            return new VoiceOutput(_schedule.ReceivedFrequencies, device);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void Close()
        {
            var output = _output;
            _output = null;
            output?.Dispose();
        }

        /// <summary>vatSys's AFV output volume in decibels, or 0 when it cannot be read.</summary>
        private static float VatsysVolume()
        {
            try
            {
                return AFV.OuputVolume;
            }
            catch (Exception)
            {
                return 0;
            }
        }
    }
}
