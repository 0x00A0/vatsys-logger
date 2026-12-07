// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class SavedLoginCopyTests
    {
        private int _copies;
        private int _writeBacks;

        private Action Copy()
        {
            _copies++;
            return () => _writeBacks++;
        }

        [Fact]
        public void Choosing_playback_copies_the_saved_login_once()
        {
            var copy = new SavedLoginCopy();

            copy.PlaybackChosen(false, Copy);
            copy.PlaybackChosen(false, Copy);

            Assert.Equal(1, _copies);
            Assert.Equal(0, _writeBacks);
        }

        [Fact]
        public void The_end_of_a_playback_connection_writes_the_copy_back_and_keeps_it_for_the_next_playback()
        {
            var copy = new SavedLoginCopy();
            copy.PlaybackChosen(false, Copy);

            copy.ConnectionEnded(true);
            copy.PlaybackChosen(false, Copy);
            copy.ConnectionEnded(true);

            Assert.Equal(1, _copies);
            Assert.Equal(2, _writeBacks);
        }

        [Fact]
        public void Stopping_playback_writes_the_copy_back_once()
        {
            var copy = new SavedLoginCopy();
            copy.PlaybackChosen(false, Copy);

            copy.PlaybackStopped();
            copy.PlaybackStopped();
            copy.ConnectionEnded(true);

            Assert.Equal(1, _writeBacks);
        }

        [Fact]
        public void The_end_of_a_connection_that_was_not_a_playback_writes_nothing_back()
        {
            var copy = new SavedLoginCopy();
            copy.PlaybackChosen(false, Copy);

            copy.ConnectionEnded(false);

            Assert.Equal(0, _writeBacks);
        }

        [Fact]
        public void Playback_chosen_after_stopping_copies_again()
        {
            var copy = new SavedLoginCopy();
            copy.PlaybackChosen(false, Copy);
            copy.PlaybackStopped();

            copy.PlaybackChosen(false, Copy);

            Assert.Equal(2, _copies);
        }

        [Fact]
        public void Nothing_is_copied_while_vatsys_still_holds_the_playback_login()
        {
            var copy = new SavedLoginCopy();

            copy.PlaybackChosen(true, Copy);
            copy.PlaybackStopped();

            Assert.Equal(0, _copies);
            Assert.Equal(0, _writeBacks);
        }

        [Fact]
        public void Choosing_another_server_drops_the_copy_without_writing_it_back()
        {
            var copy = new SavedLoginCopy();
            copy.PlaybackChosen(false, Copy);

            copy.OtherServerChosen(false);
            copy.PlaybackStopped();

            Assert.Equal(0, _writeBacks);
        }

        [Fact]
        public void Choosing_another_server_keeps_a_copy_that_a_playback_connection_still_needs()
        {
            var copy = new SavedLoginCopy();
            copy.PlaybackChosen(false, Copy);

            copy.OtherServerChosen(true);
            copy.ConnectionEnded(true);

            Assert.Equal(1, _writeBacks);
        }

        [Fact]
        public void A_write_back_that_fails_on_stop_is_not_tried_again()
        {
            var copy = new SavedLoginCopy();
            var attempts = 0;
            copy.PlaybackChosen(false, () => () =>
            {
                attempts++;
                throw new InvalidOperationException("boom");
            });

            Assert.Throws<InvalidOperationException>(() => copy.PlaybackStopped());
            copy.PlaybackStopped();

            Assert.Equal(1, attempts);
        }

        [Fact]
        public void Stopping_without_a_copy_does_nothing()
        {
            var copy = new SavedLoginCopy();

            copy.PlaybackStopped();
            copy.ConnectionEnded(true);

            Assert.Equal(0, _writeBacks);
        }
    }
}
