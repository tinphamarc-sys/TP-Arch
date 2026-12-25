using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Sections
{
    /// <summary>Điểm rê sau khi nắn; <see cref="Guide"/> = nét dóng khi đang thẳng hàng với thứ có sẵn.</summary>
    public readonly struct SectionSteer
    {
        public SectionSteer(Vector2 at, Segment2? guide = null)
        {
            At = at;
            Guide = guide;
        }

        public Vector2 At { get; }

        public Segment2? Guide { get; }
    }

    /// <summary>
    /// Nắn điểm RÊ TỰ DO khi vẽ trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md mục 3), trong tầm lệch của tay (vài điểm ảnh nên người dùng không thấy bị giằng):
    /// <list type="bullet">
    /// <item>mặt sàn gần ngang → ngang;</item>
    /// <item>tường, cột, dầm: mép hoặc tim thẳng hàng với dầm, cột, tường, trục có sẵn; vào giữa khoảng trống;</item>
    /// <item>khoảng cách, chiều dài ra số tròn theo độ phóng (dim tạm hiện đúng số sẽ vẽ).</item>
    /// </list>
    /// Điểm bắt vào nét (OSNAP) và số người dùng gõ thì bên gọi KHÔNG đưa vào đây — giữ đúng tuyệt đối (AGENTS.md mục 37).
    /// </summary>
    public static class SectionSteering
    {
        /// <summary>Tay lệch chừng này điểm ảnh thì coi như trúng.</summary>
        public const double HandPixels = 6;

        /// <summary>Chỉ dóng với thứ trong tầm một tầng trên / dưới (khỏi bắt vào hình khác xếp cùng cột).</summary>
        private const double Storey = 4500;

        private const double MinPlain = 300;

        private static readonly double[] Steps = { 1, 5, 10, 50, 100, 500 };

        /// <summary>Bước làm tròn: số tròn nhỏ nhất không dưới một điểm ảnh — phóng gần thì mịn, phóng xa thì thô.</summary>
        public static double StepFor(double pixel)
        {
            foreach (double step in Steps)
            {
                if (step >= pixel * 0.999)
                {
                    return step;
                }
            }

            return Steps[Steps.Length - 1];
        }

        /// <param name="pixel">Một điểm ảnh = bao nhiêu mm ở khung nhìn đang xem.</param>
        public static SectionSteer Steer(SectionPart part, SectionDrawOptions options, IReadOnlyList<Vector2> clicks, Vector2 cursor, SectionScene scene, double pixel)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (scene is null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            clicks ??= Array.Empty<Vector2>();
            double near = pixel * HandPixels, step = StepFor(pixel);
            switch (SectionPlacer.GestureOf(part))
            {
                case SectionGesture.Path:
                    return new SectionSteer(clicks.Count == 0 ? cursor : RoundLength(clicks[clicks.Count - 1], Level(clicks[clicks.Count - 1], cursor, near), step));
                case SectionGesture.Run:
                    if (Beside(scene, cursor, near) is SectionEdge face)
                    {
                        return new SectionSteer(new Vector2(face.Line.Start.X, cursor.Y), Guide(face, cursor.Y, cursor.Y));
                    }

                    return new SectionSteer(clicks.Count == 0 ? cursor : new Vector2(clicks[0].X + Round(cursor.X - clicks[0].X, step), cursor.Y));
                default:
                    return Place(part, options, clicks, cursor, scene, near, step);
            }
        }

        /// <summary>Điểm lệch dưới <paramref name="near"/> khỏi phương ngang / đứng → đúng ngang / đứng.</summary>
        public static Vector2 Level(Vector2 from, Vector2 point, double near)
        {
            double dx = Math.Abs(point.X - from.X), dy = Math.Abs(point.Y - from.Y);
            if (Math.Min(dx, dy) > near || Math.Max(dx, dy) < near * 3)
            {
                return point;
            }

            return dx >= dy ? new Vector2(point.X, from.Y) : new Vector2(from.X, point.Y);
        }

        /// <summary>
        /// Người dùng GÕ một chiều dài lúc hình rê đã được nắn ngang: AutoCAD trả điểm theo hướng con trỏ thật (chếch chút xíu) → lấy đúng hướng đang thấy, đúng chiều dài đã gõ. Gõ toạ độ hoặc góc thì giữ
        /// nguyên điểm.
        /// </summary>
        /// <param name="shown">Đầu hình rê ngay trước khi gõ.</param>
        public static Vector2 TypedLength(Vector2 from, Vector2 point, Vector2 shown)
        {
            double distance = from.DistanceTo(point), angle = Math.Atan2(point.Y - from.Y, point.X - from.X) * 180 / Math.PI;
            if (distance < 1 || from.DistanceTo(shown) < 1 || !IsRound(distance, 1) || IsRound(angle, 2) || (IsRound(point.X, 1) && IsRound(point.Y, 1)))
            {
                return point;
            }

            Vector2 way = (shown - from).Normalized();
            return way.Dot((point - from).Normalized()) > 0.99 ? from + (way * distance) : point;
        }

        internal static bool IsRound(double value, int digits) => Math.Abs(value - Math.Round(value, digits)) < 1e-6;

        private static SectionSteer Place(SectionPart part, SectionDrawOptions options, IReadOnlyList<Vector2> clicks, Vector2 cursor, SectionScene scene, double near, double step)
        {
            if (!(SectionPlacer.Build(part, options, clicks, cursor, scene) is SectionDraft draft))
            {
                return new SectionSteer(cursor);
            }

            if (draft.Loose && draft.Floor is double floor)
            {
                cursor = new Vector2(cursor.X, floor + Round(cursor.Y - floor, step)); // đáy ô đang theo con trỏ: cao đáy ra số tròn
            }

            if (part.IsCeiling && clicks.Count > 0)
            {
                return new SectionSteer(new Vector2(clicks[0].X + Round(cursor.X - clicks[0].X, step), cursor.Y)); // trần bấm hai đầu: chiều dài ra số tròn
            }

            if (draft.InWall || (part.IsCeiling && draft.Piece is null))
            {
                return new SectionSteer(cursor); // bề ngang theo tường, không có gì để dóng
            }

            double x0 = draft.Outline.Min(p => p.X), x1 = draft.Outline.Max(p => p.X), y0 = draft.Outline.Min(p => p.Y), y1 = draft.Outline.Max(p => p.Y);
            if (draft.Piece is (Vector2 from, Vector2 to))
            {
                (x0, x1, y0, y1) = (Math.Min(from.X, to.X), Math.Max(from.X, to.X), from.Y, from.Y);
                cursor = new Vector2((x0 + x1) / 2, cursor.Y); // khe sát tường bị chặn lại: nắn từ chỗ khe đang nằm
            }

            double middle = (x0 + x1) / 2;
            double best = double.MaxValue;
            Segment2? guide = null;

            void Take(double line, double x, Vector2 a, Vector2 b)
            {
                double shift = x - line, low = Math.Min(a.Y, b.Y), high = Math.Max(a.Y, b.Y);
                if (Math.Abs(shift) <= near && Math.Abs(shift) < Math.Abs(best) - 1e-6 && low <= y1 + Storey && high >= y0 - Storey)
                {
                    best = shift;
                    guide = new Segment2(new Vector2(x, Math.Min(low, y0)), new Vector2(x, Math.Max(high, y1)));
                }
            }

            foreach (SectionMiddle axis in scene.Middles(middle - near, middle + near))
            {
                Take(middle, axis.X, new Vector2(axis.X, axis.Y0), new Vector2(axis.X, axis.Y1));
            }

            foreach (SectionEdge edge in scene.Uprights(x0 - near, x1 + near))
            {
                double x = edge.Line.Start.X;
                if (edge.IsOpen)
                {
                    Take(middle, x, edge.Line.Start, edge.Line.End); // trục, tim vẽ bằng một nét
                }

                if (edge.Kind.Length > 0 || edge.Line.Length >= MinPlain)
                {
                    Take(x0, x, edge.Line.Start, edge.Line.End);
                    Take(x1, x, edge.Line.Start, edge.Line.End);
                }
            }

            if (guide != null)
            {
                return new SectionSteer(new Vector2(cursor.X + best, cursor.Y), guide);
            }

            double? left = draft.Dims.FirstOrDefault(d => d.Key == SectionDim.Left)?.Value, right = draft.Dims.FirstOrDefault(d => d.Key == SectionDim.Right)?.Value;
            if (left is double l && right is double r && Math.Abs(r - l) / 2 <= near)
            {
                return new SectionSteer(new Vector2(cursor.X + ((r - l) / 2), cursor.Y)); // giữa khoảng trống
            }

            if (left is null && right is null)
            {
                return new SectionSteer(cursor);
            }

            bool byLeft = left <= (right ?? double.MaxValue);
            double gap = byLeft ? left!.Value : right!.Value, change = Round(gap, step) - gap;
            return new SectionSteer(new Vector2(cursor.X + (byLeft ? change : -change), cursor.Y));
        }

        /// <summary>Mặt đứng có sẵn sát con trỏ (đầu dầm chạm mặt cột, mép mảng tường chạm mép tường).</summary>
        private static SectionEdge? Beside(SectionScene scene, Vector2 cursor, double near) =>
            scene.Uprights(cursor.X - near, cursor.X + near)
                .Where(e => (e.Kind.Length > 0 || e.IsOpen || e.Line.Length >= MinPlain) && Math.Min(e.Line.Start.Y, e.Line.End.Y) <= cursor.Y + near && Math.Max(e.Line.Start.Y, e.Line.End.Y) >= cursor.Y - near
                    && Math.Abs(e.Line.Start.X - cursor.X) <= near)
                .OrderBy(e => Math.Abs(e.Line.Start.X - cursor.X)).FirstOrDefault();

        private static Segment2 Guide(SectionEdge edge, double y0, double y1) =>
            new Segment2(
                new Vector2(edge.Line.Start.X, Math.Min(Math.Min(edge.Line.Start.Y, edge.Line.End.Y), y0)),
                new Vector2(edge.Line.Start.X, Math.Max(Math.Max(edge.Line.Start.Y, edge.Line.End.Y), y1)));

        private static Vector2 RoundLength(Vector2 from, Vector2 point, double step)
        {
            double length = from.DistanceTo(point), rounded = Round(length, step);
            return length < 1 || rounded < 1 ? point : from + ((point - from) * (rounded / length));
        }

        private static double Round(double value, double step) => Math.Round(value / step, MidpointRounding.AwayFromZero) * step;
    }
}
