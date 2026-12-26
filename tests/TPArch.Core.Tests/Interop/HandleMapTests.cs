using System.Collections.Generic;
using TPArch.Core.Interop;
using Xunit;

namespace TPArch.Core.Tests.Interop
{
    public class HandleMapTests
    {
        private static HandleMap Map()
        {
            var map = new HandleMap();
            map.Add(0x2F0, 0x398);
            map.Add(0x30A, 0x39C);
            return map;
        }

        [Fact]
        public void Of_MovedHandle_GivesNewOne_OthersStay()
        {
            HandleMap map = Map();

            Assert.Equal(2, map.Count);
            Assert.Equal(0x398, map.Of(0x2F0));
            Assert.Equal(0x111, map.Of(0x111));
            Assert.True(map.Has(0x30A));
            Assert.False(map.Has(0x39C));
        }

        [Fact]
        public void Add_ZeroIsNoHandle_AndLastOneWins()
        {
            var map = new HandleMap();
            map.Add(0, 5);
            map.Add(5, 0);
            Assert.Equal(0, map.Count);

            map.Add(5, 6);
            map.Add(5, 7);
            Assert.Equal(7, map.Of(5));
        }

        [Fact]
        public void Apply_List_ReplacesInPlace_DropsDoubles()
        {
            HandleMap map = Map();
            var members = new List<long> { 1, 0x2F0, 0x398, 0x30A };

            Assert.True(map.Apply(members));

            Assert.Equal(new long[] { 1, 0x398, 0x39C }, members);
            Assert.False(map.Apply(members)); // đổi rồi: không còn gì để ghi lại
        }

        [Fact]
        public void Apply_Links_ReplacesDoorHandles()
        {
            HandleMap map = Map();
            var doors = new Dictionary<string, long> { ["a"] = 0x30A, ["b"] = 9 };

            Assert.True(map.Apply(doors));

            Assert.Equal(0x39C, doors["a"]);
            Assert.Equal(9, doors["b"]);
            Assert.False(map.Apply(doors));
            Assert.False(map.Apply(new Dictionary<string, long>()));
        }

        [Theory]
        [InlineData("2F0", "", "398")]
        [InlineData("self=2F0", "self=", "self=398")]
        [InlineData("outer=30A", "outer=", "outer=39C")]
        [InlineData("s:2F0", "s:", "s:398")]
        [InlineData("self=111", "self=", null)] // món khác: giữ nguyên
        [InlineData("layer=2F0", "self=", null)]
        [InlineData("", "", null)]
        [InlineData(null, "", null)]
        [InlineData("không phải số", "", null)]
        public void Rename_HexText(string? text, string name, string? expected)
        {
            Assert.Equal(expected, Map().Rename(text, name));
        }
    }
}
