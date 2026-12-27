using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Sheets;
using Xunit;

namespace TPArch.Core.Tests.Sheets
{
    /// <summary>Bảng nhỏ của bảng thống kê: hình thu nhỏ + ẩn, hiện hàng / cột, lấy lại chữ của tool.</summary>
    public partial class TableKeepingTests
    {
        private static TableChange Hide(params string[] keys) => Fill(new TableChange(), keys, c => c.Hide);

        private static TableChange Show(params string[] keys) => Fill(new TableChange(), keys, c => c.Show);

        private static TableChange Fill(TableChange change, string[] keys, System.Func<TableChange, List<string>> list)
        {
            list(change).AddRange(keys);
            return change;
        }

        private static TableChange Reset(string row, string column) => new TableChange { Reset = { (row, column) } };

        private static TableSketch Sketch(Sheet sheet, TableSpec spec) => TableSketch.Of(sheet.Grid, sheet.Memory, spec);

        private static string[] Texts(TableSketch sketch, int row) => sketch.Cells[row].Select(c => c.Text).ToArray();

        [Fact]
        public void The_Sketch_Shows_The_Table_As_It_Is()
        {
            var sheet = new Sheet(Spec(A, B));
            TableSketch sketch = Sketch(sheet, Spec(A, B));
            Assert.Equal(new[] { TableKeys.Title, TableKeys.Heads, "type:a", "type:b", TableKeys.Totals }, sketch.Rows.Select(r => r.Key));
            Assert.Equal(new[] { "STT", "KIEU", "MO_TA", "SL" }, sketch.Columns.Select(c => c.Key));
            Assert.Equal(new[] { "THỐNG KÊ" }, Texts(sketch, 0));
            Assert.Equal(new[] { "1", "T100", "mô tả T100", "4" }, Texts(sketch, 2));
            Assert.Equal((0, 0, 0, 2), (sketch.Typed, sketch.HiddenRows, sketch.HiddenColumns, sketch.DataRows));
        }

        [Fact]
        public void The_Sketch_Tells_Typed_Cells_And_What_The_Tool_Would_Say()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.Cells[0][0] = "NHÀ A";
            sheet.Cells[2][3] = "12";
            sheet.InsertRow(3, texts: "ghi chú");
            sheet.InsertColumn(4);
            sheet.Cells[2][4] = "đặt trước";
            foreach (bool drawn in new[] { false, true }) // chưa đồng bộ hay đồng bộ rồi thì hình vẫn như nhau
            {
                TableSketch sketch = Sketch(sheet, Spec(A, B));
                Assert.Equal(new[] { ("NHÀ A", "THỐNG KÊ"), ("12", "4") }, sketch.Cells.SelectMany(r => r).Where(c => c.Typed).Select(c => (c.Text, c.Tool!)));
                Assert.Equal(new[] { false, false, false, true, false, false }, sketch.Rows.Select(r => r.Own));
                Assert.Equal(new[] { false, false, false, false, true }, sketch.Columns.Select(c => c.Own));
                Assert.Equal(new[] { "ghi chú", "", "", "", "" }, Texts(sketch, 3));
                Assert.Equal("đặt trước", sketch.Cells[2][4].Text);
                Assert.Equal(3, sketch.DataRows);
                if (!drawn)
                {
                    sheet.Refresh(Spec(A, B));
                }
            }
        }

