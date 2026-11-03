using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using Xunit;

namespace TPArch.Core.Tests.Geometry
{
    /// <summary>Cắt hình theo khung chữ nhật + chọn chỗ đặt chữ né vật cản (Triển khai phòng TK9).</summary>
    public class PolygonClipTests
    {
        private static List<Vector2> Rect(double x0, double y0, double x1, double y1) =>
            new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };

        [Fact]
        public void To_Rect_Keeps_Inside_Part_Only()
        {
            List<Vector2> clipped = PolygonClip.ToRect(Rect(-100, -100, 100, 100), 0, 0, 1000, 1000);

            Assert.Equal(10000, System.Math.Abs(Polyline2.SignedArea(clipped)), 3);
            Assert.All(clipped, p => Assert.True(p.X >= -1e-9 && p.Y >= -1e-9));
        }

        [Fact]
        public void To_Rect_Outside_Is_Empty()
        {
            Assert.Empty(PolygonClip.ToRect(Rect(2000, 2000, 2100, 2100), 0, 0, 1000, 1000));
        }

        [Fact]
        public void Segment_Is_Cut_To_Rect_Or_Null_When_Outside()
        {
            Segment2? cut = PolygonClip.Segment(new Segment2(new Vector2(-500, 500), new Vector2(1500, 500)), 0, 0, 1000, 1000);

            Assert.NotNull(cut);
            Assert.Equal(0, cut!.Value.Start.X, 6);
            Assert.Equal(1000, cut.Value.End.X, 6);
            Assert.Null(PolygonClip.Segment(new Segment2(new Vector2(-500, 2000), new Vector2(1500, 2000)), 0, 0, 1000, 1000));
        }

        [Fact]
        public void Label_Avoids_Obstacle_At_Center()
        {
            List<Vector2> room = Rect(0, 0, 4000, 3000);
            var bed = new List<IReadOnlyList<Vector2>> { Rect(1000, 750, 3000, 2250) };

            Vector2 at = LabelPlacement.Find(room, 800, 400, bed, new Vector2(2000, 1500));

            bool overlaps = at.X + 400 > 1000 && at.X - 400 < 3000 && at.Y + 200 > 750 && at.Y - 200 < 2250;
            Assert.False(overlaps);
            Assert.True(at.X - 400 >= 0 && at.X + 400 <= 4000 && at.Y - 200 >= 0 && at.Y + 200 <= 3000);
        }

        [Fact]
        public void Label_Prefers_Center_When_Free()
        {
            Vector2 at = LabelPlacement.Find(Rect(0, 0, 4000, 3000), 800, 400, null, new Vector2(2000, 1500));

            Assert.Equal(2000, at.X, 0);
            Assert.Equal(1500, at.Y, 0);
        }
    }
}
