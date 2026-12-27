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
    /// Trích đoạn (P2c-4, spec project/README.md "Trích đoạn"): vùng chữ nhật trên mặt bằng (khung nguồn, toạ độ thật) được vẽ
    /// phóng to ở chỗ khác — nét trong vùng (chép + cắt theo khung), lưới trục cắt theo khung, dim trục ghi số THẬT, tên + tỷ lệ.
    /// Lưu trên BlockReference của khung trích đoạn; vị trí khung = vị trí BlockReference.
    /// </summary>
    [DataContract]
    public sealed class DetailView
    {
        public DetailView()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Ký hiệu trích đoạn: "TĐ1".</summary>
        [DataMember(Name = "name", Order = 2)]
        public string Name { get; set; } = null!;

        /// <summary>Tên tự đặt; rỗng = "TRÍCH ĐOẠN " + ký hiệu.</summary>
        [DataMember(Name = "title", Order = 3)]
        public string Title { get; set; } = null!;

        /// <summary>Tầng của mặt bằng chứa vùng trích (để biết cos); rỗng = không rõ.</summary>
        [DataMember(Name = "levelId", Order = 4)]
        public string LevelId { get; set; } = null!;

        /// <summary>Tâm vùng trích trên mặt bằng (toạ độ thật).</summary>
        [DataMember(Name = "centerX", Order = 5)]
        public double CenterX { get; set; }

        [DataMember(Name = "centerY", Order = 6)]
        public double CenterY { get; set; }

        [DataMember(Name = "width", Order = 7)]
        public double Width { get; set; }

        [DataMember(Name = "height", Order = 8)]
        public double Height { get; set; }

        /// <summary>Góc vùng trích (theo UCS lúc tạo / góc khung vùng trích trên mặt bằng).</summary>
        [DataMember(Name = "angle", Order = 9)]
        public double Angle { get; set; }

        /// <summary>Tỷ lệ trích đoạn 1:n (vd. 25).</summary>
        [DataMember(Name = "detailScale", Order = 10)]
        public double DetailScale { get; set; }

        /// <summary>
        /// Tỷ lệ KHUNG chứa trích đoạn (1:n) — hệ số phóng = PlanScale / DetailScale. Lúc tạo = tỷ lệ mặt bằng; đổi tỷ lệ khung ở bảng nhỏ → ghi lại (B6c3c). Tên JSON giữ
        /// "planScale" (bản vẽ cũ đọc vẫn đúng: độ phóng không đổi).
        /// </summary>
        [DataMember(Name = "planScale", Order = 11)]
        public double PlanScale { get; set; }

        /// <summary>Handle khung vùng trích trên mặt bằng; Cập nhật đọc lại vị trí / góc của khung đó (người dùng MOVE).</summary>
        [DataMember(Name = "boundaryHandle", Order = 12)]
        public long BoundaryHandle { get; set; }

        /// <summary>Mã vùng trích khung này bám (<see cref="CalloutBoundary.DetailId"/>) khi khác <see cref="Id"/> — khung chép thêm là hình thứ hai của cùng vùng. Rỗng = <see cref="Id"/>.</summary>
        [DataMember(Name = "boundaryId", Order = 13, EmitDefaultValue = false)]
        public string BoundaryId { get; set; } = null!;

        [DataMember(Name = "hideAxes", Order = 14, EmitDefaultValue = false)]
        public bool HideAxes { get; set; }

        [DataMember(Name = "hideDims", Order = 15, EmitDefaultValue = false)]
        public bool HideDims { get; set; }

        /// <summary>Chữ người dùng gõ riêng dưới khung (<see cref="ViewTexts"/>).</summary>
        [DataMember(Name = "texts", Order = 16, EmitDefaultValue = false)]
        public Dictionary<string, string> Texts { get; set; } = null!;

        /// <summary>Mã vùng trích khung này bám.</summary>
        public string BoundaryKey => string.IsNullOrEmpty(BoundaryId) ? Id : BoundaryId;

        public Vector2 Center => new Vector2(CenterX, CenterY);

        /// <summary>Vùng trích khung này đang vẽ theo.</summary>
        public (Vector2 Center, double Angle, double Width, double Height) Region
        {
            get => (Center, Angle, Width, Height);
            set
            {
                CenterX = value.Center.X;
                CenterY = value.Center.Y;
                Angle = value.Angle;
                Width = value.Width;
                Height = value.Height;
            }
        }

        public double Magnification => DetailRules.Magnification(PlanScale, DetailScale);

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            BoundaryId ??= string.Empty;
            Texts ??= new Dictionary<string, string>();
        }

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("D");
            Name = string.Empty;
            Title = string.Empty;
            LevelId = string.Empty;
            DetailScale = 25;
            PlanScale = 100;
            BoundaryId = string.Empty;
            Texts = new Dictionary<string, string>();
        }
    }

    /// <summary>Khung vùng trích vẽ trên mặt bằng (chữ nhật nét đứt + bóng ký hiệu "TĐ1"), trỏ tới trích đoạn.</summary>
    [DataContract]
    public sealed class CalloutBoundary
    {
        public CalloutBoundary()
        {
            SetDefaults();
        }

        [DataMember(Name = "detailId", Order = 1)]
        public string DetailId { get; set; } = null!;

        [DataMember(Name = "name", Order = 2)]
        public string Name { get; set; } = null!;

        [DataMember(Name = "width", Order = 3)]
        public double Width { get; set; }

        [DataMember(Name = "height", Order = 4)]
        public double Height { get; set; }

        /// <summary>Chữ người dùng gõ riêng trong vòng tròn (<see cref="ViewTexts"/>).</summary>
        [DataMember(Name = "texts", Order = 5, EmitDefaultValue = false)]
        public Dictionary<string, string> Texts { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Texts ??= new Dictionary<string, string>();

        private void SetDefaults()
        {
            DetailId = string.Empty;
            Name = string.Empty;
            Texts = new Dictionary<string, string>();
        }
    }

    /// <summary>Một trục bị cắt theo vùng trích (toạ độ cục bộ của vùng: tâm = 0, chưa phóng).</summary>
    public sealed class ClippedAxis
    {
        public ClippedAxis(Segment2 line, string name, bool vertical, string? groupId = null)
        {
            Line = line;
            Name = name ?? string.Empty;
            Vertical = vertical;
            GroupId = groupId;
        }

        /// <summary>Trục cung bị cắt (G4): một khúc cung nằm trong vùng; <see cref="Line"/> = dây cung.</summary>
        public ClippedAxis(Curve2 arc, string name, string? groupId = null)
            : this(new Segment2((arc ?? throw new ArgumentNullException(nameof(arc))).Start, arc.End), name, false, groupId)
        {
            Arc = arc;
        }

        public Segment2 Line { get; }

        public string Name { get; }

        /// <summary>Thuộc họ trục dọc (1, 2, 3…) của lưới.</summary>
        public bool Vertical { get; }

        /// <summary>Nhóm của trục (dim trục theo từng nhóm — G4); null = trục lẻ.</summary>
        public string? GroupId { get; }

        /// <summary>Khúc cung (null = trục thẳng).</summary>
        public Curve2? Arc { get; }
    }

    /// <summary>Một đường dim (toạ độ khung trích đoạn, đã phóng) + số đo thật.</summary>
    public sealed class DimLine
    {
        public Vector2 A { get; set; }

        public Vector2 B { get; set; }

        public string Text { get; set; } = string.Empty;

        public Vector2 TextAt { get; set; }

        /// <summary>Đo từ đâu tới đâu ("1 - 2", "Tầng 1 - Tầng 2"), để vẽ lại bao nhiêu lần vẫn nhận ra dim đó; rỗng = không đặt tên.</summary>
        public string Between { get; set; } = string.Empty;

        /// <summary>Dim theo phương đứng (chữ xoay 90°).</summary>
        public bool Vertical { get; set; }

        /// <summary>Góc chữ (radian) cho dim xiên (G4); null = theo <see cref="Vertical"/>.</summary>
        public double? TextRotation { get; set; }

        /// <summary>
        /// Chân đường gióng: gốc gióng = <see cref="A"/> / <see cref="B"/> + vectơ này (về phía hình) — quy chuẩn dim tự động 24/10 ("chân đường gióng dài 1 × dimspace về phía
        /// công trình"), người dùng nhắc 24/11 cho dim triển khai. Zero = gốc gióng nằm trên đường dim (cũ).
        /// </summary>
        public Vector2 Foot { get; set; }
    }

    /// <summary>Hình khung trích đoạn (toạ độ cục bộ khung: tâm vùng = 0, đã phóng).</summary>
    public sealed class DetailLayout
    {
        public List<Segment2> Border { get; } = new List<Segment2>();

        public List<Segment2> Axes { get; } = new List<Segment2>();

        /// <summary>Trục cung (đã phóng) — G4.</summary>
        public List<Curve2> Arcs { get; } = new List<Curve2>();

        public List<(Vector2 Center, string Name)> Bubbles { get; } = new List<(Vector2 Center, string Name)>();

        public List<DimLine> Dims { get; } = new List<DimLine>();

        public double BubbleRadius { get; set; }

        public PlanTitleLayout Title { get; set; } = new PlanTitleLayout();
    }

    /// <summary>Quy tắc trích đoạn (thuần, có test <c>DetailViewTests</c>).</summary>
    public static class DetailRules
    {
        public const string NamePrefix = "TĐ";

        public const string TitlePrefix = "TRÍCH ĐOẠN ";

        private static readonly double[] EvenScales = { 1, 2, 5, 10, 15, 20, 25, 50, 100 };

        /// <summary>Hệ số phóng = tỷ lệ mặt bằng / tỷ lệ trích đoạn (1:100 → 1:25 = 4).</summary>
        public static double Magnification(double planScale, double detailScale) =>
            planScale > 0 && detailScale > 0 ? planScale / detailScale : 1;

        /// <summary>
        /// Tỷ lệ khung chứa trích đoạn (B6c3c, người dùng chốt 17/11 câu 3 + 4): <see cref="DetailView.PlanScale"/> (lúc tạo = tỷ lệ mặt bằng; đổi tỷ lệ khung → ghi lại) →
        /// <paramref name="defaultScale"/> → 1:100. Chữ / dim / bóng trục trong khung trích đoạn vẽ theo tỷ lệ này (cùng kiểu dim với khung).
        /// </summary>
        public static double FrameScale(DetailView view, double defaultScale) =>
            view != null && view.PlanScale > 0 ? view.PlanScale : defaultScale > 0 ? defaultScale : 100;

        /// <summary>DIMLFAC của dim trong khung trích đoạn = 1 ÷ độ phóng → số dim đúng kích thước thật dù hình đã phóng.</summary>
        public static double DimLengthFactor(DetailView view)
        {
            double k = view?.Magnification ?? 1;
            return k > 0 ? 1 / k : 1;
        }

        /// <summary>
        /// Hệ số thu chú thích CHÉP từ mặt bằng (chữ, tag, ký hiệu, hatch, dim tay) TRƯỚC khi phóng: sau phóng chú thích có cỡ như vẽ ở tỷ lệ khung
        /// (= tỷ lệ khung ÷ (tỷ lệ mặt bằng nguồn × độ phóng); thường = tỷ lệ trích đoạn ÷ tỷ lệ mặt bằng, vd. 25 / 100 = 0,25). Thiếu số → 1 (chép nguyên).
        /// </summary>
        public static double CopyRatio(DetailView view, double sourceScale)
        {
            if (view is null || !(view.PlanScale > 0) || !(view.DetailScale > 0) || !(sourceScale > 0))
            {
                return 1;
            }

            return view.PlanScale / (sourceScale * view.Magnification);
        }

        public static string Title(DetailView view) =>
            string.IsNullOrWhiteSpace(view.Title) ? TitlePrefix + view.Name : view.Title.Trim();

        /// <summary>
        /// Tỷ lệ của trích đoạn mới: như trích đoạn vẽ gần nhất (AGENTS mục 22). Chưa có cái nào → tỷ lệ chẵn quen dùng, phóng ít nhất 4 lần so với mặt bằng
        /// (1:100 → 1:25, 1:50 → 1:10; không ra số lẻ như 1:12).
        /// </summary>
        /// <param name="drawn">Các trích đoạn đang có, cũ trước mới sau.</param>
        public static double NewScale(IEnumerable<DetailView> drawn, double planScale)
        {
            double last = drawn.LastOrDefault(d => d.DetailScale > 0)?.DetailScale ?? 0;
            return last > 0 ? last : Math.Max(1, EvenScales.LastOrDefault(s => s <= planScale / 4));
        }

        /// <summary>Ký hiệu tiếp theo: TĐ1, TĐ2… (lớn nhất + 1).</summary>
        public static string NextName(IEnumerable<string> existing)
        {
            int max = 0;
            foreach (string name in existing ?? Enumerable.Empty<string>())
            {
                if (name != null && name.StartsWith(NamePrefix, StringComparison.Ordinal)
                    && int.TryParse(name.Substring(NamePrefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
                {
                    max = Math.Max(max, n);
                }
            }

            return NamePrefix + (max + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Điểm toàn cục → cục bộ vùng trích (tâm 0, trục X theo góc vùng).</summary>
        public static Vector2 ToLocal(Vector2 point, Vector2 center, double angle)
        {
            Vector2 d = point - center;
            double c = Math.Cos(-angle);
            double s = Math.Sin(-angle);
            return new Vector2((d.X * c) - (d.Y * s), (d.X * s) + (d.Y * c));
        }

        /// <summary>Cục bộ vùng trích → toàn cục.</summary>
        public static Vector2 ToWorld(Vector2 local, Vector2 center, double angle)
        {
            double c = Math.Cos(angle);
            double s = Math.Sin(angle);
            return center + new Vector2((local.X * c) - (local.Y * s), (local.X * s) + (local.Y * c));
        }

        /// <summary>4 góc vùng trích (toàn cục, ngược chiều kim đồng hồ từ góc trái dưới).</summary>
        public static List<Vector2> Corners(Vector2 center, double angle, double width, double height)
        {
            double w = width / 2;
            double h = height / 2;
            return new[] { new Vector2(-w, -h), new Vector2(w, -h), new Vector2(w, h), new Vector2(-w, h) }
                .Select(p => ToWorld(p, center, angle)).ToList();
        }

        /// <summary>
        /// Trục của lưới đã đặt (<paramref name="placed"/>: gốc + góc thật) bị cắt theo vùng trích → toạ độ cục bộ vùng.
        /// Trục không đi qua vùng bị bỏ.
        /// </summary>
        public static List<ClippedAxis> ClipAxes(AxisGrid placed, Vector2 center, double angle, double width, double height) =>
            placed is null ? new List<ClippedAxis>() : ClipAxes(PlacedGrid.FromAxisGrid(placed), center, angle, width, height);

        /// <summary>Như trên, lưới v2 đã đặt (G1b): "dọc" = trục thuộc nhóm xếp sang phải (như v1). G4: trục cung cắt thành các khúc nằm trong vùng.</summary>
        public static List<ClippedAxis> ClipAxes(PlacedGrid placed, Vector2 center, double angle, double width, double height)
        {
            var result = new List<ClippedAxis>();
            if (placed is null)
            {
                return result;
            }

            foreach (LaidOutAxis laidOut in placed.Layout().Axes)
            {
                string name = laidOut.Name;
                if (laidOut.Curve.IsArc)
                {
                    Curve2 c = laidOut.Curve;
                    Curve2 local = Curve2.Arc(ToLocal(c.Center, center, angle), c.Radius, c.StartAngle - angle, c.Sweep);
                    foreach (Curve2 piece in ClipArc(local, width / 2, height / 2))
                    {
                        result.Add(new ClippedAxis(piece, name, laidOut.GroupId));
                    }

                    continue;
                }

                var line = new Segment2(laidOut.Curve.Start, laidOut.Curve.End);
                bool vertical = GridObjects.FamilyOf(placed.System, laidOut.Id) == GridObjects.VerticalFamily;
                var a = ToLocal(line.Start, center, angle);
                var b = ToLocal(line.End, center, angle);
                if (Clip(a, b, width / 2, height / 2, out Segment2 clipped) && clipped.Vector.Length > 1)
                {
                    result.Add(new ClippedAxis(clipped, name, vertical, laidOut.GroupId));
                }
            }

            return result;
        }

        /// <summary>Cắt cung theo hình chữ nhật [−hw, hw] × [−hh, hh] → các khúc nằm trong (dài &gt; 1 mm).</summary>
        public static List<Curve2> ClipArc(Curve2 arc, double hw, double hh)
        {
            var pieces = new List<Curve2>();
            if (arc is null || !arc.IsArc)
            {
                return pieces;
            }

            var corners = new[] { new Vector2(-hw, -hh), new Vector2(hw, -hh), new Vector2(hw, hh), new Vector2(-hw, hh) };
            var cuts = new List<double> { 0, 1 };
            for (int i = 0; i < 4; i++)
            {
                foreach ((Vector2 point, _, _) in CurveIntersect.Between(arc, Curve2.Line(corners[i], corners[(i + 1) % 4])))
                {
                    cuts.Add(arc.ClosestParameter(point));
                }
            }

            cuts = cuts.Distinct().OrderBy(t => t).ToList();
            bool Inside(Vector2 p) => p.X >= -hw - Tolerance.Length && p.X <= hw + Tolerance.Length && p.Y >= -hh - Tolerance.Length && p.Y <= hh + Tolerance.Length;
            for (int k = 0; k + 1 < cuts.Count; k++)
            {
                double t0 = cuts[k], t1 = cuts[k + 1];
                if ((t1 - t0) * arc.Length <= 1 || !Inside(arc.PointAt((t0 + t1) / 2)))
                {
                    continue;
                }

                pieces.Add(arc.Sub(t0, t1));
            }

            return pieces;
        }

        /// <summary>
        /// Bố cục khung trích đoạn: viền vùng (phóng k), trục cắt + kéo ra ngoài viền 2 × chữ + bóng tên ở đầu dưới / trái,
        /// dim chuỗi trục (số thật) dưới / trái ngoài bóng tên (+ dim tổng khi ≥ 3 trục), tên + tỷ lệ căn giữa phía dưới.
        /// </summary>
        public static DetailLayout Layout(DetailView view, IReadOnlyList<ClippedAxis> axes, double textHeight, double bubbleRadius, string scaleText)
        {
            double k = view.Magnification;
            double halfW = view.Width * k / 2;
            double halfH = view.Height * k / 2;
            double ext = textHeight * 2;
            var layout = new DetailLayout { BubbleRadius = bubbleRadius };
            var c = new[] { new Vector2(-halfW, -halfH), new Vector2(halfW, -halfH), new Vector2(halfW, halfH), new Vector2(-halfW, halfH) };
            for (int i = 0; i < 4; i++)
            {
                layout.Border.Add(new Segment2(c[i], c[(i + 1) % 4]));
            }

            double lowest = -halfH;
            double leftmost = -halfW;
            var straight = new List<(ClippedAxis Axis, Vector2 BubbleEnd, Vector2 Toward)>(); // để dim nhóm xiên
            foreach (ClippedAxis axis in axes ?? Array.Empty<ClippedAxis>())
            {
                if (axis.Arc is Curve2 arc)
                {
                    // Cung: phóng k; bóng ở đầu đầu, nối bằng đoạn thẳng theo tiếp tuyến ra ngoài.
                    Curve2 big = Curve2.Arc(arc.Center * k, arc.Radius * k, arc.StartAngle, arc.Sweep);
                    layout.Arcs.Add(big);
                    Vector2 outwardArc = big.TangentAt(0) * -1;
                    Vector2 lead = big.Start + (outwardArc * ext);
                    layout.Axes.Add(new Segment2(big.Start, lead));
                    Vector2 arcBubble = lead + (outwardArc * bubbleRadius);
                    layout.Bubbles.Add((arcBubble, axis.Name));
                    lowest = Math.Min(lowest, arcBubble.Y - bubbleRadius);
                    leftmost = Math.Min(leftmost, arcBubble.X - bubbleRadius);
                    continue;
                }

                Vector2 a = axis.Line.Start * k;
                Vector2 b = axis.Line.End * k;
                Vector2 dir = (b - a).Normalized();

                // Đầu "bóng tên": đầu dưới cho trục dọc, đầu trái cho trục ngang.
                bool startIsBubble = axis.Vertical ? a.Y <= b.Y : a.X <= b.X;
                Vector2 bubbleEnd = startIsBubble ? a - (dir * ext) : b + (dir * ext);
                Vector2 otherEnd = startIsBubble ? b + (dir * ext) : a - (dir * ext);
                Vector2 outward = startIsBubble ? -dir : dir;
                layout.Axes.Add(new Segment2(bubbleEnd, otherEnd));
                Vector2 bubble = bubbleEnd + (outward * bubbleRadius);
                layout.Bubbles.Add((bubble, axis.Name));
                straight.Add((axis, bubble, outward * -1));
                lowest = Math.Min(lowest, bubble.Y - bubbleRadius);
                leftmost = Math.Min(leftmost, bubble.X - bubbleRadius);
            }

            // Dim chuỗi trục dọc (phía dưới) và trục ngang (bên trái) — chỉ trục song song với cạnh vùng.
            List<double> xs = (axes ?? Array.Empty<ClippedAxis>())
                .Where(x => x.Arc is null && x.Vertical && Math.Abs(x.Line.Vector.X) < 1e-6).Select(x => x.Line.Start.X).OrderBy(x => x).ToList();
            List<double> ys = (axes ?? Array.Empty<ClippedAxis>())
                .Where(x => x.Arc is null && !x.Vertical && Math.Abs(x.Line.Vector.Y) < 1e-6).Select(x => x.Line.Start.Y).OrderBy(y => y).ToList();
            double dimRow = lowest - (textHeight * 1.5);
            double dimCol = leftmost - (textHeight * 1.5);
            AddChain(layout, xs, k, dimRow, textHeight, vertical: false);
            AddChain(layout, ys, k, dimCol, textHeight, vertical: true);
            AddObliqueChains(layout, straight, k, bubbleRadius, textHeight);
            if (xs.Count >= 2)
            {
                lowest = dimRow - (xs.Count >= 3 ? textHeight * 2 : 0);
            }

            string title = DetailRules.Title(view);
            double titleHeight = textHeight * 2;
            double titleY = lowest - (textHeight * 3) - (titleHeight / 2);
            double half = ViewRules.UnderlineWidth(title, titleHeight) / 2;
            double underlineY = titleY - (titleHeight * 0.75);
            layout.Title = new PlanTitleLayout
            {
                Title = title,
                ScaleText = scaleText ?? string.Empty,
                TitleHeight = titleHeight,
                TitleCenter = new Vector2(0, titleY),
                Underline = new Segment2(new Vector2(-half, underlineY), new Vector2(half, underlineY)),
                ScaleHeight = textHeight,
                ScaleCenter = new Vector2(0, underlineY - (textHeight * 1.3)),
            };
            return layout;
        }

        /// <summary>Chỗ đặt bóng ký hiệu trên khung vùng trích (cục bộ khung, ngoài góc phải trên).</summary>
        public static Vector2 LabelCenter(double width, double height, double bubbleRadius) =>
            new Vector2((width / 2) + bubbleRadius, (height / 2) + bubbleRadius);

        private static void AddChain(DetailLayout layout, List<double> positions, double k, double row, double textHeight, bool vertical)
        {
            positions = DraftDistinct(positions); // trục cách ≤ 4 mm (lưới vẽ trùng lệch) = một mốc — không dim "1,7" (16/12)
            if (positions.Count < 2)
            {
                return;
            }

            Vector2 P(double along, double across) => vertical ? new Vector2(across, along) : new Vector2(along, across);
            for (int i = 1; i < positions.Count; i++)
            {
                AddDim(layout, P(positions[i - 1] * k, row), P(positions[i] * k, row), positions[i] - positions[i - 1], textHeight, vertical);
            }

            if (positions.Count >= 3)
            {
                double total = row - (textHeight * 2);
                AddDim(layout, P(positions[0] * k, total), P(positions[positions.Count - 1] * k, total),
                    positions[positions.Count - 1] - positions[0], textHeight, vertical);
            }
        }

        /// <summary>
        /// Dim trục theo TỪNG NHÓM xiên (G4): trục thẳng cùng nhóm, song song nhau, không song song cạnh vùng (≥ 2 trục) → một chuỗi dim vuông góc trục,
        /// đặt ngoài bóng tên phía đầu có bóng; chữ xoay theo đường dim (đọc xuôi).
        /// </summary>
        private static void AddObliqueChains(DetailLayout layout, List<(ClippedAxis Axis, Vector2 BubbleEnd, Vector2 Toward)> axes, double k, double bubbleRadius,
            double textHeight)
        {
            foreach (var group in axes.Where(x => x.Axis.GroupId != null).GroupBy(x => x.Axis.GroupId))
            {
                var members = group.ToList();
                Vector2 u = members[0].Toward; // từ bóng vào trong vùng
                bool frameParallel = Math.Abs(u.X) < 1e-6 || Math.Abs(u.Y) < 1e-6;
                if (members.Count < 2 || frameParallel || members.Any(m => Math.Abs(m.Toward.Cross(u)) > 1e-6))
                {
                    continue;
                }

                // Đường dim: lùi ra sau bóng tên xa nhất 1,5 × chữ, vuông góc trục.
                double s0 = members.Min(m => m.BubbleEnd.Dot(u)) - bubbleRadius - (textHeight * 1.5);
                Vector2 v = u.PerpendicularLeft();
                List<Vector2> feet = members
                    .Select(m => (m.Axis.Line.Start * k) + (u * (s0 - (m.Axis.Line.Start * k).Dot(u))))
                    .OrderBy(p => p.Dot(v))
                    .ToList();
                feet = feet.Aggregate(new List<Vector2>(), (kept, p) => { if (kept.Count == 0 || (p - kept[kept.Count - 1]).Dot(v) > Tolerance.Draft * k) { kept.Add(p); } return kept; }); // trục cách ≤ 4 mm = một (16/12)
                double rotation = Math.Atan2(v.Y, v.X);
                if (rotation <= -Math.PI / 2 || rotation > Math.PI / 2)
                {
                    rotation += rotation > 0 ? -Math.PI : Math.PI; // chữ đọc xuôi
                }

                for (int i = 1; i < feet.Count; i++)
                {
                    Vector2 a = feet[i - 1], b = feet[i];
                    Vector2 mid = (a + b) * 0.5;
                    layout.Dims.Add(new DimLine
                    {
                        A = a,
                        B = b,
                        Text = (a.DistanceTo(b) / k).ToString("0.##", CultureInfo.InvariantCulture),
                        TextAt = mid + (Angles.Direction(rotation + (Math.PI / 2)) * (textHeight * 0.75)),
                        TextRotation = rotation,
                    });
                }
            }
        }

        /// <summary>Mốc đã sắp tăng dần, bỏ mốc cách mốc giữ trước nó ≤ <see cref="Tolerance.Draft"/> (sai số bản vẽ 4 mm).</summary>
        private static List<double> DraftDistinct(List<double> positions)
        {
            var result = new List<double>();
            foreach (double p in positions.OrderBy(p => p))
            {
                if (result.Count == 0 || p - result[result.Count - 1] > Tolerance.Draft)
                {
                    result.Add(p);
                }
            }

            return result;
        }

        private static void AddDim(DetailLayout layout, Vector2 a, Vector2 b, double real, double textHeight, bool vertical)
        {
            Vector2 mid = (a + b) * 0.5;
            layout.Dims.Add(new DimLine
            {
                A = a,
                B = b,
                Text = real.ToString("0.##", CultureInfo.InvariantCulture),
                TextAt = vertical ? mid + new Vector2(-textHeight * 0.75, 0) : mid + new Vector2(0, textHeight * 0.75),
                Vertical = vertical,
            });
        }

        /// <summary>Cắt đoạn ab theo hình chữ nhật [−hw, hw] × [−hh, hh] (Liang–Barsky).</summary>
        public static bool Clip(Vector2 a, Vector2 b, double hw, double hh, out Segment2 clipped)
        {
            double t0 = 0;
            double t1 = 1;
            Vector2 d = b - a;
            double[] p = { -d.X, d.X, -d.Y, d.Y };
            double[] q = { a.X + hw, hw - a.X, a.Y + hh, hh - a.Y };
            for (int i = 0; i < 4; i++)
            {
                if (Math.Abs(p[i]) < 1e-12)
                {
                    if (q[i] < 0)
                    {
                        clipped = default;
                        return false;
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

            if (t0 > t1)
            {
                clipped = default;
                return false;
            }

            clipped = new Segment2(a + (d * t0), a + (d * t1));
            return true;
        }
    }

    /// <summary>Serializer trích đoạn — khai báo ở MỘT chỗ (rule data-schema).</summary>
    public static class DetailStorage
    {
        public const string DetailType = "tpa.detailview";

        public const string CalloutType = "tpa.callout";

        public static readonly EnvelopeSerializer<DetailView> Details = new EnvelopeSerializer<DetailView>(DetailType, 1);

        public static readonly EnvelopeSerializer<CalloutBoundary> Callouts = new EnvelopeSerializer<CalloutBoundary>(CalloutType, 1);

        public static bool IsDetail(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DetailType, StringComparison.Ordinal);

        public static bool IsCallout(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, CalloutType, StringComparison.Ordinal);
    }
}
