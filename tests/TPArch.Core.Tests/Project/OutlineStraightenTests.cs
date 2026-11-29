using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Đường bao phòng nắn thẳng, bao trọn tường ngoài (người dùng 27/11, ảnh 1 → ảnh 2).</summary>
    public class OutlineStraightenTests
    {
        private static Vector2 P(double x, double y) => new Vector2(x, y);

        private static Segment2 S(double x0, double y0, double x1, double y1) => new Segment2(P(x0, y0), P(x1, y1));

        [Fact]
        public void Straighten_Pushes_Small_Jog_Outward()
        {
            // Cạnh trên có bậc 100 (tường 100 ↔ tường 200): nắn thành một cạnh ở mép ngoài (y = 3200).
            var outline = new List<Vector2> { P(0, 0), P(4000, 0), P(4000, 3100), P(2000, 3100), P(2000, 3200), P(0, 3200) };

            List<Vector2> result = DeployMarkupRules.Straighten(outline);

            Assert.Equal(4, result.Count);
            Assert.Equal(3200, result.Max(p => p.Y), 6);
            Assert.True(Polyline2.SignedArea(result) >= Polyline2.SignedArea(outline));
        }

        [Fact]
        public void Straighten_Keeps_Deep_Notch()
        {
            // Hõm 1000 (khối WC) giữ nguyên — ảnh 2 vẫn có bậc quanh khối WC.
            var outline = new List<Vector2> { P(0, 0), P(6000, 0), P(6000, 2000), P(4000, 2000), P(4000, 3000), P(0, 3000) };

            List<Vector2> result = DeployMarkupRules.Straighten(outline);

            Assert.Equal(6, result.Count);
        }

        [Fact]
        public void Straighten_Squares_Slanted_Edge_At_Outer_End()
        {
            // Cạnh dưới xiên nhẹ (tường ngoài xiên: lệch 330 trên 16700): thẳng ngang ở điểm thấp nhất.
            var outline = new List<Vector2> { P(0, -330), P(16700, 0), P(16700, 7000), P(0, 7000) };

            List<Vector2> result = DeployMarkupRules.Straighten(outline);

            Assert.Equal(4, result.Count);
            Assert.All(result.Where(p => p.Y < 100), p => Assert.Equal(-330, p.Y, 6));
        }

        [Fact]
        public void Straighten_Never_Throws_Points_Far_Away()
        {
            // Hai cạnh xiên nhẹ liền nhau (đáy nhà xiên chia hai đoạn): cạnh kề gần song song — trước đây giao điểm văng xa hàng chục km.
            var outline = new List<Vector2> { P(0, 0), P(1000, 15), P(6000, 120), P(6000, 4000), P(0, 4000) };

            List<Vector2> result = DeployMarkupRules.Straighten(outline);

            Assert.All(result, p => Assert.InRange(p.X, -2000, 8000));
            Assert.All(result, p => Assert.InRange(p.Y, -2000, 6000));
        }

        [Fact]
        public void Thickness_Follows_Chain_Of_Wall_Lines()
        {
            // Mặt tường 200, lớp vữa 220, mặt cột nhô 320; nét tường khác cách xa 900 không tính.
            var lines = new List<Segment2> { S(0, -200, 4000, -200), S(0, -220, 4000, -220), S(3500, -320, 4000, -320), S(0, -900, 4000, -900) };

            Assert.Equal(320, PartnerRooms.Thickness(P(0, 0), P(4000, 0), lines)!.Value, 6);
            Assert.Equal(220, PartnerRooms.Thickness(P(0, 0), P(4000, 0), lines.Take(2).ToList())!.Value, 6);
        }

        [Fact]
        public void OutlineWalls_Add_Column_Face_Only_When_Further()
        {
            List<Vector2> room = new List<Vector2> { P(0, 0), P(4000, 0), P(4000, 3000), P(0, 3000) };
            var walls = new List<Segment2> { S(0, -200, 4000, -200), S(4200, 0, 4200, 3000), S(4000, 3200, 0, 3200), S(-200, 3000, -200, 0) };
            List<Wall> tool = PartnerRooms.Walls("p", room, walls, 200, string.Empty);
            var faces = walls.Concat(new[] { S(3600, -350, 4000, -350) }).ToList(); // cột nhô ở cạnh dưới

            List<Wall> outline = PartnerRooms.OutlineWalls(tool, faces);

            Wall only = Assert.Single(outline);
            Assert.Equal(350, only.Thickness, 6);
            Assert.EndsWith(":o", only.Id);
        }
    }
}
