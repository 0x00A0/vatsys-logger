// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Linq;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class LiveRecordingTests
    {
        private static readonly DateTime LoginTime = new DateTime(2026, 12, 6, 12, 34, 56, 789, DateTimeKind.Utc);

        [Theory]
        [InlineData("#AAZZZZ_APP:SERVER:Test Person:1000001:not-a-real-pass:5:9", "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9")]
        [InlineData(
            "#AAZZZZ_APP:SERVER:Test Person:1000001:eyJ0eXAiOiJ0ZXN0In0.eyJjaWQiOiIxMDAwMDAxIn0.aW52ZW50ZWQ:5:100",
            "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:100")]
        [InlineData("#AAZZZZ_APP:SERVER:Test Person:1000001:a:b:c:5:9", "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9")]
        [InlineData("#AAZZZZ_APP:SERVER:Test Person:1000001:not-a-real-pass", "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]")]
        public void The_password_or_token_in_the_controllers_own_login_is_redacted_and_nothing_else_changes(string login, string recorded)
        {
            var recording = new LiveRecording();

            var records = recording.Add(LoginTime, PacketDirection.Sent, login + "\r\n");

            var record = Assert.Single(records);
            Assert.Equal(recorded, record.Packet);
            Assert.Equal(LoginTime, record.Time);
            Assert.Equal(PacketDirection.Sent, record.Direction);
        }

        [Theory]
        [InlineData(false, "#AAZZZZ_CTR:SERVER:Other Person:1000002:kept as received:5:100")]
        [InlineData(true, "#TMZZZZ_APP:@18200:one:two:three:four:five")]
        [InlineData(false, "#TMZZZZ_CTR:ZZZZ_APP:one:two:three:four:five")]
        public void Every_other_packet_is_kept_unchanged(bool sent, string packet)
        {
            var direction = sent ? PacketDirection.Sent : PacketDirection.Received;
            var recording = new LiveRecording();
            recording.Add(LoginTime, PacketDirection.Sent, "#AAZZZZ_APP:SERVER:Test Person:1000001:not-a-real-pass:5:9\r\n");

            var records = recording.Add(LoginTime.AddSeconds(1), direction, packet + "\r\n");

            var record = Assert.Single(records);
            Assert.Equal(packet, record.Packet);
            Assert.Equal(direction, record.Direction);
        }

        [Fact]
        public void The_recording_starts_at_the_controllers_own_login()
        {
            var recording = new LiveRecording();

            var beforeLogin = new[]
            {
                recording.Add(LoginTime.AddMilliseconds(-20), PacketDirection.Received, "$DISERVER:CLIENT:TEST FSD:0123456789abcdef\r\n"),
                recording.Add(LoginTime.AddMilliseconds(-10), PacketDirection.Sent, "$IDZZZZ_APP:SERVER:abcd:vatSys:1:2:1000001:12345678:fedcba9876543210\r\n"),
            };
            var login = recording.Add(LoginTime, PacketDirection.Sent, "#AAZZZZ_APP:SERVER:Test Person:1000001:not-a-real-pass:5:100\r\n");
            var afterLogin = recording.Add(LoginTime.AddMilliseconds(5), PacketDirection.Sent, "$CQZZZZ_APP:SERVER:IP\r\n");

            Assert.All(beforeLogin, Assert.Empty);
            Assert.Equal("#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:100", Assert.Single(login).Packet);
            Assert.Equal("$CQZZZZ_APP:SERVER:IP", Assert.Single(afterLogin).Packet);
        }

        [Fact]
        public void Raw_data_holding_several_packets_gives_one_record_per_packet()
        {
            var recording = new LiveRecording();
            var time = LoginTime.AddSeconds(1);

            var records = recording.Add(
                time,
                PacketDirection.Received,
                "#AAZZZZ_APP:SERVER:Test Person:1000001:not-a-real-pass:5:9\r\n#TMSERVER:ZZZZ_APP:one\r\n\r\n#TMSERVER:ZZZZ_APP:two\r\n");

            Assert.Empty(records);

            records = recording.Add(
                time,
                PacketDirection.Sent,
                "#AAZZZZ_APP:SERVER:Test Person:1000001:not-a-real-pass:5:9\r\n$CQZZZZ_APP:SERVER:IP\r\n$CQZZZZ_APP:SERVER:CAPS\r\n");

            Assert.Equal(
                new[]
                {
                    "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9",
                    "$CQZZZZ_APP:SERVER:IP",
                    "$CQZZZZ_APP:SERVER:CAPS",
                },
                records.Select(r => r.Packet));
            Assert.All(records, r => Assert.Equal(time, r.Time));
        }

        [Fact]
        public void A_login_sent_before_recording_could_start_is_written_from_its_fields()
        {
            var recording = new LiveRecording();

            var record = recording.AddMissedLogin(LoginTime, "ZZZZ_APP", "Test Person", "1000001", 5);

            Assert.Equal("#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9", record.Packet);
            Assert.Equal(LoginTime, record.Time);
            Assert.Equal(PacketDirection.Sent, record.Direction);
        }

        [Fact]
        public void Packets_after_a_missed_login_are_kept()
        {
            var recording = new LiveRecording();
            recording.AddMissedLogin(LoginTime, "ZZZZ_APP", "Test Person", "1000001", 5);

            var records = recording.Add(
                LoginTime.AddSeconds(1), PacketDirection.Received, "#TMserver:ZZZZ_APP:Welcome\r\n");

            Assert.Equal("#TMserver:ZZZZ_APP:Welcome", Assert.Single(records).Packet);
        }
    }
}
