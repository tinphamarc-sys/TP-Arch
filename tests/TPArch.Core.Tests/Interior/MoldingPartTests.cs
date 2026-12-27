using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Người dùng sửa chỉ trần trên mặt bằng bằng lệnh AutoCAD: đọc lại số liệu theo hình, nét nào người dùng sửa riêng thì của người dùng (AGENTS mục 29, 37).</summary>
    public class MoldingPartTests
    {
        /// <summary>CT1 rộng 60: gân cách tường 6, 12, 54.</summary>
        private static CeilingMolding Molding(bool wallLeft) => new CeilingMolding
        {
            Id = "m", Kind = MoldingKinds.Plan, Profile = MoldingProfiles.BuiltIn.First(p => p.Code == "CT1"), Width = 60, Height = 80, WallLeft = wallLeft,
        };

        private static List<BulgePoint> Path(params double[] xy) => Enumerable.Range(0, xy.Length / 2).Select(i => new BulgePoint(new Vector2(xy[2 * i], xy[(2 * i) + 1]), 0)).ToList();

        /// <summary>Mép chỉ quanh phòng 4 × 3 m, vẽ ngược chiều kim đồng hồ: tường bên phải.</summary>
        private static List<BulgePoint> Room() => Path(60, 60, 3940, 60, 3940, 2940, 60, 2940);

        private static List<BulgePoint> Straight() => Path(0, 0, 2000, 0);

        private static List<BulgePoint> Moved(IEnumerable<BulgePoint> shape, PlanarMap map) => shape.Select(p => new BulgePoint(map.Apply(p.Point), map.Mirrored ? -p.Bulge : p.Bulge)).ToList();

        /// <summary>Nét phụ đang có trên bản vẽ, handle 100, 101… theo thứ tự tool ghi; <paramref name="map"/> = đi cùng mép.</summary>
        private static List<MoldingPartNow> Now(CeilingMolding molding, List<BulgePoint> edge, bool closed, PlanarMap? map = null) =>
            MoldingEditRules.PartsOf(molding, edge, closed).Select((p, i) => new MoldingPartNow(100 + i, map is null ? p.Shape : Moved(p.Shape, map), p.Closed)).ToList();

        private static PlanarMap Move(double x, double y) => new PlanarMap(new Vector2(0, 0), new Vector2(x, y), 0);

        private static PlanarMap Turn(double degrees) => new PlanarMap(new Vector2(0, 0), new Vector2(0, 0), degrees * Math.PI / 180);

        /// <summary>Lật qua trục đứng X = <paramref name="x"/>.</summary>
        private static PlanarMap FlipX(double x) => new PlanarMap(new Vector2(0, 0), new Vector2(2 * x, 0), Math.PI, 1, true);

        /// <summary>Lật qua trục ngang Y = <paramref name="y"/>.</summary>
        private static PlanarMap FlipY(double y) => new PlanarMap(new Vector2(0, 0), new Vector2(0, 2 * y), 0, 1, true);

        private static PlanarMap Scale(double factor) => new PlanarMap(new Vector2(0, 0), new Vector2(0, 0), 0, factor);

        private static MoldingEdit Read(CeilingMolding molding, List<BulgePoint> before, List<BulgePoint> now, bool closed, List<MoldingPartNow> parts, string? command = null,
            IEnumerable<string>? gone = null, List<MoldingPartNow>? strays = null, int rules = MoldingEditRules.LineRules) =>
            MoldingEditRules.Read(molding, before, closed, gone, now, closed, parts, strays, rules, command);

        private static readonly List<MoldingPartNow> None = new List<MoldingPartNow>();

        /// <summary>Mọi nét phụ tool vẽ theo số liệu mới nằm đúng chỗ nét đang có: vẽ lại không đổi gì trên màn hình.</summary>
        private static void AssertStill(CeilingMolding molding, MoldingEdit edit, List<BulgePoint> now, bool closed, List<MoldingPartNow> parts)
        {
            CeilingMolding after = molding.Clone();
            edit.ApplyTo(after);
            List<MoldingPart> drawn = MoldingEditRules.PartsOf(after, now, closed);
            Assert.Equal(parts.Count, edit.Kept.Count);
            foreach (MoldingPart part in drawn)
            {
                Assert.True(MoldingEditRules.Same(part, parts.Single(p => p.Key == edit.Kept[part.Role])), part.Role);
            }
        }

        [Fact]
        public void Roles_Name_Every_Line()
        {
            Assert.Equal(new[] { "r0", "r1", "r2", "a", "b", "w" }, MoldingEditRules.PartsOf(Molding(true), Straight(), false).Select(p => p.Role));
            Assert.Equal(new[] { "r0", "r1", "r2", "w", "c0", "c1", "c2", "c3" }, MoldingEditRules.PartsOf(Molding(false), Room(), true).Select(p => p.Role));
            Assert.Equal(new[] { true, true, true, false, false, false }, MoldingEditRules.PartsOf(Molding(true), Straight(), false).Select(p => p.Rib));
        }

        [Theory]
        [InlineData(null, true)]
        [InlineData("", true)]
        [InlineData("MOVE", true)]
        [InlineData("erase", true)]
        [InlineData("_.COPY", true)]
        [InlineData("-BLOCK", true)]
        [InlineData("JOIN", false)] // nối từng nét: bấm nét nào lấy nét đó
        [InlineData("TRIM", false)]
        [InlineData("HATCH", false)]
        [InlineData("TPA_CEILING_MOLDING_EDIT", false)]
        public void One_Click_Takes_The_Whole_Molding_In_Commands_That_Edit_Whole_Things(string? command, bool whole) => Assert.Equal(whole, MoldingPickRules.PicksWhole(command));

        [Theory]
        [InlineData(null, true)]
        [InlineData("ERASE", true)]
        [InlineData("_.MOVE", true)]
        [InlineData("STRETCH", false)] // khung của STRETCH chọn từng đỉnh
        [InlineData("_.stretch", false)]
        [InlineData("TRIM", false)]
        public void A_Window_Over_The_Edge_Takes_The_Whole_Molding_Except_In_Stretch(string? command, bool whole) => Assert.Equal(whole, MoldingPickRules.FramePicksWhole(command));

        [Fact]
        public void Skirting_Has_No_Parts()
        {
            CeilingMolding floor = Molding(true);
            floor.Place = MoldingPlaces.Floor;
            Assert.Empty(MoldingEditRules.PartsOf(floor, Straight(), false));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Everything_Moved_Or_Turned_Changes_Nothing(bool whole)
        {
            foreach (PlanarMap map in new[] { Move(700, -300), Turn(30), Turn(180) })
            {
                foreach ((List<BulgePoint> before, bool closed, bool left) in new[] { (Room(), true, false), (Straight(), false, true) })
                {
                    CeilingMolding molding = Molding(left);
                    List<BulgePoint> now = Moved(before, map);
                    List<MoldingPartNow> parts = Now(molding, before, closed, whole ? map : null); // false: chỉ dời mép, nét phụ còn ở chỗ cũ
                    MoldingEdit edit = Read(molding, before, now, closed, parts, "MOVE");
                    Assert.False(edit.Mirrored);
                    Assert.Equal(1, edit.Factor);
                    Assert.Empty(edit.Own);
                    Assert.Empty(edit.Gone);
                    Assert.Empty(edit.Extra);
                    Assert.Equal(parts.Count, edit.Kept.Count);
                    if (whole)
                    {
                        AssertStill(molding, edit, now, closed, parts);
                    }
                }
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Mirrored_Room_Puts_The_Wall_On_The_Other_Side(bool whole)
        {
            CeilingMolding molding = Molding(false);
            List<BulgePoint> now = Moved(Room(), FlipX(5000));
            List<MoldingPartNow> parts = Now(molding, Room(), true, whole ? FlipX(5000) : null);
            MoldingEdit edit = Read(molding, Room(), now, true, parts, whole ? null : "GRIP_STRETCH"); // mép có góc: hình đủ nói, không cần tên lệnh
            Assert.True(edit.Mirrored);
            Assert.Empty(edit.Own);
            if (whole)
            {
                AssertStill(molding, edit, now, true, parts);
            }

            edit.ApplyTo(molding);
            Assert.True(molding.WallLeft);
            Assert.Equal(60, molding.Width);
        }

        [Fact]
        public void Mirrored_Straight_Molding_Is_Told_By_Its_Lines()
        {
            // Mép một đoạn thẳng: lật qua trục đứng với xoay 180 độ ra cùng một mép, chỉ gân nói được.
            CeilingMolding molding = Molding(true);
            List<BulgePoint> now = Moved(Straight(), FlipX(1000));
            Assert.True(now[0].Point.IsEqualTo(new Vector2(2000, 0), 1e-9));
            List<MoldingPartNow> flipped = Now(molding, Straight(), false, FlipX(1000));
            MoldingEdit edit = Read(molding, Straight(), now, false, flipped);
            Assert.True(edit.Mirrored);
            AssertStill(molding, edit, now, false, flipped);

            var half = new PlanarMap(new Vector2(1000, 0), new Vector2(1000, 0), Math.PI);
            List<MoldingPartNow> turned = Now(molding, Straight(), false, half);
            Assert.False(Read(molding, Straight(), Moved(Straight(), half), false, turned, "MIRROR").Mirrored);
        }

        [Fact]
        public void Mirrored_Edge_Alone_Is_Told_By_The_Command()
        {
            CeilingMolding molding = Molding(true);
            List<BulgePoint> now = Moved(Straight(), FlipX(3000));
            List<MoldingPartNow> parts = Now(molding, Straight(), false); // chỉ chọn mép để lật
            Assert.True(Read(molding, Straight(), now, false, parts, "MIRROR").Mirrored);
            Assert.True(Read(molding, Straight(), now, false, parts, "GRIP_MIRROR").Mirrored);
            Assert.False(Read(molding, Straight(), now, false, parts, "ROTATE").Mirrored);
        }

        [Fact]
        public void Lines_Flipped_Over_The_Edge_Itself()
        {
            // Lật cả chỉ qua chính mép của nó: mép đứng yên, mọi nét phụ sang bên kia.
            CeilingMolding molding = Molding(true);
            List<MoldingPartNow> parts = Now(molding, Straight(), false, FlipY(0));
            MoldingEdit edit = Read(molding, Straight(), Straight(), false, parts, "MIRROR");
            Assert.True(edit.Mirrored);
            AssertStill(molding, edit, Straight(), false, parts);
        }

        [Fact]
        public void One_Line_Flipped_Alone_Is_The_Users()
        {
            CeilingMolding molding = Molding(true);
            List<MoldingPartNow> parts = Now(molding, Straight(), false);
            parts[1] = new MoldingPartNow(parts[1].Key, Moved(parts[1].Shape!, FlipY(0)), false);
            MoldingEdit edit = Read(molding, Straight(), Straight(), false, parts, "MIRROR");
            Assert.False(edit.Mirrored);
            Assert.Equal(new[] { parts[1].Key }, edit.Own);
            Assert.Equal(new[] { "r1" }, edit.Gone);
        }

        [Fact]
        public void Mirror_Command_On_The_Last_Line_Left_Does_Not_Flip_The_Molding()
        {
            CeilingMolding molding = Molding(true);
            var gone = new[] { "r0", "r2", "a", "b", "w" };
            MoldingPartNow only = Now(molding, Straight(), false)[1];
            MoldingEdit edit = Read(molding, Straight(), Straight(), false, new List<MoldingPartNow> { new MoldingPartNow(only.Key, Moved(only.Shape!, Move(0, 500)), false) }, "MIRROR", gone);
            Assert.False(edit.Mirrored);
            Assert.Equal(new[] { only.Key }, edit.Own);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Scaled_Molding_Grows_With_The_Drawing(bool whole)
        {
            foreach ((List<BulgePoint> before, bool closed, bool left) in new[] { (Room(), true, false), (Straight(), false, true) })
            {
                CeilingMolding molding = Molding(left);
                List<BulgePoint> now = Moved(before, Scale(1.5));
                List<MoldingPartNow> parts = Now(molding, before, closed, whole ? Scale(1.5) : null);
                MoldingEdit edit = Read(molding, before, now, closed, parts, "SCALE");
                Assert.Equal(1.5, edit.Factor, 6);
                if (whole)
                {
                    AssertStill(molding, edit, now, closed, parts);
                }

                edit.ApplyTo(molding);
                Assert.Equal(90, molding.Width);
                Assert.Equal(120, molding.Height);
            }
        }

        [Fact]
        public void Scaled_And_Mirrored_In_One_Go()
        {
            CeilingMolding molding = Molding(false);
            var map = new PlanarMap(new Vector2(0, 0), new Vector2(9000, 0), Math.PI, 2, true);
            List<MoldingPartNow> parts = Now(molding, Room(), true, map);
            MoldingEdit edit = Read(molding, Room(), Moved(Room(), map), true, parts);
            Assert.True(edit.Mirrored);
            Assert.Equal(2, edit.Factor, 6);
            AssertStill(molding, edit, Moved(Room(), map), true, parts);
        }

        [Fact]
        public void Skirting_Keeps_Its_Size_But_Changes_Side()
        {
            CeilingMolding floor = Molding(false);
            floor.Place = MoldingPlaces.Floor;
            MoldingEdit edit = Read(floor, Room(), Moved(Room(), new PlanarMap(new Vector2(0, 0), new Vector2(0, 0), 0, 1.5, true)), true, new List<MoldingPartNow>());
            edit.ApplyTo(floor);
            Assert.True(floor.WallLeft);
            Assert.Equal(60, floor.Width);
            Assert.Equal(80, floor.Height);
        }

        [Theory]
        [InlineData(3000)]
        [InlineData(2000.5)]
        [InlineData(1200)]
        public void Longer_Straight_Edge_Is_Not_Scaled(double length)
        {
            // Kéo một đầu mép: hình mới cũng là phóng của hình cũ, nhưng cỡ chỉ không đổi; nét phụ nắn theo (nét kéo cùng thì đã đúng chỗ).
            CeilingMolding molding = Molding(true);
            List<BulgePoint> now = Path(0, 0, length, 0);
            MoldingEdit grip = Read(molding, Straight(), now, false, Now(molding, Straight(), false), "GRIP_STRETCH");
            Assert.Equal(1, grip.Factor);
            Assert.False(grip.Mirrored);
            Assert.Equal(6, grip.Kept.Count);
            Assert.Empty(grip.Own);

            List<MoldingPartNow> stretched = MoldingEditRules.PartsOf(molding, now, false).Select((p, i) => new MoldingPartNow(100 + i, p.Shape, false)).ToList();
            MoldingEdit window = Read(molding, Straight(), now, false, stretched, "SCALE"); // tên lệnh không cãi được hình
            Assert.Equal(1, window.Factor);
            AssertStill(molding, window, now, false, stretched);
        }

        [Fact]
        public void Pulled_Corner_Takes_Every_Line_Along()
        {
            CeilingMolding molding = Molding(false);
            List<BulgePoint> now = Path(60, 60, 5000, 60, 3940, 2940, 60, 2940);
            MoldingEdit edit = Read(molding, Room(), now, true, Now(molding, Room(), true), "GRIP_STRETCH");
            Assert.Equal(8, edit.Kept.Count);
            Assert.Empty(edit.Own);
            Assert.Empty(edit.Gone);
        }

        [Fact]
        public void Line_Moved_Alone_Is_The_Users_And_Is_Not_Drawn_Again()
        {
            CeilingMolding molding = Molding(false);
            List<MoldingPartNow> parts = Now(molding, Room(), true);
            parts[2] = new MoldingPartNow(parts[2].Key, Moved(parts[2].Shape!, Move(0, 40)), true);
            MoldingEdit edit = Read(molding, Room(), Room(), true, parts, "MOVE");
            Assert.Equal(new[] { parts[2].Key }, edit.Own);
            Assert.Equal(new[] { "r2" }, edit.Gone);
            Assert.Equal(7, edit.Kept.Count);

            // Lần sau dời cả chỉ: vai đã bỏ vẫn bỏ, các nét còn lại đúng vai.
            List<MoldingPartNow> rest = parts.Where(p => p.Key != parts[2].Key).ToList();
            List<BulgePoint> now = Moved(Room(), Move(500, 0));
            MoldingEdit next = Read(molding, Room(), now, true, rest, "MOVE", edit.Gone);
            Assert.Equal(new[] { "r2" }, next.Gone);
            Assert.Equal(rest[2].Key, next.Kept["w"]);
            Assert.Equal(rest[3].Key, next.Kept["c0"]);
        }

        [Fact]
        public void Erased_Line_Stays_Erased()
        {
            CeilingMolding molding = Molding(false);
            List<MoldingPartNow> parts = Now(molding, Room(), true);
            parts[5] = new MoldingPartNow(parts[5].Key, null, false);
            MoldingEdit edit = Read(molding, Room(), Room(), true, parts, "ERASE");
            Assert.Equal(new[] { "c1" }, edit.Gone);
            Assert.Empty(edit.Own);
            Assert.False(edit.Kept.ContainsKey("c1"));
            Assert.Equal(7, edit.Kept.Count);
        }

        [Fact]
        public void Copied_Lines_Belong_To_The_Copied_Edge()
        {
            CeilingMolding molding = Molding(true);
            List<BulgePoint> now = Moved(Straight(), Move(0, 5000));
            List<MoldingPartNow> strays = Now(molding, Straight(), false, Move(0, 5000));
            strays.RemoveAt(4); // người dùng chép thiếu một nét
            strays.Add(new MoldingPartNow(900, Path(0, 9000, 10, 9000), false)); // nét của bản chép khác
            MoldingEdit edit = Read(molding, Straight(), now, false, None, "COPY", null, strays);
            Assert.Equal(new[] { "a", "r0", "r1", "r2", "w" }, edit.Kept.Keys.OrderBy(r => r, StringComparer.Ordinal));
            Assert.Empty(edit.Own);
            Assert.Empty(edit.Gone); // nét thiếu thì vẽ bù
            Assert.Empty(edit.Extra);
        }

        [Fact]
        public void Mirrored_Copy_Is_Told_By_Its_Lines()
        {
            CeilingMolding molding = Molding(true);
            List<BulgePoint> now = Moved(Straight(), FlipY(300));
            List<MoldingPartNow> strays = Now(molding, Straight(), false, FlipY(300));
            MoldingEdit edit = Read(molding, Straight(), now, false, None, null, new[] { "b" }, strays);
            Assert.True(edit.Mirrored);
            Assert.Empty(edit.Gone); // nét gốc đã bỏ mà bản chép lại có (chép trước khi bỏ) → có
            AssertStill(molding, edit, now, false, strays);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Broken_Edge_Shares_The_Pieces_Of_Its_Lines(bool all)
        {
            // BREAK / TRIM khoét giữa: nét gốc còn khúc đầu, khúc sau thành nét mới. all: khoét cả mép lẫn các nét phụ; không thì chỉ khoét mép.
            CeilingMolding molding = Molding(true);
            List<BulgePoint> head = Path(0, 0, 800, 0), tail = Path(1000, 0, 2000, 0);
            List<MoldingPartNow> parts = Now(molding, Straight(), false), pieces = new List<MoldingPartNow>();
            if (all)
            {
                foreach (string role in new[] { "r0", "r1", "r2", "w" })
                {
                    int i = MoldingEditRules.PartsOf(molding, Straight(), false).FindIndex(p => p.Role == role);
                    List<BulgePoint> line = parts[i].Shape!.ToList();
                    double y = line[0].Point.Y;
                    bool forward = line[0].Point.X < line[1].Point.X;
                    parts[i] = new MoldingPartNow(parts[i].Key, forward ? Path(line[0].Point.X, y, 800, y) : Path(800, y, line[1].Point.X, y), false);
                    pieces.Add(new MoldingPartNow(200 + i, forward ? Path(1000, y, line[1].Point.X, y) : Path(line[0].Point.X, y, 1000, y), false));
                }
            }

            MoldingEdit first = Read(molding, Straight(), head, false, parts, "BREAK", null, pieces);
            Assert.Equal(1, first.Factor);
            Assert.Equal(6, first.Kept.Count);
            Assert.All(parts, p => Assert.Contains(p.Key, first.Kept.Values));
            Assert.Empty(first.Own);
            Assert.Empty(first.Extra);

            MoldingEdit second = Read(molding, Straight(), tail, false, None, "BREAK", null, pieces);
            Assert.Equal(1, second.Factor);
            Assert.False(second.Mirrored);
            Assert.Equal(all ? new[] { "r0", "r1", "r2", "w" } : new string[0], second.Kept.Keys.OrderBy(r => r, StringComparer.Ordinal));
            Assert.Equal(all ? 0 : (double?)null, first.Ends?.End);   // cắt cả dải: đầu ở chỗ cắt vuông, đầu kia vẫn vát
            Assert.Equal(all ? 1 : (double?)null, first.Ends?.Start);
            Assert.Equal(all ? 0 : (double?)null, second.Ends?.Start);
            Assert.Equal(all ? 1 : (double?)null, second.Ends?.End);
            Assert.Empty(second.Gone); // nét đầu chỉ ở chỗ cắt: vẽ mới
        }

        /// <summary>Khoét cạnh dưới (y nhỏ) của một nét khép kín quanh phòng: hở ra giữa hai chỗ cắt, mỗi chỗ xiên theo độ nghiêng của nó (từ mép y = 60 vào tường).</summary>
        private static List<BulgePoint> Opened(IReadOnlyList<BulgePoint> ring, double from, double fromCut, double to, double toCut)
        {
            double x0 = ring.Min(p => p.Point.X), x1 = ring.Max(p => p.Point.X), y0 = ring.Min(p => p.Point.Y), y1 = ring.Max(p => p.Point.Y), deep = 60 - y0;
            return Path(from - (fromCut * deep), y0, x1, y0, x1, y1, x0, y1, x0, y0, to + (toCut * deep), y0);
        }

        [Theory]
        [InlineData(0, 0, true)]
        [InlineData(1, 1, false)]
        [InlineData(1, 0, false)]
        [InlineData(0.5774, -0.25, false)]
        public void Ring_Cut_Open_Ends_Where_The_User_Cut_It(double startCut, double endCut, bool square)
        {
            // TRIM ngang (hoặc chéo) cả dải ở chỗ đặt tủ: mọi nét dừng đúng chỗ cắt, tool không vát lại 45°.
            CeilingMolding molding = Molding(false);
            List<BulgePoint> now = Opened(Room(), 2000, startCut, 1000, endCut);
            List<MoldingPartNow> parts = Now(molding, Room(), true).Select(p => p.Closed ? new MoldingPartNow(p.Key, Opened(p.Shape!, 2000, startCut, 1000, endCut), false) : p).ToList();
            MoldingEdit edit = MoldingEditRules.Read(molding, Room(), true, null, now, false, parts, null, MoldingEditRules.LineRules, "TRIM");
            Assert.Empty(edit.Own);
            Assert.Empty(edit.Extra);
            Assert.Empty(edit.Gone);
            edit.ApplyTo(molding);
            Assert.Equal(square, molding.SquareEnds);
            Assert.Equal(startCut, molding.Ends.Start, 4);
            Assert.Equal(endCut, molding.Ends.End, 4);
            List<MoldingPart> drawn = MoldingEditRules.PartsOf(molding, now, false);
            Assert.Equal(new[] { "a", "b" }, drawn.Select(p => p.Role).Where(r => !edit.Kept.ContainsKey(r))); // chỉ thêm nét khép hai đầu
            Assert.All(drawn.Where(p => edit.Kept.ContainsKey(p.Role)), p => Assert.True(MoldingEditRules.Same(p, parts.Single(n => n.Key == edit.Kept[p.Role])), p.Role));
        }

        [Fact]
        public void Only_The_End_That_Was_Cut_Changes()
        {
            CeilingMolding molding = Molding(true);
            List<MoldingPartNow> parts = Now(molding, Straight(), false);
            List<BulgePoint> now = Path(0, 0, 1200, 0);
            parts = parts.Select((p, i) => i == 4 ? new MoldingPartNow(p.Key, null, false) // nét đầu chỉ ở đầu bị cắt bỏ: người dùng xóa theo
                : i == 3 ? p : new MoldingPartNow(p.Key, Path(Math.Min(p.Shape![0].Point.X, p.Shape[1].Point.X), p.Shape[0].Point.Y, 1200, p.Shape[0].Point.Y), false)).ToList();
            MoldingEdit edit = Read(molding, Straight(), now, false, parts, "TRIM");
            Assert.Equal(1, edit.Factor);
            Assert.False(edit.IsQuiet(new string[0]));
            edit.ApplyTo(molding);
            Assert.False(molding.SquareEnds);
            Assert.Null(molding.CutStart);
            Assert.Equal(0, molding.CutEnd);
            Assert.Equal(new[] { "b" }, edit.Gone);
            Assert.All(MoldingEditRules.PartsOf(molding, now, false).Where(p => p.Role != "b"), p => Assert.True(MoldingEditRules.Same(p, parts.Single(n => n.Key == edit.Kept[p.Role])), p.Role));
        }

        [Theory]
        [InlineData(1200)]
        [InlineData(1940)]
        [InlineData(2060)]
        [InlineData(2500)]
        public void Edge_Pulled_Alone_Keeps_The_Way_Its_Ends_Are_Cut(double length)
        {
            foreach (bool square in new[] { false, true })
            {
                CeilingMolding molding = Molding(true);
                molding.SquareEnds = square;
                Assert.Null(Read(molding, Straight(), Path(0, 0, length, 0), false, Now(molding, Straight(), false), "GRIP_STRETCH").Ends);
            }
        }

        [Fact]
        public void Outline_Only_Molding_Needs_A_Plain_Cut()
        {
            CeilingMolding molding = Molding(true);
            molding.OutlineOnly = true; // chỉ còn nét lưng: một nét thì chỉ tin khi cắt đúng vuông hoặc đúng 45°
            List<MoldingPartNow> parts = Now(molding, Straight(), false);
            int back = parts.Count - 1;
            MoldingEdit Cut(double x)
            {
                List<MoldingPartNow> now = parts.Take(back).Concat(new[] { new MoldingPartNow(parts[back].Key, Path(-60, parts[back].Shape![0].Point.Y, x, parts[back].Shape![0].Point.Y), false) }).ToList();
                return Read(molding, Straight(), Path(0, 0, 1200, 0), false, now, "TRIM");
            }

            Assert.Equal(0, Cut(1200).Ends!.Value.End);
            Assert.Null(Cut(1230).Ends);
        }

        [Fact]
        public void Reversed_Edge_Is_The_Same_Molding()
        {
            // REVERSE, PEDIT: mép đứng yên, chỉ đổi chiều vẽ → chỉ không nhảy sang phía kia tường, nét nào vẫn là nét đó.
            foreach (List<BulgePoint> before in new[] { Straight(), Path(0, 0, 2000, 0, 2000, -1500), Path(0, 0, 2000, 0, 2000, -1500, 3500, -1500) })
            {
                CeilingMolding molding = Molding(true);
                molding.CutEnd = 0;
                List<MoldingPartNow> parts = Now(molding, before, false);
                List<BulgePoint> now = Enumerable.Reverse(before).ToList();
                MoldingEdit edit = Read(molding, before, now, false, parts, "REVERSE");
                Assert.True(edit.Mirrored);
                AssertStill(molding, edit, now, false, parts);
                edit.ApplyTo(molding);
                Assert.False(molding.WallLeft);
                Assert.Equal(0, molding.CutStart);
                Assert.Null(molding.CutEnd);
            }

            CeilingMolding ring = Molding(false);
            List<MoldingPartNow> around = Now(ring, Room(), true);
            List<BulgePoint> back = Enumerable.Reverse(Room()).ToList();
            AssertStill(ring, Read(ring, Room(), back, true, around, "REVERSE"), back, true, around);
            Assert.Null(Read(ring, Room(), back, true, around, "REVERSE").Ends);
        }

        [Fact]
        public void Erased_Corner_Line_Stays_Erased_When_The_Ring_Is_Cut_Open()
        {
            CeilingMolding molding = Molding(false);
            List<BulgePoint> now = Opened(Room(), 2000, 0, 1000, 0);
            List<MoldingPart> all = MoldingEditRules.PartsOf(molding, Room(), true);
            List<MoldingPartNow> parts = Now(molding, Room(), true).Where((p, i) => all[i].Role != "c0").ToList(); // góc (60, 60)
            MoldingEdit edit = MoldingEditRules.Read(molding, Room(), true, new[] { "c0" }, now, false, parts);
            Assert.Equal(new[] { "c3" }, edit.Gone); // vòng nay bắt đầu ở giữa cạnh dưới: góc ấy thành góc cuối
        }

        [Fact]
        public void Joined_Molding_Takes_The_End_Of_The_Other_One()
        {
            // Hai chỉ thẳng hàng, đầu trong cắt vuông, đầu ngoài vát; JOIN → đầu mới vát như chỉ bên kia, dù các nét của chỉ này còn dừng ở chỗ nối.
            CeilingMolding molding = Molding(true), other = Molding(true);
            molding.CutEnd = 0;
            other.CutStart = 0;
            List<BulgePoint> head = Path(0, 0, 1000, 0), tail = Path(1000, 0, 2000, 0), joined = Path(0, 0, 2000, 0);
            List<MoldingPartNow> far = MoldingEditRules.PartsOf(other, tail, false).Select((p, i) => new MoldingPartNow(300 + i, p.Shape, p.Closed)).ToList();
            MoldingEdit edit = MoldingEditRules.Read(molding, head, false, null, joined, false, Now(molding, head, false), null, MoldingEditRules.LineRules, "JOIN", far);
            edit.ApplyTo(molding);
            Assert.Equal(1, molding.Ends.Start);
            Assert.Equal(1, molding.Ends.End);
            Assert.Null(molding.CutEnd);
            Assert.DoesNotContain(edit.Kept.Values, h => h >= 300);
        }

        [Fact]
        public void Cut_Ends_Are_Saved_And_The_Panel_Sets_Both()
        {
            CeilingMolding molding = Molding(true);
            Assert.DoesNotContain("cutStart", MoldingStorage.Serializer.Wrap(molding).Payload);
            molding.CutStart = 0;
            molding.CutEnd = 0.5;
            CeilingMolding read = MoldingStorage.Serializer.Unwrap(MoldingStorage.Serializer.Wrap(molding));
            Assert.Equal(0, read.CutStart);
            Assert.Equal(0.5, read.CutEnd);
            read.Ends = false; // bấm Vát trên bảng nhỏ
            Assert.False(read.SquareEnds);
            Assert.Null(read.CutStart);
            Assert.Null(read.CutEnd);
        }

        [Fact]
        public void Wider_Molding_Keeps_The_Slanted_Cut_On_The_Wall()
        {
            var ends = new MoldingEndCut(0, 0.5);
            List<Vector2> edge = Path(0, 0, 2000, 0).Select(p => p.Point).ToList();
            List<Vector2> wall = MoldingRules.WallPath(edge, false, true, 60, ends);
            Assert.Equal(0, wall[0].X, 6);
            Assert.Equal(2030, wall[1].X, 6);
            List<Vector2> wide = MoldingRules.EdgeFromWall(wall, false, true, 100, ends);
            Assert.Equal(0, wide[0].X, 6);
            Assert.Equal(1980, wide[1].X, 6);
            Assert.Equal(-40, wide[1].Y, 6);
        }

        [Fact]
        public void Erased_Line_Brought_Back_Is_The_Moldings_Again()
        {
            CeilingMolding molding = Molding(false);
            List<MoldingPartNow> parts = Now(molding, Room(), true);
            MoldingPartNow back = parts[1];
            parts.RemoveAt(1);
            MoldingEdit edit = Read(molding, Room(), Room(), true, parts, "OOPS", new[] { "r1", "c2" }, new List<MoldingPartNow> { back });
            Assert.Equal(back.Key, edit.Kept["r1"]);
            Assert.Equal(new[] { "c2" }, edit.Gone);
        }

        [Fact]
        public void One_Line_Broken_Alone_Is_Not_Glued_Back()
        {
            // BREAK một gân: cả hai khúc là của người dùng, tool không nắn khúc nào thành nét liền.
            CeilingMolding molding = Molding(true);
            List<MoldingPartNow> parts = Now(molding, Straight(), false);
            List<BulgePoint> line = parts[1].Shape!.ToList();
            parts[1] = new MoldingPartNow(parts[1].Key, Path(line[0].Point.X, line[0].Point.Y, 900, line[0].Point.Y), false);
            var piece = new MoldingPartNow(300, Path(1100, line[1].Point.Y, line[1].Point.X, line[1].Point.Y), false);
            MoldingEdit edit = Read(molding, Straight(), Straight(), false, parts, "BREAK", null, new List<MoldingPartNow> { piece });
            Assert.Equal(new[] { parts[1].Key }, edit.Own);
            Assert.Equal(new[] { "r1" }, edit.Gone);
            Assert.DoesNotContain(300, edit.Kept.Values);
        }

        [Fact]
        public void Untouched_Molding_Has_Nothing_To_Write()
        {
            CeilingMolding molding = Molding(false);
            List<MoldingPartNow> parts = Now(molding, Room(), true);
            Assert.True(Read(molding, Room(), Room(), true, parts, "CHPROP").IsQuiet(new string[0]));
            parts.RemoveAt(2);
            Assert.True(Read(molding, Room(), Room(), true, parts, "CHPROP", new[] { "r2" }).IsQuiet(new[] { "r2" }));
            parts[0] = new MoldingPartNow(parts[0].Key, null, true);
            Assert.False(Read(molding, Room(), Room(), true, parts, "ERASE", new[] { "r2" }).IsQuiet(new[] { "r2" }));
        }

        [Fact]
        public void Joined_Molding_Lies_On_The_Longer_One()
        {
            List<BulgePoint> joined = Path(0, 0, 2000, 0, 2000, -1500);
            Assert.Equal(1, MoldingEditRules.Share(joined, false, Path(2000, 0, 2000, -1500), false), 6);
            Assert.Equal(1, MoldingEditRules.Share(joined, false, Path(1500, 0, 300, 0), false), 6);
            Assert.InRange(MoldingEditRules.Share(joined, false, Path(2000, 0, 2000, -3000), false), 0.45, 0.55);
            Assert.Equal(0, MoldingEditRules.Share(joined, false, Path(0, 10, 2000, 10), false), 6);

            // FILLET: góc bo tròn thì đoạn sát góc không còn trên mép mới, phần lớn mép cũ vẫn còn.
            var rounded = new List<BulgePoint> { joined[0], new BulgePoint(new Vector2(1700, 0), -Math.Tan(Math.PI / 8)), new BulgePoint(new Vector2(2000, -300), 0), joined[2] };
            Assert.InRange(MoldingEditRules.Share(rounded, false, Path(2000, 0, 2000, -1500), false), 0.75, 0.85);
        }

        [Fact]
        public void Bigger_Molding_Has_The_Same_Ribs_Another_Profile_Does_Not()
        {
            CeilingMolding a = Molding(true), b = Molding(true);
            b.Width = 90;
            b.Height = 60;
            Assert.True(MoldingEditRules.SameRibs(a, b));
            b.OutlineOnly = true;
            Assert.False(MoldingEditRules.SameRibs(a, b));
            b = Molding(true);
            b.Profile = MoldingProfiles.BuiltIn.First(p => p.Code != "CT1" && !MoldingEditRules.SameRibs(a, new CeilingMolding { Kind = MoldingKinds.Plan, Profile = p, Width = 60, Height = 80 }));
            Assert.False(MoldingEditRules.SameRibs(a, b));
        }

        [Fact]
        public void Lines_Drawn_By_An_Older_Rule_Are_Not_The_Users()
        {
            CeilingMolding molding = Molding(true);
            List<MoldingPartNow> old = Now(molding, Straight(), false, Move(0, 0.5)); // luật cũ: mọi nét lệch nửa ly
            MoldingEdit edit = Read(molding, Straight(), Straight(), false, old, null, null, null, 0);
            Assert.Equal(6, edit.Kept.Count);
            Assert.Empty(edit.Own);

            List<MoldingPartNow> same = Now(molding, Straight(), false); // bản vẽ cũ nhưng cùng luật: các nét khác làm chứng
            same[1] = new MoldingPartNow(same[1].Key, Moved(same[1].Shape!, Move(0, 40)), false);
            MoldingEdit moved = Read(molding, Straight(), Straight(), false, same, null, null, null, 0);
            Assert.Equal(new[] { same[1].Key }, moved.Own);
            Assert.Equal(5, moved.Kept.Count);
        }

        [Fact]
        public void Lost_Corner_Takes_Its_Line_Away_And_Leaves_The_Others()
        {
            CeilingMolding molding = Molding(true);
            List<BulgePoint> before = Path(0, 0, 2000, 0, 2000, -1500, 4000, -1500), now = Path(0, 0, 2000, -1500, 4000, -1500); // bỏ đỉnh thứ hai
            List<MoldingPartNow> parts = Now(molding, before, false);
            MoldingEdit edit = Read(molding, before, now, false, parts, "GRIP_STRETCH");
            long first = parts[parts.Count - 2].Key, second = parts[parts.Count - 1].Key;
            Assert.Equal(new[] { first }, edit.Extra);
            Assert.Equal(second, edit.Kept["c0"]); // nét vát ở góc còn lại vẫn là nét đó, số thứ tự đổi
        }

        [Fact]
        public void Lines_Without_Roles_Are_Found_By_Shape()
        {
            // Bản vẽ cũ thiếu một nét trong danh sách: không theo thứ tự được → theo hình.
            CeilingMolding molding = Molding(true);
            List<MoldingPartNow> parts = Now(molding, Straight(), false);
            parts.RemoveAt(0);
            parts.Add(new MoldingPartNow(700, Path(0, 900, 100, 900), false));
            parts.Add(new MoldingPartNow(701, Path(0, 950, 100, 950), false));
            MoldingEdit edit = Read(molding, Straight(), Straight(), false, parts, "MOVE");
            Assert.Equal(new[] { "a", "b", "r1", "r2", "w" }, edit.Kept.Keys.OrderBy(r => r, StringComparer.Ordinal));
            Assert.Equal(new long[] { 700, 701 }, edit.Extra);
            Assert.Empty(edit.Own);
        }

        [Fact]
        public void Curved_Edge_Moves_Mirrors_And_Pulls()
        {
            // Mép một cung (tường cong): lật thì cung cong ngược lại nên hình đủ nói, kéo một đầu thì không phải phóng.
            CeilingMolding molding = Molding(true);
            var arc = new List<BulgePoint> { new BulgePoint(new Vector2(0, 0), 0.4), new BulgePoint(new Vector2(3000, 0), 0) };
            List<BulgePoint> flipped = Moved(arc, FlipX(1500));
            List<MoldingPartNow> parts = Now(molding, arc, false, FlipX(1500));
            MoldingEdit edit = Read(molding, arc, flipped, false, parts);
            Assert.True(edit.Mirrored);
            AssertStill(molding, edit, flipped, false, parts);

            var longer = new List<BulgePoint> { arc[0], new BulgePoint(new Vector2(3600, 0), 0) };
            MoldingEdit pulled = Read(molding, arc, longer, false, Now(molding, arc, false), "GRIP_STRETCH");
            Assert.Equal(1, pulled.Factor);
            Assert.Empty(pulled.Own);
        }

        [Fact]
        public void Reversed_Line_And_Extra_Vertex_Are_Still_The_Same_Line()
        {
            CeilingMolding molding = Molding(true);
            MoldingPart rib = MoldingEditRules.PartsOf(molding, Straight(), false)[0];
            List<BulgePoint> back = rib.Shape.Reverse().ToList();
            back.Insert(1, new BulgePoint((back[0].Point + back[1].Point) * 0.5, 0));
            Assert.True(MoldingEditRules.Same(rib, new MoldingPartNow(1, back, false)));
            back[1] = new BulgePoint(back[1].Point + new Vector2(0, 1), 0);
            Assert.False(MoldingEditRules.Same(rib, new MoldingPartNow(1, back, false)));
        }
    }
}
