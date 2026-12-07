// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class PlaybackSessionTests : PlaybackSessionTestBase
    {
        [Fact]
        public void A_received_record_is_sent_unchanged_once_its_recorded_time_is_reached()
        {
            var session = LoggedIn(
                LoginRecord +
                "[2026-12-06 12:00:02.000 RX]\r\n" +
                "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0\r\n");

            Assert.Empty(Advance(session, TimeSpan.FromMilliseconds(1999)));
            Assert.Equal(
                new[] { "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0" },
                Advance(session, TimeSpan.FromSeconds(2)));
        }

        [Fact]
        public void Nothing_is_sent_before_the_client_logs_in()
        {
            var session = Session(
                LoginRecord +
                "[2026-12-06 12:00:02.000 RX]\r\n" +
                "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0\r\n");

            Assert.Empty(Advance(session, TimeSpan.FromSeconds(5)));
        }

        [Fact]
        public void A_login_with_another_callsign_is_refused_and_nothing_is_sent()
        {
            var session = Session(
                LoginRecord +
                "[2026-12-06 12:00:02.000 RX]\r\n" +
                "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0\r\n");

            var answer = session.FromClient("#AAZZZZ_CTR:SERVER:Test Person:1000001:not-a-real-pass:5:9");

            Assert.Equal(
                new[] { "$ERSERVER:ZZZZ_CTR:002:ZZZZ_CTR:This recording plays only to ZZZZ_APP" },
                answer);
            Assert.True(session.IsRefused);
            Assert.Empty(Advance(session, TimeSpan.FromSeconds(5)));
        }

        [Fact]
        public void Received_records_come_out_in_recorded_order_without_the_identification_and_auth_challenges()
        {
            var session = LoggedIn(
                "[2026-12-06 12:00:00.000 RX]\r\n" +
                "$DISERVER:CLIENT:TEST FSD:0123456789abcdef\r\n" +
                "[2026-12-06 12:00:00.100 TX]\r\n" +
                "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n" +
                "[2026-12-06 12:00:00.200 RX]\r\n" +
                "#TMSERVER:ZZZZ_APP:Welcome to the test server\r\n" +
                "[2026-12-06 12:00:01.000 RX]\r\n" +
                "$ZCSERVER:ZZZZ_APP:00112233445566778899aabbccddeeff\r\n" +
                "[2026-12-06 12:00:01.500 TX]\r\n" +
                "$ZRZZZZ_APP:SERVER:ffeeddccbbaa99887766554433221100\r\n" +
                "[2026-12-06 12:00:02.000 RX]\r\n" +
                "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0\r\n" +
                "[2026-12-06 12:00:02.000 RX]\r\n" +
                "@N:TST456:2000:1:31.00000:121.00000:8000:300:0:0\r\n");

            Assert.Equal(
                new[]
                {
                    "#TMSERVER:ZZZZ_APP:Welcome to the test server",
                    "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0",
                    "@N:TST456:2000:1:31.00000:121.00000:8000:300:0:0",
                },
                Advance(session, TimeSpan.FromSeconds(2)));
        }

        [Theory]
        [InlineData("$CQZZZZ_APP:SERVER:ATC:ZZZZ_APP", "$CRSERVER:ZZZZ_APP:ATC:Y:ZZZZ_APP")]
        [InlineData("$CQZZZZ_APP:SERVER:ATC:ZZZZ_CTR", "$CRSERVER:ZZZZ_APP:ATC:Y:ZZZZ_CTR")]
        [InlineData("$CQZZZZ_APP:SERVER:IP", "$CRSERVER:ZZZZ_APP:IP:127.0.0.9")]
        [InlineData("$CQZZZZ_APP:SERVER:CAPS", "$CRSERVER:ZZZZ_APP:CAPS:ATCINFO=1:SECPOS=1:ICAOEQ=1:FASTPOS=1")]
        public void The_server_queries_vatSys_sends_at_login_are_answered(string query, string answer)
        {
            var session = LoggedIn(LoginRecord);

            Assert.Equal(new[] { answer }, session.FromClient(query));
        }

        [Fact]
        public void A_flight_plan_query_is_answered_with_the_latest_flight_plan_at_or_before_the_current_position()
        {
            var session = LoggedIn(
                LoginRecord +
                "[2026-12-06 12:00:01.000 RX]\r\n" +
                "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL350:ZZBB:1:30:3:0:ZZCC:first plan:DCT\r\n" +
                "[2026-12-06 12:00:02.000 RX]\r\n" +
                "$FPTST456:*A:I:A320:440:ZZAA:1200:1200:FL330:ZZBB:1:30:3:0:ZZCC:other aircraft:DCT\r\n" +
                "[2026-12-06 12:00:03.000 RX]\r\n" +
                "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL370:ZZBB:1:30:3:0:ZZCC:second plan:DCT\r\n" +
                "[2026-12-06 12:00:04.000 RX]\r\n" +
                "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL390:ZZBB:1:30:3:0:ZZCC:third plan:DCT\r\n");
            Advance(session, TimeSpan.FromSeconds(3));

            var answer = session.FromClient("$CQZZZZ_APP:SERVER:FP:TST123");

            Assert.Equal(
                new[] { "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL370:ZZBB:1:30:3:0:ZZCC:second plan:DCT" },
                answer);
        }

        [Fact]
        public void A_flight_plan_query_for_an_aircraft_without_a_flight_plan_yet_gets_no_answer()
        {
            var session = LoggedIn(
                LoginRecord +
                "[2026-12-06 12:00:04.000 RX]\r\n" +
                "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL390:ZZBB:1:30:3:0:ZZCC:later plan:DCT\r\n");
            Advance(session, TimeSpan.FromSeconds(3));

            Assert.Empty(session.FromClient("$CQZZZZ_APP:SERVER:FP:TST123"));
        }

        [Theory]
        [InlineData("%ZZZZ_APP:24000:5:150:5:30.00000:120.00000:0")]
        [InlineData("$CQZZZZ_APP:TST123:RN")]
        [InlineData("$CQZZZZ_APP:SERVER:SV")]
        [InlineData("$CQZZZZ_APP:@94835:IT:TST123")]
        [InlineData("#TMZZZZ_APP:TST123:Hello")]
        [InlineData("$HOZZZZ_APP:ZZZZ_CTR:TST123")]
        [InlineData("")]
        public void Other_client_packets_are_ignored(string packet)
        {
            var session = LoggedIn(
                LoginRecord +
                "[2026-12-06 12:00:01.000 RX]\r\n" +
                "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL350:ZZBB:1:30:3:0:ZZCC:a plan:DCT\r\n");
            Advance(session, TimeSpan.FromSeconds(1));

            Assert.Empty(session.FromClient(packet));
        }

        [Fact]
        public void Server_queries_before_the_login_get_no_answer()
        {
            var session = Session(LoginRecord);

            Assert.Empty(session.FromClient("$CQZZZZ_APP:SERVER:CAPS"));
        }

        [Fact]
        public void Reaching_the_last_record_finishes_the_playback_and_keeps_answering_the_client()
        {
            var session = LoggedIn(
                LoginRecord +
                "[2026-12-06 12:00:01.000 RX]\r\n" +
                "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL350:ZZBB:1:30:3:0:ZZCC:a plan:DCT\r\n" +
                "[2026-12-06 12:00:02.000 TX]\r\n" +
                "#TMZZZZ_APP:FP:last record\r\n");

            Advance(session, TimeSpan.FromMilliseconds(1999));
            Assert.False(session.IsFinished);

            Advance(session, TimeSpan.FromSeconds(2));
            Assert.True(session.IsFinished);
            Assert.Empty(Advance(session, TimeSpan.FromHours(1)));
            Assert.False(session.IsRefused);
            Assert.Equal(
                new[] { "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL350:ZZBB:1:30:3:0:ZZCC:a plan:DCT" },
                session.FromClient("$CQZZZZ_APP:SERVER:FP:TST123"));
        }

        [Fact]
        public void Starting_from_a_later_time_sends_everything_before_it_at_once_in_order_and_answers_flight_plans_as_of_then()
        {
            var session = LoggedIn(
                "[2026-12-06 12:00:00.000 RX]\r\n" +
                "$DISERVER:CLIENT:TEST FSD:0123456789abcdef\r\n" +
                "[2026-12-06 12:00:00.100 TX]\r\n" +
                "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n" +
                "[2026-12-06 12:00:01.000 RX]\r\n" +
                "$ZCSERVER:ZZZZ_APP:00112233445566778899aabbccddeeff\r\n" +
                "[2026-12-06 12:00:05.000 RX]\r\n" +
                "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL350:ZZBB:1:30:3:0:ZZCC:first plan:DCT\r\n" +
                "[2026-12-06 12:00:10.000 RX]\r\n" +
                "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0\r\n" +
                "[2026-12-06 12:00:20.000 RX]\r\n" +
                "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL370:ZZBB:1:30:3:0:ZZCC:second plan:DCT\r\n" +
                "[2026-12-06 12:00:40.000 RX]\r\n" +
                "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL390:ZZBB:1:30:3:0:ZZCC:third plan:DCT\r\n");
            var clock = new PlaybackClock(S(40));
            Assert.True(clock.JumpTo(S(30), S(1)));
            clock.Start(S(1000));

            Assert.Equal(
                new[]
                {
                    "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL350:ZZBB:1:30:3:0:ZZCC:first plan:DCT",
                    "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0",
                    "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL370:ZZBB:1:30:3:0:ZZCC:second plan:DCT",
                },
                Advance(session, clock.PositionAt(S(1000))));
            Assert.Equal(
                new[] { "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL370:ZZBB:1:30:3:0:ZZCC:second plan:DCT" },
                session.FromClient("$CQZZZZ_APP:SERVER:FP:TST123"));

            Assert.Empty(Advance(session, clock.PositionAt(S(1009.9))));
            Assert.Equal(
                new[] { "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL390:ZZBB:1:30:3:0:ZZCC:third plan:DCT" },
                Advance(session, clock.PositionAt(S(1010))));
        }


        [Fact]
        public void Sent_text_messages_and_text_received_on_frequencies_come_out_as_messages_and_not_as_packets()
        {
            var session = LoggedIn(
                LoginRecord +
                "[2026-12-06 12:00:01.000 TX]\r\n#TMZZZZ_APP:TST123:HELLO\r\n" +
                "[2026-12-06 12:00:02.000 RX]\r\n#TMTST123:ZZZZ_APP:HI\r\n" +
                "[2026-12-06 12:00:03.000 TX]\r\n#TMZZZZ_APP:FP:TST123 GET\r\n" +
                "[2026-12-06 12:00:04.000 RX]\r\n#TMTST123:@28300:ROGER\r\n");

            Assert.Equal(new[] { "#TMTST123:ZZZZ_APP:HI" }, Advance(session, S(5)));

            var messages = session.TakeMessages();
            Assert.Equal(2, messages.Count);
            Assert.Equal("TST123", messages[0].To);
            Assert.Equal("HELLO", messages[0].Text);
            Assert.Equal("TST123", messages[1].From);
            Assert.Equal("ROGER", messages[1].Text);
            Assert.Empty(session.TakeMessages());
        }
    }
}
