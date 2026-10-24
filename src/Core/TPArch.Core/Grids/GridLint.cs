using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    public enum GridIssueKind
    {
        /// <summary>Lỗi cấu trúc dữ liệu (<see cref="GridSystem.Validate"/>).</summary>
        Structure,

        /// <summary>Điểm gắn hỏng / vòng lặp — trục không dựng được (<see cref="GridLayoutResult.Errors"/>).</summary>
        BrokenAnchor,
        DuplicateName,
        Unnamed,
        NearParallel,
        NearCoincident,
        NodesTooClose,
    }

    public sealed class GridIssue
    {
        internal GridIssue(GridIssueKind kind, string message, Vector2? location, params string[] axisIds)
        {
            Kind = kind;
            Message = message;
            Location = location;
            AxisIds = axisIds.ToList();
        }

        public GridIssueKind Kind { get; }

        public string Message { get; }

        /// <summary>Chỗ để zoom tới (null = không có vị trí cụ thể).</summary>
        public Vector2? Location { get; }

        public IReadOnlyList<string> AxisIds { get; }

        /// <summary>Lỗi chặn lưu (cấu trúc, điểm gắn hỏng, trùng tên); còn lại là cảnh báo.</summary>
        public bool IsError => Kind == GridIssueKind.Structure || Kind == GridIssueKind.BrokenAnchor || Kind == GridIssueKind.DuplicateName;
    }

    /// <summary>Kiểm tra lưới (spec grid-v2 mục Giao diện 6) — chạy trước khi lưu và từ nút Kiểm tra lưới.</summary>
    public static class GridLint
    {
        public static List<GridIssue> Check(GridSystem system, GridLayoutResult layout, GridTolerances? tolerances = null)
        {
            if (system is null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            if (layout is null)
            {
                throw new ArgumentNullException(nameof(layout));
            }

            GridTolerances tol = tolerances ?? new GridTolerances();
            var issues = new List<GridIssue>();
            issues.AddRange(system.Validate().Select(e => new GridIssue(GridIssueKind.Structure, e, null)));
            issues.AddRange(layout.Errors.Select(e => new GridIssue(GridIssueKind.BrokenAnchor, e, null)));

            foreach (IGrouping<string, LaidOutAxis> same in layout.Axes.Where(a => a.Name.Trim().Length > 0)
                .GroupBy(a => a.Name.Trim(), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            {
                issues.Add(new GridIssue(GridIssueKind.DuplicateName, $"Trùng tên trục \"{same.Key}\" ({same.Count()} trục).",
                    same.First().Curve.PointAt(0.5), same.Select(a => a.Id).ToArray()));
            }

            foreach (LaidOutAxis axis in layout.Axes.Where(a => a.Name.Trim().Length == 0))
            {
                issues.Add(new GridIssue(GridIssueKind.Unnamed, "Có trục chưa đặt tên.", axis.Curve.PointAt(0.5), axis.Id));
            }

            CheckPairs(layout, tol, issues);
            CheckNodes(layout, tol, issues);
            return issues;
        }

        private static void CheckPairs(GridLayoutResult layout, GridTolerances tol, List<GridIssue> issues)
        {
            double nearMin = Angles.ToRadians(tol.LintNearParallelMinDegrees);
            double nearMax = Angles.ToRadians(tol.LintNearParallelMaxDegrees);
            List<LaidOutAxis> axes = layout.Axes;
            for (int i = 0; i < axes.Count; i++)
            {
                for (int j = i + 1; j < axes.Count; j++)
                {
                    LaidOutAxis a = axes[i], b = axes[j];
                    string pair = $"\"{a.Name}\" và \"{b.Name}\"";
                    if (a.Curve.IsArc && b.Curve.IsArc)
                    {
                        if (a.Curve.Center.DistanceTo(b.Curve.Center) <= tol.NodeMerge
                            && Math.Abs(a.Curve.Radius - b.Curve.Radius) < tol.LintNearCoincident
                            && SweepsOverlap(a.Curve, b.Curve))
                        {
                            issues.Add(new GridIssue(GridIssueKind.NearCoincident,
                                $"Hai cung {pair} gần trùng nhau (bán kính lệch {Mm(Math.Abs(a.Curve.Radius - b.Curve.Radius))} mm).",
                                a.Curve.PointAt(0.5), a.Id, b.Id));
                        }

                        continue;
                    }

                    if (a.Curve.IsArc || b.Curve.IsArc)
                    {
                        continue;
                    }

                    Vector2 u = a.Curve.TangentAt(0), v = b.Curve.TangentAt(0);
                    double angle = Math.Asin(Math.Min(1, Math.Abs(u.Cross(v)))); // 0 … π/2
                    if (angle > nearMin && angle < nearMax)
                    {
                        issues.Add(new GridIssue(GridIssueKind.NearParallel,
                            $"Trục {pair} gần song song (lệch {Angles.ToDegrees(angle):0.###}°) — có thể vẽ nhầm.",
                            a.Curve.PointAt(0.5), a.Id, b.Id));
                        continue;
                    }

                    if (angle <= nearMin)
                    {
                        double distance = Math.Abs(u.Cross(b.Curve.PointAt(0.5) - a.Curve.Start));
                        if (distance < tol.LintNearCoincident && ProjectionsOverlap(a.Curve, b.Curve, u))
                        {
                            issues.Add(new GridIssue(GridIssueKind.NearCoincident,
                                $"Trục {pair} gần trùng nhau (cách {Mm(distance)} mm).",
                                a.Curve.PointAt(0.5), a.Id, b.Id));
                        }
                    }
                }
            }
        }

        private static void CheckNodes(GridLayoutResult layout, GridTolerances tol, List<GridIssue> issues)
        {
            List<LaidOutNode> nodes = layout.Nodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                for (int j = i + 1; j < nodes.Count; j++)
                {
                    double d = nodes[i].Point.DistanceTo(nodes[j].Point);
                    if (d < tol.LintNodeTooClose)
                    {
                        issues.Add(new GridIssue(GridIssueKind.NodesTooClose,
                            $"Nút {nodes[i].Name} và {nodes[j].Name} quá sát nhau ({Mm(d)} mm).",
                            nodes[i].Point,
                            nodes[i].AxisIds.Concat(nodes[j].AxisIds).Distinct().ToArray()));
                    }
                }
            }
        }

        private static bool ProjectionsOverlap(Curve2 a, Curve2 b, Vector2 u)
        {
            double a0 = Math.Min(a.Start.Dot(u), a.End.Dot(u)), a1 = Math.Max(a.Start.Dot(u), a.End.Dot(u));
            double b0 = Math.Min(b.Start.Dot(u), b.End.Dot(u)), b1 = Math.Max(b.Start.Dot(u), b.End.Dot(u));
            return Math.Min(a1, b1) > Math.Max(a0, b0);
        }

        private static bool SweepsOverlap(Curve2 a, Curve2 b)
        {
            double b0 = Angles.Near(b.StartAngle, a.StartAngle + (a.Sweep / 2));
            return Math.Min(a.EndAngle, b0 + b.Sweep) > Math.Max(a.StartAngle, b0);
        }

        private static string Mm(double value) => value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    }
}
