// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class PlaybackMessageTests
    {
        private const string Me = "ZZZZ_CTR";

        [Fact]
        public void A_message_to_a_callsign_is_private_and_keeps_colons_in_its_text()
        {
            var message = PlaybackMessage.Read("#TMZZZZ_CTR:TST123:CONTACT ZZZZ_APP 120.5: GOOD DAY", Me);

            Assert.Equal(PlaybackMessageKind.Private, message.Kind);
            Assert.Equal("TST123", message.To);
            Assert.Equal("CONTACT ZZZZ_APP 120.5: GOOD DAY", message.Text);
        }

        [Fact]
        public void A_message_to_frequencies_carries_each_frequency()
        {
            var message = PlaybackMessage.Read("#TMZZZZ_CTR:@28300&@20350:TST123 CLIMB FL300", Me);

            Assert.Equal(PlaybackMessageKind.Frequency, message.Kind);
            Assert.Equal(new[] { 28300, 20350 }, message.Frequencies);
            Assert.Equal("TST123 CLIMB FL300", message.Text);
        }

        [Fact]
        public void A_message_to_49999_goes_to_all_controllers()
        {
            var message = PlaybackMessage.Read("#TMZZZZ_CTR:@49999:ANYONE ON ZZZZ_APP?", Me);

            Assert.Equal(PlaybackMessageKind.AllControllers, message.Kind);
            Assert.Equal("ANYONE ON ZZZZ_APP?", message.Text);
        }

        [Fact]
        public void A_message_received_on_frequencies_carries_who_sent_it()
        {
            var message = PlaybackMessage.Read("#TMTST123:@28300&@20350:REQUEST DESCENT", Me);

            Assert.Equal(PlaybackMessageKind.Frequency, message.Kind);
            Assert.Equal("TST123", message.From);
            Assert.Equal(new[] { 28300, 20350 }, message.Frequencies);
            Assert.Equal("REQUEST DESCENT", message.Text);
        }

        [Theory]
        [InlineData("#TMZZZZ_CTR:FP:TST123 GET")]
        [InlineData("#TMZZZZ_APP:TST123:HELLO")]
        [InlineData("#TMZZZZ_CTR:TST123:")]
        [InlineData("#TMZZZZ_CTR:@28300&@x:HELLO")]
        [InlineData("#TMTST123:@49999:HELLO")]
        [InlineData("#TM:TST123:HELLO")]
        [InlineData("$CQZZZZ_CTR:SERVER:CAPS")]
        public void Other_packets_are_left_as_they_are(string packet)
        {
            Assert.Null(PlaybackMessage.Read(packet, Me));
        }
    }
}
