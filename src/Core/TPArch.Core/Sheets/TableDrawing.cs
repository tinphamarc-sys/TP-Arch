using System;
using System.Collections.Generic;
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
        public TableSpec(
            string title, IReadOnlyList<string> heads, IReadOnlyList<double> widthsMm, IReadOnlyList<IReadOnlyList<string>>? rows,
            double scale, IEnumerable<int>? leftColumns = null, IReadOnlyList<string>? totals = null)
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
            Scale = scale > 0 ? scale : 1;
        }

        public string Title { get; }

        public IReadOnlyList<string> Heads { get; }

        public IReadOnlyList<double> WidthsMm { get; }

        public IReadOnlyList<IReadOnlyList<string>> Rows { get; }

        /// <summary>Dòng tổng (null = không có).</summary>
        public IReadOnlyList<string>? Totals { get; }

        /// <summary>Cột căn trái ở các dòng (đầu cột luôn căn giữa).</summary>
        public ICollection<int> LeftColumns { get; }

        public double Scale { get; }

        public int ColumnCount => Heads.Count;

        public double RowHeight => 7 * Scale;

        public double TextHeight => 2.5 * Scale;

        public double TitleHeight => 3.5 * Scale;

        /// <summary>Lề chữ căn trái trong ô.</summary>
        public double Margin => 1.5 * Scale;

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

        /// <summary>Cùng nội dung, tiêu đề khác (tiêu đề riêng người dùng / đối tác sửa).</summary>
        public TableSpec WithTitle(string? title) =>
            new TableSpec(string.IsNullOrEmpty(title) ? Title : title!, Heads, WidthsMm, Rows, Scale, LeftColumns, Totals);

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
                        ? new Vector2(x + spec.Margin, rowTop - (rowH / 2) - (text / 2))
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
