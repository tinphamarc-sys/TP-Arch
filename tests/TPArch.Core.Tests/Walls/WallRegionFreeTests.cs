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
        private static (WallRegionData Data, List<IReadOnlyList<BulgePoint>?> Current) Draw(Func<List<Vector2>, List<Vector2>> edit, params Wall[] walls) => Draw(edit, 0, walls);

        /// <param name="which">Vùng thứ mấy tính từ trái.</param>
        private static (WallRegionData Data, List<IReadOnlyList<BulgePoint>?> Current) Draw(Func<List<Vector2>, List<Vector2>> edit, int which, params Wall[] walls)
        {
            WallJoinResult joins = WallJoiner.Compute(walls);
            foreach (Wall wall in walls)
            {
                wall.Joins = joins.Joins[wall.Id];
            }

            WallRegion region = WallRegions.Build(walls.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w)))).OrderBy(r => r.Outer.Points.Min(p => p.X)).ElementAt(which);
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

        /// <summary>Vẽ lại như tool: nối góc, tường thường dừng ở mặt tường tự do, gộp vùng.</summary>
        private static List<WallRegion> Redraw(params Wall[] walls)
        {
            WallJoinResult joins = WallJoiner.Compute(walls);
            List<IReadOnlyList<Vector2>> outlines = walls.Where(w => w.IsFree).Select(w => (IReadOnlyList<Vector2>)WallFree.Points(w)).ToList();
            return WallRegions.Build(walls.Select(w =>
            {
                w.Joins = joins.Joins[w.Id];
                WallShape shape = WallGeometry.Compute(w);
                if (!w.IsFree)
                {
                    WallFreeCut.Apply(shape, outlines);
                }

                return WallRegions.PieceOf(w, shape);
            }));
        }

        private static double Total(IEnumerable<WallRegion> regions) => regions.SelectMany(r => r.Loops).Sum(l => (l.IsHole ? -1 : 1) * Math.Abs(Polyline2.SignedArea(l.Points)));

        [Theory]
        [InlineData(WallJustification.Center, 0)]
        [InlineData(WallJustification.Left, 0)]
        [InlineData(WallJustification.Right, 0)]
        [InlineData(WallJustification.Center, 1)]
        [InlineData(WallJustification.Left, 1)]
        [InlineData(WallJustification.Right, 1)]
        [InlineData(WallJustification.Center, 0, 15)]
        [InlineData(WallJustification.Left, 0, 15)]
        [InlineData(WallJustification.Right, 0, 15)]
        [InlineData(WallJustification.Center, 1, 15)]
        [InlineData(WallJustification.Left, 1, 15)]
        [InlineData(WallJustification.Right, 1, 15)]
        [InlineData(WallJustification.Center, 1, 15, 80)] // tường 80 (T110): đầu mảnh bên kia lệch 0,1 mm vì chập đỉnh — vẫn là tường chuẩn
        [InlineData(WallJustification.Left, 1, 15, 80)]
        [InlineData(WallJustification.Right, 0, 15, 80)]
        [InlineData(WallJustification.Center, 0, 0, 100, 400)] // phòng hình thang: đầu tường cắt vát, mảnh bên kia vẫn là tường tự do
        [InlineData(WallJustification.Center, 1, 0, 100, 400)]
        [InlineData(WallJustification.Left, 1, 0, 100, -700)]
        public void Skewed_Jamb_Leaves_The_Corner_Beyond_The_Other_Door_Whole(string justification, int side, double coat = 0, double thickness = 100, double lean = 0)
        {
            // Phòng khép kín có hai cửa = hai mảng tường rời. Kéo xiên má cửa ở một mảng: tường dưới thành tường tự do, thôi nối góc — ô góc của nó ở MẢNG KIA không được khuyết.
            Wall ring = Path("a", true, thickness, coat, P(0, 0), P(5000, 0), P(5000 + lean, 4000), P(-lean, 4000));
            ring.Justification = justification;
            double jamb = 450 + coat;
            ring.Openings.Add(new WallOpening { Id = "d1", Station = 1500, Width = 900, Height = 2100 });
            ring.Openings.Add(new WallOpening { Id = "d2", Station = 5000 + P(lean, 4000).Length + 2000, Width = 900, Height = 2100 });
            double before = Total(Redraw(ring));
            (WallRegionData Data, List<IReadOnlyList<BulgePoint>?> Current) drawn = Draw(p =>
            {
                int i = p.IndexOf(p.Where(q => Math.Abs(q.X - (side == 0 ? 1500 - jamb : 1500 + jamb)) < 1 && q.Y < 200).OrderBy(q => q.Y).Last());
                p[i] = P(p[i].X + (side == 0 ? -300 : 300), p[i].Y);
                return p;
            }, side, ring);

            WallRegionApplyResult result = Convert(drawn, null, ring);

            Assert.False(result.Unknown, result.Reason);
            List<WallRegion> after = Redraw(result.Updated.Values.Concat(result.Added).ToArray());
            Assert.Equal(2, after.Count);
            Assert.Equal(before - (300 * thickness / 2.0), Total(after), 10.0); // dung sai chập đỉnh 0,1 mm ở má cửa
            Assert.Empty(result.Loosened);

            // Mảnh không bị kéo vẫn là tường cũ, chỉ ngắn lại: giữ mặt vẽ, kiểu, cửa đứng yên.
            Wall piece = result.Updated.Values.Concat(result.Added).Single(w => w.Openings.Any(o => o.Id == "d1"));
            Assert.False(piece.IsFree);
            Assert.Equal(justification, piece.Justification);
            Assert.Equal(ring.TypeId, piece.TypeId);
            Assert.Equal(1500, piece.Path[0].X + piece.Openings[0].Station, 3);
            Assert.Empty(WallValidator.Validate(piece));
        }

        /// <summary>Phòng khép kín hai cửa, hai mảng tường; <paramref name="left"/> / <paramref name="right"/> = khoảng kéo góc trong của má trái / má phải cửa d1.</summary>
        private static (WallRegionApplyResult Result, Dictionary<WallRegionNow, string> Failed, double Before, double Asked) DragBothJambs(double left, double right, params string[] movedDoors)
        {
            Wall ring = Path("a", true, 100, 0, P(0, 0), P(5000, 0), P(5000, 4000), P(0, 4000));
            ring.Openings.Add(new WallOpening { Id = "d1", Station = 1500, Width = 900, Height = 2100 });
            ring.Openings.Add(new WallOpening { Id = "d2", Station = 5000 + 4000 + 1500, Width = 900, Height = 2100 });
            var edited = new List<WallRegionNow>();
            foreach ((int side, double x, double shift) in new[] { (0, 1050.0, left), (1, 1950.0, right) })
            {
                (WallRegionData data, List<IReadOnlyList<BulgePoint>?> current) = Draw(p => shift == 0 ? p : Move(p, x, 50, shift, 0), side, ring);
                edited.Add(new WallRegionNow(data, shift == 0 ? null : current));
            }

            double before = Total(Redraw(ring));
            double asked = before + edited.Where(r => r.Current != null)
                .Sum(r => Math.Abs(Polyline2.SignedArea(r.Current![0]!.Select(p => p.Point).ToList())) - Math.Abs(Polyline2.SignedArea(r.Data.Loops[0].ToLoop().Points)));
            var failed = new Dictionary<WallRegionNow, string>();
            WallRegionApplyResult result = WallRegionFree.Convert(edited, new Dictionary<string, Wall> { ["a"] = ring }, new List<WallType>(), (w, all) =>
            {
                WallShape shape = WallGeometry.Compute(w);
                if (!w.IsFree)
                {
                    WallFreeCut.Apply(shape, all.Where(f => f.IsFree).Select(f => (IReadOnlyList<Vector2>)WallFree.Points(f)));
                }

                return shape;
            }, movedDoors, failed);
            return (result, failed, before, asked);
        }

        [Theory]
        [InlineData(-300, 300)] // hai má kéo xiên ra xa cửa: không tường nào còn ôm cửa → cửa đứng riêng
        [InlineData(300, 0)] // kéo má trái lấn vào chỗ cửa
        [InlineData(0, -300)]
        [InlineData(300, -300)]
        public void Jambs_Dragged_Off_The_Door_Keep_The_Drawn_Shape_And_The_Door_Stands_Alone(double left, double right)
        {
            (WallRegionApplyResult result, Dictionary<WallRegionNow, string> failed, double before, double asked) = DragBothJambs(left, right);

            Assert.Empty(failed);
            Assert.Equal(new[] { "d1" }, result.Loosened);
            List<Wall> walls = result.Updated.Values.Concat(result.Added).ToList();
            Assert.DoesNotContain(walls, w => w.Openings.Any(o => o.Id == "d1"));
            Assert.Contains(walls, w => w.Openings.Any(o => o.Id == "d2"));
            Assert.Equal(walls.Count, walls.Select(w => w.Id).Distinct().Count());
            List<WallRegion> after = Redraw(walls.ToArray());
            Assert.Equal(2, after.Count);
            Assert.NotEqual(before, asked, 0);
            Assert.Equal(asked, Total(after), 30.0);
        }

        [Fact]
        public void One_Jamb_Dragged_Away_Keeps_The_Door_In_The_Other_Piece()
        {
            (WallRegionApplyResult result, Dictionary<WallRegionNow, string> failed, double _, double asked) = DragBothJambs(-300, 0);

            Assert.Empty(failed);
            Assert.Empty(result.Loosened);
            List<Wall> walls = result.Updated.Values.Concat(result.Added).ToList();
            Assert.Single(walls, w => w.Openings.Any(o => o.Id == "d1"));
            Assert.Equal(asked, Total(Redraw(walls.ToArray())), 30.0);
        }

        [Fact]
        public void Wall_Drawn_Over_The_Old_Place_Of_A_Moved_Door_Does_Not_Free_It()
        {
            // Người dùng dời cửa trong cùng lệnh: nét lấn vào chỗ cũ là bình thường, ô cửa còn trong tường để cửa kéo theo.
            (WallRegionApplyResult result, Dictionary<WallRegionNow, string> _, double _, double _) = DragBothJambs(300, 0, "d1");

            Assert.Empty(result.Loosened);
            Assert.Single(result.Updated.Values.Concat(result.Added), w => w.Openings.Any(o => o.Id == "d1"));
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
        public void Only_The_Walls_The_Window_Touched_Lose_Their_Body()
        {
            // Hai tường gặp nhau ở góc, chung một vùng gộp. Quét khung chỉ chạm tường a → b còn nguyên, kể cả đoạn góc của nó.
            Wall a = Line("a", 0, 0, 3000, 0);
            Wall b = Line("b", 3000, 0, 3000, 2000);
            var walls = new Dictionary<string, Wall> { ["a"] = a, ["b"] = b };
            WallJoinResult joins = WallJoiner.Compute(walls.Values.ToList());
            foreach (Wall wall in walls.Values)
            {
                wall.Joins = joins.Joins[wall.Id];
            }

            WallRegion corner = Assert.Single(Regions(a, b));
            WallRegionApplyResult rest = WallRegionFree.Erase(new[] { corner }, walls, new List<WallType>(), w => WallGeometry.Compute(w), (region, id) => ReferenceEquals(region, corner) && id == "a");

            Assert.False(rest.Unknown, rest.Reason);
            Assert.Equal(new[] { "a" }, rest.Removed);
            Assert.Empty(rest.Updated);

            // Không nói rõ tường nào → cả vùng như cũ.
            Assert.Equal(new[] { "a", "b" }, WallRegionFree.Erase(new[] { corner }, walls, new List<WallType>(), w => WallGeometry.Compute(w)).Removed.OrderBy(id => id));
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
        public void Region_Copied_By_Scale_Makes_Bigger_Walls_With_Their_Type()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            var walls = new Dictionary<string, Wall> { ["a"] = a };
            var types = new List<WallType>();
            Draw(p => p, a);
            WallRegionApplyResult copy = WallRegionFree.Copy(Regions(a).Single(), p => p * 2, false, new[] { "a" }, new List<string>(), walls, types, w => WallGeometry.Compute(w), 2);

            Wall bigger = Assert.Single(copy.Added);
            Assert.Equal(400, bigger.Thickness, 6);
            Assert.Equal(6000, bigger.Path[1].X, 6);
            Assert.Equal(types.Single().Id, bigger.TypeId);
            Assert.True(copy.TypesChanged);
            Assert.Equal(200, a.Thickness, 6);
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

        [Fact]
        public void Opened_Doorway_Of_A_Free_Wall_Leaves_Two_Free_Walls()
        {
            // Tường tự do vát một đầu, cửa ở giữa: bỏ cửa mà để hở → hai mảnh đúng hình cũ, không khép chỗ trống.
            Wall wall = Straight(6000, 200, WallJustification.Center);
            wall.Openings.Add(new WallOpening { Id = "d", Name = "D1", Width = 900, Height = 2200, Station = 3000 });
            WallFree.Reshape(wall, new[] { P(0, -100), P(6000, -100), P(6400, 100), P(0, 100) });

            WallRegionApplyResult result = WallRegionFree.Open(wall, "d", new List<WallType>());

            Assert.False(result.Unknown, result.Reason);
            Wall kept = Assert.Single(result.Updated).Value;
            Wall added = Assert.Single(result.Added);
            Assert.Empty(kept.Openings);
            Assert.Empty(added.Openings);
            double area = new[] { kept, added }.Sum(w => WallGeometry.Compute(w).HatchRegions.Sum(r => Math.Abs(Polyline2.SignedArea(r[0]))));
            Assert.Equal(WallGeometry.Compute(wall).HatchRegions.Sum(r => Math.Abs(Polyline2.SignedArea(r[0]))), area, 0);
        }
    }
}
