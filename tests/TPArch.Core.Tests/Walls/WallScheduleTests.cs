using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Sheets;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    public class WallScheduleTests
    {
        private static Wall Typed(WallType type, double length, string levelId = "")
        {
            var template = new WallTemplate();
            WallTypeRules.ApplyTo(type, template);
            Wall wall = template.CreateWall(new[] { P(0, 0), P(length, 0) }, false, NewSettings());
            wall.LevelId = levelId;
            return wall;
        }

        [Fact]
        public void Rows_Group_By_Type_In_Type_Order()
        {
            List<WallType> types = WallTypeRules.Defaults(NewSettings());
            WallType t110 = types.First(t => t.Thickness == 110);
            WallType t220 = types.First(t => t.Thickness == 220);
            var walls = new[] { Typed(t220, 4000), Typed(t110, 3000), Typed(t110, 2000) };

            List<WallScheduleRow> rows = WallScheduleRules.Rows(walls, types, null);

            Assert.Equal(new[] { "T110", "T220" }, rows.Select(r => r.Code));
            Assert.Equal(2, rows[0].Count);
            Assert.Equal(5.0, rows[0].Length, 6);
            Assert.True(rows[1].Masonry > 0);
        }

        [Fact]
        public void Rows_Untyped_Grouped_By_Thickness_And_Filtered_By_Level()
        {
            List<WallType> types = WallTypeRules.Defaults(NewSettings());
            Wall old = new WallTemplate { Thickness = 150 }.CreateWall(new[] { P(0, 0), P(1000, 0) }, false, NewSettings());
            old.LevelId = "L1";
            var walls = new[] { old, Typed(types[1], 3000, "L2") };

            List<WallScheduleRow> rows = WallScheduleRules.Rows(walls, types, "L1");

            Assert.Single(rows);
            Assert.Equal("T150?", rows[0].Code);
        }

        [Fact]
        public void Table_Has_Header_Rows_And_Total()
        {
            var rows = new List<WallScheduleRow> { new WallScheduleRow { Code = "T110", Count = 2, Length = 5 } };

            SheetDrawing d = TableDrawing.Build(WallScheduleRules.Table(rows, new WallSchedule { Scale = 100, LevelName = "Tầng 1" }));

            Assert.Contains(d.Texts, t => t.Text == "THỐNG KÊ TƯỜNG — TẦNG 1");
            Assert.Contains(d.Texts, t => t.Text == "TỔNG");
            Assert.Equal(7 * 100 * 4, d.Height, 6);
            Assert.Equal(146 * 100, d.Width, 6);
        }
    }
}
