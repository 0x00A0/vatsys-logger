// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Linq;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class AudioFormatTests
    {
        private const string FirstLine = "vatSys Logger audio 1\r\n";

        // Made-up bytes; "AQID" is 1, 2, 3 in Base64 and "/v8=" is 254, 255.
        private static readonly byte[] SomeBytes = { 1, 2, 3 };

        private static DateTime Utc(int year, int month, int day, int hour, int minute, int second, int millisecond)
        {
            return new DateTime(year, month, day, hour, minute, second, millisecond, DateTimeKind.Utc);
        }

        private static DateTime Noon(int millisecond)
        {
            return Utc(2026, 12, 6, 12, 0, 0, 0).AddMilliseconds(millisecond);
        }

        private static VoiceFrame Frame(
            DateTime time, string callsign = "TST123", uint sequence = 1, bool last = false,
            PacketDirection direction = PacketDirection.Received, uint hertz = 118700000, float ratio = 1f)
        {
            return new VoiceFrame(time, direction, callsign, sequence, last, new[] { new VoiceFrequency(hertz, ratio) }, SomeBytes);
        }

        /// <summary>The text one writer makes of these frames, without the file's first line.</summary>
        private static string Written(params VoiceFrame[] frames)
        {
            var writer = new AudioFormat.Writer();
            return string.Concat(frames.Select(writer.Write));
        }

        [Fact]
        public void An_audio_file_starts_with_a_line_that_names_it_and_its_version()
        {
            Assert.Equal("vatSys Logger audio 1\r\n", AudioFormat.FirstLine);
        }

        [Fact]
        public void A_transmission_is_one_line_for_what_its_frames_share_and_a_short_line_per_frame()
        {
            var text = Written(
                Frame(Utc(2026, 12, 6, 12, 34, 56, 789), sequence: 42, ratio: 0.5f),
                Frame(Utc(2026, 12, 6, 12, 34, 56, 809), sequence: 43, ratio: 0.5f),
                Frame(Utc(2026, 12, 6, 12, 34, 56, 830), sequence: 44, ratio: 0.5f, last: true));

            Assert.Equal(
                "[2026-12-06 12:34:56.789 RX] TST123 42 118700000:0.5\r\n"
                + "0 AQID\r\n"
                + "20 AQID\r\n"
                + "41 AQID 1\r\n",
                text);
        }

        [Fact]
        public void A_transmitted_frame_on_two_frequencies_is_written_with_both()
        {
            var frame = new VoiceFrame(
                Utc(2026, 12, 6, 12, 34, 56, 789), PacketDirection.Sent, "ZZZZ_APP", 7, true,
                new[] { new VoiceFrequency(118700000, 1f), new VoiceFrequency(8867000, 0.35f) }, new byte[] { 254, 255 });

            Assert.Equal(
                "[2026-12-06 12:34:56.789 TX] ZZZZ_APP 7 118700000:1,8867000:0.35\r\n0 /v8= 1\r\n",
                Written(frame));
        }

        [Fact]
        public void Voice_frames_read_back_as_they_were_written()
        {
            var first = new VoiceFrame(
                Utc(2026, 12, 6, 12, 34, 56, 789), PacketDirection.Sent, "ZZZZ_APP", 4000000000, false,
                new[] { new VoiceFrequency(118700000, 1f), new VoiceFrequency(8867000, 0.35f) }, SomeBytes);
            var second = new VoiceFrame(
                Utc(2026, 12, 6, 12, 34, 56, 809), PacketDirection.Sent, "ZZZZ_APP", 4000000001, true,
                new[] { new VoiceFrequency(118700000, 1f), new VoiceFrequency(8867000, 0.35f) }, new byte[] { 254, 255 });

            Assert.True(AudioFormat.TryRead(FirstLine + Written(first, second), out var frames));

            Assert.Equal(2, frames.Count);
            Assert.Equal(new[] { first.Time, second.Time }, frames.Select(f => f.Time));
            Assert.All(frames, f => Assert.Equal(DateTimeKind.Utc, f.Time.Kind));
            Assert.All(frames, f => Assert.Equal(PacketDirection.Sent, f.Direction));
            Assert.All(frames, f => Assert.Equal("ZZZZ_APP", f.Callsign));
            Assert.Equal(new uint[] { 4000000000, 4000000001 }, frames.Select(f => f.SequenceCounter));
            Assert.Equal(new[] { false, true }, frames.Select(f => f.IsLast));
            Assert.All(frames, f => Assert.Equal(new uint[] { 118700000, 8867000 }, f.Frequencies.Select(q => q.Hertz)));
            Assert.All(frames, f => Assert.Equal(new[] { 1f, 0.35f }, f.Frequencies.Select(q => q.DistanceRatio)));
            Assert.Equal(new byte[] { 1, 2, 3 }, frames[0].Opus);
            Assert.Equal(new byte[] { 254, 255 }, frames[1].Opus);
        }

        [Fact]
        public void The_distance_ratio_of_a_transmission_is_the_one_of_its_first_frame()
        {
            var text = FirstLine + Written(Frame(Noon(0), sequence: 1, ratio: 0.5f), Frame(Noon(20), sequence: 2, ratio: 0.75f));

            Assert.True(AudioFormat.TryRead(text, out var frames));

            Assert.Equal(new[] { 0.5f, 0.5f }, frames.Select(f => f.Frequencies[0].DistanceRatio));
        }

        [Fact]
        public void Two_speakers_at_once_each_keep_their_own_frames()
        {
            var text = FirstLine + Written(
                Frame(Noon(0), "TST123", 10),
                Frame(Noon(5), "TST456", 70),
                Frame(Noon(20), "TST123", 11),
                Frame(Noon(25), "TST456", 71));

            Assert.True(AudioFormat.TryRead(text, out var frames));

            Assert.Equal(new[] { "TST123", "TST456", "TST123", "TST456" }, frames.Select(f => f.Callsign));
            Assert.Equal(new uint[] { 10, 70, 11, 71 }, frames.Select(f => f.SequenceCounter));
            Assert.Equal(new[] { Noon(0), Noon(5), Noon(20), Noon(25) }, frames.Select(f => f.Time));
        }

        [Fact]
        public void A_frame_that_does_not_carry_on_starts_a_new_transmission()
        {
            var frames = new[]
            {
                Frame(Noon(0), sequence: 1),
                Frame(Noon(40), sequence: 3),
                Frame(Noon(60), sequence: 4, direction: PacketDirection.Sent),
                Frame(Noon(80), sequence: 5, direction: PacketDirection.Sent, hertz: 8867000),
                Frame(Noon(100), sequence: 6, direction: PacketDirection.Sent, hertz: 8867000, last: true),
                Frame(Noon(120), sequence: 7, direction: PacketDirection.Sent, hertz: 8867000),
            };
            var text = Written(frames);

            // The fifth frame carries on from the fourth; every other one starts a transmission.
            Assert.Equal(5, text.Split('\n').Count(line => line.StartsWith("[")));
            Assert.True(AudioFormat.TryRead(FirstLine + text, out var read));
            Assert.Equal(frames.Select(f => f.SequenceCounter), read.Select(f => f.SequenceCounter));
            Assert.Equal(frames.Select(f => f.Time), read.Select(f => f.Time));
            Assert.Equal(frames.Select(f => f.Frequencies[0].Hertz), read.Select(f => f.Frequencies[0].Hertz));
        }

        [Fact]
        public void A_callsign_with_a_space_or_no_callsign_still_makes_readable_lines()
        {
            var text = FirstLine + Written(Frame(Noon(0), "TST 123"), Frame(Noon(20), string.Empty));

            Assert.True(AudioFormat.TryRead(text, out var frames));

            Assert.Equal(new[] { "TST_123", "_" }, frames.Select(f => f.Callsign));
        }

        [Fact]
        public void Frames_around_midnight_keep_their_dates()
        {
            var text = FirstLine + Written(
                Frame(Utc(2026, 12, 6, 23, 59, 59, 990)),
                Frame(Utc(2026, 12, 7, 0, 0, 0, 10), sequence: 2));

            Assert.True(AudioFormat.TryRead(text, out var frames));

            Assert.Equal(Utc(2026, 12, 7, 0, 0, 0, 10), frames[1].Time);
        }

        [Fact]
        public void Frames_out_of_time_order_are_read_in_file_order_with_their_times()
        {
            var text = FirstLine + Written(Frame(Noon(1000), sequence: 1), Frame(Noon(0), sequence: 2));

            Assert.True(AudioFormat.TryRead(text, out var frames));

            Assert.Equal(new uint[] { 1, 2 }, frames.Select(f => f.SequenceCounter));
            Assert.Equal(new[] { Noon(1000), Noon(0) }, frames.Select(f => f.Time));
        }

        [Theory]
        [InlineData("20 AQ")]
        [InlineData("20 AQID")]
        [InlineData("[2026-12-06 12:00:01.000 RX] TST456 1 118700000:1")]
        public void A_last_line_cut_short_is_left_out(string cut)
        {
            Assert.True(AudioFormat.TryRead(FirstLine + Written(Frame(Noon(0))) + cut, out var frames));

            Assert.Single(frames);
        }

        [Theory]
        [InlineData("20 not base64!")]
        [InlineData("20")]
        [InlineData("soon AQID")]
        [InlineData("-20 AQID")]
        [InlineData("20 AQID maybe")]
        [InlineData("20 AQID 1 1")]
        [InlineData("#TMZZZZ_CTR:ZZZZ_APP:not a voice frame")]
        [InlineData("")]
        public void A_malformed_frame_line_is_skipped_and_the_frames_around_it_are_read(string line)
        {
            var text = FirstLine + Written(Frame(Noon(0), sequence: 1)) + line + "\r\n" + "40 /v8=\r\n";

            Assert.True(AudioFormat.TryRead(text, out var frames));

            Assert.Equal(new uint[] { 1, 3 }, frames.Select(f => f.SequenceCounter));
            Assert.Equal(new byte[] { 254, 255 }, frames[1].Opus);
        }

        [Theory]
        [InlineData("[2026-12-06 12:00:00.020 RX] TST456 two 118700000:1")]
        [InlineData("[2026-12-06 12:00:00.020 RX] TST456 2")]
        [InlineData("[2026-12-06 12:00:00.020 RX] TST456 2 118700000")]
        [InlineData("[2026-12-06 12:00:00.020 RX] TST456 2 118.7:1")]
        [InlineData("[2026-12-06 12:00:00.020 RX] TST456 2 118700000:near")]
        [InlineData("[2026-12-06 12:00:00.020 RX] TST456 2 118700000:NaN")]
        [InlineData("[2026-12-06 12:00:00.020 XX] TST456 2 118700000:1")]
        [InlineData("[2026-13-06 12:00:00.020 RX] TST456 2 118700000:1")]
        [InlineData("[2026-12-06 12:00:00.020 RX] TST456 2 0 118700000:1 AQID")]
        public void A_malformed_transmission_line_takes_its_frames_with_it(string line)
        {
            var text = FirstLine
                + Written(Frame(Noon(0), sequence: 1))
                + line + "\r\n" + "0 AQID\r\n"
                + Written(Frame(Noon(40), sequence: 3));

            Assert.True(AudioFormat.TryRead(text, out var frames));

            Assert.Equal(new uint[] { 1, 3 }, frames.Select(f => f.SequenceCounter));
        }

        [Fact]
        public void A_frame_line_before_any_transmission_is_skipped()
        {
            Assert.True(AudioFormat.TryRead(FirstLine + "0 AQID\r\n" + Written(Frame(Noon(0))), out var frames));

            Assert.Single(frames);
        }

        [Theory]
        [InlineData("")]
        [InlineData("vatSys Logger audio 2\r\n")]
        [InlineData("vatSys Logger audio\r\n")]
        [InlineData("[2026-12-06 12:34:56.789 TX]\r\n#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n")]
        [InlineData("vatSys Logger audio 1")]
        public void Text_that_does_not_start_with_the_known_first_line_is_not_audio(string start)
        {
            Assert.False(AudioFormat.TryRead(start + Written(Frame(Noon(0))), out var frames));

            Assert.Empty(frames);
        }

        [Fact]
        public void An_audio_file_with_no_frames_reads_as_audio_with_no_frames()
        {
            Assert.True(AudioFormat.TryRead(FirstLine, out var frames));

            Assert.Empty(frames);
        }

        [Fact]
        public void A_file_whose_line_endings_were_rewritten_still_reads()
        {
            var text = (FirstLine + Written(Frame(Noon(0)), Frame(Noon(20), sequence: 2))).Replace("\r\n", "\n");

            Assert.True(AudioFormat.TryRead(text, out var frames));

            Assert.Equal(2, frames.Count);
        }

        [Theory]
        [InlineData("20261206_2125_ZZZZ_APP.txt", "20261206_2125_ZZZZ_APP.audio")]
        [InlineData("20261206_2125_ZZZZ_APP_2.txt", "20261206_2125_ZZZZ_APP_2.audio")]
        [InlineData("20261206_2125_ZZ.ZZ_APP.txt", "20261206_2125_ZZ.ZZ_APP.audio")]
        public void The_audio_file_has_the_recording_s_name_with_its_own_extension(string recording, string audio)
        {
            Assert.Equal(audio, AudioFormat.FileName(recording));
        }
    }
}
