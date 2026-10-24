using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Persistence
{
    public class PayloadChunkerTests
    {
        [Fact]
        public void Split_Then_Join_Roundtrips()
        {
            string payload = string.Concat(Enumerable.Repeat("{\"tên\":\"Tường T-1.2\"},", 300));
            IReadOnlyList<string> chunks = PayloadChunker.Split(payload, 100);

            Assert.All(chunks, c => Assert.True(c.Length <= 100));
            Assert.Equal(payload, PayloadChunker.Join(chunks));
        }

        [Fact]
        public void Split_Empty_Returns_Single_Empty_Chunk()
        {
            IReadOnlyList<string> chunks = PayloadChunker.Split(string.Empty);
            Assert.Single(chunks);
            Assert.Equal(string.Empty, chunks[0]);
        }

        [Fact]
        public void Split_Does_Not_Break_Surrogate_Pairs()
        {
            string payload = "ab\U0001F600cd"; // emoji = 2 char UTF-16
            IReadOnlyList<string> chunks = PayloadChunker.Split(payload, 3);

            Assert.DoesNotContain(chunks, c => c.Length > 0 && char.IsHighSurrogate(c[c.Length - 1]));
            Assert.Equal(payload, PayloadChunker.Join(chunks));
        }
    }
}
