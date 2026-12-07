// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.

using VatsysLogger.Core;
using Xunit;

namespace VatsysLogger.Tests
{
    public class DigestGateTests
    {
        private const string Answer = "$CRZZZZ_APP:SERVER:CAPS:VERSION=1:ATCINFO=1";

        private static RepeatedOperation[] Batch(string aircraft) => new RepeatedOperation[] { new DropOperation(aircraft) };

        [Fact]
        public void Held_operations_go_with_a_query_that_vatSys_answers()
        {
            var gate = new DigestGate("ZZZZ_APP");

            Assert.Equal("$CQSERVER:ZZZZ_APP:CAPS", gate.Hold(Batch("TST123")));
        }

        [Fact]
        public void Each_answer_lets_the_longest_held_operations_go()
        {
            var gate = new DigestGate("ZZZZ_APP");
            var first = Batch("TST123");
            var second = Batch("TST456");
            gate.Hold(first);
            gate.Hold(second);

            Assert.Same(first, gate.Release(Answer));
            Assert.Same(second, gate.Release(Answer));
            Assert.Empty(gate.Release(Answer));
        }

        [Theory]
        [InlineData("$CRZZZZ_APP:SERVER:IP:127.0.0.1")]
        [InlineData("$CRZZZZ_APP:ZZZZ_CTR:CAPS:VERSION=1")]
        [InlineData("$CRZZZZ_CTR:SERVER:CAPS:VERSION=1")]
        [InlineData("$CQZZZZ_APP:SERVER:CAPS")]
        [InlineData("$CRZZZZ_APP:SERVER")]
        [InlineData("")]
        [InlineData(null)]
        public void Any_other_packet_lets_nothing_go(string packet)
        {
            var gate = new DigestGate("ZZZZ_APP");
            var held = Batch("TST123");
            gate.Hold(held);

            Assert.Empty(gate.Release(packet));
            Assert.Same(held, gate.Release(Answer));
        }
    }
}