        [Fact]
        public void Two_Rows_Of_The_User_Keep_Their_Own_Text_In_The_Sketch()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.InsertRow(3, texts: "một");
            sheet.InsertRow(5, texts: "hai");
            sheet.Refresh(Spec(A, B));
            TableSketch sketch = Sketch(sheet, Spec(A, B));
            Assert.Equal(new[] { "một", "hai" }, sketch.Rows.Select((r, i) => (r.Own, sketch.Cells[i][0].Text)).Where(x => x.Own).Select(x => x.Text));
        }

        [Fact]
        public void What_Is_Hidden_Stands_Where_It_Will_Come_Back()
        {
            var sheet = new Sheet(Spec(A, B, C));
            sheet.DeleteRow(3);
            sheet.DeleteColumn(1);
            sheet.DeleteColumn(0);
            foreach (bool drawn in new[] { false, true })
            {
                TableSketch sketch = Sketch(sheet, Spec(A, B, C));
                Assert.Equal(new[] { ("STT", true), ("KIEU", true), ("MO_TA", false), ("SL", false) }, sketch.Columns.Select(c => (c.Key, c.Hidden)));
                Assert.Equal(new[] { false, false, false, true, false, false }, sketch.Rows.Select(r => r.Hidden));
                Assert.Equal(new[] { "", "T200", "mô tả T200", "2" }, Texts(sketch, 3)); // số thứ tự của hàng ẩn: để trống
                Assert.Equal(new[] { "2", "T230", "mô tả T230", "7" }, Texts(sketch, 4));
                Assert.Equal((1, 2, 2), (sketch.HiddenRows, sketch.HiddenColumns, sketch.DataRows));
                if (!drawn)
                {
                    sheet.Refresh(Spec(A, B, C));
                }
            }

            sheet.Refresh(Spec(A, B, C), new TableChange { ShowAll = true });
            Assert.Equal(new[] { "STT", "KIỂU", "MÔ TẢ", "SL" }, sheet.Cells[1]);
            Assert.Equal(new[] { "", "KIỂU", "T100", "T200", "T230", "TỔNG" }, sheet.Column(1));
        }

        [Fact]
        public void Hiding_From_The_Panel_Is_Like_Deleting_By_Hand()
        {
            var byPanel = new Sheet(Spec(A, B, C));
            var byHand = new Sheet(Spec(A, B, C));
            byPanel.Cells[3][2] = byHand.Cells[3][2] = "gạch đặc";
            byPanel.Cells[4][3] = byHand.Cells[4][3] = "70";
            byPanel.Refresh(Spec(A, B, C), Hide("type:b", "SL"));
            byHand.Refresh(Spec(A, B, C));
            byHand.DeleteRow(3);
            byHand.DeleteColumn(3);
            byHand.Refresh(Spec(A, B, C));
            Assert.Equal(byHand.Cells, byPanel.Cells);
            Assert.Equal((new[] { "type:b" }, new[] { "SL" }), (byPanel.Memory.GoneRows.ToArray(), byPanel.Memory.GoneColumns.ToArray()), new Pairs());
            Assert.Equal(new[] { "70", "gạch đặc" }, byPanel.Memory.Kept.Select(t => t.Text).OrderBy(t => t));

            Assert.Equal("74", Sketch(byPanel, Spec(A, B, C)).Cells[5][3].Text); // cột đang ẩn: đúng số sẽ thấy khi hiện lại
            byPanel.Refresh(Spec(A, B, C), Show("type:b"));
            Assert.Equal(new[] { "2", "T200", "gạch đặc" }, byPanel.Cells[3]);
            byPanel.Refresh(Spec(A, B, C), Show("SL"));
            Assert.Equal(new[] { "", "SL", "4", "2", "70", "76" }, byPanel.Column(3));
        }

        [Fact]
        public void The_Panel_Never_Takes_The_Last_Column_Or_The_Users_Own()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.Refresh(Spec(A, B), Hide("STT", "KIEU", "MO_TA", "SL"));
            Assert.Equal("STT", Assert.Single(sheet.Memory.Columns));
            sheet.Refresh(Spec(A, B), new TableChange { ShowAll = true });
            sheet.InsertColumn(4);
            sheet.InsertRow(3, texts: "ghi chú");
            sheet.Refresh(Spec(A, B), Hide("+", "+1", "STT", "KIEU", "MO_TA", "SL"));
            Assert.Equal("+1", Assert.Single(sheet.Memory.Columns));
            Assert.Equal(6, sheet.Cells.Count);
        }

        [Fact]
        public void One_Cell_Goes_Back_To_The_Tool()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.Cells[0][0] = "NHÀ A";
            sheet.Cells[1][3] = "SỐ LƯỢNG";
            sheet.Cells[2][3] = "12";
            sheet.Cells[3][3] = string.Empty;
            sheet.Refresh(Spec(A, B));
            sheet.Refresh(Spec(A, B), Reset("type:b", "SL"));
            Assert.Equal(new[] { "", "SỐ LƯỢNG", "12", "2", "14" }, sheet.Column(3));
            sheet.Refresh(Spec(A, B), Reset(TableKeys.Title, TableKeys.Title));
            Assert.Equal("THỐNG KÊ", sheet.Cells[0][0]);
            sheet.Refresh(Spec(A, B), Reset(TableKeys.Heads, "SL"));
            Assert.Equal(new[] { "", "SL", "12", "2", "14" }, sheet.Column(3));
            sheet.Refresh(Spec(("type:a", "T100", 9), ("type:b", "T200", 8)));
            Assert.Equal(new[] { "", "SL", "12", "8", "20" }, sheet.Column(3)); // ô vừa trả lại nay theo mô hình, ô còn gõ thì giữ
        }

        [Fact]
        public void All_Typed_Text_Goes_Back_At_Once_But_Notes_Stay()
        {
            var sheet = new Sheet(Spec(A, B, C));
            sheet.InsertColumn(4);
            sheet.Cells[1][4] = "GHI CHÚ";
            sheet.Cells[3][4] = "đặt trước";
            sheet.Cells[0][0] = "NHÀ A";
            sheet.Cells[2][3] = "=1+2"; // công thức: ô khóa, tool vẫn trả lại được khi người dùng bấm
            sheet.Locked.Add((2, 3));
            sheet.Cells[3][2] = "gạch đặc";
            sheet.Refresh(Spec(A, B, C), Hide("type:b"));
            Assert.Equal(new[] { "đặt trước", "gạch đặc" }, sheet.Memory.Kept.Select(t => t.Text).OrderBy(t => t));

            sheet.Locked.Clear();
            sheet.Refresh(Spec(A, B, C), new TableChange { ResetAll = true, ShowAll = true });
            Assert.Equal("THỐNG KÊ", sheet.Cells[0][0]);
            Assert.Equal(new[] { "1", "T100", "mô tả T100", "4", "" }, sheet.Cells[2]);
            Assert.Equal(new[] { "2", "T200", "mô tả T200", "2", "đặt trước" }, sheet.Cells[3]);
            Assert.Equal(0, Sketch(sheet, Spec(A, B, C)).Typed);
        }

        [Fact]
        public void A_Formula_Is_Only_Replaced_When_Asked()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.Cells[2][3] = "7";
            sheet.Locked.Add((2, 3));
            sheet.Refresh(Spec(A, B));
            Assert.Equal("7", sheet.Cells[2][3]);
            TablePlan plan = TableKeeper.Plan(sheet.Grid, sheet.Memory, Spec(A, B), Reset("type:a", "SL"));
            Assert.Equal(new[] { (2, 3, "4"), (4, 3, "6") }, plan.Writes.Select(w => (w.Row, w.Column, w.Text)));
            Assert.Empty(plan.Memory.Typed);
            Assert.Equal("7", Assert.Single(sheet.Memory.Typed).Text); // chỉ tính thử: sổ cũ không bị đổi
        }

        [Fact]
        public void Clicks_That_Pile_Up_Become_One_Change()
        {
            var change = new TableChange();
            change.Add(Hide("SL"));
            change.Add(Hide("type:a", "MO_TA"));
            change.Add(Show("SL"));
            change.Add(Reset("type:b", "SL"));
            Assert.Equal((new[] { "type:a", "MO_TA" }, new[] { "SL" }), (change.Hide.ToArray(), change.Show.ToArray()), new Pairs());
            Assert.Single(change.Reset);
            change.Add(new TableChange { ShowAll = true });
            change.Add(Hide("STT"));
            Assert.Equal((new[] { "STT" }, new string[0]), (change.Hide.ToArray(), change.Show.ToArray()), new Pairs());
            Assert.True(change.ShowAll && !change.ResetAll);

            var sheet = new Sheet(Spec(A, B));
            sheet.Refresh(Spec(A, B), Hide("SL", "type:a"));
            sheet.Refresh(Spec(A, B), change); // hiện hết rồi ẩn đúng một cột
            Assert.Equal((new string[0], new[] { "STT" }), (sheet.Memory.GoneRows.ToArray(), sheet.Memory.GoneColumns.ToArray()), new Pairs());
        }

        [Fact]
        public void Small_Columns_Keep_Their_Text_And_Wide_Ones_Give_Way()
        {
            var sheet = new Sheet(Spec(A, B));
            TableSketch sketch = Sketch(sheet, Spec(A, B));
            List<double> own = sketch.Widths(100, 900, 7, 10, 24); // vừa khít chữ
            Assert.InRange(own.Sum(), 100, 899);
            Assert.True(own[2] > own[1] && own[1] > own[0]);
            List<double> wide = sketch.Widths(700, 900, 7, 10, 24); // bảng nhỏ: dãn đều cho đủ bề ngang tối thiểu
            Assert.Equal(700, wide.Sum(), 6);
            Assert.Equal(own[2] - own[0], wide[2] - wide[0], 6);
            List<double> tight = sketch.Widths(100, 150, 7, 10, 24); // hết chỗ: cột rộng nhất hẹp lại, cột hẹp vẫn đủ chữ
            Assert.Equal(150, tight.Sum(), 6);
            Assert.True(tight[2] < own[2]);
            Assert.Equal(own[0], tight[0], 6);
            Assert.All(sketch.Widths(10, 40, 7, 10, 24), w => Assert.Equal(24, w)); // hẹp quá: vẫn bấm được

            sheet.Refresh(Spec(A, B), Hide("MO_TA", "type:a")); // ẩn cột, ẩn hàng: hình không nhúc nhích
            Assert.Equal(own, Sketch(sheet, Spec(A, B)).Widths(100, 900, 7, 10, 24));
        }

        [Fact]
        public void The_Note_Names_What_Was_Typed_And_Where_To_Undo_It()
        {
            TableSpec spec = Spec(A, B);
            var sheet = new Sheet(spec);
            Assert.Null(TableObjects.KeptNote(TableKeeper.NewEdits(sheet.Grid, sheet.Memory), spec));
            sheet.Cells[2][3] = "12";
            sheet.Cells[3][2] = string.Empty;
            string note = TableObjects.KeptNote(TableKeeper.NewEdits(sheet.Grid, sheet.Memory), spec)!;
            Assert.StartsWith("giữ 2 ô bạn gõ (SL: 4 → 12, MÔ TẢ để trống)", note);
            sheet.Cells[2][2] = "a";
            sheet.Cells[3][3] = "b";
            Assert.Contains("…)", TableObjects.KeptNote(TableKeeper.NewEdits(sheet.Grid, sheet.Memory), spec));
        }
    }
}
