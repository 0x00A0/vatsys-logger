// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class RepeatedOperationDriverRouteTests : RepeatedOperationDriverTestBase
    {
        [Fact]
        public void An_amendment_sets_the_route_of_an_aircraft_of_mine_and_is_done_once_the_route_has_held()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);
            Fdrs.SetRequested("TST123", 9800);
            var driver = Driver(Amend("TST123", "3000N12000E ABCDE"));

            driver.Tick(S(0));
            Assert.Equal(new[] { "TST123 SetRoute 3000N12000E ABCDE" }, Fdrs.Steps);

            driver.Tick(S(0.25));
            Assert.Equal(new[] { "TST123" }, ReadsAt(driver, 2.25));
            Assert.Empty(ReadsAt(driver, 2.5));
            Assert.Equal(new[] { "TST123 SetRoute 3000N12000E ABCDE" }, Fdrs.Steps);
        }

        [Theory]
        [InlineData("Controlled")]
        [InlineData("Uncontrolled")]
        [InlineData("Preactive")]
        public void An_amendment_does_nothing_to_an_aircraft_that_is_not_mine(string state)
        {
            Fdrs.Set("TST123", System.Enum.Parse<FdrState>(state));
            var driver = Driver(Amend("TST123", "3000N12000E ABCDE"));

            driver.Tick(S(0));

            Assert.Empty(Fdrs.Steps);
            Assert.Empty(ReadsAt(driver, 0.25));
        }

        [Fact]
        public void An_amendment_does_nothing_when_the_record_has_the_route_apart_from_spacing()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);
            Fdrs.SetRequested("TST123", 9800);
            Fdrs.SetRoute("TST123", "3000N12000E ABCDE");
            Fdrs.Steps.Clear();
            var driver = Driver(Amend("TST123", " 3000N12000E  ABCDE "));

            driver.Tick(S(0));

            Assert.Empty(Fdrs.Steps);
            Assert.Empty(ReadsAt(driver, 0.25));
        }

        [Fact]
        public void Of_two_amendments_due_together_only_the_last_route_is_set()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);
            Fdrs.SetRequested("TST123", 9800);

            Batch(Amend("TST123", "ABCDE FGHIJ"), Amend("TST123", "3000N12000E FGHIJ"));

            Assert.Equal(new[] { "TST123 SetRoute 3000N12000E FGHIJ" }, Fdrs.Steps);
        }

        [Fact]
        public void An_amendment_sets_the_requested_level_of_an_aircraft_of_mine_after_the_route()
        {
            Fdrs.Set("TST123", FdrState.Controlled, trackedByMe: true);
            Fdrs.SetRequested("TST123", 9200);
            var driver = Driver(Amend("TST123", "ABCDE FGHIJ"));

            driver.Tick(S(0));
            driver.Tick(S(0.25));

            Assert.Equal(new[] { "TST123 SetRoute ABCDE FGHIJ", "TST123 SetRequestedLevel 9800" }, Fdrs.Steps);
        }
    }
}
