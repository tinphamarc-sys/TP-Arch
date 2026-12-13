using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class LevelSetsTests
    {
        private static readonly List<LevelLine> TwoSections = new List<LevelLine>
        {
            // Mặt cắt 1: ±0.000 ở Y = 1000, X 0 → 8000
            new LevelLine(0, 1000, 0, 8000),
            new LevelLine(3600, 4600, 0, 8000),
            new LevelLine(6900, 7900, 500, 8000), // ngắn hơn (đã kéo đầu) vẫn cùng bộ
            // Mặt cắt 2 ngay bên phải (cách 20 m), ±0.000 ở Y = 0
            new LevelLine(0, 0, 28000, 36000),
            new LevelLine(3000, 3000, 28000, 36000),
        };

        [Fact]
        public void Members_Are_Same_Zero_And_Overlapping_Column()
        {
            Assert.Equal(new[] { 0, 1, 2 }, LevelSets.Members(TwoSections, 1, 2000));
            Assert.Equal(new[] { 3, 4 }, LevelSets.Members(TwoSections, 4, 2000));
        }

        [Fact]
        public void Same_Zero_Far_Apart_Is_Another_Set()
        {
            var lines = new List<LevelLine> { new LevelLine(0, 0, 0, 5000), new LevelLine(3000, 3000, 30000, 35000) };

            Assert.Equal(new[] { 0 }, LevelSets.Members(lines, 0, 2000));
        }

        [Fact]
        public void Host_Gives_Cos_From_Nearest_Line_Of_The_Column()
        {
            int host = LevelSets.Host(TwoSections, 1000, 7000, 11200, 2000); // bấm trên nét +6.900 → cos +10.200
            Assert.Equal(2, host);
            Assert.Equal(10200, LevelSets.CosAt(TwoSections[host], 11200));

            host = LevelSets.Host(TwoSections, 29000, 30000, -450, 2000);
            Assert.Equal(3, host);
            Assert.Equal(-450, LevelSets.CosAt(TwoSections[host], -450));
        }

        [Fact]
        public void Host_Misses_Far_Away_Picks()
        {
            Assert.Equal(-1, LevelSets.Host(TwoSections, 14000, 18000, 3000, 2000)); // giữa hai mặt cắt
            Assert.Equal(-1, LevelSets.Host(TwoSections, 0, 8000, 7900 + LevelSets.VerticalReach + 10, 2000)); // mặt cắt khác xếp chồng phía trên
        }

        [Fact]
        public void Frame_Round_Trip_And_Rotated_Line()
        {
            double angle = Math.PI / 6;
            var p = new Vector2(1234, -567);
            Vector2 back = LevelSets.FromFrame(LevelSets.ToFrame(p, angle), angle);
            Assert.True(back.IsEqualTo(p));

            // Nét vẽ ở UCS xoay 30°: trong hệ phương vẽ là nét ngang.
            Vector2 a = LevelSets.FromFrame(new Vector2(0, 3300), angle);
            Vector2 b = LevelSets.FromFrame(new Vector2(6000, 3300), angle);
            LevelLine line = LevelSets.Line(new Segment2(a, b), 3300, angle);
            Assert.Equal(3300, line.Y, 6);
            Assert.Equal(0, line.Zero, 6);
            Assert.Equal(6000, line.X1 - line.X0, 6);
            Assert.True(LevelSets.SameAngle(angle, angle + (2 * Math.PI)));
            Assert.False(LevelSets.SameAngle(angle, angle + Math.PI));
        }

        [Fact]
        public void Levels_Of_A_Set_Sorted_One_Per_Cos()
        {
            List<BuildingLevel> levels = LevelSets.Levels(new[] { (3300.0, "Tầng 2"), (0.0, string.Empty), (0.0, "Tầng 1"), (6600.0, "Mái") });

            Assert.Equal(new[] { 0.0, 3300, 6600 }, levels.Select(l => l.Elevation));
            Assert.Equal(new[] { "Tầng 1", "Tầng 2", "Mái" }, levels.Select(l => l.Name));
        }
    }
}
