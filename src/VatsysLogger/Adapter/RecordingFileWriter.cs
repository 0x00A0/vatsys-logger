// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using VatsysLogger.Core;

namespace VatsysLogger
{
    /// <summary>
    /// Writes one recording to disk through a <see cref="QueuedFileWriter{T}"/>. Once the file
    /// is closed it tells its owner where the recording is, if at least one record was written.
    /// </summary>
    internal sealed class RecordingFileWriter
    {
        private readonly QueuedFileWriter<RecordedPacket> _writer;
        private volatile string _filePath;

        /// <param name="report">Called on the writer thread when a write fails.</param>
        /// <param name="saved">
        /// Called on the writer thread with the full path once the file is closed. Not called
        /// when no record was written.
        /// </param>
        public RecordingFileWriter(Action<string> report, Action<string> saved)
        {
            _writer = new QueuedFileWriter<RecordedPacket>(
                PluginInfo.DisplayName + " recording",
                Create,
                RecordingFormat.Write,
                reason => report("Recording stopped: " + reason),
                saved);
        }

        /// <summary>The <c>Recordings</c> folder under the controller's <c>vatSys Files</c> folder.</summary>
        public static string RecordingsFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "vatSys Files", "Recordings");

        /// <summary>The full path of the recording's file, or null while it has none yet.</summary>
        public string FilePath => _filePath;

        /// <summary>Queues a record. Not called after <see cref="Complete"/>.</summary>
        public void Enqueue(RecordedPacket packet)
        {
            _writer.Enqueue(packet);
        }

        /// <summary>Ends the recording. Records already queued are still written.</summary>
        public void Complete()
        {
            _writer.Complete();
        }

        /// <summary>The first record is the controller's own login, which names the file.</summary>
        private StreamWriter Create(RecordedPacket first)
        {
            var folder = RecordingsFolder;
            Directory.CreateDirectory(folder);
            var refused = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (true)
            {
                var name = RecordingFormat.FileName(
                    first.Time,
                    Login.Callsign(first.Packet),
                    candidate => refused.Contains(candidate) || File.Exists(Path.Combine(folder, candidate)));
                try
                {
                    var stream = new FileStream(
                        Path.Combine(folder, name), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
                    _filePath = stream.Name;
                    return new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
                }
                catch (IOException) when (File.Exists(Path.Combine(folder, name)))
                {
                    // Another vatSys took the name between the check and the create.
                    refused.Add(name);
                }
            }
        }
    }
}
