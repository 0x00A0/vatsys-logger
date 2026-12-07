// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using VatsysLogger.Core;
using VatsysLogger.Transport;
using Xunit;

namespace VatsysLogger.Tests
{
    public class PlaybackServerTests
    {
        private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

        [Fact]
        public void A_client_that_logs_in_reads_the_recording_through_the_listener()
        {
            Assert.True(RecordingFormat.TryRead(
                "[2026-12-06 12:00:00.000 TX]\r\n" +
                "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n" +
                "[2026-12-06 12:00:00.050 RX]\r\n" +
                "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0\r\n" +
                "[2026-12-06 12:00:00.060 RX]\r\n" +
                "$ZCSERVER:ZZZZ_APP:00112233445566778899aabbccddeeff\r\n" +
                "[2026-12-06 12:00:00.100 RX]\r\n" +
                "#TMZZZZ_CTR:ZZZZ_APP:Hello from the test\r\n",
                out var recording));

            // Port 0: the system picks a free port, so the test never touches 6809.
            using (var server = new PlaybackServer(recording, IPAddress.Loopback, 0))
            {
                server.Start();
                server.BeginPlayback();
                using (var client = Connect(server))
                {
                    var stream = client.GetStream();

                    Write(stream, "#AAZZZZ_APP:SERVER:Test Person:1000001:not-a-real-pass:5:9\r\n");

                    Assert.Equal(
                        "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0\r\n" +
                        "#TMZZZZ_CTR:ZZZZ_APP:Hello from the test\r\n",
                        Read(stream, 2));
                    WaitFor(() => server.State == PlaybackServerState.Finished);

                    // The connection stays open after the last record.
                    Write(stream, "$CQZZZZ_APP:SERVER:IP\r\n");
                    Assert.Equal("$CRSERVER:ZZZZ_APP:IP:127.0.0.1\r\n", Read(stream, 1));
                }
            }
        }

        [Fact]
        public void A_client_that_connects_again_waits_for_start_and_plays_from_the_first_record()
        {
            Assert.True(RecordingFormat.TryRead(
                "[2026-12-06 12:00:00.000 TX]\r\n" +
                "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n" +
                "[2026-12-06 12:00:00.010 RX]\r\n" +
                "#TMZZZZ_CTR:ZZZZ_APP:Hello from the test\r\n",
                out var recording));

            using (var server = new PlaybackServer(recording, IPAddress.Loopback, 0))
            {
                server.Start();
                server.BeginPlayback();
                using (var first = Connect(server))
                {
                    Write(first.GetStream(), "#AAZZZZ_APP:SERVER:Test Person:1000001:not-a-real-pass:5:9\r\n");
                    Assert.Equal("#TMZZZZ_CTR:ZZZZ_APP:Hello from the test\r\n", Read(first.GetStream(), 1));
                }

                WaitFor(() => server.State == PlaybackServerState.WaitingForClient);
                Assert.False(server.IsPlaybackBegun);
                Assert.Equal(TimeSpan.Zero, server.Position);

                using (var second = Connect(server))
                {
                    Write(second.GetStream(), "#AAZZZZ_APP:SERVER:Test Person:1000001:not-a-real-pass:5:9\r\n");
                    WaitFor(() => server.State == PlaybackServerState.WaitingForStart);
                    Assert.Equal(0, second.Available);

                    server.BeginPlayback();
                    Assert.Equal("#TMZZZZ_CTR:ZZZZ_APP:Hello from the test\r\n", Read(second.GetStream(), 1));
                }
            }
        }

        [Fact]
        public void A_jump_forward_during_playback_sends_the_records_in_between_at_once()
        {
            Assert.True(RecordingFormat.TryRead(
                "[2026-12-06 12:00:00.000 TX]\r\n" +
                "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n" +
                "[2026-12-06 12:00:00.010 RX]\r\n" +
                "#TMZZZZ_CTR:ZZZZ_APP:Hello from the test\r\n" +
                "[2026-12-06 13:00:00.000 RX]\r\n" +
                "#TMZZZZ_CTR:ZZZZ_APP:One hour later\r\n" +
                "[2026-12-06 14:00:00.000 RX]\r\n" +
                "#TMZZZZ_CTR:ZZZZ_APP:Two hours later\r\n",
                out var recording));

            using (var server = new PlaybackServer(recording, IPAddress.Loopback, 0))
            {
                server.Start();
                server.BeginPlayback();
                using (var client = Connect(server))
                {
                    var stream = client.GetStream();
                    Write(stream, "#AAZZZZ_APP:SERVER:Test Person:1000001:not-a-real-pass:5:9\r\n");
                    Assert.Equal("#TMZZZZ_CTR:ZZZZ_APP:Hello from the test\r\n", Read(stream, 1));

                    Assert.True(server.JumpTo(TimeSpan.FromHours(1)));

                    Assert.Equal("#TMZZZZ_CTR:ZZZZ_APP:One hour later\r\n", Read(stream, 1));
                    Assert.False(server.JumpTo(TimeSpan.FromMinutes(30)));
                }
            }
        }

