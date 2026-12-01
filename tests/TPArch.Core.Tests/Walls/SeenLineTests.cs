using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Chuẩn hóa nét thấy đối tác (người dùng chốt 01/12: polyline chuẩn trên layer nét thấy, đầu nét bắt vào mặt tường đã chuẩn hóa).</summary>
    public class SeenLineTests
    {
        private static Vector2 P(double x, double y) => new Vector2(x, y);

        private static Segment2 S(double x0, double y0, double x1, double y1) => new Segment2(P(x0, y0), P(x1, y1));

        [Fact]
        public void Window_Sill_Lines_Join_Into_One_Polyline_Touching_The_Wall_Face()
        {
            // File mẫu: gờ bệ cửa sổ ngoài tường trục 1 — 3 nét rời (vẽ lộn chiều), hai đầu hở 0,8 mm / thò 1,2 mm so với mặt ngoài tường x = 0.
            var sill = new List<Segment2> { S(-300, 0, -0.8, 0), S(-300, 5880, -300, 0), S(1.2, 5880, -300, 5880) };
            var wallFace = new List<Segment2> { S(0, -500, 0, 6500) };

            List<List<Vector2>> result = SeenLineRules.Normalize(sill, wallFace, out int adjusted);

            List<Vector2> line = Assert.Single(result);
            Assert.Equal(4, line.Count); // 3 đoạn → một polyline 4 đỉnh
            Assert.Contains(line, p => p.IsEqualTo(P(0, 0), 1e-6));
            Assert.Contains(line, p => p.IsEqualTo(P(0, 5880), 1e-6));
            Assert.True(adjusted >= 2);
        }

        [Fact]
        public void Closed_Rectangle_Stays_Closed_And_Collinear_Pieces_Merge()
        {
            // Bậc / bồn hoa vẽ bằng 5 line (một cạnh bị cắt đôi).
            var lines = new List<Segment2> { S(0, 0, 500, 0), S(500, 0, 1000, 0), S(1000, 0, 1000, 600), S(1000, 600, 0, 600), S(0, 600, 0, 0) };

            List<Vector2> loop = Assert.Single(SeenLineRules.Normalize(lines, null, out _));

            Assert.Equal(5, loop.Count); // 4 góc + điểm khép
            Assert.True(loop[0].IsEqualTo(loop[4], 1e-6));
        }

        [Fact]
        public void Branching_Lines_Split_At_The_Branch()
        {
            var lines = new List<Segment2> { S(0, 0, 1000, 0), S(1000, 0, 2000, 0), S(1000, 0, 1000, 800) };

            Assert.Equal(3, SeenLineRules.Normalize(lines, null, out _).Count); // đỉnh 3 nhánh = điểm cắt
        }

        [Fact]
        public void Kinds_Map_To_Standard_Layers()
        {
            Assert.Equal(LayerIds.Seen, SeenLineKinds.LayerId(SeenLineKinds.Seen));
            Assert.Equal(LayerIds.Hidden, SeenLineKinds.LayerId(SeenLineKinds.Hidden));
            Assert.Equal(LayerIds.Illustrator, SeenLineKinds.LayerId(SeenLineKinds.Thin));
            Assert.Equal(SeenLineKinds.Seen, SeenLineKinds.Normalize("lạ"));
            Assert.Equal("Nét khuất", SeenLineKinds.Label(SeenLineKinds.Hidden));
        }
    }
}
