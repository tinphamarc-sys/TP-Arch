using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Sửa tường tự do (người dùng 02/12): hình bất kỳ → đúng tường bị sửa thành tường tự do, tường khác giữ; chữ nhật → tường chuẩn, kiểu tự tạo.</summary>
    public class WallRegionFreeTests
    {
        private static Wall Line(string id, double x0, double y0, double x1, double y1, double thickness = 200, double coat = 0) =>
            Path(id, false, thickness, coat, P(x0, y0), P(x1, y1));

        private static Wall Path(string id, bool closed, double thickness, double coat, params Vector2[] points)
        {
            var template = new WallTemplate
            {
                Thickness = thickness,
                Justification = WallJustification.Center,
                ManualHeight = true,
                ManualHeightValue = 3000,
                Finishes = coat > 0
                    ? new WallFinishes { Left = new WallFinish(FinishType.Inner, coat, true, 0), Right = new WallFinish(FinishType.Outer, coat, true, 0), Top = WallFinish.None(), Bottom = WallFinish.None() }
                    : new WallFinishes(),
            };
            Wall wall = template.CreateWall(points, closed, NewSettings());
            wall.Id = id;
            wall.Name = id.ToUpperInvariant();
            wall.MaterialId = "brick";
            wall.Hatch = true;
            wall.LevelId = "L1";
            return wall;
        }

        /// <summary>Vùng như tool vẽ (vùng bên trái nhất) + polyline hiện tại sau <paramref name="edit"/> từng vòng.</summary>
        private static (WallRegionData Data, List<IReadOnlyList<BulgePoint>?> Current) Draw(Func<List<Vector2>, List<Vector2>> edit, params Wall[] walls)
        {
            WallJoinResult joins = WallJoiner.Compute(walls);
            foreach (Wall wall in walls)
            {
                wall.Joins = joins.Joins[wall.Id];
            }

            WallRegion region = WallRegions.Build(walls.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w)))).OrderBy(r => r.Outer.Points.Min(p => p.X)).First();
            var current = region.Loops.Select((l, i) => (IReadOnlyList<BulgePoint>?)(i == 0 ? edit(l.Points.ToList()) : l.Points).Select(p => new BulgePoint(p, 0)).ToList()).ToList();
            return (WallRegionData.From(region, "L1"), current);
        }

        private static List<Vector2> Move(List<Vector2> points, double x, double y, double dx, double dy)
        {
            int i = points.FindIndex(p => p.DistanceTo(P(x, y)) < 1);
            Assert.True(i >= 0, $"không có đỉnh ({x}, {y}): " + string.Join("; ", points.Select(p => $"{p.X:0.#},{p.Y:0.#}")));
            points[i] = P(points[i].X + dx, points[i].Y + dy);
            return points;
        }

        private static WallRegionApplyResult Convert((WallRegionData Data, List<IReadOnlyList<BulgePoint>?> Current) drawn, List<WallType>? types, params Wall[] walls) =>
            WallRegionFree.Convert(drawn.Data, drawn.Current, walls.ToDictionary(w => w.Id), types ?? new List<WallType>(), w => WallGeometry.Compute(w));

        private static double Area(Wall wall) => WallGeometry.Compute(wall).PlanArea;

        [Fact]
        public void Skewed_Corner_Of_A_Wall_Becomes_A_Free_Wall_With_That_Shape()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            WallRegionApplyResult result = Convert(Draw(p => Move(p, 3000, 100, 400, 300), a), null, a);

            Assert.False(result.Unknown, result.Reason);
            Wall wall = result.Updated["a"];
            Assert.True(wall.IsFree);
            Assert.Equal(string.Empty, wall.TypeId);
            Assert.Contains(WallFree.Points(wall), p => p.DistanceTo(P(3400, 400)) < 0.5);
            Assert.Equal(4, WallFree.Points(wall).Count);
        }

        [Fact]
        public void Only_The_Edited_Wall_Of_A_Tee_Becomes_Free()
        {
            Wall a = Line("a", 0, 0, 6000, 0);
            Wall b = Line("b", 3000, 0, 3000, 3000);
            WallRegionApplyResult result = Convert(Draw(p => Move(p, 0, -100, 0, -250), a, b), null, a, b); // kéo xiên góc dưới trái của a

            Assert.False(result.Unknown, result.Reason);
            Assert.Equal(new[] { "a" }, result.Updated.Keys.ToArray());
            Assert.True(result.Updated["a"].IsFree);
            Assert.Equal((6000 * 200) + (6000 * 250 / 2.0), Area(result.Updated["a"]), 0); // thân a đủ (chỗ chữ T giữ nguyên) + tam giác kéo thêm
        }

        [Fact]
        public void Edited_Wall_Takes_The_Corner_And_The_Other_Wall_Stops_There()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            Wall b = Line("b", 3000, 0, 3000, 2000);
            (WallRegionData Data, List<IReadOnlyList<BulgePoint>?> Current) drawn = Draw(p => Move(p, 0, 100, 0, 200), a, b); // đầu trái a nở xiên
            WallRegionApplyResult result = Convert(drawn, null, a, b);

            Assert.False(result.Unknown, result.Reason);
            Assert.Equal(new[] { "a" }, result.Updated.Keys.ToArray());

            // Vẽ lại: tường a tự do + tường b cắt ở mặt a = đúng hình người dùng vừa sửa.
            Wall free = result.Updated["a"];
            WallJoinResult joins = WallJoiner.Compute(new[] { free, b });
            b.Joins = joins.Joins["b"];
            WallShape shape = WallGeometry.Compute(b);
            WallFreeCut.Apply(shape, new[] { (IReadOnlyList<Vector2>)WallFree.Points(free) });
            WallRegion region = Assert.Single(WallRegions.Build(new[] { WallRegions.PieceOf(free, WallGeometry.Compute(free)), WallRegions.PieceOf(b, shape) }));
            double drawnArea = Math.Abs(Polyline2.SignedArea(drawn.Current[0]!.Select(p => p.Point).ToList()));
            Assert.Equal(drawnArea, Math.Abs(Polyline2.SignedArea(region.Outer.Points)), 0);
        }

        [Fact]
        public void Partly_Dragged_Face_Keeps_The_Other_Wall()
        {
            Wall a = Line("a", 0, 0, 4000, 0);
            Wall b = Line("b", 2000, 0, 2000, 2000);
            WallRegionApplyResult result = Convert(
                Draw(p => p.Select(q => q.Y > 99 && q.Y < 101 && q.X < 1950 ? P(q.X, q.Y + 50) : q).ToList(), a, b), null, a, b);

            Assert.False(result.Unknown, result.Reason);
            Assert.Equal(new[] { "a" }, result.Updated.Keys.ToArray());
            Assert.True(result.Updated["a"].IsFree);
        }

        [Fact]
        public void Added_Vertices_On_A_Straight_Edge_Change_Nothing()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            WallRegionApplyResult result = Convert(Draw(p =>
            {
                p.Insert(p.FindIndex(q => q.DistanceTo(P(3000, -100)) < 1), P(1500, -100));
                return p;
            }, a), null, a);

            Assert.True(result.Unchanged);
        }

        [Fact]
        public void Rectangle_Result_Stays_A_Standard_Wall_With_A_New_Type()
        {
            Wall a = Line("a", 0, 0, 3000, 0, coat: 15);
            var types = new List<WallType>();

            // Kéo một mặt 100 + thêm một đỉnh thẳng hàng (số đỉnh đổi → không đọc theo cạnh được).
            WallRegionApplyResult result = Convert(Draw(p =>
            {
                List<Vector2> moved = p.Select(q => q.Y > 0 ? P(q.X, q.Y + 100) : q).ToList();
                moved.Insert(moved.FindIndex(q => q.DistanceTo(P(3000, -100)) < 1), P(1500, -100));
                return moved;
            }, a), types, a);

            Assert.False(result.Unknown, result.Reason);
            Wall wall = result.Updated["a"];
            Assert.False(wall.IsFree);
            Assert.Equal(300, wall.Thickness, 3);
            Assert.Equal(50, wall.Path[0].Y, 3);
            WallType type = Assert.Single(types);
            Assert.Equal("T330", type.Code); // 15 + 300 + 15
            Assert.Equal(type.Id, wall.TypeId);
            Assert.True(result.TypesChanged);
        }

        [Fact]
        public void Free_Wall_Edited_Back_To_A_Rectangle_Is_A_Standard_Wall_Again()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            WallFree.Reshape(a, new[] { P(0, -100), P(3400, -100), P(3000, 100), P(0, 100) });
            WallRegionApplyResult result = Convert(Draw(p => Move(p, 3400, -100, -400, 0), a), new List<WallType>(), a);

            Assert.False(result.Unknown, result.Reason);
            Assert.False(result.Updated["a"].IsFree);
            Assert.Equal(200, result.Updated["a"].Thickness, 3);
            Assert.False(result.Updated["a"].NoJoin);
        }

        [Fact]
        public void Only_The_Edited_Segment_Of_A_Closed_Wall_Changes()
        {
            Wall room = Path("r", true, 200, 0, P(0, 0), P(6000, 0), P(6000, 4000), P(0, 4000));
            var types = new List<WallType>();

            // Kéo mặt ngoài cạnh dưới xuống 100: đoạn dưới dày 300 (kiểu T300), ba đoạn kia giữ 200.
            WallRegionApplyResult result = Convert(Draw(p => p.Select(q => q.Y < -99 ? P(q.X, q.Y - 100) : q).ToList(), room), types, room);

            Assert.False(result.Unknown, result.Reason);
            List<Wall> walls = result.Updated.Values.Concat(result.Added).ToList();
            Assert.Equal(4, walls.Count);
            Assert.Equal(1, walls.Count(w => Math.Abs(w.Thickness - 300) < 0.1));
            Assert.Equal(3, walls.Count(w => Math.Abs(w.Thickness - 200) < 0.1));
            Assert.All(walls, w => Assert.False(w.IsFree));
            Assert.Equal("T300", Assert.Single(types).Code);
        }

        [Fact]
        public void Wall_With_A_Door_Keeps_The_Door_And_The_Piece_Beyond_It()
        {
            Wall a = Line("a", 0, 0, 6000, 0);
            a.Openings.Add(new WallOpening { Id = "d1", Station = 3000, Width = 900, Height = 2100 });

            WallRegionApplyResult result = Convert(Draw(p => Move(p, 0, 100, 0, 300), a), null, a); // mảnh bên trái cửa bị kéo xiên

            Assert.False(result.Unknown, result.Reason);
            Wall wall = result.Updated["a"];
            Assert.True(wall.IsFree);
            Assert.Equal(3000, wall.Openings.Single().Station, 6);
            Assert.Equal(2, WallGeometry.Compute(wall).HatchRegions.Count); // cửa vẫn cắt thân tường
            Assert.Equal((5100 * 200) + (2550 * 300 / 2.0), Area(wall), 0);
            Assert.Empty(result.Added);
        }

        [Fact]
        public void Piece_Beside_A_Door_Moved_Away_Becomes_Its_Own_Wall()
        {
            Wall a = Line("a", 0, 0, 6000, 0);
            a.Openings.Add(new WallOpening { Id = "d1", Station = 3000, Width = 900, Height = 2100 });

            WallRegionApplyResult result = Convert(Draw(p => p.Select(q => P(q.X, q.Y + 2000)).ToList(), a), new List<WallType>(), a);

            Assert.False(result.Unknown, result.Reason);
            Wall moved = Assert.Single(result.Added);
            Assert.False(moved.IsFree);
            Assert.Equal(2000, moved.Path[0].Y, 3);
            Assert.Empty(moved.Openings);
            Assert.Single(result.Updated["a"].Openings);
        }

        [Fact]
        public void Door_On_The_Smaller_Piece_Keeps_Its_Id()
        {
            Wall a = Line("a", 0, 0, 6000, 0);
            a.Openings.Add(new WallOpening { Id = "d1", Station = 5000, Width = 900, Height = 2100 });

            WallRegionApplyResult result = Convert(Draw(p => p.Select(q => P(q.X, q.Y + 2000)).ToList(), a), new List<WallType>(), a);

            Assert.False(result.Unknown, result.Reason);
            Assert.Empty(result.Updated["a"].Openings); // mảnh lớn vừa dời giữ mã tường
            Assert.Equal("d1", Assert.Single(Assert.Single(result.Added).Openings).Id);
        }

        [Fact]
        public void Mirrored_Region_Mirrors_Its_Walls()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            Wall b = Line("b", 3000, 0, 3000, 2000);
            (WallRegionData data, List<IReadOnlyList<BulgePoint>?> current) = Draw(p => p.Select(q => P(-q.X, q.Y)).ToList(), a, b);

            WallRegionApplyResult result = WallRegionApply.Apply(data, current, new Dictionary<string, Wall> { ["a"] = a, ["b"] = b }, null);

            Assert.False(result.Unknown, result.Reason);
            Assert.Equal(-3000, result.Updated["b"].Path.Min(v => v.X), 3);
            Assert.Equal(2000, result.Updated["b"].Path.Max(v => v.Y), 3);
        }

        [Fact]
        public void Dragged_Face_Creates_A_Named_Type_For_The_New_Thickness()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            var types = new List<WallType>();
            (WallRegionData data, List<IReadOnlyList<BulgePoint>?> current) = Draw(p => p.Select(q => q.Y > 0 ? P(q.X, q.Y + 100) : q).ToList(), a);

            WallRegionApplyResult result = WallRegionApply.Apply(data, current, new Dictionary<string, Wall> { ["a"] = a }, types, null, types);

            Assert.Equal("T300", Assert.Single(types).Code);
            Assert.Equal(types[0].Id, result.Updated["a"].TypeId);
            Assert.True(result.TypesChanged);

            // Kéo lần hai tường khác cùng bề dày → dùng lại kiểu, không tạo thêm.
            Wall c = Line("c", 0, 5000, 3000, 5000);
            (data, current) = Draw(p => p.Select(q => q.Y > 5000 ? P(q.X, q.Y + 100) : q).ToList(), c);
            WallRegionApply.Apply(data, current, new Dictionary<string, Wall> { ["c"] = c }, types, null, types);
            Assert.Single(types);
        }

        [Fact]
        public void Free_Wall_Keeps_Its_Plaster_As_One_Line()
        {
            Wall a = Line("a", 0, 0, 3000, 0, coat: 15);
            WallFree.Reshape(a, new[] { P(0, -100), P(3400, -100), P(3000, 100), P(0, 100) });

            WallRegion line = Assert.Single(WallRegions.BuildFinishes(new[] { (a, WallGeometry.Compute(a)) }));
            Assert.False(Assert.Single(line.Loops).Open);
            Assert.Contains(WallRegionRoles.Source("a", WallRegionRoles.Left), line.Outer.Sources);
            Assert.Contains(WallRegionRoles.Source("a", WallRegionRoles.Right), line.Outer.Sources);
            Assert.Contains(line.Outer.Points, p => p.DistanceTo(P(-15, 115)) < 0.5);
        }

        private static List<WallRegion> Regions(params Wall[] walls) =>
            WallRegions.Build(walls.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w)))).OrderBy(r => r.Outer.Points.Min(p => p.X)).ToList();

        [Fact]
        public void Erased_Region_Removes_Its_Wall_But_Keeps_The_Piece_Beyond_A_Door()
        {
            Wall a = Line("a", 0, 0, 6000, 0);
            var walls = new Dictionary<string, Wall> { ["a"] = a };
            Assert.Equal(new[] { "a" }, WallRegionFree.Erase(Regions(a), walls, new List<WallType>(), w => WallGeometry.Compute(w)).Removed);

            a.Openings.Add(new WallOpening { Id = "d1", Station = 3000, Width = 900, Height = 2100 });
            WallRegionApplyResult left = WallRegionFree.Erase(Regions(a).Take(1).ToList(), walls, new List<WallType>(), w => WallGeometry.Compute(w));

            Assert.False(left.Unknown, left.Reason);
            Wall rest = left.Updated["a"];
            Assert.Equal(2550, WallGeometry.Compute(rest).PlanArea / 200, 0); // mảnh bên phải cửa còn nguyên
            Assert.Equal(6000, rest.Path.Max(v => v.X), 1);
        }

        [Fact]
        public void Copied_Region_Makes_New_Walls()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            Wall b = Line("b", 3000, 0, 3000, 2000);
            var walls = new Dictionary<string, Wall> { ["a"] = a, ["b"] = b };
            Draw(p => p, a, b);
            WallRegionApplyResult copy = WallRegionFree.Copy(Regions(a, b).Single(), p => p + P(0, 5000), false, new[] { "a", "b" }, new List<string>(), walls, new List<WallType>(),
                w => WallGeometry.Compute(w));

            Assert.Equal(2, copy.Added.Count);
            Assert.All(copy.Added, w => Assert.DoesNotContain(w.Id, new[] { "a", "b" }));
            Assert.Equal(5000, copy.Added[0].Path[0].Y, 3);
            Assert.Equal(0, a.Path[0].Y, 3);
        }

        [Fact]
        public void Copied_Piece_Beside_A_Door_Copies_Only_That_Piece()
        {
            Wall a = Line("a", 0, 0, 6000, 0);
            a.Openings.Add(new WallOpening { Id = "d1", Station = 3000, Width = 900, Height = 2100 });
            var walls = new Dictionary<string, Wall> { ["a"] = a };
            WallRegionApplyResult copy = WallRegionFree.Copy(Regions(a)[0], p => p + P(0, 5000), false, Array.Empty<string>(), new List<string>(), walls, new List<WallType>(),
                w => WallGeometry.Compute(w));

            Wall piece = Assert.Single(copy.Added);
            Assert.False(piece.IsFree);
            Assert.Empty(piece.Openings);
            Assert.Equal(2550, piece.Path[1].X, 0);
        }
    }
}
