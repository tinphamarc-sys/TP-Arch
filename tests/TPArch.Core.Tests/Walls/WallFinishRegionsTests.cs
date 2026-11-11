using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>W5b: lớp trát thành vùng kín (không hatch) — dải giữa mặt lõi và mặt trát + vữa bọc đầu / má cửa, gộp theo loại trát.</summary>
    public class WallFinishRegionsTests
    {
        private static Wall Line(string id, double x0, double y0, double x1, double y1, string left = FinishType.Outer, string right = FinishType.Outer, double coat = 15)
        {
            var template = new WallTemplate
            {
                Thickness = 200,
                Justification = WallJustification.Center,
                ManualHeight = true,
                ManualHeightValue = 3000,
                Finishes = new WallFinishes
                {
                    Left = new WallFinish(left, coat, true, 0),
                    Right = new WallFinish(right, coat, true, 0),
                    Top = WallFinish.None(),
                    Bottom = WallFinish.None(),
                },
            };
            Wall wall = template.CreateWall(new[] { P(x0, y0), P(x1, y1) }, false, NewSettings());
            wall.Id = id;
            wall.Name = id.ToUpperInvariant();
            wall.MaterialId = "brick";
            wall.LevelId = "L1";
            return wall;
        }

        private static List<WallRegion> Finishes(params Wall[] walls)
        {
            WallJoinResult result = WallJoiner.Compute(walls);
            foreach (Wall wall in walls)
            {
                wall.Joins = result.Joins[wall.Id];
            }

            return WallRegions.BuildFinishes(walls.Select(w => (w, WallGeometry.Compute(w))));
        }

        private static double Area(WallRegion region) =>
            Math.Abs(Polyline2.SignedArea(region.Outer.Points)) - region.Loops.Skip(1).Sum(l => Math.Abs(Polyline2.SignedArea(l.Points)));

        [Fact]
        public void Free_Wall_Plastered_Both_Sides_Is_A_Ring_Around_The_Core()
        {
            WallRegion ring = Finishes(Line("a", 0, 0, 6000, 0)).Single();

            Assert.Equal(2, ring.Loops.Count); // biên ngoài trát + lỗ = lõi
            Assert.Equal((6030 * 230) - (6000 * 200), Area(ring), 0);
            Assert.True(WallRegions.IsFinishKey(ring.Key));
            Assert.Equal(FinishType.Outer, WallRegions.FinishTypeOf(ring.Key));
        }

        [Fact]
        public void Finish_Face_Edges_Have_The_Face_Role_And_Core_Edges_Are_Ends()
        {
            WallRegion ring = Finishes(Line("a", 0, 0, 6000, 0)).Single();

            List<string> outer = ring.Outer.Sources;
            Assert.Contains(WallRegionRoles.Source("a", WallRegionRoles.Left), outer);
            Assert.Contains(WallRegionRoles.Source("a", WallRegionRoles.Right), outer);
            Assert.All(ring.Loops[1].Sources, s => Assert.Equal(WallRegionRoles.Source(string.Empty, WallRegionRoles.End), s)); // lỗ = mặt lõi (không mã tường)
            Assert.Equal(new[] { "a" }, ring.WallIds);
        }

        [Fact]
        public void Inner_And_Outer_Plaster_Are_Separate_Regions()
        {
            List<WallRegion> regions = Finishes(Line("a", 0, 0, 6000, 0, FinishType.Outer, FinishType.Inner));

            Assert.Equal(2, regions.Count);
            Assert.Contains(regions, r => WallRegions.FinishTypeOf(r.Key) == FinishType.Outer);
            Assert.Contains(regions, r => WallRegions.FinishTypeOf(r.Key) == FinishType.Inner);
            Assert.Equal((6030 * 230) - (6000 * 200), regions.Sum(Area), 0);
        }

        [Fact]
        public void One_Plastered_Side_Takes_The_Whole_End_Coat()
        {
            WallRegion band = Finishes(Line("a", 0, 0, 6000, 0, FinishType.Outer, FinishType.None)).Single();

            Assert.Single(band.Loops);
            Assert.Equal((15 * 6030) + (2 * 15 * 200), Area(band), 0);
        }

        [Fact]
        public void Door_Splits_The_Plaster_And_Wraps_The_Jambs()
        {
            Wall wall = Line("a", 0, 0, 6000, 0);
            wall.Openings.Add(new WallOpening { Id = "d1", Station = 3000, Width = 900, Height = 2100 });

            List<WallRegion> regions = Finishes(wall);

            Assert.Equal(2, regions.Count);
            // Trái cửa: vỏ trát [-15, 2550] bọc lõi [0, 2535]; phải cửa đối xứng.
            Assert.All(regions, r => Assert.Equal((2565 * 230) - (2535 * 200), Area(r), 0));
        }

        [Fact]
        public void Corner_Of_Two_Plastered_Walls_Merges_Into_One_Ring()
        {
            List<WallRegion> regions = Finishes(Line("a", 0, 0, 6000, 0), Line("b", 6000, 0, 6000, 4000));

            WallRegion ring = Assert.Single(regions);
            Assert.Equal(2, ring.Loops.Count);
            Assert.Equal(new[] { "a", "b" }, ring.WallIds.OrderBy(id => id));
        }

        [Fact]
        public void Tee_Plaster_Wraps_The_Stem_And_The_Through_Wall()
        {
            List<WallRegion> regions = Finishes(Line("a", 0, 0, 6000, 0), Line("b", 3000, 0, 3000, 4000));

            WallRegion ring = Assert.Single(regions);
            Assert.Single(ring.Loops.Skip(1)); // một lỗ = lõi chữ T
            double envelope = (6030 * 230) + (230 * 3900);
            double core = (6000 * 200) + (200 * 3900);
            Assert.Equal(envelope - core, Area(ring), 0);
        }

        [Fact]
        public void Column_Is_Cut_Out_Of_The_Plaster()
        {
            Wall wall = Line("a", 0, 0, 6000, 0);
            var column = new[] { P(2900, -200), P(3100, -200), P(3100, 200), P(2900, 200) };

            List<WallRegion> regions = WallRegions.BuildFinishes(new[] { (wall, WallGeometry.Compute(wall)) }, new[] { column });

            Assert.Equal(2, regions.Count); // cột cắt đôi vòng trát
        }

        /// <summary>Vùng trát như tool vẽ + polyline từng vòng sau <paramref name="edit"/>.</summary>
        private static (WallRegionData Data, List<IReadOnlyList<BulgePoint>?> Current) Drawn(WallRegion region, Func<Vector2, Vector2> edit)
        {
            var current = new List<IReadOnlyList<BulgePoint>?>();
            foreach (WallRegionLoop loop in region.Loops)
            {
                WallRegionLoop drawn = WallRegionEdits.Drawn(loop, out List<double> bulges);
                current.Add(drawn.Points.Select((p, i) => new BulgePoint(edit(p), bulges[i])).ToList());
            }

            return (WallRegionData.From(region, "L1"), current);
        }

        [Fact]
        public void Dragging_The_Plaster_Face_Changes_Plaster_Thickness()
        {
            Wall wall = Line("a", 0, 0, 6000, 0);
            WallRegion ring = Finishes(wall).Single();
            var drawn = Drawn(ring, p => p.Y > 114 ? new Vector2(p.X, p.Y + 10) : p); // mặt trát trái ra ngoài 10

            WallRegionApplyResult result = WallRegionApply.ApplyFinish(drawn.Data, drawn.Current, new Dictionary<string, Wall> { ["a"] = wall }, Array.Empty<WallType>());

            Assert.False(result.Unknown, result.Reason);
            Assert.Equal(25, result.Updated["a"].Finishes.Left.Thickness, 3);
            Assert.Equal(15, result.Updated["a"].Finishes.Right.Thickness, 3);
            Assert.Equal(200, result.Updated["a"].Thickness, 3);
            Assert.Contains(result.Notes, n => n.Contains("15 → 25"));
            Assert.Contains(result.Notes, n => n.Contains("thông số riêng"));
        }

        [Fact]
        public void Other_Side_Plaster_Elsewhere_Does_Not_Block_But_Same_Side_Does()
        {
            Wall wall = Line("a", 0, 0, 6000, 0);
            WallRegion ring = Finishes(wall).Single();
            var drawn = Drawn(ring, p => p.Y > 114 ? new Vector2(p.X, p.Y + 10) : p);
            var walls = new Dictionary<string, Wall> { ["a"] = wall };

            Assert.False(WallRegionApply.ApplyFinish(drawn.Data, drawn.Current, walls, null, new[] { WallRegionRoles.Source("a", WallRegionRoles.Right) }).Unknown);
            Assert.True(WallRegionApply.ApplyFinish(drawn.Data, drawn.Current, walls, null, new[] { WallRegionRoles.Source("a", WallRegionRoles.Left) }).Unknown);
        }

        [Fact]
        public void Plaster_Of_A_Wall_Whose_Core_Changed_Is_Ignored_But_Other_Walls_Apply()
        {
            Wall a = Line("a", 0, 0, 6000, 0);
            Wall b = Line("b", 6000, 0, 6000, 4000);
            WallRegion ring = Finishes(a, b).Single();
            // STRETCH bắt cạnh x = 6115: đầu tường a (nắp vữa) + mặt trát ngoài của b cùng dời 10.
            var drawn = Drawn(ring, p => p.X > 6114 ? new Vector2(p.X + 10, p.Y) : p);
            var walls = new Dictionary<string, Wall> { ["a"] = a, ["b"] = b };

            Assert.True(WallRegionApply.ApplyFinish(drawn.Data, drawn.Current, walls, null).Unknown); // nắp đầu a bị kéo

            WallRegionApplyResult result = WallRegionApply.ApplyFinish(drawn.Data, drawn.Current, walls, null, null, new[] { "a" }); // lõi a đã đổi
            Assert.False(result.Unknown, result.Reason);
            Assert.False(result.Updated.ContainsKey("a"));
            WallFinish face = result.Updated["b"].Finishes.Right.Thickness > 15 ? result.Updated["b"].Finishes.Right : result.Updated["b"].Finishes.Left;
            Assert.Equal(25, face.Thickness, 3);
        }

        [Fact]
        public void Plaster_Thickness_Change_Picks_A_Matching_Type()
        {
            Wall wall = Line("a", 0, 0, 6000, 0);
            WallRegion ring = Finishes(wall).Single();
            var drawn = Drawn(ring, p => p.Y > 114 ? new Vector2(p.X, p.Y + 10) : p);
            var type = new WallType
            {
                Id = "t250",
                Code = "T250",
                MaterialId = "brick",
                Thickness = 200,
                Finishes = new WallFinishes { Left = new WallFinish(FinishType.Outer, 25, true, 0), Right = new WallFinish(FinishType.Outer, 15, true, 0), Top = WallFinish.None(), Bottom = WallFinish.None() },
            };

            WallRegionApplyResult result = WallRegionApply.ApplyFinish(drawn.Data, drawn.Current, new Dictionary<string, Wall> { ["a"] = wall }, new[] { type });

            Assert.Equal("t250", result.Updated["a"].TypeId);
        }

        [Fact]
        public void Moving_The_Plaster_Alone_Or_Dragging_Its_Core_Side_Is_Unknown()
        {
            Wall wall = Line("a", 0, 0, 6000, 0);
            WallRegion ring = Finishes(wall).Single();
            var moved = Drawn(ring, p => p + new Vector2(300, 0));
            var walls = new Dictionary<string, Wall> { ["a"] = wall };

            Assert.True(WallRegionApply.ApplyFinish(moved.Data, moved.Current, walls, null).Unknown);

            // Kéo mép lõi (lỗ của vòng trát) lên 5: không phải mặt trát.
            var core = Drawn(ring, p => Math.Abs(p.Y - 100) < 0.1 ? new Vector2(p.X, p.Y + 5) : p);
            Assert.True(WallRegionApply.ApplyFinish(core.Data, core.Current, walls, null).Unknown);
        }

        [Fact]
        public void Wall_Without_Plaster_Has_No_Finish_Region()
        {
            Assert.Empty(Finishes(Line("a", 0, 0, 6000, 0, FinishType.None, FinishType.None, 0)));
        }
    }
}
