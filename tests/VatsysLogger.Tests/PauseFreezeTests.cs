// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class PauseFreezeTests
    {
        private static readonly DateTime Noon = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

        private static DateTime At(double seconds) => Noon.AddSeconds(seconds);

        [Fact]
        public void Nothing_is_held_before_the_first_pause()
        {
            var freeze = new PauseFreeze();

            Assert.False(freeze.IsPaused);
            Assert.False(freeze.IsHeld(At(0)));
            Assert.Equal(TimeSpan.Zero, freeze.PausedBetween(At(0), At(5)));
        }

        [Fact]
        public void The_checks_are_held_while_paused_and_for_the_settle_time_after()
        {
            var freeze = new PauseFreeze();
            freeze.SetPaused(true, At(10));

            Assert.True(freeze.IsPaused);
            Assert.True(freeze.IsHeld(At(500)));

            freeze.SetPaused(false, At(600));

            Assert.False(freeze.IsPaused);
            Assert.True(freeze.IsHeld(At(619)));
            Assert.False(freeze.IsHeld(At(620)));
        }

        [Fact]
        public void The_paused_part_of_a_span_is_what_lies_inside_it()
        {
            var freeze = new PauseFreeze();
            freeze.SetPaused(true, At(10));
            freeze.SetPaused(false, At(70));

            Assert.Equal(TimeSpan.FromSeconds(60), freeze.PausedBetween(At(8), At(73)));
            Assert.Equal(TimeSpan.FromSeconds(20), freeze.PausedBetween(At(50), At(73)));
            Assert.Equal(TimeSpan.Zero, freeze.PausedBetween(At(70), At(75)));
            Assert.Equal(TimeSpan.Zero, freeze.PausedBetween(At(0), At(10)));
        }

        [Fact]
        public void Two_pauses_inside_one_span_add_up_and_a_running_pause_counts_up_to_the_end_of_the_span()
        {
            var freeze = new PauseFreeze();
            freeze.SetPaused(true, At(10));
            freeze.SetPaused(false, At(12));
            freeze.SetPaused(true, At(13));

            Assert.Equal(TimeSpan.FromSeconds(4), freeze.PausedBetween(At(9), At(15)));
        }

        [Fact]
        public void Saying_the_same_state_twice_changes_nothing()
        {
            var freeze = new PauseFreeze();
            freeze.SetPaused(true, At(10));
            freeze.SetPaused(true, At(30));
            freeze.SetPaused(false, At(40));
            freeze.SetPaused(false, At(90));

            Assert.Equal(TimeSpan.FromSeconds(30), freeze.PausedBetween(At(0), At(100)));
            Assert.False(freeze.IsHeld(At(60)));
        }

        [Fact]
        public void Clearing_forgets_every_pause()
        {
            var freeze = new PauseFreeze();
            freeze.SetPaused(true, At(10));
            freeze.SetPaused(false, At(70));
            freeze.SetPaused(true, At(80));

            freeze.Clear();

            Assert.False(freeze.IsPaused);
            Assert.False(freeze.IsHeld(At(81)));
            Assert.Equal(TimeSpan.Zero, freeze.PausedBetween(At(0), At(100)));
        }
    }
}
