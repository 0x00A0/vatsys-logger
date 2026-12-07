// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class PlaybackClockTests
    {
        private static readonly TimeSpan Length = TimeSpan.FromMinutes(10);

        private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

        [Fact]
        public void Before_start_the_position_stays_at_the_first_record()
        {
            var clock = new PlaybackClock(Length);

            Assert.Equal(TimeSpan.Zero, clock.PositionAt(S(100)));
        }

        [Fact]
        public void After_start_the_position_follows_wall_time()
        {
            var clock = new PlaybackClock(Length);

            clock.Start(S(100));

            Assert.Equal(TimeSpan.Zero, clock.PositionAt(S(100)));
            Assert.Equal(S(2.5), clock.PositionAt(S(102.5)));
        }

        [Fact]
        public void Pause_stops_the_position_and_resume_continues_from_it()
        {
            var clock = new PlaybackClock(Length);
            clock.Start(S(100));

            clock.Pause(S(103));
            Assert.True(clock.IsPaused);
            Assert.Equal(S(3), clock.PositionAt(S(160)));

            clock.Resume(S(160));
            Assert.False(clock.IsPaused);
            Assert.Equal(S(3), clock.PositionAt(S(160)));
            Assert.Equal(S(5), clock.PositionAt(S(162)));
        }

        [Theory]
        [InlineData(1, 10)]
        [InlineData(2, 20)]
        [InlineData(4, 40)]
        public void Speed_multiplies_the_clock(int speed, double expectedSeconds)
        {
            var clock = new PlaybackClock(Length);
            clock.SetSpeed(speed, S(0));
            clock.Start(S(100));

            Assert.Equal(speed, clock.Speed);
            Assert.Equal(S(expectedSeconds), clock.PositionAt(S(110)));
        }

        [Fact]
        public void A_speed_change_mid_playback_takes_effect_from_the_current_position()
        {
            var clock = new PlaybackClock(Length);
            clock.Start(S(100));

            clock.SetSpeed(4, S(110));
            Assert.Equal(S(10), clock.PositionAt(S(110)));
            Assert.Equal(S(30), clock.PositionAt(S(115)));

            clock.SetSpeed(2, S(115));
            Assert.Equal(S(32), clock.PositionAt(S(116)));
        }

        [Fact]
        public void A_jump_forward_moves_the_position_and_the_clock_runs_on_from_there()
        {
            var clock = new PlaybackClock(Length);
            clock.Start(S(100));
            clock.SetSpeed(2, S(100));

            Assert.True(clock.JumpTo(S(300), S(110)));

            Assert.Equal(S(300), clock.PositionAt(S(110)));
            Assert.Equal(S(302), clock.PositionAt(S(111)));
        }

        [Fact]
        public void A_jump_to_an_earlier_position_is_refused()
        {
            var clock = new PlaybackClock(Length);
            clock.Start(S(100));

            Assert.False(clock.JumpTo(S(5), S(110)));

            Assert.Equal(S(10), clock.PositionAt(S(110)));
            Assert.Equal(S(11), clock.PositionAt(S(111)));
        }

        [Fact]
        public void A_jump_past_the_last_record_is_refused()
        {
            var clock = new PlaybackClock(Length);
            clock.Start(S(100));

            Assert.False(clock.JumpTo(Length + TimeSpan.FromMilliseconds(1), S(110)));
            Assert.Equal(S(10), clock.PositionAt(S(110)));

            Assert.True(clock.JumpTo(Length, S(110)));
            Assert.Equal(Length, clock.PositionAt(S(110)));
        }

        [Fact]
        public void The_position_stops_at_the_last_record()
        {
            var clock = new PlaybackClock(S(30));
            clock.Start(S(100));

            Assert.Equal(S(30), clock.PositionAt(S(200)));
        }

        [Fact]
        public void A_jump_while_paused_moves_the_position_and_stays_paused()
        {
            var clock = new PlaybackClock(Length);
            clock.Start(S(100));
            clock.Pause(S(110));

            Assert.True(clock.JumpTo(S(200), S(120)));
            Assert.True(clock.IsPaused);
            Assert.Equal(S(200), clock.PositionAt(S(150)));

            clock.Resume(S(150));
            Assert.Equal(S(201), clock.PositionAt(S(151)));
        }

        [Fact]
        public void Before_start_a_jump_sets_the_start_position_and_may_move_it_back()
        {
            var clock = new PlaybackClock(Length);

            Assert.True(clock.JumpTo(S(60), S(1)));
            Assert.Equal(S(60), clock.PositionAt(S(50)));
            Assert.True(clock.JumpTo(S(20), S(51)));
            Assert.Equal(S(20), clock.PositionAt(S(99)));

            clock.Start(S(100));
            Assert.Equal(S(25), clock.PositionAt(S(105)));
        }

        [Fact]
        public void Before_start_a_start_position_past_the_last_record_is_refused()
        {
            var clock = new PlaybackClock(Length);

            Assert.False(clock.JumpTo(Length + S(1), S(1)));
            Assert.False(clock.JumpTo(S(-1), S(1)));

            Assert.Equal(TimeSpan.Zero, clock.PositionAt(S(2)));
        }
    }
}
