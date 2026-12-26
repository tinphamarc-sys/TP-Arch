using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Sheets
{
    /// <summary>Một hàng / cột trong hình thu nhỏ của bảng.</summary>
    public sealed class TableSketchLine
    {
        public TableSketchLine(string key, bool hidden, bool left = false)
        {
            Key = key;
            Hidden = hidden;
            Left = left;
        }

        /// <summary>Khóa (<see cref="TableKeys"/>, <see cref="TableSpec.ColumnKeys"/>): gửi lại cho <see cref="TableChange"/> khi người dùng bấm.</summary>
        public string Key { get; }

        /// <summary>Của tool, đang không vẽ (người dùng đã xóa / ẩn).</summary>
        public bool Hidden { get; }

        /// <summary>Cột chữ dài: các dòng căn trái.</summary>
        public bool Left { get; }

        /// <summary>Của người dùng thêm: bảng nhỏ không ẩn hộ (ẩn rồi là mất hẳn, tool không có chữ để vẽ lại).</summary>
        public bool Own => TableKeys.IsOwn(Key);
    }

    public sealed class TableSketchCell
    {
        public TableSketchCell(string text, string? tool = null)
        {
            Text = text;
            Tool = tool;
        }

        /// <summary>Chữ đang thấy trên bảng (hàng, cột ẩn: chữ sẽ thấy khi hiện lại).</summary>
        public string Text { get; }

        /// <summary>Ô người dùng gõ đè: chữ của tool ở ô đó. null = ô này đang theo tool, hoặc của riêng người dùng.</summary>
        public string? Tool { get; }

        public bool Typed => Tool != null;
    }

    /// <summary>
    /// Bảng thu nhỏ cho bảng nhỏ (AGENTS mục 32): đủ hàng, cột kể cả đang ẩn, đúng thứ tự trên bảng; chữ từng ô; ô nào người dùng gõ đè. Thuần, test
    /// <c>TableKeepingTests.Panel</c>.
    /// </summary>
    public sealed class TableSketch
    {
        private TableSketch(List<TableSketchLine> rows, List<TableSketchLine> columns, List<IReadOnlyList<TableSketchCell>> cells)
        {
            Rows = rows;
            Columns = columns;
            Cells = cells;
        }

        public IReadOnlyList<TableSketchLine> Rows { get; }

        public IReadOnlyList<TableSketchLine> Columns { get; }

        /// <summary>Theo hàng rồi cột; hàng tiêu đề chỉ có một ô (gộp cả bề ngang).</summary>
        public IReadOnlyList<IReadOnlyList<TableSketchCell>> Cells { get; }

        /// <summary>Số ô người dùng gõ đè lên chữ của tool.</summary>
        public int Typed => Cells.Sum(r => r.Count(c => c.Typed));

        public int HiddenRows => Rows.Count(r => r.Hidden);

        public int HiddenColumns => Columns.Count(c => c.Hidden);

        /// <summary>Số dòng dữ liệu đang vẽ (cả dòng người dùng thêm).</summary>
        public int DataRows => Rows.Count(r => !r.Hidden && (r.Own || TableKeys.IsData(r.Key)));

        public static TableSketch Of(TableGrid now, TableMemory memory, TableSpec spec)
        {
            TablePlan plan = TableKeeper.Plan(now, memory, spec);
            List<TableSketchLine> rows = Weave(plan.Rows, plan.Memory.GoneRows, spec.AllRowKeys);
            List<string> order = spec.ColumnKeys.ToList();
            List<TableSketchLine> columns = Weave(plan.Columns, plan.Memory.GoneColumns, order).Select(c => new TableSketchLine(c.Key, c.Hidden, spec.LeftColumns.Contains(order.IndexOf(c.Key)))).ToList();
            TableSpec drawn = plan.Memory.GoneRows.Any(TableKeys.IsData) ? spec.Without(plan.Memory.GoneRows) : spec; // số thứ tự, dòng tổng tính theo hàng đang vẽ
            var cells = new List<IReadOnlyList<TableSketchCell>>();
            int own = -1;
            foreach (TableSketchLine row in rows)
            {
                own = row.Own ? plan.Rows.FindIndex(own + 1, TableKeys.IsOwn) : own; // hàng người dùng thêm không có khóa riêng: nhận theo thứ tự
                int r = row.Own ? own : row.Hidden ? -1 : plan.Rows.IndexOf(row.Key);
                string? Tool(TableSketchLine c) => row.Key != TableKeys.Totals || c.Own ? (row.Hidden ? spec : drawn).Text(row.Key, c.Key)
                    : c.Hidden ? HiddenTotal(plan, drawn, rows, c.Key) : plan.Totals[plan.Columns.IndexOf(c.Key)];
                cells.Add(row.Key == TableKeys.Title
                    ? new[] { Cell(plan, spec.Title, r, 0, row, new TableSketchLine(TableKeys.Title, false)) }
                    : columns.Select(c => Cell(plan, Tool(c), r, c.Hidden ? -1 : plan.Columns.IndexOf(c.Key), row, c)).ToArray());
            }

            return new TableSketch(rows, columns, cells);
        }

        /// <summary>
        /// Bề rộng từng cột của hình (px): đủ chữ của mọi hàng, kể cả hàng, cột đang ẩn → bấm ẩn / hiện thì các mắt khác đứng yên. Bảng nhỏ thì dãn đều cho đủ
        /// <paramref name="least"/>; bảng to hơn <paramref name="most"/> thì cột rộng nhất hẹp lại trước.
        /// </summary>
        /// <param name="letter">Cao chữ hoa.</param>
        /// <param name="pad">Lề hai bên chữ.</param>
        /// <param name="narrow">Cột hẹp nhất (còn bấm được).</param>
        public List<double> Widths(double least, double most, double letter, double pad, double narrow)
        {
            List<double> widths = Columns.Select((_, c) => Math.Max(narrow, pad + Rows.Select((row, r) => row.Key == TableKeys.Title ? 0 : LetterWidths.Of(Cells[r][c].Text, letter)).DefaultIfEmpty(0).Max())).ToList();
            if (widths.Count == 0)
            {
                return widths;
            }

            double spare = Math.Max(0, (least - widths.Sum()) / widths.Count);
            double left = most;
            List<int> order = Enumerable.Range(0, widths.Count).OrderBy(c => widths[c]).ToList();
            for (int i = 0; i < order.Count; i++)
            {
                double fair = Math.Max(narrow, left / (order.Count - i)); // cột hẹp lấy đủ phần mình, chỗ còn lại chia cho các cột rộng hơn
                widths[order[i]] = Math.Min(widths[order[i]] + spare, fair);
                left -= widths[order[i]];
            }

            return widths;
        }

        /// <summary>Dòng tổng của cột đang ẩn, khi hiện lại: số người dùng từng gõ trên cột đó về theo.</summary>
        private static string HiddenTotal(TablePlan plan, TableSpec drawn, List<TableSketchLine> rows, string column) => drawn.Total(
            column, rows.Where(r => !r.Hidden && TableKeys.IsData(r.Key)).Select(r => (r.Key, Tool: drawn.Text(r.Key, column) ?? string.Empty))
                .Select(r => (plan.Memory.Kept.Find(t => t.Row == r.Key && t.Column == column)?.Text ?? r.Tool, (string?)r.Tool)));

        private static TableSketchCell Cell(TablePlan plan, string? tool, int r, int c, TableSketchLine row, TableSketchLine column)
        {
            if (r < 0 || c < 0)
            {
                TableText? back = plan.Memory.Kept.Find(t => t.Row == row.Key && t.Column == column.Key);
                bool number = row.Hidden && column.Key == TableKeys.Number; // hàng ẩn không có số thứ tự
                return new TableSketchCell(back?.Text ?? (number ? null : tool) ?? string.Empty);
            }

            bool typed = plan.Memory.Typed.Any(t => t.Row == row.Key && t.Column == column.Key) && !row.Own && !column.Own;
            return new TableSketchCell(plan.Texts[r][c], typed ? tool ?? string.Empty : null);
        }

        /// <summary>Hàng, cột đang vẽ + những cái đang ẩn, chèn vào đúng chỗ chúng sẽ hiện lại.</summary>
        private static List<TableSketchLine> Weave(IReadOnlyList<string> drawn, ICollection<string> hidden, IReadOnlyList<string> order)
        {
            List<TableSketchLine> lines = drawn.Select(k => new TableSketchLine(k, false)).ToList();
            List<string> all = order.ToList();
            for (int rank = 0; rank < all.Count; rank++)
            {
                if (hidden.Contains(all[rank]))
                {
                    int before = lines.FindLastIndex(l => all.IndexOf(l.Key) is int at && at >= 0 && at < rank);
                    int next = before < 0 ? lines.FindIndex(l => all.Contains(l.Key)) : before + 1;
                    lines.Insert(next < 0 ? lines.Count : next, new TableSketchLine(all[rank], true));
                }
            }

            return lines;
        }
    }

    /// <summary>Một thao tác của bảng nhỏ trên bảng: ẩn, hiện lại hàng / cột, lấy lại chữ của tool.</summary>
    public sealed class TableChange
    {
        /// <summary>Khóa hàng, cột của tool cần ẩn.</summary>
        public List<string> Hide { get; } = new List<string>();

        public List<string> Show { get; } = new List<string>();

        /// <summary>Hiện lại hết.</summary>
        public bool ShowAll { get; set; }

        /// <summary>Ô lấy lại chữ của tool: khóa hàng + khóa cột (tiêu đề: <see cref="TableKeys.Title"/> cho cả hai).</summary>
        public List<(string Row, string Column)> Reset { get; } = new List<(string Row, string Column)>();

        public bool ResetAll { get; set; }

        /// <summary>Bấm tiếp khi lệnh trước chưa chạy: dồn vào một lần vẽ; bấm qua lại trên cùng một hàng / cột thì lần cuối đúng.</summary>
        public void Add(TableChange next)
        {
            if (next.ShowAll)
            {
                Hide.Clear();
                Show.Clear();
                ShowAll = true;
            }

            foreach (string key in next.Hide)
            {
                Show.Remove(key);
                Hide.Remove(key);
                Hide.Add(key);
            }

            foreach (string key in next.Show)
            {
                Hide.Remove(key);
                Show.Remove(key);
                Show.Add(key);
            }

            Reset.AddRange(next.Reset);
            ResetAll |= next.ResetAll;
        }
    }
}
