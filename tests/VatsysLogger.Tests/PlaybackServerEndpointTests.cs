// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class PlaybackServerEndpointTests
    {
        [Theory]
        [InlineData("127.0.0.2", true, true)]
        [InlineData("127.0.0.2", false, false)]
        [InlineData("127.0.0.1", true, false)]
        [InlineData("127.0.0.1", false, false)]
        [InlineData(null, true, false)]
        public void A_connection_is_a_playback_when_its_server_is_the_playback_address_and_playback_is_offered(
            string serverAddress, bool playbackOffered, bool playback)
        {
            Assert.Equal(playback, PlaybackServerEndpoint.IsPlaybackConnection(serverAddress, playbackOffered));
        }
    }
}
