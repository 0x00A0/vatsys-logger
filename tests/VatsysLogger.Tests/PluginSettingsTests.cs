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

            Assert.Equal(
                "RecordConnections=false\r\nRecordAudio=false\r\nAgreedPrivacyPolicyVersion=0\r\n",
                settings.Write());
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

        [Fact]
        public void The_audio_settings_read_back_as_they_were_written()
        {
            var text = new PluginSettings { RecordAudio = true, AgreedPrivacyPolicyVersion = 3 }.Write();

            var settings = PluginSettings.Read(text);

            Assert.True(settings.RecordAudio);
            Assert.Equal(3, settings.AgreedPrivacyPolicyVersion);
        }

        [Fact]
        public void A_settings_file_from_before_audio_reads_as_audio_off_and_nothing_agreed()
        {
            var settings = PluginSettings.Read("RecordConnections=true\r\n");

            Assert.False(settings.RecordAudio);
            Assert.Equal(0, settings.AgreedPrivacyPolicyVersion);
            Assert.False(settings.RecordsAudio(currentPolicyVersion: 1));
        }

        [Theory]
        [InlineData("RecordAudio=maybe\r\nAgreedPrivacyPolicyVersion=1\r\n")]
        [InlineData("RecordAudio=true\r\nAgreedPrivacyPolicyVersion=one\r\n")]
        [InlineData("RecordAudio=true\r\nAgreedPrivacyPolicyVersion=-1\r\n")]
        [InlineData("RecordAudio=true\r\nAgreedPrivacyPolicyVersion=1.0\r\n")]
        public void An_audio_setting_that_cannot_be_understood_means_audio_is_not_recorded(string text)
        {
            Assert.False(PluginSettings.Read(text).RecordsAudio(currentPolicyVersion: 1));
        }

        [Theory]
        [InlineData(true, true, 1, 1, true)]
        [InlineData(false, true, 1, 1, false)]
        [InlineData(true, false, 1, 1, false)]
        [InlineData(true, true, 0, 1, false)]
        // The policy changed after the controller agreed: audio is off until they agree again.
        [InlineData(true, true, 1, 2, false)]
        [InlineData(true, true, 2, 1, false)]
        public void Audio_is_recorded_only_with_both_options_on_and_the_current_policy_agreed(
            bool recordConnections, bool recordAudio, int agreedVersion, int currentVersion, bool expected)
        {
            var settings = new PluginSettings
            {
                RecordConnections = recordConnections,
                RecordAudio = recordAudio,
                AgreedPrivacyPolicyVersion = agreedVersion,
            };

            Assert.Equal(expected, settings.RecordsAudio(currentVersion));
        }
    }
}
