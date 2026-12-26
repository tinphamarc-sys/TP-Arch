using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Cả hệ lưới lật hoặc phóng (người dùng MIRROR / SCALE cả lưới — AGENTS mục 29, 37: nhận hình mới, không trả về). Chỗ đặt lưới chỉ có gốc + góc nên lật, phóng phải đổi chính
    /// hệ lưới: <see cref="Mirrored"/> soi qua trục X của lưới (y → −y), <see cref="Scaled"/> nhân mọi kích thước quanh gốc lưới. Mã trục, tên, nhóm, quan hệ gắn giữ nguyên. Thuần —
    /// test <c>GridReshapeTests</c>.
    /// </summary>
    public static class GridReshape
    {
        /// <summary>Hai đầu trục lệch dưới mức này (mm) coi là đúng chỗ.</summary>
        private const double Close = 0.01;

        /// <summary>Hệ lưới soi gương qua trục X của nó: hình của kết quả = hình cũ với y đổi dấu.</summary>
        public static GridSystem Mirrored(GridSystem source, GridLayoutOptions? options = null)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            GridLayoutResult drawn = GridLayout.Compute(source, options);
            Dictionary<string, Curve2> before = drawn.Axes.ToDictionary(a => a.Id, a => a.Curve, StringComparer.Ordinal);
            bool Round(GridAxisDef axis) => before.TryGetValue(axis.Id, out Curve2? curve)
                ? curve.IsArc
                : axis.Arc != null || source.FindGroup(axis.Group)?.Kind == GridGroupKind.Concentric;

            GridSystem result = source.Clone();
            foreach (GridGroup group in result.Groups)
            {
                Flip(group.Anchor);
                switch (group.Kind)
                {
                    case GridGroupKind.Radial:
                        // Bước góc luôn ngược chiều kim đồng hồ → trục cuối thành trục đầu.
                        group.StartAngle = -(group.StartAngle + group.Steps.Sum());
                        group.Steps.Reverse();
                        ReverseMembers(result, group.Id);
                        break;
                    case GridGroupKind.Concentric:
                        (group.A0, group.A1) = (-group.A1, -group.A0);
                        break;
                    default:
                        group.Angle = -group.Angle;
                        group.Side = group.StacksRight ? GridGroup.LeftSide : GridGroup.RightSide;
                        break;
                }
            }

            foreach (GridAxisDef axis in result.Axes)
            {
                Flip(axis.Pivot);
                axis.Angle = -axis.Angle;
                bool round = Round(axis);
                if (axis.Ref != null && !round)
                {
                    axis.Offset = -axis.Offset; // bên trái thành bên phải; cung thì khoảng tính theo bán kính, không đổi
                }

                if (axis.Line != null && axis.Line.Count == 4)
                {
                    axis.Line = new List<double> { axis.Line[0], -axis.Line[1], axis.Line[2], -axis.Line[3] };
                }

                if (axis.Arc != null && axis.Arc.Count == 5)
                {
                    axis.Arc = new List<double> { axis.Arc[0], -axis.Arc[1], axis.Arc[2], -axis.Arc[4], -axis.Arc[3] };
                }

                if (round)
                {
                    SwapEnds(axis); // cung vẫn đi ngược chiều kim đồng hồ → đầu đầu và đầu cuối đổi chỗ
                }
            }

            foreach (GridBubbleSide side in result.BubbleSides ?? new List<GridBubbleSide>())
            {
                if (side.Group is null)
                {
                    side.Direction = -side.Direction;
                }
                else if (result.FindGroup(side.Group)?.Kind == GridGroupKind.Concentric)
                {
                    side.End = !side.End;
                }
            }

            var mirror = new PlanarMap(Vector2.Zero, Vector2.Zero, 0, 1, true);
            PinEnds(result, before.ToDictionary(e => e.Key, e => Map(e.Value, mirror), StringComparer.Ordinal), options);
            PinArcBubbles(source, drawn, result, options);
            return result;
        }

        /// <summary>Hệ lưới phóng <paramref name="factor"/> lần quanh gốc lưới (khoảng, bán kính, đoạn thò, đầu đặt tay…). Góc giữ nguyên.</summary>
        public static GridSystem Scaled(GridSystem source, double factor, GridLayoutOptions? options = null)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (!(factor > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(factor));
            }

            Dictionary<string, Curve2> before = Curves(source, options);
            GridSystem result = source.Clone();
            result.Overhang *= factor;
            foreach (GridGroup group in result.Groups)
            {
                Scale(group.Anchor, factor);
                group.Spacings = group.Spacings.Select(s => s * factor).ToList();
                group.Radii = group.Radii.Select(r => r * factor).ToList();
            }

            foreach (GridAxisDef axis in result.Axes)
            {
                Scale(axis.Pivot, factor);
                axis.Offset *= factor;
                axis.StartOverhang *= factor;
                axis.EndOverhang *= factor;
                axis.Line = axis.Line?.Select(v => v * factor).ToList();
                if (axis.Arc != null && axis.Arc.Count == 5)
                {
                    axis.Arc = new List<double> { axis.Arc[0] * factor, axis.Arc[1] * factor, axis.Arc[2] * factor, axis.Arc[3], axis.Arc[4] };
                }

                if (!(before.TryGetValue(axis.Id, out Curve2? curve) && curve.IsArc)) // cung: đầu đặt tay là góc
                {
                    axis.Start *= factor;
                    axis.End *= factor;
                }
            }

            var scale = new PlanarMap(Vector2.Zero, Vector2.Zero, 0, factor);
            PinEnds(result, before.ToDictionary(e => e.Key, e => Map(e.Value, scale), StringComparer.Ordinal), options);
            return result;
        }

        /// <summary>Hai hệ lưới ra cùng hình (mọi trục cùng mã nằm đúng chỗ nhau).</summary>
        public static bool SameShape(GridSystem a, GridSystem b, double tolerance = 0.5, GridLayoutOptions? options = null)
        {
            Dictionary<string, Curve2> x = Curves(a, options), y = Curves(b, options);
            return x.Count == y.Count && x.All(e => y.TryGetValue(e.Key, out Curve2? other)
                && e.Value.IsArc == other.IsArc
                && e.Value.Start.DistanceTo(other.Start) <= tolerance
                && e.Value.End.DistanceTo(other.End) <= tolerance
                && e.Value.PointAt(0.5).DistanceTo(other.PointAt(0.5)) <= tolerance);
        }

        /// <summary>Đường trục sau phép biến đổi (lật: cung vẫn quét ngược chiều kim đồng hồ nên đầu, cuối đổi chỗ).</summary>
        public static Curve2 Map(Curve2 curve, PlanarMap map)
        {
            if (curve is null)
            {
                throw new ArgumentNullException(nameof(curve));
            }

            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            return curve.IsArc
                ? Curve2.Arc(map.Apply(curve.Center), curve.Radius * map.Factor, map.Angle(map.Mirrored ? curve.EndAngle : curve.StartAngle), curve.Sweep)
                : Curve2.Line(map.Apply(curve.Start), map.Apply(curve.End));
        }

        private static Dictionary<string, Curve2> Curves(GridSystem system, GridLayoutOptions? options) =>
            GridLayout.Compute(system, options).Axes.ToDictionary(a => a.Id, a => a.Curve, StringComparer.Ordinal);

        /// <summary>Đầu trục nào tool tự tính ra chỗ khác hình mong muốn (trục đứng một mình, cung theo góc mặc định) → đặt tay đúng chỗ.</summary>
        private static void PinEnds(GridSystem system, Dictionary<string, Curve2> want, GridLayoutOptions? options)
        {
            GridLayoutResult layout = GridLayout.Compute(system, options);
            foreach (GridAxisDef axis in system.Axes)
            {
                if (!want.TryGetValue(axis.Id, out Curve2? target) || !(layout.Axis(axis.Id) is LaidOutAxis laid) || laid.Curve.IsArc != target.IsArc
                    || CurveBulges.IsFullCircle(target))
                {
                    continue;
                }

                GridAxisEdits.PutEnds(axis, laid,
                    laid.Curve.Start.DistanceTo(target.Start) > Close ? target.Start : (Vector2?)null,
                    laid.Curve.End.DistanceTo(target.End) > Close ? target.End : (Vector2?)null);
            }
        }

        /// <summary>
        /// Cung lật xong thì đầu đầu thành đầu cuối: bóng đang theo mặc định "chỉ đầu đầu" phải ở lại đúng đầu cũ → nhóm cung đồng tâm ghi luật phía, cung lẻ ghi bóng riêng.
        /// </summary>
        private static void PinArcBubbles(GridSystem source, GridLayoutResult drawn, GridSystem result, GridLayoutOptions? options)
        {
            GridLayoutResult layout = GridLayout.Compute(result, options);
            foreach (LaidOutAxis old in drawn.Axes.Where(a => a.Curve.IsArc))
            {
                if (!(layout.Axis(old.Id) is LaidOutAxis now))
                {
                    continue;
                }

                bool start = GridBubbles.Shows(source, old, true), end = GridBubbles.Shows(source, old, false);
                foreach ((bool atEnd, bool show) in new[] { (false, start), (true, end) })
                {
                    if (GridBubbles.Shows(result, now, atEnd) == show)
                    {
                        continue;
                    }

                    if (result.FindGroup(now.GroupId)?.Kind == GridGroupKind.Concentric)
                    {
                        (result.BubbleSides ??= new List<GridBubbleSide>()).Add(new GridBubbleSide { Group = now.GroupId, End = atEnd, Show = show });
                    }
                    else
                    {
                        now.Definition.Bubble = GridBubbles.Mode(start, end);
                    }
                }
            }
        }

        private static void ReverseMembers(GridSystem system, string groupId)
        {
            List<int> slots = Enumerable.Range(0, system.Axes.Count).Where(i => system.Axes[i].Group == groupId).ToList();
            List<GridAxisDef> members = slots.Select(i => system.Axes[i]).Reverse().ToList();
            for (int i = 0; i < slots.Count; i++)
            {
                system.Axes[slots[i]] = members[i];
            }
        }

        private static void SwapEnds(GridAxisDef axis)
        {
            (axis.StartMode, axis.EndMode) = (axis.EndMode, axis.StartMode);
            (axis.Start, axis.End) = (-axis.End, -axis.Start);
            (axis.StartOverhang, axis.EndOverhang) = (axis.EndOverhang, axis.StartOverhang);
            (axis.StartFree, axis.EndFree) = (axis.EndFree, axis.StartFree);
            axis.Bubble = axis.Bubble == GridAxisDef.BubbleStart ? GridAxisDef.BubbleEnd : axis.Bubble == GridAxisDef.BubbleEnd ? GridAxisDef.BubbleStart : axis.Bubble;
        }

        private static void Flip(GridAnchor? anchor)
        {
            if (anchor is null)
            {
                return;
            }

            if (anchor.Point != null && anchor.Point.Count == 2)
            {
                anchor.Point = new List<double> { anchor.Point[0], -anchor.Point[1] };
            }

            anchor.Offset = -anchor.Offset;
        }

        private static void Scale(GridAnchor? anchor, double factor)
        {
            if (anchor is null)
            {
                return;
            }

            anchor.Point = anchor.Point?.Select(v => v * factor).ToList();
            anchor.Offset *= factor;
        }
    }
}
