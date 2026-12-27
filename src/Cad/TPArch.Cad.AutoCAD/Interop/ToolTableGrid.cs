using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Sheets;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>Đọc một đối tượng Table của tool (chữ từng ô, khóa từng hàng, cột) và đổ cả bảng mới. Sửa từng phần: <see cref="ToolTableEditor"/>.</summary>
    internal static class ToolTableGrid
    {
        /// <summary>Dữ liệu riêng trên từng hàng, cột của Table: đi theo hàng, cột khi chèn, xóa; còn nguyên khi lưu rồi mở lại (đo 26/12).</summary>
        private const string MarkKey = "TPA";

        private const CellStates Shut = CellStates.ContentLocked | CellStates.ContentReadOnly | CellStates.Linked;

        public static TableGrid Read(Table table)
        {
            int rows = table.Rows.Count;
            int columns = table.Columns.Count;
            List<TableMerge> merges = Merges(table).ToList();
            var cells = new List<IReadOnlyList<TableCell>>(rows);
            for (int r = 0; r < rows; r++)
            {
                var line = new TableCell[columns];
                for (int c = 0; c < columns; c++)
                {
                    line[c] = merges.Any(m => m.Hides(r, c)) ? new TableCell(string.Empty, locked: true) : new TableCell(Text(table, r, c), IsLocked(table.Cells[r, c]));
                }

                cells.Add(line);
            }

            return new TableGrid(
                Enumerable.Range(0, rows).Select(r => MarkOf(table.Rows[r])).ToList(), Enumerable.Range(0, columns).Select(c => MarkOf(table.Columns[c])).ToList(), cells, merges);
        }

        /// <summary>Chữ đọc được của ô, bỏ định dạng MText người dùng đặt trong ô.</summary>
        public static string Text(Table table, int row, int column)
        {
            try
            {
                return TableText.Read(table.Cells[row, column].TextString);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Ghi chữ rồi mới đặt kiểu, cỡ, lề: ghi chữ trống thì AutoCAD bỏ cả cỡ chữ của ô, người dùng gõ vào đó ra chữ li ti (đo 26/12).
        /// </summary>
        public static void SetText(Cell cell, string raw, (ObjectId? Style, double? Height, CellAlignment? Alignment) look)
        {
            cell.TextString = raw;
            if (look.Style is ObjectId style && !style.IsNull)
            {
                cell.TextStyleId = style;
            }

            if (look.Height is double height && height > 0)
            {
                cell.TextHeight = height;
            }

            if (look.Alignment is CellAlignment alignment)
            {
                cell.Alignment = alignment;
            }
        }

        public static (ObjectId? Style, double? Height, CellAlignment? Alignment) LookOf(Cell cell) => (cell.TextStyleId, cell.TextHeight, cell.Alignment);

#pragma warning disable CS0618 // AutoCAD khuyên dùng Borders.Left.Margin, mà cái đó lại đổi lề PHẢI (đo 26/12)
        /// <summary>Lề của ô chưa ai đặt riêng.</summary>
        public static double UsualMargin(Table table) => table.HorizontalCellMargin;

        /// <summary>Lề trái của chữ trong ô.</summary>
        public static double MarginOf(Table table, int row, int column) => table.GetMargin(row, column, CellMargins.Left);

        public static void SetMargin(Table table, int row, int column, double margin) => table.SetMargin(row, column, CellMargins.Left, margin);
#pragma warning restore CS0618

        /// <summary>Ô khuất dưới ô gộp: ghi được mà không ai thấy. Không hỏi <c>IsMerged</c>: chỉ ô đầu của vùng gộp trả lời "có" (đo 26/12).</summary>
        public static bool IsCovered(Table table, int row, int column) =>
            table.Cells[row, column].GetMergeRange() is CellRange range && (range.TopRow != row || range.LeftColumn != column);

        /// <summary>Mọi vùng ô gộp, kể cả hàng tiêu đề.</summary>
        public static IEnumerable<TableMerge> Merges(Table table)
        {
            for (int r = 0; r < table.Rows.Count; r++)
            {
                for (int c = 0; c < table.Columns.Count; c++)
                {
                    if (table.Cells[r, c].GetMergeRange() is CellRange range && range.TopRow == r && range.LeftColumn == c && (range.BottomRow > r || range.RightColumn > c))
                    {
                        yield return new TableMerge(r, c, range.BottomRow, range.RightColumn);
                    }
                }
            }
        }

        public static CellRange Range(Table table, TableMerge merge) => CellRange.Create(table, merge.Top, merge.Left, merge.Bottom, merge.Right);

        /// <summary>Công thức, trường, block người dùng đặt vào ô, ô khóa hay nối Excel: tool không ghi đè.</summary>
        private static bool IsLocked(Cell cell)
        {
            if (((cell.State ?? CellStates.None) & Shut) != 0)
            {
                return true;
            }

            CellContentsCollection contents = cell.Contents;
            return contents.Count > 1 || (contents.Count == 1 && (contents[0].HasFormula || contents[0].ContentTypes == CellContentTypes.Block || !contents[0].FieldId.IsNull));
        }

        public static string? MarkOf(CellRange line)
        {
            try
            {
                return line.GetCustomData(MarkKey) as string;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null; // eKeyNotFound: hàng, cột người dùng thêm, hoặc bảng do bản cũ vẽ
            }
        }

        /// <summary>Khóa trên hàng, cột chưa đúng với sổ (chỉ hỏi khi không phải thêm bớt hàng, cột nào).</summary>
        public static bool NeedsMarks(TableGrid now, TablePlan plan) => !now.Rows.SequenceEqual(plan.Rows) || !now.Columns.SequenceEqual(plan.Columns);

        public static void SetMarks(Table table, IReadOnlyList<string> rows, IReadOnlyList<string> columns)
        {
            for (int r = 0; r < rows.Count; r++)
            {
                SetMark(table.Rows[r], rows[r]);
            }

            for (int c = 0; c < columns.Count; c++)
            {
                SetMark(table.Columns[c], columns[c]);
            }
        }

        private static void SetMark(CellRange line, string key)
        {
            if (MarkOf(line) != key)
            {
                line.SetCustomData(MarkKey, key);
            }
        }

        /// <summary>
        /// Đổ cả bảng (bảng mới, bảng bản cũ không còn nhận ra được): hàng tiêu đề gộp ô (chữ 3,5 mm giấy), đầu cột + dòng (chữ 2,5 mm, căn giữa / trái theo cột), cao
        /// hàng 7 mm, rộng cột theo spec, nét theo <see cref="ToolTableEditor.DrawLines"/>.
        /// </summary>
        public static void Fill(Transaction tr, Database db, Table table, TableSpec spec)
        {
            int rows = spec.RowCount;
            int columns = spec.ColumnCount;
            if (table.Rows.Count > 0 && table.Columns.Count > 0)
            {
                try
                {
                    table.UnmergeCells(CellRange.Create(table, 0, 0, table.Rows.Count - 1, table.Columns.Count - 1)); // số cột có thể đổi
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Không có ô gộp nào.
                }
            }

            table.SetSize(rows, columns);
            for (int c = 0; c < columns; c++)
            {
                table.Columns[c].Width = spec.ColumnWidth(c);
            }

            List<IReadOnlyList<string>> grid = spec.Grid();
            ObjectId textStyle = SymbolTables.ReadableTextStyle(tr, db); // file đối tác: kiểu chữ hiện hành không có chữ Việt (27/11)
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    CellAlignment alignment = r >= 2 && spec.LeftColumns.Contains(c) ? CellAlignment.MiddleLeft : CellAlignment.MiddleCenter;
                    string text = r == 0 ? (c == 0 ? spec.Title : string.Empty) : grid[r - 1][c];
                    SetText(table.Cells[r, c], TableText.Escape(text), (textStyle, r == 0 ? spec.TitleHeight : spec.TextHeight, alignment));
                }
            }

            if (columns > 1)
            {
                table.MergeCells(CellRange.Create(table, 0, 0, 0, columns - 1));
            }

            foreach (int c in spec.LeftColumns.Where(c => c >= 0 && c < columns))
            {
                double margin = spec.LeftMargin(c);
                for (int r = 2; r < rows; r++)
                {
                    SetMargin(table, r, c, margin); // không đặt thì chữ dính vào nét kẻ
                }
            }

            for (int r = 0; r < rows; r++)
            {
                table.Rows[r].Height = spec.RowHeight;
            }

            ToolTableEditor.DrawLines(table, spec.AllRowKeys);
            SetMarks(table, spec.AllRowKeys, spec.ColumnKeys);
            table.GenerateLayout();
        }
    }
}
