using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Tường nét rời W4 (ADR-0021): vùng gộp bị kéo grip / STRETCH / MOVE / ROTATE bằng lệnh AutoCAD → tường BIM theo hình mới.</summary>
    public class WallRegionApplyTests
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
            wall.MaterialId = "brick";
            wall.Hatch = true;
            wall.LevelId = "L1";
            return wall;
        }

        /// <summary>Vùng như tool vẽ + polyline từng vòng như trên bản vẽ (đã qua <paramref name="edit"/>).</summary>
        private static (WallRegionData Data, List<IReadOnlyList<BulgePoint>?> Current) Draw(Func<Vector2, Vector2> edit, params Wall[] walls)
        {
            WallJoinResult joins = WallJoiner.Compute(walls);
            foreach (Wall wall in walls)
            {
                wall.Joins = joins.Joins[wall.Id];
            }

            WallRegion region = WallRegions.Build(walls.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w))))
                .OrderBy(r => r.Outer.Points.Min(p => p.X)).First(); // cửa chia thân tường thành nhiều vùng → lấy vùng bên trái
            WallRegionData data = WallRegionData.From(region, "L1");
            var current = new List<IReadOnlyList<BulgePoint>?>();
            foreach (WallRegionLoop loop in region.Loops)
            {
                WallRegionLoop drawn = WallRegionEdits.Drawn(loop, out List<double> bulges);
                current.Add(drawn.Points.Select((p, i) => new BulgePoint(edit(p), bulges[i])).ToList());
            }

            return (data, current);
        }

        private static WallRegionApplyResult Apply((WallRegionData Data, List<IReadOnlyList<BulgePoint>?> Current) drawn, params Wall[] walls) =>
            WallRegionApply.Apply(drawn.Data, drawn.Current, walls.ToDictionary(w => w.Id), Array.Empty<WallType>());

        [Fact]
        public void Unchanged_Region_Does_Nothing()
        {
            Wall a = Line("a", 0, 0, 3000, 0);

            WallRegionApplyResult result = Apply(Draw(p => p, a), a);

            Assert.True(result.Unchanged);
            Assert.Empty(result.Updated);
        }

        [Fact]
        public void Moving_The_Region_Moves_Its_Walls()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            Wall b = Line("b", 3000, 0, 3000, 2000);

            WallRegionApplyResult result = Apply(Draw(p => p + P(500, 700), a, b), a, b);

            Assert.False(result.Unknown, result.Reason);
            Assert.Equal(2, result.Updated.Count);
            Assert.Equal(500, result.Updated["a"].Path[0].X, 6);
            Assert.Equal(700, result.Updated["a"].Path[0].Y, 6);
            Assert.Equal(3500, result.Updated["b"].Path[1].X, 6);
            Assert.Equal(0, a.Path[0].X, 6); // tường gốc không đổi (kết quả là bản sao)
        }

        [Fact]
        public void Rotating_The_Region_Rotates_Its_Walls()
        {
            Wall a = Line("a", 0, 0, 3000, 0);

            WallRegionApplyResult result = Apply(Draw(p => P(-p.Y, p.X), a), a); // ROTATE 90° quanh gốc

            Assert.False(result.Unknown, result.Reason);
            WallVertex end = result.Updated["a"].Path[1];
            Assert.Equal(0, end.X, 6);
            Assert.Equal(3000, end.Y, 6);
        }

        [Fact]
        public void Scaling_The_Region_Scales_Its_Walls_And_Their_Doors()
        {
            Wall a = Line("a", 0, 0, 6000, 0);
            Wall b = Line("b", 6000, 0, 6000, 4000);
            a.Finishes.Left = new WallFinish(FinishType.Inner, 20, true, 0);
            b.Openings.Add(new WallOpening { Id = "d", Station = 2000, Width = 900, Height = 2100, SillHeight = 300, Depth = 40 });
            var types = new List<WallType>();
            Vector2 Bigger(Vector2 p) => P(-100, -100) + ((p - P(-100, -100)) * 1.5);
            (WallRegionData data, List<IReadOnlyList<BulgePoint>?> current) = Draw(Bigger, a, b); // mảnh bên trái cửa: trọn tường a + đoạn đầu tường b

            WallRegionApplyResult partly = WallRegionApply.Apply(data, current, new[] { a, b }.ToDictionary(w => w.Id), types, new[] { "b" }, types);
            WallRegionApplyResult result = WallRegionApply.Apply(data, current, new[] { a, b }.ToDictionary(w => w.Id), types, null, types);

            Assert.True(partly.Unknown); // tường b còn mảnh bên kia cửa chưa phóng theo
            Assert.False(result.Unknown, result.Reason);
            Wall wall = result.Updated["a"];
            Assert.Equal(300, wall.Thickness, 6);
            Assert.Equal(30, wall.Finishes.Left.Thickness, 6);
            Assert.Equal(3000, wall.Height, 6); // số đo đứng giữ
            Assert.Equal(50, wall.Path[0].X, 6);
            Assert.Equal(9050, wall.Path[1].X, 6);
            WallOpening door = result.Updated["b"].Openings[0];
            Assert.Equal(3000, door.Station, 6);
            Assert.Equal(1350, door.Width, 6);
            Assert.Equal(60, door.Depth!.Value, 6);
            Assert.Equal((2100.0, 300.0), (door.Height, door.SillHeight));
            Assert.True(result.TypesChanged);
            Assert.All(result.Updated.Values, w => Assert.Contains(types, t => t.Id == w.TypeId && t.Thickness == 300));
            Assert.Equal(200, a.Thickness, 6);
        }

        [Fact]
        public void Dragging_One_Face_Changes_Thickness_Keeping_The_Other_Face()
        {
            Wall a = Line("a", 0, 0, 3000, 0); // mặt trái y = 100, mặt phải y = −100

            WallRegionApplyResult result = Apply(Draw(p => p.Y > 0 ? p + P(0, 50) : p, a), a);

            Assert.False(result.Unknown, result.Reason);
            Wall wall = result.Updated["a"];
            Assert.Equal(250, wall.Thickness, 6);
            Assert.Equal(150, wall.LeftFaceOffset, 6);
            Assert.Equal(-100, wall.LeftFaceOffset - wall.Thickness, 6);
            Assert.Contains(result.Notes, n => n.Contains("chưa có kiểu dày 250"));
        }

        [Fact]
        public void Thicker_Wall_Takes_The_Matching_Type()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            var t250 = new WallType { Id = "t250", Code = "T250", MaterialId = "brick", Thickness = 250 };

            (WallRegionData data, List<IReadOnlyList<BulgePoint>?> current) = Draw(p => p.Y > 0 ? p + P(0, 50) : p, a);
            WallRegionApplyResult result = WallRegionApply.Apply(data, current, new Dictionary<string, Wall> { ["a"] = a }, new[] { t250 });

            Assert.Equal("t250", result.Updated["a"].TypeId);
        }

        [Fact]
        public void Dragging_Both_Faces_Moves_The_Wall_Sideways()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            string type = a.TypeId;

            WallRegionApplyResult result = Apply(Draw(p => p.Y > 0 || p.Y < 0 ? p + P(0, 300) : p, a), a); // STRETCH chọn cả tường, kéo lên 300

            Assert.False(result.Unknown, result.Reason);
            Wall wall = result.Updated["a"];
            Assert.Equal(200, wall.Thickness, 6); // mọi đỉnh dời cùng nhau = dời cả tường
            Assert.Equal(300, wall.Path[0].Y, 6);
            Assert.Equal(type, wall.TypeId);
        }

        [Fact]
        public void Dragging_An_End_Lengthens_The_Wall_At_That_End()
        {
            Wall a = Line("a", 0, 0, 3000, 0);

            WallRegionApplyResult right = Apply(Draw(p => p.X > 1500 ? p + P(600, 0) : p, a), a);
            Assert.False(right.Unknown, right.Reason);
            Assert.Equal(3600, right.Updated["a"].Path[1].X, 6);
            Assert.Equal(0, right.Updated["a"].Path[0].X, 6);

            WallRegionApplyResult left = Apply(Draw(p => p.X < 1500 ? p + P(400, 0) : p, a), a); // đầu trái kéo vào 400 = ngắn lại
            Assert.False(left.Unknown, left.Reason);
            Assert.Equal(400, left.Updated["a"].Path[0].X, 6);
        }

        [Fact]
        public void Lengthening_At_The_Start_Keeps_Doors_In_Place()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            a.Openings.Add(new WallOpening { Id = "d1", Station = 1500, Width = 900, Height = 2100 });

            WallRegionApplyResult result = Apply(Draw(p => p.X < 0.5 ? p + P(-500, 0) : p, a), a);

            Assert.False(result.Unknown, result.Reason);
            Assert.Equal(-500, result.Updated["a"].Path[0].X, 6);
            Assert.Equal(2000, result.Updated["a"].Openings.Single().Station, 6); // cửa vẫn ở x = 1500
        }

        [Fact]
        public void Only_The_Edited_Wall_Of_A_Corner_Changes()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            Wall b = Line("b", 3000, 0, 3000, 2000);

            WallRegionApplyResult result = Apply(Draw(p => p.Y < -50 ? p + P(0, -100) : p, a, b), a, b); // mặt dưới tường a kéo xuống 100

            Assert.False(result.Unknown, result.Reason);
            Assert.Equal(new[] { "a" }, result.Updated.Keys.ToArray());
            Assert.Equal(300, result.Updated["a"].Thickness, 6);
        }

        [Fact]
        public void Stretching_One_Wall_Of_A_Corner_Sideways_Moves_It_And_Keeps_The_Corner()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            Wall b = Line("b", 3000, 0, 3000, 2000);

            // STRETCH khung chọn quanh tường b (x > 2800), kéo sang phải 300: đầu tường a ở góc (chạy tới mép ngoài b) dài theo.
            WallRegionApplyResult result = Apply(Draw(p => p.X > 2800 ? p + P(300, 0) : p, a, b), a, b);

            Assert.False(result.Unknown, result.Reason);
            Assert.Equal(3300, result.Updated["a"].Path[1].X, 6); // a vẫn tới tim mới của b
            Assert.Equal(0, result.Updated["a"].Path[0].X, 6);
            Wall wall = result.Updated["b"];
            Assert.Equal(200, wall.Thickness, 6);
            Assert.Equal(-300, wall.CenterOffset, 6); // b đi từ dưới lên: bên phải = +x
        }

        [Fact]
        public void Dragging_Part_Of_A_Face_Split_By_A_Tee_Is_Unknown()
        {
            Wall a = Line("a", 0, 0, 4000, 0);
            Wall b = Line("b", 2000, 100, 2000, 2000); // chữ T: b chia mặt trên của a làm hai đoạn

            // Kéo lên 50 chỉ đoạn mặt trên bên trái (x < 1500).
            WallRegionApplyResult result = Apply(Draw(p => p.Y > 50 && p.Y < 150 && p.X < 1500 ? p + P(0, 50) : p, a, b), a, b);

            Assert.True(result.Unknown);
            Assert.Empty(result.Updated);
        }

        [Fact]
        public void Wall_With_Other_Untouched_Pieces_Is_Not_Moved_Or_Thickened()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            var shared = new[] { "a" }; // cửa chia a thành hai vùng, vùng kia không sửa

            (WallRegionData data, List<IReadOnlyList<BulgePoint>?> moved) = Draw(p => p + P(500, 0), a);
            Assert.True(WallRegionApply.Apply(data, moved, new Dictionary<string, Wall> { ["a"] = a }, null, shared).Unknown);

            (data, List<IReadOnlyList<BulgePoint>?> face) = Draw(p => p.Y > 0 ? p + P(0, 50) : p, a);
            Assert.True(WallRegionApply.Apply(data, face, new Dictionary<string, Wall> { ["a"] = a }, null, shared).Unknown);

            (data, List<IReadOnlyList<BulgePoint>?> end) = Draw(p => p.X > 1500 ? p + P(600, 0) : p, a);
            WallRegionApplyResult longer = WallRegionApply.Apply(data, end, new Dictionary<string, Wall> { ["a"] = a }, null, shared);
            Assert.False(longer.Unknown, longer.Reason); // kéo đầu tường vẫn được
            Assert.Equal(3600, longer.Updated["a"].Path[1].X, 6);
        }

        [Fact]
        public void Skewed_Edit_Is_Unknown_And_Changes_Nothing()
        {
            Wall a = Line("a", 0, 0, 3000, 0);
            bool first = true;

            WallRegionApplyResult result = Apply(Draw(p =>
            {
                if (first)
                {
                    first = false;
                    return p + P(0, 300); // một đỉnh kéo lệch
                }

                return p;
            }, a), a);

            Assert.True(result.Unknown);
            Assert.Empty(result.Updated);
        }

        [Fact]
        public void Faces_Pushed_Through_Each_Other_Is_Unknown()
        {
            Wall a = Line("a", 0, 0, 3000, 0);

            WallRegionApplyResult result = Apply(Draw(p => p.Y > 0 ? p + P(0, -250) : p, a), a);

            Assert.True(result.Unknown);
        }

        [Fact]
        public void Curved_Region_Moves_But_Curve_Edit_Is_Unknown()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, ManualHeight = true, ManualHeightValue = 3000, Finishes = new WallFinishes() };
            Wall arc = template.CreateWall(new[] { new WallVertex(0, 0, 1), new WallVertex(4000, 0, 0) }, false, NewSettings());
            arc.Id = "c";
            arc.Name = "C";
            arc.MaterialId = "brick";
            arc.Hatch = true;
            arc.LevelId = "L1";

            WallRegionApplyResult moved = Apply(Draw(p => p + P(1000, 0), arc), arc);
            Assert.False(moved.Unknown, moved.Reason);
            Assert.Equal(1000, moved.Updated["c"].Path[0].X, 6);

            (WallRegionData data, List<IReadOnlyList<BulgePoint>?> current) = Draw(p => p, arc);
            List<BulgePoint> outer = current[0]!.ToList();
            outer[0] = new BulgePoint(outer[0].Point, outer[0].Bulge * 1.2); // kéo grip giữa cung
            current[0] = outer;
            Assert.True(WallRegionApply.Apply(data, current, new Dictionary<string, Wall> { ["c"] = arc }, null).Unknown);
        }

        [Fact]
        public void Same_Result_Ignores_Floating_Noise_But_Not_Real_Differences()
        {
            Wall a = Line("a", 0, 0, 5000, 0);
            Wall noisy = Line("a", 0, 0, 5000, 0);
            noisy.Path[1] = new WallVertex(5000.0000001, 1e-9, 0);
            Wall longer = Line("a", 0, 0, 5000, 0);
            longer.Path[1] = new WallVertex(5000.5, 0, 0);
            Wall renamed = Line("a", 0, 0, 5000, 0);
            renamed.Name = "B";

            Assert.True(WallRegionApply.SameResult(a, noisy));
            a.TypeId = noisy.TypeId = "7f3c5e412a-9e999"; // mẩu "5e412" / "9e999" trong mã: giống nhau → không đọc thành số (tràn số trên net48)
            Assert.True(WallRegionApply.SameResult(a, noisy));
            Assert.False(WallRegionApply.SameResult(a, longer));
            Assert.False(WallRegionApply.SameResult(a, renamed));
        }

        [Fact]
        public void Two_Pieces_Of_A_Wall_Moved_Together_Give_The_Same_Wall()
        {
            // Cửa chia tường thành hai vùng; dời CẢ HAI vùng 500 → mỗi vùng tự tính, kết quả phải khớp nhau (không báo "sửa khác nhau").
            Wall wall = Line("a", 0, 0, 6000, 0);
            wall.Openings.Add(new WallOpening { Id = "d1", Station = 3000, Width = 900, Height = 2100 });
            Func<Vector2, Vector2> move = p => p + new Vector2(500.0000000001, 0);
            WallJoinResult joins = WallJoiner.Compute(new[] { wall });
            wall.Joins = joins.Joins[wall.Id];
            List<WallRegion> regions = WallRegions.Build(new[] { WallRegions.PieceOf(wall, WallGeometry.Compute(wall)) }).ToList();
            Assert.Equal(2, regions.Count);

            var results = regions.Select(region =>
            {
                var current = region.Loops.Select(loop =>
                {
                    WallRegionLoop drawn = WallRegionEdits.Drawn(loop, out List<double> bulges);
                    return (IReadOnlyList<BulgePoint>?)drawn.Points.Select((p, i) => new BulgePoint(move(p), bulges[i])).ToList();
                }).ToList();
                return WallRegionApply.Apply(WallRegionData.From(region, "L1"), current, new Dictionary<string, Wall> { ["a"] = wall }, null);
            }).ToList();

            Assert.All(results, r => Assert.False(r.Unknown, r.Reason));
            Assert.True(WallRegionApply.SameResult(results[0].Updated["a"], results[1].Updated["a"]));
            Assert.Equal(500, results[0].Updated["a"].Path[0].X, 3);
        }

        [Fact]
        public void Dragging_An_End_Onto_The_Start_Of_The_Same_Wall_Closes_It()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, ManualHeight = true, ManualHeightValue = 3000, Finishes = new WallFinishes() };
            Wall a = template.CreateWall(new[] { P(0, 0), P(5000, 0), P(5000, 4000), P(0, 4000), P(0, 1500) }, false, NewSettings());
            a.Id = "a";
            a.LevelId = "L1";

            // Kéo mép đầu tường (y = 1500) xuống chạm tường dưới: y = 0
            WallRegionApplyResult result = Apply(Draw(p => Math.Abs(p.Y - 1500) < 1 ? P(p.X, 0) : p, a), a);

            Assert.False(result.Unknown, result.Reason);
            Assert.True(result.Updated["a"].Closed);
            Assert.Equal(4, result.Updated["a"].Path.Count);
        }
    }
}
