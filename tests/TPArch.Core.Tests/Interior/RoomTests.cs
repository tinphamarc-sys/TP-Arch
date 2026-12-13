using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    public class RoomTests
    {
        private static Wall WallAlong(double x1, double y1, double x2, double y2, double thickness)
        {
            var template = new WallTemplate
            {
                Thickness = thickness,
                Justification = WallJustification.Center,
                ManualHeight = true,
                ManualHeightValue = 3300,
                Finishes = new WallFinishes(),
            };
            return template.CreateWall(new[] { new Vector2(x1, y1), new Vector2(x2, y2) }, false, new TPArch.Core.Settings.ProjectSettings());
        }

        /// <summary>Nhà 7000 × 4000 (tim tường 220) có tường ngăn 110 tại x = 4000.</summary>
        private static List<Segment2> House() =>
            new[]
            {
                WallAlong(0, 0, 7000, 0, 220), WallAlong(7000, 0, 7000, 4000, 220), WallAlong(7000, 4000, 0, 4000, 220),
                WallAlong(0, 4000, 0, 0, 220), WallAlong(4000, 0, 4000, 4000, 110),
            }.SelectMany(RoomRules.FaceLines).ToList();

        [Fact]
        public void Boundary_Follows_Inner_Faces()
        {
            List<Vector2>? left = RoomRules.FindBoundary(House(), 220, new Vector2(2000, 2000));
            List<Vector2>? right = RoomRules.FindBoundary(House(), 220, new Vector2(5500, 2000));

            Assert.NotNull(left);
            // (4000 − 110 − 55) × (4000 − 220) = 3835 × 3780
            Assert.Equal(3835.0 * 3780, Polyline2.SignedArea(left!), 0);
            Assert.Equal(4, left!.Count);
            Assert.Equal((7000 - 110 - 4000 - 55) * 3780.0, Polyline2.SignedArea(right!), 0);
        }

        [Fact]
        public void Free_Wall_Bounds_The_Room_By_Its_Real_Outline_Not_Its_Average_Faces()
        {
            // 04/12 (ảnh thử ABC mặt cắt B): tường xref vùng tự do — mặt trong NGANG y = 110, mặt ngoài XIÊN; trục ± nửa bề dày trung bình là nét xiên lệch vào phòng.
            Wall bottom = WallAlong(0, -40, 7000, 20, 200);
            bottom.Outline = new List<WallVertex>
            {
                new WallVertex(-110, -200), new WallVertex(7110, -80), new WallVertex(7110, 110), new WallVertex(-110, 110),
            };
            List<Segment2> faces = new[]
            {
                bottom, WallAlong(7000, 0, 7000, 4000, 220), WallAlong(7000, 4000, 0, 4000, 220), WallAlong(0, 4000, 0, 0, 220),
            }.SelectMany(RoomRules.FaceLines).ToList();

            List<Vector2>? room = RoomRules.FindBoundary(faces, 220, new Vector2(2000, 2000));

            Assert.NotNull(room);
            Assert.Equal(4, room!.Count);
            Assert.All(room, p => Assert.True(Math.Abs(p.Y - 110) < 0.01 || Math.Abs(p.Y - 3890) < 0.01));
            Assert.Equal((7000 - 220) * (3890 - 110.0), Polyline2.SignedArea(room), 0);
        }

        [Fact]
        public void Walls_Stopping_At_A_Partner_Column_Still_Close_The_Room()
        {
            // X5 (02/12, file KIMTON chuẩn hóa): tường đối tác dừng ở mặt cột (cột còn là nét đối tác) → khe 400 giữa hai tường thẳng hàng; phòng vẫn phải kín.
            List<Segment2> faces = new[]
            {
                WallAlong(0, 0, 1800, 0, 220), WallAlong(2200, 0, 7000, 0, 220), WallAlong(7000, 0, 7000, 4000, 220), WallAlong(7000, 4000, 0, 4000, 220),
                WallAlong(0, 4000, 0, 0, 220),
            }.SelectMany(RoomRules.FaceLines).ToList();

            List<Vector2>? room = RoomRules.FindBoundary(faces, 220, new Vector2(2000, 2000));

            Assert.NotNull(room);
            Assert.Equal((7000 - 220) * (4000 - 220.0), Polyline2.SignedArea(room!), 0);
        }

        [Fact]
        public void Column_Outline_Closes_A_Corner_Where_Walls_Stop_At_The_Column()
        {
            // Tường ngang dừng ở mặt trái cột 400 × 400 tại góc (7000, 4000), tường dọc bắt đầu dưới cột → góc chỉ kín khi có mặt cột (cột tool trong xref).
            List<Segment2> faces = new[]
            {
                WallAlong(0, 0, 7000, 0, 220), WallAlong(7000, 0, 7000, 3800, 220), WallAlong(6800, 4000, 0, 4000, 220), WallAlong(0, 4000, 0, 0, 220),
            }.SelectMany(RoomRules.FaceLines).ToList();
            var column = new List<Vector2> { new Vector2(6800, 3800), new Vector2(7200, 3800), new Vector2(7200, 4200), new Vector2(6800, 4200) };

            Assert.Null(RoomRules.FindBoundary(faces, 0, new Vector2(2000, 2000)));
            List<Vector2>? room = RoomRules.FindBoundary(faces.Concat(Polyline2.Segments(column, true)).ToList(), 0, new Vector2(2000, 2000));

            Assert.NotNull(room);
            Assert.Contains(room!, p => p.DistanceTo(new Vector2(6800, 3800)) < 1); // góc phòng đi vòng qua mặt cột
        }

        [Fact]
        public void Gap_Is_Not_Closed_Across_Another_Wall_Or_When_Too_Wide()
        {
            // Hai tường thẳng hàng hai bên một tường ngang (nút chữ thập hở): đoạn nối sẽ cắt ngang tường kia → không nối. Khe 1500 (lối đi) → không nối.
            var a = new Segment2(new Vector2(0, 0), new Vector2(1000, 0));
            var b = new Segment2(new Vector2(1300, 0), new Vector2(3000, 0));
            var cross = new Segment2(new Vector2(1150, -500), new Vector2(1150, 500));
            var far = new Segment2(new Vector2(4500, 0), new Vector2(6000, 0));

            Assert.Equal(3, RoomRules.CloseGaps(new[] { a, b, cross }).Count);
            Assert.Equal(2, RoomRules.CloseGaps(new[] { b, far }).Count);
            Segment2 merged = Assert.Single(RoomRules.CloseGaps(new[] { a, b })); // khe 1000 → 1300 khép: một mặt liền 0 → 3000
            Assert.Equal(0, Math.Min(merged.Start.X, merged.End.X), 6);
            Assert.Equal(3000, Math.Max(merged.Start.X, merged.End.X), 6);
        }

        [Fact]
        public void Seed_Inside_Wall_Body_Gives_Thin_Region_Or_Outside_Null()
        {
            Assert.Null(RoomRules.FindBoundary(House(), 220, new Vector2(-1000, 2000)));
        }

        [Fact]
        public void Create_Quantities_And_Tag()
        {
            var square = new[] { new Vector2(0, 0), new Vector2(0, 3000), new Vector2(4000, 3000), new Vector2(4000, 0) };
            Room room = RoomRules.Create(square, new Vector2(2000, 1500), "P1", "Phòng ngủ");
            room.LevelElevation = 3600;
            room.FloorOffset = -20;
            room.CeilingHeight = 2800;

            Assert.True(Polyline2.SignedArea(room.Points) > 0);
            Assert.Equal(12, RoomRules.Area(room), 9);
            Assert.Equal(14, RoomRules.Perimeter(room), 9);
            Assert.Equal(14 * 2.8, RoomRules.WallArea(room), 9);
            Assert.Equal(12 * 2.8, RoomRules.Volume(room), 9);
            IReadOnlyList<string> tag = RoomRules.TagLines(room);
            Assert.Equal("PHÒNG NGỦ", tag[0]);
            Assert.Equal("12.00 m²", tag[1]);
            Assert.Equal("+3.580", tag[2]);
        }

        [Fact]
        public void NextNumber_DefaultCeiling_And_Schedule()
        {
            Assert.Equal("P1", RoomRules.NextNumber(new string[0]));
            Assert.Equal("P10", RoomRules.NextNumber(new[] { "P9", "P2", "X" }));
            Assert.Equal(3200, RoomRules.DefaultCeiling(3600));
            Assert.Equal(2200, RoomRules.DefaultCeiling(2000));

            var square = new[] { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(0, 1000) };
            Room a = RoomRules.Create(square, new Vector2(500, 500), "P10", "Kho");
            Room b = RoomRules.Create(square, new Vector2(500, 500), "P2", "WC");
            b.LevelId = "L2";
            List<Room> ordered = RoomScheduleRules.Ordered(new[] { a, b }, null);
            Assert.Equal("P2", ordered[0].Number);
            Assert.Single(RoomScheduleRules.Ordered(new[] { a, b }, "L2"));
            Assert.NotNull(RoomScheduleRules.Table(ordered, new RoomSchedule()));
        }

        [Fact]
        public void Room_Round_Trips()
        {
            var square = new[] { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(0, 1000) };
            Room room = RoomRules.Create(square, new Vector2(500, 500), "P1", "Bếp");
            room.FloorFinish = "Gạch 600×600";

            Room back = RoomStorage.Serializer.Unwrap(RoomStorage.Serializer.Wrap(room));

            Assert.Equal("Bếp", back.Name);
            Assert.Equal("Gạch 600×600", back.FloorFinish);
            Assert.Equal(4, back.Boundary.Count);
        }
    
        [Fact]
        public void Area_Of_Curved_Room_Uses_True_Arc()
        {
            var boundary = new List<Vector2> { Vector2.Zero };
            boundary.AddRange(ArcFit.Densify(new Vector2(5000, 0), new Vector2(0, 5000), Math.Tan(Math.PI / 8)));
            Room room = RoomRules.Create(boundary, new Vector2(1000, 1000), "P1", "Phòng khách");

            Assert.Equal(Math.PI * 25 / 4, RoomRules.Area(room), 6);
            Assert.Equal(10 + (Math.PI * 5 / 2), RoomRules.Perimeter(room), 6);
        }

        [Fact]
        public void Old_Room_Json_Without_New_Fields_Gets_Defaults()
        {
            // Bản trước TK1 (02/11) chưa có fixedBoundary / floorFinishThickness / ceilingThickness — không tăng phiên bản, đọc ra mặc định.
            const string json = "{\"id\":\"r1\",\"number\":\"P1\",\"name\":\"WC\",\"boundary\":[{\"x\":0,\"y\":0},{\"x\":1000,\"y\":0},{\"x\":1000,\"y\":1000}],"
                + "\"labelX\":300,\"labelY\":300,\"levelId\":\"L1\",\"levelElevation\":0,\"floorOffset\":-20,\"ceilingHeight\":2700,"
                + "\"floorFinish\":\"\",\"wallFinish\":\"\",\"ceilingFinish\":\"\"}";
            Room room = TPArch.Core.Persistence.JsonCodec.Deserialize<Room>(json);

            Assert.False(room.FixedBoundary);
            Assert.Equal(50, room.FloorFinishThickness);
            Assert.Equal(0, room.CeilingThickness);
            Assert.Equal(-20, room.FloorElevation);
            Assert.Equal(-70, room.StructuralFloorElevation);
            Assert.Equal(2680, room.CeilingElevation);
        }

        [Fact]
        public void New_Room_Fields_Round_Trip()
        {
            var square = new[] { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(0, 1000) };
            Room room = RoomRules.Create(square, new Vector2(500, 500), "P1", "WC");
            room.FixedBoundary = true;
            room.FloorFinishThickness = 80;
            room.CeilingThickness = 12;

            Room back = RoomStorage.Serializer.Unwrap(RoomStorage.Serializer.Wrap(room));

            Assert.True(back.FixedBoundary);
            Assert.Equal(80, back.FloorFinishThickness);
            Assert.Equal(12, back.CeilingThickness);
        }

        [Fact]
        public void MapPose_Pasted_Room_Moves_Label_Boundary_And_Features()
        {
            var square = new[] { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(0, 1000) };
            Room room = RoomRules.Create(square, new Vector2(500, 500), "P1", "WC");
            room.SkirtingRuns = new List<TPArch.Core.Project.RoomRun> { new TPArch.Core.Project.RoomRun(new Vector2(0, 0), new Vector2(1000, 0)) };
            room.CeilingZones = new List<TPArch.Core.Project.CeilingZone> { new TPArch.Core.Project.CeilingZone(square, 100, cove: false) };
            room.LedLines = new List<TPArch.Core.Project.CeilingLine> { new TPArch.Core.Project.CeilingLine(new[] { new Vector2(100, 100), new Vector2(900, 100) }) };
            var delta = new Vector2(-18144, -216966);

            RoomRules.MapPose(room, p => p + delta, features: true);

            Assert.Equal(new Vector2(500, 500) + delta, room.Label);
            Assert.Contains(room.Points, p => p == new Vector2(0, 0) + delta);
            Assert.Equal(new Vector2(1000, 0) + delta, room.SkirtingRuns![0].B);
            Assert.Equal(square[2] + delta, room.CeilingZones![0].Points[2]);
            Assert.False(room.CeilingZones[0].Cove);
            Assert.Equal(new Vector2(900, 100) + delta, room.LedLines![0].Points[1]);
            Assert.Null(room.CorniceRuns);
        }

        [Fact]
        public void Move_Tag_Inside_Room_Keeps_Boundary_Outside_Changes_Nothing()
        {
            // Người dùng 13/12: "tên phòng phải được di chuyển tự do, không giật lag" — dời tag trong phòng chỉ đổi điểm tag, không tìm lại biên.
            var square = new[] { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(0, 1000) };
            Room room = RoomRules.Create(square, new Vector2(500, 500), "P1", "WC");
            List<Vector2> before = room.Points.ToList();

            Assert.True(RoomRules.MoveTagInside(room, new Vector2(200, 800)));
            Assert.Equal(new Vector2(200, 800), room.Label);
            Assert.Equal(before, room.Points.ToList());

            Assert.False(RoomRules.MoveTagInside(room, new Vector2(1500, 500))); // sang phòng khác → tìm lại biên như cũ
            Assert.Equal(new Vector2(200, 800), room.Label);
        }

        [Fact]
        public void MapPose_Tag_Only_Keeps_Features()
        {
            var square = new[] { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(0, 1000) };
            Room room = RoomRules.Create(square, new Vector2(500, 500), "P1", "WC");
            room.SkirtingRuns = new List<TPArch.Core.Project.RoomRun> { new TPArch.Core.Project.RoomRun(new Vector2(0, 0), new Vector2(1000, 0)) };

            RoomRules.MapPose(room, p => p + new Vector2(200, 0), features: false);

            Assert.Equal(new Vector2(700, 500), room.Label);
            Assert.Contains(room.Points, p => p == new Vector2(200, 0));
            Assert.Equal(new Vector2(1000, 0), room.SkirtingRuns![0].B);
        }
    }
}
