// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class RepeatedOperationDriverHandOffDropCflTests : RepeatedOperationDriverTestBase
    {
        [Fact]
        public void Hand_off_hands_jurisdiction_to_the_recorded_controller_and_is_done_once_the_handoff_has_held()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);
            var driver = Driver(HandOff("TST123"));

            driver.Tick(S(0));
            Assert.Equal(new[] { "TST123 HandOff ZZZZ_CTR" }, Fdrs.Steps);
            Assert.Equal(Status(FdrState.Handover, true), Fdrs.Read("TST123"));

            driver.Tick(S(0.25));
            Assert.Equal(new[] { "TST123" }, ReadsAt(driver, 2.25));
            Assert.Empty(ReadsAt(driver, 2.5));
            Assert.Equal(new[] { "TST123 HandOff ZZZZ_CTR" }, Fdrs.Steps);
        }

        [Fact]
        public void Hand_off_to_a_controller_vatSys_does_not_know_yet_is_tried_again_until_it_does()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);
            var driver = Driver(HandOff("TST123", "ZZZZ_FSS"));

            driver.Tick(S(0));
            driver.Tick(S(1.75));
            Assert.Equal(Status(FdrState.Controlled, true), Fdrs.Read("TST123"));

            Fdrs.Known.Add("ZZZZ_FSS");
            driver.Tick(S(2));

            Assert.Equal(new[] { "TST123 HandOff ZZZZ_FSS", "TST123 HandOff ZZZZ_FSS" }, Fdrs.Steps);
            Assert.Equal(Status(FdrState.Handover, true), Fdrs.Read("TST123"));
        }

        [Theory]
        [InlineData("Controlled")]
        [InlineData("Uncontrolled")]
        [InlineData("Handover")]
        [InlineData("Coordinated")]
        public void Hand_off_and_drop_do_nothing_to_an_aircraft_that_is_not_mine(string state)
        {
            Fdrs.Set("TST123", Enum.Parse<FdrState>(state));
            var driver = Driver(HandOff("TST123"), Drop("TST123"));

            driver.Tick(S(0));

            Assert.Empty(Fdrs.Steps);
            Assert.Empty(ReadsAt(driver, 0.25));
            Assert.Equal(Status(Enum.Parse<FdrState>(state), false), Fdrs.Read("TST123"));
        }

        [Fact]
        public void Drop_releases_an_aircraft_of_mine_and_is_done_once_it_has_stayed_released()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);
            Fdrs.SetCleared("TST123", -1, 24000);
            var driver = Driver(Drop("TST123"));

            driver.Tick(S(0));
            Assert.Equal(new[] { "TST123 Release" }, Fdrs.Steps);
            Assert.Equal(Status(FdrState.Uncontrolled, false), Fdrs.Read("TST123"));

            driver.Tick(S(0.25));
            Assert.Equal(new[] { "TST123" }, ReadsAt(driver, 2.25));
            Assert.Empty(ReadsAt(driver, 2.5));
            Assert.Equal(new[] { "TST123 Release" }, Fdrs.Steps);
        }

        [Theory]
        [InlineData("24000", "TST123 SetClearedLevel -1 24000", -1, 24000)]
        [InlineData("1200", "TST123 SetClearedLevel -1 1200", -1, 1200)]
        [InlineData("0", "TST123 SetClearedLevel requested", -1, 35000)]
        [InlineData("-1", "TST123 SetClearedLevel -1 -1", -1, -1)]
        [InlineData("12884901895000", "TST123 SetClearedLevel 3000 7000", 3000, 7000)]
        public void Cleared_level_reaches_vatSys_exactly_as_recorded_and_is_done_once_it_has_held(string recorded, string step, int lower, int upper)
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);
            Fdrs.SetCleared("TST123", -1, 9000);
            Fdrs.SetRequested("TST123", 35000);
            var driver = Driver(Cfl("TST123", recorded));

            driver.Tick(S(0));
            Assert.Equal(new[] { step }, Fdrs.Steps);
            Assert.Equal(new FdrStatus(FdrState.Controlled, true, lower, upper, 35000), Fdrs.Read("TST123"));

            driver.Tick(S(0.25));
            Assert.Equal(new[] { "TST123" }, ReadsAt(driver, 2.25));
            Assert.Empty(ReadsAt(driver, 2.5));
            Assert.Equal(new[] { step }, Fdrs.Steps);
        }

        [Fact]
        public void Cleared_level_is_set_on_an_aircraft_that_is_not_mine_too()
        {
            Fdrs.Set("TST123", FdrState.Uncontrolled);

            Batch(Cfl("TST123", "7000"));

            Assert.Equal(new[] { "TST123 SetClearedLevel -1 7000" }, Fdrs.Steps);
        }

        [Fact]
        public void Cleared_level_already_set_does_nothing()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);
            Fdrs.SetCleared("TST123", -1, 7000);

            var driver = Batch(Cfl("TST123", "7000"));

            Assert.Empty(Fdrs.Steps);
            Assert.Empty(ReadsAt(driver, 0.25));
        }

        [Fact]
        public void An_operation_is_reported_finished_once_when_it_is_done()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);
            var handOff = HandOff("TST123");
            var driver = Driver(handOff);

            driver.Tick(S(0));
            driver.Tick(S(0.25));
            Assert.Empty(driver.TakeFinished());

            driver.Tick(S(2.25));
            Assert.Same(handOff, Assert.Single(driver.TakeFinished()));
            Assert.Empty(driver.TakeFinished());
        }

        [Fact]
        public void An_operation_is_reported_finished_when_it_is_dropped_after_thirty_seconds()
        {
            var handOff = HandOff("TST123");
            var driver = Driver(handOff);

            driver.Tick(S(0));
            driver.Tick(S(29.75));
            Assert.Empty(driver.TakeFinished());

            driver.Tick(S(30));
            Assert.Same(handOff, Assert.Single(driver.TakeFinished()));
        }

        [Fact]
        public void Superseded_and_cleared_operations_are_reported_finished()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);
            var handOff = HandOff("TST123");
            var track = Track("TST456");
            var driver = new RepeatedOperationDriver(Fdrs);

            driver.Add(new[] { handOff, track, Track("TST123") });
            Assert.Same(handOff, Assert.Single(driver.TakeFinished()));

            driver.Clear();
            Assert.Equal(2, driver.TakeFinished().Count);
        }
    }
}
