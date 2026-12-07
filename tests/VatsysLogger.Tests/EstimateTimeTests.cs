// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class EstimateTimeTests
    {
        private static readonly TimeSpan TwoHours = TimeSpan.FromHours(2);

        [Theory]
        [InlineData(
            "$CQZZZZ_CTR:@94835:EST:TST123:ZZAA:0:2:2026-12-06T11:40:06.5473194Z",
            "$CQZZZZ_CTR:@94835:EST:TST123:ZZAA:0:2:2026-12-06T13:40:06.5473194Z")]
        [InlineData(
            "$CQZZZZ_CTR:ZZZZ_APP:EST:TST123:33 12+:3:0:2026-12-06T23:10:00.0000000Z",
            "$CQZZZZ_CTR:ZZZZ_APP:EST:TST123:33 12+:3:0:2026-12-07T01:10:00Z")]
        public void The_time_of_an_estimate_is_moved(string packet, string moved)
        {
            Assert.Equal(moved, EstimateTime.Shift(packet, TwoHours));
        }

        [Theory]
        // Cancelled estimate and finish: no time.
        [InlineData("$CQZZZZ_CTR:@94835:EST:TST123:ZZAA:0:2:")]
        [InlineData("$CQZZZZ_CTR:@94835:EST:TST123:::3:")]
        // A time that cannot be read.
        [InlineData("$CQZZZZ_CTR:@94835:EST:TST123:ZZAA:0:2:soon")]
        // No estimate.
        [InlineData("$CQZZZZ_CTR:@94835:TA:TST123:7000:0:2:2026-12-06T11:40:06.5473194Z")]
        [InlineData("#TMZZZZ_CTR:ZZZZ_APP:EST:TST123:ZZAA:0:2:2026-12-06T11:40:06.5473194Z")]
        [InlineData("@N:TST123:1200:1:30.00000:120.00000:5000:250:0:0")]
        [InlineData("$CQZZZZ_CTR:@94835:EST")]
        [InlineData("")]
        [InlineData(null)]
        public void Every_other_packet_comes_back_unchanged(string packet)
        {
            Assert.Equal(packet, EstimateTime.Shift(packet, TwoHours));
        }
    }
}
