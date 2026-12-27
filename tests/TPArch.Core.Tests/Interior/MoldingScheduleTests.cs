using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Sheets;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Thống kê chỉ trần (CT4) + ⌖ Nét trần bấm trên mặt cắt (cos làm tròn theo cao trần phòng).</summary>
    public class MoldingScheduleTests
    {
        private static MoldingProfile Ct1 => MoldingProfiles.BuiltIn.First(p => p.Code == "CT1");

        private static CeilingMolding Molding(double price = 0, string supplier = "")
        {
            CeilingMolding m = CeilingMolding.Create(Ct1, MoldingKinds.Plan);
            m.UnitPrice = price;
            m.SupplierCode = supplier;
            return m;
        }

        [Fact]
        public void Piece_Length_Is_Measured_At_Wall_Face()
        {
            // Phòng 4000 × 3000 (CCW), chỉ kín bên trong: mép lùi 60 nhưng dài tính theo mặt tường = chu vi phòng.
            var room = new List<Vector2> { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(0, 3000) };
            CeilingMolding m = Molding();
            List<Vector2> edge = MoldingRules.EdgeFromWall(room, true, false, m.Width, m.SquareEnds);
            Assert.Equal(14000, MoldingScheduleRules.PieceLength(m, edge, true), 6);

            // Đường hở đầu vát: mép ngắn hơn mỗi đầu một bề rộng, dài vẫn theo tường.
            var wall = new List<Vector2> { new Vector2(0, 0), new Vector2(2000, 0) };
            List<Vector2> open = MoldingRules.EdgeFromWall(wall, false, false, m.Width, false);
            Assert.Equal(2000, MoldingScheduleRules.PieceLength(m, open, false), 6);
        }

        [Fact]
        public void Rows_Group_By_Code_Size_Supplier_Price()
        {
            CeilingMolding a = Molding(120000, "PU-60");
            CeilingMolding b = Molding(120000, "PU-60");
            CeilingMolding c = Molding(95000, "PU-60");
            CeilingMolding section = CeilingMolding.Create(Ct1, MoldingKinds.Section);
            List<MoldingScheduleRow> rows = MoldingScheduleRules.Rows(new[]
            {
                (a, 14000.0, "P1"), (b, 6000.0, "P2"), (c, 2500.0, "P1"), (section, 500.0, "P1"),
            });

            Assert.Equal(2, rows.Count);
            MoldingScheduleRow main = rows.Single(r => r.UnitPrice == 120000);
            Assert.Equal(20000, main.Length, 6);
            Assert.Equal(new[] { "P1", "P2" }, main.Rooms);
            Assert.Equal(2400000, main.Amount, 6);
            Assert.Equal("80×60", main.Size);
        }

        [Fact]
        public void Table_Has_Totals_And_Formatted_Money()
        {
            List<MoldingScheduleRow> rows = MoldingScheduleRules.Rows(new[] { (Molding(120000), 14000.0, "P1"), (Molding(), 1250.0, string.Empty) });
            TableSpec table = MoldingScheduleRules.Table(rows, new MoldingSchedule { Scale = 50 });

            Assert.Equal("THỐNG KÊ CHỈ TRẦN", table.Title);
            Assert.Equal(MoldingScheduleRules.Heads.Count, table.Heads.Count);
            Assert.Equal(2, table.Rows.Count);
            IReadOnlyList<string> priced = table.Rows.Single(r => r[7].Length > 0);
            Assert.Equal("14.00", priced[6]);
            Assert.Equal("120 000", priced[7]);
            Assert.Equal("1 680 000", priced[8]);
            Assert.Contains(table.Rows, r => r[7].Length == 0 && r[8].Length == 0 && r[6] == "1.25"); // chưa có đơn giá → ô trống
            Assert.Equal("15.25", table.Totals![6]);
            Assert.Equal("1 680 000", table.Totals[8]);

            TableSpec unpriced = MoldingScheduleRules.Table(MoldingScheduleRules.Rows(new[] { (Molding(), 1250.0, string.Empty) }), new MoldingSchedule());
            Assert.Equal(string.Empty, unpriced.Totals![8]);
            Assert.Equal("300 000", unpriced.Total(unpriced.ColumnKeys[8], new[] { ("300 000", (string?)string.Empty) })); // tự gõ tiền vào bảng
        }

        private static TableCellEdit Typed(MoldingScheduleRow row, string column, string text, bool key = true)
        {
            TableSpec table = MoldingScheduleRules.Table(new[] { row }, new MoldingSchedule());
            return new TableCellEdit(1, 0, column, table.Text(row.Key, column)!, text, table.ColumnKeys.ToDictionary(c => c, c => table.Text(row.Key, c)!), key ? row.Key : string.Empty);
        }

        [Fact]
        public void Price_And_Supplier_Can_Be_Typed_In_The_Table()
        {
            CeilingMolding mine = Molding(0, "PU-60");
            CeilingMolding priced = Molding(95000, "PU-60");
            MoldingScheduleRow row = MoldingScheduleRules.Rows(new[] { (mine, 14000.0, "P1") }).Single();
            foreach (bool key in new[] { true, false }) // gõ trên bảng, hay đọc từ file đối tác
            {
                TableCellEdit price = Typed(row, "DON_GIA_D_M", "120.000 đ", key);
                Assert.True(MoldingScheduleRules.CanTake(price));
                Assert.True(MoldingScheduleRules.IsOn(mine, price));
                Assert.False(MoldingScheduleRules.IsOn(priced, price)); // cùng mã mà khác giá: dòng khác
            }

            MoldingScheduleRules.Put(mine, Typed(row, "DON_GIA_D_M", "120.000 đ"));
            MoldingScheduleRules.Put(mine, Typed(row, "MA_NCC", " HG-80 "));
            Assert.Equal((120000, "HG-80"), (mine.UnitPrice, mine.SupplierCode));
            Assert.Equal(1680000, MoldingScheduleRules.Rows(new[] { (mine, 14000.0, "P1") }).Single().Amount);
            MoldingScheduleRules.Put(mine, Typed(row, "DON_GIA_D_M", string.Empty));
            Assert.Equal(0, mine.UnitPrice);
        }

        [Theory]
        [InlineData("DON_GIA_D_M", "báo giá sau")]
        [InlineData("DON_GIA_D_M", "-5")]
        [InlineData("DAI_M", "12")]
        [InlineData("THANH_TIEN_D", "500 000")]
        public void Other_Text_Stays_On_The_Table_Only(string column, string text) =>
            Assert.False(MoldingScheduleRules.CanTake(Typed(MoldingScheduleRules.Rows(new[] { (Molding(), 1000.0, "P1") }).Single(), column, text)));

        [Fact]
        public void Schedule_Round_Trips_Envelope()
        {
            DataEnvelope envelope = MoldingScheduleStorage.Serializer.Wrap(new MoldingSchedule { Scale = 25 });
            Assert.True(MoldingScheduleStorage.IsSchedule(envelope));
            Assert.Equal(25, MoldingScheduleStorage.Serializer.Unwrap(envelope).Scale);
        }

        [Fact]
        public void Snap_Ceiling_Elevation_Picks_Nearest_Room_Ceiling()
        {
            var room = new Room { Id = "r1", LevelElevation = 3600, FloorOffset = 0, CeilingHeight = 2800 };
            room.Boundary = new List<RoomVertex> { new RoomVertex(0, 0), new RoomVertex(4000, 0), new RoomVertex(4000, 3000), new RoomVertex(0, 3000) };
            room.CeilingZones = new List<CeilingZone> { new CeilingZone(new[] { new Vector2(1000, 1000), new Vector2(3000, 1000), new Vector2(3000, 2000), new Vector2(1000, 2000) }, 150) };

            Assert.Equal(6400, MoldingRules.SnapCeilingElevation(room, 6409)); // mặt trên tấm trần (dày 9) → về cao trần
            Assert.Equal(6550, MoldingRules.SnapCeilingElevation(room, 6540)); // vùng giật cấp +150
            Assert.Equal(6900, MoldingRules.SnapCeilingElevation(room, 6900.4)); // xa mọi cao trần → giữ số đo
        }
    }
}
