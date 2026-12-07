// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class LoginFieldLockTests
    {
        private static readonly LoginFields Controllers = new LoginFields("YYYY_CTR", "test-password", "Test info");

        [Fact]
        public void The_lock_shows_the_recorded_callsign_and_the_fixed_password()
        {
            var fieldLock = new LoginFieldLock("ZZZZ_APP");

            var shown = fieldLock.Lock(() => Controllers);

            Assert.Equal("ZZZZ_APP", shown.Callsign);
            Assert.Equal("playback", shown.Password);
            Assert.Null(shown.ControllerInfo);
            Assert.True(fieldLock.IsLocked);
        }

        [Fact]
        public void The_controllers_values_are_read_only_when_the_lock_starts()
        {
            var fieldLock = new LoginFieldLock("ZZZZ_APP");
            var reads = 0;

            fieldLock.Lock(() => { reads++; return Controllers; });
            fieldLock.Lock(() => { reads++; return new LoginFields("XXXX_TWR", "other-password", "Other info"); });

            Assert.Equal(1, reads);
            Assert.Equal("YYYY_CTR", fieldLock.ControllersFields.Callsign);
        }

        [Fact]
        public void The_controllers_values_are_kept_until_they_have_been_shown_back()
        {
            var fieldLock = new LoginFieldLock("ZZZZ_APP");
            fieldLock.Lock(() => Controllers);

            var first = fieldLock.ControllersFields;
            fieldLock.Unlocked();

            Assert.Equal("YYYY_CTR", first.Callsign);
            Assert.Equal("test-password", first.Password);
            Assert.Equal("Test info", first.ControllerInfo);
            Assert.Null(fieldLock.ControllersFields);
            Assert.False(fieldLock.IsLocked);
        }

        [Fact]
        public void Locking_again_reads_the_values_the_controller_has_then()
        {
            var fieldLock = new LoginFieldLock("ZZZZ_APP");
            fieldLock.Lock(() => Controllers);
            fieldLock.Unlocked();

            fieldLock.Lock(() => new LoginFields("XXXX_TWR", "other-password", "Other info"));

            Assert.Equal("XXXX_TWR", fieldLock.ControllersFields.Callsign);
        }

        [Fact]
        public void The_server_to_put_back_is_the_last_one_chosen_before_playback()
        {
            var fieldLock = new LoginFieldLock("ZZZZ_APP");

            fieldLock.ServerSeen("Server A");
            fieldLock.ServerSeen("Server B");
            fieldLock.Lock(() => Controllers);

            Assert.Equal("Server B", fieldLock.ControllersServer);
        }

        [Fact]
        public void With_no_server_chosen_before_playback_there_is_none_to_put_back()
        {
            var fieldLock = new LoginFieldLock("ZZZZ_APP");

            fieldLock.ServerSeen("Server A");
            fieldLock.ServerSeen(null);
            fieldLock.Lock(() => Controllers);

            Assert.True(fieldLock.IsLocked);
            Assert.Null(fieldLock.ControllersServer);
        }
    }
}
