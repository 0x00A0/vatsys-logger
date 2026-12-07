// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class SpeedCorrectionTests
    {
        private static readonly DateTime Previous = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

        [Theory]
        [InlineData(1, 5)]
        [InlineData(2, 10)]
        [InlineData(16, 80)]
        public void Ground_speed_is_measured_over_the_recorded_time_between_two_positions(int speed, double recordedSeconds)
        {
            var arrival = Previous.AddSeconds(5);

            Assert.Equal(Previous.AddSeconds(recordedSeconds), SpeedCorrection.RecordedArrival(Previous, arrival, speed));
        }

        [Theory]
        [InlineData(1200, 1, 1200)]
        [InlineData(1200, 2, 600)]
        [InlineData(-3200, 16, -200)]
        public void Vertical_speed_is_brought_back_to_recorded_time(double measured, int speed, double recorded)
        {
            Assert.Equal(recorded, SpeedCorrection.RecordedVerticalSpeed(measured, speed));
        }

        [Fact]
        public void A_track_without_a_vertical_speed_stays_without_one()
        {
            Assert.Equal(SpeedCorrection.NoVerticalSpeed, SpeedCorrection.RecordedVerticalSpeed(SpeedCorrection.NoVerticalSpeed, 4));
        }

        [Fact]
        public void History_fill_points_split_the_gap_evenly()
        {
            Assert.Equal(30.25, SpeedCorrection.HistoryFill(30.0, 31.0, 1, 3));
            Assert.Equal(30.5, SpeedCorrection.HistoryFill(30.0, 31.0, 2, 3));
            Assert.Equal(30.75, SpeedCorrection.HistoryFill(30.0, 31.0, 3, 3));
        }

        [Theory]
        [InlineData(5.0, 1, 0)]
        [InlineData(5.0, 2, 1)]
        [InlineData(2.5, 2, 0)]
        [InlineData(3.8, 2, 1)]
        [InlineData(5.0, 16, 15)]
        [InlineData(0.3, 4, 0)]
        public void Missing_history_points_follow_the_recorded_time_between_two_points(double wallSeconds, int speed, int missing)
        {
            Assert.Equal(missing, SpeedCorrection.MissingHistoryPoints(TimeSpan.FromSeconds(wallSeconds), speed));
        }
    }
}
