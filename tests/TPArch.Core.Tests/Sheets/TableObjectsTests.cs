using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Interop;
using TPArch.Core.Sheets;
using Xunit;

namespace TPArch.Core.Tests.Sheets
{
    /// <summary>Bảng của tool là AutoCAD Table (ADR-0011 I7d): khóa ô, phân loại sửa tay, tiêu đề riêng.</summary>
    public class TableObjectsTests
    {
        private static TableSpec Index() => SheetRules.IndexTable(new List<SheetFrame>
        {
            new SheetFrame { Name = "Mặt bằng tầng 1", Group = "Kiến trúc", SortIndex = 1, Number = "KT-01", Paper = "A1", Scale = 100 },
            new SheetFrame { Name = "Mặt cắt A-A", Group = "Kiến trúc", SortIndex = 2, Number = "KT-02", Paper = "A1", Scale = 50 },
        }, 100);

        [Theory]
        [InlineData("TÊN BẢN VẼ", "TEN_BAN_VE")]
        [InlineData("SỐ HIỆU", "SO_HIEU")]
        [InlineData("DT (m²)", "DT_M2")]
        [InlineData("B×H (mm)", "B_H_MM")]
        [InlineData("ĐƠN VỊ", "DON_VI")]
        [InlineData("  ", "COT_3")]
        public void Column_Key_Is_Ascii_Upper_With_Underscores(string head, string expected)
        {
            Assert.Equal(expected, TableObjects.ColumnKey(head, 2));
        }

        [Fact]
        public void Duplicate_Column_Names_Get_Suffix()
        {
            Assert.Equal(new[] { "SL", "SL_2", "TEN" }, TableObjects.ColumnKeys(new[] { "SL", "sl", "Tên" }));
        }

        [Fact]
        public void Values_Cover_Title_Heads_And_Every_Cell()
        {
            Dictionary<string, string> values = TableObjects.Values(Index());

            Assert.Equal("DANH MỤC BẢN VẼ", values[TableObjects.TitleKey]);
            Assert.Equal("TÊN BẢN VẼ", values["DAU_COT_3"]);
            Assert.Equal("KT-02", values["SO_HIEU_2"]);
            Assert.Equal("Mặt cắt A-A", values["TEN_BAN_VE_2"]);
            Assert.Equal(1 + 5 + (2 * 5), values.Count);
        }

        [Fact]
        public void Values_From_Grid_Match_Values_From_Spec()
        {
            TableSpec spec = Index();

            Dictionary<string, string> fromGrid = TableObjects.Values("Tiêu đề riêng", spec.Grid());
            Dictionary<string, string> fromSpec = TableObjects.Values(spec, "Tiêu đề riêng");

            Assert.Equal(fromSpec.OrderBy(p => p.Key), fromGrid.OrderBy(p => p.Key));
        }

        [Fact]
        public void Totals_Row_Is_Last_Row()
        {
            var spec = new TableSpec("T", new[] { "A", "B" }, new[] { 10.0, 10 }, new[] { new[] { "1", "2" } }, 100, totals: new[] { "TỔNG", "2" });

            Dictionary<string, string> values = TableObjects.Values(spec);

            Assert.Equal("TỔNG", values["A_2"]);
            Assert.Equal(4, spec.RowCount);
            Assert.Equal(2800, spec.Height, 6);
        }

        [Fact]
        public void Classify_Splits_Title_Heads_And_Cells_With_Row_Values()
        {
            Dictionary<string, string> before = TableObjects.Values(Index());
            var after = new Dictionary<string, string>(before)
            {
                [TableObjects.TitleKey] = "DANH MỤC HỒ SƠ",
                ["DAU_COT_4"] = "KHỔ GIẤY",
                ["TEN_BAN_VE_2"] = "Mặt cắt B-B",
            };
            List<FieldChange> fields = ChangeScanner.Diff(
                new BimFingerprint { Attributes = before }, new BimFingerprint { Attributes = after });

            TableEdits edits = TableObjects.Classify(fields, before);

            Assert.Equal("DANH MỤC HỒ SƠ", edits.Title);
            Assert.Equal(new[] { "KHỔ" }, edits.Heads);
            TableCellEdit cell = Assert.Single(edits.Cells);
            Assert.Equal(2, cell.Row);
            Assert.Equal(2, cell.Column);
            Assert.Equal(SheetRules.IndexNameColumn, cell.ColumnKey);
            Assert.Equal("Mặt cắt A-A", cell.Before);
            Assert.Equal("Mặt cắt B-B", cell.After);
            Assert.Equal("KT-02", cell.Value(SheetRules.IndexNumberColumn));
        }

        [Fact]
        public void Classify_Ignores_Pose_Fields()
        {
            var fields = new List<FieldChange> { new FieldChange { Field = ChangeFields.Position, Before = "0, 0", After = "10, 0" } };

            Assert.True(TableObjects.Classify(fields, TableObjects.Values(Index())).IsEmpty);
        }

        [Fact]
        public void Set_Title_Same_As_Auto_Clears_Custom_Title()
        {
            var custom = new TableOverride();

            Assert.True(TableObjects.SetTitle(custom, " Danh mục hồ sơ ", "DANH MỤC BẢN VẼ"));
            Assert.Equal("Danh mục hồ sơ", custom.Title);
            Assert.Equal("Danh mục hồ sơ", TableObjects.EffectiveTitle(Index(), custom));

            Assert.True(TableObjects.SetTitle(custom, "danh mục bản vẽ", "DANH MỤC BẢN VẼ"));
            Assert.Equal(string.Empty, custom.Title);
            Assert.Equal("DANH MỤC BẢN VẼ", TableObjects.EffectiveTitle(Index(), custom));
            Assert.False(TableObjects.SetTitle(custom, "", "DANH MỤC BẢN VẼ"));
        }

        [Fact]
        public void Override_Round_Trips()
        {
            var custom = new TableOverride { Title = "Bảng cửa tầng 1" };

            TableOverride back = TableObjects.Overrides.Unwrap(TableObjects.Overrides.Wrap(custom));

            Assert.Equal("Bảng cửa tầng 1", back.Title);
        }

        [Fact]
        public void Tables_Are_Derived_Kinds()
        {
            Assert.True(BimKinds.IsDerived(BimKinds.Schedule));
            Assert.True(BimKinds.IsDerived(BimKinds.SheetIndex));
            Assert.Equal("Danh mục bản vẽ", BimKinds.DisplayName(BimKinds.SheetIndex));
        }
    }
}
