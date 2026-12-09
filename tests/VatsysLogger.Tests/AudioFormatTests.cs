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

        private static VoiceFrame Frame(DateTime time, string callsign = "TST123", uint sequence = 1)
        {
            return new VoiceFrame(
                time, PacketDirection.Received, callsign, sequence, false,
                new[] { new VoiceFrequency(118700000, 1f) }, SomeBytes);
        }

        [Fact]
        public void An_audio_file_starts_with_a_line_that_names_it_and_its_version()
        {
            Assert.Equal("vatSys Logger audio 1\r\n", AudioFormat.FirstLine);
        }

        [Fact]
        public void A_voice_frame_is_one_line()
        {
            var frame = new VoiceFrame(
                Utc(2026, 12, 6, 12, 34, 56, 789), PacketDirection.Received, "TST123", 42, false,
                new[] { new VoiceFrequency(118700000, 1f) }, SomeBytes);

            Assert.Equal("[2026-12-06 12:34:56.789 RX] TST123 42 0 118700000:1 AQID\r\n", AudioFormat.Write(frame));
        }

        [Fact]
        public void A_transmitted_last_frame_on_two_frequencies_is_written_with_both()
        {
            var frame = new VoiceFrame(
                Utc(2026, 12, 6, 12, 34, 56, 789), PacketDirection.Sent, "ZZZZ_APP", 7, true,
                new[] { new VoiceFrequency(118700000, 1f), new VoiceFrequency(8867000, 0.35f) }, new byte[] { 254, 255 });

            Assert.Equal(
                "[2026-12-06 12:34:56.789 TX] ZZZZ_APP 7 1 118700000:1,8867000:0.35 /v8=\r\n",
                AudioFormat.Write(frame));
        }

        [Fact]
        public void Voice_frames_read_back_as_they_were_written()
        {
            var written = new VoiceFrame(
                Utc(2026, 12, 6, 12, 34, 56, 789), PacketDirection.Sent, "ZZZZ_APP", 4000000000, true,
                new[] { new VoiceFrequency(118700000, 1f), new VoiceFrequency(8867000, 0.35f) }, new byte[] { 254, 255 });

            Assert.True(AudioFormat.TryRead(FirstLine + AudioFormat.Write(written), out var frames));

            var read = Assert.Single(frames);
            Assert.Equal(written.Time, read.Time);
            Assert.Equal(DateTimeKind.Utc, read.Time.Kind);
            Assert.Equal(PacketDirection.Sent, read.Direction);
            Assert.Equal("ZZZZ_APP", read.Callsign);
            Assert.Equal(4000000000, read.SequenceCounter);
            Assert.True(read.IsLast);
            Assert.Equal(new uint[] { 118700000, 8867000 }, read.Frequencies.Select(f => f.Hertz));
            Assert.Equal(new[] { 1f, 0.35f }, read.Frequencies.Select(f => f.DistanceRatio));
            Assert.Equal(new byte[] { 254, 255 }, read.Opus);
        }

        [Fact]
        public void A_callsign_with_a_space_or_no_callsign_still_makes_one_readable_line()
        {
            var text = FirstLine
                + AudioFormat.Write(Frame(Utc(2026, 12, 6, 12, 0, 0, 0), "TST 123"))
                + AudioFormat.Write(Frame(Utc(2026, 12, 6, 12, 0, 0, 20), string.Empty));

            Assert.True(AudioFormat.TryRead(text, out var frames));

            Assert.Equal(new[] { "TST_123", "_" }, frames.Select(f => f.Callsign));
        }

        [Fact]
        public void Frames_around_midnight_keep_their_dates()
        {
            var text = FirstLine
                + AudioFormat.Write(Frame(Utc(2026, 12, 6, 23, 59, 59, 990)))
                + AudioFormat.Write(Frame(Utc(2026, 12, 7, 0, 0, 0, 10), sequence: 2));

            Assert.True(AudioFormat.TryRead(text, out var frames));

            Assert.Equal(TimeSpan.FromMilliseconds(20), frames[1].Time - frames[0].Time);
        }

        [Fact]
        public void Frames_out_of_time_order_are_read_in_file_order()
        {
            var text = FirstLine
                + AudioFormat.Write(Frame(Utc(2026, 12, 6, 12, 0, 1, 0), sequence: 1))
                + AudioFormat.Write(Frame(Utc(2026, 12, 6, 12, 0, 0, 0), sequence: 2));

            Assert.True(AudioFormat.TryRead(text, out var frames));

            Assert.Equal(new uint[] { 1, 2 }, frames.Select(f => f.SequenceCounter));
        }

        [Fact]
        public void A_last_line_cut_short_is_left_out()
        {
            var whole = AudioFormat.Write(Frame(Utc(2026, 12, 6, 12, 0, 0, 0)));
            var cut = "[2026-12-06 12:00:00.020 RX] TST123 2 0 118700000:1 AQ";

            Assert.True(AudioFormat.TryRead(FirstLine + whole + cut, out var frames));

            Assert.Single(frames);
        }

        [Theory]
        [InlineData("[2026-12-06 12:00:00.020 RX] TST123 2 0 118700000:1 not base64!")]
        [InlineData("[2026-12-06 12:00:00.020 RX] TST123 2 0 118700000:1")]
        [InlineData("[2026-12-06 12:00:00.020 RX] TST123 two 0 118700000:1 AQID")]
        [InlineData("[2026-12-06 12:00:00.020 RX] TST123 2 maybe 118700000:1 AQID")]
        [InlineData("[2026-12-06 12:00:00.020 RX] TST123 2 0 118700000 AQID")]
        [InlineData("[2026-12-06 12:00:00.020 RX] TST123 2 0 118.7:1 AQID")]
        [InlineData("[2026-12-06 12:00:00.020 RX] TST123 2 0 118700000:near AQID")]
        [InlineData("[2026-12-06 12:00:00.020 RX] TST123 2 0 118700000:NaN AQID")]
        [InlineData("[2026-12-06 12:00:00.020 XX] TST123 2 0 118700000:1 AQID")]
        [InlineData("[2026-13-06 12:00:00.020 RX] TST123 2 0 118700000:1 AQID")]
        [InlineData("#TMZZZZ_CTR:ZZZZ_APP:not a voice frame")]
        [InlineData("")]
        public void A_malformed_line_is_skipped_and_the_frames_around_it_are_read(string line)
        {
            var text = FirstLine
                + AudioFormat.Write(Frame(Utc(2026, 12, 6, 12, 0, 0, 0), sequence: 1))
                + line + "\r\n"
                + AudioFormat.Write(Frame(Utc(2026, 12, 6, 12, 0, 0, 40), sequence: 3));

            Assert.True(AudioFormat.TryRead(text, out var frames));

            Assert.Equal(new uint[] { 1, 3 }, frames.Select(f => f.SequenceCounter));
        }

        [Theory]
        [InlineData("")]
        [InlineData("vatSys Logger audio 2\r\n")]
        [InlineData("vatSys Logger audio\r\n")]
        [InlineData("[2026-12-06 12:34:56.789 TX]\r\n#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n")]
        [InlineData("vatSys Logger audio 1")]
        public void Text_that_does_not_start_with_the_known_first_line_is_not_audio(string start)
        {
            var text = start + AudioFormat.Write(Frame(Utc(2026, 12, 6, 12, 0, 0, 0)));

            Assert.False(AudioFormat.TryRead(text, out var frames));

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
            var text = (FirstLine + AudioFormat.Write(Frame(Utc(2026, 12, 6, 12, 0, 0, 0)))).Replace("\r\n", "\n");

            Assert.True(AudioFormat.TryRead(text, out var frames));

            Assert.Single(frames);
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
