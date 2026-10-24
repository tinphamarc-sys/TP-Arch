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

        /// <summary>Lệch so với cos tầng (mm), vd. −50 cho sàn WC.</summary>
        [DataMember(Name = "offset", Order = 2)]
        public double Offset { get; set; }

        public LevelMark Clone() => (LevelMark)MemberwiseClone();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        private void SetDefaults()
        {
            LevelId = string.Empty;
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

        /// <summary>Ghi chú dưới tỷ lệ (vd. "Tường không ghi ký hiệu là T100"); rỗng = không có.</summary>
        public string Note { get; set; } = string.Empty;

        public Vector2 NoteCenter { get; set; }

        public double NoteHeight { get; set; }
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

        /// <summary>Chữ cos của ký hiệu; null nếu tầng không còn.</summary>
        public static string? MarkText(ProjectModel project, LevelMark mark)
        {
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

        /// <summary>Khung bao lưới (cục bộ) gồm cả bóng tên trục.</summary>
        public static (Vector2 Min, Vector2 Max) GridBounds(AxisGrid grid, double bubbleRadius)
        {
            AxisGrid local = Local(grid);
            GridShape shape = GridGeometry.Compute(local, bubbleRadius);
            IEnumerable<Vector2> points = shape.Lines.SelectMany(l => new[] { l.Start, l.End })
                .Concat(shape.Bubbles.SelectMany(b => new[] { b.Center - new Vector2(bubbleRadius, bubbleRadius), b.Center + new Vector2(bubbleRadius, bubbleRadius) }));
            List<Vector2> list = points.ToList();
            if (list.Count == 0)
            {
                return (Vector2.Zero, Vector2.Zero);
            }

            return (new Vector2(list.Min(p => p.X), list.Min(p => p.Y)), new Vector2(list.Max(p => p.X), list.Max(p => p.Y)));
        }

        /// <summary>
        /// Tên bản vẽ (cao 2 × chữ, gạch chân) + tỷ lệ (cao 1 × chữ) căn giữa dưới lưới, cách bóng tên trục 3 × chữ — hoặc cách dim phía
        /// dưới 3 × chữ: <paramref name="bottomReserve"/> = <see cref="AnnotationRules.BottomReserve"/> của bộ dim tự động (0 = không có).
        /// </summary>
        /// <param name="note">Ghi chú dưới tỷ lệ (cao 1 × chữ) — vd. <see cref="WallTagResult.Note"/> của bộ tag kiểu Gọn.</param>
        public static PlanTitleLayout PlanTitleLayout(AxisGrid grid, double bubbleRadius, double textHeight, string title, string scaleText, double bottomReserve = 0, string? note = null)
        {
            (Vector2 min, Vector2 max) = GridBounds(grid, bubbleRadius);
            double cx = (min.X + max.X) / 2;
            double titleHeight = textHeight * 2;
            double titleY = min.Y - Math.Max(bottomReserve, 0) - (textHeight * 3) - (titleHeight / 2);
            double half = EstimateWidth(title, titleHeight) / 2;
            double underlineY = titleY - (titleHeight * 0.75);
            return new PlanTitleLayout
            {
                Title = title,
                ScaleText = scaleText,
                TitleHeight = titleHeight,
                TitleCenter = new Vector2(cx, titleY),
                Underline = new Segment2(new Vector2(cx - half, underlineY), new Vector2(cx + half, underlineY)),
                ScaleHeight = textHeight,
                ScaleCenter = new Vector2(cx, underlineY - (textHeight * 1.3)),
                Note = (note ?? string.Empty).Trim(),
                NoteHeight = textHeight,
                NoteCenter = new Vector2(cx, underlineY - (textHeight * (scaleText.Length > 0 ? 2.9 : 1.3))),
            };
        }

        /// <summary>Chỗ đặt ký hiệu cos sàn khi tạo mặt bằng: giữa ô lưới đầu tiên (góc trái dưới) — cục bộ.</summary>
        public static Vector2 DefaultMarkPosition(AxisGrid grid)
        {
            AxisGrid local = Local(grid);
            IReadOnlyList<double> xs = local.VerticalPositions;
            IReadOnlyList<double> ys = local.HorizontalPositions;
            double x = xs.Count >= 2 ? (xs[0] + xs[1]) / 2 : 1000;
            double y = ys.Count >= 2 ? (ys[0] + ys[1]) / 2 : 1000;
            return new Vector2(x, y);
        }

        /// <summary>Khoảng cách giữa các mặt bằng đặt cạnh nhau (tạo mặt bằng mọi tầng): bề rộng lưới + 30 % (tối thiểu 5000).</summary>
        public static double PlanStep(AxisGrid grid, double bubbleRadius)
        {
            (Vector2 min, Vector2 max) = GridBounds(grid, bubbleRadius);
            double width = max.X - min.X;
            return width + Math.Max(5000, width * 0.3);
        }

        /// <summary>Điểm (toàn cục) nằm trong khung bao lưới của mặt bằng (để biết đang ghi cos / vẽ trong tầng nào).</summary>
        public static bool Contains(AxisGrid grid, double bubbleRadius, Vector2 origin, double angle, Vector2 point)
        {
            Vector2 d = point - origin;
            double c = Math.Cos(-angle);
            double s = Math.Sin(-angle);
            var local = new Vector2((d.X * c) - (d.Y * s), (d.X * s) + (d.Y * c));
            (Vector2 min, Vector2 max) = GridBounds(grid, bubbleRadius);
            return local.X >= min.X && local.X <= max.X && local.Y >= min.Y && local.Y <= max.Y;
        }

        private static AxisGrid Local(AxisGrid grid)
        {
            AxisGrid local = grid.Clone();
            local.OriginX = 0;
            local.OriginY = 0;
            local.Angle = 0;
            return local;
        }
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
