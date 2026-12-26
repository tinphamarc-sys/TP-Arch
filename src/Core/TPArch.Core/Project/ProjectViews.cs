using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Khung mặt bằng một tầng (P2c-3, spec project/README.md "Khung mặt bằng"): tên bản vẽ + tỷ lệ đặt dưới lưới trục của tầng.
    /// Lưu trên BlockReference của khung; điểm gốc / góc = điểm gốc / góc của block lưới đi kèm (<see cref="GridHandle"/>).
    /// </summary>
    [DataContract]
    public sealed class PlanView
    {
        public PlanView()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Tầng của mặt bằng (Id trong <see cref="ProjectModel.Levels"/>).</summary>
        [DataMember(Name = "levelId", Order = 2)]
        public string LevelId { get; set; } = null!;

        /// <summary>Tên bản vẽ tự đặt; rỗng = "MẶT BẰNG " + tên tầng (tự đổi khi đổi tên tầng).</summary>
        [DataMember(Name = "title", Order = 3)]
        public string Title { get; set; } = null!;

        /// <summary>Tỷ lệ ghi dưới tên (1:n); 0 = theo tỷ lệ bản vẽ ở Cài đặt.</summary>
        [DataMember(Name = "scale", Order = 4)]
        public double Scale { get; set; }

        [DataMember(Name = "originX", Order = 5)]
        public double OriginX { get; set; }

        [DataMember(Name = "originY", Order = 6)]
        public double OriginY { get; set; }

        [DataMember(Name = "angle", Order = 7)]
        public double Angle { get; set; }

        /// <summary>Handle block lưới trục của mặt bằng (0 = không có); khung bám theo lưới khi Cập nhật.</summary>
        [DataMember(Name = "gridHandle", Order = 8)]
        public long GridHandle { get; set; }

        /// <summary>Cao chữ ở lần vẽ gần nhất (như <see cref="LevelMark.DrawnHeight"/>); 0 = bản vẽ cũ chưa ghi.</summary>
        [DataMember(Name = "drawnHeight", Order = 9, EmitDefaultValue = false)]
        public double DrawnHeight { get; set; }

        public PlanView Clone() => (PlanView)MemberwiseClone();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("D");
            LevelId = string.Empty;
            Title = string.Empty;
        }
    }

    /// <summary>
    /// Ký hiệu cos (▽ + chữ) gắn với một tầng (+ độ lệch, vd. sàn WC −50). Chữ cos tự tính lại khi đổi cos tầng → Cập nhật.
    /// </summary>
    [DataContract]
    public sealed class LevelMark
    {
        public LevelMark()
        {
            SetDefaults();
        }

        [DataMember(Name = "levelId", Order = 1)]
        public string LevelId { get; set; } = null!;

        /// <summary>Lệch so với cos tầng (mm), vd. −50 cho sàn WC. Cos tự do (<see cref="LevelId"/> rỗng — ADR-0025) = cos tuyệt đối (mm).</summary>
        [DataMember(Name = "offset", Order = 2)]
        public double Offset { get; set; }

        /// <summary>Mã BIM ổn định (ADR-0011 I7, vân tay); rỗng ở bản vẽ cũ → cấp khi vẽ lại.</summary>
        [DataMember(Name = "id", Order = 3, EmitDefaultValue = false)]
        public string Id { get; set; } = null!;

        /// <summary>
        /// Tỷ lệ chèn tool đã đặt ở lần vẽ gần nhất; 0 = bản vẽ cũ chưa ghi. Tỷ lệ trên bản vẽ khác số này là phần người dùng đã phóng, lật: giữ (AGENTS mục 29).
        /// </summary>
        [DataMember(Name = "drawnScale", Order = 4, EmitDefaultValue = false)]
        public double DrawnScale { get; set; }

        /// <summary>Cao chữ ở lần vẽ gần nhất: khối người dùng đã tự sửa thì không vẽ lại, chỉ phóng theo khi đổi tỷ lệ bản vẽ.</summary>
        [DataMember(Name = "drawnHeight", Order = 5, EmitDefaultValue = false)]
        public double DrawnHeight { get; set; }

        /// <summary>
        /// Tỷ lệ riêng của mặt bằng nó đang đứng, hoặc vừa rời: kéo, lật ra ngoài mọi mặt bằng thì cỡ ký hiệu giữ nguyên. 0 = theo tỷ lệ bản vẽ ở Cài đặt.
        /// </summary>
        [DataMember(Name = "scale", Order = 6, EmitDefaultValue = false)]
        public double Scale { get; set; }

        public LevelMark Clone() => (LevelMark)MemberwiseClone();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Id ??= string.Empty;

        private void SetDefaults()
        {
            LevelId = string.Empty;
            Id = string.Empty;
        }
    }

    /// <summary>Hình ký hiệu cos mẫu của tool (toạ độ cục bộ, gốc = điểm đo cos = mũi ▽).</summary>
    public sealed class LevelMarkShape
    {
        /// <summary>Tam giác tô đặc (mũi ở gốc).</summary>
        public List<Vector2> Triangle { get; } = new List<Vector2>();

        public List<Segment2> Lines { get; } = new List<Segment2>();

        /// <summary>Điểm chân trái chữ cos.</summary>
        public Vector2 TextPosition { get; set; }

        public double TextHeight { get; set; }

        public string Text { get; set; } = string.Empty;

        /// <summary>Cùng một hình (không kể chữ viết gì).</summary>
        public bool SameShape(LevelMarkShape other) => other != null
            && Triangle.Count == other.Triangle.Count && Triangle.Zip(other.Triangle, PlanTitleLayout.Near).All(same => same)
            && Lines.Count == other.Lines.Count && Lines.Zip(other.Lines, PlanTitleLayout.Near).All(same => same)
            && PlanTitleLayout.Near(TextPosition, other.TextPosition) && Math.Abs(TextHeight - other.TextHeight) <= PlanTitleLayout.Slack;
    }

    /// <summary>Bố cục tên bản vẽ dưới lưới (toạ độ cục bộ của lưới: gốc = giao trục đầu, góc 0).</summary>
    public sealed class PlanTitleLayout
    {
        public Vector2 TitleCenter { get; set; }

        public double TitleHeight { get; set; }

        public Segment2 Underline { get; set; }

        public Vector2 ScaleCenter { get; set; }

        public double ScaleHeight { get; set; }

        public string Title { get; set; } = string.Empty;

        public string ScaleText { get; set; } = string.Empty;

        /// <summary>Nét mảnh thứ hai dưới <see cref="Underline"/>.</summary>
        public Segment2 SecondLine
        {
            get
            {
                var down = new Vector2(0, TitleHeight * 0.12);
                return new Segment2(Underline.Start - down, Underline.End - down);
            }
        }

        /// <summary>Lệch dưới mức này (mm) thì coi là một.</summary>
        internal const double Slack = 0.01;

        /// <summary>Cùng một hình (không kể chữ viết gì).</summary>
        public bool SameShape(PlanTitleLayout other) => other != null
            && Near(TitleCenter, other.TitleCenter) && Near(ScaleCenter, other.ScaleCenter) && Near(Underline, other.Underline)
            && Math.Abs(TitleHeight - other.TitleHeight) <= Slack && Math.Abs(ScaleHeight - other.ScaleHeight) <= Slack;

        internal static bool Near(Vector2 a, Vector2 b) => a.DistanceTo(b) <= Slack;

        internal static bool Near(Segment2 a, Segment2 b) => Near(a.Start, b.Start) && Near(a.End, b.End);
    }

    /// <summary>Quy tắc khung nhìn (thuần, có test <c>ProjectViewTests</c>).</summary>
    public static class ViewRules
    {
        public const string PlanPrefix = "MẶT BẰNG ";

        private static readonly CultureInfo UpperCulture = CultureInfo.InvariantCulture;

        public static string PlanTitle(ProjectModel project, PlanView view)
        {
            if (!string.IsNullOrWhiteSpace(view.Title))
            {
                return view.Title.Trim();
            }

            BuildingLevel? level = project.Levels.FirstOrDefault(l => l.Id == view.LevelId);
            return level is null ? PlanPrefix + "(TẦNG ĐÃ XÓA)" : PlanPrefix + level.Name.Trim().ToUpper(UpperCulture);
        }

        /// <summary>"TL 1:100".</summary>
        public static string ScaleText(double scale) =>
            scale > 0 ? "TL 1:" + scale.ToString("0.##", CultureInfo.InvariantCulture) : string.Empty;

        /// <summary>
        /// Chữ cos của ký hiệu; null nếu tầng không còn. Cos tự do (không gắn tầng — vẽ trước, định nghĩa sau, ADR-0025): <see cref="LevelMark.Offset"/> là cos
        /// tuyệt đối.
        /// </summary>
        public static string? MarkText(ProjectModel project, LevelMark mark)
        {
            if (string.IsNullOrEmpty(mark.LevelId))
            {
                return ProjectRules.FormatCos(mark.Offset);
            }

            BuildingLevel? level = project.Levels.FirstOrDefault(l => l.Id == mark.LevelId);
            return level is null ? null : ProjectRules.FormatCos(level.Elevation + mark.Offset);
        }

        /// <summary>
        /// Ký hiệu cos mẫu: ▽ cạnh = 1,2 × cao chữ, mũi tại gốc; nét ngang qua đáy ▽ kéo sang phải bằng bề rộng chữ;
        /// chữ cos nằm trên nét ngang, bắt đầu từ mép trái ▽.
        /// </summary>
        public static LevelMarkShape DefaultMark(string text, double textHeight)
        {
            if (!(textHeight > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(textHeight));
            }

            double side = textHeight * 1.2;
            double h = side * Math.Sqrt(3) / 2;
            var shape = new LevelMarkShape { Text = text ?? string.Empty, TextHeight = textHeight };
            var left = new Vector2(-side / 2, h);
            var right = new Vector2(side / 2, h);
            shape.Triangle.Add(Vector2.Zero);
            shape.Triangle.Add(right);
            shape.Triangle.Add(left);
            double length = side + EstimateWidth(shape.Text, textHeight);
            shape.Lines.Add(new Segment2(left, new Vector2(left.X + length, h)));
            shape.TextPosition = new Vector2(left.X, h + (textHeight * 0.35));
            return shape;
        }

        /// <summary>Bề rộng ước tính của chữ (Arial / romans: ~0,75 × cao mỗi ký tự).</summary>
        public static double EstimateWidth(string text, double height) => (text ?? string.Empty).Length * height * 0.75;

        /// <summary>Nét gạch chân tên bản vẽ dài bao nhiêu: trùm hết chữ, dư một chút hai đầu; chẵn số chữ của <see cref="EstimateWidth"/> để <see cref="IsToolTitle"/> nhận ra.</summary>
        public static double UnderlineWidth(string title, double height)
        {
            double one = EstimateWidth("0", height);
            return one * Math.Max((title ?? string.Empty).Length, Math.Ceiling((LetterWidths.Of(title, height) / one) + 0.4));
        }

        /// <summary>Khung bao lưới (toạ độ lưới, gốc 0 góc 0) gồm cả bóng tên trục — trục cung chia dây cung (G1b: tính bằng <see cref="GridLayout"/>).</summary>
        public static (Vector2 Min, Vector2 Max) GridBounds(GridSystem grid, double bubbleRadius)
        {
            if (grid is null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            var tolerances = new GridTolerances();
            GridShape shape = GridLayout.Compute(grid, new GridLayoutOptions { BubbleRadius = bubbleRadius, Tolerances = tolerances })
                .ToShape(tolerances.ChordSagitta);
            IEnumerable<Vector2> points = shape.Lines.SelectMany(l => new[] { l.Start, l.End })
                .Concat(shape.Bubbles.SelectMany(b => new[] { b.Center - new Vector2(bubbleRadius, bubbleRadius), b.Center + new Vector2(bubbleRadius, bubbleRadius) }));
            List<Vector2> list = points.ToList();
            if (list.Count == 0)
            {
                return (Vector2.Zero, Vector2.Zero);
            }

            return (new Vector2(list.Min(p => p.X), list.Min(p => p.Y)), new Vector2(list.Max(p => p.X), list.Max(p => p.Y)));
        }

        /// <summary>Lưới v1 (bỏ gốc / góc) — giữ cho bảng lưới / test cũ; tính bằng lưới v2.</summary>
        public static (Vector2 Min, Vector2 Max) GridBounds(AxisGrid grid, double bubbleRadius) => GridBounds(Local(grid), bubbleRadius);

        /// <summary>
        /// Tên bản vẽ (cao 2 × chữ, gạch chân) + tỷ lệ (cao 1 × chữ) căn giữa dưới lưới, cách bóng tên trục 3 × chữ — hoặc cách dim phía
        /// dưới 3 × chữ: <paramref name="bottomReserve"/> = <see cref="AnnotationRules.BottomReserve"/> của bộ dim tự động (0 = không có).
        /// </summary>
        public static PlanTitleLayout PlanTitleLayout(GridSystem grid, double bubbleRadius, double textHeight, string title, string scaleText, double bottomReserve = 0)
        {
            (Vector2 min, Vector2 max) = GridBounds(grid, bubbleRadius);
            return PlanTitleLayout(min, max, textHeight, title, scaleText, bottomReserve);
        }

        /// <summary>Như trên, theo khung bao bất kỳ (mặt bằng đã quét — V6: khung quét thay lưới + bóng).</summary>
        public static PlanTitleLayout PlanTitleLayout(Vector2 min, Vector2 max, double textHeight, string title, string scaleText, double bottomReserve = 0)
        {
            double titleY = min.Y - Math.Max(bottomReserve, 0) - (textHeight * 4);
            return PlanTitleAt(new Vector2((min.X + max.X) / 2, titleY), textHeight, title, scaleText);
        }

        /// <summary>Tên bản vẽ, gạch chân, tỷ lệ quanh tâm chữ tên <paramref name="center"/>.</summary>
        public static PlanTitleLayout PlanTitleAt(Vector2 center, double textHeight, string title, string scaleText) =>
            TitleShape(center, textHeight, UnderlineWidth(title, textHeight * 2), title, scaleText);

        private static PlanTitleLayout TitleShape(Vector2 center, double textHeight, double width, string title, string scaleText)
        {
            double titleHeight = textHeight * 2;
            double half = width / 2;
            double underlineY = center.Y - (titleHeight * 0.75);
            return new PlanTitleLayout
            {
                Title = title,
                ScaleText = scaleText,
                TitleHeight = titleHeight,
                TitleCenter = center,
                Underline = new Segment2(new Vector2(center.X - half, underlineY), new Vector2(center.X + half, underlineY)),
                ScaleHeight = textHeight,
                ScaleCenter = new Vector2(center.X, underlineY - (textHeight * 1.3)),
            };
        }

        /// <summary>Hình đọc từ khối đúng là hình tool vẽ (chỗ nào, cao chữ, dài bao nhiêu chữ cũng được)? Không → người dùng đã tự sửa khối: giữ (AGENTS mục 29).</summary>
        public static bool IsToolTitle(PlanTitleLayout seen)
        {
            if (seen is null || !(seen.ScaleHeight > 0))
            {
                return false;
            }

            int letters = Letters(seen.Underline.Length, seen.TitleHeight);
            return letters >= 0 && TitleShape(seen.TitleCenter, seen.ScaleHeight, letters * EstimateWidth("0", seen.ScaleHeight * 2), string.Empty, string.Empty).SameShape(seen);
        }

        /// <summary>Như <see cref="IsToolTitle"/>, cho ký hiệu cos (<see cref="DefaultMark"/>).</summary>
        public static bool IsToolMark(LevelMarkShape seen)
        {
            if (seen is null || !(seen.TextHeight > 0) || seen.Lines.Count != 1)
            {
                return false;
            }

            int letters = Letters(seen.Lines[0].Length - (seen.TextHeight * 1.2), seen.TextHeight);
            return letters >= 0 && DefaultMark(new string('0', letters), seen.TextHeight).SameShape(seen);
        }

        /// <summary>Bao nhiêu chữ thì dài chừng này (ngược của <see cref="EstimateWidth"/>).</summary>
        private static int Letters(double width, double height)
        {
            double one = EstimateWidth("0", height);
            return one > 0 && width / one < 10000 ? (int)Math.Round(width / one) : -1;
        }

        /// <summary>
        /// Lưới dời, xoay thì tên bản vẽ đi theo, giữ khoảng người dùng đã đặt so với lưới. Tên không còn ở chỗ tool ghi lần trước = người dùng vừa dời nó (riêng, hoặc cùng cả mặt bằng):
        /// đã ở đúng chỗ người dùng để, không dời thêm. Null = để yên.
        /// </summary>
        /// <param name="now">Tên bản vẽ đang nằm thế nào.</param>
        /// <param name="last">Lần trước tool ghi nằm thế nào (vân tay); bản vẽ cũ không có → null.</param>
        /// <param name="before">Lưới lần trước.</param>
        /// <param name="after">Lưới bây giờ.</param>
        public static PlanarMap? TitleFollow(BlockPose now, BlockPose? last, BlockPose before, BlockPose after) =>
            (last is null || now.Sized(1).Near(last.Value.Sized(1))) && !before.Near(after) ? new PlanarMap(before.At, after.At, after.Turn - before.Turn) : null;

        /// <summary>
        /// Tỷ lệ chèn của ký hiệu cos phải nhân thêm bao nhiêu: tỷ lệ tool muốn bây giờ so với lần vẽ trước. Phần người dùng tự phóng, lật nằm ngoài phép này nên còn nguyên.
        /// </summary>
        /// <param name="wanted">Tỷ lệ chèn tool muốn đặt.</param>
        /// <param name="stamped">Tỷ lệ ghi trong vân tay — bản vẽ cũ chưa có <see cref="LevelMark.DrawnScale"/> (hồi đó tool luôn đặt lại đúng tỷ lệ của nó).</param>
        public static double MarkFactor(LevelMark mark, double wanted, double stamped)
        {
            double drawn = mark.DrawnScale > 0 ? mark.DrawnScale : Math.Abs(stamped);
            return drawn > 0 && wanted > 0 && Math.Abs((wanted / drawn) - 1) > 1e-9 ? wanted / drawn : 1;
        }

        public static PlanTitleLayout PlanTitleLayout(AxisGrid grid, double bubbleRadius, double textHeight, string title, string scaleText, double bottomReserve = 0) =>
            PlanTitleLayout(Local(grid), bubbleRadius, textHeight, title, scaleText, bottomReserve);

        /// <summary>
        /// Chỗ đặt ký hiệu cos sàn khi tạo mặt bằng (toạ độ lưới): giữa ô lưới đầu tiên — lưới dạng v1: ô góc trái dưới; lưới v2 khác: giữa hai nút
        /// gần góc trái dưới khung bao nhất theo hai trục khác nhau; không có nút → cách góc khung 1000.
        /// </summary>
        public static Vector2 DefaultMarkPosition(GridSystem grid)
        {
            if (grid is null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            if (GridMigration.ToAxisGrid(grid) is AxisGrid v1)
            {
                IReadOnlyList<double> xs = v1.VerticalPositions;
                IReadOnlyList<double> ys = v1.HorizontalPositions;
                double x = xs.Count >= 2 ? (xs[0] + xs[1]) / 2 : 1000;
                double y = ys.Count >= 2 ? (ys[0] + ys[1]) / 2 : 1000;
                return new Vector2(x, y);
            }

            GridLayoutResult layout = GridLayout.Compute(grid);
            (Vector2 min, _) = GridBounds(grid, 0);
            List<LaidOutNode> nodes = layout.Nodes.OrderBy(n => n.Point.DistanceTo(min)).ToList();
            if (nodes.Count == 0)
            {
                return min + new Vector2(1000, 1000);
            }

            LaidOutNode first = nodes[0];
            LaidOutNode? diagonal = nodes.Skip(1).FirstOrDefault(n => !n.AxisIds.Intersect(first.AxisIds).Any());
            return diagonal is null ? first.Point + new Vector2(1000, 1000) : (first.Point + diagonal.Point) * 0.5;
        }

        public static Vector2 DefaultMarkPosition(AxisGrid grid) => DefaultMarkPosition(Local(grid));

        /// <summary>Khoảng cách giữa các mặt bằng đặt cạnh nhau (tạo mặt bằng mọi tầng): bề rộng lưới + 30 % (tối thiểu 5000).</summary>
        public static double PlanStep(GridSystem grid, double bubbleRadius)
        {
            (Vector2 min, Vector2 max) = GridBounds(grid, bubbleRadius);
            double width = max.X - min.X;
            return width + Math.Max(5000, width * 0.3);
        }

        public static double PlanStep(AxisGrid grid, double bubbleRadius) => PlanStep(Local(grid), bubbleRadius);

        /// <summary>Điểm (toàn cục) nằm trong khung bao lưới của mặt bằng (để biết đang ghi cos / vẽ trong tầng nào).</summary>
        public static bool Contains(GridSystem grid, double bubbleRadius, Vector2 origin, double angle, Vector2 point) =>
            Containment(grid, bubbleRadius, origin, angle)(point);

        /// <summary>Điểm (toàn cục) nằm trong khung bao của một chỗ đặt lưới.</summary>
        public static bool Contains(PlacedGrid placed, double bubbleRadius, Vector2 point) => Containment(placed, bubbleRadius)(point);

        /// <summary>
        /// Phép thử "điểm thuộc khung bao lưới" — khung bao tính MỘT lần (<see cref="GridLayout"/>), dùng cho vòng lặp nhiều điểm (mỗi tường / cấu kiện).
        /// </summary>
        public static Func<Vector2, bool> Containment(PlacedGrid placed, double bubbleRadius) =>
            Containment((placed ?? throw new ArgumentNullException(nameof(placed))).System, bubbleRadius, placed.Origin, placed.Angle);

        private static Func<Vector2, bool> Containment(GridSystem grid, double bubbleRadius, Vector2 origin, double angle)
        {
            (Vector2 min, Vector2 max) = GridBounds(grid, bubbleRadius);
            double c = Math.Cos(-angle);
            double s = Math.Sin(-angle);
            return point =>
            {
                Vector2 d = point - origin;
                var local = new Vector2((d.X * c) - (d.Y * s), (d.X * s) + (d.Y * c));
                return local.X >= min.X && local.X <= max.X && local.Y >= min.Y && local.Y <= max.Y;
            };
        }

        public static bool Contains(AxisGrid grid, double bubbleRadius, Vector2 origin, double angle, Vector2 point) =>
            Contains(Local(grid), bubbleRadius, origin, angle, point);

        /// <summary>Lưới v1 → lưới v2 cục bộ (bỏ gốc / góc).</summary>
        private static GridSystem Local(AxisGrid grid) => PlacedGrid.FromAxisGrid(grid ?? throw new ArgumentNullException(nameof(grid))).System;
    }

    /// <summary>Một ký hiệu cos tự vẽ trong thư viện cá nhân (<c>%AppData%\TPArch\Symbols\level-marks.json</c> + file .dwg).</summary>
    [DataContract]
    public sealed class LevelMarkSymbol
    {
        [DataMember(Name = "name", Order = 1)]
        public string Name { get; set; } = string.Empty;

        /// <summary>Tên block (cũng là tên file .dwg trong thư mục thư viện).</summary>
        [DataMember(Name = "block", Order = 2)]
        public string Block { get; set; } = string.Empty;

        /// <summary>Tỷ lệ bản vẽ lúc vẽ ký hiệu: chèn ở tỷ lệ S thì phóng S / DrawnScale.</summary>
        [DataMember(Name = "drawnScale", Order = 3)]
        public double DrawnScale { get; set; }

        /// <summary>Hệ số phóng khi chèn ở tỷ lệ bản vẽ <paramref name="drawingScale"/>.</summary>
        public static double InsertScale(double drawnScale, double drawingScale) =>
            drawnScale > 0 && drawingScale > 0 ? drawingScale / drawnScale : 1;
    }

    /// <summary>Thư viện ký hiệu cos cá nhân (JSON).</summary>
    [DataContract]
    public sealed class LevelMarkLibraryData
    {
        public LevelMarkLibraryData()
        {
            Items = new List<LevelMarkSymbol>();
        }

        [DataMember(Name = "items", Order = 1)]
        public List<LevelMarkSymbol> Items { get; set; }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Items ??= new List<LevelMarkSymbol>();
    }

    /// <summary>Serializer khung nhìn / ký hiệu cos — khai báo ở MỘT chỗ (rule data-schema).</summary>
    public static class ViewStorage
    {
        public const string PlanViewType = "tpa.planview";

        public const string LevelMarkType = "tpa.levelmark";

        public static readonly EnvelopeSerializer<PlanView> PlanViews = new EnvelopeSerializer<PlanView>(PlanViewType, 1);

        public static readonly EnvelopeSerializer<LevelMark> LevelMarks = new EnvelopeSerializer<LevelMark>(LevelMarkType, 1);

        public static bool IsPlanView(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, PlanViewType, StringComparison.Ordinal);

        public static bool IsLevelMark(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, LevelMarkType, StringComparison.Ordinal);
    }
}
