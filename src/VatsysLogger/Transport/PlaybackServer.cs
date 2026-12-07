// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using VatsysLogger.Core;

namespace VatsysLogger.Transport
{
    /// <summary>Where a playback server is, as the playback window shows it.</summary>
    internal enum PlaybackServerState
    {
        /// <summary>No client has logged in yet.</summary>
        WaitingForClient,

        /// <summary>The client has logged in; the controller has not pressed Start.</summary>
        WaitingForStart,

        Playing,

        /// <summary>The last record has been played. The connection stays open.</summary>
        Finished,

        /// <summary>The server stopped; <see cref="PlaybackServer.Error"/> says why.</summary>
        Failed,
    }

    /// <summary>
    /// The playback server: a TCP listener that plays one recording to one loopback client at a
    /// time through a <see cref="PlaybackSession"/>. One background thread accepts, reads and
    /// paces. The playback clock starts when the client has logged in and the controller has
    /// pressed Start, whichever comes last. Pause, speed and jump may be called from any thread:
    /// they change the clock under a lock, and the server thread sends what became due at its
    /// next tick. Only the server thread touches the session and the socket.
    /// </summary>
    internal sealed class PlaybackServer : IDisposable
    {
        private const int TickMicroseconds = 20000;

        /// <summary>Text from the client still waiting for its line end, at most.</summary>
        private const int MaxPendingChars = 64 * 1024;

        private readonly IReadOnlyList<RecordedPacket> _recording;
        private readonly TcpListener _listener;
        private readonly string _address;
        private readonly object _gate = new object();

        /// <summary>Guards <see cref="_clock"/>; the wall time read inside it comes from <see cref="_wall"/>.</summary>
        private readonly object _clockGate = new object();
        private readonly Stopwatch _wall = Stopwatch.StartNew();

        /// <summary>Guards <see cref="_operations"/>, <see cref="_finished"/> and <see cref="_messages"/>.</summary>
        private readonly object _operationsGate = new object();
        private readonly List<RepeatedOperation> _operations = new List<RepeatedOperation>();
        private readonly List<RepeatedOperation> _finished = new List<RepeatedOperation>();
        private readonly List<PlaybackMessage> _messages = new List<PlaybackMessage>();
        private PlaybackClock _clock;
        private Thread _thread;
        private TcpClient _client;
        private volatile bool _stopping;
        private volatile bool _playbackBegun;
        private volatile PlaybackServerState _state;

        public PlaybackServer(IReadOnlyList<RecordedPacket> recording, IPAddress address, int port)
        {
            _recording = recording;
            _clock = new PlaybackClock(RecordingFormat.Length(recording));
            _listener = new TcpListener(address, port);
            _address = address.ToString();
        }

        /// <summary>Raised on the server thread whenever <see cref="State"/> changes.</summary>
        public event Action<PlaybackServerState> StateChanged;

        public PlaybackServerState State => _state;

        /// <summary>Why the server stopped, when <see cref="State"/> is <see cref="PlaybackServerState.Failed"/>.</summary>
        public string Error { get; private set; }

        /// <summary>The port the server listens on, once started.</summary>
        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        /// <summary>Starts listening. Throws <see cref="SocketException"/> when the address or port is taken.</summary>
        public void Start()
        {
            _listener.Start(1);
            _thread = new Thread(Run) { IsBackground = true, Name = PluginInfo.DisplayName + " playback server" };
            _thread.Start();
        }

        /// <summary>
        /// The controller has pressed Start for the current or next client. Cleared when a
        /// client that had logged in leaves, so a new connection waits for Start again.
        /// </summary>
        public bool IsPlaybackBegun => _playbackBegun;

        /// <summary>The controller pressed Start.</summary>
        public void BeginPlayback()
        {
            _playbackBegun = true;
        }

        /// <summary>The playback position now: playback time since the first record.</summary>
        public TimeSpan Position => OnClock((clock, wall) => clock.PositionAt(wall));

        /// <summary>The playback clock is stopped by <see cref="Pause"/>.</summary>
        public bool IsPaused => OnClock((clock, _) => clock.IsPaused);

        /// <summary>How many times faster than recorded playback runs.</summary>
        public int Speed => OnClock((clock, _) => clock.Speed);

        /// <summary>Stops the playback clock. Does nothing before it runs.</summary>
        public void Pause() => OnClock((clock, wall) => clock.Pause(wall));

        /// <summary>Runs the playback clock on from where it was paused.</summary>
        public void Resume() => OnClock((clock, wall) => clock.Resume(wall));

