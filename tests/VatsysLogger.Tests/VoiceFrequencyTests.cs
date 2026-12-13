// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System.Linq;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class VoiceFrequencyTests
    {
        private const uint Approach = 118700000;
        private const uint Centre = 125900000;
        private const uint Atis = 127850000;

        [Fact]
        public void A_frequency_heard_through_several_transceivers_is_kept_once_with_its_best_signal()
        {
            var kept = VoiceFrequency.Kept(
                new[] { new VoiceFrequency(Approach, 0.4f), new VoiceFrequency(Approach, 0.9f), new VoiceFrequency(Approach, 0.6f) },
                atisMonitorHertz: null);

            var only = Assert.Single(kept);
            Assert.Equal(Approach, only.Hertz);
            Assert.Equal(0.9f, only.DistanceRatio);
        }

        [Fact]
        public void Frequencies_are_kept_in_the_order_they_were_first_seen()
        {
            var kept = VoiceFrequency.Kept(
                new[] { new VoiceFrequency(Centre, 1f), new VoiceFrequency(Approach, 0.5f), new VoiceFrequency(Centre, 0.2f) },
                atisMonitorHertz: null);

            Assert.Equal(new[] { Centre, Approach }, kept.Select(f => f.Hertz));
        }

        [Fact]
        public void A_frame_heard_only_on_the_ATIS_monitor_keeps_nothing()
        {
            var kept = VoiceFrequency.Kept(
                new[] { new VoiceFrequency(Atis, 1f), new VoiceFrequency(Atis, 0.7f) }, atisMonitorHertz: Atis);

            Assert.Empty(kept);
        }

        [Fact]
        public void A_frame_heard_on_the_ATIS_monitor_and_a_radio_frequency_keeps_the_radio_frequency()
        {
            var kept = VoiceFrequency.Kept(
                new[] { new VoiceFrequency(Atis, 1f), new VoiceFrequency(Approach, 0.7f) }, atisMonitorHertz: Atis);

            Assert.Equal(new[] { Approach }, kept.Select(f => f.Hertz));
        }

        [Fact]
        public void No_frequencies_keep_nothing()
        {
            Assert.Empty(VoiceFrequency.Kept(new VoiceFrequency[0], atisMonitorHertz: Atis));
        }
    }
}
