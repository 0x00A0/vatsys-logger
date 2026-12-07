// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class RepeatedOperationDriverBatchTests : RepeatedOperationDriverTestBase
    {
        // Operations that come due together.
        [Fact]
        public void An_accept_then_a_hand_off_in_one_batch_are_driven_in_order()
        {
            Fdrs.Set("TST123", FdrState.Uncontrolled);

            var driver = Batch(Track("TST123"), HandOff("TST123"));
            driver.Tick(S(0.25));
            driver.Tick(S(2.25));

            Assert.Equal(new[] { "TST123 Accept", "TST123 HandOff ZZZZ_CTR" }, Fdrs.Steps);
        }

        [Fact]
        public void An_accept_and_a_later_drop_in_one_batch_are_neither_driven()
        {
            Fdrs.Set("TST123", FdrState.Uncontrolled);

            var driver = Batch(Track("TST123"), Drop("TST123"));

            Assert.Empty(Fdrs.Steps);
            Assert.Empty(ReadsAt(driver, 0.25));
            Assert.Equal(Status(FdrState.Uncontrolled, false), Fdrs.Read("TST123"));
        }

        [Fact]
        public void A_hand_off_then_an_accept_in_one_batch_keep_the_aircraft_mine_without_handing_off()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);

            var driver = Batch(HandOff("TST123"), Track("TST123"));

            Assert.Empty(Fdrs.Steps);
            Assert.Empty(ReadsAt(driver, 0.25));
        }

        [Fact]
        public void Drop_track_drop_in_one_batch_releases_once()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);

            var driver = Batch(Drop("TST123"), Track("TST123"), Drop("TST123"));
            driver.Tick(S(0.25));
            driver.Tick(S(2.25));

            Assert.Equal(new[] { "TST123 Release" }, Fdrs.Steps);
            Assert.Empty(ReadsAt(driver, 2.5));
        }

        [Fact]
        public void Accept_drop_accept_in_one_batch_drives_the_last_accept()
        {
            Fdrs.Set("TST123", FdrState.Uncontrolled);

            var driver = Batch(Track("TST123"), Drop("TST123"), Track("TST123"));
            driver.Tick(S(0.25));

            Assert.Equal(new[] { "TST123 Accept" }, Fdrs.Steps);
            Assert.Equal(new[] { "TST123" }, ReadsAt(driver, 2.25));
            Assert.Empty(ReadsAt(driver, 2.5));
        }

        [Fact]
        public void An_accept_and_a_drop_in_separate_batches_drive_the_accept()
        {
            Fdrs.Set("TST123", FdrState.Uncontrolled);
            var driver = Driver(Track("TST123"), Drop("TST123"));

            driver.Tick(S(0));

            Assert.Equal(new[] { "TST123 Accept" }, Fdrs.Steps);
        }

        [Fact]
        public void A_drop_in_the_batch_keeps_the_activate_and_other_aircraft()
        {
            Fdrs.Set("TST111", FdrState.Uncontrolled);
            Fdrs.Set("TST123", FdrState.Preactive);

            var driver = Batch(Track("TST111"), Activate("TST123"), Track("TST123"), Drop("TST123"));
            driver.Tick(S(0.25));
            driver.Tick(S(2.25));

            Assert.Equal(new[] { "TST111 Accept", "TST123 Estimate" }, Fdrs.Steps);
            Assert.Empty(ReadsAt(driver, 2.5));
        }

        [Fact]
        public void Of_several_cleared_levels_in_one_batch_only_the_last_is_set()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);
            Fdrs.Set("TST456", FdrState.Controlled, trackedByMe: true);

            Batch(Cfl("TST123", "7000"), Cfl("TST456", "5000"), Cfl("TST123", "8000"), Cfl("TST123", "9000"));

            Assert.Equal(new[] { "TST456 SetClearedLevel -1 5000", "TST123 SetClearedLevel -1 9000" }, Fdrs.Steps);
        }

        [Fact]
        public void Cleared_levels_in_separate_batches_are_each_set_in_order()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);
            var driver = Driver(Cfl("TST123", "7000"), Cfl("TST123", "8000"));

            driver.Tick(S(0));
            driver.Tick(S(0.25));
            driver.Tick(S(2.25));

            Assert.Equal(new[] { "TST123 SetClearedLevel -1 7000", "TST123 SetClearedLevel -1 8000" }, Fdrs.Steps);
        }

        [Fact]
        public void A_cleared_level_followed_by_a_drop_in_one_batch_is_not_set()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);

            Batch(Cfl("TST123", "7000"), Drop("TST123"));

            Assert.Equal(new[] { "TST123 Release" }, Fdrs.Steps);
        }

        [Fact]
        public void A_cleared_level_followed_by_a_drop_that_a_track_supersedes_is_set()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);

            var driver = Batch(Cfl("TST123", "7000"), Drop("TST123"), Track("TST123"));
            driver.Tick(S(0.25));
            driver.Tick(S(2.25));

            Assert.Equal(new[] { "TST123 SetClearedLevel -1 7000" }, Fdrs.Steps);
            Assert.Equal(new FdrStatus(FdrState.Controlled, true, -1, 7000, -1), Fdrs.Read("TST123"));
        }

        [Fact]
        public void A_cleared_level_after_a_drop_in_one_batch_is_set_after_the_release()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);

            var driver = Batch(Drop("TST123"), Cfl("TST123", "7000"));
            driver.Tick(S(0.25));
            driver.Tick(S(2.25));

            Assert.Equal(new[] { "TST123 Release", "TST123 SetClearedLevel -1 7000" }, Fdrs.Steps);
        }
    }
}
