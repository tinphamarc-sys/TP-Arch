using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>Một đầu trục: mã trục + đầu nào (false = đầu đầu) + điểm (toạ độ của bố trí đã tính).</summary>
    public sealed class GridEndRef
    {
        public GridEndRef(string axisId, bool end, Vector2 point)
        {
            AxisId = axisId;
            End = end;
            Point = point;
        }

        public string AxisId { get; }

        public bool End { get; }

        public Vector2 Point { get; }
    }

    /// <summary>
    /// Gióng đầu trục như Revit (người dùng chốt 26/11, spec grid-v2 "Gióng đầu trục"): kéo grip ĐẦU một trục → các trục song song (thẳng) / đồng tâm (cung) có đầu
    /// đang THẲNG HÀNG với đầu đó (cùng một đường gióng vuông góc phương trục / cùng một tia từ tâm) chạy theo về đường gióng mới. Đầu bỏ khóa
    /// (<see cref="GridAxisDef.StartFree"/> / <see cref="GridAxisDef.EndFree"/>) kéo riêng và không bị kéo theo. Trục quạt (không song song) không gióng. Toạ độ lưới.
    /// </summary>
    public static class GridEndAlignment
    {
        /// <summary>Sai số "thẳng hàng" (mm).</summary>
        public const double Tolerance = 0.5;

        /// <summary>Sai số "song song" (sin góc lệch): trục nhập từ nét CAD lệch cỡ 1e-7 vẫn gióng; 1e-6 ≈ 0,06 mm trên 60 m.</summary>
        public const double ParallelSine = 1e-6;

        /// <summary>Các đầu (của trục KHÁC) đang thẳng hàng với đầu <paramref name="end"/> của trục <paramref name="axisId"/>, cả hai cùng còn khóa gióng.</summary>
        public static List<GridEndRef> Aligned(GridLayoutResult layout, string axisId, bool end)
        {
            var result = new List<GridEndRef>();
            LaidOutAxis? axis = layout?.Axis(axisId);
            if (axis is null || axis.Definition.IsFree(end))
            {
                return result;
            }

            Vector2 at = end ? axis.Curve.End : axis.Curve.Start;
            foreach (LaidOutAxis other in layout!.Axes)
            {
                if (other.Id == axis.Id || !Comparable(axis, other))
                {
                    continue;
                }

                foreach (bool side in new[] { false, true })
                {
                    Vector2 point = side ? other.Curve.End : other.Curve.Start;
                    if (!other.Definition.IsFree(side) && OnSameGuide(axis, at, other, point))
                    {
                        result.Add(new GridEndRef(other.Id, side, point));
                        break;
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Kéo grip đầu trục tới <paramref name="to"/> (toạ độ lưới): đầu đó đặt tay tại hình chiếu lên đường chứa (<see cref="GridAxisEdits.MoveEnd"/>); đầu còn khóa
        /// gióng → mọi đầu thẳng hàng (<see cref="Aligned"/>) về cùng đường gióng mới.
        /// </summary>
        public static GridTableResult MoveEnd(GridSystem source, string axisId, bool end, Vector2 to, GridLayoutOptions? options = null)
        {
            GridLayoutResult layout = GridLayout.Compute(source, options);
            LaidOutAxis? axis = layout.Axis(axisId);
            if (axis is null)
            {
                return GridAxisEdits.MoveEnd(source, axisId, end, to, options); // báo "Không còn trục này."
            }

            List<GridEndRef> followers = Aligned(layout, axisId, end);
            var steps = new List<Func<GridSystem, GridTableResult>> { current => GridAxisEdits.MoveEnd(current, axisId, end, to, options) };
            Vector2 moved = Project(axis, to);
            foreach (GridEndRef follower in followers)
            {
                LaidOutAxis other = layout.Axis(follower.AxisId)!;
                Vector2 target = Target(axis, moved, other);
                steps.Add(current => GridAxisEdits.MoveEnd(current, follower.AxisId, follower.End, target, options));
            }

            return GridAxisEdits.Chain(source, steps);
        }

        /// <summary>
        /// Đường gióng (nét đứt ảo) qua đầu <paramref name="end"/> của trục và mọi đầu thẳng hàng với nó: đoạn thẳng nối hai đầu xa nhau nhất; không có đầu nào thẳng hàng /
        /// đầu đã bỏ khóa → null.
        /// </summary>
        public static Segment2? Guide(GridLayoutResult layout, string axisId, bool end)
        {
            LaidOutAxis? axis = layout?.Axis(axisId);
            List<GridEndRef> aligned = axis is null ? new List<GridEndRef>() : Aligned(layout!, axisId, end);
            if (axis is null || aligned.Count == 0)
            {
                return null;
            }

            Vector2 at = end ? axis.Curve.End : axis.Curve.Start;
            Vector2 along = axis.Curve.IsArc ? (at - axis.Curve.Center).Normalized() : axis.CarrierDirection.PerpendicularLeft().Normalized();
            List<Vector2> points = aligned.Select(a => a.Point).Concat(new[] { at }).OrderBy(p => (p - at).Dot(along)).ToList();
            return new Segment2(points[0], points[points.Count - 1]);
        }

        /// <summary>Hai đường gióng (đầu đầu, đầu cuối) của trục — bỏ đường không có.</summary>
        public static List<Segment2> Guides(GridLayoutResult layout, string axisId) =>
            new[] { Guide(layout, axisId, false), Guide(layout, axisId, true) }.Where(g => g.HasValue).Select(g => g!.Value).ToList();

        /// <summary>
        /// Khóa / bỏ khóa gióng một đầu (mini panel trục). KHÓA LẠI (người dùng 06/12: "trước đó bỏ khóa gióng nhưng bây giờ muốn gióng trục này lại và khóa gióng lại") →
        /// đầu đó về đường gióng GẦN NHẤT của các đầu cùng phía còn khóa (<see cref="Realign"/>) rồi mới khóa, để từ nay chạy theo cả hàng.
        /// </summary>
        public static GridTableResult SetFree(GridSystem source, string axisId, bool end, bool free, GridLayoutOptions? options = null)
        {
            GridTableResult flagged = SetFlag(source, axisId, end, free, options);
            if (free || !flagged.Ok)
            {
                return flagged;
            }

            GridTableResult aligned = Realign(flagged.System, axisId, end, options);
            return aligned.Ok ? aligned : flagged;
        }

        /// <summary>
        /// Đưa đầu <paramref name="end"/> của trục về đường gióng gần nhất của các đầu CÙNG PHÍA (trục song song / cung đồng tâm, đầu còn khóa). Cả hàng đó đều tự động → đầu
        /// này về tự động (đổi lưới vẫn thẳng hàng); có đầu đặt tay → đặt tay đúng đường gióng. Đã thẳng hàng / không có hàng nào → giữ nguyên.
        /// </summary>
        public static GridTableResult Realign(GridSystem source, string axisId, bool end, GridLayoutOptions? options = null)
        {
            var none = new GridTableResult(source);
            GridLayoutResult layout = GridLayout.Compute(source, options);
            LaidOutAxis? axis = layout.Axis(axisId);
            if (axis is null)
            {
                none.Errors.Add("Không còn trục này.");
                return none;
            }

            Vector2 at = end ? axis.Curve.End : axis.Curve.Start;
            Vector2 outward = GridBubbles.Outward(axis.Curve, end);
            var targets = new List<(Vector2 Point, bool Auto)>();
            foreach (LaidOutAxis other in layout.Axes)
            {
                if (other.Id == axis.Id || !Comparable(axis, other))
                {
                    continue;
                }

                bool side = axis.Curve.IsArc ? end : GridBubbles.Outward(other.Curve, true).Dot(outward) > 0;
                if (other.Definition.IsFree(side))
                {
                    continue;
                }

                Vector2 point = side ? other.Curve.End : other.Curve.Start;
                bool auto = !(side ? other.Definition.EndManual : other.Definition.StartManual);
                targets.Add((Target(other, point, axis), auto));
            }

            if (targets.Count == 0 || targets.Any(t => t.Point.DistanceTo(at) <= Tolerance))
            {
                return Commit(source);
            }

            Vector2 chosen = targets.OrderBy(t => t.Point.DistanceTo(at)).First().Point;
            bool allAuto = targets.Where(t => t.Point.DistanceTo(chosen) <= Tolerance).All(t => t.Auto);
            if (allAuto)
            {
                GridSystem system = source.Clone();
                GridAxisDef def = system.FindAxis(axisId)!;
                if (end)
                {
                    def.EndMode = GridAxisDef.AutoMode;
                    def.End = 0;
                }
                else
                {
                    def.StartMode = GridAxisDef.AutoMode;
                    def.Start = 0;
                }

                LaidOutAxis? auto = GridLayout.Compute(system, options).Axis(axisId);
                if (auto != null && (end ? auto.Curve.End : auto.Curve.Start).DistanceTo(chosen) <= Tolerance)
                {
                    return GridTable.Commit(source, system, new GridTableResult(source), options);
                }
            }

            return GridAxisEdits.MoveEnd(source, axisId, end, chosen, options);
        }

        private static GridTableResult Commit(GridSystem source) => GridAxisEdits.Chain(source, Array.Empty<Func<GridSystem, GridTableResult>>());

        private static GridTableResult SetFlag(GridSystem source, string axisId, bool end, bool free, GridLayoutOptions? options)
        {
            var result = new GridTableResult(source);
            GridSystem system = source.Clone();
            GridAxisDef? axis = system.FindAxis(axisId);
            if (axis is null)
            {
                result.Errors.Add("Không còn trục này.");
                return result;
            }

            if (end)
            {
                axis.EndFree = free;
            }
            else
            {
                axis.StartFree = free;
            }

            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>Cùng loại gióng được: hai trục thẳng song song (cùng / ngược chiều) hoặc hai cung cùng tâm.</summary>
        private static bool Comparable(LaidOutAxis a, LaidOutAxis b)
        {
            if (a.Curve.IsArc != b.Curve.IsArc)
            {
                return false;
            }

            return a.Curve.IsArc
                ? a.Curve.Center.DistanceTo(b.Curve.Center) <= Tolerance
                : Math.Abs(a.CarrierDirection.Normalized().Cross(b.CarrierDirection.Normalized())) < ParallelSine;
        }

        /// <summary>Đầu <paramref name="point"/> của trục <paramref name="other"/> nằm trên đường gióng qua <paramref name="at"/> của trục <paramref name="axis"/>.</summary>
        private static bool OnSameGuide(LaidOutAxis axis, Vector2 at, LaidOutAxis other, Vector2 point)
        {
            if (axis.Curve.IsArc)
            {
                Vector2 ray = (at - axis.Curve.Center).Normalized();
                Vector2 to = point - other.Curve.Center;
                return to.Dot(ray) > 0 && Math.Abs(ray.Cross(to)) <= Tolerance;
            }

            Vector2 d = axis.CarrierDirection.Normalized();
            return Math.Abs((point - at).Dot(d)) <= Tolerance;
        }

        /// <summary>Hình chiếu của <paramref name="to"/> lên đường chứa trục (cung: điểm trên cung theo góc).</summary>
        private static Vector2 Project(LaidOutAxis axis, Vector2 to)
        {
            if (axis.Curve.IsArc)
            {
                return axis.Curve.Center + (Angles.Direction((to - axis.Curve.Center).Angle) * axis.Curve.Radius);
            }

            Vector2 d = axis.CarrierDirection.Normalized();
            return axis.CarrierPoint + (d * (to - axis.CarrierPoint).Dot(d));
        }

        /// <summary>Điểm trên đường chứa trục <paramref name="other"/> nằm trên đường gióng mới qua <paramref name="moved"/>.</summary>
        private static Vector2 Target(LaidOutAxis axis, Vector2 moved, LaidOutAxis other)
        {
            if (axis.Curve.IsArc)
            {
                return other.Curve.Center + (Angles.Direction((moved - axis.Curve.Center).Angle) * other.Curve.Radius);
            }

            Vector2 d = axis.CarrierDirection.Normalized();
            Vector2 e = other.CarrierDirection.Normalized();
            double t = (moved - other.CarrierPoint).Dot(d) / e.Dot(d); // e = ±d
            return other.CarrierPoint + (e * t);
        }
    }
}
