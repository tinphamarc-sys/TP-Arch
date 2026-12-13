using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Project
{
    /// <summary>Một dòng cao độ quét được: cao Y + đoạn X trong hệ phương vẽ (các nét ngang cùng cao đã gộp).</summary>
    public readonly struct LevelScanRow
    {
        public LevelScanRow(double y, double x0, double x1)
        {
            Y = y;
            X0 = x0;
            X1 = x1;
        }

        public double Y { get; }

        public double X0 { get; }

        public double X1 { get; }
    }

    /// <summary>
    /// Quét cao độ (13/12, spec free-drawing "Cao độ như lưới trục"): nét CAD (layer đã chọn, kể cả trong block / xref) → nét NẰM NGANG theo phương vẽ (sai ≤ 1°, dài ≥
    /// <see cref="MinLength"/>) → gộp các nét cùng cao (lệch ≤ <see cref="RowTolerance"/>) nối nhau (cách ≤ <see cref="MergeGap"/>) thành MỘT dòng. Người dùng bấm nét ±0.000 → cos mỗi dòng = cao − cao
    /// ±0.000. Thuần — test <c>LevelScanTests</c>.
    /// </summary>
    public static class LevelScan
    {
        /// <summary>Nét ngắn hơn (mm) bỏ qua — ký hiệu, vạch hatch của đối tác.</summary>
        public const double MinLength = 300;

        /// <summary>Hai nét lệch cao không quá ngần này (mm) là cùng một cao độ.</summary>
        public const double RowTolerance = 1.0;

        private static readonly double MaxSlope = Math.Sin(Angles.ToRadians(1));

        /// <summary>Dòng cao độ từ các nét (toạ độ thật), hệ phương vẽ <paramref name="angle"/>; dưới → trên. Cung / nét xiên / nét đứng bỏ qua.</summary>
        public static List<LevelScanRow> Rows(IEnumerable<Curve2> curves, double angle)
        {
            var spans = new List<(double Y, double X0, double X1)>();
            foreach (Curve2 curve in curves ?? Enumerable.Empty<Curve2>())
            {
                if (curve is null || curve.IsArc || curve.Length < MinLength)
                {
                    continue;
                }

                Vector2 a = LevelSets.ToFrame(curve.Start, angle);
                Vector2 b = LevelSets.ToFrame(curve.End, angle);
                if (Math.Abs(b.Y - a.Y) > MaxSlope * Math.Abs(b.X - a.X) + Tolerance.Length)
                {
                    continue;
                }

                spans.Add(((a.Y + b.Y) / 2, Math.Min(a.X, b.X), Math.Max(a.X, b.X)));
            }

            // Cùng cao → một nhóm; trong nhóm nối các đoạn chồng / cách nhau ≤ MergeGap (nét đứt, nét gãy) — hai mặt cắt đặt cạnh nhau cùng cao vẫn là hai dòng.
            var groups = new List<List<(double Y, double X0, double X1)>>();
            foreach (var span in spans.OrderBy(s => s.Y))
            {
                if (groups.Count > 0 && span.Y - groups[groups.Count - 1][0].Y <= RowTolerance)
                {
                    groups[groups.Count - 1].Add(span);
                }
                else
                {
                    groups.Add(new List<(double, double, double)> { span });
                }
            }

            var rows = new List<LevelScanRow>();
            foreach (List<(double Y, double X0, double X1)> group in groups)
            {
                double y = group[0].Y;
                LevelScanRow? current = null;
                foreach (var span in group.OrderBy(s => s.X0))
                {
                    if (current is LevelScanRow row && span.X0 <= row.X1 + MergeGap)
                    {
                        current = new LevelScanRow(y, row.X0, Math.Max(row.X1, span.X1));
                        continue;
                    }

                    if (current.HasValue)
                    {
                        rows.Add(current.Value);
                    }

                    current = new LevelScanRow(y, span.X0, span.X1);
                }

                rows.Add(current!.Value);
            }

            return rows;
        }

        /// <summary>Hai đoạn cùng cao cách nhau không quá ngần này (mm) là một nét (nét đứt / gãy); xa hơn = hai mặt cắt cạnh nhau, hai dòng.</summary>
        public const double MergeGap = 1000;

        /// <summary>Dòng ±0.000: dòng gần cao <paramref name="pickedY"/> nhất (bấm trúng / gần nét); null (Enter) = dòng thấp nhất. Không có dòng → −1.</summary>
        public static int Zero(IReadOnlyList<LevelScanRow> rows, double? pickedY)
        {
            if (rows is null || rows.Count == 0)
            {
                return -1;
            }

            if (!pickedY.HasValue)
            {
                return 0;
            }

            int best = 0;
            for (int i = 1; i < rows.Count; i++)
            {
                if (Math.Abs(rows[i].Y - pickedY.Value) < Math.Abs(rows[best].Y - pickedY.Value))
                {
                    best = i;
                }
            }

            return best;
        }

        /// <summary>Cos của dòng (mm, làm tròn 1 mm) so với dòng ±0.000.</summary>
        public static double CosOf(LevelScanRow row, LevelScanRow zero) => Math.Round(row.Y - zero.Y);

        /// <summary>Dòng đã có trục cos của tool nằm đè (cùng cao, chồng X) — không vẽ trùng (AGENTS mục 30: không tạo nét trùng nhau).</summary>
        public static bool Covered(LevelScanRow row, IEnumerable<LevelLine> existing) =>
            (existing ?? Enumerable.Empty<LevelLine>()).Any(l => Math.Abs(l.Y - row.Y) <= RowTolerance && l.X0 <= row.X1 && row.X0 <= l.X1);
    }
}
