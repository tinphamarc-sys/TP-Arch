using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Bấm từng tường, quét khung, bấm lại, Shift + bấm trên cùng một nét biên (spec docs/specs/walls/wall-loose.md mục "Chọn tường").</summary>
    public class WallPickLogTests
    {
        private const long Outline = 11;
        private const long Hole = 12;
        private const long Hatch = 13;
        private const long Other = 21;

        private static Wall Line(string name, params (double X, double Y)[] points)
        {
            Wall wall = Straight(1000, 100, WallJustification.Left);
            wall.Name = name;
            wall.Path = points.Select(p => new WallVertex(p.X, p.Y)).ToList();
            return wall;
        }

        private static List<Wall> Joined(params Wall[] walls)
        {
            WallJoinResult joins = WallJoiner.Compute(walls);
            foreach (Wall wall in walls)
            {
                wall.Joins = joins.Joins[wall.Id];
            }

            return walls.ToList();
        }

        /// <summary>Phòng 5 × 4 m, bốn tường rời đã nối góc (thân ở ngoài đường vẽ).</summary>
        private static List<Wall> Room(double dx = 0, string suffix = "") => Joined(
            Line("dưới" + suffix, (dx, 0), (dx + 5000, 0)),
            Line("phải" + suffix, (dx + 5000, 0), (dx + 5000, 4000)),
            Line("trên" + suffix, (dx + 5000, 4000), (dx, 4000)),
            Line("trái" + suffix, (dx, 4000), (dx, 0)));

        private static Dictionary<long, IReadOnlyList<Wall>> Targets(IReadOnlyList<Wall> room, params long[] handles) => handles.ToDictionary(h => h, _ => room);

        private static List<Vector2> Window(double x0, double y0, double x1, double y1) =>
            new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };

        private static string Names(IEnumerable<Wall> walls) => string.Join(" ", walls.Select(w => w.Name));

        [Fact]
        public void Later_Clicks_On_The_Same_Outline_Add_The_Walls_Under_The_Cursor_In_Order()
        {
            var log = new WallPickLog();
            log.Click(Outline, new Vector2(-100, 1000));
            log.Again(new Vector2(3000, -60), 40);
            log.Again(new Vector2(5110, 3500), 40);
            log.Again(new Vector2(-90, 1500), 40); // bấm lại tường đầu: vẫn đứng đầu (tường gốc khi gộp)
            log.Again(new Vector2(2500, 2000), 40); // giữa phòng: không trúng tường nào

            Assert.Equal("trái dưới phải", Names(log.Walls(Targets(Room(), Outline))));
        }

        [Fact]
        public void Without_Pickadd_The_New_Click_Replaces_The_Walls()
        {
            List<Wall> room = Room();
            var log = new WallPickLog();
            log.Click(Outline, new Vector2(-100, 1000));
            log.Again(new Vector2(3000, -60), 40, only: true);
            Assert.Equal("dưới", Names(log.Walls(Targets(room, Outline))));

            log.Again(new Vector2(2500, 2000), 40, only: true); // bấm chỗ trống: vẫn như cũ
            Assert.Equal("dưới", Names(log.Walls(Targets(room, Outline))));
        }

        [Fact]
        public void Line_Taken_Out_Of_The_Selection_Forgets_Its_Clicks()
        {
            List<Wall> a = Room();
            List<Wall> b = Room(20000, "'");
            var both = new Dictionary<long, IReadOnlyList<Wall>> { [Outline] = a, [Other] = b };
            var log = new WallPickLog();
            log.Click(Outline, new Vector2(3000, -100));
            log.Click(Other, new Vector2(25100, 1000));
            log.Again(new Vector2(-60, 2000), 40);
            log.Again(new Vector2(22000, -60), 40);
            Assert.Equal("dưới phải' trái dưới'", Names(log.Walls(both)));

            log.Keep(new[] { Other });
            Assert.Equal("phải' dưới'", Names(log.Walls(new Dictionary<long, IReadOnlyList<Wall>> { [Other] = b })));

            // Bấm lại nhà kia ở tường khác: không được lôi tường đã bỏ trở lại.
            log.Click(Outline, new Vector2(3000, 4100));
            Assert.Equal("phải' dưới' trên", Names(log.Walls(both)));
        }

        [Fact]
        public void Line_Chosen_Another_Way_Afterwards_Means_The_Whole_Line()
        {
            // Bấm một tường của mỗi nhà, quét thêm một khung chạm cả hai, rồi Select Similar: AutoCAD kể lại nét nhà đầu mà không còn chỗ bấm.
            List<Wall> a = Room();
            List<Wall> b = Room(7000, "'");
            var both = new Dictionary<long, IReadOnlyList<Wall>> { [Outline] = a, [Other] = b };
            var log = new WallPickLog();
            log.Click(Outline, new Vector2(-100, 1000));
            log.Click(Other, new Vector2(12100, 1000));
            log.Window(Array.Empty<long>(), Window(4900, 1000, 7100, 1200), crossing: true, already: new[] { Outline, Other });
            Assert.Equal("trái phải' phải trái'", Names(log.Walls(both)));

            log.Forget(Outline);
            Assert.False(log.Knows(Outline));
            Assert.False(log.Clicked(Outline));
            Assert.True(log.Clicked(Other));
            Assert.Equal("phải'", Names(log.ClickedWalls(both)));

            log.Forget(Other);
            Assert.True(log.IsEmpty);
            Assert.Empty(log.Walls(both));
        }

        [Fact]
        public void Tool_Choosing_Part_Of_The_Selection_Again_Keeps_The_Walls_Meant()
        {
            var log = new WallPickLog();
            log.Click(Outline, new Vector2(-100, 1000));
            log.Click(Other, new Vector2(19900, 1000));
            var both = new Dictionary<long, IReadOnlyList<Wall>> { [Outline] = Room(), [Other] = Room(20000, "'") };
            Assert.Equal("trái trái'", Names(log.Walls(both)));

            // Chip "Chỉ chọn Tường": tool chọn lại đúng các nét đó, AutoCAD thôi kể chỗ bấm.
            log.Hold();
            log.Forget(Outline);
            Assert.Equal("trái trái'", Names(log.Walls(both)));

            // Bỏ một nét ra rồi chọn lại nó bằng cách khác: lần giữ trước không còn tính cho nét đó.
            log.Keep(new[] { Other });
            log.Click(Outline, new Vector2(3000, -100));
            log.Forget(Outline);
            Assert.False(log.Knows(Outline));

            // Người dùng chạy Select Similar sau đó: vùng chọn là của lệnh.
            log.Release();
            log.Forget(Other);
            Assert.True(log.IsEmpty);
        }

        [Fact]
        public void Forgetting_An_Unknown_Line_Keeps_Clicks_Not_Looked_At_Yet()
        {
            var log = new WallPickLog();
            log.Click(Outline, new Vector2(3000, -100));
            log.Again(new Vector2(-60, 2000), 40); // chưa biết là tường nào
            log.Forget(Other);

            Assert.Equal("dưới trái", Names(log.Walls(Targets(Room(), Outline))));
        }

        [Fact]
        public void Keep_Before_The_First_Look_Does_Not_Drop_New_Clicks()
        {
            var log = new WallPickLog();
            log.Click(Outline, new Vector2(3000, -100));
            log.Again(new Vector2(-60, 2000), 40); // chưa biết là tường nào
            log.Keep(new[] { Outline });

            Assert.Equal("dưới trái", Names(log.Walls(Targets(Room(), Outline))));
        }

        [Fact]
        public void Sweeping_Takes_Only_Walls_The_Window_Touches()
        {
            var log = new WallPickLog();
            log.Window(new[] { Outline, Hole }, Window(4500, -700, 5500, 900), crossing: true);
            log.Window(new[] { Hatch }, Window(4500, -700, 5500, 900), crossing: true);

            Assert.Equal("dưới phải", Names(log.Walls(Targets(Room(), Outline, Hole, Hatch))));
            Assert.Empty(log.ClickedWalls(Targets(Room(), Outline, Hole, Hatch)));
        }

        [Fact]
        public void A_Window_Speaks_Only_For_The_Lines_It_Caught()
        {
            // Khung trùm gọn tường phải nhưng không trùm cả nét biên → AutoCAD không chọn nét; sau đó người dùng bấm tường trái.
            var log = new WallPickLog();
            log.Window(new[] { Other }, Window(4900, -300, 5300, 4300), crossing: false);
            log.Click(Outline, new Vector2(-100, 1000));

            Assert.Equal("trái", Names(log.Walls(Targets(Room(), Outline))));
            Assert.True(log.Knows(Other));
            Assert.False(log.Knows(Hatch));
            Assert.True(log.Clicked(Outline));
            Assert.False(log.Clicked(Other));
        }

        [Fact]
        public void A_Window_Over_A_Line_Clicked_Before_Adds_The_Walls_It_Touches()
        {
            // Bấm tường trái (AutoCAD lấy nét biên), rồi quét khung qua tường phải: AutoCAD chỉ báo hatch là mới.
            List<Wall> room = Room();
            WallRegion ring = WallRegions.Build(room.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w)))).Single();
            var log = new WallPickLog();
            log.Click(Outline, new Vector2(-100, 1000));
            log.Window(new[] { Hatch }, Window(4600, 300, 5400, 900), crossing: true, already: new[] { Outline });

            Assert.Equal("trái phải", Names(log.Walls(Targets(room, Outline)))); // hatch không có trong danh sách nét đã xóa cũng vậy
            Assert.Equal("trái", Names(log.ClickedWalls(Targets(room, Outline))));
            Assert.Equal("phải", Names(log.Swept(room, ring, Outline, outline: true)));

            // Khung không chạm tường nào của nét đã bấm: nét đó chỉ có tường đã bấm, không phải cả nhà.
            var far = new WallPickLog();
            far.Click(Outline, new Vector2(-100, 1000));
            far.Window(new[] { Other }, Window(20000, -300, 26000, 4500), crossing: false, already: new[] { Outline });
            Assert.Empty(far.Swept(room, ring, Outline, outline: true));
            Assert.Equal("trái", Names(far.Walls(Targets(room, Outline))));
        }

        [Fact]
        public void A_Window_Over_Chosen_Lines_Only_Speaks_For_The_House_It_Touches()
        {
            // Hai nhà đều đã chọn; quét trọn nhà bên phải lần nữa: AutoCAD không cho biết nét nào trúng khung.
            List<Wall> a = Room();
            List<Wall> b = Room(20000, "'");
            WallRegion ring = WallRegions.Build(a.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w)))).Single();
            var both = new Dictionary<long, IReadOnlyList<Wall>> { [Outline] = a, [Other] = b };
            var log = new WallPickLog();
            log.Click(Outline, new Vector2(-100, 1000));
            log.Click(Other, new Vector2(20000, 1000));
            log.Window(Array.Empty<long>(), Window(19000, -900, 26000, 4900), crossing: false, already: new[] { Outline, Other });

            Assert.Equal("trái trái' dưới' phải' trên'", Names(log.Walls(both)));
            Assert.Empty(log.Swept(a, ring, Outline, outline: true));

            log.Keep(new[] { Other }); // bỏ nhà trái ra: nhà phải vẫn đủ bốn tường
            Assert.Equal("trái' dưới' phải' trên'", Names(log.Walls(new Dictionary<long, IReadOnlyList<Wall>> { [Other] = b })));
        }

        [Fact]
        public void A_Small_Window_Inside_One_Wall_Is_A_Click_On_It()
        {
            List<Wall> room = Room();
            var log = new WallPickLog();
            log.Window(new[] { Hatch }, Window(2000, -80, 2300, -20), crossing: true); // chỉ trúng hatch
            Assert.Equal("dưới", Names(log.ClickedWalls(Targets(room, Hatch))));
            Assert.Equal("dưới", Names(log.Copy().ClickedWalls(Targets(room, Hatch))));

            Assert.True(WallPicks.Holds(room[0], Window(2000, -80, 2300, -20)));
            Assert.False(WallPicks.Holds(room[0], Window(2000, -120, 2300, -20))); // chạm nét ngoài
            Assert.False(WallPicks.Holds(room[0], Window(2000, 100, 2300, 200))); // trong phòng
            Assert.False(WallPicks.Holds(room[1], Window(2000, -80, 2300, -20))); // tường khác
        }

        [Fact]
        public void A_Lasso_Is_Read_By_Its_Own_Shape_Not_By_Its_Box()
        {
            // Khoanh tự do hình tam giác ôm góc trên trái: khung bao của nó trùm cả bức tường nằm giữa phòng, vùng khoanh thì không.
            List<Wall> walls = Room().Append(Line("giữa", (3500, 500), (4500, 500))).ToList();
            var touching = new WallPickLog();
            touching.Click(Outline, new Vector2(3000, -60));
            touching.Window(Array.Empty<long>(), new[] { new Vector2(4700, 4300), new Vector2(-300, 4300), new Vector2(-300, 300) }, crossing: true, 5, new[] { Outline });
            Assert.Equal("dưới trên trái", Names(touching.Walls(Targets(walls, Outline))));

            // Khoanh trọn: chỉ tường nằm hết trong vùng khoanh.
            var around = new WallPickLog();
            around.Window(new[] { Outline }, new[] { new Vector2(3300, 550), new Vector2(3600, 900), new Vector2(4600, 800), new Vector2(4800, 500), new Vector2(4400, 200), new Vector2(3400, 200) }, crossing: false);
            Assert.Equal("giữa", Names(around.Walls(Targets(walls, Outline))));
        }

        [Fact]
        public void Two_Houses_Each_Click_Counts_For_Its_Own_Line()
        {
            List<Wall> a = Room();
            List<Wall> b = Room(20000, "'");
            var targets = new Dictionary<long, IReadOnlyList<Wall>> { [Outline] = a, [Other] = b };
            var log = new WallPickLog();
            log.Click(Outline, new Vector2(3000, -100));
            log.Click(Other, new Vector2(25100, 1000));

            Assert.Equal("dưới phải'", Names(log.Walls(targets)));
        }

        [Fact]
        public void The_Pick_Follows_The_Wall_When_It_Moves()
        {
            List<Wall> room = Room();
            var log = new WallPickLog();
            log.Click(Outline, new Vector2(-100, 1000));
            Assert.Equal("trái", Names(log.Walls(Targets(room, Outline))));

            // Kéo tường trái sang phải 4,9 m: chỗ bấm cũ nay gần tường khác, vẫn phải là tường trái.
            Wall left = room[3];
            left.Path = new List<WallVertex> { new WallVertex(4900, 4000), new WallVertex(4900, 0) };
            room[0].Path = new List<WallVertex> { new WallVertex(-90, 0), new WallVertex(-90, 5000) };

            Assert.Equal("trái", Names(log.Walls(Targets(room, Outline))));
        }

        [Fact]
        public void Copy_Is_Independent()
        {
            var log = new WallPickLog();
            log.Click(Outline, new Vector2(-100, 1000));
            WallPickLog copy = log.Copy();
            log.Clear();

            Assert.True(log.IsEmpty);
            Assert.Equal(1, copy.Count);
            Assert.Equal("trái", Names(copy.Walls(Targets(Room(), Outline))));
        }

        [Fact]
        public void Wall_Cut_By_A_Door_Is_Swept_Piece_By_Piece()
        {
            Wall wall = Line("a", (0, 0), (5000, 0));
            wall.Openings.Add(new WallOpening { Id = Guid.NewGuid().ToString("D"), Station = 2500, Width = 900, Height = 2200 });
            List<WallRegion> regions = WallRegions.Build(new[] { WallRegions.PieceOf(wall, WallGeometry.Compute(wall)) }).OrderBy(r => r.Outer.Points.Min(p => p.X)).ToList();
            Assert.Equal(2, regions.Count);
            var log = new WallPickLog();
            log.Window(new[] { Outline }, Window(-300, -300, 300, 300), crossing: true);
            log.Window(new[] { Hole }, Window(4000, -300, 4300, 300), crossing: true);

            Assert.Equal("a", Names(log.Swept(new[] { wall }, regions[0], Outline, outline: true)));
            Assert.Equal("a", Names(log.Swept(new[] { wall }, regions[1], Hole, outline: true)));
            Assert.False(WallPicks.InWindow(wall, regions[1], Window(-300, -300, 300, 300), crossing: true)); // khung quét khúc trái không tính cho khúc phải
            Assert.Empty(log.Swept(new[] { wall }, regions[0], Other, outline: true)); // nét khác không do khung này bắt
        }

        [Fact]
        public void Window_Around_A_Hand_Edited_Outline_Still_Means_Its_Walls()
        {
            // Người dùng đã kéo nét phồng ra ngoài 300 mm: khung chạm nét phồng chứ không chạm thân tường trong dữ liệu.
            List<Wall> room = Room();
            WallRegion ring = WallRegions.Build(room.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w)))).Single();
            var crossing = new WallPickLog();
            crossing.Window(new[] { Outline }, Window(2000, -500, 2500, -300), crossing: true);
            Assert.Equal("dưới", Names(crossing.Walls(Targets(room, Outline))));
            Assert.Equal("dưới", Names(crossing.Swept(room, ring, Outline, outline: true)));

            // Nét nằm gọn trong khung mà thân tường thì không: cả vùng (nét biên ngoài), không tường nào (nét trong).
            var inside = new WallPickLog();
            inside.Window(new[] { Outline, Hole }, Window(-50, -50, 5050, 4050), crossing: false);
            Assert.Empty(inside.Walls(Targets(room, Outline, Hole)));
            Assert.Equal(4, inside.Swept(room, ring, Outline, outline: true).Count);
            Assert.Empty(inside.Swept(room, ring, Hole, outline: false));
        }

        [Fact]
        public void Small_House_Inside_A_Courtyard_Is_Not_Part_Of_The_Outer_Ring()
        {
            List<Wall> outer = Room();
            Wall small = Line("nhỏ", (2000, 2000), (3000, 2000));
            List<WallRegion> regions = WallRegions.Build(outer.Append(small).Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w))));
            WallRegion ring = regions.Single(r => r.Loops.Count == 2);
            WallRegion inner = regions.Single(r => r.Loops.Count == 1);

            Assert.False(WallPicks.InWindow(small, ring, Window(1900, 1800, 2200, 2200), crossing: true));
            Assert.True(WallPicks.InWindow(small, inner, Window(1900, 1800, 2200, 2200), crossing: true));
            Assert.True(WallPicks.InWindow(outer[0], ring, Window(1900, -200, 2200, 200), crossing: true));
        }

        [Fact]
        public void Swept_Wall_Moved_Away_Afterwards_Is_Still_Meant()
        {
            List<Wall> room = Room();
            WallRegion ring = WallRegions.Build(room.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w)))).Single();
            var log = new WallPickLog();
            log.Window(new[] { Outline }, Window(2000, -500, 2500, 100), crossing: true);
            Assert.Equal("dưới", Names(log.Walls(Targets(room, Outline))));

            room[0].Path = new List<WallVertex> { new WallVertex(0, 1500), new WallVertex(5000, 1500) }; // gõ dim: cạnh dưới lên 1,5 m
            Assert.Contains("dưới", Names(log.Swept(room, ring, Outline, outline: true)));
        }
    }
}
