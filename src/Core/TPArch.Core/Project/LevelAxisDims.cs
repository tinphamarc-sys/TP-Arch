using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Dim ảo khi chọn một trục cos (người dùng 14/12: "thêm dim ảo nhập số giữa các cao độ" — như dim ảo của trục mặt bằng, <see cref="Grids.GridAxisDims"/>): dim từ giữa nét tới trục
    /// cos song song GẦN NHẤT phía dưới (<see cref="Below"/>) và phía trên (<see cref="Above"/>). Gõ số = khoảng mới → <see cref="NewCos"/> (chỉ trục đang chọn dời, như Revit).
    /// Thuần — test <c>LevelAxisDimsTests</c>.
    /// </summary>
    public static class LevelAxisDims
    {
        public const int Below = 0;

        public const int Above = 1;

        /// <summary>Dim của trục <paramref name="id"/> trong <paramref name="axes"/>; <paramref name="up"/> = hướng cos tăng của trục đó. Trục khác không song song → bỏ.</summary>
        /// <param name="perCos">1 mm cos vẽ dài mấy mm: dim ghi số cos, không ghi số đo trên hình đã phóng.</param>
        public static List<TempDim> For(IReadOnlyList<LevelAxisEnds> axes, string id, Vector2 up, double perCos = 1)
        {
            var dims = new List<TempDim>();
            LevelAxisEnds? self = axes?.FirstOrDefault(a => a.Id == id);
            Vector2 d = self is null ? Vector2.Zero : self.Line.End - self.Line.Start;
            if (self is null || d.Length < Tolerance.Length || up.Length < Tolerance.Length)
            {
                return dims;
            }

            d = d.Normalized();
            var n = new Vector2(-d.Y, d.X);
            if (n.Dot(up) < 0)
            {
                n = n * -1;
            }

            Vector2 at = (self.Line.Start + self.Line.End) / 2;
            LevelAxisEnds? below = null, above = null;
            double belowGap = double.MaxValue, aboveGap = double.MaxValue;
            foreach (LevelAxisEnds other in axes!)
            {
                Vector2 od = other.Line.End - other.Line.Start;
                if (other.Id == id || od.Length < Tolerance.Length || Math.Abs(od.Normalized().Cross(d)) > LevelAxisAlignment.ParallelSine)
                {
                    continue;
                }

                double s = (other.Line.Start - at).Dot(n);
                if (s > Tolerance.Length && s < aboveGap)
                {
                    aboveGap = s;
                    above = other;
                }
                else if (s < -Tolerance.Length && -s < belowGap)
                {
                    belowGap = -s;
                    below = other;
                }
            }

            if (below != null)
            {
                dims.Add(new TempDim(TempDimKind.WallSide, at, at - (n * belowGap), belowGap / perCos, below.Id, Below));
            }

            if (above != null)
            {
                dims.Add(new TempDim(TempDimKind.WallSide, at, at + (n * aboveGap), aboveGap / perCos, above.Id, Above));
            }

            return dims;
        }

        /// <summary>
        /// Cos mới của trục khi gõ <paramref name="value"/> trên dim <paramref name="dim"/>: dim xuống trục dưới → trục lên / xuống để khoảng tới trục dưới = số gõ; dim lên trục trên →
        /// ngược lại. Số không hợp lệ (≤ 0) → null.
        /// </summary>
        public static double? NewCos(double cos, TempDim dim, double value)
        {
            if (dim is null || !(value > Tolerance.Length))
            {
                return null;
            }

            double change = value - dim.Value;
            return dim.Segment == Above ? cos - change : cos + change;
        }

        /// <summary>
        /// Ký hiệu cos thò ra ngoài đầu <paramref name="end"/> của nét bao nhiêu (mm, ≥ 0): góc khung bao <paramref name="min"/> – <paramref name="max"/> của ký hiệu chiếu lên hướng ra
        /// ngoài của đầu đó, so với đầu nét.
        /// </summary>
        public static double Reach(Segment2 line, bool end, Vector2 min, Vector2 max)
        {
            Vector2 outward = LevelAxisMarks.Outward(line, end);
            Vector2 tip = end ? line.End : line.Start;
            double reach = 0;
            foreach (Vector2 corner in new[] { min, max, new Vector2(min.X, max.Y), new Vector2(max.X, min.Y) })
            {
                reach = Math.Max(reach, (corner - tip).Dot(outward));
            }

            return reach;
        }
    }
}
