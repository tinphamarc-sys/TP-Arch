using System;
using System.Collections.Generic;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Tư thế một bóng tên trục trên bản vẽ: tâm, góc xoay chữ, cỡ, hướng ra ngoài của đầu trục nó gắn. Người dùng dời / xoay / phóng bóng → bóng GIỮ chỗ đó (AGENTS mục 29, 37); lưới đổi
    /// về sau → bóng đi theo đầu trục mà vẫn giữ độ lệch người dùng đã đặt (<see cref="Follow"/>). Thuần — test <c>GridBubblePoseTests</c>.
    /// </summary>
    public readonly struct GridBubblePose
    {
        /// <param name="away">Tâm cách đầu trục bao xa; 0 = bóng sát đầu trục (<see cref="GridBubble.Reach"/>).</param>
        public GridBubblePose(Vector2 center, double rotation, double scale, double outward, double away = 0)
        {
            Center = center;
            Rotation = rotation;
            Scale = scale;
            Outward = outward;
            Away = away > 0 ? away : GridBubble.Reach(scale);
        }

        public Vector2 Center { get; }

        /// <summary>Góc xoay của block bóng (radian).</summary>
        public double Rotation { get; }

        /// <summary>Scale của block bóng (1/100 → 100).</summary>
        public double Scale { get; }

        /// <summary>Hướng ra ngoài tại đầu trục (radian) — độ lệch người dùng đặt xoay theo hướng này.</summary>
        public double Outward { get; }

        /// <summary>Tâm cách đầu trục bao xa: lưới khít nhau thì bóng bị đẩy ra xa hơn, có đường gãy nối (<see cref="LaidOutAxis.Leaders"/>).</summary>
        public double Away { get; }

        /// <summary>Đầu trục mà bóng này gắn.</summary>
        public Vector2 Tip => Center - (Angles.Direction(Outward) * Away);

        /// <summary>Đường gãy từ đầu trục tới mép bóng; bóng sát đầu trục → null.</summary>
        public Segment2? Leader
        {
            get
            {
                double length = Away - GridBubble.Reach(Scale);
                return length > Placed ? new Segment2(Tip, Tip + (Angles.Direction(Outward) * length)) : (Segment2?)null;
            }
        }

        /// <summary>Tư thế này nhưng tâm cách đầu trục ít nhất <paramref name="away"/>.</summary>
        public GridBubblePose Pushed(double away) => away > Away ? new GridBubblePose(Tip + (Angles.Direction(Outward) * away), Rotation, Scale, Outward, away) : this;

        /// <summary>Phép đưa đầu trục từ tư thế này tới <paramref name="after"/>: dời theo đầu trục, xoay theo hướng trục, co theo cỡ bóng.</summary>
        public PlanarMap To(GridBubblePose after) =>
            new PlanarMap(Tip, after.Tip, after.Outward - Outward, Scale > 0 && after.Scale > 0 ? after.Scale / Scale : 1);

        /// <summary>Chỗ lưới tự đặt cho bóng thứ <paramref name="index"/> của trục đã bố trí (<see cref="LaidOutAxis.Bubbles"/>).</summary>
        public static GridBubblePose Of(LaidOutAxis axis, int index, double scale)
        {
            if (axis is null)
            {
                throw new ArgumentNullException(nameof(axis));
            }

            bool atEnd = GridAxisObjects.BubbleTags(axis)[index] == GridAxisObjects.EndNameTag;
            return new GridBubblePose(axis.Bubbles[index], GridBubble.Rotation(axis.Curve.TangentAt(atEnd ? 1 : 0)), scale, GridBubbles.Outward(axis.Curve, atEnd).Angle,
                axis.Bubbles[index].DistanceTo(atEnd ? axis.Curve.End : axis.Curve.Start));
        }

        /// <summary>
        /// Như <see cref="Of(LaidOutAxis, int, double)"/> khi nét trục giữ hình người dùng sửa tay: bóng ở đầu THẬT của nét. Đầu nét còn nằm trên thân trục (nét bị BREAK / TRIM khoét) → bóng
        /// ở lại đầu trục theo lưới. Nét khép kín → theo lưới.
        /// </summary>
        /// <param name="reversed">Nét đi ngược chiều trục (<see cref="GridBubbles.Reversed"/>).</param>
        public static GridBubblePose Of(LaidOutAxis axis, int index, double scale, IReadOnlyList<BulgePoint>? line, bool closed, bool reversed)
        {
            GridBubblePose laid = Of(axis, index, scale);
            if (line is null || closed || line.Count < 2)
            {
                return laid;
            }

            bool atEnd = GridAxisObjects.BubbleTags(axis)[index] == GridAxisObjects.EndNameTag;
            GridBubblePose real = AtEnd(line, atEnd != reversed, scale, laid.Away);
            Vector2 tip = atEnd != reversed ? line[line.Count - 1].Point : line[0].Point;
            return axis.Curve.DistanceTo(tip) <= GridAxisLine.Tolerance ? laid : real;
        }

        /// <summary>Bóng ở đầu (<paramref name="end"/> = đầu cuối) của một nét, theo phương của nét ở đầu đó.</summary>
        /// <param name="away">Tâm cách đầu nét bao xa (lưới khít: bóng vẫn bị đẩy ra); 0 = sát đầu nét.</param>
        public static GridBubblePose AtEnd(IReadOnlyList<BulgePoint> line, bool end, double scale, double away = 0)
        {
            if (line is null || line.Count < 2)
            {
                throw new ArgumentException("Nét phải có ít nhất hai đỉnh.", nameof(line));
            }

            int i = end ? line.Count - 2 : 0;
            while (line[i].Point.DistanceTo(line[i + 1].Point) <= Tolerance.Length && (end ? i > 0 : i < line.Count - 2))
            {
                i += end ? -1 : 1; // đỉnh trùng nhau: lấy phương của đoạn kế
            }

            double chord = (line[i + 1].Point - line[i].Point).Angle, half = 2 * Math.Atan(line[i].Bulge); // nửa góc quét của cung
            double along = end ? chord + half : chord - half;
            Vector2 outward = Angles.Direction(along) * (end ? 1 : -1);
            Vector2 tip = end ? line[line.Count - 1].Point : line[0].Point;
            double reach = away > 0 ? away : GridBubble.Reach(scale);
            return new GridBubblePose(tip + (outward * reach), GridBubble.Rotation(outward), scale, outward.Angle, reach);
        }

        /// <summary>
        /// Bóng đang ở tư thế này, chỗ tool đặt đổi từ <paramref name="before"/> sang <paramref name="after"/> → tư thế mới: bóng chưa ai dời thì về đúng <paramref name="after"/>, bóng
        /// người dùng đã dời / xoay / phóng thì giữ nguyên chỗ so với ĐẦU TRỤC (xoay theo hướng trục, co theo tỷ lệ) — kể cả khi lưới giãn ra, tool thôi đẩy bóng ra xa.
        /// </summary>
        public GridBubblePose Follow(GridBubblePose before, GridBubblePose after)
        {
            PlanarMap end = before.To(after);
            return new GridBubblePose(Center.DistanceTo(before.Center) <= Placed ? after.Center : end.Apply(Center), Rotation + after.Rotation - before.Rotation, Scale * end.Factor, after.Outward,
                after.Away);
        }

        /// <summary>
        /// Bóng đi cùng CẢ lưới qua một phép dời / xoay / lật / phóng (người dùng sửa khối "Hệ trục" đang đóng): tâm, cỡ, góc theo đúng phép đó. Lật → tên trục không bị ngược gương mà vẫn đọc
        /// được (như MIRRTEXT 0): góc chữ quy về nửa vòng thuận.
        /// </summary>
        public GridBubblePose Through(PlanarMap map)
        {
            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            double rotation = map.Angle(Rotation);
            if (map.Mirrored)
            {
                rotation -= Math.Round(rotation / Math.PI) * Math.PI;
            }

            return new GridBubblePose(map.Apply(Center), rotation, Scale * map.Factor, map.Angle(Outward), Away * map.Factor);
        }

        /// <summary>Cùng chỗ, cùng góc, cùng cỡ (mm trên bản vẽ).</summary>
        public bool Same(GridBubblePose other, double tolerance = 1e-6) =>
            Center.DistanceTo(other.Center) <= tolerance && Math.Abs(Scale - other.Scale) * GridBubble.TickRadius <= tolerance
            && Math.Abs(Math.Sin((Rotation - other.Rotation) / 2)) * 2 * GridBubble.TickRadius * Math.Abs(Scale) <= tolerance;

        /// <summary>Lệch ít hơn chừng này (mm) = bóng còn ở đúng chỗ tool đặt.</summary>
        private const double Placed = 0.01;

        /// <summary>[x, y, góc, cỡ, hướng ra ngoài, cách đầu trục]; số cuối thiếu (ghi trước khi có trường này) → bóng sát đầu trục.</summary>
        public List<double> Pack() => new List<double>
        {
            Math.Round(Center.X, 6), Math.Round(Center.Y, 6), Math.Round(Rotation, 12), Math.Round(Scale, 9), Math.Round(Outward, 12), Math.Round(Away, 6),
        };

        public static GridBubblePose? Unpack(IReadOnlyList<double>? packed) =>
            packed is null || packed.Count < 5 || !(packed[3] > 0) ? (GridBubblePose?)null
                : new GridBubblePose(new Vector2(packed[0], packed[1]), packed[2], packed[3], packed[4], packed.Count > 5 ? packed[5] : 0);
    }
}
