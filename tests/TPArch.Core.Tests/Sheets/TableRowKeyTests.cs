using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Sheets;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Sheets
{
    /// <summary>Bảy loại bảng của tool: mỗi dòng một khóa giữ nguyên khi món đổi tên, đổi cỡ; dòng người dùng xóa thì số thứ tự, dòng tổng tính lại.</summary>
    public class TableRowKeyTests
    {
        /// <summary>Xóa dòng đầu của bảng <paramref name="spec"/>: dòng kế lên số 1, tổng ở cột <paramref name="sumColumn"/> còn <paramref name="left"/>.</summary>
        private static void Drops(TableSpec spec, string sumColumn, string left)
        {
            Assert.Equal(spec.Rows.Count, spec.RowKeys.Distinct().Count());
            Assert.All(spec.RowKeys, k => Assert.True(TableKeys.IsData(k), k));
            TableSpec less = spec.Without(new[] { spec.RowKeys[0] });
            Assert.Equal(spec.RowKeys.Skip(1), less.RowKeys);
            Assert.Equal((spec.Title, spec.Scale), (less.Title, less.Scale));
            Assert.Equal("1", less.Rows[0][0]);
            Assert.Equal(spec.Rows[1].Skip(1), less.Rows[0].Skip(1));
            Assert.Equal(left, less.Text(TableKeys.Totals, sumColumn));
        }

        private static Wall Wall(string typeId, double length, params (string TypeId, double Width)[] doors)
        {
            Wall wall = TPArch.Core.Walls.Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(length, 0) };
            wall.Thickness = 200;
            wall.Height = 3000;
            wall.TypeId = typeId;
            foreach ((string id, double width) in doors)
            {
                WallOpening opening = WallOpening.CreateNew();
                (opening.TypeId, opening.Station, opening.Width, opening.Height) = (id, 1000 + (1500 * wall.Openings.Count), width, 2200);
                wall.Openings.Add(opening);
            }

            return wall;
        }

        [Fact]
        public void Walls()
        {
            Wall[] walls = { Wall("a", 4000), Wall("b", 6000), Wall("gone", 1000) };
            TableSpec Table(string code) => WallScheduleRules.Table(
                WallScheduleRules.Rows(walls, new[] { new WallType { Id = "a", Code = code }, new WallType { Id = "b", Code = "T200" } }, null), new WallSchedule { Scale = 50 });
            Assert.Equal(Table("T100").RowKeys, Table("T105").RowKeys);
            Assert.Equal(new[] { "type:a", "type:b", "thk:200" }, Table("T100").RowKeys);
            Drops(Table("T100"), "DAI_M", "7.00");
        }

        [Fact]
        public void Doors()
        {
            TableSpec Table(double width) => DoorScheduleRules.Table(
                DoorScheduleRules.Rows(new[] { Wall("a", 9000, ("d1", width), ("d2", 800), ("d2", 800)) },
                    new[] { new DoorType { Id = "d1", Code = "D1" }, new DoorType { Id = "d2", Code = "D2" } }, null, null), new DoorSchedule());
            Assert.NotEqual(Table(900).RowKeys[0], Table(1000).RowKeys[0]);
            Assert.Equal(TableKeys.Item(Table(900).RowKeys[0]), TableKeys.Item(Table(1000).RowKeys[0]));
            Drops(Table(900), "SL", "2");
        }

        [Fact]
        public void Components()
        {
            TableSpec Table(string code)
            {
                var types = new List<ColumnType> { new ColumnType { Id = "c1", Code = code, Width = 220, Depth = 220 }, new ColumnType { Id = "c2", Code = "C2", Width = 300, Depth = 300 } };
                Column[] columns = { ColumnRules.Create(types[0], default, 0, "1-A"), ColumnRules.Create(types[1], new Vector2(4000, 0), 0, "2-A") };
                return ComponentScheduleRules.Table(ComponentScheduleRules.Rows(columns, types, new BeamMeasure[0], new BeamType[0], new Slab[0], new SlabType[0],
                    new[] { new Lintel { Length = 1300, Width = 220, Height = 150 } }, null), new ComponentSchedule());
            }

            Assert.Equal(new[] { "Cột:c1", "Cột:c2", "Lanh tô:LT220" }, Table("C1").RowKeys);
            Assert.Equal(Table("C1").RowKeys, Table("C1A").RowKeys);
            Drops(Table("C1"), "SL", "2");
        }

        [Fact]
        public void Rooms()
        {
            static Room Room(string id, string number, string name) => new Room { Id = id, Number = number, Name = name };
            TableSpec before = RoomScheduleRules.Table(new[] { Room("r1", "P1", "NGỦ"), Room("r2", "P2", "KHÁCH") }, new RoomSchedule());
            TableSpec after = RoomScheduleRules.Table(new[] { Room("r1", "P9", "NGỦ 1"), Room("r2", "P2", "KHÁCH") }, new RoomSchedule());
            Assert.Equal(before.RowKeys, after.RowKeys);
            Drops(before, "TEN_PHONG", "TỔNG (1 phòng)");
        }

        [Fact]
        public void Furniture()
        {
            static FurnitureScheduleRow Row(string name, string size, int count) => new FurnitureScheduleRow { Category = "Ngủ", Name = name, Size = size, Count = count };
            Assert.Equal(TableKeys.Item(Row("Giường", "1600×2000", 1).Key), TableKeys.Item(Row("Giường", "1800×2000", 1).Key));
            Drops(FurnitureRules.Table(new[] { Row("Giường", "1600×2000", 1), Row("Giường", "1800×2000", 3), Row("Tủ", "600×1200", 2) }, new FurnitureSchedule()), "SL", "5");
        }

        [Fact]
        public void Moldings()
        {
            static MoldingScheduleRow Row(string code, double price, double length) => new MoldingScheduleRow { Code = code, Size = "80×60", UnitPrice = price, Length = length };
            Assert.Equal(TableKeys.Item(Row("CT1", 0, 1).Key), TableKeys.Item(Row("CT1", 95000, 1).Key));
            Drops(MoldingScheduleRules.Table(new[] { Row("CT1", 0, 4000), Row("CT1", 95000, 2000), Row("CT2", 0, 3000) }, new MoldingSchedule()), "DAI_M", "5.00");
        }

        [Fact]
        public void Sheet_Index()
        {
            static SheetFrame Sheet(string id, string number, int order) => new SheetFrame { Id = id, Number = number, Name = "BẢN " + id, SortIndex = order };
            TableSpec spec = SheetRules.IndexTable(new[] { Sheet("a", "KT-01", 1), Sheet("b", "KT-02", 2), Sheet("c", "KT-03", 3) }, 100);
            Assert.Equal(3, spec.RowKeys.Distinct().Count());
            TableSpec less = spec.Without(new[] { spec.RowKeys[0] });
            Assert.Equal(new[] { "1", "2" }, less.Rows.Select(r => r[0]));
            Assert.Equal(spec.RowKeys.Skip(1), less.RowKeys);
            Assert.Equal(spec.RowKeys, SheetRules.IndexTable(new[] { Sheet("a", "KT-01", 1), Sheet("b", "KT-02a", 2), Sheet("c", "KT-03", 3) }, 100).RowKeys);
        }

        [Fact]
        public void Every_Head_Stands_On_One_Line()
        {
            var specs = new[]
            {
                WallScheduleRules.Table(new WallScheduleRow[0], new WallSchedule()),
                DoorScheduleRules.Table(new DoorScheduleRow[0], new DoorSchedule()),
                ComponentScheduleRules.Table(new ComponentScheduleRow[0], new ComponentSchedule()),
                RoomScheduleRules.Table(new Room[0], new RoomSchedule()),
                FurnitureRules.Table(new FurnitureScheduleRow[0], new FurnitureSchedule()),
                MoldingScheduleRules.Table(new MoldingScheduleRow[0], new MoldingSchedule()),
                MoldingScheduleRules.Table(new MoldingScheduleRow[0], new MoldingSchedule { Place = MoldingPlaces.Floor }),
                SheetRules.IndexTable(new SheetFrame[0], 100),
            };
            Assert.All(specs, spec => Assert.All(Enumerable.Range(0, spec.ColumnCount), c =>
                Assert.True(LetterWidths.Of(spec.Heads[c], spec.TextHeight) < spec.ColumnWidth(c) * 0.98,
                    $"{spec.Title}: {spec.Heads[c]} rộng {LetterWidths.Of(spec.Heads[c], 2.5):0.0} mm, cột {spec.WidthsMm[c]} mm")));
        }

        [Fact]
        public void Two_Frames_With_The_Same_Id_Still_Have_Two_Rows()
        {
            // Khung vừa chép, chưa kịp có mã riêng.
            TableSpec spec = SheetRules.IndexTable(new[] { new SheetFrame { Id = "a", Number = "1" }, new SheetFrame { Id = "a", Number = "2" } }, 100);
            Assert.Equal(2, spec.RowKeys.Distinct().Count());
            Assert.Single(spec.Without(new[] { spec.RowKeys[1] }).Rows);
        }
    }
}
