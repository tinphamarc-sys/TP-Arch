using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Sheets
{
    /// <summary>
    /// Nội dung một bảng của tool (danh mục, thống kê…) — tiêu đề, hàng đầu cột, các dòng, dòng tổng (tùy chọn). Lớp Cad vẽ thành đối tượng
    /// AutoCAD Table (ADR-0011 I7d: đối tác bấm đúp sửa ô được); <see cref="TableDrawing.Build(TableSpec)"/> ra nét + chữ (xem trước, test).
    /// Kích thước tính bằng mm GIẤY × <see cref="Scale"/>: hàng 7, chữ 2,5, tiêu đề 3,5.
    /// </summary>
    public sealed class TableSpec
    {
        private readonly Func<ICollection<string>, TableSpec>? _without;
        private readonly Dictionary<string, IReadOnlyList<string>> _byKey = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

        /// <param name="rowKeys">Khóa từng dòng (<see cref="TableKeys.Row"/>), giữ nguyên qua các lần vẽ lại; không có = theo thứ tự dòng.</param>
        /// <param name="without">Bảng này khi người dùng đã xóa các dòng mang khóa đó (số thứ tự, dòng tổng tính lại).</param>
        /// <param name="sums">Cột có tổng mà lúc này để trống (chưa có đơn giá nào): người dùng tự gõ số vào cột đó thì dòng tổng vẫn cộng.</param>
        public TableSpec(
            string title, IReadOnlyList<string> heads, IReadOnlyList<double> widthsMm, IReadOnlyList<IReadOnlyList<string>>? rows,
            double scale, IEnumerable<int>? leftColumns = null, IReadOnlyList<string>? totals = null, IReadOnlyList<string>? rowKeys = null,
            Func<ICollection<string>, TableSpec>? without = null, IEnumerable<int>? sums = null)
        {
            if (heads is null || widthsMm is null || heads.Count != widthsMm.Count || heads.Count == 0)
            {
                throw new ArgumentException("Số đầu cột phải bằng số độ rộng cột (ít nhất một cột).");
            }

            Title = title ?? string.Empty;
            Heads = heads.Select(h => h ?? string.Empty).ToList();
            WidthsMm = widthsMm.ToList();
            Rows = (rows ?? Array.Empty<IReadOnlyList<string>>()).Select(Normalize).ToList();
            Totals = totals is null ? null : Normalize(totals);
            LeftColumns = new HashSet<int>(leftColumns ?? Enumerable.Empty<int>());
            SumColumns = new HashSet<int>(sums ?? Enumerable.Empty<int>());
            Scale = scale > 0 ? scale : 1;
            ColumnKeys = TableObjects.ColumnKeys(Heads);
            _without = without;

            var titleRow = new string[Heads.Count];
            titleRow[0] = Title;
            _byKey[TableKeys.Title] = Normalize(titleRow);
            _byKey[TableKeys.Heads] = Heads;
            var keys = new List<string>();
            for (int r = 0; r < Rows.Count; r++)
            {
                string key = rowKeys != null && r < rowKeys.Count && !string.IsNullOrEmpty(rowKeys[r]) ? rowKeys[r] : "dong" + (r + 1).ToString(CultureInfo.InvariantCulture);
                string unique = key;
                for (int n = 2; _byKey.ContainsKey(unique); n++)
                {
                    unique = key + "~" + n.ToString(CultureInfo.InvariantCulture);
                }

                _byKey[unique] = Rows[r];
                keys.Add(unique);
            }

            RowKeys = keys;
            if (Totals != null)
            {
                _byKey[TableKeys.Totals] = Totals;
            }

            AllRowKeys = new[] { TableKeys.Title, TableKeys.Heads }.Concat(keys).Concat(Totals is null ? Array.Empty<string>() : new[] { TableKeys.Totals }).ToList();
        }

        public string Title { get; }

        public IReadOnlyList<string> Heads { get; }

        public IReadOnlyList<double> WidthsMm { get; }

        public IReadOnlyList<IReadOnlyList<string>> Rows { get; }

        /// <summary>Khóa từng dòng của <see cref="Rows"/>, không trùng.</summary>
        public IReadOnlyList<string> RowKeys { get; }

        /// <summary>Khóa mọi hàng trên bảng: tiêu đề, đầu cột, các dòng, dòng tổng.</summary>
        public IReadOnlyList<string> AllRowKeys { get; }

        public IReadOnlyList<string> ColumnKeys { get; }

        /// <summary>Dòng tổng (null = không có).</summary>
        public IReadOnlyList<string>? Totals { get; }

        /// <summary>Cột căn trái ở các dòng (đầu cột luôn căn giữa).</summary>
        public ICollection<int> LeftColumns { get; }

        /// <summary>Cột có tổng dù ô tổng đang trống.</summary>
        public ICollection<int> SumColumns { get; }

        public double Scale { get; }

        public int ColumnCount => Heads.Count;

        public double RowHeight => 7 * Scale;

        public double TextHeight => 2.5 * Scale;

        public double TitleHeight => TextHeight * TitleToText;

        /// <summary>Chữ tiêu đề to gấp mấy chữ trong bảng.</summary>
        public const double TitleToText = 1.4;

        /// <summary>Lề chữ căn trái trong ô, khi cột đủ rộng (<see cref="LeftMargin(int)"/>).</summary>
        public double Margin => 1.5 * Scale;

        public double LeftMargin(int column) => LeftMargin(Margin, ColumnWidth(column), TextHeight, Grid().Skip(1).Select(r => r[column]));

        /// <summary>
        /// Lề trái của một cột căn trái: đủ <paramref name="most"/>, cột chỉ vừa chữ thì hẹp lại để chữ đang nằm một dòng không phải xuống dòng (AutoCAD chừa lề cả
        /// hai bên).
        /// </summary>
        public static double LeftMargin(double most, double width, double height, IEnumerable<string> texts) =>
            texts.Select(t => (width - LetterWidths.Of(t, height)) / 2).Where(spare => spare > 0).Append(most).Min();

        public double Width => WidthsMm.Sum() * Scale;

        /// <summary>Tiêu đề + đầu cột + các dòng (+ tổng).</summary>
        public int RowCount => Rows.Count + (Totals is null ? 0 : 1) + 2;

        public double Height => RowHeight * RowCount;

        public double ColumnWidth(int column) => WidthsMm[column] * Scale;

        /// <summary>Ô dưới tiêu đề: hàng 0 = đầu cột, rồi các dòng, cuối = dòng tổng. Mỗi hàng đủ <see cref="ColumnCount"/> ô.</summary>
        public List<IReadOnlyList<string>> Grid()
        {
            var grid = new List<IReadOnlyList<string>> { Heads };
            grid.AddRange(Rows);
            if (Totals != null)
            {
                grid.Add(Totals);
            }

            return grid;
        }

        /// <summary>Chữ của một ô theo khóa hàng, cột; null = bảng không có ô đó.</summary>
        public string? Text(string rowKey, string columnKey)
        {
            int c = ((List<string>)ColumnKeys).IndexOf(columnKey);
            return c >= 0 && _byKey.TryGetValue(rowKey, out IReadOnlyList<string>? row) ? row[c] : null;
        }

        /// <summary>Dòng tổng của một cột theo số đang thấy (<see cref="TableTotals.Of"/>).</summary>
        /// <param name="cells">Ô của cột ở các dòng được cộng: chữ đang thấy + chữ của tool (null = dòng người dùng thêm).</param>
        public string Total(string columnKey, IEnumerable<(string Shown, string? Tool)> cells) =>
            TableTotals.Of(Text(TableKeys.Totals, columnKey), cells, SumColumns.Contains(((List<string>)ColumnKeys).IndexOf(columnKey)));

        /// <summary>Bảng không có các dòng người dùng đã xóa; số thứ tự, dòng tổng tính theo dòng còn lại.</summary>
        public TableSpec Without(ICollection<string> gone)
        {
            TableSpec less = _without?.Invoke(gone) ?? this;
            if (!less.RowKeys.Any(gone.Contains))
            {
                return less;
            }

            List<int> left = Enumerable.Range(0, less.Rows.Count).Where(r => !gone.Contains(less.RowKeys[r])).ToList();
            return new TableSpec(less.Title, less.Heads, less.WidthsMm, left.Select(r => less.Rows[r]).ToList(), less.Scale, less.LeftColumns, less.Totals, left.Select(r => less.RowKeys[r]).ToList(), sums: less.SumColumns);
        }

        private IReadOnlyList<string> Normalize(IReadOnlyList<string>? row)
        {
            var cells = new string[Heads.Count];
            for (int c = 0; c < cells.Length; c++)
            {
                cells[c] = row != null && c < row.Count ? row[c] ?? string.Empty : string.Empty;
            }

            return cells;
        }
    }

    /// <summary>
    /// Bảng thành nét + chữ (toạ độ cục bộ: gốc = góc trái TRÊN, bảng kéo xuống). Bản vẽ dùng AutoCAD Table (I7d); hình này để xem trước / test và
    /// đo kích thước.
    /// </summary>
    public static class TableDrawing
    {
        public static SheetDrawing Build(
            string title, IReadOnlyList<string> heads, IReadOnlyList<double> widthsMm, IReadOnlyList<IReadOnlyList<string>> rows,
            double scale, ICollection<int>? leftColumns = null, IReadOnlyList<string>? totals = null) =>
            Build(new TableSpec(title, heads, widthsMm, rows, scale, leftColumns, totals));

        public static SheetDrawing Build(TableSpec spec)
        {
            if (spec is null)
            {
                throw new ArgumentNullException(nameof(spec));
            }

            double rowH = spec.RowHeight;
            double text = spec.TextHeight;
            double width = spec.Width;
            double top = -rowH;
            double height = spec.Height;
            var d = new SheetDrawing { Width = width, Height = height };

            d.Texts.Add(new SheetText(new Vector2(width / 2, -rowH / 2), spec.TitleHeight, spec.Title, centered: true));
            Rect(d.Thick, 0, -height, width, top);

            List<IReadOnlyList<string>> all = spec.Grid();
            for (int r = 0; r < all.Count; r++)
            {
                double rowTop = top - (r * rowH);
                if (r > 0)
                {
                    d.Thin.Add(new Segment2(new Vector2(0, rowTop), new Vector2(width, rowTop)));
                }

                double x = 0;
                for (int c = 0; c < spec.ColumnCount; c++)
                {
                    double cw = spec.ColumnWidth(c);
                    bool left = r > 0 && spec.LeftColumns.Contains(c);
                    Vector2 at = left
                        ? new Vector2(x + spec.LeftMargin(c), rowTop - (rowH / 2) - (text / 2))
                        : new Vector2(x + (cw / 2), rowTop - (rowH / 2));
                    d.Texts.Add(new SheetText(at, text, all[r][c], centered: !left));
                    x += cw;
                }
            }

            double cx = 0;
            for (int c = 0; c < spec.ColumnCount - 1; c++)
            {
                cx += spec.ColumnWidth(c);
                d.Thin.Add(new Segment2(new Vector2(cx, top), new Vector2(cx, -height)));
            }

            d.Thick.Add(new Segment2(new Vector2(0, top - rowH), new Vector2(width, top - rowH)));
            if (spec.Totals != null)
            {
                double y = -height + rowH;
                d.Thick.Add(new Segment2(new Vector2(0, y), new Vector2(width, y)));
            }

            return d;
        }

        private static void Rect(List<Segment2> into, double x0, double y0, double x1, double y1)
        {
            into.Add(new Segment2(new Vector2(x0, y0), new Vector2(x1, y0)));
            into.Add(new Segment2(new Vector2(x1, y0), new Vector2(x1, y1)));
            into.Add(new Segment2(new Vector2(x1, y1), new Vector2(x0, y1)));
            into.Add(new Segment2(new Vector2(x0, y1), new Vector2(x0, y0)));
        }
    }
}
