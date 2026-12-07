// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using VatsysLogger.Core;
using VatsysLogger.Internals;

namespace VatsysLogger
{
    /// <summary>
    /// Writes one recording to disk. Records are queued from any thread; one background
    /// thread drains the queue, creating the file at the first record and flushing after
    /// every write so a crash leaves a readable recording. Once the file is closed it tells
    /// its owner where the recording is, if at least one record was written.
    /// </summary>
    internal sealed class RecordingFileWriter
    {
        private readonly BlockingCollection<RecordedPacket> _queue = new BlockingCollection<RecordedPacket>();
        private readonly Action<string> _report;
        private readonly Action<string> _saved;

        /// <param name="report">Called on the writer thread when a write fails.</param>
        /// <param name="saved">
        /// Called on the writer thread with the full path once the file is closed. Not called
        /// when no record was written.
        /// </param>
        public RecordingFileWriter(Action<string> report, Action<string> saved)
        {
            _report = report;
            _saved = saved;
            new Thread(Drain) { IsBackground = true, Name = PluginInfo.DisplayName + " recording" }.Start();
        }

        /// <summary>The <c>Recordings</c> folder under the controller's <c>vatSys Files</c> folder.</summary>
        public static string RecordingsFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "vatSys Files", "Recordings");

        /// <summary>Queues a record. Not called after <see cref="Complete"/>.</summary>
        public void Enqueue(RecordedPacket packet)
        {
            _queue.Add(packet);
        }

        /// <summary>Ends the recording. Records already queued are still written.</summary>
        public void Complete()
        {
            _queue.CompleteAdding();
        }

        private void Drain()
        {
            StreamWriter file = null;
            string written = null;
            var failed = false;
            try
            {
                foreach (var packet in _queue.GetConsumingEnumerable())
                {
                    if (failed)
                    {
                        continue;
                    }

                    try
                    {
                        if (file == null)
                        {
                            file = Create(packet);
                        }

                        file.Write(RecordingFormat.Write(packet));
                        written = ((FileStream)file.BaseStream).Name;
                    }
                    catch (Exception ex)
                    {
                        failed = true;
                        _report("Recording stopped: " + ex.Message);
                    }
                }
            }
            catch (Exception)
            {
                // Nothing may escape this thread: an unhandled exception would end vatSys.
            }
            finally
            {
                try
                {
                    file?.Dispose();
                }
                catch (Exception)
                {
                    // The records written so far are already flushed.
                }

                try
                {
                    if (written != null)
                    {
                        _saved(written);
                    }
                }
                catch (Exception)
                {
                    // Nothing may escape this thread.
                }
            }
        }

        /// <summary>The first record is the controller's own login, which names the file.</summary>
        private static StreamWriter Create(RecordedPacket first)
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
