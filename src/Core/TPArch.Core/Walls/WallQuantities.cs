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
        private WallQuantities(
            double length, double faceDelta, IReadOnlyList<double> segmentLengths, double thickness, double height, WallFinishes finishes, IReadOnlyList<WallOpening> openings)
        {
            Length = length;
            LeftFaceLength = Math.Max(length - faceDelta, 0);
            RightFaceLength = Math.Max(length + faceDelta, 0);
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
            LeftFinishArea = FaceArea(finishes.Left, LeftFaceLength, height) - leftOpenings;
            RightFinishArea = FaceArea(finishes.Right, RightFaceLength, height) - rightOpenings;
            TopFinishArea = finishes.Top.IsApplied ? length * thickness : 0;
            BottomFinishArea = finishes.Bottom.IsApplied ? length * thickness : 0;

            // Cạnh cửa (má cửa) chỉ trát khi tường có trát mặt đứng (quy tắc video 2: + 2 × (B + H) × dày).
            RevealFinishArea = finishes.Left.IsApplied || finishes.Right.IsApplied ? reveal : 0;
        }

        /// <summary>L = chiều dài nét tim (mm), đã tính chỗ nối với tường khác.</summary>
        public double Length { get; }

        /// <summary>Chiều dài từng đoạn của nét tim (để Excel liệt kê từng đoạn ở P4); đoạn cung = một đoạn, dài theo cung thật (G5).</summary>
        public IReadOnlyList<double> SegmentLengths { get; }

        /// <summary>
        /// Chiều dài tính trát mặt trái: tường thẳng = L (quy tắc video 2); đoạn cung (G5) mặt ngoài cung dài hơn, mặt trong ngắn hơn
        /// (góc quét × nửa bề dày) — khớp tính tay "dài cung × cao" của từng mặt.
        /// </summary>
        public double LeftFaceLength { get; }

        public double RightFaceLength { get; }

        public double Thickness { get; }

        public double Height { get; }

        /// <summary>Xây = L × t × H − phần ô cửa (mm³).</summary>
        public double MasonryVolume { get; }

        public int OpeningCount { get; }

        /// <summary>Thể tích ô cửa đã trừ khỏi xây (mm³).</summary>
        public double OpeningVolume { get; }

        /// <summary>Trát cạnh cửa (má cửa) = Σ 2 × (B + phần cao trong tường) × dày (mm²).</summary>
        public double RevealFinishArea { get; }

        /// <summary>Trát mặt trái = L mặt trái × Hf (mm²); tường thẳng L mặt trái = L.</summary>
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
            if (wall.IsFree)
            {
                // Tường vùng tự do: khối lượng theo DIỆN TÍCH THẬT của đường bao (bề dày tương đương = diện tích ÷ dài trục), không trát.
                double length = segments.Sum();
                double equivalent = length > Tolerance.Length ? shape.PlanArea / length : wall.Thickness;
                return new WallQuantities(length, 0, segments, equivalent, wall.Height, new WallFinishes(), wall.Openings);
            }

            if (!WallPath.HasArcs(wall))
            {
                return new WallQuantities(JoinedLength(wall, segments.Sum()), 0, segments, wall.Thickness, wall.Height, wall.Finishes, wall.Openings);
            }

            // Đoạn cung (G5): mỗi cung một đoạn, dài theo công thức cung thật = góc quét × bán kính tại tim (thay cho tổng dây cung).
            List<WallArc> arcs = WallPath.Arcs(wall);
            List<Segment2> path = Polyline2.Segments(Polyline2.RemoveDuplicates(wall.Points, wall.Closed), wall.Closed);
            var grouped = new List<double>();
            List<(int First, int Last, int Source)> groups = WallPath.SegmentGroups(wall);
            foreach ((int first, int last, int source) in groups)
            {
                double length = 0;
                for (int k = first; k <= last && k < segments.Count; k++)
                {
                    length += segments[k];
                }

                if (arcs.FirstOrDefault(a => a.Segment == source) is WallArc arc)
                {
                    // Dây cung của nét tim ≈ dây cung đường vẽ × (bán kính tim / bán kính vẽ); bỏ phần đó, thay bằng cung thật.
                    double chords = 0;
                    for (int k = first; k <= last && k < path.Count; k++)
                    {
                        chords += path[k].Length;
                    }

                    length += arc.LengthAt(wall.CenterOffset) - (chords * arc.RadiusAt(wall.CenterOffset) / arc.Radius);

                    // Đầu tường hở nằm trên cung: nét tim bắt đầu vuông góc dây cung đầu (lệch khỏi phương bán kính nửa góc dây cung) → bù lại.
                    if (!wall.Closed)
                    {
                        foreach (int k in new[] { first, last }.Where(k => (k == 0 || k == path.Count - 1) && k < path.Count).Distinct())
                        {
                            double half = Math.Asin(Math.Min(1, path[k].Length / (2 * arc.Radius)));
                            length += -arc.Turn * wall.CenterOffset * Math.Sin(half);
                        }
                    }
                }

                grouped.Add(length);
            }

            // Mặt trái dời +t/2 so với tim: trên cung quay trái (tâm bên trái) mặt trái ở phía trong → ngắn đi góc quét × t/2.
            double faceDelta = arcs.Sum(a => a.Sweep) * (wall.Thickness / 2);
            return new WallQuantities(JoinedLength(wall, grouped.Sum()), faceDelta, grouped, wall.Thickness, wall.Height, wall.Finishes, wall.Openings);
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
