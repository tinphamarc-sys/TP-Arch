using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>W4b: nhiều vùng cùng bị sửa (quyết định chung) + dòng bảng thay đổi đối tác cho tường đọc từ vùng gộp.</summary>
    public class WallRegionChangesTests
    {
        private static Wall Line(string id, double x0, double y0, double x1, double y1, double thickness = 200)
        {
            var template = new WallTemplate
            {
                Thickness = thickness,
                Justification = WallJustification.Center,
                ManualHeight = true,
                ManualHeightValue = 3000,
                Finishes = new WallFinishes(),
            };
            Wall wall = template.CreateWall(new[] { P(x0, y0), P(x1, y1) }, false, NewSettings());
            wall.Id = id;
            wall.Name = id.ToUpperInvariant();
            return wall;
        }

        private static Wall Clone(Wall wall) => JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(wall));

        private static WallRegionApplyResult Updated(params Wall[] walls)
        {
            var result = new WallRegionApplyResult();
            foreach (Wall wall in walls)
            {
                result.Updated[wall.Id] = wall;
            }

            return result;
        }

        private static WallRegionApplyResult Unknown(string reason) => new WallRegionApplyResult { Reason = reason };

        private static IReadOnlyCollection<string> Ids(params string[] ids) => ids;

        [Fact]
        public void Independent_Regions_Are_All_Applied()
        {
            string?[] reasons = WallRegionBatch.Decide(new[] { Updated(Line("a", 0, 0, 1000, 0)), Updated(Line("b", 0, 0, 0, 1000)) }, new[] { Ids("a"), Ids("b") });

            Assert.All(reasons, Assert.Null);
        }

        [Fact]
        public void Two_Regions_Giving_Different_Results_For_One_Wall_Are_Both_Stopped()
        {
            Wall moved = Line("a", 0, 100, 1000, 100);
            Wall other = Line("a", 0, 300, 1000, 300);

            string?[] reasons = WallRegionBatch.Decide(new[] { Updated(moved), Updated(other) }, new[] { Ids("a"), Ids("a") });

            Assert.All(reasons, r => Assert.Contains("khác nhau", r));
        }

        [Fact]
        public void Region_Changing_A_Wall_Whose_Other_Piece_Is_Unknown_Is_Stopped_And_Blocks_On()
        {
            // Vùng 0 không hiểu (tường a); vùng 1 dời a + b → dừng; vùng 2 dời b → dừng theo (lan); vùng 3 tường c → áp.
            string?[] reasons = WallRegionBatch.Decide(
                new[] { Unknown("Có cạnh bị kéo xiên."), Updated(Line("a", 0, 0, 1000, 0), Line("b", 0, 0, 0, 1000)), Updated(Line("b", 0, 0, 0, 1000)), Updated(Line("c", 5000, 0, 6000, 0)) },
                new[] { Ids("a"), Ids("a", "b"), Ids("b"), Ids("c") });

            Assert.Equal("Có cạnh bị kéo xiên.", reasons[0]);
            Assert.NotNull(reasons[1]);
            Assert.NotNull(reasons[2]);
            Assert.Null(reasons[3]);
        }

        [Fact]
        public void Blocked_Walls_From_Moved_Axes_Stop_Their_Regions()
        {
            string?[] reasons = WallRegionBatch.Decide(new[] { Updated(Line("a", 0, 0, 1000, 0)) }, new[] { Ids("a") }, new[] { "a" });

            Assert.NotNull(reasons[0]);
        }

        [Fact]
        public void Describe_Thicker_Wall_Names_The_Type_Or_Custom()
        {
            Wall before = Line("a", 0, 0, 6000, 0, 80);
            Wall after = Clone(before);
            after.Thickness = 130;
            after.TypeId = "t130";
            var types = new List<WallType> { new WallType { Id = "t130", Code = "T130" } };

            FieldChange thickness = Assert.Single(WallRegionChanges.Describe(before, after, types));
            Assert.Equal(WallRegionChanges.Thickness, thickness.Field);
            Assert.Equal("80", thickness.Before);
            Assert.Equal("130 (kiểu T130)", thickness.After);

            after.TypeId = string.Empty;
            Assert.Contains("thông số riêng", WallRegionChanges.Describe(before, after, types).Single().After);
        }

        [Fact]
        public void Describe_Move_Length_And_Rotation()
        {
            Wall before = Line("a", 0, 0, 6000, 0);

            Wall moved = Line("a", 0, 300, 6000, 300);
            FieldChange position = Assert.Single(WallRegionChanges.Describe(before, moved, null));
            Assert.Equal(ChangeFields.Position, position.Field);
            Assert.Equal("dời 300 mm", position.After);

            Wall longer = Line("a", 0, 0, 6500, 0);
            FieldChange length = Assert.Single(WallRegionChanges.Describe(before, longer, null));
            Assert.Equal(WallRegionChanges.Length, length.Field);
            Assert.Equal("6500", length.After);

            Wall turned = Line("a", 0, 0, 0, 6000);
            Assert.Contains(WallRegionChanges.Describe(before, turned, null), f => f.Field == ChangeFields.Rotation && f.After == "90°");

            Wall bent = Clone(before);
            bent.Path.Add(new WallVertex(6000, 3000));
            Assert.Contains(WallRegionChanges.Describe(before, bent, null), f => f.Label == "Đường vẽ" && f.Before == "2 đỉnh" && f.After == "3 đỉnh");
        }

        [Fact]
        public void Same_Shape_Ignores_Joins_And_Door_Handles_But_Not_My_Other_Edits()
        {
            Wall a = Line("a", 0, 0, 6000, 0);
            Wall relinked = Clone(a);
            relinked.OpeningRefs["d1"] = 123;
            relinked.Joins = new WallJoins { Gaps = { new LineGap { From = 100, To = 300, OtherId = "b" } } };
            Wall thicker = Clone(a);
            thicker.Thickness = 300;
            Wall moved = Line("a", 0, 10, 6000, 10);
            Wall withDoor = Clone(a);
            withDoor.Openings.Add(new WallOpening { Id = "d9", Station = 2000, Width = 900, Height = 2100 });
            Wall taller = Clone(a);
            taller.Height = 3500;

            Assert.True(WallRegionChanges.SameShape(a, relinked));
            Assert.False(WallRegionChanges.SameShape(a, thicker));
            Assert.False(WallRegionChanges.SameShape(a, moved));
            Assert.False(WallRegionChanges.SameShape(withDoor, a)); // bạn thêm cửa sau khi gửi → xung đột (áp sẽ mất cửa)
            Assert.False(WallRegionChanges.SameShape(taller, a));
        }

        [Fact]
        public void Merge_Takes_The_New_Shape_And_Keeps_My_Ids_And_Door_Links()
        {
            Wall mine = Line("mine", 0, 0, 6000, 0);
            mine.OpeningRefs["d1"] = 42;
            Wall after = Line("theirs", 0, 0, 6500, 0, 300);

            Wall merged = WallRegionChanges.Merge(mine, after);

            Assert.Equal("mine", merged.Id);
            Assert.Equal(42, merged.OpeningRefs["d1"]);
            Assert.Equal(300, merged.Thickness);
            Assert.Equal(6500, merged.Path[1].X, 3);
        }

        [Fact]
        public void Patch_Round_Trips_And_Bad_Json_Is_Null()
        {
            var patch = new WallRegionPatch { Before = Line("a", 0, 0, 1000, 0), After = Line("a", 0, 0, 2000, 0) };

            WallRegionPatch? back = WallRegionPatch.FromJson(patch.ToJson());

            Assert.NotNull(back);
            Assert.Equal(2000, back!.After!.Path[1].X, 3);
            Assert.Null(WallRegionPatch.FromJson("{không phải json"));
            Assert.Null(WallRegionPatch.FromJson(string.Empty));
        }
    }
}
