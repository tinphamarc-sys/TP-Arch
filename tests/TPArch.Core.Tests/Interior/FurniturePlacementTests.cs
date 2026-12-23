using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Đặt đồ tự do phần 1 (spec interior/furniture-free-place.md): áp mặt hoàn thiện, sát góc / đồ bên cạnh, giữa, thẳng tâm, lật gương, nét CAD, gõ số.</summary>
    public class FurniturePlacementTests
    {
        private const double Coat = 15;

        private static readonly FurnitureBox Basin = Box(500, 450);

        /// <summary>Phòng 4000 × 3000 (tim), tường 200 trát 15 → lòng phòng [115, 3885] × [115, 2885].</summary>
        private static FurnitureScene Room(params PlacedFurniture[] items) => new FurnitureScene(Walls().SelectMany(FurnitureFaces.FromWall), items);

        private static List<Wall> Walls()
        {
            Vector2[] c = { P(0, 0), P(4000, 0), P(4000, 3000), P(0, 3000) };
            return Enumerable.Range(0, 4).Select(i => WallOf(c[i], c[(i + 1) % 4])).ToList();
        }

        private static Wall WallOf(Vector2 a, Vector2 b, double coat = Coat)
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(new[] { a, b }, false, NewSettings());
            wall.Finishes = new WallFinishes
            {
                Left = new WallFinish(FinishType.Inner, coat, true, 0),
                Right = new WallFinish(FinishType.Inner, coat, true, 0),
            };
            return wall;
        }

        private static FurnitureBox Box(double w, double d) => new FurnitureBox(-w / 2, 0, w / 2, d, 0);

        private static PlacedFurniture Placed(FurnitureBox box, FurniturePose pose) =>
            new PlacedFurniture(box.Corners(pose), new Vector2(Math.Cos(pose.Rotation), Math.Sin(pose.Rotation)));

        private static FurnitureSnapOptions Options(double step = 0) => new FurnitureSnapOptions { Step = step };

        private static (double X0, double Y0, double X1, double Y1) Extents(FurnitureBox box, FurniturePose pose)
        {
            List<Vector2> c = box.Corners(pose);
            return (c.Min(p => p.X), c.Min(p => p.Y), c.Max(p => p.X), c.Max(p => p.Y));
        }

        [Fact]
        public void Back_Touches_Finished_Face_And_Faces_Room()
        {
            FurnitureSpot spot = FurniturePlacement.Solve(Room(), Basin, P(1500, 300), Options());

            Assert.True(spot.OnWall);
            (double x0, double y0, double x1, double y1) = Extents(Basin, spot.Pose);
            Assert.Equal(115, y0, 6); // mặt lớp vữa, không phải mặt lõi 100
            Assert.Equal(565, y1, 6);
            Assert.Equal(1250, x0, 6);
            Assert.Equal(1750, x1, 6);
            Assert.Equal(1135, spot.Span.StartClearance, 6); // tới góc phòng hoàn thiện
            Assert.Equal(2135, spot.Span.EndClearance, 6);
        }

        [Theory]
        [InlineData(1500, 2700, 180)] // tường trên
        [InlineData(300, 1500, -90)]  // tường trái
        [InlineData(3700, 1500, 90)]  // tường phải
        public void Every_Wall_Turns_The_Item_Into_The_Room(double x, double y, double degrees)
        {
            FurnitureSpot spot = FurniturePlacement.Solve(Room(), Basin, P(x, y), Options());

            Assert.True(spot.OnWall);
            Assert.Equal(1, Math.Cos(spot.Pose.Rotation - (degrees * Math.PI / 180)), 9);
            (double x0, double y0, double x1, double y1) = Extents(Basin, spot.Pose);
            Assert.True(x0 > 114.9 && y0 > 114.9 && x1 < 3885.1 && y1 < 2885.1);
        }

        [Fact]
        public void Cursor_Inside_The_Wall_Still_Faces_Out_Of_The_Wall()
        {
            FurnitureSpot spot = FurniturePlacement.Solve(Room(), Basin, P(1500, 60), Options());

            Assert.Equal(115, Extents(Basin, spot.Pose).Y0, 6);
        }

        [Fact]
        public void Stops_Flush_In_The_Corner()
        {
            FurnitureSpot spot = FurniturePlacement.Solve(Room(), Basin, P(200, 260), Options(10));
            Assert.True(spot.Flush);
            (double x0, double y0, double _, double _) = Extents(Basin, spot.Pose);
            Assert.Equal(115, x0, 6);
            Assert.Equal(115, y0, 6);
        }

        [Fact]
        public void Stops_Flush_Beside_Another_Item_And_Is_Pushed_Off_It()
        {
            FurnitureSpot first = FurniturePlacement.Solve(Room(), Basin, P(1500, 300), Options());
            FurnitureScene scene = Room(Placed(Basin, first.Pose)); // [1250, 1750]

            FurnitureSpot near = FurniturePlacement.Solve(scene, Basin, P(2030, 300), Options(10));
            Assert.True(near.Flush);
            Assert.Equal(1750, Extents(Basin, near.Pose).X0, 6);

            FurnitureSpot on = FurniturePlacement.Solve(scene, Basin, P(1700, 300), Options(10)); // con trỏ trên nửa phải món cũ
            Assert.Equal(1750, Extents(Basin, on.Pose).X0, 6);

            FurnitureSpot left = FurniturePlacement.Solve(scene, Basin, P(1300, 300), Options(10));
            Assert.Equal(1250, Extents(Basin, left.Pose).X1, 6);
        }

        [Fact]
        public void No_Room_Beside_Falls_Back_To_Overlap_And_Never_Refuses()
        {
            FurnitureBox wide = Box(3770, 600);
            FurnitureSpot first = FurniturePlacement.Solve(Room(), wide, P(2000, 300), Options());
            Assert.True(first.Fits);
            FurnitureScene scene = Room(Placed(wide, first.Pose));

            FurnitureSpot over = FurniturePlacement.Solve(scene, Basin, P(1500, 300), Options());
            Assert.True(over.Fits); // chồng lên tủ dưới
            Assert.Equal(1250, Extents(Basin, over.Pose).X0, 6);

            FurnitureSpot tooWide = FurniturePlacement.Solve(Room(), Box(5000, 600), P(2000, 300), Options());
            Assert.True(tooWide.OnWall);
            Assert.False(tooWide.Fits);
            Assert.Equal(2000, (Extents(Box(5000, 600), tooWide.Pose).X0 + Extents(Box(5000, 600), tooWide.Pose).X1) / 2, 6);
        }

        [Fact]
        public void Centers_Then_Rounds_To_Step()
        {
            FurnitureSpot middle = FurniturePlacement.Solve(Room(), Basin, P(2040, 300), Options(10));
            Assert.True(middle.Span.Centered);
            Assert.Equal(2000, middle.Pose.Position.X, 6);

            FurnitureSpot step = FurniturePlacement.Solve(Room(), Basin, P(1203, 300), Options(50));
            Assert.Equal(0, step.Span.StartClearance % 50, 6);
        }

        [Fact]
        public void Aligns_With_The_Item_On_The_Opposite_Wall()
        {
            FurnitureSpot top = FurniturePlacement.Solve(Room(), Basin, P(1200, 2700), Options());
            FurnitureScene scene = Room(Placed(Basin, top.Pose));

            FurnitureSpot spot = FurniturePlacement.Solve(scene, Basin, P(1230, 300), Options(10));
            Assert.Equal(1200, spot.Pose.Position.X, 6);
            Assert.True(spot.AlignFrom.HasValue);
        }

        [Fact]
        public void Reading_Order_Is_Left_To_Right_And_Top_To_Bottom()
        {
            FurnitureSpot bottom = FurniturePlacement.Solve(Room(), Basin, P(1000, 300), Options());
            FurnitureSpot top = FurniturePlacement.Solve(Room(), Basin, P(1000, 2700), Options());
            Assert.Equal(635, bottom.Span.StartClearance, 6);
            Assert.Equal(635, top.Span.StartClearance, 6);

            FurnitureSpot right = FurniturePlacement.Solve(Room(), Basin, P(3700, 2200), Options());
            Assert.Equal(2885 - 2450, right.Span.StartClearance, 6); // tường đứng: ô đầu = phía trên
        }

        [Fact]
        public void Typed_Clearance_Is_Exact_And_Reports_No_Fit()
        {
            FurnitureSnapOptions options = Options(10);
            FurnitureSpot spot = FurniturePlacement.Solve(Room(), Basin, P(1500, 300), options);

            FurnitureSpot typed = FurniturePlacement.AtClearance(spot, Basin, options, 333)!;
            Assert.Equal(448, Extents(Basin, typed.Pose).X0, 6);
            Assert.Equal(115, Extents(Basin, typed.Pose).Y0, 6);
            Assert.Null(FurniturePlacement.AtClearance(spot, Basin, options, 3500));
        }

        [Fact]
        public void Mirror_Keeps_Footprint()
        {
            var skew = new FurnitureBox(-100, 0, 700, 450, 0); // điểm chèn lệch
            FurnitureSnapOptions plain = Options(), mirrored = Options();
            mirrored.Mirrored = true;
            FurnitureSpot a = FurniturePlacement.Solve(Room(), skew, P(1500, 300), plain);
            FurnitureSpot b = FurniturePlacement.Solve(Room(), skew, P(1500, 300), mirrored);

            (double, double, double, double) ea = Extents(skew, a.Pose), eb = Extents(skew, b.Pose);
            Assert.Equal(ea.Item1, eb.Item1, 6);
            Assert.Equal(ea.Item2, eb.Item2, 6);
            Assert.Equal(ea.Item3, eb.Item3, 6);
            Assert.Equal(a.Pose.Map(new Vector2(-100, 0)).X, b.Pose.Map(new Vector2(700, 0)).X, 6); // đầu trái thành đầu phải
        }

        [Fact]
        public void Quarter_Turn_Puts_Another_Side_Against_The_Wall()
        {
            FurnitureSnapOptions options = Options();
            options.WallTurn = 1;
            FurnitureSpot spot = FurniturePlacement.Solve(Room(), Basin, P(1500, 300), options);

            (double x0, double y0, double x1, double y1) = Extents(Basin, spot.Pose);
            Assert.Equal(115, y0, 6);
            Assert.Equal(450, x1 - x0, 6);
            Assert.Equal(500, y1 - y0, 6);
            Assert.True(spot.Sideways);
        }

        [Fact]
        public void Free_Spot_Follows_Cursor_By_Center_With_Chosen_Angle()
        {
            FurnitureSnapOptions options = Options();
            options.FreeRotation = Math.PI / 2;
            FurnitureSpot far = FurniturePlacement.Solve(Room(), Basin, P(2000, 1500), options);
            Assert.False(far.OnWall);
            (double x0, double y0, double x1, double y1) = Extents(Basin, far.Pose);
            Assert.Equal(2000, (x0 + x1) / 2, 6);
            Assert.Equal(1500, (y0 + y1) / 2, 6);
            Assert.Equal(450, x1 - x0, 6);
            Assert.Equal(500, far.Span.End - far.Span.Start, 6);

            options.SnapToWall = false;
            Assert.False(FurniturePlacement.Solve(Room(), Basin, P(1500, 200), options).OnWall);
            Assert.False(FurniturePlacement.Solve(new FurnitureScene(null, null), Basin, P(0, 0), Options()).OnWall); // bản vẽ trống
        }

        [Fact]
        public void Outer_Corner_Reaches_The_Real_Corner_And_Collinear_Walls_Join()
        {
            FurnitureSpot outside = FurniturePlacement.Solve(Room(), Basin, P(150, -300), Options());
            Assert.Equal(-115, Extents(Basin, outside.Pose).Y1, 6);
            Assert.Equal(-115, Extents(Basin, outside.Pose).X0, 6); // sát góc ngoài thật

            var scene = new FurnitureScene(new[] { WallOf(P(0, 0), P(2000, 0)), WallOf(P(2000, 0), P(5000, 0)) }.SelectMany(FurnitureFaces.FromWall), null);
            FurnitureSpot joined = FurniturePlacement.Solve(scene, Basin, P(1900, 300), Options());
            Assert.Equal(5000, joined.Span.Upper - joined.Span.Lower, 6);
        }

        [Fact]
        public void Cad_Lines_Work_Like_A_Wall_And_Cross_Walls_Stop_The_Item()
        {
            RawSegment Raw(double x0, double y0, double x1, double y1, int i) => new RawSegment(new Segment2(P(x0, y0), P(x1, y1)), i, true);
            var raw = new RawWallIndex(new[]
            {
                Raw(0, 0, 6000, 0, 0), Raw(0, -200, 6000, -200, 1),        // tường ngang, mặt trong y = 0
                Raw(3000, 0, 3000, 2500, 2), Raw(3100, 0, 3100, 2500, 3), // vách ngang chắn ở x = 3000
                Raw(1000, -500, 1000, 2500, 4),                            // nét trục lẻ — không chắn
            });
            var scene = new FurnitureScene(null, null, raw);

            FurnitureSpot spot = FurniturePlacement.Solve(scene, Basin, P(2000, 200), Options());
            Assert.True(spot.OnWall);
            Assert.Equal(0, Extents(Basin, spot.Pose).Y0, 6);
            Assert.Equal(0, spot.Span.Lower, 6);
            Assert.Equal(3000, spot.Span.Upper, 6);

            FurnitureSpot corner = FurniturePlacement.Solve(scene, Basin, P(2720, 200), Options());
            Assert.Equal(3000, Extents(Basin, corner.Pose).X1, 6);
        }

        [Fact]
        public void Column_Outline_Faces_Point_Outwards_Both_Windings()
        {
            Vector2[] box = { P(0, 0), P(300, 0), P(300, 300), P(0, 300) };
            foreach (IEnumerable<Vector2> loop in new IEnumerable<Vector2>[] { box, Enumerable.Reverse(box) })
            {
                Assert.All(FurnitureFaces.FromOutline(loop.ToList(), 300), f => Assert.True(f.Normal.Dot(f.Line.PointAt(0.5) - P(150, 150)) > 0));
            }
        }

        [Fact]
        public void Dims_Around_Selected_Item_In_Tab_Order()
        {
            FurnitureSpot spot = FurniturePlacement.Solve(Room(), Basin, P(1500, 300), Options());
            List<(TempDim Dim, Vector2 Direction)> dims = FurnitureDims.Around(Room(), Basin.Corners(spot.Pose));

            Assert.Equal(new[] { 1135.0, 2135.0, 2885.0 - 565.0 }, dims.Select(d => d.Dim.Value).ToArray()); // trái, phải, trên; lưng đang chạm → không hiện
            Assert.Equal(-1, dims[0].Direction.X, 9);

            FurnitureScene withItem = Room(Placed(Basin, FurniturePlacement.Solve(Room(), Basin, P(2500, 300), Options()).Pose));
            Assert.Equal(500, FurnitureDims.Around(withItem, Basin.Corners(spot.Pose))[1].Dim.Value, 6); // tới đồ bên cạnh
        }

        [Fact]
        public void Resize_Keeps_The_Touching_Side()
        {
            FurnitureBox before = Box(500, 450), after = Box(700, 450);
            Assert.Equal(100, FurnitureDims.ResizeShift(before, after, true, false, true, false).X, 6);
            Assert.Equal(-100, FurnitureDims.ResizeShift(before, after, false, true, true, false).X, 6);
            Assert.Equal(0, FurnitureDims.ResizeShift(before, after, false, false, true, false).X, 6);
            Assert.Equal(-50, FurnitureDims.ResizeShift(before, Box(500, 500), false, false, false, true).Y, 6);
        }

        [Fact]
        public void Box_Of_Builtin_Shapes_Includes_Chairs_And_Keeps_Wall_Line()
        {
            FurnitureBox dining = FurnitureBox.Of(FurnitureRules.Shape("dining6", 1600, 900));
            Assert.Equal(0, dining.Base, 6);
            Assert.Equal(200, dining.Y0, 6);
            Assert.Equal(1900, dining.Y1, 6);
        }

        [Fact]
        public void Mirror_Above_Basin_Lines_Up_And_Is_Not_Pushed_Aside()
        {
            FurnitureScene room = Room(new PlacedFurniture(Basin.Corners(new FurniturePose(P(1500, 115), 0, false)), Vector2.UnitX, 670, 850));
            FurnitureSnapOptions options = Options(10);
            (options.Bottom, options.Top) = (1050, 1950);

            FurnitureSpot spot = FurniturePlacement.Solve(room, Box(700, 40), P(1540, 200), options);

            Assert.Equal(1500, spot.Pose.Position.X, 6); // thẳng tim lavabo
            Assert.Equal(1500, spot.AlignFrom!.Value.X, 6);
            Assert.False(spot.Flush);

            (options.Bottom, options.Top) = (0, 850); // cùng độ cao → đứng cạnh, không chồng
            FurnitureSpot beside = FurniturePlacement.Solve(room, Box(700, 40), P(1540, 200), options);
            Assert.True(beside.Pose.Position.X >= 1750 + 350 - 1e-6);
        }

        [Fact]
        public void Toilet_Axis_Snaps_To_Distance_From_Side_Wall_Only()
        {
            FurnitureSnapOptions options = Options(10);
            options.Middle = 400;
            FurnitureSpot spot = FurniturePlacement.Solve(Room(), Box(400, 700), P(560, 300), options);
            Assert.True(spot.MiddleSnapped);
            Assert.Equal(515, spot.Pose.Position.X, 6); // 115 + 400

            Assert.True(FurniturePlacement.Solve(Room(), Box(400, 700), P(340, 300), options).Flush); // sát hẳn góc vẫn được

            // Biên là món khác, không phải tường → không ép 400.
            FurnitureScene room = Room(new PlacedFurniture(Basin.Corners(new FurniturePose(P(1500, 115), 0, false)), Vector2.UnitX));
            Assert.False(FurniturePlacement.Solve(room, Box(400, 700), P(2180, 300), options).MiddleSnapped);
        }

        [Fact]
        public void Front_Room_Stops_At_Opposite_Item_Of_Same_Height()
        {
            FurnitureBox box = Box(400, 700);
            var pose = new FurniturePose(P(1500, 115), 0, false);
            Assert.Equal(600, FurniturePlacement.FrontRoom(Room(), box, pose, 600), 6);

            PlacedFurniture Tub(double bottom, double top) => new PlacedFurniture(new[] { P(1000, 1215), P(2000, 1215), P(2000, 1900), P(1000, 1900) }, Vector2.UnitX, bottom, top);
            Assert.Equal(400, FurniturePlacement.FrontRoom(Room(Tub(0, 500)), box, pose, 600, 0, 750), 6);
            Assert.Equal(600, FurniturePlacement.FrontRoom(Room(Tub(1500, 2000)), box, pose, 600, 0, 750), 6); // tủ treo trên cao
            Assert.Equal(400, FurniturePlacement.FrontRoom(Room(Tub(0, 500)), box, new FurniturePose(P(1500, 115), 0, true), 600, 0, 750), 6); // lật gương
        }
    }
}
