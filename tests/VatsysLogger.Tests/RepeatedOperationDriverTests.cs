// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    /// <remarks>
    /// A pending operation reads its aircraft's record on every tick, so the reads of one tick
    /// show which operations are still pending.
    /// </remarks>
    public class RepeatedOperationDriverTests : RepeatedOperationDriverTestBase
    {
        [Fact]
        public void Activate_estimates_the_flight_and_is_done_once_it_has_stayed_coordinated()
        {
            Fdrs.Set("TST123", FdrState.Preactive);
            var driver = Driver(Activate("TST123"));

            driver.Tick(S(0));
            Assert.Equal(new[] { "TST123 Estimate" }, Fdrs.Steps);

            driver.Tick(S(0.25));
            driver.Tick(S(2));
            Assert.Equal(new[] { "TST123" }, ReadsAt(driver, 2.25));
            Assert.Empty(ReadsAt(driver, 2.5));
            Assert.Equal(new[] { "TST123 Estimate" }, Fdrs.Steps);
        }

        [Theory]
        [InlineData("Inactive", "TST123 Estimate|TST123 HandOffFirst|TST123 Accept")]
        [InlineData("Preactive", "TST123 Estimate|TST123 HandOffFirst|TST123 Accept")]
        [InlineData("Coordinated", "TST123 HandOffFirst|TST123 Accept")]
        [InlineData("Uncontrolled", "TST123 Accept")]
        [InlineData("HandoverFirst", "TST123 Accept")]
        [InlineData("Handover", "TST123 Accept")]
        [InlineData("Inhibited", "TST123 Accept")]
        public void Accept_or_track_hands_off_first_where_needed_then_accepts_one_step_per_tick(string state, string steps)
        {
            Fdrs.Set("TST123", Enum.Parse<FdrState>(state));
            var driver = Driver(Track("TST123"));

            for (var tick = 0; tick < 4; tick++)
            {
                driver.Tick(S(tick * 0.25));
            }

            Assert.Equal(steps.Split('|'), Fdrs.Steps);
            Assert.Equal(Status(FdrState.Controlled, true), Fdrs.Read("TST123"));

            driver.Tick(S(3));
            Assert.Empty(ReadsAt(driver, 4));
            Assert.Equal(steps.Split('|'), Fdrs.Steps);
        }

        [Fact]
        public void A_step_waits_for_a_state_that_arrives_late()
        {
            Fdrs.Set("TST123", FdrState.Preactive);
            Fdrs.Reacts = false;
            var driver = Driver(Track("TST123"));

            driver.Tick(S(0));
            driver.Tick(S(0.5));
            driver.Tick(S(1));
            Assert.Equal(new[] { "TST123 Estimate" }, Fdrs.Steps);

            Fdrs.Set("TST123", FdrState.Coordinated);
            driver.Tick(S(1.25));

            Assert.Equal(new[] { "TST123 Estimate", "TST123 HandOffFirst" }, Fdrs.Steps);
        }

        [Fact]
        public void A_step_without_effect_is_done_again_after_two_seconds()
        {
            Fdrs.Set("TST123", FdrState.Preactive);
            Fdrs.Reacts = false;
            var driver = Driver(Activate("TST123"));

            driver.Tick(S(0));
            driver.Tick(S(1.75));
            Assert.Equal(new[] { "TST123 Estimate" }, Fdrs.Steps);

            driver.Tick(S(2));
            Assert.Equal(new[] { "TST123 Estimate", "TST123 Estimate" }, Fdrs.Steps);
        }

        [Fact]
        public void A_state_that_falls_back_after_the_last_step_is_brought_forward_again()
        {
            Fdrs.Set("TST123", FdrState.Preactive);
            var driver = Driver(Track("TST123"));
            driver.Tick(S(0));
            driver.Tick(S(0.25));
            driver.Tick(S(0.5));
            driver.Tick(S(0.75));
            Assert.Equal(Status(FdrState.Controlled, true), Fdrs.Read("TST123"));

            // vatSys processes its own late estimate.
            Fdrs.Set("TST123", FdrState.Preactive);
            driver.Tick(S(1));
            driver.Tick(S(2.25));
            Assert.Equal(3, Fdrs.Steps.Count);

            driver.Tick(S(2.5));
            driver.Tick(S(2.75));
            driver.Tick(S(3));
            driver.Tick(S(3.25));
            Assert.Equal(
                new[] { "TST123 Estimate", "TST123 HandOffFirst", "TST123 Accept", "TST123 Estimate", "TST123 HandOffFirst", "TST123 Accept" },
                Fdrs.Steps);

            Assert.Equal(new[] { "TST123" }, ReadsAt(driver, 5.25));
            Assert.Empty(ReadsAt(driver, 5.5));
        }

        [Fact]
        public void An_operation_waits_for_an_flight_data_record_that_appears_late()
        {
            var driver = Driver(Activate("TST123"));

            driver.Tick(S(0));
            driver.Tick(S(10));
            Assert.Empty(Fdrs.Steps);

            Fdrs.Set("TST123", FdrState.Preactive);
            driver.Tick(S(10.25));

            Assert.Equal(new[] { "TST123 Estimate" }, Fdrs.Steps);
        }

        [Fact]
        public void An_operation_without_a_flight_data_record_is_dropped_after_thirty_seconds()
        {
            var driver = Driver(Activate("TST123"));

            driver.Tick(S(0));
            Assert.Equal(new[] { "TST123" }, ReadsAt(driver, 29.75));
            Assert.Empty(ReadsAt(driver, 30));

            Fdrs.Set("TST123", FdrState.Preactive);
            driver.Tick(S(31));
            Assert.Empty(Fdrs.Steps);
        }

        [Fact]
        public void An_operation_that_never_takes_effect_times_out_and_the_next_one_for_the_aircraft_runs()
        {
            Fdrs.Set("TST123", FdrState.Controlled);
            Fdrs.Reacts = false;
            var driver = Driver(Track("TST123"), Activate("TST123"));

            driver.Tick(S(0));
            driver.Tick(S(29.75));

            Assert.Equal(new[] { "TST123" }, ReadsAt(driver, 30));
            Assert.Empty(ReadsAt(driver, 31));
        }

        [Fact]
        public void Accept_takes_an_aircraft_that_another_controller_holds_without_a_hand_off()
        {
            Fdrs.Set("TST123", FdrState.Controlled);
            var driver = Driver(Track("TST123"));

            driver.Tick(S(0));

            Assert.Equal(new[] { "TST123 Accept" }, Fdrs.Steps);
            Assert.Equal(Status(FdrState.Controlled, true), Fdrs.Read("TST123"));
        }

        [Fact]
        public void A_failed_read_is_tried_again_on_the_next_tick()
        {
            Fdrs.Set("TST123", FdrState.Preactive);
            Fdrs.FailingReads = 2;
            var driver = Driver(Activate("TST123"));

            driver.Tick(S(0));
            driver.Tick(S(0.25));
            Assert.Empty(Fdrs.Steps);

            driver.Tick(S(0.5));
            Assert.Equal(new[] { "TST123 Estimate" }, Fdrs.Steps);
        }

        [Theory]
        [InlineData("Coordinated")]
        [InlineData("Uncontrolled")]
        [InlineData("Controlled")]
        [InlineData("Handover")]
        public void Activate_does_nothing_when_the_flight_is_already_active(string state)
        {
            Fdrs.Set("TST123", Enum.Parse<FdrState>(state));
            var driver = Driver(Activate("TST123"));

            driver.Tick(S(0));

            Assert.Empty(Fdrs.Steps);
            Assert.Empty(ReadsAt(driver, 0.25));
        }

        [Fact]
        public void Accept_or_track_does_nothing_when_the_aircraft_is_already_controlled_by_me()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);
            var driver = Driver(Track("TST123"));

            driver.Tick(S(0));

            Assert.Empty(Fdrs.Steps);
            Assert.Empty(ReadsAt(driver, 0.25));
        }

        [Theory]
        [InlineData("Null")]
        [InlineData("Finished")]
        [InlineData("Suspended")]
        public void A_record_that_cannot_be_estimated_is_not_activated_again_and_the_operation_is_dropped(string state)
        {
            Fdrs.Set("TST123", Enum.Parse<FdrState>(state));
            var driver = Driver(Activate("TST123"));

            driver.Tick(S(0));

            Assert.Empty(Fdrs.Steps);
            Assert.Empty(ReadsAt(driver, 0.25));
        }

        [Fact]
        public void Operations_for_different_aircraft_do_not_block_each_other()
        {
            Fdrs.Set("TST222", FdrState.Preactive);
            var driver = Driver(Activate("TST111"), Activate("TST222"));

            Assert.Equal(new[] { "TST111", "TST222" }, ReadsAt(driver, 0));
            Assert.Equal(new[] { "TST222 Estimate" }, Fdrs.Steps);
        }

        [Fact]
        public void Operations_for_the_same_aircraft_run_in_recorded_order()
        {
            Fdrs.Set("TST123", FdrState.Preactive);
            Fdrs.Reacts = false;
            var driver = Driver(Activate("TST123"), Track("TST123"));

            driver.Tick(S(0));
            Assert.Equal(new[] { "TST123 Estimate" }, Fdrs.Steps);

            Fdrs.Set("TST123", FdrState.Coordinated);
            driver.Tick(S(1));
            driver.Tick(S(2.75));
            Assert.Equal(new[] { "TST123 Estimate" }, Fdrs.Steps);

            driver.Tick(S(3));
            Assert.Equal(new[] { "TST123 Estimate", "TST123 HandOffFirst" }, Fdrs.Steps);
        }

        [Fact]
        public void An_operation_whose_step_fails_is_skipped_and_the_others_go_on()
        {
            Fdrs.Set("TST111", FdrState.Preactive);
            Fdrs.Set("TST222", FdrState.Preactive);
            Fdrs.FailingSteps = "TST111";
            var driver = Driver(Activate("TST111"), Activate("TST222"));

            driver.Tick(S(0));

            Assert.Equal(new[] { "TST111 Estimate", "TST222 Estimate" }, Fdrs.Steps);
            Assert.Equal(new[] { "TST222" }, ReadsAt(driver, 0.25));
        }

        [Fact]
        public void Clear_drops_every_pending_operation()
        {
            Fdrs.Set("TST123", FdrState.Preactive);
            var driver = Driver(Activate("TST111"), Track("TST123"));

            driver.Clear();

            Assert.Empty(ReadsAt(driver, 0));
            Assert.Empty(Fdrs.Steps);
        }
    }
}
