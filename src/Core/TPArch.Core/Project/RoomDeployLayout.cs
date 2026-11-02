using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>Loại nét trên bản vẽ triển khai: cắt (đậm), nhìn thấy, mảnh, nét đứt.</summary>
    public enum DeployStroke
    {
        Cut,
        Visible,
        Thin,
        Hidden,
    }

    public sealed class DeployLine
    {
        public DeployLine(Segment2 line, DeployStroke kind, bool previewOnly = false)
        {
            Line = line;
            Kind = kind;
            PreviewOnly = previewOnly;
        }

        public Segment2 Line { get; }

        public DeployStroke Kind { get; }

        /// <summary>Chỉ vẽ ở ô xem trước (bản vẽ thật đã có nét chép từ mặt bằng — vd. má cửa).</summary>
        public bool PreviewOnly { get; }
    }

    public sealed class DeployText
    {
        public DeployText(string text, Vector2 at, double height, double rotation = 0)
        {
            Text = text ?? string.Empty;
            At = at;
            Height = height;
            Rotation = rotation;
        }

        public string Text { get; }

        /// <summary>Tâm chữ (căn giữa).</summary>
        public Vector2 At { get; }

        public double Height { get; }

        public double Rotation { get; }
    }

    /// <summary>Ký hiệu cos: mũi tại <see cref="At"/>.</summary>
    public sealed class DeployMark
    {
        public DeployMark(Vector2 at, string cos, string name)
        {
            At = at;
            Cos = cos ?? string.Empty;
            Name = name ?? string.Empty;
        }

        public Vector2 At { get; }

        public string Cos { get; }

        public string Name { get; }
    }

    /// <summary>Lỗ mở (cửa / cửa sổ) trên tường quanh phòng — toạ độ mô hình, cao độ tuyệt đối.</summary>
    public sealed class RoomOpening
    {
        public string Code { get; set; } = string.Empty;

        public string WallId { get; set; } = string.Empty;

        public string OpeningId { get; set; } = string.Empty;

        /// <summary>Hai mép ô cửa trên tim tường.</summary>
        public Vector2 A { get; set; }

        public Vector2 B { get; set; }

        public double Bottom { get; set; }

        public double Top { get; set; }

        public double Width { get; set; }

        public double Height { get; set; }

        public double Sill { get; set; }

        public double Thickness { get; set; }

        public Vector2 Center => (A + B) / 2;

        public RoomOpening Map(Func<Vector2, Vector2> map)
        {
            var copy = (RoomOpening)MemberwiseClone();
            copy.A = map(A);
            copy.B = map(B);
            return copy;
        }
    }

    /// <summary>Đầu vào dựng bộ triển khai (toạ độ mô hình: toạ độ lưới khi phòng thuộc lưới, không thì toạ độ thật).</summary>
    public sealed class RoomDeployInput
    {
        public Room Room { get; set; } = null!;

        public List<SectionSolid> Solids { get; set; } = new List<SectionSolid>();

        public List<RoomOpening> Openings { get; set; } = new List<RoomOpening>();

        /// <summary>Cos tầng trên (null = tầng trên cùng / không rõ).</summary>
        public double? UpperLevelElevation { get; set; }

        /// <summary>Bề dày tường dày nhất quanh phòng (mm) — nới khung chép mặt bằng / đoạn mặt đứng.</summary>
        public double WallMargin { get; set; } = 250;

        public string LevelName { get; set; } = string.Empty;
    }

    /// <summary>Một hình trong khung triển khai (toạ độ cục bộ của hình; vị trí trong khung = điểm + <see cref="Offset"/>).</summary>
    public sealed class RoomViewDrawing
    {
        public const string PlanKind = "plan";

        public const string ElevationKind = "elevation";

        public const string ScenarioKind = "scenario";

        public string Kind { get; set; } = PlanKind;

        /// <summary>Tên mặt đứng (A, B…) hoặc mã kịch bản.</summary>
        public string Key { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        /// <summary>Phía đặt quanh mặt bằng (0 trên, 1 phải, 2 dưới, 3 trái) — mặt đứng.</summary>
        public int Side { get; set; }

        public List<DeployLine> Lines { get; } = new List<DeployLine>();

        /// <summary>Vùng tô đặc (phần bị cắt).</summary>
        public List<List<Vector2>> Fills { get; } = new List<List<Vector2>>();

        /// <summary>Vết tường / cột trên mặt bằng — chỉ cho xem trước (bản vẽ thật chép nét mặt bằng).</summary>
        public List<List<Vector2>> Footprints { get; } = new List<List<Vector2>>();

        public List<(Vector2 Center, double Radius)> Circles { get; } = new List<(Vector2 Center, double Radius)>();

        public List<DeployText> Texts { get; } = new List<DeployText>();

        public List<DimLine> Dims { get; } = new List<DimLine>();

        public List<DeployMark> Marks { get; } = new List<DeployMark>();

        public PlanTitleLayout? TitleLayout { get; set; }

        /// <summary>Mặt bằng: điểm mô hình ứng với gốc cục bộ (cục bộ = mô hình − gốc).</summary>
        public Vector2 ModelOrigin { get; set; }

        /// <summary>Mặt bằng: đa giác cắt nét chép (cục bộ).</summary>
        public List<Vector2> Clip { get; } = new List<Vector2>();

        public Vector2 Offset { get; set; }

        public Vector2 Min { get; set; }

        public Vector2 Max { get; set; }

        public Vector2 PlacedMin => Min + Offset;

        public Vector2 PlacedMax => Max + Offset;
    }

    public sealed class RoomDeployDrawing
    {
        public List<RoomViewDrawing> Views { get; } = new List<RoomViewDrawing>();

        /// <summary>Mặt đứng sau khi chọn lại cạnh (ghi lại vào bộ triển khai).</summary>
        public List<RoomDeployElevation> Elevations { get; } = new List<RoomDeployElevation>();

        public List<string> Warnings { get; } = new List<string>();

        public Vector2 Min { get; set; }

        public Vector2 Max { get; set; }
    }

    /// <summary>
    /// Dựng bộ triển khai phòng (TK2, thuần — test <c>RoomDeployLayoutTests</c>, spec docs/specs/project/room-deploy.md). Kết quả dùng chung cho bản vẽ thật
    /// (lớp Cad) và ô xem trước (WPF) → xem trước = bản vẽ.
    /// </summary>
    public static class RoomDeployRules
    {
        /// <summary>Lệch hướng cạnh cũ so với hướng nhìn đã lưu tối đa để giữ cạnh (độ).</summary>
        public const double KeepAngle = 20;

        /// <summary>Chiều cao mặt cắt mặt bằng phòng (trên sàn hoàn thiện).</summary>
        public const double PlanCutHeight = 1000;

        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>Tên bộ / mặt bằng: tên riêng, không thì "số tên phòng".</summary>
        public static string RoomTitle(Room room, RoomDeploy deploy)
        {
            if (!string.IsNullOrWhiteSpace(deploy?.Title))
            {
                return deploy!.Title.Trim();
            }

            return ((room?.Number ?? string.Empty) + " " + (room?.Name ?? string.Empty)).Trim().ToUpper(Invariant);
        }

        /// <summary>Nhãn cạnh cho bảng: "Cạnh 3 · 4000".</summary>
        public static string EdgeLabel(RoomEdge edge) =>
            "Cạnh " + (edge.Index + 1).ToString(Invariant) + " · " + Math.Round(edge.Length).ToString("0", Invariant);

        /// <summary>Bốn mặt đứng gợi ý (A–D) của phòng.</summary>
        public static List<RoomDeployElevation> DefaultElevations(RoomAnalysis analysis) =>
            (analysis ?? throw new ArgumentNullException(nameof(analysis))).Elevations
                .Select(p => new RoomDeployElevation { Name = p.Name, EdgeIndex = p.EdgeIndex, LookAngle = p.Look.Angle, Enabled = true })
                .ToList();

        /// <summary>
        /// Mặt đứng đã lưu theo biên hiện tại: cạnh cũ còn đúng hướng → giữ; không → cạnh có hướng gần nhất (≤ 45°, ưu tiên cạnh dài) + cảnh báo; không còn cạnh
        /// nào → tắt. Danh sách rỗng → 4 mặt đứng gợi ý.
        /// </summary>
        public static List<RoomDeployElevation> ResolveElevations(RoomAnalysis analysis, IEnumerable<RoomDeployElevation>? saved, ICollection<string>? warnings = null)
        {
            if (analysis is null)
            {
                throw new ArgumentNullException(nameof(analysis));
            }

            List<RoomDeployElevation> list = (saved ?? Enumerable.Empty<RoomDeployElevation>()).Where(e => e != null).Select(e => e.Clone()).ToList();
            if (list.Count == 0)
            {
                return DefaultElevations(analysis);
            }

            foreach (RoomDeployElevation e in list)
            {
                if (e.EdgeIndex >= 0 && e.EdgeIndex < analysis.Edges.Count
                    && AngleBetween(analysis.Edges[e.EdgeIndex].Outward.Angle, e.LookAngle) <= KeepAngle * Math.PI / 180)
                {
                    e.LookAngle = analysis.Edges[e.EdgeIndex].Outward.Angle;
                    continue;
                }

                RoomEdge? best = analysis.Edges
                    .Where(x => AngleBetween(x.Outward.Angle, e.LookAngle) <= (Math.PI / 4) + 1e-9)
                    .OrderBy(x => Math.Round(AngleBetween(x.Outward.Angle, e.LookAngle), 3))
                    .ThenByDescending(x => x.Length)
                    .FirstOrDefault();
                if (best is null)
                {
                    if (e.Enabled)
                    {
                        warnings?.Add($"Mặt đứng {e.Name}: không còn cạnh nào nhìn theo hướng cũ — đã tắt (chọn cạnh khác ở bảng Triển khai).");
                    }

                    e.Enabled = false;
                    continue;
                }

                if (e.Enabled)
                {
                    warnings?.Add($"Mặt đứng {e.Name}: biên phòng đổi — chọn lại {EdgeLabel(best).ToLower(Invariant)}.");
                }

                e.EdgeIndex = best.Index;
                e.LookAngle = best.Outward.Angle;
            }

            return list;
        }

        /// <summary>
        /// Cửa / cửa sổ mở ra phòng: tâm ô cửa (trên tim tường) cách biên phòng ≤ nửa bề dày tường + 30 mm (như <see cref="RoomRules.OpeningArea"/>); tường khác tầng bỏ qua.
        /// Toạ độ theo tường (thường là toạ độ thật) — đổi sang toạ độ mô hình bằng <see cref="RoomOpening.Map"/>.
        /// </summary>
        public static List<RoomOpening> Openings(Room room, IEnumerable<Wall> walls, Func<WallOpening, string>? codeOf = null)
        {
            var result = new List<RoomOpening>();
            if (room is null)
            {
                return result;
            }

            List<Segment2> edges = Polyline2.Segments(room.Points, true);
            if (edges.Count == 0)
            {
                return result;
            }

            foreach (Wall wall in walls ?? Enumerable.Empty<Wall>())
            {
                if (wall?.Openings is null || wall.Openings.Count == 0
                    || (!string.IsNullOrEmpty(room.LevelId) && !string.IsNullOrEmpty(wall.LevelId) && wall.LevelId != room.LevelId))
                {
                    continue;
                }

                List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
                if (path.Count < 2)
                {
                    continue;
                }

                var frame = new WallPathFrame(path, wall.Closed);
                foreach (WallOpening opening in wall.Openings)
                {
                    if (opening.Width <= 0 || opening.Height <= 0 || !frame.Locate(opening.Station, out int segment, out double t))
                    {
                        continue;
                    }

                    Vector2 center = frame.PointAt(segment, t, wall.CenterOffset);
                    if (edges.Min(e => e.DistanceTo(center)) > (wall.Thickness / 2) + 30)
                    {
                        continue;
                    }

                    Vector2 dir = frame.Direction(segment);
                    double bottom = wall.BaseElevation + Math.Max(0, opening.SillHeight);
                    string code = codeOf?.Invoke(opening) ?? string.Empty;
                    result.Add(new RoomOpening
                    {
                        Code = string.IsNullOrWhiteSpace(code) ? opening.Name ?? string.Empty : code.Trim(),
                        WallId = wall.Id ?? string.Empty,
                        OpeningId = opening.Id ?? string.Empty,
                        A = center - (dir * (opening.Width / 2)),
                        B = center + (dir * (opening.Width / 2)),
                        Bottom = bottom,
                        Top = bottom + opening.Height,
                        Width = opening.Width,
                        Height = opening.Height,
                        Sill = Math.Max(0, opening.SillHeight),
                        Thickness = wall.Thickness,
                    });
                }
            }

            return result;
        }

        /// <summary>Dựng mặt bằng + các mặt đứng bật + mặt bằng kịch bản, xếp theo <see cref="RoomDeploy.Layout"/>.</summary>
        /// <param name="textHeight">Cao chữ trên bản vẽ (mm thật = cao chữ giấy × tỷ lệ).</param>
        /// <param name="templates">Kịch bản cho mặt bằng thêm (mã, tên) — theo thứ tự <see cref="RoomDeploy.PlanTemplateIds"/>.</param>
        public static RoomDeployDrawing Build(RoomDeployInput input, RoomDeploy deploy, double textHeight, IReadOnlyList<(string Id, string Name)>? templates = null)
        {
            if (input?.Room is null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (deploy is null)
            {
                throw new ArgumentNullException(nameof(deploy));
            }

            if (!(textHeight > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(textHeight));
            }

            var drawing = new RoomDeployDrawing();
            RoomAnalysis analysis = RoomGeometry.Analyze(input.Room.Points);
            drawing.Elevations.AddRange(ResolveElevations(analysis, deploy.Elevations, drawing.Warnings));
            string scaleText = ViewRules.ScaleText(deploy.Scale);

            RoomViewDrawing plan = Plan(input, analysis, deploy, drawing.Elevations, textHeight, scaleText);
            drawing.Views.Add(plan);
            foreach (RoomDeployElevation e in drawing.Elevations.Where(e => e.Enabled))
            {
                drawing.Views.Add(Elevation(input, analysis, deploy, e, textHeight, scaleText));
            }

            foreach (string id in deploy.PlanTemplateIds)
            {
                (string Id, string Name) template = (templates ?? Array.Empty<(string, string)>()).FirstOrDefault(x => x.Id == id);
                if (string.IsNullOrEmpty(template.Id))
                {
                    drawing.Warnings.Add("Có kịch bản mặt bằng đã xóa — bỏ hình đó.");
                    continue;
                }

                drawing.Views.Add(ScenarioPlan(input, analysis, deploy, template.Id, template.Name, textHeight, scaleText));
            }

            Arrange(drawing.Views, deploy, textHeight);
            if (drawing.Views.Count > 0)
            {
                drawing.Min = new Vector2(drawing.Views.Min(v => v.PlacedMin.X), drawing.Views.Min(v => v.PlacedMin.Y));
                drawing.Max = new Vector2(drawing.Views.Max(v => v.PlacedMax.X), drawing.Views.Max(v => v.PlacedMax.Y));
            }

            return drawing;
        }

        // ---------- Mặt bằng ----------

        private static RoomViewDrawing Plan(RoomDeployInput input, RoomAnalysis analysis, RoomDeploy deploy, IReadOnlyList<RoomDeployElevation> elevations,
            double t, string scaleText)
        {
            Room room = input.Room;
            RoomViewDrawing view = PlanBase(input, analysis, RoomViewDrawing.PlanKind);
            view.Title = "MẶT BẰNG " + RoomTitle(room, deploy);
            List<Vector2> local = analysis.Points.Select(p => p - view.ModelOrigin).ToList();
            double margin = Math.Max(0, input.WallMargin);

            if (deploy.ShowDims)
            {
                PlanDims(view, local, analysis.AxisAngle, margin, t);
            }

            // Ký hiệu mặt đứng ở chỗ đặt tag (luôn trong phòng): vòng tròn + mũi tên tô theo hướng nhìn + chữ A/B/C/D.
            List<RoomDeployElevation> shown = elevations.Where(e => e.Enabled).ToList();
            if (shown.Count > 0)
            {
                Vector2 c = RoomGeometry.LabelPoint(local);
                double r = t * 2.2;
                view.Circles.Add((c, r));
                foreach (RoomDeployElevation e in shown)
                {
                    var look = new Vector2(Math.Cos(e.LookAngle), Math.Sin(e.LookAngle));
                    Vector2 side = look.PerpendicularLeft();
                    view.Fills.Add(new List<Vector2> { c + (look * (r * 1.8)), c + (look * (r * 0.95)) + (side * (r * 0.7)), c + (look * (r * 0.95)) - (side * (r * 0.7)) });
                    view.Texts.Add(new DeployText(e.Name, c + (look * (r * 0.5)), t * 0.9));
                }
            }

            if (deploy.ShowTitles)
            {
                view.TitleLayout = TitleBelow(view, view.Title, scaleText, t);
            }

            Measure(view, t);
            return view;
        }

        private static RoomViewDrawing ScenarioPlan(RoomDeployInput input, RoomAnalysis analysis, RoomDeploy deploy, string templateId, string templateName,
            double t, string scaleText)
        {
            RoomViewDrawing view = PlanBase(input, analysis, RoomViewDrawing.ScenarioKind);
            view.Key = templateId;
            view.Title = ((templateName ?? string.Empty).Trim().ToUpper(Invariant) + " " + RoomTitle(input.Room, deploy)).Trim();
            if (deploy.ShowTitles)
            {
                view.TitleLayout = TitleBelow(view, view.Title, scaleText, t);
            }

            Measure(view, t);
            return view;
        }

        /// <summary>Biên phòng (nét mảnh), vết tường / cột ở cao 1 m trên sàn (xem trước), lỗ mở, đa giác cắt nới bề dày tường.</summary>
        private static RoomViewDrawing PlanBase(RoomDeployInput input, RoomAnalysis analysis, string kind)
        {
            Room room = input.Room;
            var view = new RoomViewDrawing { Kind = kind, ModelOrigin = analysis.Centroid };
            Vector2 o = view.ModelOrigin;
            List<Vector2> local = analysis.Points.Select(p => p - o).ToList();
            double margin = Math.Max(0, input.WallMargin);
            foreach (Segment2 edge in Polyline2.Segments(local, true))
            {
                view.Lines.Add(new DeployLine(edge, DeployStroke.Thin));
            }

            view.Clip.AddRange(Polyline2.Offset(local, true, -(margin + 50), 4 * (margin + 50)));
            (Vector2 min, Vector2 max) = Box(analysis.Points, margin + 50);
            double cut = room.FloorElevation + PlanCutHeight;
            foreach (SectionSolid solid in input.Solids)
            {
                if ((solid.Kind != SolidKinds.Wall && solid.Kind != SolidKinds.Column) || solid.Bottom > cut || solid.Top < cut || !Overlaps(solid.Footprint, min, max))
                {
                    continue;
                }

                view.Footprints.Add(solid.Footprint.Select(p => p - o).ToList());
            }

            foreach (RoomOpening opening in input.Openings)
            {
                Vector2 dir = (opening.B - opening.A).Normalized();
                Vector2 n = dir.PerpendicularLeft() * (Math.Max(opening.Thickness, 50) / 2);
                Vector2 a = opening.A - o;
                Vector2 b = opening.B - o;
                view.Lines.Add(new DeployLine(new Segment2(a + n, a - n), DeployStroke.Thin, previewOnly: true)); // hai má cửa
                view.Lines.Add(new DeployLine(new Segment2(b + n, b - n), DeployStroke.Thin, previewOnly: true));
            }

            return view;
        }

        /// <summary>Dim mặt bằng theo trục chính phòng: chuỗi các đỉnh + tổng, phía dưới và phía trái.</summary>
        private static void PlanDims(RoomViewDrawing view, List<Vector2> local, double axis, double margin, double t)
        {
            var u = new Vector2(Math.Cos(axis), Math.Sin(axis));
            Vector2 v = u.PerpendicularLeft();
            List<double> su = Distinct(local.Select(p => p.Dot(u)));
            List<double> sv = Distinct(local.Select(p => p.Dot(v)));
            double row = sv.First() - margin - (t * 2.5);
            double column = su.First() - margin - (t * 2.5);
            AddChain(view, su, s => (u * s) + (v * row), v * -1, t, axis);
            AddChain(view, sv, s => (u * column) + (v * s), u * -1, t, axis + (Math.PI / 2));
        }

        /// <summary>Chuỗi dim + dim tổng (khi có ≥ 3 điểm) lùi ra ngoài theo <paramref name="outward"/>.</summary>
        private static void AddChain(RoomViewDrawing view, List<double> stations, Func<double, Vector2> at, Vector2 outward, double t, double angle)
        {
            if (stations.Count < 2)
            {
                return;
            }

            double rotation = Readable(angle);
            for (int i = 0; i + 1 < stations.Count; i++)
            {
                view.Dims.Add(Dim(at(stations[i]), at(stations[i + 1]), outward, t, rotation));
            }

            if (stations.Count > 2)
            {
                Vector2 shift = outward * (t * 2.5);
                view.Dims.Add(Dim(at(stations[0]) + shift, at(stations[stations.Count - 1]) + shift, outward, t, rotation));
            }
        }

        private static DimLine Dim(Vector2 a, Vector2 b, Vector2 outward, double t, double rotation) => new DimLine
        {
            A = a,
            B = b,
            Text = Math.Round(a.DistanceTo(b)).ToString("0", Invariant),
            TextAt = ((a + b) / 2) - (outward * (t * 0.8)),
            Vertical = Math.Abs(Math.Sin(rotation)) > 0.7,
            TextRotation = rotation,
        };

        // ---------- Mặt đứng ----------

        private static RoomViewDrawing Elevation(RoomDeployInput input, RoomAnalysis analysis, RoomDeploy deploy, RoomDeployElevation e, double t, string scaleText)
        {
            Room room = input.Room;
            RoomEdge edge = analysis.Edges[e.EdgeIndex];
            Vector2 n = edge.Outward;
            Vector2 u = edge.Direction;
            var view = new RoomViewDrawing
            {
                Kind = RoomViewDrawing.ElevationKind,
                Key = e.Name,
                Title = "MẶT ĐỨNG " + e.Name,
                Side = RoomGeometry.NearestSide(analysis.AxisAngle, n),
            };

            // Đường nhìn song song cạnh, ở nửa chiều sâu phòng tính từ giữa cạnh → cắt tường hai bên, nhìn thấy tường cạnh đó.
            Vector2 mid = (edge.Start + edge.End) / 2;
            double depth = InwardDepth(analysis.Points, mid, n);
            Vector2 linePoint = mid - (n * (depth / 2));
            double margin = Math.Max(0, input.WallMargin);
            List<double> stations = analysis.Points.Select(p => (p - linePoint).Dot(u)).ToList();
            double rlo = stations.Min();
            double rhi = stations.Max();
            double lo = rlo - margin - 50;
            double hi = rhi + margin + 50;
            double length = hi - lo;
            double roomDepth = analysis.Points.Max(p => (p - linePoint).Dot(n));
            (Vector2 boxMin, Vector2 boxMax) = Box(analysis.Points, margin + 300);
            List<SectionSolid> solids = input.Solids.Where(s => Overlaps(s.Footprint, boxMin, boxMax)).ToList();
            SectionDrawing cut = SectionCutter.Build(linePoint + (u * lo), linePoint + (u * hi), false, solids, cut: true, maxDepth: roomDepth + 50);

            double floor = room.FloorElevation;
            double y0 = Math.Min(room.StructuralFloorElevation, floor) - 300;
            double ceilingTop = room.CeilingElevation + Math.Max(0, room.CeilingThickness);
            double y1 = Math.Max(input.UpperLevelElevation.HasValue ? input.UpperLevelElevation.Value + 300 : ceilingTop + 600, ceilingTop + 300);
            Vector2 Local(Vector2 p) => new Vector2(p.X, p.Y - floor);
            foreach (SectionRect rect in cut.Cuts)
            {
                double ry0 = Math.Max(rect.Y0, y0);
                double ry1 = Math.Min(rect.Y1, y1);
                if (ry1 - ry0 < SectionCutter.Tol)
                {
                    continue;
                }

                view.Fills.Add(new List<Vector2>
                {
                    Local(new Vector2(rect.X0, ry0)), Local(new Vector2(rect.X1, ry0)), Local(new Vector2(rect.X1, ry1)), Local(new Vector2(rect.X0, ry1)),
                });
            }

            foreach ((IEnumerable<Segment2> lines, DeployStroke kind) in new[] { (cut.CutOutline.AsEnumerable(), DeployStroke.Cut), (cut.Beyond, DeployStroke.Visible) })
            {
                foreach (Segment2 line in lines)
                {
                    if (ClipSegment(line, 0, length, y0, y1) is Segment2 clipped)
                    {
                        view.Lines.Add(new DeployLine(new Segment2(Local(clipped.Start), Local(clipped.End)), kind));
                    }
                }
            }

            // Lòng phòng trên khung: X = dài − (s − lo) (nhìn phải, SectionRules.DrawingX).
            double X(double s) => length - (s - lo);
            double xr0 = X(rhi);
            double xr1 = X(rlo);
            double finish = Math.Max(0, room.FloorFinishThickness);
            double ceiling = room.CeilingHeight;
            view.Lines.Add(new DeployLine(new Segment2(new Vector2(xr0, 0), new Vector2(xr1, 0)), DeployStroke.Cut));
            if (finish > SectionCutter.Tol)
            {
                view.Lines.Add(new DeployLine(new Segment2(new Vector2(xr0, -finish), new Vector2(xr1, -finish)), DeployStroke.Thin));
            }

            view.Lines.Add(new DeployLine(new Segment2(new Vector2(xr0, ceiling), new Vector2(xr1, ceiling)), DeployStroke.Visible));
            if (room.CeilingThickness > SectionCutter.Tol)
            {
                view.Lines.Add(new DeployLine(new Segment2(new Vector2(xr0, ceiling + room.CeilingThickness), new Vector2(xr1, ceiling + room.CeilingThickness)),
                    DeployStroke.Hidden));
            }

            // Cửa trên tường nhìn thấy (song song đường nhìn, trong lòng phòng): mã kiểu + mép cho dim.
            var xs = new List<double> { xr0, xr1 };
            var ys = new List<double> { 0, ceiling };
            foreach (RoomOpening opening in input.Openings)
            {
                Vector2 dir = (opening.B - opening.A).Normalized();
                double d = (opening.Center - linePoint).Dot(n);
                if (Math.Abs(dir.Dot(u)) < 0.9 || d <= 0 || d > roomDepth + margin + 50)
                {
                    continue;
                }

                double xa = X((opening.A - linePoint).Dot(u));
                double xb = X((opening.B - linePoint).Dot(u));
                double left = Math.Max(xr0, Math.Min(xa, xb));
                double right = Math.Min(xr1, Math.Max(xa, xb));
                if (right - left < SectionCutter.Tol)
                {
                    continue;
                }

                double bottom = opening.Bottom - floor;
                double top = opening.Top - floor;
                xs.Add(left);
                xs.Add(right);
                if (bottom > SectionCutter.Tol && bottom < ceiling)
                {
                    ys.Add(bottom);
                }

                if (top < ceiling - SectionCutter.Tol)
                {
                    ys.Add(top);
                }

                if (deploy.ShowOpeningCodes && opening.Code.Length > 0)
                {
                    view.Texts.Add(new DeployText(opening.Code, new Vector2((left + right) / 2, Math.Min(top, ceiling) - (t * 1.2)), t));
                }
            }

            if (deploy.ShowDims)
            {
                double row = (y0 - floor) - (t * 2.5);
                AddChain(view, Distinct(xs.Where(x => x >= xr0 - SectionCutter.Tol && x <= xr1 + SectionCutter.Tol)), x => new Vector2(x, row), new Vector2(0, -1), t, 0);
                double column = xr0 - margin - (t * 2.5);
                AddChain(view, Distinct(ys), y => new Vector2(column, y), new Vector2(-1, 0), t, Math.PI / 2);
            }

            if (deploy.ShowLevels)
            {
                double markX = xr1 + margin + (t * 2);
                view.Marks.Add(new DeployMark(new Vector2(markX, 0), ProjectRules.FormatCos(floor), "SÀN"));
                view.Marks.Add(new DeployMark(new Vector2(markX, ceiling), ProjectRules.FormatCos(room.CeilingElevation), "TRẦN"));
            }

            if (deploy.ShowTitles)
            {
                view.TitleLayout = TitleBelow(view, view.Title, scaleText, t);
            }

            Measure(view, t);
            return view;
        }

        /// <summary>Khoảng từ điểm giữa cạnh đi vào trong phòng (ngược pháp tuyến) tới biên đối diện gần nhất; không cắt → bề sâu phòng theo phương đó.</summary>
        public static double InwardDepth(IReadOnlyList<Vector2> polygon, Vector2 from, Vector2 outward)
        {
            Vector2 dir = -outward;
            Vector2 origin = from + (dir * 1);
            double best = double.MaxValue;
            for (int i = 0; i < polygon.Count; i++)
            {
                var edge = new Segment2(polygon[i], polygon[(i + 1) % polygon.Count]);
                var ray = new Segment2(origin, origin + dir);
                if (ray.TryIntersectLines(edge, out _, out double tRay, out double tEdge) && tRay > Tolerance.Length && tEdge >= -1e-9 && tEdge <= 1 + 1e-9)
                {
                    best = Math.Min(best, tRay + 1);
                }
            }

            if (best < double.MaxValue)
            {
                return best;
            }

            double extent = polygon.Max(p => (from - p).Dot(outward));
            return Math.Max(extent, 100);
        }

        // ---------- Xếp hình ----------

        /// <summary>Quanh mặt bằng: A trên, B phải, C dưới, D trái (đẩy ra tới khi không chồng hình đã đặt); hàng ngang: nối tiếp, chân thẳng hàng. Kịch bản: hàng bên phải.</summary>
        private static void Arrange(List<RoomViewDrawing> views, RoomDeploy deploy, double t)
        {
            double gap = deploy.Gap > 0 ? deploy.Gap : t * 6;
            RoomViewDrawing plan = views[0];
            plan.Offset = Vector2.Zero;
            var placed = new List<RoomViewDrawing> { plan };
            List<RoomViewDrawing> elevations = views.Where(v => v.Kind == RoomViewDrawing.ElevationKind).ToList();
            List<RoomViewDrawing> scenarios = views.Where(v => v.Kind == RoomViewDrawing.ScenarioKind).ToList();
            if (deploy.Layout == RoomDeployLayouts.Row)
            {
                double x = plan.Max.X + gap;
                foreach (RoomViewDrawing view in elevations.Concat(scenarios))
                {
                    view.Offset = new Vector2(x - view.Min.X, plan.Min.Y - view.Min.Y);
                    x = view.PlacedMax.X + gap;
                }

                return;
            }

            foreach (RoomViewDrawing view in elevations.OrderBy(v => v.Side == 1 || v.Side == 3 ? 1 : 0))
            {
                Vector2 step;
                switch (view.Side)
                {
                    case 0:
                        view.Offset = new Vector2(((plan.Min.X + plan.Max.X) / 2) - ((view.Min.X + view.Max.X) / 2), plan.Max.Y + gap - view.Min.Y);
                        step = new Vector2(0, 1);
                        break;
                    case 1:
                        view.Offset = new Vector2(plan.Max.X + gap - view.Min.X, ((plan.Min.Y + plan.Max.Y) / 2) - ((view.Min.Y + view.Max.Y) / 2));
                        step = new Vector2(1, 0);
                        break;
                    case 2:
                        view.Offset = new Vector2(((plan.Min.X + plan.Max.X) / 2) - ((view.Min.X + view.Max.X) / 2), plan.Min.Y - gap - view.Max.Y);
                        step = new Vector2(0, -1);
                        break;
                    default:
                        view.Offset = new Vector2(plan.Min.X - gap - view.Max.X, ((plan.Min.Y + plan.Max.Y) / 2) - ((view.Min.Y + view.Max.Y) / 2));
                        step = new Vector2(-1, 0);
                        break;
                }

                for (int guard = 0; guard < 200 && placed.Any(p => Overlap(p, view, gap / 2)); guard++)
                {
                    view.Offset += step * gap;
                }

                placed.Add(view);
            }

            if (scenarios.Count > 0)
            {
                double right = placed.Max(v => v.PlacedMax.X) + (gap * 2);
                double top = placed.Max(v => v.PlacedMax.Y);
                foreach (RoomViewDrawing view in scenarios)
                {
                    view.Offset = new Vector2(right - view.Min.X, top - view.Max.Y);
                    right = view.PlacedMax.X + gap;
                }
            }
        }

        private static bool Overlap(RoomViewDrawing a, RoomViewDrawing b, double pad) =>
            a.PlacedMin.X - pad < b.PlacedMax.X && b.PlacedMin.X - pad < a.PlacedMax.X
            && a.PlacedMin.Y - pad < b.PlacedMax.Y && b.PlacedMin.Y - pad < a.PlacedMax.Y;

        // ---------- Chung ----------

        /// <summary>Tên hình dưới hình: chữ 2 × cao chữ, gạch chân đôi, tỷ lệ dưới (như khung mặt bằng / trích đoạn).</summary>
        private static PlanTitleLayout TitleBelow(RoomViewDrawing view, string title, string scaleText, double t)
        {
            Measure(view, t);
            double cx = (view.Min.X + view.Max.X) / 2;
            double titleHeight = t * 2;
            double titleY = view.Min.Y - (t * 2) - (titleHeight / 2);
            double half = ViewRules.EstimateWidth(title, titleHeight) / 2;
            double underlineY = titleY - (titleHeight * 0.75);
            return new PlanTitleLayout
            {
                Title = title,
                ScaleText = scaleText ?? string.Empty,
                TitleHeight = titleHeight,
                TitleCenter = new Vector2(cx, titleY),
                Underline = new Segment2(new Vector2(cx - half, underlineY), new Vector2(cx + half, underlineY)),
                ScaleHeight = t,
                ScaleCenter = new Vector2(cx, underlineY - (t * 1.3)),
            };
        }

        /// <summary>Khung bao cục bộ của mọi thứ vẽ trong hình (chữ ước bề rộng).</summary>
        private static void Measure(RoomViewDrawing view, double t)
        {
            var points = new List<Vector2>();
            points.AddRange(view.Lines.SelectMany(l => new[] { l.Line.Start, l.Line.End }));
            points.AddRange(view.Fills.SelectMany(f => f));
            points.AddRange(view.Footprints.SelectMany(f => f));
            foreach ((Vector2 c, double r) in view.Circles)
            {
                points.Add(c - new Vector2(r, r));
                points.Add(c + new Vector2(r, r));
            }

            foreach (DeployText text in view.Texts)
            {
                double half = ViewRules.EstimateWidth(text.Text, text.Height) / 2;
                points.Add(text.At - new Vector2(half, text.Height));
                points.Add(text.At + new Vector2(half, text.Height));
            }

            foreach (DimLine dim in view.Dims)
            {
                points.Add(dim.A);
                points.Add(dim.B);
                points.Add(dim.TextAt - new Vector2(t, t));
                points.Add(dim.TextAt + new Vector2(t, t));
            }

            foreach (DeployMark mark in view.Marks)
            {
                points.Add(mark.At);
                points.Add(mark.At + new Vector2(ViewRules.EstimateWidth(mark.Cos, t) + (t * 1.5), t * 2));
            }

            if (view.TitleLayout is PlanTitleLayout title)
            {
                double half = ViewRules.EstimateWidth(title.Title, title.TitleHeight) / 2;
                points.Add(title.TitleCenter + new Vector2(-half, title.TitleHeight));
                points.Add(title.TitleCenter + new Vector2(half, 0));
                points.Add(title.ScaleCenter - new Vector2(0, title.ScaleHeight));
            }

            if (points.Count == 0)
            {
                view.Min = Vector2.Zero;
                view.Max = Vector2.Zero;
                return;
            }

            view.Min = new Vector2(points.Min(p => p.X), points.Min(p => p.Y));
            view.Max = new Vector2(points.Max(p => p.X), points.Max(p => p.Y));
        }

        /// <summary>Cắt đoạn thẳng vào hình chữ nhật (Liang–Barsky); null = nằm ngoài.</summary>
        public static Segment2? ClipSegment(Segment2 segment, double x0, double x1, double y0, double y1)
        {
            double t0 = 0;
            double t1 = 1;
            Vector2 d = segment.Vector;
            double[] p = { -d.X, d.X, -d.Y, d.Y };
            double[] q = { segment.Start.X - x0, x1 - segment.Start.X, segment.Start.Y - y0, y1 - segment.Start.Y };
            for (int i = 0; i < 4; i++)
            {
                if (Math.Abs(p[i]) < 1e-12)
                {
                    if (q[i] < -1e-9)
                    {
                        return null;
                    }

                    continue;
                }

                double r = q[i] / p[i];
                if (p[i] < 0)
                {
                    t0 = Math.Max(t0, r);
                }
                else
                {
                    t1 = Math.Min(t1, r);
                }
            }

            if (t1 - t0 < 1e-9)
            {
                return null;
            }

            var clipped = new Segment2(segment.PointAt(t0), segment.PointAt(t1));
            return clipped.Length < SectionCutter.Tol ? (Segment2?)null : clipped;
        }

        private static (Vector2 Min, Vector2 Max) Box(IReadOnlyList<Vector2> points, double grow) =>
            (new Vector2(points.Min(p => p.X) - grow, points.Min(p => p.Y) - grow), new Vector2(points.Max(p => p.X) + grow, points.Max(p => p.Y) + grow));

        private static bool Overlaps(IReadOnlyList<Vector2> footprint, Vector2 min, Vector2 max) =>
            footprint.Count > 0 && footprint.Max(p => p.X) >= min.X && footprint.Min(p => p.X) <= max.X
            && footprint.Max(p => p.Y) >= min.Y && footprint.Min(p => p.Y) <= max.Y;

        /// <summary>Sắp xếp, bỏ trùng (≤ 1 mm).</summary>
        private static List<double> Distinct(IEnumerable<double> values)
        {
            var result = new List<double>();
            foreach (double value in values.OrderBy(v => v))
            {
                if (result.Count == 0 || value - result[result.Count - 1] > 1)
                {
                    result.Add(value);
                }
            }

            return result;
        }

        private static double AngleBetween(double a, double b)
        {
            double d = Math.Abs(a - b) % (2 * Math.PI);
            return d > Math.PI ? (2 * Math.PI) - d : d;
        }

        /// <summary>Góc chữ đọc được (−90° … 90°].</summary>
        private static double Readable(double angle)
        {
            double a = angle % (2 * Math.PI);
            if (a <= -Math.PI / 2)
            {
                a += 2 * Math.PI;
            }

            if (a > Math.PI * 1.5)
            {
                a -= 2 * Math.PI;
            }

            return a > (Math.PI / 2) + 1e-9 ? a - Math.PI : a;
        }
    }
}
