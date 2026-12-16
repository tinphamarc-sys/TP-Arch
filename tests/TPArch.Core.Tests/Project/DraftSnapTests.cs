using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Cân chỉnh sai số ≤ 4 mm lúc chuẩn hóa (spec deploy-precision mục 3, người dùng 16/12): bề dày tròn, giữ mặt thẳng hàng, cửa khít đầu tường, cửa mặt cắt theo tường.</summary>
    public class DraftSnapTests
    {
        private static Segment2 S(double x0, double y0, double x1, double y1) => new Segment2(new Vector2(x0, y0), new Vector2(x1, y1));

        [Fact]
        public void Rounded_Wall_Keeps_The_Face_That_Runs_On_Past_It()
        {
            // Mặt y = 0 chạy tiếp (mặt phòng / tường bên cạnh thẳng hàng), mặt kia 98 → tường 100 giữ mặt y = 0: tim y = 50.
            var faces = new[] { S(0, 0, 6000, 0), S(0, 98, 3000, 98) };

            TracedWall wall = WallTrace.Trace(faces).Walls.Single(w => w.Length > 2000);

            Assert.Equal(100, wall.Thickness, 3);
            Assert.Equal(50, wall.Start.Y, 3);
        }

        [Fact]
        public void Kept_Face_Center_Picks_The_Aligned_Face_Or_The_Centre()
        {
            Assert.Equal(49, WallTrace.KeptFaceCenter(98, 98, 0, 3000, 0, 3000, 0, 3000), 6); // không đổi → giữa
            Assert.Equal(50, WallTrace.KeptFaceCenter(98, 100, -2000, 3000, 0, 3000, 0, 3000), 6); // mặt line chạy tiếp
            Assert.Equal(48, WallTrace.KeptFaceCenter(98, 100, 0, 3000, 0, 5000, 0, 3000), 6); // mặt kia chạy tiếp
            Assert.Equal(49, WallTrace.KeptFaceCenter(98, 100, -2000, 3000, 0, 5000, 0, 3000), 6); // cả hai → giữ tim
        }

        [Fact]
        public void Door_Width_Rounds_Within_Four_Millimetres()
        {
            Assert.Equal(800, DoorSamples.RoundWidth(803), 6);
            Assert.Equal(900, DoorSamples.RoundWidth(896), 6);
            Assert.Equal(805, DoorSamples.RoundWidth(805.2), 6); // lệch bội 10 quá 4 mm → chỉ bỏ phần lẻ
        }

        [Fact]
        public void Section_Door_Follows_The_Wall_Depth()
        {
            var shapes = new List<DoorSampleShape> { Rect(0, 0, 100, 2100), Rect(30, 0, 70, 2050), Rect(0, 2050, 100, 2100) };
            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Section, shapes)!;

            (Vector2 min, Vector2 max) = DoorSamples.Bounds(DoorSamples.Fit(sample, 900, 2100, sectionDepth: 220));

            Assert.Equal(220, max.X - min.X, 6);
            Assert.EndsWith("_D220", DoorSamples.BlockName("D1", DoorViewKind.Section, sample, 900, 2100, 220));
            Assert.Equal(DoorSamples.BlockName("D1", DoorViewKind.Section, sample, 900, 2100), DoorSamples.BlockName("D1", DoorViewKind.Section, sample, 900, 2100, 100));
        }

        private static DoorSampleShape Rect(double x0, double y0, double x1, double y1) => DoorSampleShape.Curve(
            new[] { new BulgePoint(new Vector2(x0, y0), 0), new BulgePoint(new Vector2(x1, y0), 0), new BulgePoint(new Vector2(x1, y1), 0), new BulgePoint(new Vector2(x0, y1), 0) }, true);
    }
}
