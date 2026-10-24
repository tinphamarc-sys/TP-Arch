using System;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Sheets
{
    /// <summary>Khổ giấy chọn được cho một bản vẽ + vùng vẽ trong khung (toạ độ cục bộ khung, gốc = góc trái dưới tờ giấy).</summary>
    public sealed class SheetFitResult
    {
        public string Paper { get; set; } = "A1";

        public bool Landscape { get; set; } = true;

        /// <summary>Kích thước tờ giấy trên Model (đơn vị bản vẽ).</summary>
        public double Width { get; set; }

        public double Height { get; set; }

        /// <summary>Vùng vẽ: trong khung, phía trên khung tên.</summary>
        public Vector2 AreaMin { get; set; }

        public Vector2 AreaMax { get; set; }

        /// <summary>Bản vẽ lọt vùng vẽ (false = đã lấy khổ lớn nhất mà vẫn không đủ).</summary>
        public bool Fits { get; set; }

        public Vector2 AreaCenter => (AreaMin + AreaMax) / 2;
    }

    /// <summary>Chọn khổ giấy nhỏ nhất (A3 → A0, nằm ngang) đủ chứa một bản vẽ ở tỷ lệ cho trước (R5a "đặt sẵn vào khung").</summary>
    public static class SheetFit
    {
        /// <summary>Cao khung tên mẫu (mm giấy) — <see cref="SheetRules.Frame"/>.</summary>
        public const double TitleBlockHeight = 46;

        /// <summary>Khoảng hở giữa bản vẽ và khung (mm giấy).</summary>
        public const double Padding = 8;

        private static readonly string[] Candidates = { "A3", "A2", "A1", "A0" };

        /// <summary>Vùng vẽ của khung: trong lề 25 / 10, phía trên dải khung tên, chừa <see cref="Padding"/>.</summary>
        public static (Vector2 Min, Vector2 Max) DrawingArea(string paper, bool landscape, double scale)
        {
            var frame = new SheetFrame { Paper = paper, Landscape = landscape, Scale = scale };
            (double w, double h) = SheetRules.Size(frame);
            double s = scale > 0 ? scale : 1;
            bool small = string.Equals(paper, "A4", StringComparison.OrdinalIgnoreCase);
            double left = (small ? 20 : SheetRules.MarginBinding) * s;
            double margin = (small ? 5 : SheetRules.Margin) * s;
            double pad = Padding * s;
            return (new Vector2(left + pad, margin + (TitleBlockHeight * s) + pad), new Vector2(w - margin - pad, h - margin - pad));
        }

        /// <summary>Khổ nhỏ nhất (A3 → A0 ngang) có vùng vẽ ≥ <paramref name="width"/> × <paramref name="height"/>; không khổ nào đủ → A0.</summary>
        public static SheetFitResult Choose(double width, double height, double scale)
        {
            SheetFitResult? last = null;
            foreach (string paper in Candidates)
            {
                SheetFitResult result = Make(paper, true, scale);
                Vector2 size = result.AreaMax - result.AreaMin;
                result.Fits = size.X + 1e-6 >= width && size.Y + 1e-6 >= height;
                if (result.Fits)
                {
                    return result;
                }

                last = result;
            }

            return last ?? Make(Candidates.Last(), true, scale);
        }

        /// <summary>Gốc khung (góc trái dưới tờ giấy) để bản vẽ có khung bao <paramref name="min"/>–<paramref name="max"/> nằm giữa vùng vẽ.</summary>
        public static Vector2 OriginFor(SheetFitResult fit, Vector2 min, Vector2 max) => ((min + max) / 2) - fit.AreaCenter;

        private static SheetFitResult Make(string paper, bool landscape, double scale)
        {
            var frame = new SheetFrame { Paper = paper, Landscape = landscape, Scale = scale };
            (double w, double h) = SheetRules.Size(frame);
            (Vector2 min, Vector2 max) = DrawingArea(paper, landscape, scale);
            return new SheetFitResult { Paper = paper, Landscape = landscape, Width = w, Height = h, AreaMin = min, AreaMax = max };
        }
    }
}
