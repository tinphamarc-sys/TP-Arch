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
        public void Straighten_Keeps_Slanted_Wall_Edge_Parallel()
        {
            // Người dùng 04/12 (thay quy định 27/11 kéo về phương chính): đường bao SONG SONG tường — cạnh dưới xiên giữ nguyên độ xiên.
            var outline = new List<Vector2> { P(0, -330), P(16700, 0), P(16700, 7000), P(0, 7000) };

            List<Vector2> result = DeployMarkupRules.Straighten(outline);

            Assert.Equal(4, result.Count);
            Assert.Contains(result, p => p.DistanceTo(P(0, -330)) < 1e-6);
            Assert.Contains(result, p => p.DistanceTo(P(16700, 0)) < 1e-6);
        }

        [Fact]
        public void Straighten_Joins_Jog_And_Slanted_Wall_Into_One_Parallel_Edge()
        {
            // Phòng P2 trên xref ABC (ảnh 04/12): đáy = đoạn ngang (đã nắn bậc) nối tường ngoài xiên 1,13° → gãy khúc; nay một nét song song tường xiên, bao trọn cả hai.
            var outline = new List<Vector2> { P(-1894.5, -1678.3), P(-694.5, -1678.3), P(1705.5, -1630.9), P(1705.5, 1400.8), P(-1894.5, 1400.8) };

            List<Vector2> result = DeployMarkupRules.Straighten(outline);

            Assert.Equal(4, result.Count);
            List<Vector2> bottom = result.Where(p => p.Y < 0).OrderBy(p => p.X).ToList();
            Assert.Equal(2, bottom.Count);
            Vector2 d = bottom[1] - bottom[0];
            Assert.Equal((-1630.9 + 1678.3) / (1705.5 + 694.5), d.Y / d.X, 6); // cùng độ dốc tường xiên
            Assert.All(outline.Where(p => p.Y < 0), p => Assert.True((p - bottom[0]).Cross(d.Normalized()) <= 1e-6)); // mọi đỉnh cũ nằm trong (không thu vào)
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

        [Fact]
        public void Tidy_Drops_Hair_Edges_And_Near_Straight_Vertices()
        {
            // Đường bao phòng chữ L 50 m² trên xref ABC (04/12): sau nới / nắn còn cạnh 0,0014 mm + đỉnh lệch vài phần nghìn mm → XCLIP "InvalidInput".
            var outline = new List<Vector2>
            {
                P(-6455.238, 3599.503), P(-6455.236, 3224.501), P(-6455.236, 449.48), P(-2505.241, 449.503), P(-2505.217, -3708.01), P(5194.785, -3707.966),
                P(5694.81, -3707.966), P(5694.783, 1099.526), P(1594.795, 1099.503), P(1594.78, 3599.508), P(594.783, 3599.503), P(-2105.219, 3599.503), P(-2105.218, 3599.503),
            };

            List<Vector2> result = DeployMarkupRules.Tidy(outline);

            Assert.Equal(8, result.Count); // chữ L có bậc: 8 góc thật
            Assert.All(Enumerable.Range(0, result.Count), i => Assert.True(result[i].DistanceTo(result[(i + 1) % result.Count]) > 100));
            Assert.InRange(System.Math.Abs(Polyline2.SignedArea(outline) - Polyline2.SignedArea(result)), 0, 100); // lệch < 100 mm² trên 62 m²
            DeployPolyline rounded = DeployMarkupRules.Boundary(outline.Select(p => p * 0.5).ToList(), 0, 0, 150);
            Assert.True(rounded.Points.Count >= 8);
        }

        [Fact]
        public void Tidy_Keeps_Real_Corners_And_Small_Polygons()
        {
            var square = new List<Vector2> { P(0, 0), P(10, 0), P(10, 10), P(0, 10) };
            Assert.Equal(4, DeployMarkupRules.Tidy(square).Count);
            var triangle = new List<Vector2> { P(0, 0), P(1000, 0), P(0, 0.5) };
            Assert.Equal(3, DeployMarkupRules.Tidy(triangle).Count); // dưới 4 đỉnh: không bỏ thêm
        }

        [Fact]
        public void Straighten_Closes_Narrow_Pocket_Around_Column_Jutting_Into_Room()
        {
            // KIMTON (04/12, ảnh "ngón" viền): cột 900 × 300 nhô vào phòng từ tường trái — sau khi nới cạnh, khe quanh cột rộng 200, sâu 1000 → viền đi thẳng qua miệng khe.
            var outline = new List<Vector2>
            {
                P(-7350, -355), P(-7350, -5880), P(-6350, -5880), P(-6350, -6080), P(-7350, -6080), P(-7350, -8050), P(3750, -8050), P(3750, -355),
            };

            List<Vector2> result = DeployMarkupRules.Tidy(DeployMarkupRules.Straighten(outline));

            Assert.Equal(4, result.Count);
            Assert.All(result, p => Assert.True(p.X <= -7350 + 1e-6 || p.X >= 3750 - 1e-6));
        }

        [Fact]
        public void Straighten_Keeps_Wide_Recess_And_Outward_Bump()
        {
            // Khối WC / buồng thang chiếm góc (khe rộng 2000) giữ; phần lồi ra ngoài (hốc tường) không bao giờ bị cắt bỏ.
            var recess = new List<Vector2> { P(0, 0), P(6000, 0), P(6000, 4000), P(3000, 4000), P(3000, 2000), P(1000, 2000), P(1000, 4000), P(0, 4000) };
            Assert.Equal(8, DeployMarkupRules.Straighten(recess).Count);

            var bump = new List<Vector2> { P(0, 0), P(6000, 0), P(6000, 4000), P(3400, 4000), P(3400, 5000), P(3000, 5000), P(3000, 4000), P(0, 4000) };
            List<Vector2> result = DeployMarkupRules.Straighten(bump);
            Assert.Contains(result, p => p.Y >= 5000 - 1e-6);
        }
    }
}
