using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>
    /// Khép ô cửa đi trên biên phòng dò theo nét CAD (24/12). Các biên "đo" là đúng polyline AutoCAD 2021 trả về khi bấm trong phòng 4000 × 3000 có một cửa ở tường dưới (robot,
    /// lệnh -BOUNDARY); phòng khép xong phải đúng 12,00 m².
    /// </summary>
    public class DoorSwingsTests
    {
        private const double Quarter = 0.41421356; // cung 90°

        /// <summary>Biên viết gọn: x, y, độ cong của cạnh rời đỉnh đó.</summary>
        private static List<BulgePoint> B(params double[] xyb)
        {
            var list = new List<BulgePoint>();
            for (int i = 0; i < xyb.Length; i += 3)
            {
                list.Add(new BulgePoint(new Vector2(xyb[i], xyb[i + 1]), xyb[i + 2]));
            }

            return list;
        }

        /// <summary>Phòng 4000 × 3000 với tường dưới (và chân tường trái) thay bằng các đỉnh cho sẵn, đi ngược chiều kim từ góc phải trên.</summary>
        private static List<BulgePoint> Room(params double[] xyb) => B(4000, 3000, 0, 0, 3000, 0).Concat(B(xyb)).Concat(B(4000, 0, 0)).ToList();

        private static readonly Dictionary<string, List<BulgePoint>> Doors = new Dictionary<string, List<BulgePoint>>
        {
            ["đo: mở vào, cánh nét đơn"] = Room(0, 0, 0, 1000, 0, 0, 1000, 900, -Quarter, 1900, 0, 0),
            ["đo: mở ra, cánh thẳng má tường"] = Room(0, 0, 0, 1000, 0, 0, 1000, -100, 0, 1000, -1000, Quarter, 1900, -100, 0, 1900, 0, 0),
            ["đo: mở vào, cánh dày 40"] = Room(0, 0, 0, 1000, 0, 0, 1000, 900, 0, 1040, 900, 0, 1040, 899.111, -0.40125, 1900, 0, 0),
            ["đo: mở vào, cánh dày 40 phía tường"] = Room(0, 0, 0, 960, 0, 0, 960, 900, 0, 1000, 900, -Quarter, 1900, 0, 0),
            ["đo: khuôn 50, cánh dày 40"] = Room(0, 0, 0, 1000, 0, 0, 1050, 0, 0, 1050, 800, 0, 1090, 800, 0, 1090, 798.999, -0.39964, 1850, 0, 0, 1900, 0, 0),
            ["đo: mở ra, khuôn 40"] = Room(0, 0, 0, 1000, 0, 0, 1000, -60, 0, 1040, -60, 0, 1040, -100, 0, 1040, -920, Quarter, 1860, -100, 0, 1860, -60, 0, 1900, -60, 0, 1900, 0, 0),
            ["mở vào, bản lề bên phải"] = Room(0, 0, 0, 1000, 0, -Quarter, 1900, 900, 0, 1900, 0, 0),
            ["mở vào, cánh mở 45°"] = Room(0, 0, 0, 1000, 0, 0, 1636.39610307, 636.39610307, -0.19891237, 1900, 0, 0),
            ["mở vào, có nẹp cửa 50 × 12"] = Room(0, 0, 0, 950, 0, 0, 950, 12, 0, 1000, 12, 0, 1000, 900, -0.40755, 1899.92, 12, 0, 1950, 12, 0, 1950, 0, 0),
            ["mở ra, tường dày 220"] = Room(0, 0, 0, 1000, 0, 0, 1000, -1120, Quarter, 1900, -220, 0, 1900, 0, 0),
        };

        public static IEnumerable<object[]> DoorCases => Doors.Keys.Select(k => new object[] { k });

        private static DoorSwingResult Close(IReadOnlyList<BulgePoint> boundary, Vector2? seed = null) =>
            DoorSwings.Close(boundary.Select(p => p.Point).ToList(), boundary.Select(p => p.Bulge).ToList(), seed);

        private static double Area(IReadOnlyList<BulgePoint> boundary) => Math.Abs(ArcFit.SignedArea(boundary)) / 1e6;

        private static List<BulgePoint> Reversed(IReadOnlyList<BulgePoint> b)
        {
            int n = b.Count;
            return Enumerable.Range(0, n).Select(k => new BulgePoint(b[n - 1 - k].Point, -b[((n - 2 - k) + n) % n].Bulge)).ToList();
        }

        private static List<BulgePoint> Shifted(IReadOnlyList<BulgePoint> b, int by) => b.Skip(by).Concat(b.Take(by)).ToList();

        /// <summary>Xoay quanh gốc + dời; <paramref name="mirror"/> = lật gương qua trục Y trước (đổi chiều đi nên đảo dấu độ cong).</summary>
        private static List<BulgePoint> Moved(IEnumerable<BulgePoint> b, double degrees, bool mirror) =>
            b.Select(p => new BulgePoint(Map(p.Point, degrees, mirror), mirror ? -p.Bulge : p.Bulge)).ToList();

        private static Vector2 Map(Vector2 p, double degrees, bool mirror)
        {
            double a = degrees * Math.PI / 180, x = mirror ? -p.X : p.X;
            return new Vector2((x * Math.Cos(a)) - (p.Y * Math.Sin(a)) + 125000, (x * Math.Sin(a)) + (p.Y * Math.Cos(a)) - 48000);
        }

        private static void AssertSpan(Segment2 opening, Vector2 a, Vector2 b)
        {
            bool same = opening.Start.IsEqualTo(a, 0.5) && opening.End.IsEqualTo(b, 0.5);
            bool flipped = opening.Start.IsEqualTo(b, 0.5) && opening.End.IsEqualTo(a, 0.5);
            Assert.True(same || flipped, $"ô cửa {opening} khác {a} → {b}");
        }

        [Theory]
        [MemberData(nameof(DoorCases))]
        public void Door_Is_Closed_On_The_Wall_Face(string name)
        {
            List<BulgePoint> source = Doors[name];
            Assert.NotEqual(12.0, Area(source), 2); // biên dò đúng là hụt / dư vì cánh cửa

            DoorSwingResult result = Close(source, new Vector2(3000, 2000));

            Assert.Equal(1, result.Closed);
            Assert.Equal(12.0, Area(result.Boundary), 4);
            Assert.Equal(4, result.Boundary.Count);
            Assert.All(result.Boundary, p => Assert.Equal(0, p.Bulge));
        }

        [Theory]
        [MemberData(nameof(DoorCases))]
        public void Opening_Runs_From_Jamb_To_Jamb(string name)
        {
            Segment2 opening = Close(Doors[name]).Openings.Single();

            bool trim = name.Contains("nẹp"); // có nẹp: len dừng ở mép ngoài nẹp
            AssertSpan(opening, new Vector2(trim ? 950 : 1000, 0), new Vector2(trim ? 1950 : 1900, 0));
        }

        [Theory]
        [MemberData(nameof(DoorCases))]
        public void Result_Does_Not_Depend_On_Rotation_Mirror_Direction_Or_Start_Vertex(string name)
        {
            List<BulgePoint> source = Doors[name];
            Segment2 expected = Close(source).Openings.Single();
            foreach (double angle in new[] { 0.0, 37, 90, 200 })
            {
                foreach (bool mirror in new[] { false, true })
                {
                    List<BulgePoint> moved = Moved(source, angle, mirror);
                    foreach (List<BulgePoint> variant in new[] { moved, Reversed(moved) })
                    {
                        for (int shift = 0; shift < variant.Count; shift++)
                        {
                            DoorSwingResult result = Close(Shifted(variant, shift));

                            Assert.Equal(12.0, Area(result.Boundary), 4);
                            Assert.Equal(Math.Sign(ArcFit.SignedArea(variant)), Math.Sign(ArcFit.SignedArea(result.Boundary))); // giữ chiều đi
                            AssertSpan(result.Openings.Single(), Map(expected.Start, angle, mirror), Map(expected.End, angle, mirror));
                        }
                    }
                }
            }
        }

        [Fact]
        public void Double_Door_Is_One_Opening()
        {
            DoorSwingResult result = Close(Room(0, 0, 0, 1000, 0, 0, 1000, 700, -Quarter, 1700, 0, -Quarter, 2400, 700, 0, 2400, 0, 0));

            Assert.Equal(12.0, Area(result.Boundary), 4);
            AssertSpan(result.Openings.Single(), new Vector2(1000, 0), new Vector2(2400, 0));
        }

        [Fact]
        public void Double_Door_With_Unequal_Leaves_Opening_Outward()
        {
            // Cánh 900 + cánh phụ 300, tường dày 100, mở ra ngoài.
            DoorSwingResult result = Close(Room(0, 0, 0, 1000, 0, 0, 1000, -1000, Quarter, 1900, -100, Quarter, 2200, -400, 0, 2200, 0, 0));

            Assert.Equal(12.0, Area(result.Boundary), 4);
            AssertSpan(result.Openings.Single(), new Vector2(1000, 0), new Vector2(2200, 0));
        }

        [Fact]
        public void Leaf_Lying_Against_The_Side_Wall_In_The_Corner()
        {
            // Đo: cửa sát góc, cánh dày 40 mở áp vào tường trái — biên không còn thấy chân tường trái.
            DoorSwingResult result = Close(B(4000, 3000, 0, 0, 3000, 0, 0, 900, 0, 40, 900, 0, 40, 899.111, -0.40125, 900, 0, 0, 4000, 0, 0));

            Assert.Equal(12.0, Area(result.Boundary), 4);
            AssertSpan(result.Openings.Single(), new Vector2(0, 0), new Vector2(900, 0));
        }

        [Fact]
        public void Line_Leaf_In_The_Corner_Closes_But_The_Wall_Of_The_Door_Is_Unknown()
        {
            DoorSwingResult result = Close(B(4000, 3000, 0, 0, 3000, 0, 0, 900, -Quarter, 900, 0, 0, 4000, 0, 0));

            Assert.Equal(12.0, Area(result.Boundary), 4);
            Assert.Empty(result.Openings);
        }

        [Fact]
        public void Strike_In_The_Corner()
        {
            DoorSwingResult inward = Close(Room(0, 0, -Quarter, 900, 900, 0, 900, 0, 0));
            DoorSwingResult outward = Close(Room(0, -100, Quarter, 900, -1000, 0, 900, 0, 0));

            Assert.Equal(12.0, Area(inward.Boundary), 4);
            Assert.Equal(12.0, Area(outward.Boundary), 4);
            AssertSpan(inward.Openings.Single(), new Vector2(0, 0), new Vector2(900, 0));
            AssertSpan(outward.Openings.Single(), new Vector2(0, 0), new Vector2(900, 0));
        }

        [Fact]
        public void Hinge_In_The_Corner_Opening_Outward()
        {
            DoorSwingResult line = Close(Room(0, -1000, Quarter, 900, -100, 0, 900, 0, 0));
            DoorSwingResult thick = Close(Room(0, -100, 0, 40, -100, 0, 40, -1000, Quarter, 940, -100, 0, 940, 0, 0));

            Assert.Equal(12.0, Area(line.Boundary), 4);
            Assert.Equal(12.0, Area(thick.Boundary), 4);
            AssertSpan(line.Openings.Single(), new Vector2(0, 0), new Vector2(900, 0));
        }

        [Fact]
        public void Short_Nibs_On_Both_Sides()
        {
            // Phòng rộng 1000, cửa 900 ở giữa, mẩu tường 50 mỗi bên.
            List<BulgePoint> narrow = B(1000, 2000, 0, 0, 2000, 0, 0, 0, 0, 50, 0, 0, 50, 900, -Quarter, 950, 0, 0, 1000, 0, 0);

            DoorSwingResult result = Close(narrow);

            Assert.Equal(2.0, Area(result.Boundary), 4);
            AssertSpan(result.Openings.Single(), new Vector2(50, 0), new Vector2(950, 0));
        }

        [Fact]
        public void Door_As_Wide_As_The_Room()
        {
            List<BulgePoint> narrow = B(900, 2000, 0, 0, 2000, 0, 0, 900, 0, 40, 900, 0, 40, 899.111, -0.40125, 900, 0, 0);

            Assert.Equal(1.8, Area(Close(narrow).Boundary), 4);
        }

        [Fact]
        public void Wall_Faces_Of_Different_Depth_Close_On_The_Face_Nearest_The_Door()
        {
            // Tường trái cửa mặt ở y = 0, tường phải dày hơn 100 (mặt ở y = 100); cửa mở ra.
            DoorSwingResult result = Close(B(4000, 3000, 0, 0, 3000, 0, 0, 0, 0, 1000, 0, 0, 1000, -1000, Quarter, 1900, -100, 0, 1900, 100, 0, 4000, 100, 0));

            Assert.Equal(12.0 - 0.21, Area(result.Boundary), 4);
            AssertSpan(result.Openings.Single(), new Vector2(1000, 0), new Vector2(1900, 0));
        }

        [Fact]
        public void Two_Doors_In_One_Room()
        {
            List<BulgePoint> boundary = B(4000, 3000, 0, 2000, 3000, 0, 2000, 2200, -Quarter, 1200, 3000, 0, 0, 3000, 0, 0, 0, 0, 1000, 0, 0, 1000, 900, -Quarter, 1900, 0, 0, 4000, 0, 0);

            DoorSwingResult result = Close(boundary);

            Assert.Equal(2, result.Closed);
            Assert.Equal(12.0, Area(result.Boundary), 4);
            Assert.Equal(2, result.Openings.Count);
            Assert.Contains(result.Openings, o => Math.Abs(o.Start.Y - 3000) < 1 && Math.Abs(o.Length - 800) < 1);
        }

        [Fact]
        public void Arc_Split_By_Another_Line_Still_Reads_As_One_Door()
        {
            // Nét khác chạm giữa cung: biên dò có thêm đỉnh ở 45°.
            const double eighth = 0.19891237;
            DoorSwingResult result = Close(Room(0, 0, 0, 1000, 0, 0, 1000, 900, -eighth, 1636.39610307, 636.39610307, -eighth, 1900, 0, 0));

            Assert.Equal(12.0, Area(result.Boundary), 4);
            Assert.Single(result.Openings);
        }

        private static readonly Dictionary<string, List<BulgePoint>> NotDoors = new Dictionary<string, List<BulgePoint>>
        {
            ["không có cung"] = Room(0, 0, 0, 1000, 0, 0, 1000, 200, 0, 1300, 200, 0, 1300, 0, 0),
            ["cột tròn gắn tường"] = Room(0, 0, 0, 1000, 0, -1, 1800, 0, 0),
            ["cột tròn, biên tách hai cung"] = Room(0, 0, 0, 1000, 0, -Quarter, 1400, 400, -Quarter, 1800, 0, 0),
            ["góc phòng bo tròn 900"] = B(4000, 3000, 0, 0, 3000, 0, 0, 900, Quarter, 900, 0, 0, 4000, 0, 0),
            ["vách kính cong góc tắm"] = B(4000, 3000, 0, 0, 3000, 0, 0, 900, 0, 350, 900, -Quarter, 900, 350, 0, 900, 0, 0, 4000, 0, 0),
            ["kệ góc tròn 400"] = B(4000, 3000, 0, 0, 3000, 0, 0, 400, -Quarter, 400, 0, 0, 4000, 0, 0),
            ["cửa sổ vòm lồi 120°"] = Room(0, 0, 0, 1000, 0, 0.57735, 2732, 0, 0),
            ["quầy bo góc 600"] = Room(0, 0, 0, 600, 0, 0, 600, 600, 0, 1200, 600, -Quarter, 1800, 0, 0),
            ["đo: tủ che mất nửa cung cửa"] = Room(0, 0, 0, 1000, 0, 0, 1000, 900, -0.22654, 1700, 565.685, 0, 1700, 1500, 0, 2300, 1500, 0, 2300, 0, 0),
            ["cung lớn hơn cánh cửa"] = Room(0, 0, 0, 1000, 0, 0, 1000, 2000, -Quarter, 3000, 0, 0),
        };

        public static IEnumerable<object[]> NotDoorCases => NotDoors.Keys.Select(k => new object[] { k });

        [Theory]
        [MemberData(nameof(NotDoorCases))]
        public void Other_Curves_Stay_As_Drawn(string name)
        {
            foreach (double angle in new[] { 0.0, 37 })
            {
                List<BulgePoint> source = Moved(NotDoors[name], angle, false);

                DoorSwingResult result = Close(source);

                Assert.Equal(0, result.Closed);
                Assert.Empty(result.Openings);
                Assert.Equal(source.Select(p => p.Point), result.Boundary.Select(p => p.Point));
            }
        }

        [Fact]
        public void Seed_Must_Stay_Inside()
        {
            // Bấm đúng vùng quét ngoài phòng của cửa mở ra: không khép (điểm bấm sẽ nằm ngoài phòng).
            DoorSwingResult result = Close(Doors["đo: mở ra, cánh thẳng má tường"], new Vector2(1300, -400));

            Assert.Equal(0, result.Closed);
        }

        [Fact]
        public void Read_Gives_A_Usable_Boundary_Even_With_A_40_Mm_Leaf()
        {
            List<BulgePoint> source = Doors["đo: mở vào, cánh dày 40"];
            List<Vector2> points = source.Select(p => p.Point).ToList();
            List<double> bulges = source.Select(p => p.Bulge).ToList();
            Assert.NotEmpty(RoomGeometry.Validate(points, true, bulges)); // cạnh 40 mm: trước đây cả phòng bị từ chối

            TracedBoundary? traced = DoorSwings.Read(points, bulges, new Vector2(3000, 2000));

            Assert.NotNull(traced);
            Assert.Equal(12.0, Math.Abs(Polyline2.SignedArea(traced!.Points)) / 1e6, 4);
            Assert.Single(traced.Openings);
        }

        [Fact]
        public void Read_Keeps_Small_Steps_And_Drops_Dust()
        {
            // Gờ cột 30 mm là hình thật; đỉnh lệch 0,2 mm là bụi.
            TracedBoundary? traced = DoorSwings.Read(
                new[] { new Vector2(4000, 3000), new Vector2(0, 3000), new Vector2(0, 0), new Vector2(2000, 0), new Vector2(2000, 30), new Vector2(4000, 30), new Vector2(4000, 30.2) }, null);

            Assert.NotNull(traced);
            Assert.Equal(6, traced!.Points.Count);
            Assert.Null(DoorSwings.Read(new[] { new Vector2(0, 0), new Vector2(200, 0), new Vector2(200, 200), new Vector2(0, 200) }, null)); // quá nhỏ
        }

        [Fact]
        public void Bad_Input_Is_Returned_As_Is()
        {
            Assert.Empty(DoorSwings.Close(Array.Empty<Vector2>(), null).Boundary);
            Assert.Null(DoorSwings.Read(Array.Empty<Vector2>(), null));
        }
    }
}
