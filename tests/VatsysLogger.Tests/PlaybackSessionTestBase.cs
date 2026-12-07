// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using System.Collections.Generic;
using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    /// <summary>What every test of the session starts from: a recording as text and a logged-in client.</summary>
    public abstract class PlaybackSessionTestBase
    {
        private protected const string ServerAddress = "127.0.0.9";

        private protected const string OwnLogin = "#AAZZZZ_APP:SERVER:Test Person:1000001:not-a-real-pass:5:9";

        /// <summary>The recorded controller's login, the first record of most recordings here.</summary>
        private protected const string LoginRecord =
            "[2026-12-06 12:00:00.000 TX]\r\n" +
            "#AAZZZZ_APP:SERVER:Test Person:1000001:[REDACTED]:5:9\r\n";

        private protected static PlaybackSession Session(string recordingText)
        {
            Assert.True(RecordingFormat.TryRead(recordingText, out var packets));
            return new PlaybackSession(packets, ServerAddress);
        }

        private protected static PlaybackSession LoggedIn(string recordingText)
        {
            var session = Session(recordingText);
            session.FromClient(OwnLogin);
            return session;
        }

        /// <summary>Advances the session and gives the packets that became due.</summary>
        private protected static IReadOnlyList<string> Advance(PlaybackSession session, TimeSpan elapsed) =>
            session.AdvanceTo(elapsed);

        private protected static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);
    }
}
