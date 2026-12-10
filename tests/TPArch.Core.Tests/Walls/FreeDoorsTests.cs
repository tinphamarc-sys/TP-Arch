using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Cửa tự do (10/12 — spec normalize.md "Cửa tự do"): cửa không nằm trong tường thành block cửa đứng riêng, tường giữ nguyên.</summary>
    public class FreeDoorsTests
    {
        private static readonly double Quarter = Math.Tan(Math.PI / 8);

        /// <summary>Cửa đi 800 như block D1_plan: khuôn trong dải y 0..100, cánh dày 35 + cung tâm (40, 100) bán kính 720 ra phía +y.</summary>
        private static List<DoorSampleShape> Door(Func<Vector2, Vector2> map)
        {
            DoorSampleShape Poly(bool closed, params double[] xy)
            {
                var points = new List<BulgePoint>();
                for (int i = 0; i + 1 < xy.Length; i += 2)
                {
                    points.Add(new BulgePoint(map(new Vector2(xy[i], xy[i + 1])), 0));
                }

                return DoorSampleShape.Curve(points, closed);
            }

            Vector2 a = map(new Vector2(760, 100)), b = map(new Vector2(40, 820));
            bool flip = (map(new Vector2(1, 0)) - map(Vector2.Zero)).Cross(map(new Vector2(0, 1)) - map(Vector2.Zero)) < 0;
            return new List<DoorSampleShape>
            {
                Poly(true, 50, 65, 40, 65, 40, 100, 0, 100, 0, 0, 50, 0),
                Poly(true, 800, 100, 760, 100, 760, 65, 750, 65, 750, 0, 800, 0),
                Poly(true, 40, 820, 40, 720, 75, 720, 75, 820),
                Poly(false, 40, 720, 40, 200),
                Poly(false, 75, 200, 75, 720),
                Poly(false, 40, 100, 760, 100),
                DoorSampleShape.Curve(new[] { new BulgePoint(a, flip ? -Quarter : Quarter), new BulgePoint(b, 0) }, false),
            };
        }

        /// <summary>Cửa lùa 2400 đứng dọc trục Y (ảnh 10/12): hai thanh ray + hai cánh kính, không cung.</summary>
        private static List<DoorSampleShape> Sliding(double x, double y) => new List<DoorSampleShape>
        {
            DoorSampleShape.Curve(new[] { P(x, y), P(x + 40, y), P(x + 40, y + 2400), P(x, y + 2400) }.ToList(), true),
            DoorSampleShape.Curve(new[] { P(x + 60, y), P(x + 100, y), P(x + 100, y + 2400), P(x + 60, y + 2400) }.ToList(), true),
            DoorSampleShape.Curve(new[] { P(x + 5, y + 20), P(x + 95, y + 20) }.ToList(), false),
        };

        private static BulgePoint P(double x, double y) => new BulgePoint(new Vector2(x, y), 0);

        [Theory]
        [InlineData(0, 1000, 500, false)]
        [InlineData(90, 3000, -200, false)]
        [InlineData(33, 0, 0, false)]
        [InlineData(0, 0, 0, true)]
        public void Guess_Finds_Hinge_Width_Swing_Of_A_Hinged_Door_Anywhere(double degrees, double dx, double dy, bool mirror)
        {
            double angle = degrees * Math.PI / 180;
            Vector2 Map(Vector2 p)
            {
                Vector2 q = mirror ? new Vector2(-p.X, p.Y) : p;
                return new Vector2((q.X * Math.Cos(angle)) - (q.Y * Math.Sin(angle)) + dx, (q.X * Math.Sin(angle)) + (q.Y * Math.Cos(angle)) + dy);
            }

            DoorPlanFrame frame = FreeDoors.Guess(Door(Map))!;

            Assert.NotNull(frame);
            Assert.Equal(800, frame.Width, 3);
            Assert.True(frame.Origin.DistanceTo(Map(new Vector2(0, 100))) < 1e-3, $"gốc {frame.Origin}"); // góc bản lề trên mặt phía mở
            Assert.True(frame.X.DistanceTo(Map(new Vector2(1, 0)) - Map(Vector2.Zero)) < 1e-3);
            Assert.True(frame.Y.DistanceTo(Map(new Vector2(0, 1)) - Map(Vector2.Zero)) < 1e-3);
            Assert.Equal(100, frame.Thickness, 3);
        }

        [Fact]
        public void Guess_Puts_A_Sliding_Door_Along_Its_Long_Side_Inside_The_Thickness()
        {
            DoorPlanFrame frame = FreeDoors.Guess(Sliding(1000, 2000))!;

            Assert.Equal(2400, frame.Width, 3);
            Assert.Equal(100, frame.Thickness, 3);
            Assert.True(Math.Abs(frame.X.Y) > 0.999); // dọc trục Y
            DoorSample sample = DoorSamples.FromPlanFrame(Sliding(1000, 2000), frame)!;
            Assert.Equal(0, sample.Height, 3); // không phần nào ra ngoài bề dày
            Assert.Equal(100, sample.Depth, 3);
        }

        [Fact]
        public void Redrawn_Symbol_Lands_Exactly_On_The_Original_Lines()
        {
            // Chuẩn hóa: mẫu mặt bằng = chính nét gốc → block cửa tự do vẽ lại đúng chỗ cũ (không xê dịch nét nào).
            double angle = 0.4;
            Vector2 Map(Vector2 p) => new Vector2((p.X * Math.Cos(angle)) - (p.Y * Math.Sin(angle)) + 5000, (p.X * Math.Sin(angle)) + (p.Y * Math.Cos(angle)) + 700);
            List<DoorSampleShape> shapes = Door(Map);
            DoorPlanFrame frame = FreeDoors.Guess(shapes)!;
            (Vector2 at, double rotation, string hinge, string swing, double thickness) = FreeDoors.Place(frame);
            WallOpening opening = WallOpening.CreateNew();
            opening.Width = frame.Width;
            opening.Height = 2200;
            opening.Hinge = hinge;
            opening.Swing = swing;
            opening.Symbol = DoorSymbol.Door1;
            opening.Style.SetSample(DoorViewKind.Plan, DoorSamples.FromPlanFrame(shapes, frame));
            FreeDoor door = FreeDoor.CreateNew(opening, thickness);

            OpeningLocalSymbol local = FreeDoors.LocalSymbol(door, _ => DoorSymbol.Door1)!;
            Vector2 World(Vector2 p) => at + new Vector2((p.X * Math.Cos(rotation)) - (p.Y * Math.Sin(rotation)), (p.X * Math.Sin(rotation)) + (p.Y * Math.Cos(rotation)));

            Assert.Single(local.Arcs);
            Assert.True(World(local.Arcs[0].Center).DistanceTo(Map(new Vector2(40, 100))) < 1e-3);
            Assert.Equal(720, local.Arcs[0].Radius, 6);
            Assert.Contains(local.Lines, l => World(l.Start).DistanceTo(Map(new Vector2(40, 720))) < 1e-3 && World(l.End).DistanceTo(Map(new Vector2(40, 200))) < 1e-3);
            Assert.Contains(local.Lines, l => World(l.Start).DistanceTo(Map(new Vector2(0, 0))) < 1e-3 || World(l.End).DistanceTo(Map(new Vector2(0, 0))) < 1e-3);
        }

        [Fact]
        public void Handle_Is_Read_Back_From_The_Instance_Id()
        {
            Assert.Equal(0x2AEL, FreeDoors.HandleOf(FreeDoors.InstanceId("d1", 0x2AE)));
            Assert.Null(FreeDoors.HandleOf("d1"));
            Assert.Null(FreeDoors.HandleOf("d1@"));
            Assert.Null(FreeDoors.HandleOf("d1@XYZ"));
            Assert.Null(FreeDoors.HandleOf(null));
        }

        [Fact]
        public void Free_Door_Inside_An_Xref_Is_Picked_Edited_And_Not_Taken_For_A_Wall()
        {
            // Ảnh 10/12: cửa tự do chuẩn hóa trong xref — bấm ở file tổng phải ra mini panel cửa, Tag cửa nhận; phần thừa hai đầu tường mang ảo không phải tường.
            WallOpening opening = WallOpening.CreateNew();
            opening.Width = 900;
            opening.TypeId = "t1";
            FreeDoor door = FreeDoor.CreateNew(opening, 200);
            Wall carrier = FreeDoors.Placed(door, new Vector2(1000, 0), 0, 1, 1, 0x2A); // toạ độ trong xref
            string rawId = carrier.Openings[0].Id;

            // Sửa chờ ghi (mã như trong xref) áp lên cửa tự do như cửa trên tường.
            var edits = new List<XrefDoorEdit> { new XrefDoorEdit { OpeningId = rawId, TypeId = "t1", Own = true, Height = 2400 } };
            Assert.True(XrefDoorEdits.Apply(edits, carrier));
            Assert.Equal(2400, carrier.Openings[0].Height, 6);

            // Bản chèn xref thứ hai (dời 10 000 theo X): mã thêm hậu tố, bấm trúng cửa ở chỗ mới.
            Wall placed = XrefModelRules.Place(carrier, p => new Vector2(p.X + 10000, p.Y), false, string.Empty, "@1F");
            Wall real = Wall.CreateNew();
            real.Thickness = 200;
            real.Justification = WallJustification.Center;
            real.Path = new List<WallVertex> { new WallVertex(12000, 0), new WallVertex(15000, 0) };
            Assert.Equal(("opening", rawId + "@1F"), XrefDoorEdits.Hit(new[] { real }, new[] { placed }, new Vector2(11000, 0), 20));
            Assert.Null(XrefDoorEdits.Hit(new[] { real }, new[] { placed }, new Vector2(11490, 0), 5)); // phần thừa đầu tường mang ảo: không ra "tường"
            Assert.Equal("wall", XrefDoorEdits.Hit(new[] { real }, new[] { placed }, new Vector2(13000, 0), 20)?.Kind); // tường thật vẫn là tường
            Assert.Null(XrefDoorEdits.Hit(new[] { real }, new[] { placed }, new Vector2(1000, 0), 20)); // chỗ cũ trong xref: không còn cửa

            Assert.Equal(0x2AL, FreeDoors.HandleOf(rawId)); // tab xref tìm lại block cửa theo handle
        }

        [Fact]
        public void Wider_Taller_Pending_Edit_Refits_The_Carrier_And_Stays_Valid()
        {
            // Review 10/12: sửa Rộng cửa tự do xref (+300) trên tường mang ảo cũ → "không nằm gọn trong tường"; dựng lại theo cỡ mới → hợp lệ, tâm / hướng giữ nguyên.
            WallOpening opening = WallOpening.CreateNew();
            opening.Width = 900;
            FreeDoor door = FreeDoor.CreateNew(opening, 200);
            Wall carrier = FreeDoors.Placed(door, new Vector2(3000, -400), Math.PI / 2, 1, 1, 0x2A);
            var edits = new List<XrefDoorEdit> { new XrefDoorEdit { OpeningId = carrier.Openings[0].Id, Own = true, Width = 1200, Height = 3200 } };

            Assert.True(XrefDoorEdits.Apply(edits, carrier));
            Assert.NotEmpty(WallValidator.Validate(carrier)); // chưa dựng lại: cửa tràn tường ảo
            FreeDoors.Refit(carrier);
            Assert.Empty(WallValidator.Validate(carrier));
            var layout = new WallLayout(carrier, useJoins: false);
            Assert.True(layout.PointAtStation(carrier.Openings[0].Station, layout.Center).DistanceTo(new Vector2(3000, -400)) < 1e-6);
            Assert.Equal(0, carrier.Path[0].X - carrier.Path[1].X, 6); // vẫn trục đứng
        }

        [Fact]
        public void Free_Door_Body_Wins_Over_A_Neighbour_Wall_Door_Leaf()
        {
            // Review 10/12: thân cửa tự do nằm trong vùng cánh mở của cửa trên tường bên cạnh → bấm thân cửa tự do ra CỬA TỰ DO, không ra cửa kia.
            WallOpening hinged = WallOpening.CreateNew();
            hinged.Width = 900;
            hinged.Station = 1500;
            hinged.Swing = OpeningSwing.Left;
            Wall real = Wall.CreateNew();
            real.Thickness = 200;
            real.Justification = WallJustification.Center;
            real.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(4000, 0) };
            real.Openings.Add(hinged);
            WallOpening freeOpening = WallOpening.CreateNew();
            freeOpening.Width = 600;
            Wall free = FreeDoors.Placed(FreeDoor.CreateNew(freeOpening, 100), new Vector2(1500, 500), 0, 1, 1, 0x30); // trong vùng cánh (phía +y)

            (string Kind, string Id)? hit = XrefDoorEdits.Hit(new[] { real }, new[] { free }, new Vector2(1500, 500), 20);
            Assert.Equal(("opening", free.Openings[0].Id), hit);
        }

        [Fact]
        public void Placed_Carrier_Puts_The_Door_Center_At_The_Insertion_Point()
        {
            // Tag / bảng cửa đọc cửa tự do như cửa trên tường: tâm ô cửa = điểm chèn block, trục theo góc xoay, giữ mã / cỡ.
            WallOpening opening = WallOpening.CreateNew();
            opening.Width = 900;
            FreeDoor door = FreeDoor.CreateNew(opening, 220);
            opening.Hinge = OpeningHinge.Start;
            opening.Swing = OpeningSwing.Left;
            foreach ((double sx, double sy) in new[] { (1.0, 1.0), (-1.0, 1.0), (1.0, -1.0), (-1.0, -1.0), (2.5, 2.5) })
            {
                Wall wall = FreeDoors.Placed(door, new Vector2(3000, -400), Math.PI / 2, sx, sy, 0x2A);
                var layout = new WallLayout(wall, useJoins: false);
                Vector2 center = layout.PointAtStation(wall.Openings[0].Station, layout.Center);
                Assert.True(center.DistanceTo(new Vector2(3000, -400)) < 1e-6);
                Assert.Equal(0, wall.Path[0].X - wall.Path[1].X, 6); // trục đứng (xoay 90°)
                Assert.Equal(220, wall.Thickness, 6);
                Assert.Equal(opening.Id + "@2A", wall.Openings[0].Id); // bản chép COPY (handle khác) là cửa khác
                Assert.Equal(900, wall.Openings[0].Width, 6); // độ lớn tỷ lệ bỏ qua — số đo của dữ liệu
                Assert.Equal(sx < 0 ? OpeningHinge.End : OpeningHinge.Start, wall.Openings[0].Hinge); // lật X: bản lề đầu kia
                Assert.Equal(sy < 0 ? OpeningSwing.Right : OpeningSwing.Left, wall.Openings[0].Swing); // lật Y: phía mở kia
            }
        }

        [Fact]
        public void Loose_Lines_Inside_The_Free_Door_Body_Are_Found_Others_Kept()
        {
            // Khung đặt: bản lề (1000, 100), X = +x, Y = +y (phía mở), rộng 800, dày 100 → thân ô cửa x 1000..1800, y 0..100.
            var frame = new DoorPlanFrame(new Vector2(1000, 100), new Vector2(1, 0), new Vector2(0, 1), 800, 100);
            Assert.True(FreeDoors.InsideFrame(frame, new[] { new Vector2(1000, 50), new Vector2(1800, 50) })); // kính giữa thân
            Assert.False(FreeDoors.InsideFrame(frame, new[] { new Vector2(900, 50), new Vector2(1800, 50) })); // chìa ra ngoài ô
            Assert.False(FreeDoors.InsideFrame(frame, new[] { new Vector2(1200, 300) })); // phía cánh mở (nét khác)
            Assert.False(FreeDoors.InsideFrame(frame, Array.Empty<Vector2>()));
        }

        [Fact]
        public void Free_Door_Round_Trips_Through_Json()
        {
            WallOpening opening = WallOpening.CreateNew();
            opening.Width = 900;
            opening.TypeId = "t1";
            FreeDoor door = FreeDoor.CreateNew(opening, 120);

            FreeDoor back = FreeDoorStorage.Serializer.Unwrap(FreeDoorStorage.Serializer.Wrap(door));

            Assert.Equal(door.Id, back.Id);
            Assert.Equal(900, back.Opening.Width);
            Assert.Equal("t1", back.Opening.TypeId);
            Assert.Equal(120, back.Thickness);
            Assert.True(FreeDoorStorage.IsFreeDoor(FreeDoorStorage.Serializer.Wrap(door)));
            Assert.Equal(FreeDoors.DefaultThickness, JsonCodec.Deserialize<FreeDoor>("{\"id\":\"a\"}").Thickness);
        }

        [Fact]
        public void Door_In_A_Gap_Gets_The_Gap_Frame_And_No_Wall_Changes()
        {
            // Ảnh 10/12: cửa ở khe giữa hai đoạn tường → trước gộp / xóa tường ("mất tường"); nay chỉ lấy khung theo khe, tường giữ nguyên.
            Wall Straight(double x0, double x1)
            {
                Wall wall = Wall.CreateNew();
                wall.Thickness = 100;
                wall.Justification = WallJustification.Center;
                wall.Path = new List<WallVertex> { new WallVertex(x0, 50), new WallVertex(x1, 50) };
                return wall;
            }

            var walls = new List<Wall> { Straight(0, 1000), Straight(1800, 5000) };
            string before = JsonCodec.Serialize(walls);
            List<DoorSampleShape> door = Door(p => p + new Vector2(1000, 0));

            Assert.Null(XrefDoors.Locate(walls, door));
            DoorPlanFrame frame = XrefDoors.FreeFrame(walls, door)!;

            Assert.Equal(800, frame.Width, 3);
            Assert.Equal(100, frame.Thickness, 3);
            Assert.True(frame.Origin.DistanceTo(new Vector2(1000, 100)) < 1e-3);
            Assert.Equal(before, JsonCodec.Serialize(walls));
        }

        [Fact]
        public void A_Door_Lying_Across_A_Wall_Is_Not_Placed_On_It()
        {
            // Cửa lùa 2400 đứng dọc, đầu thanh ray chạm tường ngang → không phải ô trên tường ngang.
            Wall wall = Wall.CreateNew();
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.Path = new List<WallVertex> { new WallVertex(0, 1900), new WallVertex(3000, 1900) };
            List<DoorSampleShape> door = Sliding(1000, 1800);

            XrefDoorPlacement? place = XrefDoors.Locate(new List<Wall> { wall }, door);

            Assert.True(place is null || !XrefDoors.AlongWall(place, door));
            Assert.True(XrefDoors.AlongWall(XrefDoors.Locate(new List<Wall> { WallAlong() }, Door(p => p + new Vector2(1000, 0)))!, Door(p => p + new Vector2(1000, 0))));
        }

        private static Wall WallAlong()
        {
            Wall wall = Wall.CreateNew();
            wall.Thickness = 100;
            wall.Justification = WallJustification.Center;
            wall.Path = new List<WallVertex> { new WallVertex(0, 50), new WallVertex(5000, 50) };
            return wall;
        }
    }
}
