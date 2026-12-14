using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Bảng Mã cửa (14/12 — spec walls/door-codes.md): đếm theo nguồn, dọn, chuyển / xóa cửa của mã bị xóa.</summary>
    public class DoorCodeRulesTests
    {
        private static DoorType Type(string id, string code) => new DoorType { Id = id, Code = code, Width = 900, Height = 2200 };

        private static WallOpening Door(string typeId, string code)
        {
            WallOpening opening = WallOpening.CreateNew();
            opening.TypeId = typeId;
            opening.Name = code;
            return opening;
        }

        private static readonly List<DoorType> Types = new List<DoorType> { Type("t1", "D1"), Type("t2", "D2"), Type("t3", "S1") };

        [Fact]
        public void Tally_SplitsBySource_BlockCountsInserts()
        {
            DoorCodeTally tally = DoorCodeRules.Tally(Types, new[]
            {
                new DoorCount(Door("t1", "D1"), DoorSource.File),
                new DoorCount(Door("t1", "D1"), DoorSource.File),
                new DoorCount(Door("t1", "D1"), DoorSource.Block, 3),
                new DoorCount(Door("t1", "D1"), DoorSource.Xref),
            });

            DoorCodeUsage d1 = tally.Of("t1");
            Assert.Equal(2, d1.File);
            Assert.Equal(3, d1.Block);
            Assert.Equal(1, d1.Xref);
            Assert.Equal(6, d1.Total);
            Assert.Equal(5, d1.Own);
            Assert.False(tally.Of("t2").InUse);
        }

        [Fact]
        public void Tally_NoTypeId_MatchesByCode_XrefUnknownCodeListedReadOnly()
        {
            DoorCodeTally tally = DoorCodeRules.Tally(Types, new[]
            {
                new DoorCount(Door(string.Empty, "d2"), DoorSource.File),   // cửa Riêng cùng tên mã
                new DoorCount(Door("x9", "D2"), DoorSource.Xref),          // mã kiểu khác (xref) nhưng cùng tên mã
                new DoorCount(Door("x7", "D7"), DoorSource.Xref),
                new DoorCount(Door("x7", "D7"), DoorSource.Xref),
                new DoorCount(Door(string.Empty, string.Empty), DoorSource.File), // không mã → bỏ
            });

            Assert.Equal(1, tally.Of("t2").File);
            Assert.Equal(1, tally.Of("t2").Xref);
            XrefOnlyCode only = Assert.Single(tally.XrefOnly);
            Assert.Equal("D7", only.Code);
            Assert.Equal(2, only.Usage.Xref);
        }

        [Fact]
        public void Tally_BlockNotInserted_DefinedButZero()
        {
            DoorCodeTally tally = DoorCodeRules.Tally(Types, new[] { new DoorCount(Door("t3", "S1"), DoorSource.Block, 0) });

            DoorCodeUsage s1 = tally.Of("t3");
            Assert.Equal(0, s1.Total);
            Assert.True(s1.Defined);
            Assert.True(s1.InUse);
        }

        [Fact]
        public void Unused_SkipsUsedAndDefinedAndXref()
        {
            DoorCodeTally tally = DoorCodeRules.Tally(Types, new[]
            {
                new DoorCount(Door("t1", "D1"), DoorSource.Xref),
                new DoorCount(Door("t3", "S1"), DoorSource.Block, 0),
            });

            Assert.Equal(new[] { "t2" }, DoorCodeRules.Unused(Types, tally.Of));
        }

        [Fact]
        public void Unused_AllUnused_KeepsOne()
        {
            DoorCodeTally tally = DoorCodeRules.Tally(Types, Enumerable.Empty<DoorCount>());

            Assert.Equal(new[] { "t2", "t3" }, DoorCodeRules.Unused(Types, tally.Of));
        }

        [Fact]
        public void Resolve_FollowsChains_DeleteAndCycles()
        {
            var removals = new Dictionary<string, string>
            {
                ["a"] = "b",
                ["b"] = "c",  // a → b → c
                ["d"] = string.Empty,
                ["e"] = "d",  // e → d (xóa) → xóa
                ["f"] = "g",
                ["g"] = "f",  // vòng lặp → xóa
            };

            Dictionary<string, string> resolved = DoorCodeRules.Resolve(removals);

            Assert.Equal("c", resolved["a"]);
            Assert.Equal("c", resolved["b"]);
            Assert.Equal(string.Empty, resolved["d"]);
            Assert.Equal(string.Empty, resolved["e"]);
            Assert.Equal(string.Empty, resolved["f"]);
        }

        [Fact]
        public void Decide_RetypeDeleteKeep()
        {
            var resolved = new Dictionary<string, string> { ["t1"] = "t2", ["t3"] = string.Empty };

            Assert.Equal(DoorCodeAction.Retype, DoorCodeRules.Decide(Door("t1", "D1"), resolved, out string target));
            Assert.Equal("t2", target);
            Assert.Equal(DoorCodeAction.Delete, DoorCodeRules.Decide(Door("t3", "S1"), resolved, out _));
            Assert.Equal(DoorCodeAction.Keep, DoorCodeRules.Decide(Door("t2", "D2"), resolved, out _));
            Assert.Equal(DoorCodeAction.Keep, DoorCodeRules.Decide(Door(string.Empty, "D1"), resolved, out _)); // cửa Riêng giữ
        }
    }
}
