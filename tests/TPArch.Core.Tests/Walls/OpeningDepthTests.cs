using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>
    /// Chỗ cửa trong bề dày tường (10/12 — ảnh người dùng: bấm Phía mở / Giữa / Phía kia không đổi, MOVE cửa bị kéo về; "tôi cấm tool ngăn cản thao tác tự do").
    /// </summary>
    public class OpeningDepthTests
    {
        private static readonly double Quarter = Math.Tan(Math.PI / 8);

        private static BulgePoint P(double x, double y, double bulge = 0) => new BulgePoint(new Vector2(x, y), bulge);

        private static DoorSampleShape Rect(double x0, double y0, double x1, double y1) =>
            DoorSampleShape.Curve(new[] { P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1) }, true);

        /// <summary>Mẫu quét kèm khoảng trống: khuôn cách mặt tường phía mở 100, dày 60; cánh + cung từ khuôn ra phía mở.</summary>
        private static DoorSample GapSample() => DoorSamples.FromBlock(DoorViewKind.Plan, new List<DoorSampleShape>
        {
            Rect(0, -160, 50, -100),
            Rect(850, -160, 900, -100),
            DoorSampleShape.Curve(new[] { P(50, -100), P(50, 700) }, false),
            DoorSampleShape.Curve(new[] { P(850, -100, Quarter), P(50, 700) }, false),
        }, 900, 0)!;

        private static readonly DoorPlanFrame Frame = new DoorPlanFrame(Vector2.Zero, Vector2.UnitX, Vector2.UnitY, 900, 200);

        private static (double Min, double Max) Jamb(List<DoorSampleShape> shapes) =>
            (shapes[0].Points()[0].Min(p => p.Point.Y), shapes[0].Points()[0].Max(p => p.Point.Y));

        [Fact]
        public void Sample_With_A_Gap_Moves_To_Each_Placement_And_The_Leaf_Follows_The_Frame()
        {
            DoorSample sample = GapSample();
            Assert.Equal((100.0, 60.0), DoorSamples.PlanBody(DoorSamples.Fit(sample, 900, 0)));

            List<DoorSampleShape> open = DoorSamples.PlanShapes(sample, Frame, DoorDepthPlacement.Open);
            List<DoorSampleShape> center = DoorSamples.PlanShapes(sample, Frame, DoorDepthPlacement.Center);
            List<DoorSampleShape> other = DoorSamples.PlanShapes(sample, Frame, DoorDepthPlacement.Other);

            Assert.Equal(-100, Jamb(open).Max, 6); // Phía mở mặc định = đúng như mẫu (cửa đối tác đã chuẩn hóa không tự xê dịch)
            Assert.Equal(-70, Jamb(center).Max, 6); // (200 − 60) / 2
            Assert.Equal(-200, Jamb(other).Min, 6); // sát mặt kia
            Assert.Equal(-100, open[2].Points()[0][0].Point.Y, 6); // chân cánh theo khuôn
            Assert.Equal(-70, center[2].Points()[0][0].Point.Y, 6);
        }

        [Fact]
        public void Placement_Button_Drops_The_Sample_Gap_So_Open_Sits_On_The_Face()
        {
            var style = new OpeningStyle();
            style.SetSample(DoorViewKind.Plan, GapSample());

            DoorSamples.Place(style, DoorDepthPlacement.Open);

            DoorSample placed = style.Sample(DoorViewKind.Plan)!;
            Assert.Equal(DoorDepthPlacement.Open, style.DepthPlacement);
            Assert.Equal((0.0, 60.0), DoorSamples.PlanBody(DoorSamples.Fit(placed, 900, 0)));
            Assert.Equal(60, placed.Depth, 6);
            Assert.Equal(800, placed.Height, 6); // cánh 700 + 100 khoảng trống bỏ đi
            Assert.Equal(0, Jamb(DoorSamples.PlanShapes(placed, Frame, style.DepthPlacement)).Max, 6);

            DoorSamples.Place(style, DoorDepthPlacement.Other); // bấm tiếp nút khác: mẫu đã sát mặt, không dời thêm
            Assert.Equal(-200, Jamb(DoorSamples.PlanShapes(style.Sample(DoorViewKind.Plan)!, Frame, style.DepthPlacement)).Min, 6);
            Assert.Equal(0, DoorSamples.PlanBody(style.Sample(DoorViewKind.Plan)!.Shapes).Top, 6);
        }

        [Fact]
        public void Hand_Depth_Overrides_The_Placement_Button()
        {
            List<DoorSampleShape> moved = DoorSamples.PlanShapes(GapSample(), Frame, DoorDepthPlacement.Other, 30);

            Assert.Equal(-30, Jamb(moved).Max, 6);
            Assert.Equal(-90, Jamb(moved).Min, 6);
        }

        [Fact]
        public void Bedit_Read_Back_Undoes_The_Whole_Shape_Shift()
        {
            DoorSample sample = GapSample();
            List<DoorSampleShape> drawn = DoorSamples.PlanShapes(sample, Frame, DoorDepthPlacement.Center);
            double shift = DoorSamples.PlanShift(DoorSamples.Fit(sample, 900, 0), 200, DoorDepthPlacement.Center, null);

            DoorSample back = DoorSamples.FromBlock(DoorViewKind.Plan, drawn, 900, 0, shift)!;

            Assert.Equal(-30, shift, 6); // lên 30 (âm = ra phía mở): khuôn từ sâu 100 → 70
            Assert.Equal((100.0, 60.0), DoorSamples.PlanBody(DoorSamples.Fit(back, 900, 0)));
        }

        [Fact]
        public void Move_Within_The_Wall_Keeps_The_Spot_And_Far_Out_Detaches()
        {
            var door = new WallOpening { Width = 900, Style = new OpeningStyle { DepthPlacement = DoorDepthPlacement.Center } };
            door.Style.SetSample(DoorViewKind.Plan, GapSample());

            Assert.Equal((70.0, 60.0), OpeningDepth.Current(door, 200));
            Assert.True(OpeningDepth.TryMove(door, 200, -50, out double nearer));
            Assert.Equal(20, nearer, 6);
            Assert.True(OpeningDepth.TryMove(door, 200, -150, out double proud)); // lồi khỏi mặt tường 20 — vẫn giữ đúng chỗ
            Assert.Equal(-80, proud, 6);
            Assert.False(OpeningDepth.TryMove(door, 200, -300, out _)); // ra xa quá nửa bề dày → rời tường
            Assert.False(OpeningDepth.TryMove(door, 200, 400, out _));

            door.Depth = 20;
            Assert.Equal((20.0, 60.0), OpeningDepth.Current(door, 200)); // dời tay thắng nút
        }

        private static Wall MakeWall()
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(6000, 0) };
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.Height = 3000;
            return wall;
        }

        private static WallOpening Door(Wall wall)
        {
            WallOpening door = WallOpening.CreateNew();
            door.Station = 2000;
            door.Width = 900;
            door.Height = 2100;
            door.Hinge = OpeningHinge.Start;
            door.Swing = OpeningSwing.Left; // phía mở = mặt trái (y = +100)
            wall.Openings.Add(door);
            return door;
        }

        private static BimFingerprint Placed(double x, double y) => new BimFingerprint { X = x, Y = y, ScaleX = 1, ScaleY = 1 };

        private static readonly FieldChange Moved = new FieldChange { Field = ChangeFields.Position, Label = "Vị trí" };

        [Fact]
        public void Sync_Keeps_A_Sideways_Move_Inside_The_Wall()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall);

            OpeningSyncResult result = OpeningSync.Apply(wall, door, new[] { Moved }, Placed(2000, 0), Placed(2300, -60), Array.Empty<DoorType>());

            Assert.True(result.Ok);
            Assert.False(result.Detached);
            Assert.Equal(2300, door.Station, 6);
            Assert.Equal(60, door.Depth); // lùi 60 vào tường từ mặt phía mở — không kéo về
        }

        [Fact]
        public void Sync_Detaches_A_Door_Moved_Out_Of_The_Wall_Without_Changing_The_Wall()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall);

            OpeningSyncResult result = OpeningSync.Apply(wall, door, new[] { Moved }, Placed(2000, 0), Placed(2100, 800), Array.Empty<DoorType>());

            Assert.False(result.Ok);
            Assert.True(result.Detached);
            Assert.Equal(2000, door.Station, 6);
            Assert.Null(door.Depth);
            LooseDoor loose = StandingDoors.Loosen(wall, door, result.Wanted, Placed(2000, 0), Placed(2100, 800))!;
            Assert.True(loose.At.IsEqualTo(new Vector2(2100, 800), 1e-6)); // cửa tự do đứng đúng chỗ người dùng kéo tới
            Assert.Equal(0, loose.Angle, 6);
            Assert.Equal(200, loose.Door.Thickness);
        }

        [Fact]
        public void Parametric_Symbol_Moves_Whole_With_Hand_Depth_Only()
        {
            var frame = new WallPathFrame(new List<Vector2> { new Vector2(0, 0), new Vector2(6000, 0) }, false);
            Wall wall = MakeWall();
            WallOpening door = Door(wall);

            double Hinge(WallOpening d) => OpeningSymbolGeometry.Build(frame, 0, 1550, 2450, 100, -100, d, DoorSymbol.Door1).Arcs[0].Center.Y;

            Assert.Equal(100, Hinge(door), 6); // sát mặt phía mở
            door.Style.DepthPlacement = DoorDepthPlacement.Center;
            Assert.Equal(100, Hinge(door), 6); // khuôn choán đủ bề dày → nút vị trí không dời (như mẫu không còn chỗ)
            door.Depth = 60;
            Assert.Equal(40, Hinge(door), 6); // dời tay: cả ký hiệu lùi 60
            Assert.Equal((60.0, 200.0), OpeningDepth.Current(door, 200));
            Assert.Contains(OpeningSymbolGeometry.Build(frame, 0, 1550, 2450, 100, -100, door, DoorSymbol.Window).Lines, l => Math.Abs(l.Start.Y + 160) < 1e-6); // cửa sổ: mặt kia −100 → −160
            door.Swing = OpeningSwing.Right;
            Assert.Equal(-40, Hinge(door), 6); // mở sang phải: phía mở = mặt phải (y = −100)
        }

        [Fact]
        public void Dashed_Swing_Arc_Of_The_Sample_Stays_Dashed_In_The_Door_Block()
        {
            // Block đối tác có cung mở cửa nét đứt (đọc thành nét khuất) → ký hiệu mặt bằng giữ nét đứt như bảng thống kê cửa (10/12).
            var frame = new WallPathFrame(new List<Vector2> { new Vector2(0, 0), new Vector2(6000, 0) }, false);
            Wall wall = MakeWall();
            WallOpening door = Door(wall);
            door.Style.SetSample(DoorViewKind.Plan, DoorSamples.FromBlock(DoorViewKind.Plan, new List<DoorSampleShape>
            {
                Rect(0, -60, 50, 0),
                DoorSampleShape.Curve(new[] { P(50, 0), P(50, 850) }, false),
                DoorSampleShape.Curve(new[] { P(900, 0, Quarter), P(50, 850) }, false, hidden: true),
            }, 900, 0)!);

            OpeningSymbol symbol = OpeningSymbolGeometry.Build(frame, 0, 1550, 2450, 100, -100, door, DoorSymbol.Door1);
            Assert.Single(symbol.Arcs);
            Assert.Equal(new[] { 0 }, symbol.HiddenArcs);
            Assert.Empty(symbol.HiddenLines);

            OpeningLocalSymbol local = OpeningObjects.ToLocal(symbol, new Vector2(2000, 0), 0);
            Assert.Equal(new[] { 0 }, local.HiddenArcs);
            string dashed = OpeningObjects.BlockName("D1", local);
            local.HiddenArcs.Clear();
            Assert.NotEqual(dashed, OpeningObjects.BlockName("D1", local)); // nét liền / đứt khác → block khác
        }
    }
}
