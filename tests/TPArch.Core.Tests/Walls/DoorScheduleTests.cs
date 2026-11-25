using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Interior;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Thống kê cửa + khối xây trừ lanh tô + tường phòng trừ cửa (R6a, spec docs/specs/walls/door-schedule.md).</summary>
    public class DoorScheduleTests
    {
        private static readonly List<DoorType> Types = new List<DoorType>
        {
            new DoorType { Id = "t-d1", Code = "D1", Description = "Cửa đi 1 cánh 900", DoorTypeId = "door" },
            new DoorType { Id = "t-s1", Code = "S1", Description = "Cửa sổ 1200", DoorTypeId = "window" },
            new DoorType { Id = "t-d10", Code = "D10", Description = "Cửa đi lớn", DoorTypeId = "door" },
            new DoorType { Id = "t-d2", Code = "D2", Description = "Cửa WC", DoorTypeId = "door" },
        };

        private static Wall MakeWall(double x0, double y0, double x1, double y1, string levelId = "")
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(x0, y0), new WallVertex(x1, y1) };
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.Height = 3000;
            wall.LevelId = levelId;
            return wall;
        }

        private static WallOpening Opening(string typeId, double station, double width, double height, double sill = 0, string name = "")
        {
            WallOpening opening = WallOpening.CreateNew();
            opening.TypeId = typeId;
            opening.Station = station;
            opening.Width = width;
            opening.Height = height;
            opening.SillHeight = sill;
            opening.Name = name;
            return opening;
        }

        [Fact]
        public void Doors_Group_By_Type_And_Size_In_Natural_Order()
        {
            Wall a = MakeWall(0, 0, 10000, 0);
            a.Openings.Add(Opening("t-d1", 1000, 900, 2200));
            a.Openings.Add(Opening("t-d1", 3000, 900, 2200));
            a.Openings.Add(Opening("t-s1", 5000, 1200, 1500, 900));
            a.Openings.Add(Opening("t-d10", 7000, 1600, 2400));
            Wall b = MakeWall(0, 5000, 10000, 5000);
            b.Openings.Add(Opening("t-d1", 1000, 900, 2200));
            b.Openings.Add(Opening("t-d2", 3000, 700, 2100));
            b.Openings.Add(Opening("gone", 6000, 700, 2100, name: "D-9"));
            var settings = new ProjectSettings();
            settings.DoorTypes.Add(new DoorTypeDefinition("door", "Cửa đi", "D"));
            settings.DoorTypes.Add(new DoorTypeDefinition("window", "Cửa sổ", "S"));

            List<DoorScheduleRow> rows = DoorScheduleRules.Rows(new[] { a, b }, Types, DoorScheduleRules.CategoryNames(settings), null);

            Assert.Equal(new[] { "D1", "D2", "D10", "S1", "D-9?" }, rows.Select(r => r.Code).ToArray());
            Assert.Equal(3, rows[0].Count);
            Assert.Equal(5.94, rows[0].Area, 6);
            Assert.Equal("Cửa đi", rows[0].Category);
            Assert.Equal("Cửa sổ", rows[3].Category);
            Assert.Equal(900, rows[3].Sill);
            Assert.Equal("1200×1500", rows[3].SizeText);
            Assert.Equal("(chưa có kiểu)", rows[4].Description);

            var drawing = TableDrawing.Build(DoorScheduleRules.Table(rows, new DoorSchedule()));
            Assert.Contains(drawing.Texts, t => t.Text == "THỐNG KÊ CỬA");
            Assert.Contains(drawing.Texts, t => t.Text == "7"); // tổng số cửa
        }

        [Fact]
        public void Same_Type_With_Different_Size_Gets_Own_Row_And_Level_Filter_Works()
        {
            Wall a = MakeWall(0, 0, 10000, 0, "L1");
            a.Openings.Add(Opening("t-d1", 1000, 900, 2200));
            a.Openings.Add(Opening("t-d1", 3000, 800, 2200));
            Wall b = MakeWall(0, 5000, 10000, 5000, "L2");
            b.Openings.Add(Opening("t-d1", 1000, 900, 2200));

            Assert.Equal(2, DoorScheduleRules.Rows(new[] { a, b }, Types, null, "L1").Count);
            Assert.Single(DoorScheduleRules.Rows(new[] { a, b }, Types, null, "L2"));
            Assert.Equal(3, DoorScheduleRules.Rows(new[] { a, b }, Types, null, null).Sum(r => r.Count));
        }

        [Fact]
        public void Masonry_Deducts_Lintels_When_Enabled()
        {
            Wall wall = MakeWall(0, 0, 6000, 0);
            wall.Openings.Add(Opening("t-d1", 3000, 1000, 2100));
            var types = new List<WallType>();

            double plain = WallScheduleRules.Rows(new[] { wall }, types, null).Single().Masonry;
            double withLintel = WallScheduleRules.Rows(new[] { wall }, types, null, new LintelSettings()).Single().Masonry;
            double disabled = WallScheduleRules.Rows(new[] { wall }, types, null, new LintelSettings { Enabled = false }).Single().Masonry;

            Assert.Equal(1.4 * 0.2 * 0.1, plain - withLintel, 6); // lanh tô 1000 + 2 × 200 gối, dày tường 200, cao 100 (mặc định 25/11)
            Assert.Equal(plain, disabled, 9);
        }

        [Fact]
        public void Room_Wall_Area_Deducts_Doors_And_Windows_Below_Ceiling()
        {
            Wall bottom = MakeWall(0, 0, 4000, 0);
            bottom.Openings.Add(Opening("t-d1", 2000, 900, 2100));
            Wall left = MakeWall(0, 0, 0, 4000);
            left.Openings.Add(Opening("t-s1", 2000, 1200, 2000, 900));
            Wall far = MakeWall(0, 10000, 4000, 10000);
            far.Openings.Add(Opening("t-d1", 2000, 900, 2100));
            var room = new Room
            {
                Boundary = new List<RoomVertex> { new RoomVertex(100, 100), new RoomVertex(3900, 100), new RoomVertex(3900, 3900), new RoomVertex(100, 3900) },
                CeilingHeight = 2700,
            };

            Assert.Equal(15.2 * 2.7, RoomRules.WallArea(room), 6);
            Assert.Equal((0.9 * 2.1) + (1.2 * 1.8), RoomRules.OpeningArea(room, new[] { bottom, left, far }), 6);
            Assert.Equal((15.2 * 2.7) - 4.05, RoomRules.WallArea(room, new[] { bottom, left, far }), 6);
        }
    }
}
