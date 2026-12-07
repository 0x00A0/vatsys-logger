// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class SentPacketTests
    {
        private const string Me = "ZZZZ_APP";

        private static T Repeated<T>(string packet)
            where T : RepeatedOperation
        {
            var sent = SentPacket.Read(packet, Me);
            Assert.False(sent.IsEchoed);
            var operation = Assert.IsType<T>(sent.Operation);
            Assert.Equal("TST123", operation.Aircraft);
            return operation;
        }

        [Theory]
        [InlineData("$CQZZZZ_APP:@94835:EST:TST123:ZZZZ:0:0:2026-12-06T12:10:00.0000000Z")]
        [InlineData("$CQZZZZ_APP:@94835:EST:TST123:ABCDE:3:2:2026-12-06T12:10:00.0000000Z")]
        public void An_estimate_with_a_time_activates_the_flight(string packet)
        {
            Repeated<ActivateOperation>(packet);
        }

        [Theory]
        [InlineData("$CQZZZZ_APP:@94835:IT:TST123")]
        [InlineData("$HAZZZZ_APP:ZZZZ_CTR:TST123")]
        public void Tracking_or_accepting_a_handoff_is_accept_or_track(string packet)
        {
            Repeated<AcceptOrTrackOperation>(packet);
        }

        [Fact]
        public void A_handoff_names_the_controller_it_goes_to()
        {
            Assert.Equal("ZZZZ_CTR", Repeated<HandOffOperation>("$HOZZZZ_APP:ZZZZ_CTR:TST123").Controller);
        }

        [Fact]
        public void Dropping_track_is_drop()
        {
            Repeated<DropOperation>("$CQZZZZ_APP:@94835:DR:TST123");
        }

        [Fact]
        public void A_cleared_level_carries_the_recorded_level()
        {
            var level = Repeated<CflOperation>("$CQZZZZ_APP:@94835:TA:TST123:12884901895000").Level;

            Assert.Equal(3000, level.Lower);
            Assert.Equal(7000, level.Upper);
        }

        [Fact]
        public void A_flight_plan_amendment_with_a_route_is_echoed_and_sets_the_route_and_requested_level()
        {
            var sent = SentPacket.Read("$AMZZZZ_APP:SERVER:TST123:I:B738:420:ZZZZ:2135::9800:ZZZY:0:0::::RMK:3000N12000E ABCDE", Me);

            Assert.True(sent.IsEchoed);
            var amendment = Assert.IsType<AmendOperation>(sent.Operation);
            Assert.Equal("TST123", amendment.Aircraft);
            Assert.Equal("3000N12000E ABCDE", amendment.Route);
            Assert.Equal(9800, amendment.RequestedLevel);
        }

        [Theory]
        // Shared state to all controllers.
        [InlineData("$CQZZZZ_APP:@94835:BC:TST123:2604")]
        [InlineData("$CQZZZZ_APP:@94835:SC:TST123:DCT")]
        [InlineData("$CQZZZZ_APP:@94835:SC:TST123:")]
        [InlineData("$CQZZZZ_APP:@94835:GD:TST123:RWY 16")]
        [InlineData("$CQZZZZ_APP:@94835:FA:TST123:37000")]
        // Estimates that are no activation: pilot estimate, finish, cancelled.
        [InlineData("$CQZZZZ_APP:@94835:EST:TST123:ABCDE:0:1:2026-12-06T12:10:00.0000000Z")]
        [InlineData("$CQZZZZ_APP:@94835:EST:TST123:ABCDE:3:3:2026-12-06T12:10:00.0000000Z")]
        [InlineData("$CQZZZZ_APP:@94835:EST:TST123:::3:")]
        [InlineData("$CQZZZZ_APP:@94835:EST:TST123:ABCDE:3:0:")]
        [InlineData("$CQZZZZ_APP:@94835:EST:TST123:ABCDE:3:2:")]
        // Flight plan amendment without a route, or with more fields than vatSys sends.
        [InlineData("$AMZZZZ_APP:SERVER:TST123:I:B738:420:ZZZZ:2135::9800:ZZZY:0:0::::RMK:")]
        [InlineData("$AMZZZZ_APP:SERVER:TST123:I:B738:420:ZZZZ:2135::9800:ZZZY:0:0::::RMK:DCT:ABCDE")]
        // Shared state sent to one controller.
        [InlineData("#PCZZZZ_APP:ZZZZ_CTR:CCP:SC:TST123:DCT")]
        [InlineData("#PCZZZZ_APP:ZZZZ_CTR:CCP:BC:TST123:2604")]
        [InlineData("#PCZZZZ_APP:ZZZZ_CTR:CCP:GD:TST123:RWY 16")]
        [InlineData("#PCZZZZ_APP:ZZZZ_CTR:CCP:TA:TST123:7000")]
        public void The_recorded_controllers_other_state_changes_are_echoed(string packet)
        {
            var sent = SentPacket.Read(packet, Me);

            Assert.True(sent.IsEchoed);
            Assert.Null(sent.Operation);
        }

        [Theory]
        // Session packets.
        [InlineData("#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9")]
        [InlineData("#DAZZZZ_APP:1000001")]
        [InlineData("%ZZZZ_APP:24000:5:150:5:30.00000:120.00000:0")]
        [InlineData("#SBZZZZ_APP:TST123:PIR")]
        [InlineData("$ZRZZZZ_APP:SERVER:ffeeddccbbaa99887766554433221100")]
        // Queries to the server or to one client, and their answers.
        [InlineData("$CQZZZZ_APP:SERVER:FP:TST123")]
        [InlineData("$CQZZZZ_APP:SERVER:ATC:ZZZZ_CTR")]
        [InlineData("$CQZZZZ_APP:SERVER:IP")]
        [InlineData("$CQZZZZ_APP:SERVER:CAPS")]
        [InlineData("$CQZZZZ_APP:ZZZZ_CTR:RN")]
        [InlineData("$CQZZZZ_APP:ZZZZ_CTR:CAPS")]
        [InlineData("$CQZZZZ_APP:ZZZZ_CTR:INF")]
        [InlineData("$CQZZZZ_APP:ZZZZ_CTR:ATIS")]
        [InlineData("$CQZZZZ_APP:@94835:WH:TST123")]
        [InlineData("$CRZZZZ_APP:ZZZZ_CTR:RN:Test Person:ZZZZ:5")]
        // Text to a frequency or a person.
        [InlineData("#TMZZZZ_APP:@28120:TST123, climb to 7000")]
        [InlineData("#TMZZZZ_APP:ZZZZ_CTR:Hello")]
        // vatSys shows these as a private message from itself and changes nothing.
        [InlineData("#TMZZZZ_APP:FP:TST123 release")]
        [InlineData("#TMZZZZ_APP:FP:TST123 SET 2604")]
        // From vatSys's own callsign these make an online-controller entry that tracks the
        // aircraft; vatSys deletes it after 60 s without a position and releases the aircraft.
        [InlineData("$CQZZZZ_APP:@94835:HT:TST123:ZZZZ_CTR")]
        [InlineData("#PCZZZZ_APP:ZZZZ_CTR:CCP:IH:TST123")]
        // Ignored by vatSys, or a voice line.
        [InlineData("#PCZZZZ_APP:ZZZZ_CTR:CCP:HC:TST123")]
        [InlineData("#PCZZZZ_APP:ZZZZ_CTR:CCP:ST:TST123:1:RWY 16")]
        [InlineData("#PCZZZZ_APP:ZZZZ_CTR:CCP:IC:127.0.0.1:1234")]
        [InlineData("#PCZZZZ_APP:ZZZZ_CTR:CCP:VER")]
        // Another controller's packets.
        [InlineData("$CQZZZZ_CTR:@94835:IT:TST123")]
        [InlineData("$HOZZZZ_CTR:ZZZZ_APP:TST123")]
        [InlineData("$HAZZZZ_CTR:ZZZZ_APP:TST123")]
        [InlineData("$CQZZZZ_CTR:@94835:TA:TST123:7000")]
        [InlineData("$CQZZZZ_APP_2:@94835:DR:TST123")]
        [InlineData("$CQZZZZ_CTR:@94835:BC:TST123:2604")]
        [InlineData("$CQZZZZ_APP_2:@94835:SC:TST123:DCT")]
        [InlineData("#PCZZZZ_CTR:ZZZZ_APP:CCP:SC:TST123:DCT")]
        [InlineData("$AMZZZZ_CTR:SERVER:TST123:I:B738:420:ZZZZ:2135::9800:ZZZY:0:0::::RMK:")]
        // Cleared levels that cannot be read.
        [InlineData("$CQZZZZ_APP:@94835:TA:TST123:FL240")]
        [InlineData("$CQZZZZ_APP:@94835:TA:TST123:-2")]
        // Packets cut short.
        [InlineData("$CQZZZZ_APP:@94835:EST:TST123")]
        [InlineData("$CQZZZZ_APP:@94835:EST:TST123:ABCDE:3")]
        [InlineData("$CQZZZZ_APP:@94835:IT")]
        [InlineData("$CQZZZZ_APP:@94835:IT:")]
        [InlineData("$CQZZZZ_APP:@94835:TA:TST123")]
        [InlineData("$CQZZZZ_APP:@94835:BC")]
        [InlineData("$CQZZZZ_APP:@94835:BC:")]
        [InlineData("#PCZZZZ_APP:ZZZZ_CTR:CCP:SC")]
        [InlineData("$HOZZZZ_APP:ZZZZ_CTR")]
        [InlineData("$HAZZZZ_APP")]
        [InlineData("$AMZZZZ_APP:SERVER")]
        [InlineData("$AM")]
        [InlineData("")]
        [InlineData(null)]
        public void Everything_else_is_neither_repeated_nor_echoed(string packet)
        {
            var sent = SentPacket.Read(packet, Me);

            Assert.False(sent.IsEchoed);
            Assert.Null(sent.Operation);
        }
    }
}
