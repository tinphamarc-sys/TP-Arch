using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Sheets;
using Xunit;

namespace TPArch.Core.Tests.Sheets
{
    /// <summary>Vẽ lại bảng: chỗ người dùng đã sửa thì giữ, còn lại theo mô hình (spec interop "Bảng: sửa tay").</summary>
    public partial class TableKeepingTests
    {
        /// <summary>Mô hình thu nhỏ: mỗi món một dòng (mã, mô tả, số lượng), có dòng tổng.</summary>
        private static TableSpec Spec(params (string Id, string Code, int Count)[] items)
        {
            var rows = items.Select((x, i) => (IReadOnlyList<string>)new[] { (i + 1).ToString(CultureInfo.InvariantCulture), x.Code, "mô tả " + x.Code, x.Count.ToString(CultureInfo.InvariantCulture) }).ToList();
            return new TableSpec("THỐNG KÊ", new[] { "STT", "KIỂU", "MÔ TẢ", "SL" }, new[] { 10.0, 16, 56, 10 }, rows, 100, new[] { 2 },
                new[] { string.Empty, "TỔNG", string.Empty, items.Sum(x => x.Count).ToString(CultureInfo.InvariantCulture) }, items.Select(x => x.Id).ToList(),
                gone => Spec(items.Where(x => !gone.Contains(x.Id)).ToArray()));
        }

        private static readonly (string, string, int) A = ("type:a", "T100", 4);
        private static readonly (string, string, int) B = ("type:b", "T200", 2);
        private static readonly (string, string, int) C = ("type:c", "T230", 7);

        /// <summary>Bảng AutoCAD thu nhỏ: làm đúng từng bước <see cref="TableKeeper"/> bảo; người dùng sửa bằng các hàm bên dưới.</summary>
        private sealed class Sheet
        {
            private readonly List<string?> _rowMarks;
            private readonly List<string?> _columnMarks;
            private List<string>? _title;

            public Sheet(TableSpec spec)
            {
                _rowMarks = spec.AllRowKeys.Select(k => (string?)k).ToList();
                _columnMarks = spec.ColumnKeys.Select(k => (string?)k).ToList();
                Cells = spec.AllRowKeys.Select(r => spec.ColumnKeys.Select(c => spec.Text(r, c)!).ToList()).ToList();
                Formats = spec.AllRowKeys.Select(k => k).ToList();
                Memory = TableKeeper.Fresh(spec);
                _title = Cells[0];
            }

            public List<List<string>> Cells { get; }

            /// <summary>Định dạng riêng của từng hàng (đi theo hàng khi dời, chép cho hàng mới).</summary>
            public List<string> Formats { get; }

            public TableMemory Memory { get; set; }

            public HashSet<(int R, int C)> Locked { get; } = new HashSet<(int R, int C)>();

            /// <summary>Ô người dùng gộp (tiêu đề không kể).</summary>
            public List<TableMerge> Merges { get; private set; } = new List<TableMerge>();

            public TablePlan Last { get; private set; } = new TablePlan();

            public TableGrid Grid => new TableGrid(_rowMarks.ToList(), _columnMarks.ToList(), Cells.Select((row, r) => (IReadOnlyList<TableCell>)row.Select((t, c) =>
                new TableCell(t, Locked.Contains((r, c)) || Merges.Any(m => m.Hides(r, c)))).ToList()).ToList(), Merges);

            public string[] Column(int c) => Cells.Select(r => r[c]).ToArray();

            public bool IsTitle(int r) => ReferenceEquals(Cells[r], _title);

            public int RowOf(string text) => Cells.FindIndex(r => r.Contains(text));

            /// <param name="change">Người dùng bấm ở bảng nhỏ.</param>
            public void Refresh(TableSpec spec, TableChange? change = null)
            {
                TablePlan plan = Last = TableKeeper.Plan(Grid, Memory, spec, change);
                Assert.False(plan.Rebuild);
                foreach (TableStep step in plan.Steps)
                {
                    switch (step.Kind)
                    {
                        case TableStepKind.DeleteRow:
                            DeleteRow(step.At);
                            break;
                        case TableStepKind.DeleteColumn:
                            DeleteColumn(step.At);
                            break;
                        case TableStepKind.InsertRow:
                            InsertRow(step.At, step.From);
                            _title = step.Key == TableKeys.Title ? Cells[step.At] : _title;
                            break;
                        case TableStepKind.InsertColumn:
                            InsertColumn(step.At);
                            break;
                        case TableStepKind.MoveRow:
                            (List<string> cells, string format, string? mark) = (Cells[step.From], Formats[step.From], _rowMarks[step.From]);
                            DeleteRow(step.From);
                            Cells.Insert(step.At, cells);
                            Formats.Insert(step.At, format);
                            _rowMarks.Insert(step.At, mark);
                            break;
                    }
                }

                Merges = new List<TableMerge>();
                foreach (TableMerge merge in plan.Merges)
                {
                    Merge(merge.Top, merge.Left, merge.Bottom, merge.Right);
                }

                foreach (TableWrite write in plan.Writes)
                {
                    int column = write.Column == TableWrite.TitleCell ? Grid.TitleAt(write.Row) : write.Column;
                    Assert.DoesNotContain((write.Row, column), Locked);
                    Assert.DoesNotContain(Merges, m => m.Hides(write.Row, column));
                    Assert.NotEqual(write.Text, Cells[write.Row][column]);
                    Cells[write.Row][column] = write.Text;
                }

                Assert.Equal(Cells.Count, plan.Rows.Count);
                Assert.All(Cells, r => Assert.Equal(plan.Columns.Count, r.Count));
                Mark(_rowMarks, plan.Rows);
                Mark(_columnMarks, plan.Columns);
                Memory = TableObjects.Overrides.Unwrap(TableObjects.Overrides.Wrap(new TableOverride { Memory = plan.Memory })).Memory;
            }

            private static void Mark(List<string?> marks, List<string> keys)
            {
                marks.Clear();
                marks.AddRange(keys);
            }

            /// <summary>Chương trình khác ghi lại file: dấu trên hàng, cột mất hết.</summary>
            public void LoseMarks()
            {
                for (int i = 0; i < _rowMarks.Count; i++)
                {
                    _rowMarks[i] = null;
                }

                for (int i = 0; i < _columnMarks.Count; i++)
                {
                    _columnMarks[i] = null;
                }
            }

            public void InsertRow(int at, int from = -1, params string[] texts)
            {
                Cells.Insert(at, Enumerable.Range(0, Cells[0].Count).Select(c => c < texts.Length ? texts[c] : string.Empty).ToList());
                Formats.Insert(at, from < 0 ? "chuẩn" : Formats[from]);
                _rowMarks.Insert(at, null);
                Merges = Merges.Select(m => new TableMerge(m.Top + (at <= m.Top ? 1 : 0), m.Left, m.Bottom + (at <= m.Bottom ? 1 : 0), m.Right)).ToList();
                Cells[at] = Cells[at].Select((text, c) => Merges.Any(m => m.Hides(at, c)) ? string.Empty : text).ToList(); // chèn vào giữa ô gộp: ô mới khuất luôn
            }

