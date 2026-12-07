// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class PlaybackSessionOperationTests : PlaybackSessionTestBase
    {
        private const string Operations =
            LoginRecord +
            "[2026-12-06 12:00:01.000 RX]\r\n" +
            "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL350:ZZBB:1:30:3:0:ZZCC:a plan:DCT\r\n" +
            "[2026-12-06 12:00:02.000 TX]\r\n" +
            "$CQZZZZ_APP:@94835:EST:TST123:ZZAA:0:0:2026-12-06T12:10:00.0000000Z\r\n" +
            "[2026-12-06 12:00:03.000 RX]\r\n" +
            "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0\r\n" +
            "[2026-12-06 12:00:04.000 TX]\r\n" +
            "$CQZZZZ_APP:@94835:IT:TST123\r\n" +
            "[2026-12-06 12:00:04.000 TX]\r\n" +
            "$CQZZZZ_APP:@94835:BC:TST123:1234\r\n" +
            "[2026-12-06 12:00:04.500 TX]\r\n" +
            "$HOZZZZ_APP:ZZZZ_CTR:TST123\r\n" +
            "[2026-12-06 12:00:05.000 RX]\r\n" +
            "#TMZZZZ_CTR:ZZZZ_APP:Thanks\r\n";

        private static string[] Describe(IEnumerable<RepeatedOperation> operations)
        {
            var described = new List<string>();
            foreach (var operation in operations)
            {
                described.Add(operation switch
                {
                    ActivateOperation _ => "Activate " + operation.Aircraft,
                    AcceptOrTrackOperation _ => "AcceptOrTrack " + operation.Aircraft,
                    HandOffOperation handOff => "HandOff " + operation.Aircraft + " " + handOff.Controller,
                    DropOperation _ => "Drop " + operation.Aircraft,
                    CflOperation cfl => "Cfl " + operation.Aircraft + " " + cfl.Level.Lower + " " + cfl.Level.Upper,
                    AmendOperation amendment => "AmendRoute " + operation.Aircraft + " " + amendment.Route,
                    _ => throw new ArgumentException("Unknown operation"),
                });
            }

            return described.ToArray();
        }

        [Fact]
        public void Repeated_operations_come_out_at_the_recorded_time_of_their_sent_record_in_order()
        {
            var session = LoggedIn(Operations);

            Assert.Equal(
                new[] { "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL350:ZZBB:1:30:3:0:ZZCC:a plan:DCT" },
                session.AdvanceTo(S(1.999), out var first));
            Assert.Empty(first);

            Assert.Empty(session.AdvanceTo(S(2), out var second));
            Assert.Equal(new[] { "Activate TST123" }, Describe(second));

            Assert.Equal(
                new[] { "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0", "$CQZZZZ_APP:@94835:BC:TST123:1234" },
                session.AdvanceTo(S(4.5), out var third));
            Assert.Equal(new[] { "AcceptOrTrack TST123", "HandOff TST123 ZZZZ_CTR" }, Describe(third));

            Assert.Equal(new[] { "#TMZZZZ_CTR:ZZZZ_APP:Thanks" }, session.AdvanceTo(S(5), out var fourth));
            Assert.Empty(fourth);
        }

        [Fact]
        public void Estimates_are_sent_with_their_times_moved_from_the_recorded_time_to_the_clients_clock()
        {
            Assert.True(RecordingFormat.TryRead(
                LoginRecord +
                "[2026-12-06 12:00:01.000 RX]\r\n" +
                "$CQZZZZ_CTR:@94835:EST:TST123:ZZAA:0:2:2026-12-06T11:40:00.0000000Z\r\n" +
                "[2026-12-06 12:00:02.000 TX]\r\n" +
                "$CQZZZZ_APP:@94835:EST:TST123:ABCDE:3:1:2026-12-06T12:30:00.0000000Z\r\n",
                out var recording));
            var clock = new DateTime(2026, 12, 8, 9, 0, 2, DateTimeKind.Utc);
            var session = new PlaybackSession(recording, ServerAddress, () => clock);
            session.FromClient(OwnLogin);

            // The position is 12:00:02 on the 6th and the client's clock says 09:00:02 on the 8th.
            Assert.Equal(
                new[]
                {
                    "$CQZZZZ_CTR:@94835:EST:TST123:ZZAA:0:2:2026-12-08T08:40:00Z",
                    "$CQZZZZ_APP:@94835:EST:TST123:ABCDE:3:1:2026-12-08T09:30:00Z",
                },
                Advance(session, S(2)));
        }

        [Fact]
        public void A_flight_plan_amendment_with_a_route_is_sent_back_and_comes_out_as_an_operation()
        {
            const string amendment = "$AMZZZZ_APP:SERVER:TST123:I:B738:450:ZZAA:1200::35000:ZZBB:1:30:::ZZCC:a plan:3000N12000E ABCDE";
            var session = LoggedIn(LoginRecord + "[2026-12-06 12:00:01.000 TX]\r\n" + amendment + "\r\n");

            Assert.Equal(new[] { amendment }, session.AdvanceTo(S(1), out var operations));
            Assert.Equal(new[] { "AmendRoute TST123 3000N12000E ABCDE" }, Describe(operations));
        }

        [Fact]
        public void Repeated_operations_inside_a_fast_forwarded_start_come_out_at_once_in_order()
        {
            var session = LoggedIn(Operations);
            var clock = new PlaybackClock(S(5));
            Assert.True(clock.JumpTo(S(4.5), S(1)));
            clock.Start(S(1000));

            Assert.Equal(
                new[]
                {
                    "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL350:ZZBB:1:30:3:0:ZZCC:a plan:DCT",
                    "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0",
                    "$CQZZZZ_APP:@94835:BC:TST123:1234",
                },
                session.AdvanceTo(clock.PositionAt(S(1000)), out var operations));
            Assert.Equal(new[] { "Activate TST123", "AcceptOrTrack TST123", "HandOff TST123 ZZZZ_CTR" }, Describe(operations));
        }

        [Fact]
        public void Repeated_operations_inside_a_jump_forward_come_out_at_once_in_order()
        {
            var session = LoggedIn(Operations);
            var clock = new PlaybackClock(S(5));
            clock.Start(S(1000));
            session.AdvanceTo(clock.PositionAt(S(1001)), out var before);
            Assert.Empty(before);

            Assert.True(clock.JumpTo(S(4), S(1001)));

            session.AdvanceTo(clock.PositionAt(S(1001)), out var operations);
            Assert.Equal(new[] { "Activate TST123", "AcceptOrTrack TST123" }, Describe(operations));
        }

        [Fact]
        public void No_repeated_operation_comes_out_before_the_client_logs_in()
        {
            var session = Session(Operations);

            session.AdvanceTo(S(5), out var operations);

            Assert.Empty(operations);
        }

        private const string Echoes =
            LoginRecord +
            "[2026-12-06 12:00:01.000 RX]\r\n" +
            "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL350:ZZBB:1:30:3:0:ZZCC:a plan:DCT\r\n" +
            "[2026-12-06 12:00:02.000 TX]\r\n" +
            "$CQZZZZ_APP:SERVER:FP:TST123\r\n" +
            "[2026-12-06 12:00:02.000 TX]\r\n" +
            "$CQZZZZ_APP:@94835:SC:TST123:DCT\r\n" +
            "[2026-12-06 12:00:03.000 RX]\r\n" +
            "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0\r\n" +
            "[2026-12-06 12:00:03.000 TX]\r\n" +
            "#TMZZZZ_APP:FP:TST123 SET 1234\r\n" +
            "[2026-12-06 12:00:03.000 TX]\r\n" +
            "$CQZZZZ_APP:@94835:BC:TST123:1234\r\n" +
            "[2026-12-06 12:00:03.000 RX]\r\n" +
            "$CQZZZZ_CTR:@94835:SC:TST456:H180\r\n" +
            "[2026-12-06 12:00:04.000 TX]\r\n" +
            "$CQZZZZ_APP:@94835:HT:TST123:ZZZZ_CTR\r\n" +
            "[2026-12-06 12:00:04.000 TX]\r\n" +
            "$CQZZZZ_APP:@94835:WH:TST123\r\n" +
            "[2026-12-06 12:00:04.000 TX]\r\n" +
            "%ZZZZ_APP:24000:5:150:5:30.00000:120.00000:0\r\n" +
            "[2026-12-06 12:00:05.000 TX]\r\n" +
            "#PCZZZZ_APP:ZZZZ_CTR:CCP:TA:TST123:7000\r\n" +
            "[2026-12-06 12:00:05.000 TX]\r\n" +
            "$CQZZZZ_APP:@94835:TA:TST123:7000\r\n" +
            "[2026-12-06 12:00:05.000 RX]\r\n" +
            "#TMZZZZ_CTR:ZZZZ_APP:Thanks\r\n" +
            "[2026-12-06 12:00:06.000 TX]\r\n" +
            "$CQZZZZ_APP:@94835:DR:TST123\r\n";

        [Fact]
        public void Echoed_sent_records_come_out_at_their_recorded_time_in_order_with_the_received_ones()
        {
            var session = LoggedIn(Echoes);

            Assert.Equal(
                new[]
                {
                    "$FPTST123:*A:I:B738:450:ZZAA:1200:1200:FL350:ZZBB:1:30:3:0:ZZCC:a plan:DCT",
                    "$CQZZZZ_APP:@94835:SC:TST123:DCT",
                },
                session.AdvanceTo(S(2.999), out var first));
            Assert.Empty(first);

            Assert.Equal(
                new[]
                {
                    "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0",
                    "$CQZZZZ_APP:@94835:BC:TST123:1234",
                    "$CQZZZZ_CTR:@94835:SC:TST456:H180",
                },
                session.AdvanceTo(S(3), out var second));
            Assert.Empty(second);

            Assert.Empty(session.AdvanceTo(S(4), out var third));
            Assert.Empty(third);

            Assert.Equal(
                new[] { "#PCZZZZ_APP:ZZZZ_CTR:CCP:TA:TST123:7000", "#TMZZZZ_CTR:ZZZZ_APP:Thanks" },
                session.AdvanceTo(S(5), out var fourth));
            Assert.Equal(new[] { "Cfl TST123 -1 7000" }, Describe(fourth));

            Assert.Empty(session.AdvanceTo(S(6), out var fifth));
            Assert.Equal(new[] { "Drop TST123" }, Describe(fifth));
        }

        private const string HandOffAndAccept =
            LoginRecord +
            "[2026-12-06 12:00:01.000 RX]\r\n" +
            "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0\r\n" +
            "[2026-12-06 12:00:01.500 RX]\r\n" +
            "$HAZZZZ_CTR:ZZZZ_APP:TST123\r\n" +
            "[2026-12-06 12:00:02.000 TX]\r\n" +
            "$HOZZZZ_APP:ZZZZ_CTR:TST123\r\n" +
            "[2026-12-06 12:00:03.000 RX]\r\n" +
            "$HAZZZZ_CTR:ZZZZ_APP:TST123\r\n" +
            "[2026-12-06 12:00:03.000 RX]\r\n" +
            "$CQZZZZ_CTR:@94835:HT:TST123:ZZZZ_APP\r\n" +
            "[2026-12-06 12:00:04.000 RX]\r\n" +
            "#TMZZZZ_CTR:ZZZZ_APP:Thanks\r\n" +
            "[2026-12-06 12:00:04.000 RX]\r\n" +
            "$HAZZZZ_CTR:ZZZZ_APP:TST456\r\n" +
            "[2026-12-06 12:00:04.000 RX]\r\n" +
            "$HAZZZZ_FSS:ZZZZ_APP:TST123\r\n";

        [Fact]
        public void The_targets_acceptance_of_a_hand_off_is_held_back_until_the_hand_off_is_finished()
        {
            var session = LoggedIn(HandOffAndAccept);
            Assert.Equal(
                new[] { "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0", "$HAZZZZ_CTR:ZZZZ_APP:TST123" },
                Advance(session, S(1.5)));
            Assert.Empty(session.AdvanceTo(S(2), out var handOff));

            Assert.Equal(
                new[] { "#TMZZZZ_CTR:ZZZZ_APP:Thanks", "$HAZZZZ_CTR:ZZZZ_APP:TST456", "$HAZZZZ_FSS:ZZZZ_APP:TST123" },
                Advance(session, S(4)));
            Assert.Empty(Advance(session, S(5)));

            session.Finished(handOff);

            Assert.Equal(
                new[] { "$HAZZZZ_CTR:ZZZZ_APP:TST123", "$CQZZZZ_CTR:@94835:HT:TST123:ZZZZ_APP" },
                Advance(session, S(5)));
            Assert.Empty(Advance(session, S(6)));
        }

        [Fact]
        public void The_acceptance_inside_a_fast_forwarded_start_waits_for_the_hand_off_it_answers()
        {
            var session = LoggedIn(HandOffAndAccept);

            Assert.Equal(
                new[]
                {
                    "@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0",
                    "$HAZZZZ_CTR:ZZZZ_APP:TST123",
                    "#TMZZZZ_CTR:ZZZZ_APP:Thanks",
                    "$HAZZZZ_CTR:ZZZZ_APP:TST456",
                    "$HAZZZZ_FSS:ZZZZ_APP:TST123",
                },
                session.AdvanceTo(S(4), out var operations));

            session.Finished(Array.Empty<RepeatedOperation>());
            Assert.Empty(Advance(session, S(4)));

            session.Finished(operations);
            Assert.Equal(
                new[] { "$HAZZZZ_CTR:ZZZZ_APP:TST123", "$CQZZZZ_CTR:@94835:HT:TST123:ZZZZ_APP" },
                Advance(session, S(4)));
        }
    }
}