        /// <summary>Changes the speed from the current position on.</summary>
        public void SetSpeed(int speed) => OnClock((clock, wall) => clock.SetSpeed(speed, wall));

        /// <summary>
        /// Moves playback forward to <paramref name="position"/> (playback time since the first
        /// record); the records in between are sent at once, in order. Before the clock runs this
        /// sets where playback starts. False, and nothing changes, for a position outside the
        /// recording or, once playing, earlier than the current position.
        /// </summary>
        public bool JumpTo(TimeSpan position) => OnClock((clock, wall) => clock.JumpTo(position, wall));

        /// <summary>
        /// Takes the repeated operations that became due since the last call, in recorded order.
        /// They come only while a logged-in client plays, each after the packets recorded before
        /// it were sent; those not taken when its connection ends are dropped. Any thread.
        /// </summary>
        public IReadOnlyList<RepeatedOperation> TakeOperations()
        {
            return Take(_operations);
        }

        /// <summary>
        /// Takes the text messages vatSys shows by a call that became due since the last call, in
        /// recorded order, under the same conditions as <see cref="TakeOperations"/>. Any thread.
        /// </summary>
        public IReadOnlyList<PlaybackMessage> TakeMessages()
        {
            return Take(_messages);
        }

        /// <summary>
        /// Reports operations taken with <see cref="TakeOperations"/> as finished: done, dropped,
        /// superseded or cleared. The session gets them at the server thread's next tick and
        /// releases what it held back for them. Any thread.
        /// </summary>
        public void Finished(IReadOnlyList<RepeatedOperation> operations)
        {
            lock (_operationsGate)
            {
                _finished.AddRange(operations);
            }
        }

        /// <summary>Disconnects the client, if any, and stops listening.</summary>
        public void Dispose()
        {
            _stopping = true;
            try
            {
                _listener.Stop();
                lock (_gate)
                {
                    _client?.Close();
                }

                _thread?.Join(TimeSpan.FromSeconds(2));
            }
            catch (Exception)
            {
                // Stopping must not fail; the thread ends on its own once it sees _stopping.
            }
        }