            /// <summary>AutoCAD bỏ chữ của các ô khuất.</summary>
            public void Merge(int top, int left, int bottom, int right)
            {
                Merges.Add(new TableMerge(top, left, bottom, right));
                for (int r = top; r <= bottom; r++)
                {
                    for (int c = left; c <= right; c++)
                    {
                        Cells[r][c] = r == top && c == left ? Cells[r][c] : string.Empty;
                    }
                }
            }

            public void CopyRow(int from, int to)
            {
                List<string> cells = Cells[from].ToList();
                string? mark = _rowMarks[from];
                InsertRow(to);
                Cells[to] = cells;
                _rowMarks[to] = mark;
            }

            public void DeleteRow(int at)
            {
                Assert.True(Cells.Count > 1); // bảng AutoCAD không cho xóa hàng cuối cùng
                Cells.RemoveAt(at);
                Formats.RemoveAt(at);
                _rowMarks.RemoveAt(at);
                Shrink(m => new TableMerge(m.Top - (at < m.Top ? 1 : 0), m.Left, m.Bottom - (at <= m.Bottom ? 1 : 0), m.Right));
            }

            private void Shrink(Func<TableMerge, TableMerge> after) =>
                Merges = Merges.Select(after).Where(m => m.Top <= m.Bottom && m.Left <= m.Right && (m.Top < m.Bottom || m.Left < m.Right)).ToList();

            /// <summary>Ô tiêu đề gộp cả bề ngang: chèn cột đầu thì chữ sang ô mới, xóa cột đầu thì AutoCAD bỏ luôn chữ (đo 26/12).</summary>
            public void InsertColumn(int at)
            {
                Cells.ForEach(r => r.Insert(at, string.Empty));
                _columnMarks.Insert(at, null);
                Merges = Merges.Select(m => new TableMerge(m.Top, m.Left + (at <= m.Left ? 1 : 0), m.Bottom, m.Right + (at <= m.Right ? 1 : 0))).ToList();
                if (at == 0 && _title != null)
                {
                    (_title[0], _title[1]) = (_title[1], string.Empty);
                }
            }

            public void DeleteColumn(int at)
            {
                Cells.ForEach(r => r.RemoveAt(at));
                _columnMarks.RemoveAt(at);
                Shrink(m => new TableMerge(m.Top, m.Left - (at < m.Left ? 1 : 0), m.Bottom, m.Right - (at <= m.Right ? 1 : 0)));
            }
        }

        [Fact]
        public void Nothing_Changed_Touches_Nothing()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.Refresh(Spec(A, B));
            Assert.Empty(sheet.Last.Steps);
            Assert.Empty(sheet.Last.Writes);
        }

