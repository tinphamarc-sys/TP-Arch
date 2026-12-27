using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Khung mặt cắt (P2c-5, spec project/README.md "Khung mặt cắt"): đường cắt A-A trên mặt bằng → khung đứng gồm vạch cos các tầng
    /// (ký hiệu cos + tên tầng), trục bị cắt (bóng tên + dim số thật), dim cao tầng, tên "MẶT CẮT A-A" + tỷ lệ.
    /// Tường / sàn / dầm bị cắt vẽ ở P5. Toạ độ khung: X = dọc đường cắt (trái → phải theo hướng nhìn), Y = cos (mm, 0 = ±0.000).
    /// </summary>
    [DataContract]
    public sealed class SectionView
    {
        public SectionView()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Ký hiệu mặt cắt: "A" → "MẶT CẮT A-A".</summary>
        [DataMember(Name = "name", Order = 2)]
        public string Name { get; set; } = null!;

        /// <summary>Tên tự đặt; rỗng = "MẶT CẮT A-A".</summary>
        [DataMember(Name = "title", Order = 3)]
        public string Title { get; set; } = null!;

        [DataMember(Name = "startX", Order = 4)]
        public double StartX { get; set; }

        [DataMember(Name = "startY", Order = 5)]
        public double StartY { get; set; }

        [DataMember(Name = "endX", Order = 6)]
        public double EndX { get; set; }

        [DataMember(Name = "endY", Order = 7)]
        public double EndY { get; set; }

        /// <summary>Nhìn về phía TRÁI của chiều đầu → cuối đường cắt (mũi tên trên mặt bằng chỉ phía này).</summary>
        [DataMember(Name = "lookLeft", Order = 8)]
        public bool LookLeft { get; set; }

        /// <summary>Tỷ lệ ghi dưới tên (1:n); 0 = theo Cài đặt.</summary>
        [DataMember(Name = "scale", Order = 9)]
        public double Scale { get; set; }

        /// <summary>Handle đường cắt trên mặt bằng; Cập nhật đọc lại vị trí / góc / chiều dài của đường cắt.</summary>
        [DataMember(Name = "cutHandle", Order = 10)]
        public long CutHandle { get; set; }

        /// <summary><see cref="SectionKinds"/> (R5b): mặt cắt (cắt cấu kiện) / mặt đứng (chỉ hình chiếu). Bản cũ = mặt cắt.</summary>
        [DataMember(Name = "kind", Order = 11, EmitDefaultValue = false)]
        public string Kind { get; set; } = null!;

        /// <summary>Vẽ cấu kiện (tường / cột / dầm / sàn) bị cắt + nhìn thấy phía sau (R5b). Tắt = chỉ khung cos + trục như P2c-5.</summary>
        [DataMember(Name = "solids", Order = 12)]
        public bool ShowSolids { get; set; }

        /// <summary>
        /// Đường cắt GÃY (V6-2): đỉnh x0, y0, x1, y1… (toạ độ thật). Rỗng = đường thẳng Start → End. Có gãy thì Start / End = đường thẳng tương đương
        /// (<see cref="SectionPaths.Equivalent"/>) cho vạch cos / trục / tên.
        /// </summary>
        [DataMember(Name = "path", Order = 13, EmitDefaultValue = false)]
        public List<double> Path { get; set; } = null!;

        /// <summary>Mặt bằng đã quét dùng cho mặt cắt (V6-3, <see cref="PlanScan.Id"/>). Rỗng = cách cũ (mọi tầng theo lưới trục).</summary>
        [DataMember(Name = "plans", Order = 14, EmitDefaultValue = false)]
        public List<string> PlanIds { get; set; } = null!;

        /// <summary>Chữ ở đầu cuối khi khác đầu kia (A – A'); rỗng = như <see cref="Name"/>.</summary>
        [DataMember(Name = "nameEnd", Order = 15, EmitDefaultValue = false)]
        public string NameEnd { get; set; } = null!;

        /// <summary>Mã đường cắt khung này bám (<see cref="SectionCut.SectionId"/>) khi khác <see cref="Id"/> — khung chép thêm là hình thứ hai của cùng đường cắt. Rỗng = <see cref="Id"/>.</summary>
        [DataMember(Name = "cutId", Order = 16, EmitDefaultValue = false)]
        public string CutId { get; set; } = null!;

        [DataMember(Name = "hideAxes", Order = 17, EmitDefaultValue = false)]
        public bool HideAxes { get; set; }

        [DataMember(Name = "hideLevels", Order = 18, EmitDefaultValue = false)]
        public bool HideLevels { get; set; }

        [DataMember(Name = "hideDims", Order = 19, EmitDefaultValue = false)]
        public bool HideDims { get; set; }

        /// <summary>Chữ người dùng gõ riêng dưới khung (<see cref="ViewTexts"/>).</summary>
        [DataMember(Name = "texts", Order = 20, EmitDefaultValue = false)]
        public Dictionary<string, string> Texts { get; set; } = null!;

        /// <summary>Mã đường cắt khung này bám.</summary>
        public string CutKey => string.IsNullOrEmpty(CutId) ? Id : CutId;

        /// <summary>Lấy chữ hai đầu của đường cắt làm tên hình.</summary>
        public void TakeName(SectionCut cut)
        {
            string start = Shown(cut.StartText, cut.Name), end = Shown(cut.EndText, cut.Name);
            if (start.Length > 0 || end.Length > 0)
            {
                Name = start.Length > 0 ? start : end;
                NameEnd = end.Length == 0 || string.Equals(end, Name, StringComparison.Ordinal) ? string.Empty : end;
            }
        }

        private static string Shown(string? text, string? name) => string.IsNullOrWhiteSpace(text) ? (name ?? string.Empty).Trim() : text!.Trim();

        public bool IsElevation => SectionKinds.IsElevation(Kind);

        /// <summary>Đỉnh đường cắt (≥ 2 điểm): <see cref="Path"/> nếu có, không thì Start → End.</summary>
        public List<Vector2> PathPoints
        {
            get
            {
                var points = new List<Vector2>();
                for (int i = 0; Path != null && i + 1 < Path.Count; i += 2)
                {
                    points.Add(new Vector2(Path[i], Path[i + 1]));
                }

                return points.Count >= 2 ? points : new List<Vector2> { Start, End };
            }
        }

        /// <summary>Ghi đường cắt: gãy (≥ 3 điểm) → <see cref="Path"/> + Start / End tương đương; thẳng → Start / End, Path rỗng.</summary>
        public void SetPath(IReadOnlyList<Vector2> points)
        {
            if (points is null || points.Count < 2)
            {
                return;
            }

            if (SectionPaths.IsStepped(points))
            {
                Path = points.SelectMany(p => new[] { p.X, p.Y }).ToList();
                (Vector2 start, Vector2 end) = SectionPaths.Equivalent(points);
                (StartX, StartY, EndX, EndY) = (start.X, start.Y, end.X, end.Y);
            }
            else
            {
                Path = new List<double>();
                (StartX, StartY, EndX, EndY) = (points[0].X, points[0].Y, points[points.Count - 1].X, points[points.Count - 1].Y);
            }
        }

        public Vector2 Start => new Vector2(StartX, StartY);

        public Vector2 End => new Vector2(EndX, EndY);

        public double Length => Start.DistanceTo(End);

        /// <summary>Đường cắt khung này đang vẽ theo.</summary>
        public CutLine Line
        {
            get => new CutLine(Start, End, LookLeft, Path?.ToList());
            set
            {
                (StartX, StartY, EndX, EndY) = (value.Start.X, value.Start.Y, value.End.X, value.End.Y);
                LookLeft = value.LookLeft;
                Path = value.Path.ToList();
            }
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Kind ??= SectionKinds.Section;
            Path ??= new List<double>();
            PlanIds ??= new List<string>();
            NameEnd ??= string.Empty;
            CutId ??= string.Empty;
            Texts ??= new Dictionary<string, string>();
        }

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("D");
            Name = string.Empty;
            Title = string.Empty;
            LookLeft = true;
            Kind = SectionKinds.Section;
            ShowSolids = true;
            Path = new List<double>();
            PlanIds = new List<string>();
            NameEnd = string.Empty;
            CutId = string.Empty;
            Texts = new Dictionary<string, string>();
        }
    }

    /// <summary>Đường cắt vẽ trên mặt bằng (BlockReference: gốc = điểm đầu, góc = phương đường cắt), trỏ tới khung mặt cắt.</summary>
    [DataContract]
    public sealed class SectionCut
    {
        public SectionCut()
        {
            SetDefaults();
        }

        [DataMember(Name = "sectionId", Order = 1)]
        public string SectionId { get; set; } = null!;

        [DataMember(Name = "name", Order = 2)]
        public string Name { get; set; } = null!;

        [DataMember(Name = "length", Order = 3)]
        public double Length { get; set; }

        [DataMember(Name = "lookLeft", Order = 4)]
        public bool LookLeft { get; set; }

        /// <summary><see cref="SectionKinds"/>: mặt đứng vẽ ký hiệu nhìn (không có nét cắt đậm).</summary>
        [DataMember(Name = "kind", Order = 5, EmitDefaultValue = false)]
        public string Kind { get; set; } = null!;

        /// <summary>
        /// Đường cắt GÃY (V6-2): đỉnh x0, y0, x1, y1… trong hệ của ký hiệu (gốc = điểm đầu, X = phương đầu — <see cref="SectionPaths.ToLocal"/>). Rỗng = thẳng dài
        /// <see cref="Length"/>.
        /// </summary>
        [DataMember(Name = "path", Order = 6, EmitDefaultValue = false)]
        public List<double> Path { get; set; } = null!;

        /// <summary>Chữ người dùng gõ riêng ở từng đầu (<see cref="ViewTexts"/>): để trống một đầu, A – A'…</summary>
        [DataMember(Name = "texts", Order = 7, EmitDefaultValue = false)]
        public Dictionary<string, string> Texts { get; set; } = null!;

        /// <summary>
        /// Block ký hiệu tool vẽ đường cắt này bằng: rỗng = ký hiệu của tool, tên = block công ty; null = bản vẽ trước 26/12, chưa ghi. Nhờ nó biết block đang thấy là kiểu cũ của tool (đổi
        /// kiểu trong cài đặt → vẽ lại) hay block người dùng tự thay (giữ, chỉ thay chữ).
        /// </summary>
        [DataMember(Name = "symbol", Order = 8, EmitDefaultValue = false)]
        public string? Symbol { get; set; }

        /// <summary>Chữ đang ghi ở đầu đường cắt.</summary>
        public string StartText => ViewTexts.Own(Texts, ViewSymbolAttributeTags.CutName) ?? Name ?? string.Empty;

        /// <summary>Chữ đang ghi ở cuối đường cắt.</summary>
        public string EndText => ViewTexts.Own(Texts, ViewSymbolAttributeTags.CutNameEnd) ?? Name ?? string.Empty;

        /// <summary>Đỉnh cục bộ của đường cắt gãy (rỗng = thẳng).</summary>
        public List<Vector2> LocalPath
        {
            get
            {
                var points = new List<Vector2>();
                for (int i = 0; Path != null && i + 1 < Path.Count; i += 2)
                {
                    points.Add(new Vector2(Path[i], Path[i + 1]));
                }

                return points.Count >= 3 ? points : new List<Vector2>();
            }
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Kind ??= SectionKinds.Section;
            Path ??= new List<double>();
            Texts ??= new Dictionary<string, string>();
        }

        private void SetDefaults()
        {
            SectionId = string.Empty;
            Name = string.Empty;
            LookLeft = true;
            Kind = SectionKinds.Section;
            Path = new List<double>();
            Texts = new Dictionary<string, string>();
        }
    }

    /// <summary>Trục lưới cắt qua đường cắt.</summary>
    public sealed class AxisCrossing
    {
        public AxisCrossing(double station, string name)
        {
            Station = station;
            Name = name ?? string.Empty;
        }

        /// <summary>Khoảng cách từ điểm đầu đường cắt (mm).</summary>
        public double Station { get; }

        public string Name { get; }
    }

    /// <summary>Một vạch cos trong khung mặt cắt.</summary>
    public sealed class SectionLevelLine
    {
        public Segment2 Line { get; set; }

        /// <summary>Mũi ký hiệu cos (chạm vạch).</summary>
        public Vector2 MarkAt { get; set; }

        public string Cos { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        /// <summary>Chân trái chữ tên tầng (dưới vạch, cạnh ký hiệu cos).</summary>
        public Vector2 NameAt { get; set; }

        public bool IsZero { get; set; }
    }

    /// <summary>Hình khung mặt cắt (toạ độ khung).</summary>
    public sealed class SectionLayout
    {
        public List<SectionLevelLine> Levels { get; } = new List<SectionLevelLine>();

        public List<Segment2> Axes { get; } = new List<Segment2>();

        public List<(Vector2 Center, string Name)> Bubbles { get; } = new List<(Vector2 Center, string Name)>();

        public List<DimLine> Dims { get; } = new List<DimLine>();

        public double BubbleRadius { get; set; }

        public PlanTitleLayout Title { get; set; } = new PlanTitleLayout();
    }

    /// <summary>Quy tắc mặt cắt (thuần, có test <c>SectionViewTests</c>).</summary>
    public static class SectionRules
    {
        public const string TitlePrefix = "MẶT CẮT ";

        public const string ElevationPrefix = "MẶT ĐỨNG ";

        /// <summary>
        /// Tên khung: tên tự đặt; mặt cắt "MẶT CẮT A-A"; mặt đứng "MẶT ĐỨNG TRỤC 1-5" (trục đầu → cuối theo chiều nhìn, khi cắt ≥ 2
        /// trục) hoặc "MẶT ĐỨNG MĐ1".
        /// </summary>
        public static string Title(SectionView view, IReadOnlyList<string>? axesLeftToRight = null)
        {
            if (!string.IsNullOrWhiteSpace(view.Title))
            {
                return view.Title.Trim();
            }

            if (!view.IsElevation)
            {
                return TitlePrefix + view.Name + "-" + (string.IsNullOrWhiteSpace(view.NameEnd) ? view.Name : view.NameEnd);
            }

            return axesLeftToRight != null && axesLeftToRight.Count >= 2
                ? ElevationPrefix + "TRỤC " + axesLeftToRight[0] + "-" + axesLeftToRight[axesLeftToRight.Count - 1]
                : ElevationPrefix + view.Name;
        }

        /// <summary>Tỷ lệ của mặt cắt / mặt đứng (B6c3b): riêng → Cài đặt → 1:100. Chữ / dim / bóng trục / cos của khung vẽ theo tỷ lệ này.</summary>
        public static double ScaleOf(SectionView view, double defaultScale) =>
            view != null && view.Scale > 0 ? view.Scale : defaultScale > 0 ? defaultScale : 100;

        /// <summary>Tỷ lệ riêng của hình mới: như hình cùng loại vẽ gần nhất (AGENTS mục 22: nhớ thiết lập); chưa có hình nào → 0 = theo Cài đặt.</summary>
        /// <param name="drawn">Các hình đang có, cũ trước mới sau.</param>
        public static double NewScale(IEnumerable<SectionView> drawn, bool elevation) => drawn.LastOrDefault(v => v.IsElevation == elevation)?.Scale ?? 0;

        /// <summary>Giá trị ghi vào <see cref="SectionView.Scale"/> khi người dùng chọn <paramref name="scale"/>: bằng Cài đặt → 0 (theo Cài đặt về sau).</summary>
        public static double OwnScale(double scale, double defaultScale) =>
            !(scale > 0) || Math.Abs(scale - (defaultScale > 0 ? defaultScale : 100)) < 1e-9 ? 0 : scale;

        /// <summary>Tên khung mặt cắt dọc một trục (G7): "MẶT CẮT DỌC TRỤC B".</summary>
        public static string AxisTitle(string axisName) => TitlePrefix + "DỌC TRỤC " + (axisName ?? string.Empty).Trim();

        /// <summary>
        /// Mặt cắt "dọc trục B" (G7, spec grid-v2): trục THẲNG gần điểm bấm nhất (trong <paramref name="radius"/>, mọi block lưới) → đường cắt = cả trục
        /// (gồm đoạn thò, theo chiều trục). Trục cung / không có trục gần → false + lý do.
        /// </summary>
        public static bool AlongAxis(IEnumerable<PlacedGrid> grids, Vector2 picked, double radius, out Vector2 start, out Vector2 end, out string axisName,
            out string reason)
        {
            start = end = Vector2.Zero;
            axisName = reason = string.Empty;
            LaidOutAxis? best = null;
            double bestDistance = double.MaxValue;
            foreach (PlacedGrid grid in grids ?? Enumerable.Empty<PlacedGrid>())
            {
                foreach (LaidOutAxis axis in grid.Layout().Axes)
                {
                    double d = axis.Curve.DistanceTo(picked);
                    if (d < bestDistance)
                    {
                        best = axis;
                        bestDistance = d;
                    }
                }
            }

            if (best is null || bestDistance > radius)
            {
                reason = "không có trục nào gần điểm bấm.";
                return false;
            }

            axisName = (best.Name ?? string.Empty).Trim();
            if (best.Curve.IsArc)
            {
                reason = $"trục {axisName} là cung — mặt cắt dọc chỉ cho trục thẳng.";
                return false;
            }

            start = best.Curve.Start;
            end = best.Curve.End;
            return true;
        }

        /// <summary>Ký hiệu mặt đứng tiếp theo: MĐ1, MĐ2…</summary>
        public static string NextElevationName(IEnumerable<string> existing)
        {
            var used = new HashSet<string>(existing ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            for (int i = 1; ; i++)
            {
                string name = "MĐ" + i.ToString(CultureInfo.InvariantCulture);
                if (!used.Contains(name))
                {
                    return name;
                }
            }
        }

        /// <summary>Ký hiệu tiếp theo: A, B, … Z, A1, B1…</summary>
        public static string NextName(IEnumerable<string> existing)
        {
            var used = new HashSet<string>(existing ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            for (int round = 0; ; round++)
            {
                for (char c = 'A'; c <= 'Z'; c++)
                {
                    string name = round == 0 ? c.ToString() : c + round.ToString(CultureInfo.InvariantCulture);
                    if (!used.Contains(name))
                    {
                        return name;
                    }
                }
            }
        }

        /// <summary>
        /// Trục của lưới đã đặt (gốc + góc thật) cắt qua đoạn đường cắt, theo khoảng cách từ điểm đầu (tăng dần).
        /// <paramref name="extendAxes"/>: kéo dài trục vô hạn (mặt đứng — đường nhìn đặt ngoài lưới).
        /// </summary>
        public static List<AxisCrossing> AxisCrossings(AxisGrid placed, Vector2 start, Vector2 end, bool extendAxes = false) =>
            placed is null ? new List<AxisCrossing>() : AxisCrossings(PlacedGrid.FromAxisGrid(placed), start, end, extendAxes);

        /// <summary>
        /// Như trên, lưới v2 đã đặt (G1b). G4: trục cung bị cắt 0–2 lần (mỗi giao một vạch trục cùng tên); <paramref name="extendAxes"/> (mặt đứng) → cả
        /// đường tròn chứa cung.
        /// </summary>
        public static List<AxisCrossing> AxisCrossings(PlacedGrid placed, Vector2 start, Vector2 end, bool extendAxes = false)
        {
            var result = new List<AxisCrossing>();
            if (placed is null)
            {
                return result;
            }

            Vector2 d = end - start;
            double length = d.Length;
            if (length < Tolerance.Length)
            {
                return result;
            }

            var cut = Curve2.Line(start, end);
            foreach (LaidOutAxis laidOut in placed.Layout().Axes)
            {
                if (laidOut.Curve.IsArc)
                {
                    Curve2 arc = extendAxes ? Curve2.Arc(laidOut.Curve.Center, laidOut.Curve.Radius, 0, 2 * Math.PI) : laidOut.Curve;
                    foreach ((Vector2 point, _, _) in CurveIntersect.Between(cut, arc))
                    {
                        result.Add(new AxisCrossing((point - start).Dot(d) / length, laidOut.Name));
                    }

                    continue;
                }

                var axis = new Segment2(laidOut.Curve.Start, laidOut.Curve.End);
                Vector2 e = axis.Vector;
                double denom = d.Cross(e);
                if (Math.Abs(denom) < 1e-9 * d.Length * e.Length)
                {
                    continue; // song song đường cắt
                }

                Vector2 w = axis.Start - start;
                double t = w.Cross(e) / denom;
                double u = w.Cross(d) / denom;
                if (t < -1e-9 || t > 1 + 1e-9 || (!extendAxes && (u < -1e-9 || u > 1 + 1e-9)))
                {
                    continue;
                }

                result.Add(new AxisCrossing(t * d.Length, laidOut.Name));
            }

            // Cắt đúng chỗ hai trục giao nhau (vd. qua tâm quạt) → hai vạch cùng chỗ: giữ cả hai (tên khác nhau).
            return result.OrderBy(c => c.Station).ToList();
        }

        /// <summary>Toạ độ X trong khung: nhìn trái → giữ chiều đường cắt; nhìn phải → lật (người nhìn thấy đầu cuối ở bên trái).</summary>
        public static double DrawingX(double station, double length, bool lookLeft) => lookLeft ? station : length - station;

        /// <summary>Tên trục bị cắt theo thứ tự trái → phải trên khung (theo phía nhìn).</summary>
        public static List<string> AxesLeftToRight(SectionView view, IReadOnlyList<AxisCrossing>? crossings) =>
            (crossings ?? Array.Empty<AxisCrossing>()).OrderBy(c => DrawingX(c.Station, view.Length, view.LookLeft)).Select(c => c.Name).ToList();

        /// <summary>Tên tự đặt của khung (bỏ qua tên riêng <see cref="SectionView.Title"/>) — như dưới khung khi chưa có tên riêng.</summary>
        public static string AutomaticTitle(SectionView view, IReadOnlyList<AxisCrossing>? crossings)
        {
            if (view is null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            string current = view.Title;
            try
            {
                view.Title = string.Empty;
                return Title(view, AxesLeftToRight(view, crossings));
            }
            finally
            {
                view.Title = current;
            }
        }

        /// <summary>
        /// Bố cục: vạch cos kéo ra 4 × chữ hai bên; ký hiệu cos + tên tầng ở đầu phải; trục cắt từ dưới tầng thấp nhất 6 × chữ tới trên
        /// tầng cao nhất 4 × chữ, bóng tên ở dưới; dim chuỗi trục dưới bóng tên (+ tổng khi ≥ 3); dim cao tầng bên trái (+ tổng);
        /// tên + tỷ lệ căn giữa dưới cùng.
        /// </summary>
        public static SectionLayout Layout(SectionView view, IReadOnlyList<AxisCrossing> crossings, IReadOnlyList<BuildingLevel> levels,
            double textHeight, double bubbleRadius, string scaleText)
        {
            double length = view.Length;
            double t = textHeight;
            double ext = t * 4;
            var layout = new SectionLayout { BubbleRadius = bubbleRadius };
            List<BuildingLevel> sorted = ProjectRules.Sorted(levels ?? Array.Empty<BuildingLevel>());
            double low = sorted.Count > 0 ? sorted[0].Elevation : 0;
            double high = sorted.Count > 0 ? sorted[sorted.Count - 1].Elevation : 3000;

            foreach (BuildingLevel level in sorted)
            {
                double y = level.Elevation;
                var markAt = new Vector2(length + ext + (t * 2), y);
                layout.Levels.Add(new SectionLevelLine
                {
                    Line = new Segment2(new Vector2(-ext, y), new Vector2(length + ext + (t * 2), y)),
                    MarkAt = markAt,
                    Cos = ProjectRules.FormatCos(y),
                    Name = level.Name,
                    NameAt = new Vector2(markAt.X - (t * 0.6), y - (t * 1.4)),
                    IsZero = Math.Abs(y) < Tolerance.Length,
                });
            }

            // Trục bị cắt.
            double axisBottom = low - (t * 6);
            double axisTop = high + ext;
            var stops = new List<(double X, string Name)>();
            foreach (AxisCrossing crossing in crossings ?? Array.Empty<AxisCrossing>())
            {
                double x = DrawingX(crossing.Station, length, view.LookLeft);
                stops.Add((x, crossing.Name));
                layout.Axes.Add(new Segment2(new Vector2(x, axisBottom), new Vector2(x, axisTop)));
                layout.Bubbles.Add((new Vector2(x, axisBottom - bubbleRadius), crossing.Name));
            }

            stops = stops.OrderBy(s => s.X).ToList();
            double lowest = crossings != null && crossings.Count > 0 ? axisBottom - (bubbleRadius * 2) : low - (t * 2);
            if (stops.Count >= 2)
            {
                void Across((double X, string Name) a, (double X, string Name) b, double y) =>
                    AddDim(layout, new Vector2(a.X, y), new Vector2(b.X, y), b.X - a.X, t, vertical: false, a.Name + " - " + b.Name);
                double row = lowest - (t * 1.5);
                for (int i = 1; i < stops.Count; i++)
                {
                    Across(stops[i - 1], stops[i], row);
                }

                lowest = row;
                if (stops.Count >= 3)
                {
                    lowest = row - (t * 2);
                    Across(stops[0], stops[stops.Count - 1], lowest);
                }
            }

            // Dim cao tầng bên trái.
            if (sorted.Count >= 2)
            {
                void Up(BuildingLevel a, BuildingLevel b, double x) =>
                    AddDim(layout, new Vector2(x, a.Elevation), new Vector2(x, b.Elevation), b.Elevation - a.Elevation, t, vertical: true, a.Name + " - " + b.Name);
                double col = -ext - (t * 1.5);
                for (int i = 1; i < sorted.Count; i++)
                {
                    Up(sorted[i - 1], sorted[i], col);
                }

                if (sorted.Count >= 3)
                {
                    Up(sorted[0], sorted[sorted.Count - 1], col - (t * 2));
                }
            }

            string title = Title(view, AxesLeftToRight(view, crossings));
            double titleHeight = t * 2;
            double titleY = lowest - (t * 3) - (titleHeight / 2);
            double cx = length / 2;
            double half = ViewRules.UnderlineWidth(title, titleHeight) / 2;
            double underlineY = titleY - (titleHeight * 0.75);
            layout.Title = new PlanTitleLayout
            {
                Title = title,
                ScaleText = scaleText ?? string.Empty,
                TitleHeight = titleHeight,
                TitleCenter = new Vector2(cx, titleY),
                Underline = new Segment2(new Vector2(cx - half, underlineY), new Vector2(cx + half, underlineY)),
                ScaleHeight = t,
                ScaleCenter = new Vector2(cx, underlineY - (t * 1.3)),
            };
            return layout;
        }

        private static void AddDim(SectionLayout layout, Vector2 a, Vector2 b, double real, double textHeight, bool vertical, string between)
        {
            Vector2 mid = (a + b) * 0.5;
            layout.Dims.Add(new DimLine
            {
                A = a,
                B = b,
                Text = Math.Abs(real).ToString("0.##", CultureInfo.InvariantCulture),
                TextAt = vertical ? mid + new Vector2(-textHeight * 0.75, 0) : mid + new Vector2(0, textHeight * 0.75),
                Vertical = vertical,
                Between = between,
            });
        }
    }

    /// <summary>Serializer mặt cắt — khai báo ở MỘT chỗ (rule data-schema).</summary>
    public static class SectionStorage
    {
        public const string SectionType = "tpa.sectionview";

        public const string CutType = "tpa.sectioncut";

        public static readonly EnvelopeSerializer<SectionView> Sections = new EnvelopeSerializer<SectionView>(SectionType, 1);

        public static readonly EnvelopeSerializer<SectionCut> Cuts = new EnvelopeSerializer<SectionCut>(CutType, 1);

        public static bool IsSection(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, SectionType, StringComparison.Ordinal);

        public static bool IsCut(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, CutType, StringComparison.Ordinal);
    }
}
