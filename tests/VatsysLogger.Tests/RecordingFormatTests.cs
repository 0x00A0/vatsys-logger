// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Linq;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class RecordingFormatTests
    {
        private static DateTime Utc(int year, int month, int day, int hour, int minute, int second, int millisecond)
        {
            return new DateTime(year, month, day, hour, minute, second, millisecond, DateTimeKind.Utc);
        }

        [Fact]
        public void A_recording_is_as_long_as_from_its_first_record_to_its_latest()
        {
            // The clock was set back while recording: the latest record is not the last one.
            var recording = new[]
            {
                new RecordedPacket(Utc(2026, 12, 6, 12, 0, 0, 0), PacketDirection.Sent, "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9"),
                new RecordedPacket(Utc(2026, 12, 6, 12, 0, 30, 0), PacketDirection.Received, "#TMZZZZ_CTR:ZZZZ_APP:one"),
                new RecordedPacket(Utc(2026, 12, 6, 12, 0, 10, 0), PacketDirection.Received, "#TMZZZZ_CTR:ZZZZ_APP:two"),
            };

            Assert.Equal(TimeSpan.FromSeconds(30), RecordingFormat.Length(recording));
        }

        [Fact]
        public void A_record_is_a_header_line_then_the_packet_line()
        {
            var packet = new RecordedPacket(
                Utc(2026, 12, 6, 12, 34, 56, 789), PacketDirection.Sent, "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9");

            var text = RecordingFormat.Write(packet);

            Assert.Equal(
                "[2026-12-06 12:34:56.789 TX]\r\n#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n",
                text);
        }

        [Fact]
        public void Records_read_back_as_they_were_written()
        {
            var text =
                "[2026-12-06 12:34:56.789 TX]\r\n" +
                "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n" +
                "[2026-12-06 12:34:56.910 RX]\r\n" +
                "#TMSERVER:ZZZZ_APP:Welcome to the test server\r\n";

            Assert.True(RecordingFormat.TryRead(text, out var packets));

            Assert.Collection(
                packets,
                p =>
                {
                    Assert.Equal(Utc(2026, 12, 6, 12, 34, 56, 789), p.Time);
                    Assert.Equal(DateTimeKind.Utc, p.Time.Kind);
                    Assert.Equal(PacketDirection.Sent, p.Direction);
                    Assert.Equal("#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9", p.Packet);
                },
                p =>
                {
                    Assert.Equal(Utc(2026, 12, 6, 12, 34, 56, 910), p.Time);
                    Assert.Equal(PacketDirection.Received, p.Direction);
                    Assert.Equal("#TMSERVER:ZZZZ_APP:Welcome to the test server", p.Packet);
                });
            Assert.Equal(text, string.Concat(packets.Select(RecordingFormat.Write)));
        }

        [Fact]
        public void A_recording_that_crosses_midnight_keeps_both_dates()
        {
            var text =
                "[2026-12-31 23:59:59.950 RX]\r\n" +
                "#TMZZZZ_CTR:@18200:last call\r\n" +
                "[2027-01-01 00:00:00.050 TX]\r\n" +
                "#TMZZZZ_APP:@18200:first call\r\n";

            Assert.True(RecordingFormat.TryRead(text, out var packets));

            Assert.Equal(
                new[] { Utc(2026, 12, 31, 23, 59, 59, 950), Utc(2027, 1, 1, 0, 0, 0, 50) },
                packets.Select(p => p.Time));
        }

        [Theory]
        [InlineData("[2026-12-06 12:35:00.0")]
        [InlineData("[2026-12-06 12:35:00.000 RX]")]
        [InlineData("[2026-12-06 12:35:00.000 RX]\r\n")]
        [InlineData("[2026-12-06 12:35:00.000 RX]\r\n#TMSERVER:ZZZZ_APP:cut sho")]
        [InlineData("[2026-12-06 12:35:00.000 RX]\r\n#TMSERVER:ZZZZ_APP:cut short\r")]
        public void A_truncated_last_record_reads_up_to_the_last_complete_one(string truncatedTail)
        {
            var text =
                "[2026-12-06 12:34:56.789 TX]\r\n" +
                "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n" +
                truncatedTail;

            Assert.True(RecordingFormat.TryRead(text, out var packets));

            var only = Assert.Single(packets);
            Assert.Equal("#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9", only.Packet);
        }

        [Theory]
        [InlineData("")]
        [InlineData("Just some notes about a session.\r\n")]
        [InlineData("Just some notes about a session.\r\nSecond line of notes.\r\n")]
        [InlineData("[ZZZZ_APP] 12:34:56 a line from some other tool\r\n#TMSERVER:ZZZZ_APP:hello\r\n")]
        [InlineData("[2026-12-06 12:34:56.789 XX]\r\n#TMSERVER:ZZZZ_APP:hello\r\n")]
        [InlineData("[2026-13-06 12:34:56.789 RX]\r\n#TMSERVER:ZZZZ_APP:hello\r\n")]
        [InlineData("[2026-12-06 12:34:56.789 RX] extra\r\n#TMSERVER:ZZZZ_APP:hello\r\n")]
        [InlineData(
            "[2026-12-06 12:34:56.789 TX]\r\n#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n" +
            "not a header\r\n#TMSERVER:ZZZZ_APP:hello\r\n")]
        public void A_file_that_is_not_a_recording_is_reported_as_such(string text)
        {
            Assert.False(RecordingFormat.TryRead(text, out var packets));
            Assert.Empty(packets);
        }

        [Fact]
        public void The_recorded_controller_is_the_callsign_of_the_first_sent_login()
        {
            var text =
                "[2026-12-06 12:34:56.700 RX]\r\n" +
                "#AAZZZZ_CTR:SERVER:Other Person:1000002::5:100\r\n" +
                "[2026-12-06 12:34:56.789 TX]\r\n" +
                "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n" +
                "[2026-12-06 12:40:00.000 TX]\r\n" +
                "#AAZZZZ_DEP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n";
            Assert.True(RecordingFormat.TryRead(text, out var packets));

            Assert.Equal("ZZZZ_APP", RecordingFormat.RecordedControllerCallsign(packets));
        }

        [Fact]
        public void A_recording_without_a_sent_login_has_no_recorded_controller()
        {
            var text =
                "[2026-12-06 12:34:56.910 RX]\r\n" +
                "#TMSERVER:ZZZZ_APP:Welcome to the test server\r\n";
            Assert.True(RecordingFormat.TryRead(text, out var packets));

            Assert.Null(RecordingFormat.RecordedControllerCallsign(packets));
        }

        [Fact]
        public void The_file_name_carries_the_utc_date_and_time_of_the_first_record_and_the_callsign()
        {
            var name = RecordingFormat.FileName(Utc(2026, 12, 6, 23, 59, 59, 999), "ZZZZ_APP", _ => false);

            Assert.Equal("20261206_2359_ZZZZ_APP.txt", name);
        }

        [Fact]
        public void A_file_name_that_is_taken_gets_a_numeric_suffix()
        {
            var taken = new[] { "20261206_0805_ZZZZ_APP.txt", "20261206_0805_ZZZZ_APP_2.txt" };

            var name = RecordingFormat.FileName(Utc(2026, 12, 6, 8, 5, 0, 0), "ZZZZ_APP", taken.Contains);

            Assert.Equal("20261206_0805_ZZZZ_APP_3.txt", name);
        }

        [Fact]
        public void Characters_a_file_name_cannot_hold_are_replaced_in_the_callsign()
        {
            var name = RecordingFormat.FileName(Utc(2026, 12, 6, 8, 5, 0, 0), "..\\ZZ/ZZ*APP?", _ => false);

            Assert.Equal("20261206_0805_.._ZZ_ZZ_APP_.txt", name);
        }

        [Fact]
        public void A_recording_whose_line_endings_became_LF_still_reads()
        {
            var text = "[2026-12-06 08:05:00.000 TX]\n#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:100\n";

            Assert.True(RecordingFormat.TryRead(text, out var packets));
            var packet = Assert.Single(packets);
            Assert.Equal("#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:100", packet.Packet);
        }
    }
}
