using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Tường nét rời (ADR-0021, W1): gộp thân tường cùng vật liệu thành vùng + bảng cạnh → tường; hiểu lại vùng bị sửa.</summary>
    public class WallRegionTests
    {
        private static Wall Line(string id, double x0, double y0, double x1, double y1, double thickness = 200, string material = "brick")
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
            wall.MaterialId = material;
            wall.Hatch = true;
            wall.LevelId = "L1";
            return wall;
        }

        /// <summary>Trim giao như lệnh rồi gộp.</summary>
        private static List<WallRegion> Regions(params Wall[] walls)
        {
            WallJoinResult result = WallJoiner.Compute(walls);
            foreach (Wall wall in walls)
            {
                wall.Joins = result.Joins[wall.Id];
            }

            return WallRegions.Build(walls.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w))));
        }

        private static double Area(WallRegion region) =>
            Math.Abs(Polyline2.SignedArea(region.Outer.Points)) - region.Loops.Skip(1).Sum(l => Math.Abs(Polyline2.SignedArea(l.Points)));

        [Fact]
        public void Single_Wall_Is_One_Rectangle_With_Faces_And_Ends()
        {
            WallRegion region = Regions(Line("a", 0, 0, 3000, 0)).Single();

            Assert.Single(region.Loops);
            Assert.Equal(4, region.Outer.Points.Count);
            Assert.Equal(3000 * 200, Area(region), 3);
            Assert.True(Polyline2.SignedArea(region.Outer.Points) > 0); // biên ngoài ngược chiều kim đồng hồ
            Assert.Equal(new[] { "a" }, region.WallIds);
            List<string> roles = region.Outer.Sources.Select(s => WallRegionRoles.Parse(s).Role).ToList();
            Assert.Equal(1, roles.Count(r => r == WallRegionRoles.Left));
            Assert.Equal(1, roles.Count(r => r == WallRegionRoles.Right));
            Assert.Equal(2, roles.Count(r => r == WallRegionRoles.End));
        }

        [Fact]
        public void Corner_L_Merges_Into_One_Six_Sided_Region_Without_Seam()
        {
            WallRegion region = Regions(Line("a", 0, 0, 4000, 0), Line("b", 4000, 0, 4000, 3000)).Single();

            Assert.Single(region.Loops);
            // Chữ L: 6 góc + 1 đỉnh thẳng hàng ở chỗ đầu tường a nối mặt tường b (giữ để biết cạnh nào của tường nào); không có đường nối bên trong.
            Assert.Equal(7, region.Outer.Points.Count);
            Assert.Equal(new[] { "a", "b" }, region.WallIds.OrderBy(x => x));
            Assert.Equal((4100 * 200) + (2900 * 200), Area(region), 1);
        }

        [Fact]
        public void Tee_Merges_Branch_Into_Main_Wall()
        {
            WallRegion region = Regions(Line("main", 0, 0, 6000, 0), Line("branch", 3000, 0, 3000, 3000)).Single();

            Assert.Single(region.Loops);
            Assert.Equal(8, region.Outer.Points.Count); // chữ T
            // Mặt trên tường chính bị chân chữ T chia hai: hai cạnh vẫn ghi nguồn "main|left".
            Assert.Equal(2, region.Outer.Sources.Count(s => s == WallRegionRoles.Source("main", WallRegionRoles.Left)));
        }

        [Fact]
        public void Closed_Ring_Of_Four_Walls_Has_Outer_And_Hole()
        {
            WallRegion region = Regions(
                Line("s", 0, 0, 5000, 0), Line("e", 5000, 0, 5000, 4000), Line("n", 5000, 4000, 0, 4000), Line("w", 0, 4000, 0, 0)).Single();

            Assert.Equal(2, region.Loops.Count);
            Assert.True(region.Loops[1].IsHole);
            Assert.Equal(8, region.Outer.Points.Count); // 4 góc + 4 chỗ chuyển tường thẳng hàng
            Assert.Equal(4, region.Loops[1].Points.Count);
            Assert.Equal((5200 * 4200) - (4800 * 3800), Area(region), 1);
        }

        [Fact]
        public void Cross_X_Merges_Into_One_Plus_Shape()
        {
            WallRegion region = Regions(Line("h", 0, 2000, 6000, 2000), Line("v", 3000, 0, 3000, 4000)).Single();

            Assert.Single(region.Loops);
            Assert.True(region.Outer.Points.Count >= 12); // dấu cộng: 12 góc
            Assert.Equal((6000 * 200) + (4000 * 200) - (200 * 200), Area(region), 1); // ô giao tính một lần
        }

        [Fact]
        public void Curved_Wall_Stays_One_Region_With_Arc_Points()
        {
            var template = new WallTemplate
            {
                Thickness = 200,
                Justification = WallJustification.Center,
                ManualHeight = true,
                ManualHeightValue = 3000,
                Finishes = new WallFinishes(),
            };
            Wall wall = template.CreateWall(new[] { new WallVertex(0, 0, 1), new WallVertex(4000, 0, 0) }, false, NewSettings()); // nửa vòng tròn R 2000
            wall.Id = "c";
            wall.MaterialId = "brick";
            wall.LevelId = "L1";

            WallRegion region = Regions(wall).Single();

            Assert.Single(region.Loops);
            Assert.True(region.Outer.Points.Count > 10); // cung chia nhiều đoạn
            Assert.True(Math.Abs(Area(region) - (Math.PI * 2000 * 200)) < 2000); // ≈ dài cung × dày (sai số dây cung)
        }

        [Fact]
        public void Different_Materials_Stay_Separate_Regions()
        {
            List<WallRegion> regions = Regions(Line("a", 0, 0, 4000, 0, material: "brick"), Line("b", 4000, 0, 4000, 3000, material: "concrete"));

            Assert.Equal(2, regions.Count);
            Assert.All(regions, r => Assert.Single(r.WallIds));
        }

        [Fact]
        public void Door_Cuts_The_Region_In_Two()
        {
            Wall wall = Line("a", 0, 0, 5000, 0);
            wall.Openings.Add(new OpeningTemplate { DoorTypeId = "door", Width = 900, Height = 2100 }.CreateOpening(2500, OpeningHinge.Start, OpeningSwing.Left));

            List<WallRegion> regions = Regions(wall);

            Assert.Equal(2, regions.Count); // tường + ô cửa → hai vùng hai bên cửa
            Assert.Equal((5000 - 900) * 200, regions.Sum(Area), 1);
        }

        [Fact]
        public void Far_Apart_Walls_Of_Same_Material_Are_Separate()
        {
            Assert.Equal(2, Regions(Line("a", 0, 0, 3000, 0), Line("b", 0, 5000, 3000, 5000)).Count);
        }

        [Fact]
        public void Region_Key_Groups_By_Level_Material_And_Hatch()
        {
            Wall a = Line("a", 0, 0, 1000, 0);
            Wall b = Line("b", 0, 0, 1000, 0);
            Assert.Equal(WallRegions.KeyOf(a), WallRegions.KeyOf(b));
            b.LevelId = "L2";
            Assert.NotEqual(WallRegions.KeyOf(a), WallRegions.KeyOf(b));
            b.LevelId = "L1";
            b.Hatch = false;
            Assert.NotEqual(WallRegions.KeyOf(a), WallRegions.KeyOf(b));
        }

        // ---------- Hiểu lại vùng bị sửa ----------

        [Fact]
        public void Unchanged_And_Moved_Loops_Are_Recognised()
        {
            WallRegionLoop loop = Regions(Line("a", 0, 0, 3000, 0)).Single().Outer;

            Assert.True(WallRegionEdits.Interpret(loop, loop.Points).Unchanged);
            WallRegionEdit moved = WallRegionEdits.Interpret(loop, loop.Points.Select(p => p + new Vector2(500, 200)).ToList());
            Assert.True(moved.Moved);
            Assert.True(moved.Translation.DistanceTo(new Vector2(500, 200)) < 1e-9);
        }

        [Fact]
        public void Scaled_Loops_Are_Recognised_But_A_Longer_Line_Is_Not_A_Scale()
        {
            WallRegionLoop loop = Regions(Line("a", 0, 0, 3000, 0)).Single().Outer;
            Vector2 Bigger(Vector2 p) => new Vector2(-100, -100) + ((p - new Vector2(-100, -100)) * 1.5);

            WallRegionEdit scaled = WallRegionEdits.Interpret(loop, loop.Points.Select(Bigger).ToList());
            WallRegionEdit turned = WallRegionEdits.Interpret(loop, loop.Points.Select(p => WallRegionEdits.Rotate(p, 0.4) * 0.25).ToList());

            Assert.True(scaled.Moved);
            Assert.Equal(1.5, scaled.Scale, 9);
            Assert.False(scaled.Mirrored);
            Assert.True(scaled.Map(new Vector2(700, 300)).DistanceTo(Bigger(new Vector2(700, 300))) < 1e-6);
            Assert.True(turned.Moved);
            Assert.Equal(0.25, turned.Scale, 9);
            Assert.Equal(0.4, turned.Rotation, 9);

            var line = new WallRegionLoop(new List<Vector2> { new Vector2(0, 0), new Vector2(1000, 0) }, new List<string> { loop.Sources[0], loop.Sources[0] }, false, true);
            Assert.False(WallRegionEdits.Interpret(line, new List<Vector2> { new Vector2(0, 0), new Vector2(1500, 0) }).Moved); // lớp trát dài theo tường, không phải SCALE
        }

        [Fact]
        public void Dragging_A_Face_Out_Is_A_Face_Shift_Of_That_Wall()
        {
            WallRegionLoop loop = Regions(Line("a", 0, 0, 3000, 0)).Single().Outer; // mặt trái = y 100, mặt phải = y −100

            // Đối tác kéo mặt trên (y = 100) lên 50.
            List<Vector2> edited = loop.Points.Select(p => p.Y > 0 ? p + new Vector2(0, 50) : p).ToList();
            WallRegionEdit edit = WallRegionEdits.Interpret(loop, edited);

            Assert.False(edit.Unknown);
            WallRegionShift shift = edit.Shifts.Single();
            Assert.Equal("a", shift.WallId);
            Assert.Equal(WallRegionRoles.Left, shift.Role);
            Assert.Equal(50, shift.Distance, 6); // ra ngoài vùng = tường dày lên
        }

        [Fact]
        public void Dragging_An_End_Is_An_End_Shift()
        {
            WallRegionLoop loop = Regions(Line("a", 0, 0, 3000, 0)).Single().Outer;

            List<Vector2> edited = loop.Points.Select(p => p.X > 1500 ? p + new Vector2(600, 0) : p).ToList(); // kéo đầu phải dài thêm 600
            WallRegionShift shift = WallRegionEdits.Interpret(loop, edited).Shifts.Single();

            Assert.Equal(WallRegionRoles.End, shift.Role);
            Assert.Equal(600, shift.Distance, 6);
        }

        [Fact]
        public void Skewed_Or_Extra_Vertex_Is_Unknown()
        {
            WallRegionLoop loop = Regions(Line("a", 0, 0, 3000, 0)).Single().Outer;

            List<Vector2> skewed = loop.Points.ToList();
            skewed[0] = skewed[0] + new Vector2(0, 300); // một đỉnh kéo lệch → cạnh xiên
            Assert.True(WallRegionEdits.Interpret(loop, skewed).Unknown);

            List<Vector2> extra = loop.Points.ToList();
            extra.Insert(1, (extra[0] + extra[1]) / 2 + new Vector2(0, -100));
            Assert.True(WallRegionEdits.Interpret(loop, extra).Unknown);
        }

        [Fact]
        public void Source_Round_Trips()
        {
            string source = WallRegionRoles.Source("ab|c", WallRegionRoles.Right);
            Assert.Equal(("ab|c", WallRegionRoles.Right), WallRegionRoles.Parse(source));
        }
    }
}
