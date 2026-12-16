using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Nắn nét đối tác trước khi chuẩn hóa (người dùng 01/12: hở / lệch / xiên dưới mm → bắt nét lại, nét tham chiếu làm gốc).</summary>
    public class LineSnapTests
    {
        private static Vector2 P(double x, double y) => new Vector2(x, y);

        private static Segment2 S(double x0, double y0, double x1, double y1) => new Segment2(P(x0, y0), P(x1, y1));

        [Fact]
        public void Skewed_Face_Is_Straightened_Around_The_End_That_Meets_The_Reference()
        {
            // Tường sau thật: mặt ngoài y = 200 thẳng; mặt trong xiên 2,8 mm / 6600 (0 → −2,776); hai đầu đều chạm vách đứng → đầu cách mặt ngoài đúng 200 là gốc.
            var faces = new List<Segment2> { S(0, 200, 6600, 200), S(0, 0, 6600, -2.776), S(0, 0, 0, -2000), S(6600, -2.776, 6600, -2000) };

            List<Segment2> snapped = LineSnap.Normalize(faces);

            Segment2 inner = snapped[1];
            Assert.Equal(0, inner.Start.Y, 6);
            Assert.Equal(0, inner.End.Y, 6);
            Assert.Equal(6600, inner.End.X, 6);
            Assert.Equal(0, snapped[3].Start.Y, 6); // vách đứng bên phải bắt lên đúng mặt trong mới
        }

        [Fact]
        public void Near_Parallel_Faces_Within_Two_Millimetres_Join_The_Straight_One()
        {
            // Mặt trong gãy: đoạn trái y = 0 thẳng dài, đoạn phải lệch 1,388 (ảnh 01/12: răng 1,4 × 50 ở cột trục 2/B); đoạn xa lệch 5 mm giữ.
            var faces = new List<Segment2> { S(0, 0, 4800, 0), S(4900, 1.388, 9000, 1.388), S(9100, 5, 12000, 5) };

            List<Segment2> snapped = LineSnap.Normalize(faces);

            Assert.Equal(0, snapped[1].Start.Y, 6);
            Assert.Equal(0, snapped[1].End.Y, 6);
            Assert.Equal(5, snapped[2].Start.Y, 6);
        }

        [Fact]
        public void Lines_Far_Apart_Along_The_Same_Coordinate_Do_Not_Pull_Each_Other()
        {
            var faces = new List<Segment2> { S(0, 0, 3000, 0), S(10000, 1, 13000, 1) };

            List<Segment2> snapped = LineSnap.Normalize(faces);

            Assert.Equal(1, snapped[1].Start.Y, 6);
        }

        [Fact]
        public void Gaps_And_Overshoots_At_Corners_And_Tees_Close_Exactly()
        {
            // Góc L hở 1,5 mm; chân chữ T thừa 0,8 mm qua mặt thanh; hai đoạn thẳng hàng hở 1 mm.
            var faces = new List<Segment2>
            {
                S(0, 0, 3000, 0), S(3001.5, 0, 3001.5, 3000), // góc hở
                S(1000, 0.8, 1000, 2000),                       // chân T thừa xuống dưới mặt y = 0
                S(0, 3000, 1500, 3000), S(1501, 3000, 3001.5, 3000), // thẳng hàng hở 1 mm
            };

            List<Segment2> snapped = LineSnap.Normalize(faces);

            Assert.True(snapped[0].End.IsEqualTo(snapped[1].Start, 1e-6), $"{snapped[0].End} ≠ {snapped[1].Start}");
            Assert.Equal(0, snapped[2].Start.Y, 6);
            Assert.True(snapped[3].End.IsEqualTo(snapped[4].Start, 1e-6));
        }

        [Fact]
        public void A_Real_Slanted_Wall_Face_Is_Kept()
        {
            // Mặt tiền vát thật: 330 mm trên 16,7 m — không phải nét lệch.
            var faces = new List<Segment2> { S(0, 0, 16700, 330), S(0, 300, 16700, 300) };

            List<Segment2> snapped = LineSnap.Normalize(faces);

            Assert.Equal(330, snapped[0].End.Y, 6);
        }

        [Fact]
        public void Map_Moves_Hatch_Vertices_With_The_Snapped_Lines()
        {
            var faces = new List<Segment2> { S(0, 0, 4800, 0), S(4800, 1.2, 9000, 1.2) };

            LineSnapResult snap = LineSnap.Snap(faces);

            Assert.Equal(0, snap.Map(P(9000, 1.2)).Y, 6);     // đầu nét → đầu nét đã nắn
            Assert.Equal(0, snap.Map(P(6000, 1.2)).Y, 6);     // trên thân
            Assert.Equal(500, snap.Map(P(6000, 500)).Y, 6);   // xa nét → giữ
        }

        [Fact]
        public void Axis_Lines_Land_On_A_One_Millimetre_Grid_Of_The_Partner_Offset()
        {
            // Người dùng 02/12: dim 2599,9 → 2600. Bản vẽ đối tác dời cả khối (toạ độ lẻ …,749): gốc lưới = phần lẻ chung; nét lệch 0,138 về đúng lưới.
            var faces = new List<Segment2>
            {
                S(0, 114799.749, 5000, 114799.749), S(0, 114999.749, 5000, 114999.749), S(0, 112199.887, 5000, 112199.887), S(6000, 108049.716, 9000, 108049.716),
            };

            LineSnapResult snap = LineSnap.Snap(faces);

            Assert.Equal(0.749, snap.OriginY, 6);
            Assert.Equal(112199.749, snap.Segments[2].Start.Y, 6);
            Assert.Equal(2600, snap.Segments[0].Start.Y - snap.Segments[2].Start.Y, 6);
            Assert.Equal(108049.749, snap.Segments[3].Start.Y, 6);
        }

        [Fact]
        public void Thickness_Rounds_To_A_Multiple_Of_Five()
        {
            Assert.Equal(200, LineSnap.Round(199.838), 6);
            Assert.Equal(100, LineSnap.Round(100.56), 6);
            Assert.Equal(100, LineSnap.Round(98), 6); // người dùng 16/12: "tường dày 98, 99, 97 phải là 100" (spec deploy-precision P2)
            Assert.Equal(200, LineSnap.Round(197), 6);
            Assert.Equal(115, LineSnap.Round(113.5), 6); // trước 16/12 giữ số lẻ; nay về bội 10 (lệch ≤ 3) hoặc bội 5
            Assert.Equal(195, LineSnap.Round(196), 6);
            Assert.Equal(175, LineSnap.Round(176.2), 6);
            Assert.Equal(220, LineSnap.Round(222.5), 6);
            Assert.Equal(306.2, LineSnap.Round(306.2, 0.75), 6); // dung sai hẹp do người gọi đặt → giữ
        }
    }

    public class LineFacesTests
    {
        private static Segment2 S(double x0, double y0, double x1, double y1) => new Segment2(new Vector2(x0, y0), new Vector2(x1, y1));

        [Fact]
        public void Square_Split_By_A_Line_Has_Two_Faces_And_Their_Union_Is_The_Square()
        {
            var lines = new List<Segment2> { S(0, 0, 1000, 0), S(1000, 0, 1000, 1000), S(1000, 1000, 0, 1000), S(0, 1000, 0, 0), S(500, 0, 500, 1000) };

            LineFaces faces = LineFaces.Build(lines);

            Assert.Equal(2, faces.Faces.Count);
            Assert.All(faces.Faces, f => Assert.Equal(500000, f.Area, 3));
            List<Vector2> union = Assert.Single(faces.Union(faces.Faces.Select(f => f.Index)));
            Assert.Equal(1000000, Polyline2.SignedArea(union), 3);
        }

        [Fact]
        public void Crossing_Lines_Split_And_A_Loose_Island_Is_A_Hole()
        {
            // Khung 0..3000 + một ô vuông rời 1000..2000 bên trong (đảo) + một nét cụt thò vào.
            var lines = new List<Segment2>
            {
                S(0, 0, 3000, 0), S(3000, 0, 3000, 3000), S(3000, 3000, 0, 3000), S(0, 3000, 0, 0),
                S(1000, 1000, 2000, 1000), S(2000, 1000, 2000, 2000), S(2000, 2000, 1000, 2000), S(1000, 2000, 1000, 1000),
                S(0, 2500, 400, 2500),
            };

            LineFaces faces = LineFaces.Build(lines);

            Assert.Equal(2, faces.Faces.Count);
            LineFace frame = faces.Faces.Single(f => f.Area > 5000000);
            Assert.Single(frame.Holes);
        }
    }
}
