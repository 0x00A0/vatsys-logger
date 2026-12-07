// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class InternalTargetTests
    {
        [Fact]
        public void A_target_that_is_found_is_handed_out()
        {
            var reports = new List<string>();
            var target = new InternalTarget<string>("Recording", () => "session", reports.Add);

            Assert.True(target.TryGet(out var value));
            Assert.Equal("session", value);
            Assert.Empty(reports);
        }

        [Fact]
        public void A_missing_target_turns_the_feature_off_and_is_reported_once()
        {
            var reports = new List<string>();
            var target = new InternalTarget<string>("Recording", () => null, reports.Add);

            Assert.False(target.TryGet(out var first));
            Assert.False(target.TryGet(out _));
            Assert.Null(first);
            var report = Assert.Single(reports);
            Assert.Contains("Recording", report);
        }

        [Fact]
        public void A_lookup_that_throws_turns_the_feature_off_without_throwing()
        {
            var reports = new List<string>();
            var target = new InternalTarget<string>(
                "Playback", () => throw new InvalidOperationException("boom"), reports.Add);

            Assert.False(target.TryGet(out _));
            Assert.False(target.TryGet(out _));
            Assert.Single(reports);
        }

        [Fact]
        public void A_target_is_looked_up_only_once()
        {
            var lookups = 0;
            var target = new InternalTarget<string>(
                "Recording", () => { lookups++; return "session"; }, _ => { });

            target.TryGet(out _);
            target.TryGet(out _);

            Assert.Equal(1, lookups);
        }

        [Fact]
        public void A_report_that_throws_does_not_escape()
        {
            var target = new InternalTarget<string>(
                "Recording", () => null, _ => throw new InvalidOperationException("boom"));

            Assert.False(target.TryGet(out _));
        }
    }
}
