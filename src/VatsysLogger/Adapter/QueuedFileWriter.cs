// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;

namespace VatsysLogger
{
    /// <summary>
    /// Writes items to one file as text. Items are queued from any thread; one background
    /// thread drains the queue, creating the file at the first item and writing each item as it
    /// comes, so a crash leaves a readable file. With no item there is no file.
    /// </summary>
    internal sealed class QueuedFileWriter<T>
    {
        private readonly BlockingCollection<T> _queue = new BlockingCollection<T>();
        private readonly Func<T, StreamWriter> _create;
        private readonly Func<T, string> _text;
        private readonly Action<string> _failed;
        private readonly Action<string> _closed;

        /// <param name="create">Opens the file for its first item, with automatic flushing. Runs on the writer thread.</param>
        /// <param name="text">The text of one item.</param>
        /// <param name="failed">Called once on the writer thread, with the reason, when creating or writing fails. Nothing is written after that.</param>
        /// <param name="closed">Called on the writer thread with the full path once the file is closed. Not called when nothing was written.</param>
        public QueuedFileWriter(
            string threadName, Func<T, StreamWriter> create, Func<T, string> text, Action<string> failed, Action<string> closed)
        {
            _create = create;
            _text = text;
            _failed = failed;
            _closed = closed;
            new Thread(Drain) { IsBackground = true, Name = threadName }.Start();
        }

        /// <summary>Queues an item. Throws after <see cref="Complete"/>.</summary>
        public void Enqueue(T item)
        {
            _queue.Add(item);
        }

        /// <summary>Ends the file. Items already queued are still written.</summary>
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
                foreach (var item in _queue.GetConsumingEnumerable())
                {
                    if (failed)
                    {
                        continue;
                    }

                    try
                    {
                        if (file == null)
                        {
                            file = _create(item);
                        }

                        file.Write(_text(item));
                        written = ((FileStream)file.BaseStream).Name;
                    }
                    catch (Exception ex)
                    {
                        failed = true;
                        _failed(ex.Message);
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
                    // The items written so far are already flushed.
                }

                try
                {
                    if (written != null)
                    {
                        _closed(written);
                    }
                }
                catch (Exception)
                {
                    // Nothing may escape this thread.
                }
            }
        }
    }
}
