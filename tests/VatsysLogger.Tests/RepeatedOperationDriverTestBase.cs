// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using System;
using VatsysLogger.Core;

namespace VatsysLogger.Tests
{
    /// <summary>What every test of the driver starts from: operations as packets, a fake vatSys, a driver.</summary>
    public abstract class RepeatedOperationDriverTestBase
    {
        private protected const string Me = "ZZZZ_APP";

        private protected FakeFdrs Fdrs { get; } = new FakeFdrs();

        private protected static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

        /// <summary>A record with no cleared level and no requested level.</summary>
        private protected static FdrStatus Status(FdrState state, bool isTrackedByMe) =>
            new FdrStatus(state, isTrackedByMe, ClearedLevel.None, ClearedLevel.None, ClearedLevel.None);

        private protected static RepeatedOperation Sent(string packet) => SentPacket.Read(packet, Me).Operation;

        private protected static RepeatedOperation Activate(string aircraft) =>
            Sent("$CQZZZZ_APP:@94835:EST:" + aircraft + ":ZZAA:0:0:2026-12-06T12:10:00.0000000Z");

        private protected static RepeatedOperation Track(string aircraft) => Sent("$CQZZZZ_APP:@94835:IT:" + aircraft);

        private protected static RepeatedOperation Drop(string aircraft) => Sent("$CQZZZZ_APP:@94835:DR:" + aircraft);

        private protected static RepeatedOperation HandOff(string aircraft, string to = "ZZZZ_CTR") => Sent("$HOZZZZ_APP:" + to + ":" + aircraft);

        private protected static RepeatedOperation Cfl(string aircraft, string value) => Sent("$CQZZZZ_APP:@94835:TA:" + aircraft + ":" + value);

        private protected static RepeatedOperation Amend(string aircraft, string route) =>
            Sent("$AMZZZZ_APP:SERVER:" + aircraft + ":I:B738:420:ZZZZ:2135::9800:ZZZY:0:0::::RMK:" + route);

        /// <summary>A driver given each operation in a batch of its own.</summary>
        private protected RepeatedOperationDriver Driver(params RepeatedOperation[] operations)
        {
            var driver = new RepeatedOperationDriver(Fdrs);
            foreach (var operation in operations)
            {
                driver.Add(new[] { operation });
            }

            return driver;
        }

        /// <summary>A driver given the operations as one batch, ticked once at 0 s.</summary>
        private protected RepeatedOperationDriver Batch(params RepeatedOperation[] operations)
        {
            var driver = new RepeatedOperationDriver(Fdrs);
            driver.Add(operations);
            driver.Tick(S(0));
            return driver;
        }

        /// <summary>The aircraft whose records are read during a tick at <paramref name="seconds"/>.</summary>
        private protected string[] ReadsAt(RepeatedOperationDriver driver, double seconds)
        {
            Fdrs.Reads.Clear();
            driver.Tick(S(seconds));
            return Fdrs.Reads.ToArray();
        }
    }
}
