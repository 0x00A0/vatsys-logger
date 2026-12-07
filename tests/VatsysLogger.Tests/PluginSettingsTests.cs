// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class PluginSettingsTests
    {
        [Fact]
        public void No_settings_text_means_recording_is_on()
        {
            Assert.True(PluginSettings.Read(null).RecordConnections);
            Assert.True(PluginSettings.Read(string.Empty).RecordConnections);
        }

        [Fact]
        public void Settings_are_written_as_one_key_value_line_each()
        {
            var settings = new PluginSettings { RecordConnections = false };

            Assert.Equal("RecordConnections=false\r\n", settings.Write());
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Settings_read_back_as_they_were_written(bool recordConnections)
        {
            var text = new PluginSettings { RecordConnections = recordConnections }.Write();

            Assert.Equal(recordConnections, PluginSettings.Read(text).RecordConnections);
        }

        [Fact]
        public void Unknown_keys_are_ignored()
        {
            var settings = PluginSettings.Read("ShowClock=yes\r\nRecordConnections=false\r\nWindowWidth=300\r\n");

            Assert.False(settings.RecordConnections);
        }

        [Theory]
        [InlineData("RecordConnections=maybe\r\n")]
        [InlineData("RecordConnections\r\n")]
        [InlineData("\u0000\u0001 not a settings file ===\r\n")]
        public void Text_that_cannot_be_understood_gives_the_defaults(string text)
        {
            Assert.True(PluginSettings.Read(text).RecordConnections);
        }

        [Fact]
        public void A_hand_edited_line_may_have_spaces_and_any_letter_case()
        {
            Assert.False(PluginSettings.Read(" recordconnections = False \n").RecordConnections);
        }
    }
}
