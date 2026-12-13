// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using System.Linq;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class AudioScheduleTests
    {
        private const uint Tower = 118700000;
        private const uint Approach = 119100000;

        // The recording's first packet.
        private static readonly DateTime Start = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

        private static TimeSpan Ms(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

        private static VoiceFrame Frame(
            int atMs, uint sequence, string callsign = "TST123", uint hertz = Tower,
            PacketDirection direction = PacketDirection.Received)
        {
            return new VoiceFrame(
                Start + Ms(atMs), direction, callsign, sequence, false,
                new[] { new VoiceFrequency(hertz, 1f) }, new byte[] { (byte)sequence });
        }

        /// <summary>A transmission: one frame every 20 ms, counted from <paramref name="firstSequence"/>.</summary>
        private static IEnumerable<VoiceFrame> Transmission(
            int fromMs, int frames, uint firstSequence = 1, string callsign = "TST123", uint hertz = Tower)
        {
            return Enumerable.Range(0, frames)
                .Select(i => Frame(fromMs + i * 20, firstSequence + (uint)i, callsign, hertz));
        }

        private static uint[] Sequences(AudioStep step) => step.Due.Select(f => f.SequenceCounter).ToArray();

        private static AudioStep Play(AudioSchedule schedule, int atMs) => schedule.Take(Ms(atMs), 1, false, true);

        [Fact]
        public void A_frame_is_due_when_the_position_reaches_its_time_since_the_first_packet()
        {
            var schedule = new AudioSchedule(Transmission(1000, 3), Start);

            Assert.Empty(Play(schedule, 0).Due);
            Assert.Empty(Play(schedule, 999).Due);
            Assert.Equal(new uint[] { 1 }, Sequences(Play(schedule, 1000)));
            Assert.Equal(new uint[] { 2, 3 }, Sequences(Play(schedule, 1040)));
            Assert.Empty(Play(schedule, 1100).Due);
        }

        [Fact]
        public void A_frame_at_the_first_packet_is_handed_over_on_the_first_step()
        {
            var schedule = new AudioSchedule(Transmission(0, 2), Start);

            Assert.Equal(new uint[] { 1 }, Sequences(Play(schedule, 0)));
        }

        [Fact]
        public void Nothing_is_handed_over_while_paused_above_1x_or_with_play_audio_off()
        {
            var schedule = new AudioSchedule(Transmission(0, 200), Start);
            Play(schedule, 100);

            Assert.Empty(schedule.Take(Ms(200), 1, true, true).Due);
            Assert.Empty(schedule.Take(Ms(300), 2, false, true).Due);
            Assert.Empty(schedule.Take(Ms(400), 1, false, false).Due);
        }

        [Fact]
        public void Resume_inside_a_transmission_carries_on_from_the_position()
        {
            var schedule = new AudioSchedule(Transmission(0, 10), Start);
            Assert.Equal(new uint[] { 1, 2, 3 }, Sequences(Play(schedule, 40)));

            // The clock stands still while paused.
            Assert.Empty(schedule.Take(Ms(40), 1, true, true).Due);
            Assert.Empty(schedule.Take(Ms(40), 1, true, true).Due);

            Assert.Empty(Play(schedule, 40).Due);
            Assert.Equal(new uint[] { 4 }, Sequences(Play(schedule, 60)));
        }

        [Fact]
        public void Going_silent_says_to_drop_what_is_buffered_once()
        {
            var schedule = new AudioSchedule(Transmission(0, 10), Start);

            Assert.False(Play(schedule, 40).DropBuffered);
            Assert.True(schedule.Take(Ms(40), 1, true, true).DropBuffered);
            Assert.False(schedule.Take(Ms(40), 1, true, true).DropBuffered);
            Assert.False(Play(schedule, 60).DropBuffered);
        }

        [Fact]
        public void Speed_changed_during_a_transmission_skips_what_passed_at_speed()
        {
            var schedule = new AudioSchedule(Transmission(0, 50), Start);
            Assert.Equal(new uint[] { 1, 2 }, Sequences(Play(schedule, 20)));

            Assert.Empty(schedule.Take(Ms(200), 2, false, true).Due);
            Assert.Empty(schedule.Take(Ms(400), 2, false, true).Due);

            // Back at 1x: the frames passed at 2x are never handed over late.
            Assert.Empty(Play(schedule, 410).Due);
            Assert.Equal(new uint[] { 22 }, Sequences(Play(schedule, 420)));
        }

        [Fact]
        public void Speed_changed_between_two_steps_still_skips_what_passed()
        {
            var schedule = new AudioSchedule(Transmission(0, 50), Start);
            Play(schedule, 20);

            schedule.Take(Ms(30), 2, false, true);

            // No step was taken while the position ran on at 2x.
            Assert.Equal(new uint[] { 22 }, Sequences(Play(schedule, 420)));
        }

        [Fact]
        public void Play_audio_turned_on_mid_way_starts_at_the_position()
        {
            var schedule = new AudioSchedule(Transmission(0, 50), Start);

            Assert.Empty(schedule.Take(Ms(0), 1, false, false).Due);
            Assert.Empty(schedule.Take(Ms(500), 1, false, false).Due);

            Assert.Equal(new uint[] { 26 }, Sequences(Play(schedule, 500)));
            Assert.Equal(new uint[] { 27 }, Sequences(Play(schedule, 520)));
        }

        [Fact]
        public void A_jump_over_a_transmission_drops_it_and_says_to_drop_what_is_buffered()
        {
            var frames = Transmission(0, 10).Concat(Transmission(5000, 10, 100)).Concat(Transmission(9000, 3, 200));
            var schedule = new AudioSchedule(frames, Start);
            Play(schedule, 40);

            schedule.JumpTo(Ms(8990));
            var step = Play(schedule, 9000);

            Assert.True(step.DropBuffered);
            Assert.Equal(new uint[] { 200 }, Sequences(step));
            Assert.False(Play(schedule, 9020).DropBuffered);
        }

        [Fact]
        public void A_jump_into_a_transmission_carries_on_from_there()
        {
            var schedule = new AudioSchedule(Transmission(0, 100), Start);
            Play(schedule, 0);

            schedule.JumpTo(Ms(1000));

            Assert.Equal(new uint[] { 51 }, Sequences(Play(schedule, 1000)));
        }

        [Fact]
        public void A_jump_before_playback_starts_sets_where_audio_starts()
        {
            var schedule = new AudioSchedule(Transmission(0, 100), Start);

            schedule.JumpTo(Ms(1000));

            Assert.Equal(new uint[] { 51, 52 }, Sequences(Play(schedule, 1020)));
        }

        [Fact]
        public void Two_speakers_on_one_frequency_at_once_are_both_handed_over_in_time_order()
        {
            var first = Transmission(0, 3, 1, "TST123");
            var second = Transmission(10, 3, 500, "TST456");
            var schedule = new AudioSchedule(first.Concat(second), Start);

            var step = Play(schedule, 100);

            Assert.Equal(new uint[] { 1, 500, 2, 501, 3, 502 }, Sequences(step));
            Assert.Equal(
                new[] { "TST123", "TST456", "TST123", "TST456", "TST123", "TST456" },
                step.Due.Select(f => f.Callsign).ToArray());
        }

        [Fact]
        public void Two_frequencies_at_once_are_both_handed_over()
        {
            var tower = Transmission(0, 2, 1, "TST123", Tower);
            var approach = Transmission(0, 2, 700, "TST456", Approach);
            var schedule = new AudioSchedule(tower.Concat(approach), Start);

            var step = Play(schedule, 20);

            Assert.Equal(new uint[] { 1, 700, 2, 701 }, Sequences(step));
            Assert.Equal(new[] { Tower, Approach, Tower, Approach }, step.Due.Select(f => f.Frequencies[0].Hertz).ToArray());
        }

        [Fact]
        public void Frames_out_of_time_order_in_the_file_are_handed_over_in_time_order()
        {
            var schedule = new AudioSchedule(new[] { Frame(40, 3), Frame(0, 1), Frame(20, 2) }, Start);

            Assert.Equal(new uint[] { 1, 2, 3 }, Sequences(Play(schedule, 100)));
        }

        [Fact]
        public void Frames_at_the_same_time_keep_their_order_in_the_file()
        {
            var schedule = new AudioSchedule(new[] { Frame(0, 9, "TST456"), Frame(0, 1, "TST123") }, Start);

            Assert.Equal(new[] { "TST456", "TST123" }, Play(schedule, 0).Due.Select(f => f.Callsign).ToArray());
        }

        [Fact]
        public void A_frame_from_before_the_first_packet_is_never_handed_over()
        {
            var schedule = new AudioSchedule(new[] { Frame(-500, 1), Frame(0, 2) }, Start);

            Assert.Equal(new uint[] { 2 }, Sequences(Play(schedule, 0)));
        }

        [Fact]
        public void After_the_last_frame_nothing_more_is_handed_over()
        {
            var schedule = new AudioSchedule(Transmission(0, 2), Start);
            Play(schedule, 100);

            var step = Play(schedule, 600000);

            Assert.Empty(step.Due);
            Assert.False(step.DropBuffered);
        }

        [Fact]
        public void No_frames_gives_an_empty_schedule()
        {
            var schedule = new AudioSchedule(new VoiceFrame[0], Start);

            Assert.False(schedule.HasFrames);
            Assert.Empty(schedule.ReceivedFrequencies);
            Assert.Empty(Play(schedule, 1000).Due);
        }

        [Fact]
        public void The_frequencies_of_received_frames_are_listed_once_each()
        {
            var frames = new[]
            {
                Frame(0, 1, hertz: Approach),
                Frame(20, 2, hertz: Tower),
                Frame(40, 3, hertz: Approach),
                new VoiceFrame(
                    Start + Ms(60), PacketDirection.Received, "TST456", 1, false,
                    new[] { new VoiceFrequency(Tower, 1f), new VoiceFrequency(121500000, 0.5f) }, new byte[] { 1 }),
                // What the controller transmitted needs no receiver.
                Frame(80, 1, "ZZZZ_APP", 122800000, PacketDirection.Sent),
            };

            var schedule = new AudioSchedule(frames, Start);

            Assert.True(schedule.HasFrames);
            Assert.Equal(new uint[] { Approach, Tower, 121500000 }, schedule.ReceivedFrequencies);
        }

        [Fact]
        public void Transmitted_frames_are_handed_over_like_received_ones()
        {
            var schedule = new AudioSchedule(
                new[] { Frame(0, 1, "ZZZZ_APP", Tower, PacketDirection.Sent), Frame(20, 2, "ZZZZ_APP", Tower, PacketDirection.Sent) },
                Start);

            Assert.Equal(new uint[] { 1, 2 }, Sequences(Play(schedule, 20)));
        }
    }
}
