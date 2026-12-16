using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>
    /// Hatch tường đối tác chồng lệch vụn (sai số ~0,5 mm) làm phép hợp cả nhóm không dựng trọn — trước 16/12 cả lệnh "Tường từ nét" lỗi, không dựng được gì (log 10/12).
    /// </summary>
    public class WallTraceBrokenAreaTests
    {
        private static Segment2 S(double x0, double y0, double x1, double y1) => new Segment2(new Vector2(x0, y0), new Vector2(x1, y1));

        private static List<Vector2> L(params double[] xy) => Enumerable.Range(0, xy.Length / 2).Select(i => new Vector2(xy[2 * i], xy[(2 * i) + 1])).ToList();

        // Ba vòng hatch chồng lệch (tìm bằng thử ngẫu nhiên): hợp riêng từng vòng được, hợp cả nhóm thì không.
        private static readonly List<Vector2>[] Broken =
        {
            L(200.292, 200.042, 299.859, 200.169, 299.859, 299.622, 200.292, 299.523),
            L(199.413, 199.898, 299.288, 200.318, 299.288, 299.453, 199.413, 299.818),
            L(200.002, 200.366, 400.585, 200.045, 400.585, 300.342, 200.002, 300.218),
        };

        [Fact]
        public void The_Sample_Really_Breaks_The_Group_Union()
        {
            Assert.False(PolygonBoolean.TryUnion(Broken.Select((b, i) => new SourcedLoop(b, "a" + i)), out _));
            Assert.All(Broken, b => Assert.True(PolygonBoolean.TryUnion(new[] { new SourcedLoop(b, "a") }, out _)));
        }

        [Fact]
        public void Broken_Hatch_Group_Does_Not_Stop_Walls_Traced_From_Lines()
        {
            var faces = new[] { S(0, 5000, 3000, 5000), S(0, 5113, 3000, 5113) }; // tường theo nét ở chỗ khác (nét không nắn đỉnh hatch)
            WallTraceResult? result = null;
            Assert.Null(Record.Exception(() => result = WallTrace.Trace(faces, wallAreas: Broken.Concat(new[] { L(0, 5000, 3000, 5000, 3000, 5113, 0, 5113) }))));
            Assert.Equal(110, Assert.Single(result!.Walls).Thickness, 3); // tường theo nét vẫn dựng (113 làm tròn 110 — sai số bản vẽ 4 mm, ADR-0030)
        }
    }
}
