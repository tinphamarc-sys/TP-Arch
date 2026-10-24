using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Khối lượng một tường, đã trừ lỗ mở / cửa (chưa trừ cột — P3/P4). Specs: wall-finish.md, opening.md
    /// Giá trị nội bộ theo mm; dùng <see cref="ToCubicMeters"/> / <see cref="ToSquareMeters"/> khi hiển thị.
    /// </summary>
    public sealed class WallQuantities
    {
        private WallQuantities(double length, IReadOnlyList<double> segmentLengths, double thickness, double height, WallFinishes finishes, IReadOnlyList<WallOpening> openings)
        {
            Length = length;
            SegmentLengths = segmentLengths;
            Thickness = thickness;
            Height = height;

            double openingVolume = 0;
            double leftOpenings = 0;
            double rightOpenings = 0;
            double reveal = 0;
            foreach (WallOpening o in openings)
            {
                double inWall = Overlap(o.SillHeight, o.SillHeight + o.Height, 0, height);
                openingVolume += o.Width * inWall * thickness;
                leftOpenings += o.Width * Overlap(o.SillHeight, o.SillHeight + o.Height, 0, FinishHeight(finishes.Left, height));
                rightOpenings += o.Width * Overlap(o.SillHeight, o.SillHeight + o.Height, 0, FinishHeight(finishes.Right, height));
                reveal += 2 * (o.Width + inWall) * thickness;
            }

            OpeningCount = openings.Count;
            OpeningVolume = openingVolume;
            MasonryVolume = (length * thickness * height) - openingVolume;
            LeftFinishArea = FaceArea(finishes.Left, length, height) - leftOpenings;
            RightFinishArea = FaceArea(finishes.Right, length, height) - rightOpenings;
            TopFinishArea = finishes.Top.IsApplied ? length * thickness : 0;
            BottomFinishArea = finishes.Bottom.IsApplied ? length * thickness : 0;

            // Cạnh cửa (má cửa) chỉ trát khi tường có trát mặt đứng (quy tắc video 2: + 2 × (B + H) × dày).
            RevealFinishArea = finishes.Left.IsApplied || finishes.Right.IsApplied ? reveal : 0;
        }

        /// <summary>L = chiều dài nét tim (mm), đã tính chỗ nối với tường khác.</summary>
        public double Length { get; }

        /// <summary>Chiều dài từng đoạn của nét tim (để Excel liệt kê từng đoạn ở P4).</summary>
        public IReadOnlyList<double> SegmentLengths { get; }

        public double Thickness { get; }

        public double Height { get; }

        /// <summary>Xây = L × t × H − phần ô cửa (mm³).</summary>
        public double MasonryVolume { get; }

        public int OpeningCount { get; }

        /// <summary>Thể tích ô cửa đã trừ khỏi xây (mm³).</summary>
        public double OpeningVolume { get; }

        /// <summary>Trát cạnh cửa (má cửa) = Σ 2 × (B + phần cao trong tường) × dày (mm²).</summary>
        public double RevealFinishArea { get; }

        /// <summary>Trát mặt trái = L × Hf (mm²).</summary>
        public double LeftFinishArea { get; }

        public double RightFinishArea { get; }

        /// <summary>Trát đỉnh tường = L × t (mm²).</summary>
        public double TopFinishArea { get; }

        public double BottomFinishArea { get; }

        public double TotalFinishArea => LeftFinishArea + RightFinishArea + TopFinishArea + BottomFinishArea + RevealFinishArea;

        public static WallQuantities Compute(Wall wall)
        {
            WallShape shape = WallGeometry.Compute(wall);
            List<double> segments = Polyline2.Segments(shape.Axis, shape.Closed).Select(s => s.Length).ToList();
            return new WallQuantities(JoinedLength(wall, segments.Sum()), segments, wall.Thickness, wall.Height, wall.Finishes, wall.Openings);
        }

        /// <summary>
        /// L sau khi nối (spec wall-joins.md): tim kéo / cắt ở hai đầu theo chỗ nối, trừ phần chồng ở giao X (tường phụ).
        /// Trát mặt đứng vẫn = L × cao (quy tắc video 2), không trừ chỗ tường khác chạm vào.
        /// </summary>
        private static double JoinedLength(Wall wall, double axisLength)
        {
            if (wall.NoJoin || wall.Joins is null || wall.Joins.IsEmpty)
            {
                return axisLength;
            }

            var layout = new WallLayout(wall);
            double length = axisLength;
            if (!wall.Closed)
            {
                length += -layout.StartStation(layout.Center, false) + (layout.EndStation(layout.Center, false) - layout.Frame.Total);
            }

            length -= wall.Joins.HatchGaps.Sum(g => Math.Max(g.MeanLength, 0));
            return Math.Max(length, 0);
        }

        /// <summary>Chiều cao trát một mặt đứng: "Hết" → H; ngược lại min(cao trát, H).</summary>
        public static double FinishHeight(WallFinish finish, double wallHeight)
        {
            if (!finish.IsApplied)
            {
                return 0;
            }

            return finish.FullHeight ? wallHeight : Math.Min(Math.Max(finish.Height, 0), wallHeight);
        }

        public static double ToCubicMeters(double cubicMillimeters) => cubicMillimeters / 1e9;

        public static double ToSquareMeters(double squareMillimeters) => squareMillimeters / 1e6;

        public static double ToMeters(double millimeters) => millimeters / 1e3;

        private static double FaceArea(WallFinish finish, double length, double height) => length * FinishHeight(finish, height);

        /// <summary>Độ dài phần chung của hai khoảng [a0, a1] và [b0, b1] (0 nếu không giao).</summary>
        private static double Overlap(double a0, double a1, double b0, double b1) => Math.Max(0, Math.Min(a1, b1) - Math.Max(a0, b0));
    }
}
