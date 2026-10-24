using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>Một nhóm được đề xuất từ các nét (chỉ số trong danh sách nét đầu vào, theo thứ tự trong nhóm).</summary>
    public sealed class GridSuggestion
    {
        internal GridSuggestion(GridGroupKind kind, List<int> indices)
        {
            Kind = kind;
            Indices = indices;
        }

        public GridGroupKind Kind { get; }

        public List<int> Indices { get; }

        /// <summary>Song song: điểm trên trục đầu; quạt / cung: tâm.</summary>
        public Vector2 Anchor { get; internal set; }

        public double Angle { get; internal set; }

        public string Side { get; internal set; } = GridGroup.LeftSide;

        public List<double> Spacings { get; } = new List<double>();

        public double StartAngle { get; internal set; }

        public List<double> Steps { get; } = new List<double>();

        public List<double> Radii { get; } = new List<double>();

        public double? A0 { get; internal set; }

        public double? A1 { get; internal set; }

        /// <summary>Song song gần phương đứng (đánh số 1, 2, 3); còn lại đánh chữ.</summary>
        public bool NearVertical { get; internal set; }

        /// <summary>Mô tả ngắn cho dòng gợi ý trong bảng lưới.</summary>
        public string Description { get; internal set; } = string.Empty;
    }

    /// <summary>
    /// Gợi ý gộp trục / nét CAD thành nhóm (spec grid-v2 mục Hình học 9). KHÔNG tự đổi dữ liệu: bảng lưới hỏi "Gộp?",
    /// lệnh Nét CAD → trục mở bảng với các nhóm đề xuất (<see cref="ToSystem"/>).
    /// </summary>
    public static class GridSuggest
    {
        public static List<GridSuggestion> Suggest(IReadOnlyList<Curve2> curves, GridTolerances? tolerances = null)
        {
            if (curves is null)
            {
                throw new ArgumentNullException(nameof(curves));
            }

            GridTolerances tol = tolerances ?? new GridTolerances();
            var result = new List<GridSuggestion>();
            var used = new HashSet<int>();
            result.AddRange(Parallel(curves, tol, used).ToList().OrderByDescending(x => x.NearVertical)); // như v1: trục dọc (1, 2, 3) trước
            result.AddRange(Radial(curves, tol, used));
            result.AddRange(Concentric(curves, tol, used));
            return result;
        }

        /// <summary>
        /// Dựng lưới từ nét: nhóm theo <paramref name="suggestions"/>, nét còn lại = trục lẻ tuyệt đối "X1", "X2"…
        /// Các nhóm dựng từ nét CAD kéo dài tới nhau (<see cref="GridGroup.Crosses"/>) vì không chung điểm gắn.
        /// Tên: nhóm song song gần đứng + quạt đánh số, còn lại đánh chữ, nối tiếp.
        /// </summary>
        public static GridSystem ToSystem(IReadOnlyList<Curve2> curves, IReadOnlyList<GridSuggestion> suggestions)
        {
            if (curves is null)
            {
                throw new ArgumentNullException(nameof(curves));
            }

            var system = new GridSystem();
            int number = 1, letter = 0;
            var groupOf = new Dictionary<GridSuggestion, GridGroup>();
            foreach (GridSuggestion s in suggestions ?? Array.Empty<GridSuggestion>())
            {
                var group = new GridGroup();
                switch (s.Kind)
                {
                    case GridGroupKind.Parallel:
                        group.KindText = GridGroup.ParallelKind;
                        group.Anchor = GridAnchor.AtPoint(s.Anchor.X, s.Anchor.Y);
                        group.Angle = s.Angle;
                        group.Side = s.Side;
                        group.Spacings = s.Spacings.ToList();
                        break;
                    case GridGroupKind.Radial:
                        group.KindText = GridGroup.RadialKind;
                        group.Anchor = GridAnchor.AtPoint(s.Anchor.X, s.Anchor.Y);
                        group.StartAngle = s.StartAngle;
                        group.Steps = s.Steps.ToList();
                        break;
                    default:
                        group.KindText = GridGroup.ConcentricKind;
                        group.Radii = s.Radii.ToList();
                        GridSuggestion? fan = groupOf.Keys.FirstOrDefault(k => k.Kind == GridGroupKind.Radial && k.Anchor.DistanceTo(s.Anchor) <= 1);
                        if (fan != null)
                        {
                            group.Center = groupOf[fan].Id;
                        }
                        else
                        {
                            group.Anchor = GridAnchor.AtPoint(s.Anchor.X, s.Anchor.Y);
                            group.A0 = s.A0;
                            group.A1 = s.A1;
                        }

                        break;
                }

                bool numbers = s.Kind == GridGroupKind.Radial || (s.Kind == GridGroupKind.Parallel && s.NearVertical);
                foreach (int _ in s.Indices)
                {
                    string name = numbers ? (number++).ToString(System.Globalization.CultureInfo.InvariantCulture) : GridNames.Letter(letter++);
                    system.Axes.Add(new GridAxisDef { Name = name, Group = group.Id });
                }

                groupOf[s] = group;
                system.Groups.Add(group);
            }

            foreach (GridGroup group in system.Groups)
            {
                group.Crosses = system.Groups.Where(g => g.Id != group.Id && g.Center != group.Id && group.Center != g.Id).Select(g => g.Id).ToList();
            }

            var grouped = new HashSet<int>((suggestions ?? Array.Empty<GridSuggestion>()).SelectMany(s => s.Indices));
            int free = 1;
            for (int i = 0; i < curves.Count; i++)
            {
                if (grouped.Contains(i))
                {
                    continue;
                }

                Curve2 c = curves[i];
                var axis = new GridAxisDef { Name = "X" + (free++).ToString(System.Globalization.CultureInfo.InvariantCulture) };
                if (c.IsArc)
                {
                    axis.Arc = new List<double> { c.Center.X, c.Center.Y, c.Radius, c.StartAngle, c.EndAngle };
                }
                else
                {
                    axis.Line = new List<double> { c.Start.X, c.Start.Y, c.End.X, c.End.Y };
                }

                system.Axes.Add(axis);
            }

            return system;
        }

        // ---------------------------------------------------------------- song song

        private static IEnumerable<GridSuggestion> Parallel(IReadOnlyList<Curve2> curves, GridTolerances tol, HashSet<int> used)
        {
            // Phương mod π trong [0, π).
            var lines = Enumerable.Range(0, curves.Count).Where(i => !curves[i].IsArc)
                .Select(i => (Index: i, Theta: ModPi(curves[i].TangentAt(0).Angle)))
                .OrderBy(x => x.Theta)
                .ToList();
            var clusters = new List<List<(int Index, double Theta)>>();
            foreach (var line in lines)
            {
                List<(int Index, double Theta)>? last = clusters.Count > 0 ? clusters[clusters.Count - 1] : null;
                if (last != null && line.Theta - last[last.Count - 1].Theta <= tol.SuggestRadians)
                {
                    last.Add(line);
                }
                else
                {
                    clusters.Add(new List<(int Index, double Theta)> { line });
                }
            }

            // Nối cụm đầu và cụm cuối nếu quanh 0 ≡ π.
            if (clusters.Count > 1 && (Math.PI - clusters[clusters.Count - 1][0].Theta) + clusters[0][clusters[0].Count - 1].Theta <= tol.SuggestRadians * clusters[0].Count)
            {
                List<(int Index, double Theta)> tail = clusters[clusters.Count - 1];
                clusters.RemoveAt(clusters.Count - 1);
                clusters[0].AddRange(tail.Select(t => (t.Index, t.Theta - Math.PI)));
            }

            foreach (List<(int Index, double Theta)> cluster in clusters.Where(c => c.Count >= 2))
            {
                // Phương trung bình; gần bội số 0,5° (trong sai số gợi ý) → lấy đúng bội số (nét vẽ tay lệch nhỏ).
                double theta = SnapAngle(cluster.Average(c => c.Theta), tol.SuggestRadians);
                bool nearVertical = Math.Abs(ModPi(theta) - (Math.PI / 2)) < Math.PI / 4;

                // Quy ước như v1: trục đứng hướng lên, xếp sang phải (1, 2, 3 từ trái); trục còn lại hướng sang phải, xếp lên (A, B, C từ dưới).
                double angle = nearVertical ? ModPi(theta) : Angles.Near(theta, 0);
                if (!nearVertical && angle > Math.PI / 2)
                {
                    angle -= Math.PI;
                }

                Vector2 u = Angles.Direction(angle);
                Vector2 n = nearVertical ? new Vector2(u.Y, -u.X) : u.PerpendicularLeft();
                var items = cluster.Select(c =>
                {
                    Curve2 curve = curves[c.Index];
                    double a = curve.Start.Dot(u), b = curve.End.Dot(u);
                    return (c.Index, Offset: ((curve.Start + curve.End) / 2).Dot(n), Lo: Math.Min(a, b), Hi: Math.Max(a, b));
                }).ToList();

                // Tách cụm không chồng nhau theo phương trục → nhóm riêng (hai cánh cùng phương).
                foreach (var component in OverlapComponents(items.Select(x => (x.Lo, x.Hi)).ToList(), tol.SuggestDistance))
                {
                    var members = component.Select(k => items[k]).OrderBy(x => x.Offset).ToList();
                    var kept = new List<(int Index, double Offset, double Lo, double Hi)>();
                    foreach (var m in members)
                    {
                        if (kept.Count == 0 || m.Offset - kept[kept.Count - 1].Offset > tol.SuggestDistance)
                        {
                            kept.Add(m); // nét gần trùng nét trước: để lại làm trục lẻ (Kiểm tra lưới sẽ báo)
                        }
                    }

                    if (kept.Count < 2)
                    {
                        continue;
                    }

                    double lo = kept.Min(x => x.Lo);
                    Curve2 first = curves[kept[0].Index];
                    Vector2 anchor = first.Start + (u * (lo - first.Start.Dot(u)));
                    var suggestion = new GridSuggestion(GridGroupKind.Parallel, kept.Select(x => x.Index).ToList())
                    {
                        Anchor = anchor,
                        Angle = angle,
                        Side = nearVertical ? GridGroup.RightSide : GridGroup.LeftSide,
                        NearVertical = nearVertical,
                    };
                    for (int k = 1; k < kept.Count; k++)
                    {
                        suggestion.Spacings.Add(Round(kept[k].Offset - kept[k - 1].Offset, tol.SuggestRound));
                    }

                    suggestion.Description = $"{kept.Count} trục song song {Format(Angles.ToDegrees(ModPi(angle)))}° — {GridSpacing.Format(suggestion.Spacings)}";
                    foreach (int index in suggestion.Indices)
                    {
                        used.Add(index);
                    }

                    yield return suggestion;
                }
            }
        }

        /// <summary>Thành phần liên thông của các khoảng [lo, hi] chồng nhau (cho phép hở <paramref name="gap"/>).</summary>
        private static IEnumerable<List<int>> OverlapComponents(List<(double Lo, double Hi)> intervals, double gap)
        {
            var order = Enumerable.Range(0, intervals.Count).OrderBy(i => intervals[i].Lo).ToList();
            var current = new List<int>();
            double reach = double.NegativeInfinity;
            foreach (int i in order)
            {
                if (current.Count > 0 && intervals[i].Lo > reach + gap)
                {
                    yield return current;
                    current = new List<int>();
                    reach = double.NegativeInfinity;
                }

                current.Add(i);
                reach = Math.Max(reach, intervals[i].Hi);
            }

            if (current.Count > 0)
            {
                yield return current;
            }
        }

        // ---------------------------------------------------------------- quạt

        private static IEnumerable<GridSuggestion> Radial(IReadOnlyList<Curve2> curves, GridTolerances tol, HashSet<int> used)
        {
            var free = Enumerable.Range(0, curves.Count).Where(i => !curves[i].IsArc && !used.Contains(i)).ToList();
            var candidates = new List<Vector2>();
            for (int a = 0; a < free.Count; a++)
            {
                for (int b = a + 1; b < free.Count; b++)
                {
                    Curve2 p = curves[free[a]], q = curves[free[b]];
                    if (CurveIntersect.LineLine(p.Start, p.TangentAt(0), q.Start, q.TangentAt(0), out double s, out _))
                    {
                        candidates.Add(p.Start + (p.TangentAt(0) * s));
                    }
                }
            }

            while (true)
            {
                var remaining = free.Where(i => !used.Contains(i)).ToList();
                (Vector2 Center, List<int> Members) best = (default, new List<int>());
                foreach (Vector2 c in candidates)
                {
                    var members = remaining.Where(i => LineDistance(curves[i], c) <= tol.SuggestDistance).ToList();
                    if (members.Count > best.Members.Count)
                    {
                        best = (c, members);
                    }
                }

                if (best.Members.Count < 3)
                {
                    yield break;
                }

                Vector2 center = best.Center;
                var rays = best.Members.Select(i =>
                {
                    Curve2 curve = curves[i];
                    Vector2 far = curve.Start.DistanceTo(center) >= curve.End.DistanceTo(center) ? curve.Start : curve.End;
                    return (Index: i, Angle: Angles.Normalize((far - center).Angle));
                }).OrderBy(r => r.Angle).ToList();

                // Trục đầu = trục ngay sau khoảng trống lớn nhất (quạt không khép kín bắt đầu từ mép).
                int startAt = 0;
                double biggest = -1;
                for (int k = 0; k < rays.Count; k++)
                {
                    double gap = Angles.Normalize(rays[k].Angle - rays[(k + rays.Count - 1) % rays.Count].Angle);
                    if (gap > biggest)
                    {
                        biggest = gap;
                        startAt = k;
                    }
                }

                var ordered = rays.Skip(startAt).Concat(rays.Take(startAt)).ToList();
                var suggestion = new GridSuggestion(GridGroupKind.Radial, ordered.Select(r => r.Index).ToList())
                {
                    Anchor = center,
                    StartAngle = ordered[0].Angle,
                };
                for (int k = 1; k < ordered.Count; k++)
                {
                    suggestion.Steps.Add(SnapAngle(Angles.Normalize(ordered[k].Angle - ordered[k - 1].Angle), tol.SuggestRadians));
                }

                suggestion.Description = $"Quạt {ordered.Count} trục — bước {string.Join(" ", suggestion.Steps.Select(st => Format(Angles.ToDegrees(st)) + "°"))}";
                foreach (int index in suggestion.Indices)
                {
                    used.Add(index);
                }

                yield return suggestion;
            }
        }

        // ---------------------------------------------------------------- cung đồng tâm

        private static IEnumerable<GridSuggestion> Concentric(IReadOnlyList<Curve2> curves, GridTolerances tol, HashSet<int> used)
        {
            var arcs = Enumerable.Range(0, curves.Count).Where(i => curves[i].IsArc && !used.Contains(i)).ToList();
            while (arcs.Count > 0)
            {
                Curve2 seed = curves[arcs[0]];
                var members = arcs.Where(i => curves[i].Center.DistanceTo(seed.Center) <= tol.SuggestDistance)
                    .OrderBy(i => curves[i].Radius)
                    .ToList();
                arcs.RemoveAll(members.Contains);
                if (members.Count < 2)
                {
                    continue;
                }

                var center = new Vector2(members.Average(i => curves[i].Center.X), members.Average(i => curves[i].Center.Y));
                double reference = seed.StartAngle + (seed.Sweep / 2);
                var suggestion = new GridSuggestion(GridGroupKind.Concentric, members)
                {
                    Anchor = center,
                    A0 = members.Min(i => Angles.Near(curves[i].StartAngle, reference)),
                };
                suggestion.A1 = members.Max(i => Angles.Near(curves[i].StartAngle, reference) + curves[i].Sweep);
                suggestion.Radii.AddRange(members.Select(i => Round(curves[i].Radius, tol.SuggestRound)));
                suggestion.Description = $"{members.Count} cung đồng tâm — R {string.Join(" ", suggestion.Radii.Select(Format))}";
                foreach (int index in members)
                {
                    used.Add(index);
                }

                yield return suggestion;
            }
        }

        // ---------------------------------------------------------------- tiện ích

        private static double ModPi(double angle)
        {
            double a = angle % Math.PI;
            if (a < 0)
            {
                a += Math.PI;
            }

            return a >= Math.PI - 1e-12 ? 0 : a;
        }

        private static double LineDistance(Curve2 line, Vector2 point)
        {
            Vector2 u = line.TangentAt(0);
            return Math.Abs(u.Cross(point - line.Start));
        }

        private static double Round(double value, double step) => step > 0 ? Math.Round(value / step) * step : value;

        /// <summary>Bước góc gần bội số 0,5° (trong sai số) → làm tròn về đúng bội số đó.</summary>
        private static double SnapAngle(double angle, double tolerance)
        {
            double half = Angles.ToRadians(0.5);
            double snapped = Math.Round(angle / half) * half;
            return Math.Abs(snapped - angle) <= tolerance ? snapped : angle;
        }

        private static string Format(double value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }
}
