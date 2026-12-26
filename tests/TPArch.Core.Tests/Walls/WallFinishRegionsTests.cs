using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Lớp trát = MỘT NÉT LIỀN theo mặt ngoài vữa (người dùng 02/12, thay vùng kín W5b) + vữa bọc đầu / má cửa.</summary>
    public class WallFinishRegionsTests
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Door_At_The_Very_End_Of_A_Wall_Leaves_No_Plaster_Beyond_It(bool atEnd)
        {
            // Cửa sát đầu tường (kéo xiên má cửa: đoạn tường còn lại dừng đúng má cửa): bên kia cửa không còn lõi → không có vệt vữa đứng một mình.
            Wall wall = Straight(3000, 80, WallJustification.Center);
            wall.Id = "a";
            wall.Finishes = new WallFinishes
            {
                Left = new WallFinish(FinishType.Inner, 15, true, 0), Right = new WallFinish(FinishType.Outer, 15, true, 0), Top = WallFinish.None(), Bottom = WallFinish.None(),
            };
            wall.Openings.Add(new WallOpening { Id = "d", Name = "D1", Width = 900, Height = 2200, Station = atEnd ? 3000 - 465 : 465 });

            WallRegion line = Assert.Single(WallRegions.BuildFinishes(new[] { (wall, WallGeometry.Compute(wall)) }));

            double x0 = atEnd ? -15 : 930 - 15, x1 = atEnd ? 3000 - 930 + 15 : 3015;
            Assert.Equal(x0, line.Outer.Points.Min(p => p.X), 3);
            Assert.Equal(x1, line.Outer.Points.Max(p => p.X), 3);
        }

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

        private static double Length(WallRegion region) => Polyline2.Length(region.Outer.Points, !region.Outer.Open);

        [Fact]
        public void Free_Wall_Plastered_Both_Sides_Is_One_Closed_Line_Around_The_Core()
        {
            WallRegion line = Finishes(Line("a", 0, 0, 6000, 0)).Single();

            WallRegionLoop loop = Assert.Single(line.Loops); // chỉ nét ngoài lớp vữa, không vẽ lại mặt lõi
            Assert.False(loop.Open);
            Assert.Equal(4, loop.Points.Count);
            Assert.Equal(2 * (6030 + 230), Length(line), 0);
            Assert.True(WallRegions.IsFinishKey(line.Key));
            Assert.Equal(FinishType.Outer, WallRegions.FinishTypeOf(line.Key));
        }

        [Fact]
        public void Finish_Face_Edges_Have_The_Face_Role()
        {
            WallRegion line = Finishes(Line("a", 0, 0, 6000, 0)).Single();

            Assert.Contains(WallRegionRoles.Source("a", WallRegionRoles.Left), line.Outer.Sources);
            Assert.Contains(WallRegionRoles.Source("a", WallRegionRoles.Right), line.Outer.Sources);
            Assert.DoesNotContain(WallRegionRoles.Source(string.Empty, WallRegionRoles.End), line.Outer.Sources); // không có cạnh lõi
            Assert.Equal(new[] { "a" }, line.WallIds);
        }

        [Fact]
        public void Inner_And_Outer_Plaster_Are_One_Line_Around_The_End()
        {
            // Người dùng 02/12 (ảnh): lớp vữa hai loại gặp nhau ở giữa đầu tường → MỘT nét liền.
            WallRegion line = Assert.Single(Finishes(Line("a", 0, 0, 6000, 0, FinishType.Outer, FinishType.Inner)));

            Assert.Equal(4, Assert.Single(line.Loops).Points.Count);
            Assert.Equal(2 * (6030 + 230), Length(line), 0);
        }

        [Fact]
        public void One_Plastered_Side_Is_One_Open_Line_Ending_On_The_Core()
        {
            WallRegion line = Finishes(Line("a", 0, 0, 6000, 0, FinishType.Outer, FinishType.None)).Single();

            WallRegionLoop loop = Assert.Single(line.Loops);
            Assert.True(loop.Open);
            Assert.Equal(6030 + (2 * 215) + (2 * 15), Length(line), 0); // mặt + hai đầu bọc, quay về mặt không trát
            Assert.Equal(loop.Points.Count, loop.Sources.Count);
        }

        [Fact]
        public void Door_Splits_The_Plaster_And_Wraps_The_Jambs()
        {
            Wall wall = Line("a", 0, 0, 6000, 0);
            wall.Openings.Add(new WallOpening { Id = "d1", Station = 3000, Width = 900, Height = 2100 });

            List<WallRegion> regions = Finishes(wall);

            Assert.Equal(2, regions.Count);
            Assert.All(regions, r => Assert.Equal(2 * (2565 + 230), Length(r), 0)); // trái cửa: vỏ trát [-15, 2550]
        }

        [Fact]
        public void Corner_Of_Two_Plastered_Walls_Is_One_Line()
        {
            WallRegion line = Assert.Single(Finishes(Line("a", 0, 0, 6000, 0), Line("b", 6000, 0, 6000, 4000)));

            Assert.False(Assert.Single(line.Loops).Open);
            Assert.Equal(new[] { "a", "b" }, line.WallIds.OrderBy(id => id));
        }

        [Fact]
        public void Tee_Plaster_Wraps_The_Stem_And_The_Through_Wall()
        {
            WallRegion line = Assert.Single(Finishes(Line("a", 0, 0, 6000, 0), Line("b", 3000, 0, 3000, 4000)));

            Assert.Single(line.Loops);
            Assert.Equal((6030 * 230) + (230 * 3900), Math.Abs(Polyline2.SignedArea(line.Outer.Points)), 0);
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
        public void Moving_The_Plaster_Alone_Is_Unknown()
        {
            Wall wall = Line("a", 0, 0, 6000, 0);
            WallRegion ring = Finishes(wall).Single();
            var moved = Drawn(ring, p => p + new Vector2(300, 0));
            var walls = new Dictionary<string, Wall> { ["a"] = wall };

            Assert.True(WallRegionApply.ApplyFinish(moved.Data, moved.Current, walls, null).Unknown);
        }

        [Fact]
        public void Plaster_Moved_Turned_Or_Scaled_As_A_Whole_Is_Stray()
        {
            WallRegion ring = Finishes(Line("a", 0, 0, 6000, 0)).Single();
            bool Stray(Func<Vector2, Vector2> edit)
            {
                var drawn = Drawn(ring, edit);
                return WallRegionApply.IsStray(drawn.Data, drawn.Current);
            }

            Assert.True(Stray(p => p + new Vector2(37, 23)));
            Assert.True(Stray(p => new Vector2(-p.Y, p.X)));
            Assert.True(Stray(p => p * 1.5));
            Assert.False(Stray(p => p));
            Assert.False(Stray(p => p.Y > 114 ? new Vector2(p.X, p.Y + 10) : p)); // kéo một mặt = đổi bề dày trát
            Assert.False(Stray(p => p.X > 6000 && p.Y > 0 ? new Vector2(p.X + 300, p.Y) : p));
        }

        [Fact]
        public void Dragging_The_End_Coat_Is_Unknown()
        {
            Wall wall = Line("a", 0, 0, 6000, 0);
            var end = Drawn(Finishes(wall).Single(), p => p.X > 6000 ? new Vector2(p.X + 40, p.Y) : p);

            Assert.True(WallRegionApply.ApplyFinish(end.Data, end.Current, new Dictionary<string, Wall> { ["a"] = wall }, null).Unknown);
        }

        [Fact]
        public void Dragging_An_Open_Plaster_Line_Changes_Its_Thickness()
        {
            Wall wall = Line("a", 0, 0, 6000, 0, FinishType.Outer, FinishType.None);
            var drawn = Drawn(Finishes(wall).Single(), p => p.Y > 114 ? new Vector2(p.X, p.Y + 10) : p);

            WallRegionApplyResult result = WallRegionApply.ApplyFinish(drawn.Data, drawn.Current, new Dictionary<string, Wall> { ["a"] = wall }, null);

            Assert.False(result.Unknown, result.Reason);
            Assert.Equal(25, result.Updated["a"].Finishes.Left.Thickness, 3);
        }

        [Fact]
        public void Wall_Without_Plaster_Has_No_Finish_Region()
        {
            Assert.Empty(Finishes(Line("a", 0, 0, 6000, 0, FinishType.None, FinishType.None, 0)));
        }
    }
}
