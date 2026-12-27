using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    public class TempDimTests
    {
        private static Wall Line(double x0, double y0, double x1, double y1, double thickness = 200) =>
            new WallTemplate { Thickness = thickness, Justification = WallJustification.Center, Finishes = Bare() }
                .CreateWall(new[] { P(x0, y0), P(x1, y1) }, false, NewSettings());

        /// <summary>Không trát: các test dưới đo giữa MẶT LÕI (có trát → mặt lớp vữa, test riêng).</summary>
        private static WallFinishes Bare() => new WallFinishes { Left = WallFinish.None(), Right = WallFinish.None(), Top = WallFinish.None(), Bottom = WallFinish.None() };

        [Fact]
        public void WallDims_Nearest_Parallel_Each_Side()
        {
            Wall selected = Line(0, 3000, 6000, 3000);
            var others = new List<Wall>
            {
                Line(0, 0, 6000, 0),          // phải (dưới) 3000
                Line(0, 7000, 6000, 7000),    // trái (trên) 4000
                Line(0, 9000, 6000, 9000),    // xa hơn — bỏ
                Line(0, 0, 0, 9000),          // vuông góc — bỏ
            };

            List<TempDim> dims = TempDimRules.WallDims(selected, others);

            Assert.Equal(2, dims.Count);
            Assert.Equal(3800, dims[0].Value, 6); // mặt lõi → mặt lõi (tim 4000 − 100 − 100)
            Assert.Equal(2800, dims[1].Value, 6);
            Assert.Equal(3100, dims[0].From.Y, 6);
            Assert.Equal(6900, dims[0].To.Y, 6);
        }

        [Fact]
        public void WallDims_Measure_Between_Plaster_Faces_When_Walls_Have_Plaster()
        {
            // Người dùng 01/12: "dim ảo giữa các tường … khoảng cách giữa các lớp vữa nếu là tường có lớp vữa". Tường chọn trát hai mặt 15, tường dưới vẽ NGƯỢC chiều
            // (mặt trên của nó là mặt PHẢI theo chiều vẽ) trát phải 20, trái không trát; tường trên không trát.
            Wall selected = Line(0, 3000, 6000, 3000);
            selected.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);
            selected.Finishes.Right = new WallFinish(FinishType.Inner, 15, true, 0);
            Wall below = Line(6000, 0, 0, 0);
            below.Finishes.Right = new WallFinish(FinishType.Inner, 20, true, 0);
            below.Finishes.Left = WallFinish.None();
            Wall above = Line(0, 7000, 6000, 7000);
            above.Finishes.Left = WallFinish.None();
            above.Finishes.Right = WallFinish.None();

            List<TempDim> dims = TempDimRules.WallDims(selected, new[] { below, above });

            Assert.Equal(2, dims.Count);
            Assert.Equal(3785, dims[0].Value, 6); // trên: 4000 − 100 − 15 (vữa tường chọn) − 100 (tường trên không trát)
            Assert.Equal(2765, dims[1].Value, 6); // dưới: 3000 − 100 − 15 − 100 − 20 (vữa mặt trên tường dưới)
            Assert.Equal(3115, dims[0].From.Y, 6);
            Assert.Equal(120, dims[1].To.Y, 6);

            Vector2 delta = TempDimRules.WallMoveFor(dims[1], 2865); // gõ số trên dim mặt vữa → dời đúng 100
            Assert.Equal(100, delta.Y, 6);
        }

        [Fact]
        public void WallMoveFor_Moves_To_Requested_Distance()
        {
            Wall selected = Line(0, 3000, 6000, 3000);
            List<TempDim> dims = TempDimRules.WallDims(selected, new[] { Line(0, 0, 6000, 0) });

            Vector2 delta = TempDimRules.WallMoveFor(dims[0], 3100); // thông thủy 2800 → 3100: tường lên 300
            TempDimRules.Translate(selected, delta);

            Assert.Equal(3300, selected.Path[0].Y, 6);
        }

        [Fact]
        public void MoveWall_Drags_Attached_Ends()
        {
            Wall selected = Line(0, 3000, 6000, 3000);
            Wall tee = Line(2000, 0, 2000, 3000);       // chữ T: đầu cuối chạm tim tường chọn
            Wall far = Line(9000, 0, 9000, 3000);       // không nối

            List<Wall> changed = TempDimRules.MoveWall(selected, new Vector2(0, 500), new[] { tee, far });

            Assert.Single(changed);
            Assert.Equal(3500, tee.Path[1].Y, 6);
            Assert.Equal(3000, far.Path[1].Y, 6);
        }

        [Fact]
        public void DoorDims_And_Station()
        {
            Wall wall = Line(0, 0, 5000, 0);
            WallOpening door = new OpeningTemplate { Width = 900 }.CreateOpening(2000, OpeningHinge.Start, OpeningSwing.Left);
            WallPathFrame frame = WallGripRules.FrameOf(wall);

            List<TempDim> dims = TempDimRules.DoorDims(frame, door, 0, 5000, 300);

            Assert.Equal(1550, dims[0].Value, 6);
            Assert.Equal(2550, dims[1].Value, 6);
            Assert.Equal(1200 + 450, TempDimRules.DoorStationFor(dims[0], door, 0, 5000, 1200), 6);
            Assert.Equal(5000 - 1000 - 450, TempDimRules.DoorStationFor(dims[1], door, 0, 5000, 1000), 6);
        }

        [Fact]
        public void Snap_Rounds_To_Step()
        {
            Assert.Equal(1245, TempDimRules.Snap(1247, 5), 6);
            Assert.Equal(1250, TempDimRules.Snap(1247, 10), 6);
            Assert.Equal(1247.3, TempDimRules.Snap(1247.3, 0), 6);
        }

        [Fact]
        public void WallDims_Both_Sides_On_One_Line()
        {
            // Ảnh 29/10: tường bên trái ngắn (chồng một phần), tường bên phải dài → hai dim lệch độ cao. Nay cùng một đường, ở giữa phần chồng chung.
            Wall selected = Line(3000, 0, 3000, 6000);
            var others = new List<Wall> { Line(0, 0, 0, 4000), Line(7000, 2000, 7000, 9000) };

            List<TempDim> dims = TempDimRules.WallDims(selected, others);

            Assert.Equal(2, dims.Count);
            Assert.Equal(dims[0].From.Y, dims[1].From.Y, 6);
            Assert.Equal(3000, dims[0].From.Y, 6); // giữa tường chọn (3000) nằm trong phần chung 2000..4000
        }

        private const double H = 100; // cao chữ dim tạm trong test

        private static bool TextsOverlap(TempDim a, TempDim b)
        {
            // Khung số gần đúng (như TempDimLayout): dọc nét nửa dài, ngang nửa cao chữ.
            static (double X0, double X1, double Y0, double Y1) Box(TempDim d)
            {
                Vector2 c = d.LabelPoint(H);
                double half = System.Math.Max(0.5 * H, d.Text.Length * 0.3 * H);
                bool vertical = System.Math.Abs((d.To - d.From).X) < 1e-6;
                return vertical ? (c.X - (0.5 * H), c.X + (0.5 * H), c.Y - half, c.Y + half) : (c.X - half, c.X + half, c.Y - (0.5 * H), c.Y + (0.5 * H));
            }

            var p = Box(a);
            var q = Box(b);
            return p.X0 < q.X1 && q.X0 < p.X1 && p.Y0 < q.Y1 && q.Y0 < p.Y1;
        }

        [Fact]
        public void WallDims_Do_Not_Sit_On_Crossing_Wall()
        {
            // Ảnh 07/11: tường ngang (giữa đoạn x = 0) cắt qua tường đứng x = 0; phía trên tường song song chỉ bắt đầu từ góc với tường đứng → dim cũ nằm ĐÈ lên tường đứng.
            Wall selected = Line(-3000, 0, 3000, 0, 100);
            var others = new List<Wall>
            {
                Line(0, -1500, 0, 1000, 100),     // tường đứng cắt qua
                Line(0, 1000, 3000, 1000, 100),   // phía trên, bắt đầu ở góc
                Line(-3000, -1500, 0, -1500, 100), // phía dưới, kết thúc ở góc
            };

            List<TempDim> dims = TempDimRules.WallDims(selected, others, H);

            Assert.Equal(2, dims.Count);
            foreach (TempDim dim in dims)
            {
                // Nét dim (đứng) cách thân tường đứng (|x| ≤ 50) ít nhất 1,5 × cao chữ.
                Assert.True(System.Math.Abs(dim.From.X) >= 50 + (1.5 * H) - 1e-6, $"dim ở x = {dim.From.X} đè / sát tường đứng");
            }

            Assert.True(dims[0].From.X > 0); // phía trên chỉ có tường từ x = 0 → 3000
            Assert.True(dims[1].From.X < 0);
        }

        [Fact]
        public void WallDims_Closed_Room_No_Duplicates_And_No_Touching_Text()
        {
            // Ảnh 07/11 "dính chữ": phòng kín 3800 × 2800 thông thủy — dim đứng và dim ngang cùng ở tâm phòng, số chồng lên nhau; mỗi khoảng còn hiện hai lần.
            Wall room = new WallTemplate { Thickness = 100, Justification = WallJustification.Center, Finishes = Bare() }
                .CreateWall(new[] { P(0, 0), P(3900, 0), P(3900, 2900), P(0, 2900) }, true, NewSettings());

            List<TempDim> dims = TempDimRules.WallDims(room, new List<Wall>(), H);

            Assert.Equal(2, dims.Count);
            Assert.Contains(dims, d => System.Math.Abs(d.Value - 2800) < 1e-6);
            Assert.Contains(dims, d => System.Math.Abs(d.Value - 3800) < 1e-6);
            Assert.False(TextsOverlap(dims[0], dims[1]), "hai số dim dính nhau");
        }

        [Fact]
        public void WallDims_Prefer_Alignment_With_Parallel_Dims()
        {
            // Chữ U mở lên: cánh trái x = 0 (y 4000 → 0, giữa y = 2000), đáy y = 0, cánh phải x = 6000 NGẮN (y 0 → 2400, giữa y = 1200) + tường ngoài song song
            // từng cánh. Không ưu tiên thẳng hàng thì dim cánh phải nằm ở y = 1200, lệch dim cánh trái.
            Wall u = new WallTemplate { Thickness = 100, Justification = WallJustification.Center, Finishes = Bare() }
                .CreateWall(new[] { P(0, 4000), P(0, 0), P(6000, 0), P(6000, 2400) }, false, NewSettings());
            var others = new List<Wall> { Line(-2000, 0, -2000, 6000, 100), Line(8000, -2000, 8000, 3000, 100) };

            List<TempDim> dims = TempDimRules.WallDims(u, others, H);

            List<TempDim> horizontal = dims.Where(d => System.Math.Abs((d.To - d.From).Y) < 1e-6).ToList();
            Assert.Equal(3, horizontal.Count); // cánh trái: tới tường ngoài + tới cánh phải; cánh phải: tới tường ngoài (dim trùng cánh phải → trái bỏ)
            Assert.All(horizontal, d => Assert.Equal(horizontal[0].From.Y, d.From.Y, 6)); // một đường chung
        }

        [Fact]
        public void WallDims_Keep_Dim_When_No_Clear_Place()
        {
            // Tường vuông góc phủ kín phần chồng → không chỗ sạch, vẫn có dim (cách cũ) để Tab / gõ số vẫn dùng được.
            Wall selected = Line(0, 0, 400, 0, 100);
            var others = new List<Wall> { Line(0, 1000, 400, 1000, 100), Line(200, -500, 200, 1500, 100) };

            List<TempDim> dims = TempDimRules.WallDims(selected, others, H);

            Assert.Single(dims);
            Assert.Equal(900, dims[0].Value, 6);
        }

        [Fact]
        public void WallDims_Bent_Wall_Has_Dims_Per_Segment_And_Moves_One_Segment()
        {
            // Ảnh 29/10: tường gấp khúc chọn vào không có dim. Chữ L: đoạn dọc x = 0 (y 6000 → 2000), đoạn ngang y = 2000 (x 0 → 5000).
            Wall bent = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, Finishes = Bare() }
                .CreateWall(new[] { P(0, 6000), P(0, 2000), P(5000, 2000) }, false, NewSettings());
            var others = new List<Wall> { Line(-3000, 0, -3000, 8000), Line(-4000, 0, 6000, 0) };

            List<TempDim> dims = TempDimRules.WallDims(bent, others);

            TempDim vertical = Assert.Single(dims, d => d.Segment == 0);
            TempDim horizontal = Assert.Single(dims, d => d.Segment == 1);
            Assert.Equal(2800, vertical.Value, 6);   // tới tường x = −3000
            Assert.Equal(1800, horizontal.Value, 6); // tới tường y = 0

            // Gõ 1500 vào dim của đoạn ngang: chỉ đoạn ngang hạ xuống 300; góc trượt dọc đoạn dọc, đầu hở dời thẳng.
            Vector2 delta = TempDimRules.WallMoveFor(horizontal, 1500);
            TempDimRules.MoveWall(bent, delta, others, horizontal.Segment);
            Assert.Equal(6000, bent.Path[0].Y, 6);
            Assert.Equal(0, bent.Path[1].X, 6);
            Assert.Equal(1700, bent.Path[1].Y, 6);
            Assert.Equal(5000, bent.Path[2].X, 6);
            Assert.Equal(1700, bent.Path[2].Y, 6);
        }

        [Fact]
        public void Moving_A_Side_Takes_Its_Doors_Straight_Along()
        {
            // Robot 26/12: gõ dim dời cạnh phải phòng 1 m thì cửa trên cạnh đó trượt lên 118 mm (hai đỉnh dời lần lượt, giữa chừng cạnh bị xiên).
            Wall room = new WallTemplate { Thickness = 100, Justification = WallJustification.Center, Finishes = Bare() }
                .CreateWall(new[] { P(0, 0), P(5000, 0), P(5000, 4000), P(0, 4000) }, true, NewSettings());
            WallOpening side = new OpeningTemplate { Width = 900 }.CreateOpening(5000 + 2000, OpeningHinge.Start, OpeningSwing.Left);
            WallOpening below = new OpeningTemplate { Width = 900 }.CreateOpening(1500, OpeningHinge.Start, OpeningSwing.Left);
            WallOpening above = new OpeningTemplate { Width = 900 }.CreateOpening(9000 + 3000, OpeningHinge.Start, OpeningSwing.Left);
            room.Openings.AddRange(new[] { side, below, above });

            TempDimRules.MoveWall(room, P(-1000, 0), new Wall[0], 1);

            Vector2 Center(WallOpening door) => WallGripRules.PointAtStation(WallGripRules.FrameOf(room), door.Station)!.Value;
            Assert.Equal(4000, room.Path[1].X, 6);
            Assert.Equal(4000, room.Path[2].X, 6);
            Assert.Equal(0, Center(side).DistanceTo(P(4000, 2000)), 6);
            Assert.Equal(0, Center(below).DistanceTo(P(1500, 0)), 6);
            Assert.Equal(0, Center(above).DistanceTo(P(2000, 4000)), 6);
        }
    }
}