        private void Run()
        {
            try
            {
                while (!_stopping)
                {
                    SetState(PlaybackServerState.WaitingForClient);
                    var client = _listener.AcceptTcpClient();
                    lock (_gate)
                    {
                        if (_stopping)
                        {
                            client.Close();
                            return;
                        }

                        _client = client;
                    }

                    var session = new PlaybackSession(_recording, _address, () => DateTime.UtcNow);
                    try
                    {
                        if (IPAddress.IsLoopback(((IPEndPoint)client.Client.RemoteEndPoint).Address))
                        {
                            Serve(client, session);
                        }
                    }
                    catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException)
                    {
                        // The client went away.
                    }
                    finally
                    {
                        lock (_gate)
                        {
                            _client = null;
                        }

                        client.Close();
                        Take(_operations);
                        Take(_messages);

                        // A new connection waits for Start again. A refused or never-completed
                        // login does not cancel a Start the controller pressed before connecting.
                        if (session.IsLoggedIn)
                        {
                            _playbackBegun = false;
                            ResetClock();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_stopping)
                {
                    Error = ex.Message;
                    SetState(PlaybackServerState.Failed);
                }
            }
            finally
            {
                // Release the port on every way out, so vatSys gets a refused connection
                // instead of one nobody answers.
                try
                {
                    _listener.Stop();
                }
                catch (Exception)
                {
                    // Already stopped.
                }
            }
        }

        private void Serve(TcpClient client, PlaybackSession session)
        {
            var socket = client.Client;
            var stream = client.GetStream();
            // The network library in vatSys reads and writes with the system code page.
            var decoder = Encoding.Default.GetDecoder();
            var buffer = new byte[4096];
            var chars = new char[Encoding.Default.GetMaxCharCount(buffer.Length)];
            var received = new StringBuilder();
            var digest = new DigestGate(RecordingFormat.RecordedControllerCallsign(_recording));

            while (!_stopping)
            {
                if (socket.Poll(TickMicroseconds, SelectMode.SelectRead))
                {
                    var read = stream.Read(buffer, 0, buffer.Length);
                    if (read == 0)
                    {
                        return;
                    }

                    received.Append(chars, 0, decoder.GetChars(buffer, 0, read, chars, 0));
                    if (received.Length > MaxPendingChars)
                    {
                        // Not an FSD client: no packet is this long.
                        return;
                    }

                    foreach (var packet in TakeLines(received))
                    {
                        Send(stream, session.FromClient(packet));
                        HandOut(digest.Release(packet));
                    }

                    if (session.IsRefused)
                    {
                        Refuse(socket);
                        return;
                    }
                }

                TurnAwayOthers();

                if (!session.IsLoggedIn || !_playbackBegun)
                {
                    SetState(session.IsLoggedIn ? PlaybackServerState.WaitingForStart : PlaybackServerState.WaitingForClient);
                    continue;
                }

                session.Finished(Take(_finished));
                Send(stream, session.AdvanceTo(RunningPosition(), out var operations));
                SetState(session.IsFinished ? PlaybackServerState.Finished : PlaybackServerState.Playing);
                lock (_operationsGate)
                {
                    _messages.AddRange(session.TakeMessages());
                }

                // The operations are handed out once vatSys has read the packets before them.
                if (operations.Count > 0)
                {
                    Send(stream, new[] { digest.Hold(operations) });
                }
            }
        }

        private void HandOut(IReadOnlyList<RepeatedOperation> operations)
        {
            lock (_operationsGate)
            {
                _operations.AddRange(operations);
            }
        }

        /// <summary>Reads or changes the clock under its lock, at the wall time now.</summary>
        private T OnClock<T>(Func<PlaybackClock, TimeSpan, T> use)
        {
            lock (_clockGate)
            {
                return use(_clock, _wall.Elapsed);
            }
        }

        private void OnClock(Action<PlaybackClock, TimeSpan> change)
        {
            OnClock((clock, wall) =>
            {
                change(clock, wall);
                return true;
            });
        }

        /// <summary>Empties <see cref="_operations"/>, <see cref="_finished"/> or <see cref="_messages"/> and gives what it held.</summary>
        private IReadOnlyList<T> Take<T>(List<T> held)
        {
            lock (_operationsGate)
            {
                var taken = held.ToArray();
                held.Clear();
                return taken;
            }
        }

        /// <summary>The playback position, starting the clock if it is not running yet.</summary>
        private TimeSpan RunningPosition()
        {
            lock (_clockGate)
            {
                var wall = _wall.Elapsed;
                if (!_clock.IsStarted)
                {
                    _clock.Start(wall);
                }

                return _clock.PositionAt(wall);
            }
        }

        /// <summary>A new connection starts from the first record again, at the same speed.</summary>
        private void ResetClock()
        {
            lock (_clockGate)
            {
                var speed = _clock.Speed;
                _clock = new PlaybackClock(_clock.Length);
                _clock.SetSpeed(speed, _wall.Elapsed);
            }
        }

        /// <summary>
        /// One client at a time: anyone else is turned away at once. A failure here concerns
        /// the other connection only, never the client being served.
        /// </summary>
        private void TurnAwayOthers()
        {
            while (_listener.Pending())
            {
                try
                {
                    _listener.AcceptTcpClient().Close();
                }
                catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException)
                {
                    // The other connection went away first.
                }
            }
        }

        /// <summary>Removes and returns the complete lines in <paramref name="received"/>.</summary>
        private static IEnumerable<string> TakeLines(StringBuilder received)
        {
            var text = received.ToString();
            var end = text.LastIndexOf('\n');
            if (end < 0)
            {
                return Array.Empty<string>();
            }

            received.Remove(0, end + 1);
            return text.Substring(0, end).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static void Send(NetworkStream stream, IReadOnlyList<string> packets)
        {
            if (packets.Count == 0)
            {
                return;
            }

            var text = new StringBuilder();
            foreach (var packet in packets)
            {
                text.Append(packet).Append("\r\n");
            }

            var bytes = Encoding.Default.GetBytes(text.ToString());
            stream.Write(bytes, 0, bytes.Length);
        }

        /// <summary>
        /// Lets the refusal reach the client before closing: a socket closed with unread data
        /// is reset, and the reset can overtake the last packet.
        /// </summary>
        private static void Refuse(Socket socket)
        {
            socket.Shutdown(SocketShutdown.Send);
            var buffer = new byte[1024];
            var waited = Stopwatch.StartNew();
            while (waited.ElapsedMilliseconds < 2000)
            {
                if (socket.Poll(TickMicroseconds, SelectMode.SelectRead) && socket.Receive(buffer) == 0)
                {
                    return;
                }
            }
        }

        private void SetState(PlaybackServerState state)
        {
            if (_state == state)
            {
                return;
            }

            _state = state;
            try
            {
                StateChanged?.Invoke(state);
            }
            catch (Exception)
            {
                // A listener's failure must not stop playback.
            }
        }
    }
}
