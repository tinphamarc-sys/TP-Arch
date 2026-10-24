using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Sheets
{
    /// <summary>
    /// Bảng CAD dùng chung (danh mục, thống kê…): tiêu đề, hàng đầu cột, các hàng, hàng tổng (tùy chọn). Toạ độ cục bộ: gốc = góc trái
    /// TRÊN, bảng kéo xuống. Kích thước tính bằng mm GIẤY × <paramref name="scale"/>: hàng 7, chữ 2,5, tiêu đề 3,5.
    /// </summary>
    public static class TableDrawing
    {
        public static SheetDrawing Build(
            string title, IReadOnlyList<string> heads, IReadOnlyList<double> widthsMm, IReadOnlyList<IReadOnlyList<string>> rows,
            double scale, ICollection<int>? leftColumns = null, IReadOnlyList<string>? totals = null)
        {
            if (heads is null || widthsMm is null || heads.Count != widthsMm.Count)
            {
                throw new ArgumentException("Số đầu cột phải bằng số độ rộng cột.");
            }

            double s = scale > 0 ? scale : 1;
            double rowH = 7 * s;
            double text = 2.5 * s;
            int bodyRows = (rows?.Count ?? 0) + (totals is null ? 0 : 1);
            double width = widthsMm.Sum() * s;
            double top = -rowH;
            double height = rowH * (bodyRows + 2);
            var d = new SheetDrawing { Width = width, Height = height };

            d.Texts.Add(new SheetText(new Vector2(width / 2, -rowH / 2), 3.5 * s, title ?? string.Empty, centered: true));
            Rect(d.Thick, 0, -height, width, top);

            var all = new List<IReadOnlyList<string>> { heads };
            all.AddRange(rows ?? Array.Empty<IReadOnlyList<string>>());
            if (totals != null)
            {
                all.Add(totals);
            }

            for (int r = 0; r < all.Count; r++)
            {
                double rowTop = top - (r * rowH);
                if (r > 0)
                {
                    d.Thin.Add(new Segment2(new Vector2(0, rowTop), new Vector2(width, rowTop)));
                }

                double x = 0;
                for (int c = 0; c < widthsMm.Count; c++)
                {
                    double cw = widthsMm[c] * s;
                    string cell = c < all[r].Count ? all[r][c] ?? string.Empty : string.Empty;
                    bool left = r > 0 && leftColumns != null && leftColumns.Contains(c);
                    Vector2 at = left
                        ? new Vector2(x + (1.5 * s), rowTop - (rowH / 2) - (text / 2))
                        : new Vector2(x + (cw / 2), rowTop - (rowH / 2));
                    d.Texts.Add(new SheetText(at, text, cell, centered: !left));
                    x += cw;
                }
            }

            double cx = 0;
            for (int c = 0; c < widthsMm.Count - 1; c++)
            {
                cx += widthsMm[c] * s;
                d.Thin.Add(new Segment2(new Vector2(cx, top), new Vector2(cx, -height)));
            }

            d.Thick.Add(new Segment2(new Vector2(0, top - rowH), new Vector2(width, top - rowH)));
            if (totals != null)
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
