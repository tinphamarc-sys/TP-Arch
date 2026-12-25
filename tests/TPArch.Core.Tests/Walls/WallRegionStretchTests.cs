using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>STRETCH / kéo grip góc tường (25/12, AGENTS 37): góc nào bị kéo thì đỉnh đường vẽ ở góc đó đi theo; hình dựng lại phải trùng hình người dùng vẽ mới nhận.</summary>
    public class WallRegionStretchTests
    {
        private static Wall Path(string id, bool closed, double coat, params Vector2[] points)
        {
            var template = new WallTemplate
            {
                Thickness = 100,
                Justification = WallJustification.Center,
                ManualHeight = true,
                ManualHeightValue = 3000,
                Finishes = coat > 0
                    ? new WallFinishes { Left = new WallFinish(FinishType.Inner, coat, true, 0), Right = new WallFinish(FinishType.Outer, coat, true, 0), Top = WallFinish.None(), Bottom = WallFinish.None() }
                    : new WallFinishes(),
            };
            Wall wall = template.CreateWall(points, closed, NewSettings());
            wall.Id = id;
            wall.Name = id.ToUpperInvariant();
            wall.MaterialId = "brick";
            wall.Hatch = true;
            wall.LevelId = "L1";
            return wall;
        }

        /// <summary>Phòng 5 × 4 m một tường kín, cửa 900 ở giữa cạnh dưới (tâm x = 2500).</summary>
        private static Wall Room(double coat = 0, bool door = true)
        {
            Wall room = Path("t", true, coat, P(-50, -50), P(5050, -50), P(5050, 4050), P(-50, 4050));
            if (door)
            {
                room.Openings.Add(Door("d", 2550));
            }

            return room;
        }

        private static WallOpening Door(string id, double station) => new WallOpening { Id = id, DoorTypeId = "door", Name = "D1", Width = 900, Height = 2200, Station = station };

        /// <summary>Cả tầng như tool vẽ, người dùng kéo từng góc bằng <paramref name="pull"/> (góc trả về chính nó = không đụng).</summary>
        private static WallRegionStretchResult Pull(Func<Vector2, Vector2> pull, Dictionary<string, Vector2>? doors, params Wall[] walls)
        {
            WallJoinResult joins = WallJoiner.Compute(walls);
            foreach (Wall wall in walls)
            {
                wall.Joins = joins.Joins[wall.Id];
            }

            var regions = new List<WallRegionNow>();
            foreach (WallRegion region in WallRegions.Build(walls.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w)))))
            {
                bool touched = region.Loops.SelectMany(l => l.Points).Any(p => pull(p).DistanceTo(p) > 0.001);
                regions.Add(new WallRegionNow(WallRegionData.From(region, "L1"),
                    touched ? region.Loops.Select(l => (IReadOnlyList<BulgePoint>?)l.Points.Select(p => new BulgePoint(pull(p), 0)).ToList()).ToList() : null));
            }

            return WallRegionStretch.Apply(regions, walls.ToDictionary(w => w.Id), (w, _) => WallGeometry.Compute(w), doors);
        }

        private static Func<Vector2, Vector2> Right(double from, double dx, double dy = 0) => p => p.X > from ? P(p.X + dx, p.Y + dy) : p;

        private static string PathOf(Wall wall) => string.Join(" ", wall.Path.Select(v => $"{v.X:0},{v.Y:0}"));

        /// <summary>Tâm cửa trên bản vẽ.</summary>
        private static Vector2 At(Wall wall, string id) => WallGripRules.PointAtStation(WallGripRules.FrameOf(wall), wall.Openings.Single(o => o.Id == id).Station)!.Value;

        [Theory]
        [InlineData(0)]
        [InlineData(15)]
        public void Stretched_Room_Stays_One_Closed_Wall(double coat)
        {
            WallRegionStretchResult result = Pull(Right(3500, 300), null, Room(coat));

            Assert.NotEmpty(result.Read);
            Wall wall = Assert.Single(result.Updated).Value;
            Assert.True(wall.Closed);
            Assert.False(wall.IsFree);
            Assert.Equal("-50,-50 5350,-50 5350,4050 -50,4050", PathOf(wall));
            Assert.Equal(0, At(wall, "d").DistanceTo(P(2500, -50)), 3); // cửa ngoài khung chọn đứng yên
        }

        [Theory]
        [InlineData(0)]
        [InlineData(15)]
        public void Door_Inside_The_Window_Goes_Along(double coat)
        {
            WallRegionStretchResult result = Pull(Right(1500, 300), new Dictionary<string, Vector2> { ["d"] = P(300, 0) }, Room(coat));

            Assert.NotEmpty(result.Read);
            Assert.Equal(0, At(result.Updated["t"], "d").DistanceTo(P(2800, -50)), 3);
        }

        [Fact]
        public void Pulled_Opening_Takes_The_Door_Even_When_Its_Block_Was_Not_Picked()
        {
            WallRegionStretchResult result = Pull(p => p.Y < 1 && p.X > 2000 && p.X < 3000 ? P(p.X + 700, p.Y) : p, null, Room());

            Assert.NotEmpty(result.Read);
            Assert.Equal("-50,-50 5050,-50 5050,4050 -50,4050", PathOf(result.Updated["t"]));
            Assert.Equal(0, At(result.Updated["t"], "d").DistanceTo(P(3200, -50)), 3);
        }

        [Fact]
        public void Window_Edge_Through_The_Door_Keeps_Door_And_Corners_Where_The_User_Put_Them()
        {
            // Khung chọn cắt ngang cửa: má phải + block cửa đi, má trái đứng yên → tường khép lại sát cửa.
            WallRegionStretchResult result = Pull(Right(2500, 300), new Dictionary<string, Vector2> { ["d"] = P(300, 0) }, Room());

            Assert.NotEmpty(result.Read);
            Wall wall = result.Updated["t"];
            Assert.Equal("-50,-50 5350,-50 5350,4050 -50,4050", PathOf(wall));
            Assert.Equal(0, At(wall, "d").DistanceTo(P(2800, -50)), 3);
            Assert.Equal(900, wall.Openings.Single().Width);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(15)]
        public void Room_Pulled_Away_From_A_Door_That_Was_Not_Picked_Keeps_The_Door_And_The_Wall_Whole(double coat)
        {
            // Khung chọn chỉ bắt má phải, block cửa không được chọn: cửa đứng yên, phòng dài ra, tường liền tới cửa (không xé phòng thành từng đoạn).
            WallRegionStretchResult result = Pull(Right(2700, 300), null, Room(coat));

            Wall wall = Assert.Single(result.Updated).Value;
            Assert.True(wall.Closed);
            Assert.Equal("-50,-50 5350,-50 5350,4050 -50,4050", PathOf(wall));
            Assert.Equal(0, At(wall, "d").DistanceTo(P(2500, -50)), 3);
            Assert.Equal(900, wall.Openings.Single().Width);
        }

        [Theory]
        [InlineData(0, 300, 1200, 2650)]
        [InlineData(15, 300, 1200, 2650)]
        [InlineData(0, -200, 700, 2400)]
        public void One_Pulled_Jamb_Makes_The_Door_Wider_Or_Narrower(double coat, double by, double width, double center)
        {
            WallRegionStretchResult result = Pull(p => p.Y < 1 && p.X > 2900 && p.X < 3000 ? P(p.X + by, p.Y) : p, null, Room(coat));

            Wall wall = Assert.Single(result.Updated).Value;
            Assert.Equal("-50,-50 5050,-50 5050,4050 -50,4050", PathOf(wall));
            Assert.Equal(width, wall.Openings.Single().Width);
            Assert.Equal(0, At(wall, "d").DistanceTo(P(center, -50)), 3);
        }

        [Fact]
        public void Pier_Between_Two_Doors_Can_Be_Slid()
        {
            Wall wall = Path("w", false, 0, P(0, 0), P(6000, 0));
            wall.Openings.Add(Door("a", 1500));
            wall.Openings.Add(Door("b", 3500));
            WallRegionStretchResult result = Pull(p => p.X > 1900 && p.X < 3100 ? P(p.X + 200, p.Y) : p, null, wall);

            Assert.Equal(new[] { 1100d, 700d }, result.Updated["w"].Openings.OrderBy(o => o.Station).Select(o => o.Width).ToArray());
        }

        [Fact]
        public void Everything_Beyond_The_First_Door_Is_Pulled_With_Its_Own_Door()
        {
            // Khung chọn cắt qua cửa thứ nhất (block không được chọn), cửa thứ hai và đầu tường đi cùng → cửa một đứng yên, không rộng ra.
            Wall wall = Path("w", false, 0, P(0, 0), P(6000, 0));
            wall.Openings.Add(Door("a", 1500));
            wall.Openings.Add(Door("b", 3500));
            WallRegionStretchResult result = Pull(Right(1700, 300), new Dictionary<string, Vector2> { ["b"] = P(300, 0) }, wall);

            Wall now = result.Updated["w"];
            Assert.Equal("0,0 6300,0", PathOf(now));
            Assert.Equal(new[] { 1500d, 3800d }, now.Openings.OrderBy(o => o.Station).Select(o => Math.Round(o.Station, 3)).ToArray());
            Assert.All(now.Openings, o => Assert.Equal(900, o.Width));
        }

        [Fact]
        public void Slanted_Jamb_Is_Not_A_Stretch()
        {
            Assert.Empty(Pull(p => p.Y < -50 && p.X > 2900 && p.X < 3000 ? P(p.X + 200, p.Y) : p, null, Room()).Read);
        }

        [Fact]
        public void Joined_Walls_Of_A_Room_Follow_Their_Corners()
        {
            Wall[] walls =
            {
                Path("a", false, 0, P(-50, -50), P(5050, -50)), Path("b", false, 0, P(5050, -50), P(5050, 4050)),
                Path("c", false, 0, P(5050, 4050), P(-50, 4050)), Path("d", false, 0, P(-50, 4050), P(-50, -50)),
            };
            WallRegionStretchResult result = Pull(Right(4000, 1500), null, walls);

            Assert.NotEmpty(result.Read);
            Assert.Equal(new[] { "a", "b", "c" }, result.Updated.Keys.OrderBy(k => k).ToArray());
            Assert.Equal("-50,-50 6550,-50", PathOf(result.Updated["a"]));
            Assert.Equal("6550,-50 6550,4050", PathOf(result.Updated["b"]));
            Assert.Equal("6550,4050 -50,4050", PathOf(result.Updated["c"]));
            Assert.All(result.Updated.Values, w => Assert.Equal(0, w.AxisOffset, 6)); // trục đi theo tường, không lệch khỏi tường
        }

        [Fact]
        public void Partition_Follows_The_Wall_It_Ends_On()
        {
            Wall main = Path("m", false, 0, P(0, 0), P(6000, 0));
            Wall stem = Path("s", false, 0, P(2000, 0), P(2000, 3000));
            WallRegionStretchResult result = Pull(p => p.Y < 100 ? P(p.X, p.Y - 400) : p, null, main, stem);

            Assert.NotEmpty(result.Read);
            Assert.Equal("0,-400 6000,-400", PathOf(result.Updated["m"]));
            Assert.Equal("2000,-400 2000,3000", PathOf(result.Updated["s"]));
        }

        [Fact]
        public void Partition_Slides_Along_The_Main_Wall()
        {
            Wall main = Path("m", false, 0, P(0, 0), P(6000, 0));
            Wall stem = Path("s", false, 0, P(2000, 0), P(2000, 3000));
            WallRegionStretchResult result = Pull(p => p.X > 1500 && p.X < 2500 ? P(p.X + 800, p.Y) : p, null, main, stem);

            Assert.NotEmpty(result.Read);
            Assert.Equal("2800,0 2800,3000", PathOf(Assert.Single(result.Updated).Value));
        }

        /// <summary>Phòng <see cref="Room"/> và phòng chép sang phải sát bên: vách giữa dùng chung (WallDuplicates) nên phòng bên là tường hở nối vào.</summary>
        private static Wall[] TwoRooms(double coat, bool sharedDoor)
        {
            Wall room = Room(coat, door: false), beside = Path("u", true, coat, P(5050, -50), P(10150, -50), P(10150, 4050), P(5050, 4050));
            if (sharedDoor)
            {
                room.Openings.Add(Door("d", 5100 + 2050)); // giữa vách chung
            }

            return new[] { room, Assert.Single(WallDuplicates.Resolve(new[] { beside }, new[] { room }).Rest["u"]) };
        }

        [Theory]
        [InlineData(0, false, true)]
        [InlineData(0, false, false)]
        [InlineData(0, true, true)]
        [InlineData(0, true, false)]
        [InlineData(15, true, true)]
        [InlineData(15, true, false)]
        public void Shared_Wall_Of_Two_Rooms_Is_Pulled_For_Both(double coat, bool door, bool onlyInside)
        {
            // Khung chọn chỉ ôm vách giữa (góc trong hai phòng) hay ôm cả nét ngoài: nét ngoài chạy thẳng qua hai phòng nên hình như nhau.
            Dictionary<string, Vector2>? doors = door ? new Dictionary<string, Vector2> { ["d"] = P(500, 0) } : null;
            WallRegionStretchResult result = Pull(p => p.X > 4800 && p.X < 5300 && (!onlyInside || (p.Y > -40 && p.Y < 4040)) ? P(p.X + 500, p.Y) : p, doors, TwoRooms(coat, door));

            Assert.NotEmpty(result.Read);
            Assert.Equal("-50,-50 5550,-50 5550,4050 -50,4050", PathOf(result.Updated["t"]));
            Assert.Equal("5550,-50 10150,-50 10150,4050 5550,4050", PathOf(result.Updated["u"]));
            if (door)
            {
                Assert.Equal(0, At(result.Updated["t"], "d").DistanceTo(P(5550, 2000)), 3);
            }
        }

        [Fact]
        public void Only_The_Region_Beyond_The_Door_Is_Pulled()
        {
            Wall wall = Path("w", false, 0, P(0, 0), P(6000, 0));
            wall.Openings.Add(Door("d", 2000));
            WallRegionStretchResult result = Pull(p => p.X > 5000 ? P(p.X + 500, p.Y) : p, null, wall);

            Assert.NotEmpty(result.Read);
            Assert.Equal("0,0 6500,0", PathOf(result.Updated["w"]));
            Assert.Equal(2000, result.Updated["w"].Openings.Single().Station, 3);
        }

        [Fact]
        public void Wall_Between_Two_Columns_Follows_The_Moved_Column()
        {
            // Cột 300 × 300 ở hai đầu; người dùng STRETCH cả cột phải + đầu tường sang phải 900 (cột đã ở chỗ mới lúc đọc).
            double shift = 0;
            WallShape Between(Wall w, IReadOnlyCollection<Wall> all)
            {
                WallShape shape = WallGeometry.Compute(w);
                WallColumnCut.Apply(shape, new[] { Square(0, 0), Square(6000 + shift, 0) });
                return shape;
            }

            Wall wall = Path("w", false, 0, P(0, 0), P(6000, 0));
            List<WallRegion> drawn = WallRegions.Build(new[] { WallRegions.PieceOf(wall, Between(wall, new[] { wall })) });
            WallRegion region = Assert.Single(drawn);
            Assert.Contains(region.Outer.Points, p => Math.Abs(p.X - 5850) < 0.01);
            shift = 900;
            var now = new WallRegionNow(WallRegionData.From(region, "L1"),
                region.Loops.Select(l => (IReadOnlyList<BulgePoint>?)l.Points.Select(p => new BulgePoint(p.X > 3000 ? P(p.X + 900, p.Y) : p, 0)).ToList()).ToList());
            WallRegionStretchResult result = WallRegionStretch.Apply(new[] { now }, new Dictionary<string, Wall> { ["w"] = wall }, Between);

            Assert.NotEmpty(result.Read);
            Assert.Equal("0,0 6900,0", PathOf(result.Updated["w"]));
        }

        private static List<Vector2> Square(double x, double y) => new List<Vector2> { P(x - 150, y - 150), P(x + 150, y - 150), P(x + 150, y + 150), P(x - 150, y + 150) };

        [Fact]
        public void Free_Wall_Corner_Follows_The_Pull()
        {
            Wall free = Path("f", false, 0, P(0, 0), P(3000, 0));
            WallFree.Reshape(free, new[] { P(0, -100), P(3000, -100), P(3400, 300), P(0, 100) });
            WallRegionStretchResult result = Pull(p => p.X > 3200 ? P(p.X + 200, p.Y + 100) : p, null, free);

            Assert.NotEmpty(result.Read);
            Assert.Contains(WallFree.Points(result.Updated["f"]), p => p.DistanceTo(P(3600, 400)) < 0.5);
        }

        [Fact]
        public void Slanted_Pull_And_One_Pulled_Face_Are_Left_To_The_Other_Readings()
        {
            Assert.Empty(Pull(Right(4000, 300, -200), null, Room()).Read); // xiên: bề dày không còn đều
            Assert.Empty(Pull(p => p.X > 5080 ? P(p.X + 60, p.Y) : p, null, Room()).Read); // một mặt: tường dày lên
        }

        [Fact]
        public void Door_Without_Room_Is_Not_A_Stretch()
        {
            WallRegionStretchResult result = Pull(Right(3500, -2300), null, Room()); // phòng ngắn lại còn 2,7 m: cửa quá góc

            Assert.Empty(result.Read);
        }

        [Fact]
        public void Untouched_Level_Stays()
        {
            WallRegionStretchResult result = Pull(p => p, null, Room());

            Assert.Empty(result.Read);
            Assert.Empty(result.Updated);
        }

        [Fact]
        public void Strange_Shape_Beside_Does_Not_Stop_The_Stretched_Room()
        {
            // Hai phòng rời nhau cùng tầng: phòng này kéo giãn, phòng kia kéo xiên → phòng này vẫn đọc xong, phòng kia để cách đọc khác lo.
            Wall far = Path("u", true, 0, P(20000, 0), P(24000, 0), P(24000, 3000), P(20000, 3000));
            WallRegionStretchResult result = Pull(p => p.X > 22000 ? P(p.X + 300, p.Y - 200) : p.X > 3500 && p.X < 10000 ? P(p.X + 300, p.Y) : p, null, Room(), far);

            Assert.Equal("t", Assert.Single(result.Updated).Key);
            Assert.Equal(new[] { "t" }, Assert.Single(result.Read).Data.WallIds);
        }

        [Fact]
        public void Room_Pulled_Onto_Another_Room_Is_Still_Read()
        {
            // Kéo tường phải của phòng chồng lên phòng bên cạnh: hai hình cắt nhau trên bản vẽ, nối góc là việc của bước sau.
            Wall next = Path("n", true, 0, P(5600, -50), P(9000, -50), P(9000, 4050), P(5600, 4050));
            WallRegionStretchResult result = Pull(p => p.X > 3500 && p.X < 5400 ? P(p.X + 550, p.Y) : p, null, Room(), next);

            Assert.Equal("-50,-50 5600,-50 5600,4050 -50,4050", PathOf(Assert.Single(result.Updated).Value));
        }

        [Fact]
        public void Different_Material_Beside_Still_Belongs_To_The_Same_Cluster()
        {
            // Vách ngăn khác vật liệu chạm tường chính: hai vùng gộp, tool đã cắt nối với nhau — kéo tường chính thì vách theo.
            Wall main = Path("m", false, 0, P(0, 0), P(6000, 0));
            Wall stem = Path("s", false, 0, P(2000, 0), P(2000, 3000));
            stem.MaterialId = "glass";
            WallRegionStretchResult result = Pull(p => p.Y < 100 ? P(p.X, p.Y - 400) : p, null, main, stem);

            Assert.Equal(new[] { "m", "s" }, result.Updated.Keys.OrderBy(k => k).ToArray());
            Assert.Equal(2, result.Read.Count);
        }
    }
}
