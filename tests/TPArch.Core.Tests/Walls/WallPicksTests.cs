using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Bấm, quét lên nét chung của nhiều tường: đang chỉ tường nào (spec docs/specs/walls/wall-loose.md mục "Chọn tường").</summary>
    public class WallPicksTests
    {
        private static Wall Line(string name, double thickness, string justification, params (double X, double Y)[] points)
        {
            Wall wall = Straight(1000, thickness, justification);
            wall.Name = name;
            wall.Path = points.Select(p => new WallVertex(p.X, p.Y)).ToList();
            return wall;
        }

        /// <summary>Phòng 5 × 4 m, bốn tường rời đã nối góc (đường vẽ ở mép trong).</summary>
        private static List<Wall> Room()
        {
            var walls = new List<Wall>
            {
                Line("dưới", 100, WallJustification.Left, (0, 0), (5000, 0)),
                Line("phải", 100, WallJustification.Left, (5000, 0), (5000, 4000)),
                Line("trên", 100, WallJustification.Left, (5000, 4000), (0, 4000)),
                Line("trái", 100, WallJustification.Left, (0, 4000), (0, 0)),
            };
            WallJoinResult joins = WallJoiner.Compute(walls);
            foreach (Wall wall in walls)
            {
                wall.Joins = joins.Joins[wall.Id];
            }

            return walls;
        }

        private static List<Vector2> Window(double x0, double y0, double x1, double y1) =>
            new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };

        private static string Names(IEnumerable<Wall> walls) => string.Join(" ", walls.Select(w => w.Name).OrderBy(n => n, StringComparer.Ordinal));

        private static string At(IEnumerable<Wall> walls, double x, double y) => walls.OrderBy(w => WallPicks.Distance(w, new Vector2(x, y))).First().Name;

        [Theory]
        [InlineData(-100, 1000, "trái")]
        [InlineData(0, 1000, "trái")]
        [InlineData(3000, -100, "dưới")]
        [InlineData(5100, 3500, "phải")]
        [InlineData(3500, 4000, "trên")]
        public void Click_On_The_Common_Outline_Means_The_Wall_Under_It(double x, double y, string name) => Assert.Equal(name, At(Room(), x, y));

        [Fact]
        public void Back_To_Back_Walls_Are_Told_Apart_By_Body_Not_By_Drawn_Edge()
        {
            Wall a = Line("a", 100, WallJustification.Left, (0, 0), (5000, 0)); // thân y −100…0
            Wall b = Line("b", 100, WallJustification.Left, (0, -100), (5000, -100)); // thân y −200…−100, đường vẽ nằm sát thân a

            Assert.Equal("a", At(new[] { a, b }, 2000, -90));
            Assert.Equal("b", At(new[] { a, b }, 2000, -110));
            Assert.Equal(-50, WallPicks.Distance(a, new Vector2(2000, -50)), 6);
            Assert.Equal(0, WallPicks.Distance(a, new Vector2(2000, 0)), 6);
            Assert.Equal(300, WallPicks.Distance(a, new Vector2(2000, 300)), 6);
        }

        [Fact]
        public void Thick_Wall_Wins_Inside_Its_Own_Body()
        {
            Wall thick = Line("dày", 400, WallJustification.Center, (0, 0), (5000, 0));
            Wall thin = Line("mỏng", 100, WallJustification.Center, (0, 250), (5000, 250));

            Assert.Equal("dày", At(new[] { thin, thick }, 2000, 190));
            Assert.Equal("mỏng", At(new[] { thin, thick }, 2000, 210));
        }

        [Fact]
        public void Crossing_Takes_Only_The_Walls_It_Touches()
        {
            List<Wall> room = Room();

            Assert.Equal("dưới phải", Names(WallPicks.InWindow(room, Window(4500, -800, 5500, 800), crossing: true)));
            Assert.Equal("trên", Names(WallPicks.InWindow(room, Window(2000, 3500, 3000, 4050), crossing: true)));
            Assert.Equal("trên", Names(WallPicks.InWindow(room, Window(2000, 4020, 2050, 4060), crossing: true))); // khung nhỏ lọt trong thân tường
            Assert.Empty(WallPicks.InWindow(room, Window(500, 500, 4500, 3500), crossing: true));
        }

        [Fact]
        public void Window_Takes_Only_The_Walls_Wholly_Inside()
        {
            List<Wall> room = Room();

            Assert.Equal("dưới phải trái trên", Names(WallPicks.InWindow(room, Window(-500, -500, 5500, 4500), crossing: false)));
            Assert.Empty(WallPicks.InWindow(room, Window(4500, -800, 5500, 800), crossing: false));
            Assert.Empty(WallPicks.InWindow(room, Window(-20, -20, 5020, 4020), crossing: false)); // chỉ trùm nét trong
            Assert.Single(WallPicks.InWindow(room, Window(4900, -150, 5200, 4200), crossing: false));
        }

        [Fact]
        public void Door_Gap_Belongs_To_No_Wall_Body()
        {
            Wall wall = Line("a", 100, WallJustification.Center, (0, 0), (5000, 0));
            wall.Openings.Add(new WallOpening { Id = Guid.NewGuid().ToString("D"), Station = 2500, Width = 900, Height = 2200 });

            Assert.Empty(WallPicks.InWindow(new[] { wall }, Window(2300, -500, 2700, 500), crossing: true));
            Assert.Single(WallPicks.InWindow(new[] { wall }, Window(1900, -500, 2700, 500), crossing: true));
            Assert.Single(WallPicks.InWindow(new[] { wall }, Window(-500, -500, 5500, 500), crossing: false));
        }

        [Fact]
        public void Arc_And_Free_Walls_Are_Read_From_Their_Real_Body()
        {
            Wall arc = Line("cong", 100, WallJustification.Center, (0, 0), (4000, 0));
            arc.Path[0].Bulge = -1; // nửa đường tròn phía trên, đỉnh (2000, 2000)
            Wall free = Line("tự do", 100, WallJustification.Center, (0, -1000), (4000, -1000));
            free.Outline = new List<WallVertex> { new WallVertex(0, -1100), new WallVertex(4000, -1100), new WallVertex(4000, -700), new WallVertex(0, -900) };

            Assert.Equal("cong", At(new[] { arc, free }, 2000, 2000));
            Assert.Equal("cong", Names(WallPicks.InWindow(new[] { arc, free }, Window(1500, 1500, 2500, 2500), crossing: true)));
            Assert.Equal("tự do", Names(WallPicks.InWindow(new[] { arc, free }, Window(3500, -760, 3900, -500), crossing: true)));
            Assert.Equal("tự do", Names(WallPicks.InWindow(new[] { arc, free }, Window(-10, -1200, 4010, -600), crossing: false)));
        }

        [Fact]
        public void Plaster_Is_Not_The_Wall_When_Sweeping_And_A_Pixel_Of_Slack_Is_Allowed()
        {
            Wall wall = Line("a", 100, WallJustification.Center, (0, 0), (5000, 0)); // thân y −50…50
            wall.Finishes.Left.Thickness = 15;
            wall.Finishes.Right.Thickness = 15;

            Assert.Empty(WallPicks.InWindow(new[] { wall }, Window(1000, 55, 2000, 400), crossing: true));
            Assert.Single(WallPicks.InWindow(new[] { wall }, Window(1000, 55, 2000, 400), crossing: true, slack: 10));
            Assert.Empty(WallPicks.InWindow(new[] { wall }, Window(5, -200, 6000, 200), crossing: false));
            Assert.Single(WallPicks.InWindow(new[] { wall }, Window(5, -200, 6000, 200), crossing: false, slack: 10));
        }

        [Fact]
        public void Broken_Input_Picks_Nothing()
        {
            Assert.Empty(WallPicks.InWindow(Room(), new List<Vector2>(), crossing: true));
            Assert.Empty(WallPicks.InWindow(new[] { new Wall() }, Window(0, 0, 10, 10), crossing: true));
        }
    }
}
