using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    public sealed class GridLayoutOptions
    {
        /// <summary>Bán kính bóng tên (mm bản vẽ; 0 = không tính bóng tên).</summary>
        public double BubbleRadius { get; set; }

        /// <summary>Chiều dài trục không cắt trục nào (mm) — như <see cref="GridGeometry.LoneAxisLength"/> của v1.</summary>
        public double LoneAxisLength { get; set; } = GridGeometry.LoneAxisLength;

        public GridTolerances Tolerances { get; set; } = new GridTolerances();
    }

    /// <summary>Một trục đã có hình.</summary>
    public sealed class LaidOutAxis
    {
        internal LaidOutAxis(GridAxisDef definition, Curve2 curve, Curve2? core, Vector2 carrierPoint, Vector2 carrierDirection)
        {
            Definition = definition;
            Curve = curve;
            Core = core;
            CarrierPoint = carrierPoint;
            CarrierDirection = carrierDirection;
        }

        public GridAxisDef Definition { get; }

        public string Id => Definition.Id;

        public string Name => Definition.Name;

        public string? GroupId => Definition.Group;

        /// <summary>Đường trục để vẽ (đã có đoạn thò, dừng ở mép bóng tên).</summary>
        public Curve2 Curve { get; }

        /// <summary>Phần giữa giao điểm ngoài cùng (không thò ra) — để áp tường; null nếu trục không cắt trục nào.</summary>
        public Curve2? Core { get; }

        /// <summary>Điểm gốc của đường chứa (trục thẳng: điểm tham số 0 — các vị trí "start" / "end" đặt tay đo từ đây; cung: tâm).</summary>
        public Vector2 CarrierPoint { get; }

        /// <summary>Phương đơn vị của đường chứa (cung: không dùng).</summary>
        public Vector2 CarrierDirection { get; }

        /// <summary>Tâm bóng tên (0–2).</summary>
        public List<Vector2> Bubbles { get; } = new List<Vector2>();

        /// <summary>
        /// Đường gãy ngắn nối đầu trục tới bóng tên bị đẩy ra xa (G4 — bóng chồng nhau, vd. quạt bước góc nhỏ); rỗng = bóng sát đầu trục.
        /// </summary>
        public List<Segment2> Leaders { get; } = new List<Segment2>();
    }

    /// <summary>Nút lưới: giao của hai (hoặc nhiều, nếu trùng điểm) trục.</summary>
    public sealed class LaidOutNode
    {
        internal LaidOutNode(GridNodeRef reference, Vector2 point)
        {
            Ref = reference;
            Point = point;
            AxisIds = new List<string> { reference.A, reference.B };
        }

        /// <summary>Khóa ổn định của nút (cặp trục đầu tiên tạo ra nút).</summary>
        public GridNodeRef Ref { get; }

        public Vector2 Point { get; }

        /// <summary>Mọi trục đi qua nút.</summary>
        public List<string> AxisIds { get; }

        /// <summary>Tên hiển thị "B-3" (trục tên chữ đứng trước).</summary>
        public string Name { get; internal set; } = string.Empty;

        /// <summary>Tiếp tuyến của hai trục tạo nút tại nút (để xoay cột).</summary>
        public Vector2 DirectionA { get; internal set; }

        public Vector2 DirectionB { get; internal set; }
    }

    /// <summary>Nhịp: đoạn trục giữa hai nút liền kề.</summary>
    public sealed class LaidOutSpan
    {
        internal LaidOutSpan(string axisId, GridNodeRef from, GridNodeRef to, Curve2 curve)
        {
            AxisId = axisId;
            From = from;
            To = to;
            Curve = curve;
        }

        public string AxisId { get; }

        public GridNodeRef From { get; }

        public GridNodeRef To { get; }

        public Curve2 Curve { get; }
    }

    /// <summary>Khung bao xoay theo phương <see cref="Angle"/>; <see cref="Min"/>, <see cref="Max"/> là toạ độ trong hệ đã xoay (quanh gốc 0, 0).</summary>
    public sealed class GridBounds
    {
        internal GridBounds(double angle, Vector2 min, Vector2 max)
        {
            Angle = angle;
            Min = min;
            Max = max;
        }

        public double Angle { get; }

        public Vector2 Min { get; }

        public Vector2 Max { get; }

        public double Width => Max.X - Min.X;

        public double Height => Max.Y - Min.Y;

        /// <summary>Bốn góc toạ độ thật, ngược chiều kim đồng hồ từ góc (Min.X, Min.Y).</summary>
        public IReadOnlyList<Vector2> Corners() => new[]
        {
            GridLayout.FromFrame(new Vector2(Min.X, Min.Y), Angle),
            GridLayout.FromFrame(new Vector2(Max.X, Min.Y), Angle),
            GridLayout.FromFrame(new Vector2(Max.X, Max.Y), Angle),
            GridLayout.FromFrame(new Vector2(Min.X, Max.Y), Angle),
        };
    }

    public sealed class GridLayoutResult
    {
        public List<LaidOutAxis> Axes { get; } = new List<LaidOutAxis>();

        public List<LaidOutNode> Nodes { get; } = new List<LaidOutNode>();

        public List<LaidOutSpan> Spans { get; } = new List<LaidOutSpan>();

        public GridBounds? Bounds { get; internal set; }

        /// <summary>Lỗi làm trục / nhóm không dựng được (vòng lặp gắn, nút gắn không cắt nhau…).</summary>
        public List<string> Errors { get; } = new List<string>();

        /// <summary>Cảnh báo không chặn (bóng tên chồng nhau…).</summary>
        public List<string> Warnings { get; } = new List<string>();

        public LaidOutAxis? Axis(string id) => Axes.FirstOrDefault(a => a.Id == id);

        public LaidOutNode? Node(GridNodeRef reference) =>
            Nodes.FirstOrDefault(n => n.Ref.Equals(reference))
            ?? Nodes.FirstOrDefault(n => n.AxisIds.Contains(reference.A) && n.AxisIds.Contains(reference.B));

        /// <summary>Dạng nét của v1 (<see cref="GridShape"/>) — cung chia dây cung theo <paramref name="maxSagitta"/>.</summary>
        public GridShape ToShape(double maxSagitta)
        {
            var shape = new GridShape();
            foreach (LaidOutAxis axis in Axes)
            {
                AddPolyline(shape.Lines, axis.Curve, maxSagitta);
                if (axis.Core != null)
                {
                    AddPolyline(shape.WallLines, axis.Core, maxSagitta);
                }

                foreach (Vector2 bubble in axis.Bubbles)
                {
                    shape.Bubbles.Add((bubble, axis.Name.Trim()));
                }
            }

            return shape;
        }

        private static void AddPolyline(List<Segment2> target, Curve2 curve, double maxSagitta)
        {
            IReadOnlyList<Vector2> points = curve.Tessellate(maxSagitta);
            for (int i = 0; i + 1 < points.Count; i++)
            {
                target.Add(new Segment2(points[i], points[i + 1]));
            }
        }
    }

    /// <summary>
    /// Bộ tính DUY NHẤT biến <see cref="GridSystem"/> thành hình (spec grid-v2 mục Hình học): giải điểm gắn theo thứ tự phụ thuộc,
    /// độ dài tự động, nút, nhịp, bóng tên, khung bao. Mọi nơi khác chỉ đọc kết quả này.
    /// </summary>
    public static class GridLayout
    {
        public static GridLayoutResult Compute(GridSystem system, GridLayoutOptions? options = null)
        {
            if (system is null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            options ??= new GridLayoutOptions();
            var result = new GridLayoutResult();
            var context = new Context(system, options, result);
            context.ResolveAll();
            context.BuildAxes();
            context.BuildNodes();
            context.BuildSpans();
            context.PushBubbles();
            context.BuildBounds();
            return result;
        }

        internal static Vector2 ToFrame(Vector2 p, double angle)
        {
            double c = Math.Cos(angle), s = Math.Sin(angle);
            return new Vector2((p.X * c) + (p.Y * s), (-p.X * s) + (p.Y * c));
        }

        internal static Vector2 FromFrame(Vector2 p, double angle)
        {
            double c = Math.Cos(angle), s = Math.Sin(angle);
            return new Vector2((p.X * c) - (p.Y * s), (p.X * s) + (p.Y * c));
        }

        /// <summary>Đường chứa của trục chưa cắt độ dài: đường thẳng P + s·U (s mm) hoặc đường tròn tâm P bán kính R (tham số = góc).</summary>
        private sealed class Carrier
        {
            public bool IsCircle;
            public Vector2 P;
            public Vector2 U;
            public double R;

            /// <summary>Miền tham số gốc (đường thẳng: ±∞; tia quạt: [0, ∞); cung: góc).</summary>
            public double Lo = double.NegativeInfinity;
            public double Hi = double.PositiveInfinity;

            /// <summary>Miền khi không cắt trục nào (null = dùng chiều dài trục lẻ từ s = 0).</summary>
            public double? LoneLo;
            public double? LoneHi;

            /// <summary>Góc tham chiếu để "mở" góc của cung (tham số liên tục quanh giá trị này).</summary>
            public double Reference;

            public double Param(Vector2 point) =>
                IsCircle ? Angles.Near((point - P).Angle, Reference) : (point - P).Dot(U);

            public bool InDomain(double t, double tolerance) => t >= Lo - tolerance && t <= Hi + tolerance;

            public Vector2 At(double t) => IsCircle ? P + (Angles.Direction(t) * R) : P + (U * t);
        }

        private sealed class Context
        {
            private readonly GridSystem _system;
            private readonly GridLayoutOptions _options;
            private readonly GridLayoutResult _result;
            private readonly Dictionary<string, Carrier> _carriers = new Dictionary<string, Carrier>();
            private readonly Dictionary<string, Vector2> _groupCenters = new Dictionary<string, Vector2>();
            private readonly HashSet<string> _failed = new HashSet<string>();

            public Context(GridSystem system, GridLayoutOptions options, GridLayoutResult result)
            {
                _system = system;
                _options = options;
                _result = result;
            }

            private GridTolerances Tol => _options.Tolerances;

            // ---------------------------------------------------------------- 1. giải điểm gắn theo thứ tự phụ thuộc

            /// <summary>Đơn vị giải: "g:&lt;mã nhóm&gt;" hoặc "a:&lt;mã trục lẻ&gt;".</summary>
            private string ItemOfAxis(string axisId)
            {
                GridAxisDef? axis = _system.FindAxis(axisId);
                return axis?.Group != null ? "g:" + axis.Group : "a:" + axisId;
            }

            private IEnumerable<string> Dependencies(string item)
            {
                if (item.StartsWith("g:", StringComparison.Ordinal))
                {
                    GridGroup? group = _system.FindGroup(item.Substring(2));
                    if (group is null)
                    {
                        yield break;
                    }

                    foreach (string id in group.Anchor?.AxisDependencies() ?? Array.Empty<string>())
                    {
                        yield return ItemOfAxis(id);
                    }

                    if (group.Center != null)
                    {
                        yield return "g:" + group.Center;
                    }

                    yield break;
                }

                GridAxisDef? axis = _system.FindAxis(item.Substring(2));
                if (axis is null)
                {
                    yield break;
                }

                if (axis.Ref != null)
                {
                    yield return ItemOfAxis(axis.Ref);
                }

                foreach (string id in axis.Pivot?.AxisDependencies() ?? Array.Empty<string>())
                {
                    yield return ItemOfAxis(id);
                }
            }

            public void ResolveAll()
            {
                var items = _system.Groups.Select(g => "g:" + g.Id)
                    .Concat(_system.Axes.Where(a => a.Group is null).Select(a => "a:" + a.Id))
                    .ToList();
                var state = new Dictionary<string, int>(); // 1 = đang thăm, 2 = xong
                foreach (string item in items)
                {
                    Visit(item, state, new List<string>());
                }
            }

            private void Visit(string item, Dictionary<string, int> state, List<string> path)
            {
                if (state.TryGetValue(item, out int s))
                {
                    if (s == 1)
                    {
                        int start = path.IndexOf(item);
                        IEnumerable<string> cycle = path.Skip(Math.Max(start, 0)).Concat(new[] { item });
                        _result.Errors.Add("Vòng lặp gắn: " + string.Join(" → ", cycle.Select(Describe)) + ".");
                        foreach (string x in path.Skip(Math.Max(start, 0)))
                        {
                            _failed.Add(x);
                        }
                    }

                    return;
                }

                state[item] = 1;
                path.Add(item);
                foreach (string dependency in Dependencies(item).ToList())
                {
                    Visit(dependency, state, path);
                }

                path.RemoveAt(path.Count - 1);
                state[item] = 2;
                if (_failed.Contains(item) || Dependencies(item).Any(d => _failed.Contains(d)))
                {
                    _failed.Add(item);
                    return;
                }

                try
                {
                    Resolve(item);
                }
                catch (GridResolveException ex)
                {
                    _result.Errors.Add(ex.Message);
                    _failed.Add(item);
                }
            }

            private string Describe(string item)
            {
                if (item.StartsWith("g:", StringComparison.Ordinal))
                {
                    string id = item.Substring(2);
                    GridGroup? group = _system.FindGroup(id);
                    List<string> names = _system.AxesOf(id).Select(a => a.Name).Where(n => n.Length > 0).ToList();
                    string range = names.Count == 0 ? string.Empty : names.Count == 1 ? " " + names[0] : $" {names[0]}–{names[names.Count - 1]}";
                    return (group?.Label() ?? "Nhóm") + range;
                }

                return "trục " + (_system.FindAxis(item.Substring(2))?.Name ?? "?");
            }

            private void Resolve(string item)
            {
                if (item.StartsWith("g:", StringComparison.Ordinal))
                {
                    ResolveGroup(_system.FindGroup(item.Substring(2))!);
                }
                else
                {
                    ResolveFreeAxis(_system.FindAxis(item.Substring(2))!);
                }
            }

            private void ResolveGroup(GridGroup group)
            {
                List<GridAxisDef> axes = _system.AxesOf(group.Id).ToList();
                switch (group.Kind)
                {
                    case GridGroupKind.Parallel:
                    {
                        Vector2 anchor = AnchorPoint(group.Anchor, group.Label());
                        Vector2 u = Angles.Direction(group.Angle);
                        Vector2 n = group.StacksRight ? new Vector2(u.Y, -u.X) : u.PerpendicularLeft();
                        double offset = 0;
                        for (int i = 0; i < axes.Count; i++)
                        {
                            if (i > 0)
                            {
                                offset += i - 1 < group.Spacings.Count ? group.Spacings[i - 1] : 0;
                            }

                            _carriers[axes[i].Id] = new Carrier { P = anchor + (n * offset), U = u };
                        }

                        break;
                    }

                    case GridGroupKind.Radial:
                    {
                        Vector2 center = AnchorPoint(group.Anchor, group.Label());
                        _groupCenters[group.Id] = center;
                        double angle = group.StartAngle;
                        for (int i = 0; i < axes.Count; i++)
                        {
                            if (i > 0)
                            {
                                angle += i - 1 < group.Steps.Count ? group.Steps[i - 1] : 0;
                            }

                            _carriers[axes[i].Id] = new Carrier { P = center, U = Angles.Direction(angle), Lo = 0 };
                        }

                        break;
                    }

                    case GridGroupKind.Concentric:
                    {
                        Vector2 center;
                        double lo, hi;
                        GridGroup? fan = _system.FindGroup(group.Center);
                        if (fan != null)
                        {
                            center = _groupCenters[fan.Id];
                            lo = fan.StartAngle;
                            hi = fan.StartAngle + fan.Steps.Sum();
                        }
                        else
                        {
                            center = AnchorPoint(group.Anchor, group.Label());
                            lo = 0;
                            hi = Math.PI / 2;
                        }

                        if (group.A0.HasValue && group.A1.HasValue)
                        {
                            lo = group.A0.Value;
                            hi = group.A1.Value;
                        }

                        if (!(hi > lo))
                        {
                            hi = lo + (2 * Math.PI);
                        }

                        _groupCenters[group.Id] = center;
                        for (int i = 0; i < axes.Count; i++)
                        {
                            double r = i < group.Radii.Count ? group.Radii[i] : 0;
                            if (!(r > 0))
                            {
                                throw new GridResolveException($"{group.Label()}: bán kính trục \"{axes[i].Name}\" phải lớn hơn 0.");
                            }

                            var carrier = new Carrier { IsCircle = true, P = center, R = r, LoneLo = lo, LoneHi = hi, Reference = (lo + hi) / 2 };
                            if (group.A0.HasValue && group.A1.HasValue)
                            {
                                carrier.Lo = lo;
                                carrier.Hi = hi;
                            }

                            _carriers[axes[i].Id] = carrier;
                        }

                        break;
                    }

                    default:
                        throw new GridResolveException($"Nhóm \"{group.KindText}\": loại không hợp lệ.");
                }
            }

            private void ResolveFreeAxis(GridAxisDef axis)
            {
                string label = $"Trục \"{axis.Name}\"";
                if (axis.Ref != null)
                {
                    Carrier source = CarrierOf(axis.Ref, label);
                    if (source.IsCircle)
                    {
                        double r = source.R + axis.Offset;
                        if (!(r > 0))
                        {
                            throw new GridResolveException($"{label}: bán kính sau khi dời không còn dương.");
                        }

                        _carriers[axis.Id] = new Carrier
                        {
                            IsCircle = true, P = source.P, R = r, Lo = source.Lo, Hi = source.Hi,
                            LoneLo = source.LoneLo, LoneHi = source.LoneHi, Reference = source.Reference,
                        };
                    }
                    else
                    {
                        _carriers[axis.Id] = new Carrier { P = source.P + (source.U.PerpendicularLeft() * axis.Offset), U = source.U, Lo = source.Lo, Hi = source.Hi };
                    }

                    return;
                }

                if (axis.Pivot != null)
                {
                    _carriers[axis.Id] = new Carrier { P = AnchorPoint(axis.Pivot, label), U = Angles.Direction(axis.Angle) };
                    return;
                }

                if (axis.Line != null && axis.Line.Count == 4)
                {
                    var a = new Vector2(axis.Line[0], axis.Line[1]);
                    var b = new Vector2(axis.Line[2], axis.Line[3]);
                    if (a.DistanceTo(b) < Tolerance.Length)
                    {
                        throw new GridResolveException($"{label}: hai đầu trùng nhau.");
                    }

                    _carriers[axis.Id] = new Carrier { P = a, U = (b - a).Normalized(), LoneLo = 0, LoneHi = a.DistanceTo(b) };
                    return;
                }

                if (axis.Arc != null && axis.Arc.Count == 5 && axis.Arc[2] > 0)
                {
                    double lo = axis.Arc[3], hi = axis.Arc[4];
                    if (!(hi > lo))
                    {
                        hi += 2 * Math.PI;
                    }

                    _carriers[axis.Id] = new Carrier
                    {
                        IsCircle = true, P = new Vector2(axis.Arc[0], axis.Arc[1]), R = axis.Arc[2],
                        LoneLo = lo, LoneHi = hi, Reference = (lo + hi) / 2,
                    };
                    return;
                }

                throw new GridResolveException($"{label}: chưa có hình.");
            }

            private Carrier CarrierOf(string axisId, string label)
            {
                if (_carriers.TryGetValue(axisId, out Carrier? carrier))
                {
                    return carrier;
                }

                throw new GridResolveException($"{label}: trục gốc \"{_system.FindAxis(axisId)?.Name ?? axisId}\" không dựng được.");
            }

            private Vector2 AnchorPoint(GridAnchor? anchor, string label)
            {
                if (anchor is null)
                {
                    throw new GridResolveException($"{label}: thiếu điểm gắn.");
                }

                if (anchor.Node != null && anchor.Node.Count == 2)
                {
                    Carrier a = CarrierOf(anchor.Node[0], label);
                    Carrier b = CarrierOf(anchor.Node[1], label);
                    List<Vector2> points = Intersect(a, b).Where(p => a.InDomain(a.Param(p), Tol.NodeMerge) && b.InDomain(b.Param(p), Tol.NodeMerge)).ToList();
                    if (points.Count == 0)
                    {
                        string names = string.Join("-", anchor.Node.Select(id => _system.FindAxis(id)?.Name ?? id));
                        throw new GridResolveException($"{label}: hai trục của nút gắn {names} không cắt nhau.");
                    }

                    return points[0];
                }

                if (anchor.Axis != null)
                {
                    Carrier axis = CarrierOf(anchor.Axis, label);
                    if (axis.IsCircle)
                    {
                        throw new GridResolveException($"{label}: chỉ gắn \"cách trục\" vào trục thẳng.");
                    }

                    return axis.P + (axis.U.PerpendicularLeft() * anchor.Offset);
                }

                if (anchor.Point != null && anchor.Point.Count == 2)
                {
                    return new Vector2(anchor.Point[0], anchor.Point[1]);
                }

                throw new GridResolveException($"{label}: điểm gắn không hợp lệ.");
            }

            private static IEnumerable<Vector2> Intersect(Carrier a, Carrier b)
            {
                if (!a.IsCircle && !b.IsCircle)
                {
                    if (CurveIntersect.LineLine(a.P, a.U, b.P, b.U, out double s, out _))
                    {
                        yield return a.At(s);
                    }

                    yield break;
                }

                if (a.IsCircle && b.IsCircle)
                {
                    foreach (Vector2 p in CurveIntersect.CircleCircle(a.P, a.R, b.P, b.R))
                    {
                        yield return p;
                    }

                    yield break;
                }

                Carrier line = a.IsCircle ? b : a;
                Carrier circle = a.IsCircle ? a : b;
                foreach (double s in CurveIntersect.LineCircle(line.P, line.U, circle.P, circle.R))
                {
                    yield return line.At(s);
                }
            }

            // ---------------------------------------------------------------- 2. độ dài tự động + bóng tên

            /// <summary>Nhóm "cùng khối" với nhóm: cùng điểm gắn, quan hệ tâm quạt ↔ cung, hoặc khai báo <see cref="GridGroup.Crosses"/>.</summary>
            private IEnumerable<GridGroup> Siblings(GridGroup group) =>
                _system.Groups.Where(h => h.Id != group.Id && (
                    (group.Anchor != null && group.Anchor.SameAs(h.Anchor))
                    || h.Center == group.Id || group.Center == h.Id
                    || group.Crosses.Contains(h.Id) || h.Crosses.Contains(group.Id)));

            /// <summary>Trục mà <paramref name="axis"/> kéo dài tới (độ dài tự động).</summary>
            private IEnumerable<string> CrossingAxes(GridAxisDef axis, int depth = 0)
            {
                if (axis.Group != null)
                {
                    GridGroup? group = _system.FindGroup(axis.Group);
                    // + trục lẻ khai báo trong Crosses (mã trục, không phải mã nhóm): lưới chuẩn hóa xref có trục xiên / trục đơn (file đối tác 02/12: trục A xiên,
                    // B một mình) — nhóm trục dọc kéo tới A / B thay vì dài mặc định 6000.
                    return group is null
                        ? Enumerable.Empty<string>()
                        : Siblings(group).SelectMany(h => _system.AxesOf(h.Id)).Select(a => a.Id)
                            .Concat(group.Crosses.Where(id => _system.FindAxis(id) is GridAxisDef a && a.Group is null));
                }

                if (axis.Ref != null && depth < 16)
                {
                    GridAxisDef? source = _system.FindAxis(axis.Ref);
                    if (source != null)
                    {
                        return CrossingAxes(source, depth + 1);
                    }
                }

                // Trục lẻ xoay quanh nút / tuyệt đối: kéo tới mọi trục thuộc nhóm.
                return _system.Axes.Where(a => a.Group != null && a.Id != axis.Id).Select(a => a.Id);
            }

            public void BuildAxes()
            {
                double over = _system.Overhang;
                foreach (GridAxisDef axis in _system.Axes)
                {
                    if (!_carriers.TryGetValue(axis.Id, out Carrier? carrier))
                    {
                        continue;
                    }

                    var hits = new List<double>();
                    foreach (string otherId in CrossingAxes(axis).Distinct())
                    {
                        if (otherId == axis.Id || !_carriers.TryGetValue(otherId, out Carrier? other))
                        {
                            continue;
                        }

                        foreach (Vector2 p in Intersect(carrier, other))
                        {
                            double t = carrier.Param(p);
                            if (carrier.InDomain(t, Tol.NodeMerge) && other.InDomain(other.Param(p), Tol.NodeMerge))
                            {
                                hits.Add(t);
                            }
                        }
                    }

                    double lo, hi;
                    Curve2? core = null;
                    if (hits.Count > 0)
                    {
                        lo = hits.Min();
                        hi = hits.Max();
                        if (hi - lo > ParamTolerance(carrier))
                        {
                            core = MakeCurve(carrier, lo, hi);
                        }
                    }
                    else
                    {
                        // Không cắt trục nào: chiều dài trục lẻ (như v1 — cả đoạn này là đường tim áp tường).
                        lo = carrier.LoneLo ?? Math.Max(0, carrier.Lo);
                        hi = carrier.LoneHi ?? (lo + _options.LoneAxisLength);
                        if (hi - lo > ParamTolerance(carrier))
                        {
                            core = MakeCurve(carrier, lo, hi);
                        }
                    }

                    double overLo = axis.StartOverhang ?? over, overHi = axis.EndOverhang ?? over;
                    double extendLo = carrier.IsCircle ? overLo / carrier.R : overLo;
                    double extendHi = carrier.IsCircle ? overHi / carrier.R : overHi;
                    bool defaultManual = axis.Group is null && axis.Ref is null && axis.Pivot is null; // nét tuyệt đối: giữ đúng hai đầu đã vẽ
                    bool startManual = axis.StartManual || (axis.StartMode is null && defaultManual);
                    bool endManual = axis.EndManual || (axis.EndMode is null && defaultManual);
                    double drawLo = startManual ? (axis.StartManual ? axis.Start : carrier.LoneLo ?? lo) : lo - extendLo;
                    double drawHi = endManual ? (axis.EndManual ? axis.End : carrier.LoneHi ?? hi) : hi + extendHi;
                    drawLo = Math.Max(drawLo, carrier.Lo);
                    drawHi = Math.Min(drawHi, carrier.Hi);
                    if (carrier.IsCircle && !double.IsInfinity(carrier.Hi - carrier.Lo) && carrier.Hi - carrier.Lo >= (2 * Math.PI) - Tolerance.Unit)
                    {
                        // Vòng tròn khép kín (a1 − a0 = 360°): trục là cả đường tròn.
                        drawLo = carrier.Lo;
                        drawHi = carrier.Lo + (2 * Math.PI);
                        core = MakeCurve(carrier, drawLo, drawHi);
                    }

                    if (carrier.IsCircle && drawHi - drawLo > 2 * Math.PI)
                    {
                        double mid = (drawLo + drawHi) / 2;
                        drawLo = mid - Math.PI;
                        drawHi = mid + Math.PI;
                    }

                    if (!(drawHi - drawLo > ParamTolerance(carrier)))
                    {
                        _result.Errors.Add($"Trục \"{axis.Name}\": hai đầu trùng nhau.");
                        continue;
                    }

                    var laidOut = new LaidOutAxis(axis, MakeCurve(carrier, drawLo, drawHi), core, carrier.P, carrier.U);
                    AddBubbles(laidOut);
                    _result.Axes.Add(laidOut);
                }
            }

            private static double ParamTolerance(Carrier carrier) => carrier.IsCircle ? Tolerance.Length / carrier.R : Tolerance.Length;

            private static Curve2 MakeCurve(Carrier carrier, double lo, double hi) =>
                carrier.IsCircle ? Curve2.Arc(carrier.P, carrier.R, lo, hi - lo) : Curve2.Line(carrier.At(lo), carrier.At(hi));

            private void AddBubbles(LaidOutAxis axis)
            {
                double radius = _options.BubbleRadius;
                if (radius <= 0 || string.IsNullOrWhiteSpace(axis.Name))
                {
                    return;
                }

                string mode = axis.Definition.Bubble ?? (_system.BubbleBothEnds ? GridAxisDef.BubbleBoth : GridAxisDef.BubbleStart);
                if (axis.Definition.Bubble is null && _system.FindGroup(axis.GroupId)?.Kind == GridGroupKind.Radial)
                {
                    mode = GridAxisDef.BubbleEnd; // quạt: mọi trục gặp nhau ở phía tâm → chỉ bóng ở đầu ngoài (G4)
                }

                if (mode == GridAxisDef.BubbleBoth || mode == GridAxisDef.BubbleStart)
                {
                    axis.Bubbles.Add(axis.Curve.Start - (axis.Curve.TangentAt(0) * radius));
                }

                if (mode == GridAxisDef.BubbleBoth || mode == GridAxisDef.BubbleEnd)
                {
                    axis.Bubbles.Add(axis.Curve.End + (axis.Curve.TangentAt(1) * radius));
                }
            }

            /// <summary>
            /// Bóng tên chồng nhau (G4) → đẩy bóng sau ra xa theo tiếp tuyến tại đầu trục, từng nửa bán kính, tối đa 6 × bán kính; bóng bị đẩy có đường
            /// gãy ngắn nối tới đầu trục (<see cref="LaidOutAxis.Leaders"/>). Đẩy hết mức vẫn chồng → cảnh báo.
            /// </summary>
            public void PushBubbles()
            {
                double radius = _options.BubbleRadius;
                if (radius <= 0)
                {
                    return;
                }

                // Mỗi bóng: trục, chỉ số, đầu trục (gốc đẩy), hướng ra ngoài, khoảng đã đẩy thêm.
                var items = new List<(LaidOutAxis Axis, int Index, Vector2 Base, Vector2 Out, double Push)>();
                foreach (LaidOutAxis axis in _result.Axes)
                {
                    for (int k = 0; k < axis.Bubbles.Count; k++)
                    {
                        bool atStart = axis.Bubbles[k].DistanceTo(axis.Curve.Start) <= axis.Bubbles[k].DistanceTo(axis.Curve.End);
                        Vector2 end = atStart ? axis.Curve.Start : axis.Curve.End;
                        Vector2 outward = atStart ? axis.Curve.TangentAt(0) * -1 : axis.Curve.TangentAt(1);
                        items.Add((axis, k, end, outward, 0));
                    }
                }

                double step = radius / 2, max = radius * 6, clear = (2 * radius) - Tolerance.Length;
                Vector2 Center(int i) => items[i].Base + (items[i].Out * (radius + items[i].Push));
                for (int j = 1; j < items.Count; j++)
                {
                    while (items[j].Push <= max && Enumerable.Range(0, j).Any(i => Center(i).DistanceTo(Center(j)) < clear))
                    {
                        var item = items[j];
                        item.Push += step;
                        items[j] = item;
                    }

                    if (items[j].Push > max)
                    {
                        var item = items[j];
                        item.Push = 0; // không tách được: giữ chỗ cũ + báo
                        items[j] = item;
                        int other = Enumerable.Range(0, j).First(i => Center(i).DistanceTo(Center(j)) < clear);
                        _result.Warnings.Add($"Bóng tên trục \"{items[other].Axis.Name}\" và \"{items[j].Axis.Name}\" chồng nhau.");
                    }
                }

                foreach (var item in items.Where(x => x.Push > 0))
                {
                    item.Axis.Bubbles[item.Index] = item.Base + (item.Out * (radius + item.Push));
                    item.Axis.Leaders.Add(new Segment2(item.Base, item.Base + (item.Out * item.Push)));
                }
            }

            // ---------------------------------------------------------------- 3. nút, nhịp, khung bao

            public void BuildNodes()
            {
                List<LaidOutAxis> axes = _result.Axes;
                for (int i = 0; i < axes.Count; i++)
                {
                    for (int j = i + 1; j < axes.Count; j++)
                    {
                        LaidOutAxis a = axes[i], b = axes[j];
                        if (a.GroupId != null && a.GroupId == b.GroupId)
                        {
                            continue; // cùng nhóm: song song / gặp nhau ở tâm quạt — không phải nút
                        }

                        foreach ((Vector2 point, double ta, double tb) in CurveIntersect.Between(a.Curve, b.Curve, Tol.NodeMerge))
                        {
                            LaidOutNode? existing = _result.Nodes.FirstOrDefault(n => n.Point.DistanceTo(point) <= Tol.NodeMerge);
                            if (existing != null)
                            {
                                foreach (string id in new[] { a.Id, b.Id }.Where(id => !existing.AxisIds.Contains(id)))
                                {
                                    existing.AxisIds.Add(id);
                                }

                                continue;
                            }

                            bool letterFirst = StartsWithLetter(b.Name) && !StartsWithLetter(a.Name);
                            LaidOutAxis first = letterFirst ? b : a, second = letterFirst ? a : b;
                            _result.Nodes.Add(new LaidOutNode(new GridNodeRef(a.Id, b.Id), point)
                            {
                                Name = $"{first.Name.Trim()}-{second.Name.Trim()}",
                                DirectionA = a.Curve.TangentAt(ta),
                                DirectionB = b.Curve.TangentAt(tb),
                            });
                        }
                    }
                }
            }

            private static bool StartsWithLetter(string name) => name.Trim().Length > 0 && char.IsLetter(name.Trim()[0]);

            public void BuildSpans()
            {
                foreach (LaidOutAxis axis in _result.Axes)
                {
                    List<(double T, LaidOutNode Node)> onAxis = _result.Nodes
                        .Where(n => n.AxisIds.Contains(axis.Id))
                        .Select(n => (axis.Curve.ClosestParameter(n.Point), n))
                        .OrderBy(x => x.Item1)
                        .ToList();
                    double minParam = Tolerance.Length / Math.Max(axis.Curve.Length, Tolerance.Length);
                    for (int k = 0; k + 1 < onAxis.Count; k++)
                    {
                        if (onAxis[k + 1].T - onAxis[k].T <= minParam)
                        {
                            continue;
                        }

                        _result.Spans.Add(new LaidOutSpan(axis.Id, onAxis[k].Node.Ref, onAxis[k + 1].Node.Ref, axis.Curve.Sub(onAxis[k].T, onAxis[k + 1].T)));
                    }
                }
            }

            public void BuildBounds()
            {
                if (_result.Axes.Count == 0)
                {
                    return;
                }

                // Phương khung = phương trục thẳng dài nhất, đưa về [-45°, 45°) để khung "nằm ngang" gần trục X nhất (như v1).
                LaidOutAxis? longest = _result.Axes.Where(a => !a.Curve.IsArc).OrderByDescending(a => a.Curve.Length).FirstOrDefault();
                double angle = 0;
                if (longest != null)
                {
                    angle = longest.Curve.TangentAt(0).Angle;
                    double quarter = Math.PI / 2;
                    angle -= quarter * Math.Floor((angle + (quarter / 2)) / quarter);
                    if (Math.Abs(angle) < 1e-12)
                    {
                        angle = 0;
                    }
                }

                double radius = Math.Max(_options.BubbleRadius, 0);
                var points = new List<Vector2>();
                foreach (LaidOutAxis axis in _result.Axes)
                {
                    points.AddRange(axis.Curve.Tessellate(Tol.ChordSagitta).Select(p => ToFrame(p, angle)));
                    foreach (Vector2 bubble in axis.Bubbles)
                    {
                        Vector2 c = ToFrame(bubble, angle);
                        points.Add(c - new Vector2(radius, radius));
                        points.Add(c + new Vector2(radius, radius));
                    }
                }

                _result.Bounds = new GridBounds(
                    angle,
                    new Vector2(points.Min(p => p.X), points.Min(p => p.Y)),
                    new Vector2(points.Max(p => p.X), points.Max(p => p.Y)));
            }
        }

        private sealed class GridResolveException : Exception
        {
            public GridResolveException(string message)
                : base(message)
            {
            }
        }
    }
}