        [Fact]
        public void Only_Changed_Numbers_Are_Written()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.Refresh(Spec(A, ("type:b", "T200", 5)));
            Assert.Empty(sheet.Last.Steps);
            Assert.Equal(new[] { (3, 3, "5"), (4, 3, "9") }, sheet.Last.Writes.Select(w => (w.Row, w.Column, w.Text)));
        }

        [Fact]
        public void Typed_Text_Stays_Until_It_Is_What_The_Model_Says()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.Cells[0][0] = "BẢNG TƯỜNG NHÀ A";
            sheet.Cells[1][1] = "MÃ TƯỜNG";
            sheet.Cells[2][3] = "12";
            sheet.Cells[3][2] = string.Empty;
            sheet.Refresh(Spec(A, B));
            Assert.Equal((4, 3, "14"), sheet.Last.Writes.Select(w => (w.Row, w.Column, w.Text)).Single());
            Assert.Equal(4, TableKeeper.CountTyped(sheet.Grid, sheet.Memory));

            sheet.Refresh(Spec(("type:a", "T100", 6), ("type:b", "T200B", 2)));
            Assert.Equal("BẢNG TƯỜNG NHÀ A", sheet.Cells[0][0]);
            Assert.Equal(new[] { "", "MÃ TƯỜNG", "T100", "T200B", "TỔNG" }, sheet.Column(1));
            Assert.Equal(new[] { "", "SL", "12", "2", "14" }, sheet.Column(3)); // dòng tổng cộng số đang thấy
            Assert.Equal(string.Empty, sheet.Cells[3][2]);

            sheet.Cells[2][3] = "6"; // gõ lại đúng số của mô hình: ô lại theo mô hình
            sheet.Refresh(Spec(("type:a", "T100", 6), ("type:b", "T200B", 2)));
            sheet.Refresh(Spec(("type:a", "T100", 9), ("type:b", "T200B", 2)));
            Assert.Equal("9", sheet.Cells[2][3]);
        }

        [Fact]
        public void A_New_Item_Gets_Its_Own_Row_In_The_Look_Of_Its_Neighbour()
        {
            var sheet = new Sheet(Spec(A, C));
            sheet.Formats[2] = "cao 700, chữ đỏ";
            sheet.Refresh(Spec(A, B, C));
            TableStep step = Assert.Single(sheet.Last.Steps);
            Assert.Equal((TableStepKind.InsertRow, 3, 2, "type:b"), (step.Kind, step.At, step.From, step.Key));
            Assert.Equal(new[] { "", "KIỂU", "T100", "T200", "T230", "TỔNG" }, sheet.Column(1));
            Assert.Equal(new[] { "THỐNG KÊ", "STT", "1", "2", "3", "" }, sheet.Column(0));
            Assert.Equal("cao 700, chữ đỏ", sheet.Formats[3]);
            Assert.Equal("13", sheet.Cells[5][3]);
        }

        [Fact]
        public void The_Last_Item_Goes_And_Another_Comes()
        {
            var sheet = new Sheet(Spec(A));
            sheet.Refresh(Spec());
            Assert.Equal(new[] { "", "KIỂU", "TỔNG" }, sheet.Column(1));
            sheet.Refresh(Spec(B));
            Assert.Equal(new[] { "", "KIỂU", "T200", "TỔNG" }, sheet.Column(1));
            Assert.Equal(TableKeys.Totals, sheet.Formats[2]); // không còn dòng nào để lấy dáng thì lấy của dòng tổng
            sheet.Formats[2] = "cao 700";
            sheet.Refresh(Spec(C));
            Assert.Equal(new[] { "", "KIỂU", "T230", "TỔNG" }, sheet.Column(1));
            Assert.Equal("cao 700", sheet.Formats[2]); // món duy nhất đổi hẳn sang món khác: dáng của dòng cũ
        }

        [Fact]
        public void A_Table_Never_Ends_Up_Without_Any_Row()
        {
            var sheet = new Sheet(Spec(A));
            sheet.DeleteRow(3);
            sheet.DeleteRow(1);
            sheet.DeleteRow(0);
            sheet.Refresh(Spec(B));
            Assert.Equal("T200", Assert.Single(sheet.Column(1)));
            sheet.Refresh(Spec());
            Assert.Equal("THỐNG KÊ", Assert.Single(sheet.Column(0)));
            Assert.Equal(new[] { TableKeys.Heads, TableKeys.Totals }, sheet.Memory.GoneRows.OrderBy(k => k));
        }

        [Fact]
        public void A_Row_The_User_Deleted_Stays_Away_And_Is_Not_Counted()
        {
            var sheet = new Sheet(Spec(A, B, C));
            sheet.DeleteRow(3);
            sheet.Refresh(Spec(A, B, C));
            Assert.Equal(new[] { "", "KIỂU", "T100", "T230", "TỔNG" }, sheet.Column(1));
            Assert.Equal(new[] { "THỐNG KÊ", "STT", "1", "2", "" }, sheet.Column(0));
            Assert.Equal("11", sheet.Cells[4][3]);
            Assert.Equal(new[] { "type:b" }, sheet.Memory.GoneRows);

            sheet.Refresh(Spec(A, ("type:b", "T200", 50), C));
            Assert.Empty(sheet.Last.Writes);

            sheet.Refresh(Spec(A, C)); // món đã hết hẳn…
            sheet.Refresh(Spec(A, B, C)); // …rồi vẽ lại: là món mới
            Assert.Equal(6, sheet.Cells.Count);
        }

        [Fact]
        public void Columns_The_User_Deleted_Or_Added_Stay_That_Way()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.DeleteColumn(2);
            sheet.InsertColumn(3);
            sheet.Cells[1][3] = "GHI CHÚ";
            sheet.Cells[2][3] = "xây sau";
            sheet.Refresh(Spec(A, B));
            Assert.Empty(sheet.Last.Steps);
            Assert.Empty(sheet.Last.Writes);

            sheet.Refresh(Spec(A, ("type:n", "T110", 1), B));
            Assert.Equal(new[] { "", "GHI CHÚ", "xây sau", "", "", "" }, sheet.Column(3));
            Assert.Equal(new[] { "", "SL", "4", "1", "2", "7" }, sheet.Column(2));
        }

        [Fact]
        public void The_Title_Belongs_To_The_Row_Not_To_The_First_Column()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.DeleteColumn(0);
            Assert.Equal(string.Empty, sheet.Cells[0][0]);
            sheet.Refresh(Spec(A, B));
            Assert.Equal("THỐNG KÊ", sheet.Cells[0][0]);
            Assert.Equal(0, TableKeeper.CountTyped(sheet.Grid, sheet.Memory));

            sheet.Cells[0][0] = "BẢNG CỦA TÔI";
            sheet.Refresh(Spec(A, B));
            sheet.InsertColumn(0);
            sheet.Refresh(Spec(A, B, C));
            Assert.Equal(new[] { "BẢNG CỦA TÔI", "", "", "" }, sheet.Cells[0]);
            sheet.DeleteColumn(0);
            sheet.Refresh(Spec(A, B));
            Assert.Equal(new[] { "BẢNG CỦA TÔI", "", "" }, sheet.Cells[0]);
            Assert.Equal(1, TableKeeper.CountTyped(sheet.Grid, sheet.Memory));

            sheet.DeleteRow(0);
            sheet.Refresh(Spec(A, B, C));
            sheet.Memory.Show();
            sheet.Refresh(Spec(A, B, C));
            Assert.Equal("BẢNG CỦA TÔI", sheet.Cells[0][0]);

            sheet.Memory.Accept(TableKeys.Title, TableKeys.Title, sheet.Cells[0][0]);
            sheet.Refresh(Spec(A, B, C));
            Assert.Equal("THỐNG KÊ", sheet.Cells[0][0]);

            sheet.Cells[0][0] = string.Empty; // xóa chữ tiêu đề là ý của người dùng
            sheet.Refresh(Spec(A));
            Assert.Equal(string.Empty, sheet.Cells[0][0]);
        }

        [Fact]
        public void The_Users_Own_Rows_Stay_Where_They_Are()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.InsertRow(3, -1, "", "TƯỜNG DÀY");
            sheet.InsertRow(6, -1, "Ghi chú: chưa kể tường rào");
            sheet.Refresh(Spec(A, B));
            Assert.Empty(sheet.Last.Steps);
            Assert.Empty(sheet.Last.Writes);

            sheet.Refresh(Spec(B, C));
            Assert.Equal(new[] { "", "KIỂU", "TƯỜNG DÀY", "T200", "T230", "TỔNG", "" }, sheet.Column(1));
            Assert.Equal(new[] { "THỐNG KÊ", "STT", "", "1", "2", "", "Ghi chú: chưa kể tường rào" }, sheet.Column(0));
        }

        [Fact]
        public void Words_On_A_Row_Come_Back_With_The_Item()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.InsertColumn(4);
            sheet.Cells[1][4] = "GHI CHÚ";
            sheet.Cells[3][4] = "đặt hàng trước";
            sheet.Cells[3][2] = "gạch đặc";
            sheet.Refresh(Spec(A, B));
            sheet.Refresh(Spec(A)); // đóng khối tầng, xóa rồi vẽ lại tường…
            Assert.Equal(4, sheet.Cells.Count);
            sheet.Refresh(Spec(A, B));
            Assert.Equal(new[] { "2", "T200", "gạch đặc", "2", "đặt hàng trước" }, sheet.Cells[3]);
            Assert.Empty(sheet.Memory.Kept);
            sheet.Refresh(Spec(A, ("type:b", "T200", 3)));
            Assert.Equal(new[] { "2", "T200", "gạch đặc", "3", "đặt hàng trước" }, sheet.Cells[3]);
        }

        [Fact]
        public void Each_Column_The_User_Added_Keeps_Its_Own_Words()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.InsertColumn(4);
            sheet.Cells[3][4] = "đặt hàng trước";
            sheet.Refresh(Spec(A, B));
            sheet.InsertColumn(0);
            sheet.Cells[3][0] = "tầng 2";
            sheet.Refresh(Spec(A, B));
            Assert.Equal(new[] { "+2", "STT", "KIEU", "MO_TA", "SL", "+1" }, sheet.Memory.Columns);
            sheet.Refresh(Spec(A));
            sheet.Refresh(Spec(A, B));
            Assert.Equal(new[] { "tầng 2", "2", "T200", "mô tả T200", "2", "đặt hàng trước" }, sheet.Cells[3]);

            sheet.Refresh(Spec(A));
            sheet.DeleteColumn(5); // cột bỏ hẳn thì chữ trên đó cũng thôi
            sheet.InsertColumn(5);
            sheet.Refresh(Spec(A, B));
            Assert.Equal(new[] { "tầng 2", "2", "T200", "mô tả T200", "2", "" }, sheet.Cells[3]);
            Assert.Equal("+3", sheet.Memory.Columns[5]);
        }

        [Fact]
        public void Rows_And_Columns_Shown_Again_Come_Back_With_The_Words_Typed_On_Them()
        {
            var sheet = new Sheet(Spec(A, B, C));
            sheet.InsertColumn(4);
            sheet.Cells[3][4] = "đặt hàng trước";
            sheet.Cells[3][2] = "gạch đặc";
            sheet.Cells[1][3] = "SỐ LƯỢNG";
            sheet.Cells[4][3] = "70";
            sheet.Refresh(Spec(A, B, C));
            sheet.DeleteRow(3);
            sheet.DeleteColumn(3);
            sheet.Refresh(Spec(A, B, C));
            Assert.Equal((new[] { "type:b" }, new[] { "SL" }), (sheet.Memory.GoneRows.ToArray(), sheet.Memory.GoneColumns.ToArray()), new Pairs());

            sheet.Memory.Show("type:b");
            sheet.Refresh(Spec(A, B, C));
            Assert.Equal(new[] { "2", "T200", "gạch đặc", "đặt hàng trước" }, sheet.Cells[3]);
            sheet.Memory.Show();
            sheet.Refresh(Spec(A, B, C));
            Assert.Equal(new[] { "", "SỐ LƯỢNG", "4", "2", "70", "76" }, sheet.Column(3));
            Assert.Empty(sheet.Memory.Kept);
            Assert.Equal(3, TableKeeper.CountTyped(sheet.Grid, sheet.Memory));
        }

        private sealed class Pairs : IEqualityComparer<(string[] A, string[] B)>
        {
            public bool Equals((string[] A, string[] B) x, (string[] A, string[] B) y) => x.A.SequenceEqual(y.A) && x.B.SequenceEqual(y.B);

            public int GetHashCode((string[] A, string[] B) pair) => 0;
        }

        [Fact]
        public void Taking_The_Tools_Text_Back_Frees_The_Cell()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.Cells[2][3] = "12";
            sheet.Cells[3][3] = "13";
            sheet.Refresh(Spec(A, B));
            sheet.Memory.Accept("type:a", "SL", sheet.Cells[2][3]);
            sheet.Refresh(Spec(A, B));
            Assert.Equal(new[] { "", "SL", "4", "13", "17" }, sheet.Column(3));
            Assert.Equal(1, TableKeeper.CountTyped(sheet.Grid, sheet.Memory));
        }

        [Fact]
        public void The_Same_Item_In_Another_Size_Keeps_Its_Row()
        {
            var sheet = new Sheet(Spec(("d1¦900|0", "D1", 3), ("d2¦800|0", "D2", 1)));
            sheet.Cells[2][2] = "cửa phòng ngủ";
            sheet.Formats[2] = "tô vàng";
            sheet.Refresh(Spec(("d1¦1000|0", "D1", 3), ("d2¦800|0", "D2", 1)));
            Assert.Empty(sheet.Last.Steps);
            Assert.Equal("cửa phòng ngủ", sheet.Cells[2][2]);

            sheet.Refresh(Spec(("d1¦900|0", "D1", 1), ("d1¦1000|0", "D1", 2), ("d2¦800|0", "D2", 1)));
            Assert.Equal(new[] { "mô tả D1", "cửa phòng ngủ" }, new[] { sheet.Cells[2][2], sheet.Cells[3][2] });
            Assert.Equal("tô vàng", sheet.Formats[3]);
        }

        [Fact]
        public void Rows_In_A_New_Order_Move_With_Everything_On_Them()
        {
            var sheet = new Sheet(Spec(A, B, C));
            sheet.InsertRow(3, -1, "", "của tôi");
            sheet.Formats[5] = "nền xanh";
            sheet.Cells[5][2] = "gạch nhẹ";
            sheet.Refresh(Spec(C, A, B));
            Assert.Equal(TableStepKind.MoveRow, Assert.Single(sheet.Last.Steps).Kind);
            Assert.Equal(new[] { "", "KIỂU", "T230", "T100", "của tôi", "T200", "TỔNG" }, sheet.Column(1));
            Assert.Equal(new[] { "THỐNG KÊ", "STT", "1", "2", "", "3", "" }, sheet.Column(0));
            Assert.Equal(("nền xanh", "gạch nhẹ"), (sheet.Formats[2], sheet.Cells[2][2]));
        }

        [Fact]
        public void Title_Heads_And_Totals_Can_Be_Deleted()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.DeleteRow(4);
            sheet.DeleteRow(1);
            sheet.DeleteRow(0);
            sheet.Refresh(Spec(A, B, C));
            Assert.Equal(new[] { "T100", "T200", "T230" }, sheet.Column(1));
            Assert.Equal(new[] { TableKeys.Title, TableKeys.Heads, TableKeys.Totals }.OrderBy(k => k), sheet.Memory.GoneRows.OrderBy(k => k));
        }

        [Fact]
        public void A_Copied_Row_Belongs_To_The_User()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.CopyRow(2, 2);
            sheet.Cells[2][1] = "T100 (tầng 2)";
            sheet.Refresh(Spec(("type:a", "T100", 5), B));
            Assert.Equal(new[] { "", "KIỂU", "T100 (tầng 2)", "T100", "T200", "TỔNG" }, sheet.Column(1));
            Assert.Equal(new[] { "", "SL", "4", "5", "2", "11" }, sheet.Column(3));
        }

        [Fact]
        public void The_Total_Adds_Up_What_Is_On_The_Table()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.InsertRow(4, -1, "", "tường rào", "", "10"); // dòng người dùng thêm có số
            sheet.InsertRow(5, -1, "", "Cộng tường gạch", "", "16"); // đã là một phép cộng: không cộng hai lần
            sheet.InsertRow(7, -1, "", "ngoài hợp đồng", "", "100"); // dưới dòng tổng
            sheet.Refresh(Spec(A, B));
            Assert.Equal(new[] { "", "SL", "4", "2", "10", "16", "16", "100" }, sheet.Column(3));
            Assert.Equal(0, TableKeeper.CountTyped(sheet.Grid, sheet.Memory)); // dòng tổng vẫn là của tool

            sheet.Cells[3][3] = "5";
            sheet.Cells[4][3] = "11";
            sheet.Refresh(Spec(("type:a", "T100", 8), B));
            Assert.Equal("24", sheet.Cells[6][3]);

            sheet.Locked.Add((4, 3)); // công thức trên dòng của người dùng: có thể đang lấy từ dòng tổng
            sheet.Refresh(Spec(("type:a", "T100", 8), B));
            Assert.Equal("13", sheet.Cells[6][3]);
            sheet.Locked.Clear();

            sheet.Cells[6][3] = "30"; // gõ đè dòng tổng: giữ
            sheet.Refresh(Spec(A, B));
            Assert.Equal("30", sheet.Cells[6][3]);
            Assert.Equal(("30", "20"), Sketch(sheet, Spec(A, B)).Cells[6].Where(c => c.Typed).Select(c => (c.Text, c.Tool!)).Single());
            sheet.DeleteRow(4);
            sheet.Cells[5][3] = "9"; // gõ đúng số đang cộng: dòng tổng lại theo bảng
            sheet.Refresh(Spec(A, B));
            sheet.Refresh(Spec(A, B, C));
            Assert.Equal(new[] { "", "SL", "4", "5", "7", "16", "16", "100" }, sheet.Column(3));
        }

        /// <summary>Gõ số, xóa trắng, gõ chữ, chèn dòng đủ kiểu: dòng tổng luôn bằng tổng các số đang thấy phía trên nó.</summary>
        [Fact]
        public void The_Total_Is_Always_The_Sum_Of_What_Is_Shown()
        {
            for (int seed = 0; seed < 300; seed++)
            {
                var random = new Random(seed);
                (string, string, int)[] Some() => Enumerable.Range(0, 5).Where(_ => random.Next(3) > 0).Select(i => ("m" + i, "K" + i, random.Next(9))).ToArray();
                var sheet = new Sheet(Spec(Some()));
                for (int turn = 0; turn < 10; turn++)
                {
                    int r = random.Next(2, sheet.Cells.Count + 1);
                    switch (random.Next(5))
                    {
                        case 0:
                            sheet.InsertRow(r, -1, "", "của tôi", "", random.Next(3) == 0 ? "" : random.Next(50).ToString(CultureInfo.InvariantCulture));
                            break;
                        case 1 when sheet.Cells.Count > 3 && r < sheet.Cells.Count:
                            sheet.DeleteRow(r);
                            break;
                        default:
                            r = Math.Min(r, sheet.Cells.Count - 1);
                            sheet.Cells[r][3] = random.Next(6) == 0 ? "chưa rõ" : random.Next(4) == 0 ? "" : random.Next(50).ToString(CultureInfo.InvariantCulture);
                            break;
                    }

                    TableSpec spec = Spec(Some());
                    sheet.Refresh(spec);
                    int total = sheet.Memory.Rows.IndexOf(TableKeys.Totals);
                    if (total >= 0 && !sheet.Memory.Typed.Any(t => t.Row == TableKeys.Totals))
                    {
                        int sum = Enumerable.Range(2, total - 2).Sum(i => int.Parse(
                            sheet.Cells[i][3] == "chưa rõ" ? spec.Text(sheet.Memory.Rows[i], "SL") ?? "0" : sheet.Cells[i][3].Length == 0 ? "0" : sheet.Cells[i][3], CultureInfo.InvariantCulture));
                        Assert.True(sheet.Cells[total][3] == sum.ToString(CultureInfo.InvariantCulture), $"lượt {seed}.{turn}: tổng ghi {sheet.Cells[total][3]}, cộng lại là {sum}");
                    }

                    sheet.Refresh(spec);
                    Assert.True(sheet.Last.Steps.Count == 0 && sheet.Last.Writes.Count == 0, $"lượt {seed}.{turn}: vẽ lại lần nữa còn đổi");
                }
            }
        }

        [Fact]
        public void Numbers_Above_The_Heads_Are_Not_Counted()
        {
            var sheet = new Sheet(Spec(A));
            sheet.InsertRow(1, -1, "", "", "", "2026");
            sheet.Refresh(Spec(A));
            Assert.Equal(new[] { "", "2026", "SL", "4", "4" }, sheet.Column(3));
        }

        [Fact]
        public void Formulas_And_Hidden_Cells_Are_Left_Alone()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.Cells[4][3] = "6.5";
            sheet.Locked.Add((4, 3));
            sheet.Cells[2][2] = string.Empty; // khuất dưới ô gộp
            sheet.Locked.Add((2, 2));
            sheet.Refresh(Spec(("type:a", "T100", 9), B));
            Assert.Equal("6.5", sheet.Cells[4][3]);
            Assert.Equal((2, 3), (Assert.Single(sheet.Last.Writes).Row, sheet.Last.Writes[0].Column));
            Assert.Equal(1, TableKeeper.CountTyped(sheet.Grid, sheet.Memory));

            Assert.False(TableKeeper.HasUncovered(sheet.Grid, sheet.Memory));
            sheet.Locked.Remove((2, 2)); // tách ô gộp: AutoCAD để ô ấy trống, tool ghi lại chữ
            Assert.True(TableKeeper.HasUncovered(sheet.Grid, sheet.Memory));
            Assert.Equal(1, TableKeeper.CountTyped(sheet.Grid, sheet.Memory));
            sheet.Refresh(Spec(("type:a", "T100B", 9), B));
            Assert.Equal("mô tả T100B", sheet.Cells[2][2]);
            Assert.False(TableKeeper.HasUncovered(sheet.Grid, sheet.Memory));
        }

        [Fact]
        public void Cells_Under_A_Merged_One_Are_Not_Counted_As_Emptied_By_The_User()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.Cells[2][2] = sheet.Cells[2][3] = string.Empty; // gộp KIỂU, MÔ TẢ, SL của một dòng: AutoCAD bỏ chữ hai ô sau
            sheet.Locked.Add((2, 2));
            sheet.Locked.Add((2, 3));
            Assert.Empty(TableKeeper.NewEdits(sheet.Grid, sheet.Memory));
            sheet.Refresh(Spec(A, B));
            Assert.Equal(new[] { "", "SL", "", "2", "2" }, sheet.Column(3)); // số khuất dưới ô gộp không ai thấy: không cộng
            Assert.Equal(0, TableKeeper.CountTyped(sheet.Grid, sheet.Memory));
            sheet.LoseMarks(); // dò lại theo chữ vẫn nhận ra
            sheet.Refresh(Spec(A, B));
            Assert.Empty(sheet.Last.Steps);

            sheet.Locked.Clear();
            sheet.Refresh(Spec(A, B));
            Assert.Equal(new[] { "1", "T100", "mô tả T100", "4" }, sheet.Cells[2]);
            Assert.Equal("6", sheet.Cells[4][3]);
        }

        [Fact]
        public void Merged_Cells_Stay_Merged_When_Their_Rows_Change_Places()
        {
            var sheet = new Sheet(Spec(A, B, C));
            sheet.Merge(2, 1, 2, 2); // T100: KIỂU + MÔ TẢ
            sheet.Merge(3, 3, 4, 3); // SL của T200 và T230
            sheet.Refresh(Spec(A, B, C));
            Assert.Empty(sheet.Last.Steps);
            Assert.Equal(new[] { "", "SL", "4", "2", "", "6" }, sheet.Column(3));

            sheet.Refresh(Spec(C, B, A)); // hai dòng đổi chỗ mà vẫn liền nhau
            Assert.Equal(new[] { new TableMerge(2, 3, 3, 3), new TableMerge(4, 1, 4, 2) }, sheet.Merges.OrderBy(m => m.Top));
            Assert.Equal(new[] { "", "SL", "7", "", "4", "11" }, sheet.Column(3));
            Assert.Equal(new[] { "", "MÔ TẢ", "mô tả T230", "mô tả T200", "", "" }, sheet.Column(2));

            sheet.Refresh(Spec(C, A, B)); // hết liền nhau: tách ra, ô nào cũng có chữ
            Assert.Equal(new TableMerge(3, 1, 3, 2), Assert.Single(sheet.Merges));
            Assert.Equal(new[] { "", "SL", "7", "4", "2", "13" }, sheet.Column(3));

            sheet.Refresh(Spec(A, B, C));
            Assert.Equal(new[] { "", "SL", "4", "2", "7", "13" }, sheet.Column(3));
        }

        [Fact]
        public void A_Row_Between_Merged_Ones_Is_Never_Covered_Unless_It_Says_The_Same()
        {
            var sheet = new Sheet(Spec(A, C));
            sheet.Merge(2, 3, 3, 3);
            sheet.Refresh(Spec(A, B, C)); // T200 số khác chen vào giữa
            Assert.Empty(sheet.Merges);
            Assert.Equal(new[] { "", "SL", "4", "2", "7", "13" }, sheet.Column(3));

            sheet.Merge(2, 3, 3, 3);
            sheet.Refresh(Spec(A, ("type:n", "T110", 4), B, C)); // cùng số: vẫn là một ô
            Assert.Equal(new TableMerge(2, 3, 4, 3), Assert.Single(sheet.Merges));
            Assert.Equal(new[] { "", "SL", "4", "", "", "7", "11" }, sheet.Column(3));

            sheet.Refresh(Spec(B, C)); // dòng đầu của ô gộp hết: dòng còn lại có chữ của nó
            Assert.Empty(sheet.Merges);
            Assert.Equal(new[] { "", "SL", "2", "7", "9" }, sheet.Column(3));
        }

        [Fact]
        public void Words_Typed_In_A_Merged_Cell_Stay_On_It()
        {
            var sheet = new Sheet(Spec(A, B, C));
            sheet.Merge(3, 2, 4, 2);
            sheet.Cells[3][2] = "gạch nhẹ";
            sheet.Refresh(Spec(A, B, C));
            sheet.Refresh(Spec(A, C, B));
            Assert.Equal(new[] { "", "MÔ TẢ", "mô tả T100", "gạch nhẹ", "", "" }, sheet.Column(2));
            Assert.Equal(1, TableKeeper.CountTyped(sheet.Grid, sheet.Memory));
            sheet.Refresh(Spec(A, C));
            Assert.Equal(new[] { "", "MÔ TẢ", "mô tả T100", "gạch nhẹ", "" }, sheet.Column(2));

            var own = new Sheet(Spec(A, B)); // ô gộp bắt đầu ở dòng của người dùng
            own.InsertRow(3, -1, "", "của tôi", "ghi chú");
            own.Merge(3, 2, 4, 2);
            own.Refresh(Spec(A, B));
            own.Refresh(Spec(B, A));
            Assert.Equal(new[] { "", "KIỂU", "T200", "T100", "của tôi", "TỔNG" }, own.Column(1));
            Assert.Contains("ghi chú", own.Column(2));
            Assert.DoesNotContain(own.Memory.Typed, t => TableKeys.IsOwn(t.Row));
        }

        [Fact]
        public void Hiding_And_Showing_Columns_Shrinks_And_Grows_Merged_Cells()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.Merge(2, 1, 2, 3);
            sheet.Merge(4, 0, 4, 2); // dòng tổng: STT + KIỂU + MÔ TẢ
            sheet.Refresh(Spec(A, B));
            Assert.Equal(new[] { "TỔNG", "", "", "2" }, sheet.Cells[4]); // ô đầu của tool trống: hiện chữ đầu tiên trong vùng
            sheet.Refresh(Spec(A, B));
            Assert.Empty(sheet.Last.Writes);

            sheet.Refresh(Spec(A, B), new TableChange { Hide = { "KIEU" } });
            Assert.Equal(new[] { new TableMerge(2, 1, 2, 2), new TableMerge(4, 0, 4, 1) }, sheet.Merges.OrderBy(m => m.Top));
            Assert.Equal(new[] { "1", "mô tả T100", "" }, sheet.Cells[2]);
            Assert.Equal(new[] { "", "", "2" }, sheet.Cells[4]);

            sheet.Refresh(Spec(A, B), new TableChange { ShowAll = true });
            Assert.Equal(new[] { new TableMerge(2, 2, 2, 3), new TableMerge(4, 0, 4, 2) }, sheet.Merges.OrderBy(m => m.Top));
            Assert.Equal(new[] { "1", "T100", "mô tả T100", "" }, sheet.Cells[2]);
            Assert.Equal(new[] { "TỔNG", "", "", "2" }, sheet.Cells[4]);

            sheet.Merges.RemoveAll(m => m.Top == 4); // tách ra: mỗi ô lại chữ của nó
            sheet.Refresh(Spec(A, B));
            Assert.Equal(new[] { "", "TỔNG", "", "2" }, sheet.Cells[4]);
        }

        [Fact]
        public void Lines_Beside_New_Rows_And_On_New_Edges_Are_Looked_At_Once()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.InsertRow(3);
            sheet.InsertRow(4);
            sheet.InsertColumn(4);
            sheet.Refresh(Spec(A, B));
            Assert.Equal((new[] { 3, 4, 5 }, new[] { 4, 5 }), (sheet.Last.RowLines.ToArray(), sheet.Last.ColumnLines.ToArray()), new Lines());
            sheet.Refresh(Spec(A, B, C));
            Assert.Empty(sheet.Last.RowLines.Concat(sheet.Last.ColumnLines));

            sheet.DeleteColumn(4);
            sheet.DeleteColumn(0);
            sheet.DeleteRow(0);
            sheet.Refresh(Spec(A, B, C));
            Assert.Equal((new[] { 0 }, new[] { 0, 3 }), (sheet.Last.RowLines.ToArray(), sheet.Last.ColumnLines.ToArray()), new Lines());
            sheet.Refresh(Spec(A, B, C), Hide("KIEU"));
            sheet.Refresh(Spec(A, B, C));
            Assert.Empty(sheet.Last.RowLines.Concat(sheet.Last.ColumnLines));

            sheet.InsertRow(3);
            sheet.LoseMarks(); // không biết hàng nào vừa chèn: không đụng nét nào
            sheet.Refresh(Spec(A, B, C));
            Assert.Empty(sheet.Last.RowLines.Concat(sheet.Last.ColumnLines));
        }

        private sealed class Lines : IEqualityComparer<(int[] A, int[] B)>
        {
            public bool Equals((int[] A, int[] B) x, (int[] A, int[] B) y) => x.A.SequenceEqual(y.A) && x.B.SequenceEqual(y.B);

            public int GetHashCode((int[] A, int[] B) pair) => 0;
        }

        [Fact]
        public void A_Table_That_Lost_Its_Marks_Is_Recognised_By_Its_Text()
        {
            var sheet = new Sheet(Spec(A, B, C));
            sheet.Cells[3][2] = "gạch đặc";
            sheet.LoseMarks();
            sheet.Refresh(Spec(A, ("type:b", "T200", 3), C));
            Assert.Equal(new[] { "2", "T200", "gạch đặc", "3" }, sheet.Cells[3]);

            sheet.DeleteRow(2);
            sheet.InsertRow(4, -1, "", "hàng của tôi");
            sheet.LoseMarks();
            sheet.Refresh(Spec(A, ("type:b", "T200", 4), C));
            Assert.Equal(new[] { "", "KIỂU", "T200", "T230", "hàng của tôi", "TỔNG" }, sheet.Column(1));
            Assert.Equal(new[] { "", "SL", "4", "7", "", "11" }, sheet.Column(3));

            sheet.DeleteColumn(0);
            sheet.LoseMarks();
            sheet.Refresh(Spec(A, ("type:b", "T200", 5), C));
            Assert.Equal(new[] { "SL", "5", "7", "", "12" }, sheet.Column(2).Skip(1));
        }

        [Fact]
        public void A_Table_From_An_Older_Version_Is_Taken_Over()
        {
            var sheet = new Sheet(Spec(A, B, C));
            sheet.Cells[0][0] = "BẢNG CỦA TÔI";
            TableSpec now = Spec(B, ("type:c", "T230", 8), ("type:n", "T300", 1));
            sheet.Memory = TableKeeper.FromOld(sheet.Cells.Select(r => (IReadOnlyList<string>)r.ToList()).ToList(), now, ownTitle: true)!;
            sheet.LoseMarks();
            sheet.Cells[3][2] = "gạch đặc"; // gõ sau lần bản cũ vẽ
            sheet.Refresh(now);
            Assert.Equal("gạch đặc", sheet.Cells[2][2]);
            Assert.Equal(new[] { "BẢNG CỦA TÔI", "STT", "1", "2", "3", "" }, sheet.Column(0));
            Assert.Equal(new[] { "", "KIỂU", "T200", "T230", "T300", "TỔNG" }, sheet.Column(1));
            Assert.Equal("11", sheet.Cells[5][3]);
            sheet.Refresh(Spec(B));
            Assert.Equal(new[] { "BẢNG CỦA TÔI", "STT", "1", "" }, sheet.Column(0));
            Assert.Equal(2, TableKeeper.CountTyped(sheet.Grid, sheet.Memory));
        }

        [Fact]
        public void An_Older_Table_With_Other_Columns_Is_Drawn_Again()
        {
            TableSpec spec = Spec(A);
            var grid = new TableGrid(new string?[4], new string?[3], Enumerable.Range(0, 4).Select(_ => (IReadOnlyList<TableCell>)new TableCell[3]).ToList());
            Assert.Null(TableKeeper.FromOld(grid.Cells.Select(r => (IReadOnlyList<string>)r.Select(c => c.Text).ToList()).ToList(), spec, ownTitle: false));
            TablePlan plan = TableKeeper.Plan(grid, new TableMemory(), spec);
            Assert.True(plan.Rebuild);
            Assert.Equal(spec.AllRowKeys, plan.Memory.Rows);
            Assert.Equal("T100", plan.Memory.Wrote("type:a", "KIEU"));
        }

        [Fact]
        public void New_Edits_Are_Reported_Once_With_Their_Row()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.InsertRow(2);
            sheet.Cells[4][2] = "gạch đặc";
            sheet.Cells[1][2] = "TÊN";
            TableCellEdit edit = Assert.Single(TableKeeper.NewEdits(sheet.Grid, sheet.Memory));
            Assert.Equal(("type:b", "MO_TA", "mô tả T200", "gạch đặc", "T200"), (edit.RowKey, edit.ColumnKey, edit.Before, edit.After, edit.Value("KIEU")));

            sheet.Refresh(Spec(A, B));
            Assert.Empty(TableKeeper.NewEdits(sheet.Grid, sheet.Memory));
            sheet.Cells[4][2] = "gạch lỗ";
            Assert.Equal(("gạch đặc", "gạch lỗ"), (TableKeeper.NewEdits(sheet.Grid, sheet.Memory).Single().Before, TableKeeper.NewEdits(sheet.Grid, sheet.Memory).Single().After));
        }

        [Fact]
        public void An_Edit_The_Model_Took_Follows_The_Model_Again()
        {
            var sheet = new Sheet(Spec(A, B));
            sheet.Cells[2][1] = " T105 ";
            sheet.Memory.Accept("type:a", "KIEU", sheet.Cells[2][1]);
            sheet.Refresh(Spec(("type:a", "T105", 4), B));
            sheet.Refresh(Spec(("type:a", "T120", 4), B));
            Assert.Equal("T120", sheet.Cells[2][1]);
            Assert.Equal(0, TableKeeper.CountTyped(sheet.Grid, sheet.Memory));
        }

        [Theory]
        [InlineData("%%c12", "%%C12", true)]
        [InlineData("a\nb", "a\r\nb", true)]
        [InlineData(" 20.00 m²", "20.00 m²", true)]
        [InlineData("12", "12.0", false)]
        [InlineData("t100", "T100", false)]
        public void Text_Read_Back_From_AutoCAD_Counts_As_The_Same(string a, string b, bool same) => Assert.Equal(same, TableText.Same(a, b));

        [Theory]
        [InlineData("20.00 m²", "20.00 m²")]
        [InlineData("{#C1;#Ldo gach} thuong", "do gach thuong")]
        [InlineData("a##b #{c#} x#Py", "a#b {c} x\ny")]
        [InlineData("{#fArial|b1|i0;Cửa}#~{#H1.5x;D1}", "Cửa D1")]
        [InlineData("#S1/2; m#S2^ ;", "1/2 m2/ ")]
        [InlineData("#U+00D81200", "Ø1200")]
        [InlineData("C:#du", "C:#du")]
        [InlineData("dở dang #", "dở dang #")]
        [InlineData(null, "")]
        public void Formatting_Codes_Are_Not_Part_Of_The_Text(string? raw, string expected) => Assert.Equal(expected.Replace('#', '\\'), TableText.Read(raw?.Replace('#', '\\')));

        [Theory]
        [InlineData("a{b}")]
        [InlineData("50#60 {x} ##")]
        [InlineData("một\nhai")]
        public void What_Is_Written_Is_Read_Back(string text) => Assert.Equal(text.Replace('#', '\\'), TableText.Read(TableText.Escape(text.Replace('#', '\\'))));

        [Theory]
        [InlineData("4", "4", "5", "5")]
        [InlineData("{#C1;4}", "4", "12", "{#C1;12}")]
        [InlineData("{#fArial|b1;Cửa} đi", "Cửa đi", "Cửa sổ", "Cửa sổ")] // chữ cũ bị định dạng cắt đôi
        [InlineData("#C4;4", "4", "5", "5")] // không chắc chữ nào là chữ cũ thì ghi mới
        [InlineData("", "", "a{b}", "a#{b#}")]
        [InlineData("a##b", "a#b", "x#y", "x##y")]
        [InlineData("a", "a", "một\nhai", "một#Phai")]
        [InlineData("{#L4}", "4", "", "{#L}")]
        public void New_Text_Goes_Into_The_Users_Formatting(string raw, string plain, string text, string expected) =>
            Assert.Equal(expected.Replace('#', '\\'), TableText.Rewrite(raw.Replace('#', '\\'), plain.Replace('#', '\\'), text.Replace('#', '\\')));

        /// <summary>Đảo lộn đủ kiểu: hàng của tool luôn đúng thứ tự, ô chưa ai gõ luôn đúng mô hình, chữ của người dùng không mất, vẽ lại lần nữa không đổi gì.</summary>
        [Fact]
        public void Any_Mix_Of_Edits_Ends_Up_Right()
        {
            for (int seed = 0; seed < 600; seed++)
            {
                var random = new Random(seed);
                var model = Enumerable.Range(0, 6).Select(i => ("m" + i + "¦" + random.Next(3), "K" + i, random.Next(9))).ToList();
                (string, string, int)[] Some() => model.OrderBy(_ => random.Next()).Take(random.Next(7)).OrderBy(x => random.Next(3) == 0 ? "" : x.Item2, StringComparer.Ordinal).ToArray();
                (string, string, int)[] items = Some();
                var sheet = new Sheet(Spec(items));
                int words = 0;
                var mine = new List<string>();
                for (int turn = 0; turn < 12; turn++)
                {
                    int r = random.Next(sheet.Cells.Count);
                    int c = random.Next(sheet.Cells[0].Count);
                    switch (random.Next(9))
                    {
                        case 7:
                            int bottom = Math.Min(sheet.Cells.Count - 1, r + random.Next(3));
                            int right = Math.Min(sheet.Cells[0].Count - 1, c + random.Next(3));
                            bool Free(int i, int j) => !sheet.IsTitle(i) && !sheet.Merges.Any(m => i >= m.Top && i <= m.Bottom && j >= m.Left && j <= m.Right);
                            if ((bottom > r || right > c) && Enumerable.Range(r, bottom - r + 1).All(i => Enumerable.Range(c, right - c + 1).All(j => Free(i, j))))
                            {
                                sheet.Merge(r, c, bottom, right);
                                mine.RemoveAll(text => !sheet.Cells.Any(row => row.Contains(text)));
                            }

                            break;
                        case 8 when sheet.Merges.Count > 0:
                            sheet.Merges.RemoveAt(random.Next(sheet.Merges.Count));
                            break;
                        case 0 when sheet.Merges.Any(m => m.Hides(r, c)):
                            break;
                        case 0:
                            c = sheet.IsTitle(r) ? 0 : c; // ô gộp: chỉ gõ được vào ô đầu
                            mine.Remove(sheet.Cells[r][c]);
                            sheet.Cells[r][c] = "chữ" + ++words;
                            break;
                        case 1:
                            sheet.InsertRow(r, -1, "hàng" + ++words);
                            mine.AddRange(sheet.Cells[r].Where(text => text.Length > 0));
                            break;
                        case 2:
                            sheet.InsertColumn(c);
                            break;
                        case 3 when sheet.Cells.Count > 2 && !sheet.Cells[r].Any(mine.Contains):
                            sheet.DeleteRow(r);
                            break;
                        case 4 when sheet.Cells[0].Count > 2 && !sheet.Column(c).Any(mine.Contains):
                            sheet.DeleteColumn(c);
                            break;
                        case 5:
                            items = Some();
                            break;
                        default:
                            for (int i = 0; i < items.Length; i++)
                            {
                                items[i].Item3 = random.Next(9);
                            }

                            break;
                    }

                    if (random.Next(6) == 0 && sheet.Memory.Rows.Count == sheet.Cells.Count && sheet.Memory.Columns.Count == sheet.Cells[0].Count)
                    {
                        sheet.LoseMarks();
                    }

                    if (random.Next(8) == 0)
                    {
                        sheet.Memory.Show();
                    }

                    List<string> typed = sheet.Cells.SelectMany(x => x).Where(x => x.StartsWith("chữ", StringComparison.Ordinal)).ToList();
                    TableSpec spec = Spec(items);
                    sheet.Refresh(spec);

                    var gone = new HashSet<string>(sheet.Memory.GoneRows);
                    TableSpec shown = spec.Without(gone);
                    Assert.Equal(shown.AllRowKeys.Where(k => !gone.Contains(k)), sheet.Memory.Rows.Where(k => !TableKeys.IsOwn(k)));
                    Assert.Equal(spec.ColumnKeys.Where(k => !sheet.Memory.GoneColumns.Contains(k)), sheet.Memory.Columns.Where(k => !TableKeys.IsOwn(k)));
                    Assert.All(mine, text => Assert.True(sheet.Cells.Any(row => row.Contains(text)), $"lượt {seed}.{turn}: mất {text}"));
                    Assert.All(typed, text => Assert.True(sheet.Cells.Any(row => row.Contains(text)) || sheet.Memory.Kept.Any(k => k.Text == text), $"lượt {seed}.{turn}: mất {text}"));
                    bool Hidden(int i, int j) => sheet.Merges.Any(m => m.Hides(i, j));
                    string? Model(int i, int j) => TableKeys.IsOwn(sheet.Memory.Rows[i]) || TableKeys.IsOwn(sheet.Memory.Columns[j]) ? null
                        : sheet.Memory.Rows[i] != TableKeys.Totals || sheet.Memory.Columns[j] != "SL" ? shown.Text(sheet.Memory.Rows[i], sheet.Memory.Columns[j])
                        : Enumerable.Range(0, i).Where(k => TableKeys.IsData(sheet.Memory.Rows[k]) && !Hidden(k, j)) // số khuất dưới ô gộp: không cộng
                            .Sum(k => int.Parse(shown.Text(sheet.Memory.Rows[k], "SL")!, CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture);
                    for (int i = 0; i < sheet.Cells.Count; i++)
                    {
                        for (int j = 0; j < sheet.Cells[i].Count; j++)
                        {
                            string? tool = Model(i, j);
                            if (sheet.Memory.Rows[i] == TableKeys.Title)
                            {
                                tool = j == sheet.Grid.TitleAt(i) ? spec.Title : null; // tiêu đề: một ô, ở cột nào cũng được
                            }

                            TableMerge own = sheet.Merges.Find(m => m.Top == i && m.Left == j);
                            for (int k = j + 1; tool?.Length == 0 && k <= own.Right; k++)
                            {
                                tool = Model(i, k) ?? string.Empty; // ô đầu trống: chữ đầu tiên trong vùng gộp
                            }

                            string now = sheet.Cells[i][j];
                            if (Hidden(i, j))
                            {
                                Assert.True(now.Length == 0, $"lượt {seed}.{turn}: ô khuất {i},{j} có chữ {now}");
                                continue;
                            }

                            Assert.True(tool is null || tool == now || now.StartsWith("chữ", StringComparison.Ordinal), $"lượt {seed}.{turn}: ô {i},{j} là {now}, mô hình là {tool}");
                        }
                    }

                    sheet.Refresh(spec);
                    Assert.True(sheet.Last.Steps.Count == 0 && sheet.Last.Writes.Count == 0, $"lượt {seed}.{turn}: vẽ lại lần nữa còn đổi");
                }
            }
        }
    }
}
