// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.IO;
using System.Text;
using System.Threading;
using VatsysLogger.Core;

namespace VatsysLogger
{
    /// <summary>
    /// Writes the audio of one recording to the file beside it through a
    /// <see cref="QueuedFileWriter{T}"/>. The file is created at the first voice frame.
    /// </summary>
    internal sealed class AudioFileWriter
    {
        private const int WaitForRecordingMilliseconds = 5000;
        private const int WaitStepMilliseconds = 50;

        private readonly QueuedFileWriter<VoiceFrame> _writer;
        private readonly Func<string> _recordingPath;

        // Used on the writer thread only.
        private readonly AudioFormat.Writer _format = new AudioFormat.Writer();

        /// <param name="recordingPath">The full path of the recording's file, or null while it has none yet.</param>
        /// <param name="report">Called on the writer thread when a write fails.</param>
        public AudioFileWriter(Func<string> recordingPath, Action<string> report)
        {
            _recordingPath = recordingPath;
            _writer = new QueuedFileWriter<VoiceFrame>(
                PluginInfo.DisplayName + " audio",
                Create,
                _format.Write,
                reason => report("Audio recording stopped: " + reason),
                path => { });
        }

        /// <summary>The audio file's full path for the recording at this full path.</summary>
        public static string PathFor(string recordingPath)
        {
            return Path.Combine(Path.GetDirectoryName(recordingPath), AudioFormat.FileName(Path.GetFileName(recordingPath)));
        }

        /// <summary>Queues a voice frame. Throws after <see cref="Complete"/>.</summary>
        public void Enqueue(VoiceFrame frame)
        {
            _writer.Enqueue(frame);
        }

        /// <summary>Ends the audio. Voice frames already queued are still written.</summary>
        public void Complete()
        {
            _writer.Complete();
        }

        private StreamWriter Create(VoiceFrame first)
        {
            // The recording's file is created on another thread, at the login. Voice comes later
            // than the login, so the wait is a matter of milliseconds if it happens at all.
            var recordingPath = _recordingPath();
            for (var waited = 0; recordingPath == null && waited < WaitForRecordingMilliseconds; waited += WaitStepMilliseconds)
            {
                Thread.Sleep(WaitStepMilliseconds);
                recordingPath = _recordingPath();
            }

            if (recordingPath == null)
            {
                throw new IOException("the recording has no file.");
            }

            var stream = new FileStream(PathFor(recordingPath), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            var file = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
            file.Write(AudioFormat.FirstLine);
            return file;
        }
    }
}
