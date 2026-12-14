using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>
    /// Kéo cửa từ ô mẫu trên mini panel ra bản vẽ (14/12 — spec walls/door-views.md "Kéo cửa từ ô mẫu"): cửa cùng mã (mặt bằng / mặt đứng / mặt cắt), và sửa block ký hiệu cửa bằng
    /// BEDIT → đọc ngược thành mẫu mặt bằng của mã.
    /// </summary>
    public class FreeDoorDragTests
    {
        private static readonly double Quarter = Math.Tan(Math.PI / 8);

        private static BulgePoint P(double x, double y, double bulge = 0) => new BulgePoint(new Vector2(x, y), bulge);

        /// <summary>Mẫu mặt bằng cửa đi 800: khuôn hai má trong tường (sâu 100), cánh mở 90° ở bản lề, cung tâm bản lề.</summary>
        private static DoorSample PlanSample() => DoorSamples.FromBlock(DoorViewKind.Plan, new List<DoorSampleShape>
        {
            DoorSampleShape.Curve(new[] { P(0, -100), P(50, -100), P(50, 0), P(0, 0) }, true),
            DoorSampleShape.Curve(new[] { P(750, -100), P(800, -100), P(800, 0), P(750, 0) }, true),
            DoorSampleShape.Curve(new[] { P(0, 0), P(40, 0), P(40, 800), P(0, 800) }, true),
            DoorSampleShape.Curve(new[] { P(800, 0, Quarter), P(0, 800) }, false),
        }, 800, 0)!;

        private static (Wall Wall, WallOpening Door) WallWithDoor(double angle, string hinge, string swing, DoorSample? sample, string placement = DoorDepthPlacement.Open)
        {
            Wall wall = Wall.CreateNew();
            var u = new Vector2(Math.Cos(angle), Math.Sin(angle));
            Vector2 a = new Vector2(1000, 2000), b = a + (u * 5000);
            wall.Path = new List<WallVertex> { new WallVertex(a.X, a.Y), new WallVertex(b.X, b.Y) };
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.Height = 3000;
            WallOpening door = WallOpening.CreateNew();
            door.Station = 2000;
            door.Width = 800;
            door.Height = 2100;
            door.Hinge = hinge;
            door.Swing = swing;
            if (sample != null)
            {
                door.Style.SetSample(DoorViewKind.Plan, sample);
                door.Style.DepthPlacement = placement;
            }

            wall.Openings.Add(door);
            return (wall, door);
        }

        /// <summary>Nét block ký hiệu cửa (toạ độ block) như lớp vẽ tạo: đoạn thẳng + cung → hình đọc ngược (như <c>DoorSampleReader</c>).</summary>
        private static List<DoorSampleShape> BlockShapes(OpeningLocalSymbol local)
        {
            var shapes = local.Lines.Select(l => DoorSampleShape.Curve(new[] { new BulgePoint(l.Start, 0), new BulgePoint(l.End, 0) }, false)).ToList();
            foreach (ArcData arc in local.Arcs)
            {
                Vector2 Point(double t) => arc.Center + new Vector2(Math.Cos(t) * arc.Radius, Math.Sin(t) * arc.Radius);
                double sweep = arc.EndAngle - arc.StartAngle;
                while (sweep <= 0)
                {
                    sweep += Math.PI * 2;
                }

                shapes.Add(DoorSampleShape.Curve(new[] { new BulgePoint(Point(arc.StartAngle), Math.Tan(sweep / 4)), new BulgePoint(Point(arc.StartAngle + sweep), 0) }, false));
            }

            return shapes;
        }

        private static OpeningLocalSymbol LocalOf(Wall wall, WallOpening door)
        {
            OpeningSymbol symbol = WallGeometry.Compute(wall, _ => DoorSymbol.Door1).Symbols.Single();
            (Vector2 point, double angle) = OpeningObjects.Anchor(wall, door)!.Value;
            return OpeningObjects.ToLocal(symbol, point, angle);
        }

        [Fact]
        public void DragCopy_Keeps_Code_And_Size_With_New_Id_And_View()
        {
            (Wall _, WallOpening source) = WallWithDoor(0, OpeningHinge.End, OpeningSwing.Right, PlanSample());
            source.TypeId = "type-d1";

            FreeDoor plan = FreeDoors.DragCopy(source, 220, DoorViewKind.Plan);
            FreeDoor elevation = FreeDoors.DragCopy(source, 0, DoorViewKind.Elevation);

            Assert.NotEqual(source.Id, plan.Opening.Id);
            Assert.NotEqual(plan.Opening.Id, elevation.Opening.Id);
            Assert.Equal("type-d1", plan.Opening.TypeId); // vẫn là cửa của mã đó (Đồng bộ theo kiểu)
            Assert.Equal(800, plan.Opening.Width);
            Assert.Equal(OpeningHinge.End, plan.Opening.Hinge);
            Assert.Equal(0, plan.Opening.Station);
            Assert.Equal(220, plan.Thickness);
            Assert.Equal(FreeDoors.DefaultThickness, elevation.Thickness);
            Assert.True(FreeDoors.IsPlan(plan));
            Assert.Equal(string.Empty, plan.View);
            Assert.False(FreeDoors.IsPlan(elevation));
            Assert.Equal(DoorViewKind.Section, FreeDoors.ViewOf(FreeDoors.DragCopy(source, 0, DoorViewKind.Section)));
            Assert.Equal(DoorViewKind.Plan, FreeDoors.ViewOf(FreeDoors.DragCopy(source, 0, "xx")));
            Assert.NotSame(source.Style, plan.Opening.Style); // sửa mẫu cửa mới không đụng cửa gốc
        }

        [Fact]
        public void View_Survives_Json_And_Old_Data_Is_Plan()
        {
            (Wall _, WallOpening source) = WallWithDoor(0, OpeningHinge.Start, OpeningSwing.Left, null);
            FreeDoor section = FreeDoors.DragCopy(source, 200, DoorViewKind.Section);

            FreeDoor back = FreeDoorStorage.Serializer.Unwrap(FreeDoorStorage.Serializer.Wrap(section));
            Assert.Equal(DoorViewKind.Section, back.View);

            FreeDoor plan = FreeDoors.DragCopy(source, 200, DoorViewKind.Plan);
            string old = JsonCodec.Serialize(plan).Replace(",\"view\":\"\"", string.Empty); // dữ liệu cửa tự do trước 14/12 không có trường này
            Assert.DoesNotContain("view", old);
            Assert.True(FreeDoors.IsPlan(JsonCodec.Deserialize<FreeDoor>(old)));
        }

        [Theory]
        [InlineData(0, OpeningHinge.Start, OpeningSwing.Left, DoorDepthPlacement.Open)]
        [InlineData(0.5, OpeningHinge.End, OpeningSwing.Left, DoorDepthPlacement.Center)]
        [InlineData(2.1, OpeningHinge.Start, OpeningSwing.Right, DoorDepthPlacement.Other)]
        [InlineData(-1.2, OpeningHinge.End, OpeningSwing.Right, DoorDepthPlacement.Center)]
        public void Edited_Symbol_Block_Reads_Back_As_Same_Plan_Sample(double angle, string hinge, string swing, string placement)
        {
            DoorSample sample = PlanSample();
            (Wall wall, WallOpening door) = WallWithDoor(angle, hinge, swing, sample, placement);

            OpeningLocalSymbol local = LocalOf(wall, door);
            Assert.NotNull(local.PlanFrame);
            DoorBlockInfo info = JsonCodec.Deserialize<DoorBlockInfo>(JsonCodec.Serialize(DoorBlockInfo.ForSymbol(door.Id, local.PlanFrame!, local.PlanShift)));
            DoorSample back = DoorSamples.FromBlockInfo(info, BlockShapes(local))!;

            Assert.Equal(DoorViewKind.Plan, back.View);
            Assert.Equal(800, back.Width, 3);
            (Vector2 min, Vector2 max) = DoorSamples.Bounds(back.Shapes);
            Assert.Equal(0, min.X, 3);
            Assert.Equal(-100, min.Y, 3); // dời trả vị trí trong tường (Giữa / Phía kia) — mẫu như lúc gán
            Assert.Equal(800, max.X, 3);
            Assert.Equal(800, max.Y, 3);
            Assert.Equal(100, back.Depth, 3);
            Assert.Equal(800, back.Height, 3);
            // Cung mở cửa vẫn ở phía mở (+Y), giữa cung trong góc phần tư của cánh (khung lật → bulge đổi dấu trả đúng).
            Curve2 swingArc = back.Shapes.SelectMany(s => s.Points()).Where(l => l.Count == 2 && Math.Abs(l[0].Bulge) > 0.1)
                .Select(l => DoorSamples.ArcOf(l[0].Point, l[1].Point, l[0].Bulge)!).Single();
            Vector2 middle = swingArc.PointAt(swingArc.ClosestParameter(new Vector2(566, 566)));
            Assert.Equal(566, middle.X, 0);
            Assert.Equal(566, middle.Y, 0);
            Assert.Equal(800, swingArc.Radius, 3);
        }

        [Fact]
        public void Parametric_Door_Has_Frame_Hole_Has_None()
        {
            (Wall wall, WallOpening door) = WallWithDoor(0.3, OpeningHinge.Start, OpeningSwing.Left, null);
            OpeningLocalSymbol local = LocalOf(wall, door);
            Assert.NotNull(local.PlanFrame);
            Assert.Equal(800, local.PlanFrame!.Width, 3);
            Assert.Equal(200, local.PlanFrame.Thickness, 3);

            DoorSample read = DoorSamples.FromBlockInfo(DoorBlockInfo.ForSymbol(door.Id, local.PlanFrame, local.PlanShift), BlockShapes(local))!;
            Assert.Equal(800, read.Width, 3); // BEDIT ký hiệu tham số → thành mẫu mặt bằng của mã

            OpeningSymbol hole = WallGeometry.Compute(wall, _ => DoorSymbol.Hole).Symbols.Single();
            Assert.Null(hole.PlanFrame);
        }

        [Fact]
        public void Sample_Block_Info_Without_Frame_Reads_As_Before()
        {
            var info = new DoorBlockInfo { View = DoorViewKind.Elevation, Width = 900, Height = 2200 };
            var shapes = new List<DoorSampleShape> { DoorSampleShape.Curve(new[] { P(0, 0), P(900, 0), P(900, 2200), P(0, 2200) }, true) };

            Assert.Null(info.PlanFrame());
            DoorSample read = DoorSamples.FromBlockInfo(info, shapes)!;
            Assert.Equal(2200, read.Height, 3);
            Assert.Equal(DoorViewKind.Elevation, read.View);
        }
    }
}