        [Fact]
        public void Repeated_operations_are_handed_out_once_after_the_client_has_read_the_packets_before_them()
        {
            Assert.True(RecordingFormat.TryRead(
                "[2026-12-06 12:00:00.000 TX]\r\n" +
                "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n" +
                "[2026-12-06 12:00:00.010 RX]\r\n" +
                "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0\r\n" +
                "[2026-12-06 12:00:00.020 TX]\r\n" +
                "$CQZZZZ_APP:@94835:IT:TST123\r\n",
                out var recording));

            using (var server = new PlaybackServer(recording, IPAddress.Loopback, 0))
            {
                server.Start();
                server.BeginPlayback();
                Assert.Empty(server.TakeOperations());
                using (var client = Connect(server))
                {
                    var stream = client.GetStream();
                    Write(stream, "#AAZZZZ_APP:SERVER:Test Person:1000001:not-a-real-pass:5:9\r\n");
                    Assert.Equal("@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0\r\n$CQSERVER:ZZZZ_APP:CAPS\r\n", Read(stream, 2));
                    Thread.Sleep(200);
                    Assert.Empty(server.TakeOperations());

                    Write(stream, "$CRZZZZ_APP:SERVER:CAPS:VERSION=1\r\n");
                    var operations = server.TakeOperations();
                    WaitFor(() => operations.Count > 0 || (operations = server.TakeOperations()).Count > 0);

                    Assert.Equal("TST123", Assert.IsType<AcceptOrTrackOperation>(Assert.Single(operations)).Aircraft);
                    Assert.Empty(server.TakeOperations());
                }
            }
        }

        [Fact]
        public void The_acceptance_of_a_hand_off_is_sent_once_the_hand_off_is_reported_finished()
        {
            Assert.True(RecordingFormat.TryRead(
                "[2026-12-06 12:00:00.000 TX]\r\n" +
                "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n" +
                "[2026-12-06 12:00:00.010 TX]\r\n" +
                "$HOZZZZ_APP:ZZZZ_CTR:TST123\r\n" +
                "[2026-12-06 12:00:00.020 RX]\r\n" +
                "$HAZZZZ_CTR:ZZZZ_APP:TST123\r\n" +
                "[2026-12-06 12:00:00.030 RX]\r\n" +
                "#TMZZZZ_CTR:ZZZZ_APP:Hello from the test\r\n",
                out var recording));

            using (var server = new PlaybackServer(recording, IPAddress.Loopback, 0))
            {
                server.Start();
                server.BeginPlayback();
                using (var client = Connect(server))
                {
                    var stream = client.GetStream();
                    Write(stream, "#AAZZZZ_APP:SERVER:Test Person:1000001:not-a-real-pass:5:9\r\n");
                    // The query follows the hand off and the message comes 20 ms after it, so either may arrive first.
                    var first = Read(stream, 2);
                    Assert.Contains("$CQSERVER:ZZZZ_APP:CAPS\r\n", first);
                    Assert.Contains("#TMZZZZ_CTR:ZZZZ_APP:Hello from the test\r\n", first);
                    Assert.DoesNotContain("$HA", first);
                    Write(stream, "$CRZZZZ_APP:SERVER:CAPS:VERSION=1\r\n");
                    var operations = server.TakeOperations();
                    WaitFor(() => operations.Count > 0 || (operations = server.TakeOperations()).Count > 0);

                    server.Finished(operations);

                    Assert.Equal("$HAZZZZ_CTR:ZZZZ_APP:TST123\r\n", Read(stream, 1));
                }
            }
        }

        [Fact]
        public void A_client_that_sends_too_much_without_a_line_end_is_dropped()
        {
            Assert.True(RecordingFormat.TryRead(
                "[2026-12-06 12:00:00.000 TX]\r\n" +
                "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n",
                out var recording));

            using (var server = new PlaybackServer(recording, IPAddress.Loopback, 0))
            {
                server.Start();
                using (var client = Connect(server))
                {
                    var stream = client.GetStream();
                    Write(stream, new string('x', 70 * 1024));

                    Assert.True(IsClosed(stream), "The server kept the connection.");
                }
            }
        }

        private static TcpClient Connect(PlaybackServer server)
        {
            var client = new TcpClient();
            client.Connect(IPAddress.Loopback, server.Port);
            client.ReceiveTimeout = (int)Patience.TotalMilliseconds;
            return client;
        }

        /// <summary>True when the server ends the connection, by closing or by reset.</summary>
        private static bool IsClosed(NetworkStream stream)
        {
            var buffer = new byte[1024];
            try
            {
                while (stream.Read(buffer, 0, buffer.Length) > 0)
                {
                }

                return true;
            }
            catch (IOException ex) when (ex.InnerException is SocketException socket && socket.SocketErrorCode != SocketError.TimedOut)
            {
                return true;
            }
            catch (IOException)
            {
                return false;
            }
        }

        private static void Write(NetworkStream stream, string text)
        {
            var bytes = Encoding.ASCII.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
        }

        /// <summary>Reads until <paramref name="lines"/> line terminators have arrived.</summary>
        private static string Read(NetworkStream stream, int lines)
        {
            var text = new StringBuilder();
            var buffer = new byte[1024];
            while (Count(text.ToString(), "\r\n") < lines)
            {
                var read = stream.Read(buffer, 0, buffer.Length);
                Assert.True(read > 0, "The server closed the connection.");
                text.Append(Encoding.ASCII.GetString(buffer, 0, read));
            }

            return text.ToString();
        }

        private static int Count(string text, string part)
        {
            var count = 0;
            for (var i = text.IndexOf(part, StringComparison.Ordinal); i >= 0; i = text.IndexOf(part, i + 1, StringComparison.Ordinal))
            {
                count++;
            }

            return count;
        }

        private static void WaitFor(Func<bool> condition)
        {
            var waited = Stopwatch.StartNew();
            while (!condition())
            {
                Assert.True(waited.Elapsed < Patience, "Timed out waiting for the server.");
                Thread.Sleep(10);
            }
        }
    }
}
