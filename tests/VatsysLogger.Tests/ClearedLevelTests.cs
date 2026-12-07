// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class ClearedLevelTests
    {
        [Theory]
        [InlineData("7000", 7000)]
        [InlineData("24000", 24000)]
        [InlineData("1200", 1200)]
        [InlineData("1", 1)]
        [InlineData("2", 2)]
        [InlineData("150000", 150000)]
        public void A_plain_value_is_the_upper_level_exactly_as_recorded(string recorded, int upper)
        {
            var level = ClearedLevel.Parse(recorded);

            Assert.False(level.IsRequestedLevel);
            Assert.Equal(-1, level.Lower);
            Assert.Equal(upper, level.Upper);
        }

        [Fact]
        public void Zero_is_the_requested_level()
        {
            var level = ClearedLevel.Parse("0");

            Assert.True(level.IsRequestedLevel);
            Assert.Equal(-1, level.Lower);
            Assert.Equal(-1, level.Upper);
        }

        [Fact]
        public void Minus_one_is_no_cleared_level()
        {
            var level = ClearedLevel.Parse("-1");

            Assert.False(level.IsRequestedLevel);
            Assert.Equal(-1, level.Lower);
            Assert.Equal(-1, level.Upper);
        }

        [Theory]
        // (3000 << 32) + 7000
        [InlineData("12884901895000", 3000, 7000)]
        // (2 << 32) + 6000
        [InlineData("8589940592", 2, 6000)]
        // (1200 << 32) + 1200
        [InlineData("5153960756400", 1200, 1200)]
        public void A_block_is_split_into_its_lower_and_upper_level(string recorded, int lower, int upper)
        {
            var level = ClearedLevel.Parse(recorded);

            Assert.False(level.IsRequestedLevel);
            Assert.Equal(lower, level.Lower);
            Assert.Equal(upper, level.Upper);
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("FL240")]
        [InlineData("240B260")]
        [InlineData("24000.5")]
        [InlineData(" 24000")]
        [InlineData("24000 ")]
        [InlineData("-2")]
        [InlineData("-24000")]
        // (7000 << 32) + 3000: lower above upper, which vatSys never sends.
        [InlineData("30064771075000")]
        // (1 << 32) + 3000000000: upper beyond what vatSys stores.
        [InlineData("7294967296")]
        [InlineData("99999999999999999999")]
        public void A_value_that_is_not_one_of_these_forms_is_not_read(string recorded)
        {
            Assert.Null(ClearedLevel.Parse(recorded));
        }

        [Theory]
        [InlineData("24000", -1, 24000, 35000, true)]
        [InlineData("24000", -1, 23000, 35000, false)]
        [InlineData("24000", 3000, 24000, 35000, false)]
        [InlineData("0", -1, 35000, 35000, true)]
        [InlineData("0", -1, 24000, 35000, false)]
        [InlineData("-1", -1, -1, 35000, true)]
        [InlineData("-1", -1, 24000, 35000, false)]
        [InlineData("12884901895000", 3000, 7000, 35000, true)]
        [InlineData("12884901895000", -1, 7000, 35000, false)]
        public void A_level_is_set_when_the_record_holds_exactly_it(string recorded, int lower, int upper, int requested, bool isSet)
        {
            var record = new FdrStatus(FdrState.Controlled, true, lower, upper, requested);

            Assert.Equal(isSet, ClearedLevel.Parse(recorded).IsSetOn(record));
        }
    }
}
