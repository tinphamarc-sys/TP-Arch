using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Dim ảo khi chọn một trục (V4 06/12, spec docs/specs/ui/free-drawing.md câu 6 — như Revit): trục trong nhóm song song → dim tới trục TRƯỚC (chỉ số 0) và trục SAU (chỉ số 1),
    /// đặt giữa thân trục, toạ độ thật. Gõ số trên dim 0 = <see cref="GridAxisEdits.SetGap"/>, dim 1 = <see cref="GridAxisEdits.SetNextGap"/>. Trục quạt / cung / trục lẻ → không dim.
    /// Thuần — test <c>GridIndependenceTests</c>.
    /// </summary>
    public static class GridAxisDims
    {
        public const int Previous = 0;

        public const int Next = 1;

        /// <summary>Dim của trục phụ tới trục song song gần nhất (<see cref="TempDim.Target"/> = tên trục đó) — gõ số = <see cref="GridAxisEdits.SetDistance"/>.</summary>
        public const int Neighbor = 2;

        /// <summary>Sin góc lệch tối đa để coi hai trục là song song (~0,06°).</summary>
        private const double ParallelSine = 1e-3;

        /// <summary>Dim của trục <paramref name="axisId"/> trên lưới đã đặt; <see cref="TempDim.Segment"/> = <see cref="Previous"/> / <see cref="Next"/>.</summary>
        public static List<TempDim> For(PlacedGrid placed, string axisId, GridTolerances? tolerances = null)
        {
            var dims = new List<TempDim>();
            if (placed is null || string.IsNullOrEmpty(axisId))
            {
                return dims;
            }

            GridAxisDef? axis = placed.System.FindAxis(axisId);
            GridGroup? group = axis is null ? null : placed.System.FindGroup(axis.Group);
            if (group is null && axis?.Ref != null)
            {
                return ForOffset(placed, axisId, tolerances);
            }

            if (group is null || group.Kind != GridGroupKind.Parallel)
            {
                return dims;
            }

            List<GridAxisDef> members = placed.System.AxesOf(group.Id).ToList();
            int index = members.IndexOf(axis!);
            GridLayoutResult layout = placed.Layout(0, tolerances);
            LaidOutAxis? self = layout.Axis(axisId);
            if (self is null || self.Curve.IsArc)
            {
                return dims;
            }

            Vector2 at = self.Curve.PointAt(0.5);
            void Add(int other, int slot)
            {
                if (other < 0 || other >= members.Count || !(layout.Axis(members[other].Id) is LaidOutAxis target) || target.Curve.IsArc)
                {
                    return;
                }

                Vector2 d = target.CarrierDirection.Normalized();
                Vector2 foot = target.CarrierPoint + (d * (at - target.CarrierPoint).Dot(d));
                double value = (at - foot).Length;
                if (value > Tolerance.Length)
                {
                    dims.Add(new TempDim(TempDimKind.WallSide, at, foot, value, target.Name ?? string.Empty, slot));
                }
            }

            Add(index - 1, Previous);
            Add(index + 1, Next);
            return dims;
        }

        /// <summary>
        /// Trục phụ (cách trục gốc — "2a", 11/12): dim tới trục thẳng song song GẦN NHẤT mỗi bên (thường là trục gốc + trục kế), <see cref="TempDim.Segment"/> =
        /// <see cref="Neighbor"/>, <see cref="TempDim.Target"/> = tên trục kia. Gõ số = <see cref="GridAxisEdits.SetDistance"/> (trục phụ dời, trục kia đứng yên).
        /// </summary>
        private static List<TempDim> ForOffset(PlacedGrid placed, string axisId, GridTolerances? tolerances)
        {
            var dims = new List<TempDim>();
            GridLayoutResult layout = placed.Layout(0, tolerances);
            LaidOutAxis? self = layout.Axis(axisId);
            if (self is null || self.Curve.IsArc)
            {
                return dims;
            }

            Vector2 at = self.Curve.PointAt(0.5);
            Vector2 u = self.CarrierDirection.Normalized();
            Vector2 n = u.PerpendicularLeft();
            LaidOutAxis? left = null, right = null;
            double leftGap = double.MaxValue, rightGap = double.MaxValue;
            foreach (LaidOutAxis other in layout.Axes)
            {
                if (other.Id == axisId || other.Curve.IsArc || Math.Abs(Cross(other.CarrierDirection.Normalized(), u)) > ParallelSine)
                {
                    continue;
                }

                double s = (other.CarrierPoint - at).Dot(n);
                if (s > Tolerance.Length && s < leftGap)
                {
                    leftGap = s;
                    left = other;
                }
                else if (s < -Tolerance.Length && -s < rightGap)
                {
                    rightGap = -s;
                    right = other;
                }
            }

            foreach ((LaidOutAxis? other, double gap) in new[] { (left, leftGap), (right, rightGap) })
            {
                if (other != null)
                {
                    Vector2 d = other.CarrierDirection.Normalized();
                    Vector2 foot = other.CarrierPoint + (d * (at - other.CarrierPoint).Dot(d));
                    dims.Add(new TempDim(TempDimKind.WallSide, at, foot, gap, other.Name ?? string.Empty, Neighbor));
                }
            }

            return dims;
        }

        private static double Cross(Vector2 a, Vector2 b) => (a.X * b.Y) - (a.Y * b.X);
    }
}
