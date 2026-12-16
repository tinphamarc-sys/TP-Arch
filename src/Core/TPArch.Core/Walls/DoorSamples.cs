using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Settings;

namespace TPArch.Core.Walls
{
    /// <summary>Ba mặt của cửa (spec walls/door-views.md): mặt bằng, mặt đứng, mặt cắt — cũng là hậu tố tên block <c>&lt;Mã&gt;_CUA_&lt;mã cửa&gt;_MB/MD/MC</c>.</summary>
    public static class DoorViewKind
    {
        public const string Plan = "mb";
        public const string Elevation = "md";
        public const string Section = "mc";

        public static readonly IReadOnlyList<string> All = new[] { Plan, Elevation, Section };

        /// <summary>Hậu tố tên block (câu 9).</summary>
        public static string Suffix(string view) => (view ?? string.Empty).ToUpperInvariant();
    }

    /// <summary>Xoay / lật mẫu đã chọn trên mini panel (người dùng 30/11: "chọn nhầm hướng người dùng không phải pick chọn lại").</summary>
    public static class DoorSampleTransform
    {
        /// <summary>Lật trái ↔ phải.</summary>
        public const string FlipX = "flipx";

        /// <summary>Lật trên ↔ dưới (mặt bằng: đổi phía mặt tường).</summary>
        public const string FlipY = "flipy";

        /// <summary>Xoay 90° ngược chiều kim đồng hồ (mặt đứng / mặt cắt).</summary>
        public const string Rotate = "rotate";
    }

    /// <summary>Vị trí mẫu trong bề dày tường (câu 5): sát mặt tường phía cửa mở (mặc định) / giữa / sát mặt kia.</summary>
    public static class DoorDepthPlacement
    {
        public const string Open = "open";
        public const string Center = "center";
        public const string Other = "other";

        public static string Normalize(string? value) => value == Center || value == Other ? value : Open;
    }

    /// <summary>
    /// Một nét / một vùng hatch của mẫu cửa, toạ độ trong hệ của mẫu (<see cref="DoorSample"/>). Mỗi vòng = [x, y, bulge] từng đỉnh (<see cref="GridAxisPolyline.Pack"/>);
    /// nét có một vòng, hatch có một hoặc nhiều vòng (vòng ngoài + lỗ).
    /// </summary>
    [DataContract]
    public sealed class DoorSampleShape
    {
        public DoorSampleShape()
        {
            SetDefaults();
        }

        [DataMember(Name = "loops", Order = 1)]
        public List<List<double>> Loops { get; set; } = null!;

        /// <summary>Nét khép kín (hatch luôn kín).</summary>
        [DataMember(Name = "closed", Order = 2)]
        public bool Closed { get; set; }

        /// <summary>Nét đứt trong mẫu → nét khuất (câu 4).</summary>
        [DataMember(Name = "hidden", Order = 3, EmitDefaultValue = false)]
        public bool Hidden { get; set; }

        /// <summary>Vùng hatch (người dùng: "nhận hatch đưa về quy chuẩn").</summary>
        [DataMember(Name = "hatch", Order = 4, EmitDefaultValue = false)]
        public bool IsHatch { get; set; }

        /// <summary>Tên mẫu hatch gốc trong mẫu cửa (để nhận vật liệu / hỏi lại).</summary>
        [DataMember(Name = "pattern", Order = 5, EmitDefaultValue = false)]
        public string Pattern { get; set; } = null!;

        /// <summary>Id vật liệu ⚙ Tiêu chuẩn của hatch; rỗng = hatch lạ, chờ người dùng chọn.</summary>
        [DataMember(Name = "material", Order = 6, EmitDefaultValue = false)]
        public string Material { get; set; } = null!;

        /// <summary>Góc mẫu hatch (radian, trong hệ của mẫu) — giữ như mẫu người dùng vẽ (ảnh 30/11: kính 45°).</summary>
        [DataMember(Name = "angle", Order = 7, EmitDefaultValue = false)]
        public double Angle { get; set; }

        /// <summary>Tỉ lệ mẫu hatch như mẫu vẽ (mật độ giữ nguyên khi giãn cửa); 0 = không rõ.</summary>
        [DataMember(Name = "scale", Order = 8, EmitDefaultValue = false)]
        public double Scale { get; set; }

        /// <summary>
        /// Chữ của người dùng trong mẫu (10/12 — "quét chọn cửa thì giữ lại chữ và ký hiệu của người dùng"): khác rỗng = hình CHỮ — vòng duy nhất một điểm = TÂM chữ, góc
        /// <see cref="Angle"/> (radian), cao <see cref="TextHeight"/> (mm bản vẽ, không giãn theo cỡ cửa). Chữ không tính vào khung bao / dải mép của mẫu.
        /// </summary>
        [DataMember(Name = "text", Order = 9, EmitDefaultValue = false)]
        public string Text { get; set; } = null!;

        [DataMember(Name = "textHeight", Order = 10, EmitDefaultValue = false)]
        public double TextHeight { get; set; }

        /// <summary>Hình chữ (xem <see cref="Text"/>).</summary>
        public bool IsText => !string.IsNullOrEmpty(Text);

        /// <summary>Mẫu hatch tô đặc (mũi tên / ký hiệu tô đặc — không cần vật liệu, không bị khoét theo đố).</summary>
        public bool IsSolidFill => IsHatch && string.Equals(Pattern, SolidPattern, StringComparison.OrdinalIgnoreCase);

        /// <summary>Tên mẫu hatch tô đặc của AutoCAD.</summary>
        public const string SolidPattern = "SOLID";

        public static DoorSampleShape Curve(IEnumerable<BulgePoint> points, bool closed, bool hidden = false) =>
            new DoorSampleShape { Loops = new List<List<double>> { GridAxisPolyline.Pack(points) }, Closed = closed, Hidden = hidden };

        public static DoorSampleShape Hatch(string pattern, IEnumerable<IEnumerable<BulgePoint>> loops, double angle = 0, double scale = 0) =>
            new DoorSampleShape { Loops = loops.Select(GridAxisPolyline.Pack).ToList(), Closed = true, IsHatch = true, Pattern = pattern ?? string.Empty, Angle = angle, Scale = scale };

        /// <summary>Chữ của người dùng: <paramref name="center"/> = tâm chữ, <paramref name="angle"/> radian, <paramref name="height"/> mm bản vẽ.</summary>
        public static DoorSampleShape Note(string text, Vector2 center, double height, double angle = 0) => new DoorSampleShape
        {
            Loops = new List<List<double>> { GridAxisPolyline.Pack(new[] { new BulgePoint(center, 0) }) },
            Text = text ?? string.Empty,
            TextHeight = height,
            Angle = angle,
        };

        /// <summary>Các vòng dưới dạng đỉnh có bulge.</summary>
        public List<List<BulgePoint>> Points() => (Loops ?? new List<List<double>>()).Select(l => GridAxisPolyline.Unpack(l)).ToList();

        /// <summary>Bản chép với các vòng mới (giữ kiểu nét / hatch / vật liệu).</summary>
        public DoorSampleShape With(IEnumerable<IEnumerable<BulgePoint>> loops) => new DoorSampleShape
        {
            Loops = loops.Select(GridAxisPolyline.Pack).ToList(),
            Closed = Closed,
            Hidden = Hidden,
            IsHatch = IsHatch,
            Pattern = Pattern,
            Material = Material,
            Angle = Angle,
            Scale = Scale,
            Text = Text,
            TextHeight = TextHeight,
        };

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Loops ??= new List<List<double>>();
            Pattern ??= string.Empty;
            Material ??= string.Empty;
            Text ??= string.Empty;
        }

        private void SetDefaults()
        {
            Loops = new List<List<double>>();
            Pattern = string.Empty;
            Material = string.Empty;
            Text = string.Empty;
        }
    }

    /// <summary>Một giá trị tham số động lúc chọn mẫu (số ghi dạng bất biến; chữ = trạng thái hiện / danh sách).</summary>
    [DataContract]
    public sealed class DoorDynamicValue
    {
        public DoorDynamicValue()
        {
            Name = string.Empty;
            Value = string.Empty;
        }

        public DoorDynamicValue(string name, string value, bool number)
        {
            Name = name ?? string.Empty;
            Value = value ?? string.Empty;
            Number = number;
        }

        [DataMember(Name = "name", Order = 1)]
        public string Name { get; set; }

        [DataMember(Name = "value", Order = 2)]
        public string Value { get; set; }

        [DataMember(Name = "number", Order = 3, EmitDefaultValue = false)]
        public bool Number { get; set; }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Name ??= string.Empty;
            Value ??= string.Empty;
        }
    }

    /// <summary>
    /// Mẫu mặt đứng / mặt cắt là BLOCK ĐỘNG (spec door-views.md câu 2, chặng DV4): khi vẽ, tool chèn chính block đó (lồng trong block <c>…_CUA_&lt;mã&gt;_MD/MC</c>) với tham số đã đặt
    /// theo cỡ cửa thay vì giãn nét. Tham số rộng / cao do tool ĐO lúc chọn mẫu (thử tăng từng tham số khoảng cách, xem khung bao đổi chiều nào) — <see cref="WidthRate"/> = khung bao
    /// rộng thêm bao nhiêu khi tham số tăng 1. Tư thế trong hệ mẫu: xoay <see cref="Rotation"/> + tỷ lệ <see cref="ScaleX"/> / <see cref="ScaleY"/> (âm = lật); chỗ đặt = khung bao về gốc mẫu.
    /// Bản vẽ không có block đó (thư viện sang bản vẽ khác, đối tác purge) → vẽ nét đã giãn như mẫu thường.
    /// </summary>
    [DataContract]
    public sealed class DoorSampleDynamic
    {
        public DoorSampleDynamic()
        {
            SetDefaults();
        }

        /// <summary>Tên block động (tên định nghĩa gốc, không phải *U).</summary>
        [DataMember(Name = "block", Order = 1)]
        public string Block { get; set; } = null!;

        [DataMember(Name = "rotation", Order = 2, EmitDefaultValue = false)]
        public double Rotation { get; set; }

        [DataMember(Name = "sx", Order = 3)]
        public double ScaleX { get; set; }

        [DataMember(Name = "sy", Order = 4)]
        public double ScaleY { get; set; }

        /// <summary>Mọi tham số lúc chọn (giữ trạng thái hiện, lật… như mẫu).</summary>
        [DataMember(Name = "values", Order = 5)]
        public List<DoorDynamicValue> Values { get; set; } = null!;

        [DataMember(Name = "widthParam", Order = 6, EmitDefaultValue = false)]
        public string WidthParam { get; set; } = null!;

        [DataMember(Name = "widthRate", Order = 7, EmitDefaultValue = false)]
        public double WidthRate { get; set; }

        [DataMember(Name = "heightParam", Order = 8, EmitDefaultValue = false)]
        public string HeightParam { get; set; } = null!;

        [DataMember(Name = "heightRate", Order = 9, EmitDefaultValue = false)]
        public double HeightRate { get; set; }

        public DoorSampleDynamic Clone()
        {
            var copy = (DoorSampleDynamic)MemberwiseClone();
            copy.Values = Values.Select(v => new DoorDynamicValue(v.Name, v.Value, v.Number)).ToList();
            return copy;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Block ??= string.Empty;
            Values ??= new List<DoorDynamicValue>();
            WidthParam ??= string.Empty;
            HeightParam ??= string.Empty;
        }

        private void SetDefaults()
        {
            Block = string.Empty;
            ScaleX = 1;
            ScaleY = 1;
            Values = new List<DoorDynamicValue>();
            WidthParam = string.Empty;
            HeightParam = string.Empty;
        }
    }

    /// <summary>
    /// Thông tin tool ghi vào định nghĩa block cửa theo mẫu <c>…_CUA_&lt;mã&gt;_MB/MD/MC</c> (DV4 — đọc ngược sửa BEDIT): mặt, cửa nguồn (mã ô cửa / mã cửa tool vẽ), cỡ nội dung,
    /// độ dời phần trong tường (mặt bằng) và vân tay nội dung LÚC TOOL VẼ — vân tay hiện tại khác = có người sửa block.
    /// </summary>
    [DataContract]
    public sealed class DoorBlockInfo
    {
        public const string Type = "DoorBlock";

        public DoorBlockInfo()
        {
            View = DoorViewKind.Elevation;
            OpeningId = string.Empty;
            Print = string.Empty;
        }

        [DataMember(Name = "view", Order = 1)]
        public string View { get; set; }

        [DataMember(Name = "opening", Order = 2)]
        public string OpeningId { get; set; }

        [DataMember(Name = "width", Order = 3)]
        public double Width { get; set; }

        [DataMember(Name = "height", Order = 4, EmitDefaultValue = false)]
        public double Height { get; set; }

        [DataMember(Name = "shift", Order = 5, EmitDefaultValue = false)]
        public double Shift { get; set; }

        [DataMember(Name = "print", Order = 6)]
        public string Print { get; set; }

        /// <summary>Nội dung block đã lật sẵn (x → −x — mẫu có chữ nhìn từ phía kia, 10/12): đọc ngược BEDIT lật trả trước khi thành mẫu.</summary>
        [DataMember(Name = "mirror", Order = 7, EmitDefaultValue = false)]
        public bool Mirror { get; set; }

        /// <summary>
        /// Block KÝ HIỆU cửa mặt bằng <c>…_CUA_&lt;mã&gt;_&lt;băm&gt;</c> (cửa trên tường / cửa tự do — 14/12): khung mẫu trong toạ độ block [gốc X, gốc Y, X.x, X.y, Y.x, Y.y, dày] —
        /// nét trong block đưa về hệ mẫu qua khung này (<see cref="DoorSamples.FromBlockInfo"/>). Null = block mẫu <c>_MB/_MD/_MC</c> (toạ độ block = hệ mẫu).
        /// </summary>
        [DataMember(Name = "frame", Order = 8, EmitDefaultValue = false)]
        public double[]? Frame { get; set; }

        /// <summary>Khung mẫu mặt bằng đã ghi (<see cref="Frame"/>); không có → null.</summary>
        public DoorPlanFrame? PlanFrame() =>
            Frame is double[] f && f.Length >= 7
                ? new DoorPlanFrame(new Vector2(f[0], f[1]), new Vector2(f[2], f[3]), new Vector2(f[4], f[5]), Width, f[6])
                : null;

        /// <summary>Thông tin block ký hiệu cửa mặt bằng theo khung mẫu cục bộ <paramref name="frame"/> (14/12).</summary>
        public static DoorBlockInfo ForSymbol(string openingId, DoorPlanFrame frame, double shift) => new DoorBlockInfo
        {
            View = DoorViewKind.Plan,
            OpeningId = openingId ?? string.Empty,
            Width = (frame ?? throw new ArgumentNullException(nameof(frame))).Width,
            Shift = shift,
            Frame = new[] { frame.Origin.X, frame.Origin.Y, frame.X.X, frame.X.Y, frame.Y.X, frame.Y.Y, frame.Thickness },
        };

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            View ??= DoorViewKind.Elevation;
            OpeningId ??= string.Empty;
            Print ??= string.Empty;
        }
    }

    /// <summary>
    /// Khung đặt mẫu mặt bằng vào một ô cửa trên bản vẽ (toạ độ bản vẽ): <see cref="Origin"/> = góc bản lề trên mặt tường phía cửa mở, <see cref="X"/> dọc ô cửa về má kia,
    /// <see cref="Y"/> ra phía cửa mở; <see cref="Width"/> = rộng ô cửa, <see cref="Thickness"/> = bề dày tường (0 = không rõ).
    /// </summary>
    public sealed class DoorPlanFrame
    {
        public DoorPlanFrame(Vector2 origin, Vector2 x, Vector2 y, double width, double thickness)
        {
            Origin = origin;
            X = x;
            Y = y;
            Width = width;
            Thickness = thickness;
        }

        public Vector2 Origin { get; }

        public Vector2 X { get; }

        public Vector2 Y { get; }

        public double Width { get; }

        public double Thickness { get; }

        /// <summary>Hệ X / Y ngược chiều (cửa lật) — cung đổi chiều khi đưa hình vào.</summary>
        public bool Mirrored => X.Cross(Y) < 0;

        public Vector2 Map(Vector2 local) => Origin + (X * local.X) + (Y * local.Y);
    }

    /// <summary>
    /// Mẫu một mặt của cửa, đã chuẩn hóa (spec door-views.md câu 2–6). Hệ toạ độ:
    /// mặt đứng / mặt cắt — gốc = góc dưới trái khung bao, X ngang, Y lên; mặt cắt: X = chiều sâu qua bề dày tường (KHÔNG giãn).
    /// Mặt bằng — gốc = góc bản lề trên mặt tường phía cửa mở, X dọc ô cửa về má kia, Y ra phía cửa mở (Y &lt; 0 = trong bề dày tường).
    /// </summary>
    [DataContract]
    public sealed class DoorSample
    {
        public DoorSample()
        {
            SetDefaults();
        }

        [DataMember(Name = "view", Order = 1)]
        public string View { get; set; } = null!;

        /// <summary>Bề rộng mẫu (mm): ô cửa (mặt bằng / mặt đứng); chiều sâu qua tường (mặt cắt).</summary>
        [DataMember(Name = "width", Order = 2)]
        public double Width { get; set; }

        /// <summary>Cao mẫu (mặt đứng / mặt cắt); mặt bằng: phần ra phía cửa mở.</summary>
        [DataMember(Name = "height", Order = 3)]
        public double Height { get; set; }

        /// <summary>Mặt bằng: chiều sâu phần nằm trong tường (từ mặt tường phía mở vào).</summary>
        [DataMember(Name = "depth", Order = 4, EmitDefaultValue = false)]
        public double Depth { get; set; }

        /// <summary>Dải mép giữ nguyên khi giãn (câu 2), đo từ mép tương ứng.</summary>
        [DataMember(Name = "left", Order = 5, EmitDefaultValue = false)]
        public double Left { get; set; }

        [DataMember(Name = "right", Order = 6, EmitDefaultValue = false)]
        public double Right { get; set; }

        [DataMember(Name = "bottom", Order = 7, EmitDefaultValue = false)]
        public double Bottom { get; set; }

        [DataMember(Name = "top", Order = 8, EmitDefaultValue = false)]
        public double Top { get; set; }

        /// <summary>Cỡ cửa (rộng × cao) lúc gán mẫu — cửa cùng cỡ dùng block gốc `…_CUA_<mã>_<mặt>`, cỡ khác thêm hậu tố cỡ. 0 = không rõ.</summary>
        [DataMember(Name = "forWidth", Order = 10, EmitDefaultValue = false)]
        public double ForWidth { get; set; }

        [DataMember(Name = "forHeight", Order = 11, EmitDefaultValue = false)]
        public double ForHeight { get; set; }

        [DataMember(Name = "shapes", Order = 9)]
        public List<DoorSampleShape> Shapes { get; set; } = null!;

        /// <summary>
        /// Vị trí các nét đứng (X) / nét ngang (Y) của mẫu, gồm 0 và cạnh mẫu — chia mẫu thành lát: lát hẹp (khuôn, khung giữa, đố ≤ <see cref="DoorSamples.MaxBand"/>) giữ bề dày,
        /// lát rộng (kính, pano) chia nhau phần giãn (ảnh 30/11: khung giữa 80 thành 100). Rỗng = mẫu cũ, dùng 4 dải mép.
        /// </summary>
        [DataMember(Name = "xs", Order = 12, EmitDefaultValue = false)]
        public List<double>? XCuts { get; set; }

        [DataMember(Name = "ys", Order = 13, EmitDefaultValue = false)]
        public List<double>? YCuts { get; set; }

        /// <summary>Mẫu là block động (DV4) — chỉ mặt đứng / mặt cắt; null = mẫu nét thường. <see cref="Shapes"/> vẫn giữ nét đã bung (ảnh xem trước, bản vẽ không có block).</summary>
        [DataMember(Name = "dynamic", Order = 14, EmitDefaultValue = false)]
        public DoorSampleDynamic? Dynamic { get; set; }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            View ??= DoorViewKind.Elevation;
            Shapes ??= new List<DoorSampleShape>();
        }

        private void SetDefaults()
        {
            View = DoorViewKind.Elevation;
            Shapes = new List<DoorSampleShape>();
        }
    }

    /// <summary>
    /// Luật mẫu cửa 3 mặt (spec walls/door-views.md): chuẩn hóa nét người dùng quét (khung bao, mặt bằng thêm điểm bản lề), đo dải mép, giãn kiểu STRETCH, lật gương,
    /// đặt trong bề dày tường, nhận vật liệu cho hatch.
    /// </summary>
    public static class DoorSamples
    {
        /// <summary>Dải mép tự đo tối đa (mm) — khuôn + nẹp; không quá ¼ cạnh.</summary>
        public const double MaxBand = 150;

        /// <summary>
        /// Tỷ lệ nét đứt (nét hướng mở, nét khuất) trong block mẫu cửa = mẫu số tỷ lệ × hệ số này (người dùng 10/12: "nét kí hiệu hướng mở cửa đang bị thưa"). Nét khuất chung của
        /// hình triển khai dùng × 0,5 → kiểu ACAD_ISO02W100 (gạch 12) ở 1/100 ra gạch 600 mm: cửa cao 2400 chỉ 2 gạch mỗi nửa. × 0,125 → gạch 150 (1,5 mm giấy), ~8 gạch.
        /// </summary>
        public const double SwingLinetypeFactor = 0.125;

        /// <summary>Đổi khi đổi cách vẽ nét trong block mẫu → block cũ (cùng nội dung) được tạo lại.</summary>
        public const string BlockStyleVersion = "l2";

        /// <summary>Tỷ lệ nét đứt trong block mẫu cửa ở tỷ lệ <paramref name="scale"/> (không dưới 1).</summary>
        public static double SwingLinetypeScale(double scale) => Math.Max(1, (scale > 0 ? scale : 100) * SwingLinetypeFactor);

        private const double Tol = 0.5;

        /// <summary>
        /// Nét người dùng quét (toạ độ bản vẽ; Cad đã bỏ chữ / dim) → mẫu chuẩn hóa. Mặt đứng / mặt cắt: khung bao = ô cửa (câu 3). Mặt bằng: <paramref name="hinge"/> = điểm
        /// bấm gần góc bản lề phía cửa mở → bám đỉnh gần nhất; má bản lề = cạnh khung bao chứa điểm, mặt tường = đường qua điểm dọc ô cửa, phía mở = phía rộng hơn của khung.
        /// Không có nét / thiếu điểm bản lề cho mặt bằng → null.
        /// </summary>
        public static DoorSample? Normalize(string view, IEnumerable<DoorSampleShape> shapes, Vector2? hinge = null)
        {
            List<DoorSampleShape> items = Drawable(view, shapes);
            if (!items.Any(s => !s.IsText))
            {
                return null;
            }

            (Vector2 min, Vector2 max) = Bounds(items);
            Vector2 origin = min, ex = Vector2.UnitX, ey = Vector2.UnitY;
            if (view == DoorViewKind.Plan)
            {
                if (!(hinge is Vector2 pick))
                {
                    return null;
                }

                Vector2 at = items.Where(s => !s.IsHatch && !s.IsText).SelectMany(s => s.Points().SelectMany(l => l)).Select(p => p.Point)
                    .DefaultIfEmpty(pick).OrderBy(p => p.DistanceTo(pick)).First();
                double onX = Math.Min(Math.Abs(at.X - min.X), Math.Abs(at.X - max.X));
                double onY = Math.Min(Math.Abs(at.Y - min.Y), Math.Abs(at.Y - max.Y));
                if (onX <= onY)
                {
                    bool left = Math.Abs(at.X - min.X) <= Math.Abs(at.X - max.X);
                    origin = new Vector2(left ? min.X : max.X, at.Y);
                    ex = left ? Vector2.UnitX : -Vector2.UnitX;
                    ey = SwingSide(items, at, Vector2.UnitY, max.Y - at.Y, at.Y - min.Y);
                }
                else
                {
                    bool bottom = Math.Abs(at.Y - min.Y) <= Math.Abs(at.Y - max.Y);
                    origin = new Vector2(at.X, bottom ? min.Y : max.Y);
                    ex = bottom ? Vector2.UnitY : -Vector2.UnitY;
                    ey = SwingSide(items, at, Vector2.UnitX, max.X - at.X, at.X - min.X);
                }
            }

            bool flip = ex.Cross(ey) < 0;
            List<DoorSampleShape> local = items.Select(s =>
            {
                DoorSampleShape moved = s.With(s.Points().Select(l => l.Select(p =>
                    new BulgePoint(new Vector2((p.Point - origin).Dot(ex), (p.Point - origin).Dot(ey)), flip ? -p.Bulge : p.Bulge))));
                var dir = new Vector2(Math.Cos(s.Angle), Math.Sin(s.Angle));
                moved.Angle = s.IsHatch || s.IsText ? Math.Atan2(dir.Dot(ey), dir.Dot(ex)) : 0; // góc hatch / chữ theo hệ mẫu (mặt bằng xoay / lật)
                return moved;
            }).ToList();
            if (view != DoorViewKind.Plan)
            {
                local = ClipHatches(local); // hatch kính không đè lên đố / khung (10/12)
            }

            (Vector2 lmin, Vector2 lmax) = Bounds(local);
            var sample = new DoorSample { View = view, Shapes = local };
            if (view == DoorViewKind.Plan)
            {
                sample.Width = lmax.X - lmin.X;
                sample.Height = Math.Max(0, lmax.Y);
                sample.Depth = Math.Max(0, -lmin.Y);
            }
            else
            {
                sample.Width = lmax.X - lmin.X;
                sample.Height = lmax.Y - lmin.Y;
            }

            MeasureBands(sample);
            return sample;
        }

        /// <summary>
        /// Mẫu mặt bằng từ nét block cửa đã nằm đúng trên tường (chuẩn hóa xref X3 — spec project/xref-normalize.md câu 6: "hình mặt bằng = chính hình block đối tác"): khung đặt
        /// <paramref name="frame"/> = ô cửa đã dò (gốc = góc bản lề trên mặt tường phía mở, X dọc ô cửa, Y ra phía mở) nên không cần bấm điểm bản lề; bề rộng mẫu = bề rộng ô cửa.
        /// Không có nét → null.
        /// </summary>
        public static DoorSample? FromPlanFrame(IEnumerable<DoorSampleShape> shapes, DoorPlanFrame frame) => FromPlanFrame(shapes, frame, out _);

        /// <summary>
        /// Như trên, thêm: mẫu nằm trọn TRONG tường mà cách mặt tường phía mở (cửa sổ đặt giữa / sát mặt kia — ảnh người dùng 02/12: bấm Phía mở / Giữa / Phía kia không đổi vì
        /// khoảng trống đó bị tính vào bề sâu mẫu) → dời mẫu sát mặt tường, bề sâu = đúng thân mẫu, <paramref name="placement"/> = vị trí gần nhất (sát phía mở / giữa / phía kia)
        /// để hình vẫn như block gốc mà nút vị trí trong tường dời được.
        /// </summary>
        public static DoorSample? FromPlanFrame(IEnumerable<DoorSampleShape> shapes, DoorPlanFrame frame, out string placement)
        {
            placement = DoorDepthPlacement.Open;
            List<DoorSampleShape> items = (shapes ?? Enumerable.Empty<DoorSampleShape>()).Where(s => s.Points().Any(l => l.Count >= 2)).ToList();
            if (items.Count == 0 || frame is null || frame.Width < 1)
            {
                return null;
            }

            bool flip = frame.Mirrored;
            // Block đối tác lệch hướng tường đã chuẩn hóa vài phần độ (tường xiên vẽ côn → tường tool theo phân giác — thử AutoCAD 02/12, lượt 5: khung cửa sổ nhô 8 mm khỏi mặt
            // tường) → xoay hình về đúng hướng tường quanh góc bản lề.
            double skew = Skew(items, frame.X);
            double cos = Math.Cos(-skew), sin = Math.Sin(-skew);
            Vector2 Turn(Vector2 p)
            {
                Vector2 d = p - frame.Origin;
                return frame.Origin + new Vector2((d.X * cos) - (d.Y * sin), (d.X * sin) + (d.Y * cos));
            }

            List<DoorSampleShape> local = items.Select(s =>
            {
                DoorSampleShape moved = s.With(s.Points().Select(l => l.Select(p =>
                    new BulgePoint(new Vector2((Turn(p.Point) - frame.Origin).Dot(frame.X), (Turn(p.Point) - frame.Origin).Dot(frame.Y)), flip ? -p.Bulge : p.Bulge))));
                var dir = new Vector2(Math.Cos(s.Angle - skew), Math.Sin(s.Angle - skew));
                moved.Angle = s.IsHatch ? Math.Atan2(dir.Dot(frame.Y), dir.Dot(frame.X)) : 0;
                return moved;
            }).ToList();
            (Vector2 min, Vector2 max) = Bounds(local);
            if (max.Y > Tol && max.Y <= 3)
            {
                // Cửa sổ (không cánh) nhô 1–3 mm khỏi mặt tường đã chuẩn hóa (tường xiên vẽ côn → mặt tường tool là trung bình) → đặt sát mặt tường.
                double lift = max.Y;
                local = local.Select(s => s.With(s.Points().Select(l => l.Select(p => new BulgePoint(new Vector2(p.Point.X, p.Point.Y - lift), p.Bulge))))).ToList();
                (min, max) = Bounds(local);
            }

            if (max.Y < -1 && frame.Thickness > 0)
            {
                double gap = -max.Y, spare = Math.Max(0, frame.Thickness - (max.Y - min.Y));
                local = local.Select(s => s.With(s.Points().Select(l => l.Select(p => new BulgePoint(new Vector2(p.Point.X, p.Point.Y + gap), p.Bulge))))).ToList();
                placement = new[] { (DoorDepthPlacement.Open, 0.0), (DoorDepthPlacement.Center, spare / 2), (DoorDepthPlacement.Other, spare) }
                    .OrderBy(c => Math.Abs(c.Item2 - gap)).First().Item1;
                (min, max) = Bounds(local);
            }

            var sample = new DoorSample
            {
                View = DoorViewKind.Plan,
                Shapes = local,
                Width = frame.Width,
                Height = Math.Max(0, max.Y),
                Depth = Math.Max(0, -min.Y),
            };
            MeasureBands(sample);
            return sample;
        }

        /// <summary>
        /// Góc lệch (radian, ≤ 2°) giữa nét thẳng DÀI NHẤT của hình cửa (kính, khung, cánh — luôn song song / vuông góc ô cửa) và hướng ô cửa <paramref name="x"/>, quy về ±45°;
        /// lệch quá 2° (cửa đặt chéo cố ý) hoặc gần như 0 → 0.
        /// </summary>
        private static double Skew(List<DoorSampleShape> items, Vector2 x)
        {
            Vector2 best = Vector2.Zero;
            foreach (DoorSampleShape shape in items.Where(s => !s.IsHatch))
            {
                foreach (List<BulgePoint> loop in shape.Points())
                {
                    int n = loop.Count, count = shape.Closed ? n : n - 1;
                    for (int i = 0; i < count; i++)
                    {
                        Vector2 d = loop[(i + 1) % n].Point - loop[i].Point;
                        if (Math.Abs(loop[i].Bulge) <= 1e-9 && d.Length > best.Length)
                        {
                            best = d;
                        }
                    }
                }
            }

            if (best.Length < 100)
            {
                return 0;
            }

            double angle = Math.Atan2(x.Cross(best), x.Dot(best));
            angle -= Math.Round(angle / (Math.PI / 2)) * (Math.PI / 2);
            return Math.Abs(angle) > 1e-4 && Math.Abs(angle) <= 2 * Math.PI / 180 ? angle : 0;
        }

        /// <summary>
        /// Phía cửa mở của mẫu mặt bằng: có cung cánh mở → phía chứa giữa cung lớn nhất; không cung (cửa sổ, cửa trượt — ảnh 30/11: mẫu cửa sổ bị phóng to, lệch ra ngoài tường)
        /// → phía ÍT nét hơn, để thân mẫu nằm trong bề dày tường.
        /// </summary>
        private static Vector2 SwingSide(List<DoorSampleShape> items, Vector2 at, Vector2 normal, double extentPlus, double extentMinus)
        {
            Curve2? swing = null;
            foreach (DoorSampleShape shape in items.Where(s => !s.IsHatch))
            {
                foreach (List<BulgePoint> loop in shape.Points())
                {
                    int n = loop.Count;
                    for (int i = 0; i < n; i++)
                    {
                        if ((i + 1 < n || shape.Closed) && ArcOf(loop[i].Point, loop[(i + 1) % n].Point, loop[i].Bulge) is Curve2 arc
                            && arc.Sweep < Math.PI * 1.01 && (swing is null || arc.Radius > swing.Radius))
                        {
                            swing = arc;
                        }
                    }
                }
            }

            if (swing != null)
            {
                return (swing.PointAt(0.5) - at).Dot(normal) >= 0 ? normal : normal * -1;
            }

            return extentPlus <= extentMinus ? normal : normal * -1;
        }

        /// <summary>
        /// Dải mép (câu 2 — "bề rộng dải mép tool tự đo từ mẫu"): nét đứng / ngang thẳng xa mép nhất mà vẫn trong <see cref="MaxBand"/> và ¼ cạnh. Mặt bằng chỉ đo trái / phải
        /// trong phần nằm trong tường; mặt cắt chỉ đo dưới / trên (chiều sâu không giãn).
        /// </summary>
        public static void MeasureBands(DoorSample sample)
        {
            bool plan = sample.View == DoorViewKind.Plan;
            var vertical = new List<double>();
            var horizontal = new List<double>();
            foreach (DoorSampleShape shape in sample.Shapes.Where(s => !s.IsHatch))
            {
                foreach (List<BulgePoint> loop in shape.Points())
                {
                    int n = loop.Count;
                    int count = shape.Closed ? n : n - 1;
                    for (int i = 0; i < count; i++)
                    {
                        BulgePoint a = loop[i];
                        Vector2 b = loop[(i + 1) % n].Point;
                        if (Math.Abs(a.Bulge) > 1e-9 || a.Point.DistanceTo(b) < 1)
                        {
                            continue;
                        }

                        if (plan && Math.Max(a.Point.Y, b.Y) > Tol)
                        {
                            continue;
                        }

                        if (Math.Abs(a.Point.X - b.X) < Tol)
                        {
                            vertical.Add(a.Point.X);
                        }
                        else if (Math.Abs(a.Point.Y - b.Y) < Tol)
                        {
                            horizontal.Add(a.Point.Y);
                        }
                    }
                }
            }

            double w = sample.Width;
            double h = sample.Height;
            double limitX = Math.Min(MaxBand, w / 4);
            double limitY = Math.Min(MaxBand, h / 4);
            bool section = sample.View == DoorViewKind.Section;
            sample.Left = section ? 0 : Band(vertical.Select(x => x), limitX);
            sample.Right = section ? 0 : Band(vertical.Select(x => w - x), limitX);
            sample.Bottom = plan ? 0 : Band(horizontal.Select(y => y), limitY);
            sample.Top = plan ? 0 : Band(horizontal.Select(y => h - y), limitY);
            sample.XCuts = section ? null : Cuts(vertical, w);
            sample.YCuts = plan ? null : Cuts(horizontal, h);
        }

        /// <summary>Các vị trí nét (làm tròn 0,1 mm) trong [0, <paramref name="size"/>], thêm hai mép, tăng dần, bỏ trùng.</summary>
        private static List<double> Cuts(IEnumerable<double> positions, double size) =>
            positions.Select(v => Math.Round(v, 1)).Where(v => v > Tol && v < size - Tol).Concat(new[] { 0.0, size }).Distinct().OrderBy(v => v).ToList();

        /// <summary>
        /// Giãn nhiều lát (ảnh 30/11): lát giữa hai nét liền nhau hẹp ≤ <see cref="MaxBand"/> (khuôn, khung giữa, đố) giữ bề dày; lát rộng chia phần giãn theo tỉ lệ bề rộng. Không có
        /// lát rộng / co quá mức → phóng đều.
        /// </summary>
        public static double SliceStretch(double value, IReadOnlyList<double> cuts, double size, double target)
        {
            if (size <= Tol || Math.Abs(target - size) < 1e-9)
            {
                return value;
            }

            List<double> list = (cuts ?? Array.Empty<double>()).Where(c => c >= -Tol && c <= size + Tol).Concat(new[] { 0.0, size }).Distinct().OrderBy(c => c).ToList();
            double wide = 0;
            for (int i = 0; i + 1 < list.Count; i++)
            {
                double span = list[i + 1] - list[i];
                wide += span > MaxBand ? span : 0;
            }

            double extra = target - size;
            if (wide < 1 || wide + extra < 1)
            {
                return value * target / size;
            }

            double k = (wide + extra) / wide;
            double mapped = 0;
            for (int i = 0; i + 1 < list.Count; i++)
            {
                double a = list[i];
                double span = list[i + 1] - a;
                double scale = span > MaxBand ? k : 1;
                if (value <= list[i + 1] || i + 2 == list.Count)
                {
                    return mapped + ((value - a) * scale);
                }

                mapped += span * scale;
            }

            return mapped;
        }

        /// <summary>
        /// Hình mẫu ở kích thước cửa (câu 2): mặt đứng giãn cả hai chiều; mặt cắt chỉ giãn cao; mặt bằng giãn ngang phần trong tường, phần ra phía cửa mở (cánh, cung) phóng
        /// đều quanh bản lề gần nó để cung vẫn tròn. Trong dải mép → giữ khoảng tới mép đó; giữa → giãn tuyến tính.
        /// </summary>
        /// <param name="sectionDepth">Mặt cắt: bề sâu đích (mẫu lệch bề dày tường ≤ 4 mm → giãn đúng bề dày — 16/12); null = giữ bề sâu mẫu.</param>
        public static List<DoorSampleShape> Fit(DoorSample sample, double width, double height, double? sectionDepth = null)
        {
            double w = sample.Width;
            double h = sample.Height;
            bool plan = sample.View == DoorViewKind.Plan;
            bool section = sample.View == DoorViewKind.Section;
            double targetW = section ? sectionDepth ?? w : width;
            double targetH = plan ? h : height;
            List<double> xs = sample.XCuts is List<double> cx && cx.Count > 0 ? cx : new List<double> { 0, sample.Left, w - sample.Right, w };
            List<double> ys = sample.YCuts is List<double> cy && cy.Count > 0 ? cy : new List<double> { 0, sample.Bottom, h - sample.Top, h };
            Func<double, double> mapX = x => SliceStretch(x, xs, w, targetW);
            Func<double, double> mapY = y => SliceStretch(y, ys, h, targetH);
            var result = new List<DoorSampleShape>();
            foreach (DoorSampleShape shape in sample.Shapes)
            {
                List<List<BulgePoint>> loops = shape.Points();
                if (plan && loops.Any(l => l.Any(p => p.Point.Y > Tol)))
                {
                    // Phần ra phía cửa mở: phóng đều quanh bản lề (trái hoặc phải) — cung cánh mở vẫn là cung tròn đúng bán kính cánh mới.
                    double inner = w - sample.Left - sample.Right;
                    double newInner = mapX(w - sample.Right) - mapX(sample.Left);
                    double k = inner > 1 && newInner > 1 ? newInner / inner : targetW / Math.Max(1, w);
                    var leftHinge = new Vector2(sample.Left, 0);
                    var rightHinge = new Vector2(w - sample.Right, 0);
                    bool useLeft = PivotIsLeft(loops, leftHinge, rightHinge);
                    Vector2 from = useLeft ? leftHinge : rightHinge;
                    Vector2 to = new Vector2(mapX(from.X), 0);
                    result.Add(shape.With(loops.Select(l => l.Select(p => new BulgePoint(to + ((p.Point - from) * k), p.Bulge)))));
                    continue;
                }

                result.Add(shape.With(loops.Select(l => l.Select(p => new BulgePoint(new Vector2(mapX(p.Point.X), plan ? p.Point.Y : mapY(p.Point.Y)), p.Bulge)))));
            }

            return result;
        }

        /// <summary>
        /// Tên gốc block một mặt của cửa (câu 9): <c>TPA_CUA_<mã>_<MB|MD|MC></c> (mã dự án thay TPA khi tạo — <c>ToolBlocks</c>); cửa khác cỡ lúc gán mẫu (<see cref="DoorSample.ForWidth"/>)
        /// → thêm <c>_<rộng>x<cao></c> (block riêng, không phóng block chung). Mã chỉ giữ chữ không dấu / số / gạch.
        /// </summary>
        /// <param name="sectionDepth">Mặt cắt: bề sâu đã khớp bề dày tường (≤ 4 mm — 16/12); khác bề sâu mẫu → block riêng hậu tố <c>_D&lt;sâu&gt;</c>.</param>
        public static string BlockName(string? code, string view, DoorSample sample, double width, double height, double? sectionDepth = null)
        {
            string clean = new string((code ?? string.Empty).ToUpperInvariant().Where(c => (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-').ToArray());
            string name = OpeningObjects.BlockPrefix + (clean.Length > 0 ? clean : "CUA") + "_" + DoorViewKind.Suffix(view);
            bool wide = view != DoorViewKind.Section && sample.ForWidth > 0 && Math.Abs(width - sample.ForWidth) > Tol;
            bool tall = view != DoorViewKind.Plan && sample.ForHeight > 0 && Math.Abs(height - sample.ForHeight) > Tol;
            string depth = view == DoorViewKind.Section && sectionDepth is double d && Math.Abs(d - sample.Width) > Tol
                ? "_D" + Math.Round(d, 1).ToString(System.Globalization.CultureInfo.InvariantCulture).Replace(".", "-")
                : string.Empty;
            return (wide || tall
                ? name + "_" + Math.Round(width).ToString(System.Globalization.CultureInfo.InvariantCulture) + "x" + Math.Round(height).ToString(System.Globalization.CultureInfo.InvariantCulture)
                : name) + depth;
        }

        /// <summary>Vòng có cung → điểm (cung chia dây, võng ≤ <paramref name="maxSagitta"/>) — biên hatch.</summary>
        public static List<Vector2> Flatten(IReadOnlyList<BulgePoint> loop, bool closed, double maxSagitta = 1)
        {
            var result = new List<Vector2>();
            int n = loop?.Count ?? 0;
            for (int i = 0; i < n; i++)
            {
                result.Add(loop![i].Point);
                bool hasNext = i + 1 < n || closed;
                if (hasNext && ArcOf(loop[i].Point, loop[(i + 1) % n].Point, loop[i].Bulge) is Curve2 arc)
                {
                    IReadOnlyList<Vector2> points = arc.Tessellate(maxSagitta);
                    IEnumerable<Vector2> inner = points.Skip(1).Take(Math.Max(0, points.Count - 2));
                    result.AddRange(loop[i].Bulge > 0 ? inner : inner.Reverse());
                }
            }

            return result;
        }

        /// <summary>
        /// Khung đặt mẫu mặt bằng vào một ô cửa của nền đối tác: <paramref name="gaps"/> = khe ô cửa trên MỘT hoặc HAI mặt tường (đoạn nối hai đầu nét tường), <paramref name="symbol"/> =
        /// nét ký hiệu cửa của đối tác (toạ độ bản vẽ). Cung cánh mở lớn nhất → tâm = bản lề: mặt tường phía mở = khe gần bản lề, đầu khe gần bản lề = gốc, phía mở = phía có cung.
        /// Không có cung → khe đầu tiên, gốc = đầu khe, phía mở = phía xa khe kia. Không có khe → null.
        /// </summary>
        public static DoorPlanFrame? PlanFrame(IReadOnlyList<Segment2> gaps, IEnumerable<DoorSampleShape>? symbol)
        {
            List<Segment2> faces = (gaps ?? Array.Empty<Segment2>()).Where(g => g.Length > 1).ToList();
            if (faces.Count == 0)
            {
                return null;
            }

            Curve2? swing = null;
            foreach (DoorSampleShape shape in (symbol ?? Enumerable.Empty<DoorSampleShape>()).Where(s => !s.IsHatch))
            {
                foreach (List<BulgePoint> loop in shape.Points())
                {
                    int n = loop.Count;
                    for (int i = 0; i < n; i++)
                    {
                        if ((i + 1 < n || shape.Closed) && ArcOf(loop[i].Point, loop[(i + 1) % n].Point, loop[i].Bulge) is Curve2 arc
                            && arc.Sweep < Math.PI * 1.01 && (swing is null || arc.Radius > swing.Radius))
                        {
                            swing = arc;
                        }
                    }
                }
            }

            Segment2 face = swing is null ? faces[0] : OpenFace(faces, swing);
            Vector2 hinge = swing is null || face.Start.DistanceTo(swing.Center) <= face.End.DistanceTo(swing.Center) ? face.Start : face.End;
            Vector2 other = hinge == face.Start ? face.End : face.Start;
            Vector2 x = (other - hinge).Normalized();
            Vector2 y = x.PerpendicularLeft();
            Segment2? back = faces.Where(g => !ReferenceEquals(g, face) && !(g.Start == face.Start && g.End == face.End)).Select(g => (Segment2?)g).FirstOrDefault();
            if (swing != null)
            {
                Vector2 mid = swing.PointAt(0.5);
                if ((mid - hinge).Dot(y) < 0)
                {
                    y = y * -1;
                }
            }
            else if (back is Segment2 behind && (((behind.Start + behind.End) / 2) - hinge).Dot(y) > 0)
            {
                y = y * -1; // phía mở = phía xa mặt tường kia
            }

            double thickness = back is Segment2 b2 ? Math.Abs((((b2.Start + b2.End) / 2) - hinge).Dot(y)) : 0;
            return new DoorPlanFrame(hinge, x, y, RoundWidth(face.Length), thickness);
        }

        /// <summary>
        /// Mặt tường phía cửa mở = khe nằm XA NHẤT về phía cung so với bản lề (tâm cung). Trước lấy khe gần tâm cung nhất — khuôn cửa đối tác đặt sát mặt KIA (bản lề giữa bề dày
        /// tường 200, cách đều hai mặt — ảnh 02/12, lượt 5) → chọn nhầm mặt kia, cả cửa lệch ra ngoài tường một bề dày.
        /// </summary>
        private static Segment2 OpenFace(List<Segment2> faces, Curve2 swing)
        {
            Vector2 toward = swing.PointAt(0.5) - swing.Center;
            double Side(Segment2 g)
            {
                Vector2 n = g.Direction.PerpendicularLeft();
                return Math.Abs((((g.Start + g.End) / 2) - swing.Center).Dot(n)) * Math.Sign((((g.Start + g.End) / 2) - swing.Center).Dot(n) * toward.Dot(n));
            }

            return faces.OrderByDescending(g => Math.Round(Side(g), 1)).ThenBy(g => g.DistanceTo(swing.Center)).First();
        }

        /// <summary>Bề rộng ô cửa đo từ nét đối tác: lệch ≤ 4 mm so với bội 10 → làm tròn 10 (thử 30/11: 899,63 / 799,57; 16/12 sai số bản vẽ 4 mm — "cửa lệch dưới 3-4mm
        /// thì tự cân đối lại về chẵn"), còn lại tròn 1 mm.</summary>
        public static double RoundWidth(double length)
        {
            double ten = Math.Round(length / 10) * 10;
            return Math.Abs(length - ten) <= Tolerance.Draft ? ten : Math.Round(length);
        }

        /// <summary>
        /// Hình mẫu mặt bằng đặt vào ô cửa (toạ độ mẫu, đã giãn theo <see cref="DoorPlanFrame.Width"/>), CẢ cửa (thân trong tường + cánh, cung) dời theo vị trí trong tường
        /// (câu 5 — 10/12, ảnh người dùng: mẫu quét kèm khoảng trống trong tường thì bấm Phía mở / Giữa / Phía kia không đổi gì; cánh tách khỏi khuôn): Phía mở = đúng như mẫu
        /// (mẫu chuẩn hóa từ block đối tác giữ chỗ gốc — bấm nút thì <see cref="Place"/> bỏ khoảng trống trước → sát mặt), Giữa / Phía kia theo thân trong tường
        /// (<see cref="PlanBody"/>), hoặc đúng chỗ người dùng dời tay <paramref name="depth"/> (<see cref="WallOpening.Depth"/>).
        /// </summary>
        public static List<DoorSampleShape> PlanShapes(DoorSample sample, DoorPlanFrame frame, string? placement, double? depth = null)
        {
            List<DoorSampleShape> fitted = Fit(sample, frame.Width, 0);
            double shift = PlanShift(fitted, frame.Thickness, placement, depth);
            return Math.Abs(shift) <= Tol ? fitted : MovedY(fitted, -shift);
        }

        /// <summary>
        /// Thân mẫu mặt bằng TRONG tường (hình đã giãn): các nét nằm trọn phía trong mặt tường phía mở (y ≤ 0 — khuôn, khung, kính). Đỉnh = khoảng từ mặt tường phía mở tới mép thân
        /// gần nhất (mẫu quét kèm khoảng trống → &gt; 0), Sâu = bề dày thân. Không có nét trong tường (chỉ cánh) → (0, 0).
        /// </summary>
        public static (double Top, double Depth) PlanBody(IEnumerable<DoorSampleShape> fitted)
        {
            double max = double.NegativeInfinity, min = double.PositiveInfinity;
            foreach (DoorSampleShape shape in fitted ?? Enumerable.Empty<DoorSampleShape>())
            {
                List<List<BulgePoint>> loops = shape.Points();
                if (loops.Count == 0 || !loops.All(l => l.All(p => p.Point.Y <= Tol)))
                {
                    continue;
                }

                foreach (BulgePoint p in loops.SelectMany(l => l))
                {
                    max = Math.Max(max, p.Point.Y);
                    min = Math.Min(min, p.Point.Y);
                }
            }

            return double.IsInfinity(max) ? (0, 0) : (Math.Max(0, -max), max - min);
        }

        /// <summary>
        /// Khoảng dời (mm, dương = lùi vào tường) cả hình mẫu mặt bằng đã giãn <paramref name="fitted"/> để thân trong tường nằm ở <paramref name="depth"/> (dời tay) hoặc theo
        /// <paramref name="placement"/> trong tường dày <paramref name="wallThickness"/>.
        /// </summary>
        public static double PlanShift(IReadOnlyList<DoorSampleShape> fitted, double wallThickness, string? placement, double? depth)
        {
            (double top, double body) = PlanBody(fitted);
            return PlanTop(top, body, wallThickness, placement, depth) - top;
        }

        /// <summary>Đỉnh thân trong tường khi vẽ: dời tay → <paramref name="depth"/>; Phía mở → như mẫu (<paramref name="sampledTop"/>); Giữa / Phía kia → theo thân.</summary>
        public static double PlanTop(double sampledTop, double body, double wallThickness, string? placement, double? depth) =>
            depth ?? (DoorDepthPlacement.Normalize(placement) == DoorDepthPlacement.Open ? sampledTop : DepthOffset(placement, wallThickness, body));

        /// <summary>
        /// Bấm nút vị trí trong tường (câu 5): đặt <paramref name="placement"/> + bỏ khoảng trống giữa mặt tường phía mở và thân trong tường của mẫu mặt bằng (mẫu quét / chuẩn hóa
        /// kèm khoảng trống) — Phía mở = sát mặt đúng như tên nút. Đổi tại chỗ.
        /// </summary>
        public static void Place(OpeningStyle style, string? placement)
        {
            if (style is null)
            {
                return;
            }

            style.DepthPlacement = DoorDepthPlacement.Normalize(placement);
            if (style.Sample(DoorViewKind.Plan) is DoorSample sample && sample.Shapes.Count > 0)
            {
                (double top, _) = PlanBody(sample.Shapes);
                if (top > Tol)
                {
                    style.SetSample(DoorViewKind.Plan, Rebuilt(sample, MovedY(sample.Shapes, top))); // đỉnh thân ở −top → lên top
                }
            }
        }

        /// <summary>Mẫu mặt bằng có cùng thông số, hình mới <paramref name="shapes"/>: cao / sâu đo lại, dải mép đo lại.</summary>
        private static DoorSample Rebuilt(DoorSample sample, List<DoorSampleShape> shapes)
        {
            (Vector2 min, Vector2 max) = Bounds(shapes);
            var result = new DoorSample
            {
                View = sample.View,
                Shapes = shapes,
                Width = sample.Width,
                Height = Math.Max(0, max.Y),
                Depth = Math.Max(0, -min.Y),
                ForWidth = sample.ForWidth,
                ForHeight = sample.ForHeight,
                Dynamic = sample.Dynamic,
            };
            MeasureBands(result);
            return result;
        }

        /// <summary>
        /// Lật trên dưới mẫu MẶT BẰNG (10/12 — ảnh người dùng: "nút này làm cửa văng ra khỏi tường"; trước: lật quanh mặt tường → khuôn ra ngoài, cánh chui vào tường). Nay:
        /// có thân trong tường + phần ra phía mở (cửa đi có cánh, cửa sổ có bậu) → lật THÂN quanh giữa chính nó (đổi phía gờ khuôn), cánh / cung giữ; chỉ có thân → lật quanh
        /// giữa thân; cung cánh nằm phía trong tường hoặc mẫu nằm hẳn ngoài tường (nhận nhầm phía / lần lật cũ) → lật quanh mặt tường để trả về đúng phía.
        /// </summary>
        private static DoorSample FlipPlan(DoorSample sample)
        {
            List<DoorSampleShape> shapes = sample.Shapes.ToList();
            bool Inside(DoorSampleShape s) => s.Points().All(l => l.All(p => p.Point.Y <= Tol));
            List<DoorSampleShape> arcs = shapes.Where(s => !s.IsHatch && s.Points().Any(l => l.Any(p => Math.Abs(p.Bulge) > 1e-9))).ToList();
            bool arcInWall = arcs.Count > 0 && arcs.All(Inside);
            List<DoorSampleShape> body = shapes.Where(Inside).ToList();
            DoorSampleShape Mirror(DoorSampleShape s, double axis)
            {
                DoorSampleShape moved = s.With(s.Points().Select(l => l.Select(p => new BulgePoint(new Vector2(p.Point.X, (2 * axis) - p.Point.Y), -p.Bulge))));
                moved.Angle = s.IsHatch ? -s.Angle : 0;
                return moved;
            }

            if (arcInWall || body.Count == 0)
            {
                return Rebuilt(sample, shapes.Select(s => Mirror(s, 0)).ToList());
            }

            double hi = body.SelectMany(s => s.Points()).SelectMany(l => l).Max(p => p.Point.Y);
            double lo = body.SelectMany(s => s.Points()).SelectMany(l => l).Min(p => p.Point.Y);
            double center = (hi + lo) / 2;
            return Rebuilt(sample, shapes.Select(s => Inside(s) ? Mirror(s, center) : s).ToList());
        }

        private static List<DoorSampleShape> MovedY(IEnumerable<DoorSampleShape> shapes, double dy) =>
            shapes.Select(s => s.With(s.Points().Select(l => l.Select(p => new BulgePoint(new Vector2(p.Point.X, p.Point.Y + dy), p.Bulge))))).ToList();

        /// <summary>
        /// Xoay / lật mẫu (<see cref="DoorSampleTransform"/>) rồi đặt lại về hệ của mẫu + đo lại dải mép / lát: lật ngang = quanh giữa bề rộng; lật dọc = mặt đứng / mặt cắt quanh giữa
        /// chiều cao, mặt bằng quanh mặt tường (đổi phần trong tường ↔ phần ra phía mở — mẫu cửa sổ bị nhận nhầm phía); xoay 90° chỉ mặt đứng / mặt cắt. Trả bản mới (mẫu cũ giữ).
        /// </summary>
        public static DoorSample Transformed(DoorSample sample, string op)
        {
            bool plan = sample.View == DoorViewKind.Plan;
            Func<Vector2, Vector2> map;
            bool mirror;
            Func<double, double> angle;
            switch (op)
            {
                case DoorSampleTransform.FlipX:
                    map = p => new Vector2(sample.Width - p.X, p.Y);
                    mirror = true;
                    angle = a => Math.PI - a;
                    break;
                case DoorSampleTransform.FlipY when plan:
                    return FlipPlan(sample);
                case DoorSampleTransform.FlipY:
                    map = p => new Vector2(p.X, plan ? -p.Y : sample.Height - p.Y);
                    mirror = true;
                    angle = a => -a;
                    break;
                case DoorSampleTransform.Rotate when !plan:
                    map = p => new Vector2(-p.Y, p.X);
                    mirror = false;
                    angle = a => a + (Math.PI / 2);
                    break;
                default:
                    return sample;
            }

            List<DoorSampleShape> shapes = sample.Shapes.Select(s =>
            {
                DoorSampleShape moved = s.With(s.Points().Select(l => l.Select(p => new BulgePoint(map(p.Point), mirror ? -p.Bulge : p.Bulge))));
                moved.Angle = s.IsHatch ? angle(s.Angle) : s.IsText ? (mirror ? s.Angle : angle(s.Angle)) : 0; // chữ lật vẫn đọc xuôi, chỉ dời chỗ
                return moved;
            }).ToList();
            (Vector2 min, Vector2 max) = Bounds(shapes);
            bool rotate = op == DoorSampleTransform.Rotate;
            Vector2 shift = rotate ? min : Vector2.Zero; // lật: giữ khung mẫu (nét có thể không phủ hết bề rộng); xoay: gốc về góc khung bao mới
            shapes = shapes.Select(s =>
            {
                DoorSampleShape moved = s.With(s.Points().Select(l => l.Select(p => new BulgePoint(p.Point - shift, p.Bulge))));
                moved.Angle = s.Angle;
                return moved;
            }).ToList();
            var result = new DoorSample
            {
                View = sample.View,
                Shapes = shapes,
                Width = rotate ? max.X - min.X : sample.Width,
                Height = rotate ? max.Y - min.Y : plan && op == DoorSampleTransform.FlipY ? sample.Depth : sample.Height,
                Depth = plan && op == DoorSampleTransform.FlipY ? sample.Height : sample.Depth,
                ForWidth = sample.ForWidth,
                ForHeight = sample.ForHeight,
                Dynamic = plan ? null : TransformedDynamic(sample.Dynamic, op),
            };
            MeasureBands(result);
            return result;
        }

        /// <summary>
        /// Tư thế block động sau xoay / lật trong hệ mẫu (chỗ đặt do khung bao quyết): lật ngang M_y·R(r)·S = R(−r)·S(−sx, sy); lật dọc = R(−r)·S(sx, −sy); xoay 90° = R(r + 90°) và tham số
        /// rộng ↔ cao đổi vai.
        /// </summary>
        private static DoorSampleDynamic? TransformedDynamic(DoorSampleDynamic? dynamic, string op)
        {
            if (dynamic is null)
            {
                return null;
            }

            DoorSampleDynamic copy = dynamic.Clone();
            switch (op)
            {
                case DoorSampleTransform.FlipX:
                    copy.Rotation = -dynamic.Rotation;
                    copy.ScaleX = -dynamic.ScaleX;
                    break;
                case DoorSampleTransform.FlipY:
                    copy.Rotation = -dynamic.Rotation;
                    copy.ScaleY = -dynamic.ScaleY;
                    break;
                case DoorSampleTransform.Rotate:
                    copy.Rotation = dynamic.Rotation + (Math.PI / 2);
                    copy.WidthParam = dynamic.HeightParam;
                    copy.WidthRate = dynamic.HeightRate;
                    copy.HeightParam = dynamic.WidthParam;
                    copy.HeightRate = dynamic.WidthRate;
                    break;
            }

            return copy;
        }

        /// <summary>
        /// Giá trị tham số block động để khung bao mẫu thành <paramref name="width"/> × <paramref name="height"/> (DV4): tham số rộng = giá trị lúc chọn + (rộng mới − rộng mẫu) / tỉ lệ đo được;
        /// tương tự cao. Mặt cắt không giãn chiều sâu. Các tham số khác giữ như lúc chọn. Không có block động → rỗng.
        /// </summary>
        public static List<DoorDynamicValue> DynamicValues(DoorSample sample, double width, double height)
        {
            var result = new List<DoorDynamicValue>();
            if (sample?.Dynamic is null)
            {
                return result;
            }

            DoorSampleDynamic dynamic = sample.Dynamic;
            double targetW = sample.View == DoorViewKind.Section ? sample.Width : width;
            foreach (DoorDynamicValue value in dynamic.Values)
            {
                string text = value.Value;
                if (value.Number && double.TryParse(value.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double number))
                {
                    if (Same(value.Name, dynamic.WidthParam) && Math.Abs(dynamic.WidthRate) > 1e-6)
                    {
                        number += (targetW - sample.Width) / dynamic.WidthRate;
                    }
                    else if (Same(value.Name, dynamic.HeightParam) && Math.Abs(dynamic.HeightRate) > 1e-6)
                    {
                        number += (height - sample.Height) / dynamic.HeightRate;
                    }

                    text = Math.Round(number, 3).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                }

                result.Add(new DoorDynamicValue(value.Name, text, value.Number));
            }

            return result;
        }

        private static bool Same(string a, string b) => a.Length > 0 && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        /// <summary>Đọc ngược block cửa bị sửa bằng BEDIT theo thông tin tool đã ghi: block ký hiệu mặt bằng (có khung) → <see cref="FromPlanBlock"/>; block mẫu → <see cref="FromBlock"/>.</summary>
        public static DoorSample? FromBlockInfo(DoorBlockInfo info, IEnumerable<DoorSampleShape> shapes)
        {
            if (info is null)
            {
                throw new ArgumentNullException(nameof(info));
            }

            List<DoorSampleShape> items = (shapes ?? Enumerable.Empty<DoorSampleShape>()).ToList();
            if (info.PlanFrame() is DoorPlanFrame frame)
            {
                return FromPlanBlock(items, frame, info.Shift);
            }

            return FromBlock(info.View, info.Mirror ? MirrorAboutY(items) : items, info.Width, info.Height, info.Shift); // block lật sẵn (mẫu có chữ) → lật trả
        }

        /// <summary>
        /// Đọc ngược block KÝ HIỆU cửa mặt bằng (cửa trên tường / cửa tự do) bị sửa bằng BEDIT (14/12): nét trong toạ độ block → hệ mẫu qua khung <paramref name="frame"/> (gốc = góc
        /// bản lề trên mặt tường phía mở, X dọc ô cửa, Y ra phía mở; khung lật → cung đổi chiều), dời trả <paramref name="shift"/> như <see cref="FromBlock"/>. Không còn nét → null.
        /// </summary>
        public static DoorSample? FromPlanBlock(IEnumerable<DoorSampleShape> shapes, DoorPlanFrame frame, double shift)
        {
            if (frame is null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            bool flip = frame.Mirrored;
            List<DoorSampleShape> local = (shapes ?? Enumerable.Empty<DoorSampleShape>()).Select(s =>
            {
                DoorSampleShape moved = s.With(s.Points().Select(l => l.Select(p =>
                    new BulgePoint(new Vector2((p.Point - frame.Origin).Dot(frame.X), (p.Point - frame.Origin).Dot(frame.Y)), flip ? -p.Bulge : p.Bulge))));
                var dir = new Vector2(Math.Cos(s.Angle), Math.Sin(s.Angle));
                moved.Angle = Math.Atan2(dir.Dot(frame.Y), dir.Dot(frame.X));
                return moved;
            }).ToList();
            return FromBlock(DoorViewKind.Plan, local, frame.Width, 0, shift);
        }

        /// <summary>
        /// Đọc ngược block cửa đã bị sửa bằng BEDIT (DV4, spec "đối tác sửa block bằng BEDIT → đọc lại"): nét trong block (toạ độ block = hệ mẫu, đã giãn đúng cỡ
        /// <paramref name="width"/> × <paramref name="height"/>) → mẫu mới cho mặt đó, cỡ gán = cỡ block (cửa khác cỡ giãn từ đây). Mặt bằng: cả hình đã bị dời
        /// <paramref name="shift"/> theo vị trí trong tường (<see cref="PlanShift"/>) → dời trả. Không còn nét → null.
        /// </summary>
        public static DoorSample? FromBlock(string view, IEnumerable<DoorSampleShape> shapes, double width, double height, double shift = 0)
        {
            bool plan = view == DoorViewKind.Plan;
            List<DoorSampleShape> items = Drawable(view, shapes);
            if (!items.Any(s => !s.IsText) || width <= Tol)
            {
                return null;
            }

            if (plan && Math.Abs(shift) > Tol)
            {
                items = MovedY(items, shift);
            }

            (Vector2 min, Vector2 max) = Bounds(items);
            var sample = new DoorSample
            {
                View = DoorViewKind.All.Contains(view) ? view : DoorViewKind.Elevation,
                Shapes = items,
                Width = width,
                Height = plan ? Math.Max(0, max.Y) : height,
                Depth = plan ? Math.Max(0, -min.Y) : 0,
                ForWidth = view == DoorViewKind.Section ? 0 : width,
                ForHeight = plan ? 0 : height,
            };
            if (!plan && sample.Height <= Tol)
            {
                return null;
            }

            MeasureBands(sample);
            return sample;
        }

        /// <summary>Lật gương quanh giữa bề rộng (mặt đứng nhìn từ phía kia — câu 6; bản lề phía kia trên mặt bằng).</summary>
        public static List<DoorSampleShape> MirrorX(IEnumerable<DoorSampleShape> shapes, double width) =>
            shapes.Select(s => s.With(s.Points().Select(l => l.Select(p => new BulgePoint(new Vector2(width - p.Point.X, p.Point.Y), -p.Bulge))))).ToList();

        /// <summary>Lật quanh trục X (cửa mở về phía kia trên mặt bằng).</summary>
        public static List<DoorSampleShape> MirrorY(IEnumerable<DoorSampleShape> shapes) =>
            shapes.Select(s => s.With(s.Points().Select(l => l.Select(p => new BulgePoint(new Vector2(p.Point.X, -p.Point.Y), -p.Bulge))))).ToList();

        /// <summary>
        /// Khoảng từ mặt tường phía cửa mở tới mặt mẫu gần nó (câu 5): sát phía mở = 0, giữa = (dày − sâu) / 2, phía kia = dày − sâu. Mẫu sâu hơn tường → 0 (lấn ra phía kia).
        /// </summary>
        public static double DepthOffset(string? placement, double wallThickness, double sampleDepth)
        {
            double spare = Math.Max(0, wallThickness - sampleDepth);
            switch (DoorDepthPlacement.Normalize(placement))
            {
                case DoorDepthPlacement.Center:
                    return spare / 2;
                case DoorDepthPlacement.Other:
                    return spare;
                default:
                    return 0;
            }
        }

        /// <summary>
        /// Vật liệu ⚙ Tiêu chuẩn cho một mẫu hatch (câu 4): lựa chọn người dùng đã nhớ trước; không có → vật liệu đầu tiên dùng đúng mẫu hatch đó; không có → rỗng (hatch lạ).
        /// </summary>
        public static string MaterialFor(string? pattern, IEnumerable<MaterialDefinition>? materials, IReadOnlyDictionary<string, string>? remembered = null)
        {
            string key = (pattern ?? string.Empty).Trim();
            if (key.Length == 0)
            {
                return string.Empty;
            }

            List<MaterialDefinition> list = (materials ?? Enumerable.Empty<MaterialDefinition>()).Where(m => m != null).ToList();
            if (remembered != null)
            {
                foreach (KeyValuePair<string, string> pair in remembered)
                {
                    if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase) && list.Any(m => m.Id == pair.Value))
                    {
                        return pair.Value;
                    }
                }
            }

            return list.FirstOrDefault(m => m.HasHatch && string.Equals(m.Hatch.Trim(), key, StringComparison.OrdinalIgnoreCase))?.Id ?? string.Empty;
        }

        /// <summary>Gán vật liệu cho mọi hatch của mẫu theo <see cref="MaterialFor"/>; trả về các mẫu hatch còn lạ (panel liệt kê để người dùng chọn).</summary>
        public static List<string> AssignMaterials(DoorSample sample, IEnumerable<MaterialDefinition>? materials, IReadOnlyDictionary<string, string>? remembered = null)
        {
            List<MaterialDefinition> list = (materials ?? Enumerable.Empty<MaterialDefinition>()).ToList();
            foreach (DoorSampleShape shape in sample.Shapes.Where(s => s.IsHatch))
            {
                string found = MaterialFor(shape.Pattern, list, remembered);
                if (found.Length > 0 || list.All(m => m.Id != shape.Material))
                {
                    shape.Material = found;
                }
            }

            return UnknownPatterns(sample);
        }

        /// <summary>Mẫu hatch chưa có vật liệu (không trùng lặp, giữ thứ tự gặp).</summary>
        public static List<string> UnknownPatterns(DoorSample sample) =>
            sample.Shapes.Where(s => s.IsHatch && !s.IsSolidFill && string.IsNullOrEmpty(s.Material)).Select(s => s.Pattern).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        /// <summary>Người dùng chọn vật liệu cho một mẫu hatch lạ → gán cho mọi hatch cùng mẫu.</summary>
        public static void SetMaterial(DoorSample sample, string pattern, string materialId)
        {
            foreach (DoorSampleShape shape in sample.Shapes.Where(s => s.IsHatch && string.Equals(s.Pattern, pattern, StringComparison.OrdinalIgnoreCase)))
            {
                shape.Material = materialId ?? string.Empty;
            }
        }

        /// <summary>Nét vẽ được (≥ 2 điểm) + chữ (chỉ mặt đứng / mặt cắt — chữ trên ký hiệu mặt bằng bỏ).</summary>
        private static List<DoorSampleShape> Drawable(string view, IEnumerable<DoorSampleShape>? shapes) =>
            (shapes ?? Enumerable.Empty<DoorSampleShape>())
                .Where(s => s.IsText ? view != DoorViewKind.Plan && s.TextHeight > Tol && s.Points().Any(l => l.Count >= 1) : s.Points().Any(l => l.Count >= 2))
                .ToList();

        /// <summary>
        /// Lật gương quanh trục đứng qua gốc (x → −x) — nội dung block cửa nhìn từ phía kia khi mẫu có chữ (chữ không được lật ngược, nên block lật riêng thay vì chèn tỷ lệ −1): cung
        /// đảo chiều, góc hatch π − a, chữ chỉ dời chỗ. Gọi hai lần = như cũ (đọc ngược BEDIT block lật).
        /// </summary>
        public static List<DoorSampleShape> MirrorAboutY(IEnumerable<DoorSampleShape> shapes) =>
            (shapes ?? Enumerable.Empty<DoorSampleShape>()).Select(s =>
            {
                DoorSampleShape moved = s.With(s.Points().Select(l => l.Select(p => new BulgePoint(new Vector2(-p.Point.X, p.Point.Y), -p.Bulge))));
                moved.Angle = s.IsHatch ? Math.PI - s.Angle : s.Angle;
                return moved;
            }).ToList();

        /// <summary>
        /// Khoét hatch chỗ đè lên đố / khung (người dùng 10/12: "tự tính toán xóa hatch nằm chồng lên đố cửa khi chọn cửa từ bản vẽ"): hai nét đứng (hoặc ngang) song song cách nhau
        /// ≤ <see cref="MaxBand"/> (cùng ngưỡng dải khuôn / đố của <see cref="SliceStretch"/>) có phần chồng nhau = một dải đố — hatch (trừ tô đặc) trừ mọi dải đó. Trừ không dựng trọn →
        /// giữ hatch như cũ; hatch bị phủ hết → bỏ.
        /// </summary>
        public static List<DoorSampleShape> ClipHatches(List<DoorSampleShape> shapes)
        {
            if (shapes is null || !shapes.Any(s => s.IsHatch && !s.IsSolidFill))
            {
                return shapes ?? new List<DoorSampleShape>();
            }

            List<List<Vector2>> strips = FrameStrips(shapes);
            if (strips.Count == 0)
            {
                return shapes;
            }

            var result = new List<DoorSampleShape>();
            foreach (DoorSampleShape shape in shapes)
            {
                if (!shape.IsHatch || shape.IsSolidFill)
                {
                    result.Add(shape);
                    continue;
                }

                (Vector2 min, Vector2 max) = Bounds(new[] { shape });
                if (Math.Min(max.X - min.X, max.Y - min.Y) <= MaxBand)
                {
                    result.Add(shape); // hatch hẹp cỡ một dải = hatch tiết diện khung / đố của người dùng, giữ nguyên
                    continue;
                }

                List<List<Vector2>> loops = shape.Points().Select(l => Flatten(l, true)).Where(l => l.Count >= 3).ToList();
                List<List<Vector2>> cutters = strips.Where(r => r[0].X < max.X - Tol && r[2].X > min.X + Tol && r[0].Y < max.Y - Tol && r[2].Y > min.Y + Tol).ToList();
                if (loops.Count == 0 || cutters.Count == 0)
                {
                    result.Add(shape);
                    continue;
                }

                var subject = new List<SourcedLoop>();
                for (int i = 0; i < loops.Count; i++)
                {
                    int depth = loops.Where((other, j) => j != i && PolygonClip.Contains(other, loops[i][0])).Count(); // vòng lồng lẻ lần = đảo (lỗ)
                    subject.Add(PolygonBoolean.Oriented(new SourcedLoop(loops[i]), depth % 2 == 0));
                }

                if (!PolygonBoolean.TryDifference(subject, cutters.Select(c => new SourcedLoop(c)), out List<SourcedRegion> regions))
                {
                    result.Add(shape);
                    continue;
                }

                List<SourcedRegion> kept = regions.Where(r => r.Area > 1).ToList();
                if (kept.Count == 0)
                {
                    continue; // hatch nằm trọn trên đố
                }

                DoorSampleShape clipped = shape.With(kept.SelectMany(r => new[] { r.Outer }.Concat(r.Holes)).Select(l => l.Points.Select(p => new BulgePoint(p, 0))));
                clipped.Angle = shape.Angle;
                result.Add(clipped);
            }

            return result;
        }

        /// <summary>
        /// Dải đố / khung: chữ nhật giữa hai đoạn thẳng đứng (hoặc ngang) song song cách nhau trong (Tol, <see cref="MaxBand"/>], trên phần chồng nhau; thêm ô góc nơi dải đứng gặp dải ngang
        /// (góc khung, chỗ đố cắt nhau) khi nét dài hơn của mỗi dải chạy qua ô đó. Trả về HỢP các dải đã gộp thành ít chữ nhật rời nhau (lưới nén toạ độ) — khung vẽ nhiều nét
        /// song song cho hàng nghìn cặp chồng nhau, trừ từng cặp làm phép trừ đa giác chạy hàng phút (người dùng 10/12: "xử lý quá nặng, load quá lâu"). Vòng ngược chiều kim đồng hồ.
        /// </summary>
        private static List<List<Vector2>> FrameStrips(IEnumerable<DoorSampleShape> shapes)
        {
            var vertical = new List<(double At, double Lo, double Hi)>();
            var horizontal = new List<(double At, double Lo, double Hi)>();
            foreach (DoorSampleShape shape in shapes.Where(s => !s.IsHatch && !s.IsText))
            {
                foreach (List<BulgePoint> loop in shape.Points())
                {
                    int n = loop.Count;
                    int count = shape.Closed ? n : n - 1;
                    for (int i = 0; i < count; i++)
                    {
                        BulgePoint a = loop[i];
                        Vector2 b = loop[(i + 1) % n].Point;
                        if (Math.Abs(a.Bulge) > 1e-9 || a.Point.DistanceTo(b) < 1)
                        {
                            continue;
                        }

                        if (Math.Abs(a.Point.X - b.X) < Tol)
                        {
                            vertical.Add(((a.Point.X + b.X) / 2, Math.Min(a.Point.Y, b.Y), Math.Max(a.Point.Y, b.Y)));
                        }
                        else if (Math.Abs(a.Point.Y - b.Y) < Tol)
                        {
                            horizontal.Add(((a.Point.Y + b.Y) / 2, Math.Min(a.Point.X, b.X), Math.Max(a.Point.X, b.X)));
                        }
                    }
                }
            }

            var rects = new List<(double X0, double Y0, double X1, double Y1)>();
            var bands = new List<(bool Upright, double A0, double A1, double Lo, double Hi)>(); // dải + tầm phủ của nét dài hơn
            void Pairs(List<(double At, double Lo, double Hi)> list, bool upright)
            {
                list.Sort((p, q) => p.At.CompareTo(q.At));
                for (int i = 0; i < list.Count; i++)
                {
                    for (int j = i + 1; j < list.Count && list[j].At - list[i].At <= MaxBand; j++)
                    {
                        double gap = list[j].At - list[i].At;
                        double lo = Math.Max(list[i].Lo, list[j].Lo);
                        double hi = Math.Min(list[i].Hi, list[j].Hi);
                        if (gap <= Tol || hi - lo <= Tol)
                        {
                            continue;
                        }

                        // Nét ở giữa chạy suốt phần chồng → dải này = hợp hai dải hẹp hai bên nét đó, bỏ (khung N nét song song: N − 1 dải thay vì N² / 2).
                        bool split = false;
                        for (int m = i + 1; m < j && !split; m++)
                        {
                            split = list[m].At - list[i].At > Tol && list[j].At - list[m].At > Tol && list[m].Lo <= lo + Tol && list[m].Hi >= hi - Tol;
                        }

                        if (split)
                        {
                            continue;
                        }

                        double a0 = list[i].At, a1 = list[j].At;
                        bands.Add((upright, a0, a1, Math.Min(list[i].Lo, list[j].Lo), Math.Max(list[i].Hi, list[j].Hi)));
                        rects.Add(upright ? (a0, lo, a1, hi) : (lo, a0, hi, a1));
                    }
                }
            }

            Pairs(vertical, true);
            Pairs(horizontal, false);
            var uprights = bands.Where(b => b.Upright).ToList();
            var lying = bands.Where(b => !b.Upright).ToList();
            foreach (var v in uprights)
            {
                foreach (var h in lying)
                {
                    if (v.Lo <= h.A0 + Tol && v.Hi >= h.A1 - Tol && h.Lo <= v.A0 + Tol && h.Hi >= v.A1 - Tol)
                    {
                        rects.Add((v.A0, h.A0, v.A1, h.A1));
                    }
                }
            }

            return MergedRects(rects);
        }

        /// <summary>
        /// Hợp các chữ nhật → ít chữ nhật rời nhau: nén toạ độ (gộp số cách nhau &lt; Tol), đánh dấu ô bị phủ, gộp ô liền nhau theo hàng rồi theo cột. Vòng ngược chiều kim đồng hồ.
        /// </summary>
        private static List<List<Vector2>> MergedRects(List<(double X0, double Y0, double X1, double Y1)> rects)
        {
            var result = new List<List<Vector2>>();
            if (rects.Count == 0)
            {
                return result;
            }

            List<double> Axis(IEnumerable<double> values)
            {
                var axis = new List<double>();
                foreach (double v in values.OrderBy(v => v))
                {
                    if (axis.Count == 0 || v - axis[axis.Count - 1] >= Tol)
                    {
                        axis.Add(v);
                    }
                }

                return axis;
            }

            int Index(List<double> axis, double v)
            {
                int lo = 0, hi = axis.Count - 1;
                while (lo < hi)
                {
                    int mid = (lo + hi) / 2;
                    if (axis[mid] < v - Tol)
                    {
                        lo = mid + 1;
                    }
                    else
                    {
                        hi = mid;
                    }
                }

                return lo;
            }

            List<double> xs = Axis(rects.SelectMany(r => new[] { r.X0, r.X1 }));
            List<double> ys = Axis(rects.SelectMany(r => new[] { r.Y0, r.Y1 }));
            // Cộng dồn 2 chiều: mỗi chữ nhật O(1) (khung nhiều nét cho hàng chục nghìn ô góc trùng nhau), rồi một lượt cộng dồn ra số lớp phủ từng ô.
            var depth = new int[xs.Count + 1, ys.Count + 1];
            foreach (var r in rects)
            {
                int i0 = Index(xs, r.X0), i1 = Index(xs, r.X1), j0 = Index(ys, r.Y0), j1 = Index(ys, r.Y1);
                if (i1 > i0 && j1 > j0)
                {
                    depth[i0, j0]++;
                    depth[i1, j0]--;
                    depth[i0, j1]--;
                    depth[i1, j1]++;
                }
            }

            var covered = new bool[Math.Max(1, xs.Count - 1), Math.Max(1, ys.Count - 1)];
            for (int i = 0; i < xs.Count; i++)
            {
                for (int j = 0; j < ys.Count; j++)
                {
                    depth[i, j] += (i > 0 ? depth[i - 1, j] : 0) + (j > 0 ? depth[i, j - 1] : 0) - (i > 0 && j > 0 ? depth[i - 1, j - 1] : 0);
                    if (i < xs.Count - 1 && j < ys.Count - 1)
                    {
                        covered[i, j] = depth[i, j] > 0;
                    }
                }
            }

            // Mỗi hàng ô: các đoạn phủ liền nhau; đoạn giống hệt hàng trên → nối dài chữ nhật đang mở.
            var open = new Dictionary<(int, int), int>(); // (cột đầu, cột cuối) → hàng bắt đầu
            void Close((int I0, int I1) run, int j0, int j1) =>
                result.Add(new List<Vector2> { new Vector2(xs[run.I0], ys[j0]), new Vector2(xs[run.I1], ys[j0]), new Vector2(xs[run.I1], ys[j1]), new Vector2(xs[run.I0], ys[j1]) });
            for (int j = 0; j < ys.Count - 1; j++)
            {
                var runs = new HashSet<(int, int)>();
                for (int i = 0; i < xs.Count - 1; i++)
                {
                    if (!covered[i, j])
                    {
                        continue;
                    }

                    int start = i;
                    while (i + 1 < xs.Count - 1 && covered[i + 1, j])
                    {
                        i++;
                    }

                    runs.Add((start, i + 1));
                }

                foreach (var ended in open.Where(o => !runs.Contains(o.Key)).ToList())
                {
                    Close(ended.Key, ended.Value, j);
                    open.Remove(ended.Key);
                }

                foreach ((int, int) run in runs.Where(r => !open.ContainsKey(r)))
                {
                    open[run] = j;
                }
            }

            foreach (var rest in open)
            {
                Close(rest.Key, rest.Value, ys.Count - 1);
            }

            return result;
        }

        /// <summary>Khung bao (gồm phần cong của cung).</summary>
        public static (Vector2 Min, Vector2 Max) Bounds(IEnumerable<DoorSampleShape> shapes)
        {
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            void Add(Vector2 p)
            {
                minX = Math.Min(minX, p.X);
                minY = Math.Min(minY, p.Y);
                maxX = Math.Max(maxX, p.X);
                maxY = Math.Max(maxY, p.Y);
            }

            foreach (DoorSampleShape shape in shapes.Where(s => !s.IsText)) // chữ không đổi khung cửa
            {
                foreach (List<BulgePoint> loop in shape.Points())
                {
                    int n = loop.Count;
                    for (int i = 0; i < n; i++)
                    {
                        Add(loop[i].Point);
                        bool hasNext = i + 1 < n || shape.Closed;
                        if (hasNext && Math.Abs(loop[i].Bulge) > 1e-9 && ArcOf(loop[i].Point, loop[(i + 1) % n].Point, loop[i].Bulge) is Curve2 arc)
                        {
                            (Vector2 a, Vector2 b) = arc.Bounds();
                            Add(a);
                            Add(b);
                        }
                    }
                }
            }

            return minX > maxX ? (Vector2.Zero, Vector2.Zero) : (new Vector2(minX, minY), new Vector2(maxX, maxY));
        }

        /// <summary>Cung của một cạnh đa tuyến có bulge (bulge &gt; 0 = ngược chiều kim đồng hồ); dây quá ngắn → null.</summary>
        public static Curve2? ArcOf(Vector2 start, Vector2 end, double bulge)
        {
            double chord = start.DistanceTo(end);
            if (chord < Tolerance.Length || Math.Abs(bulge) < 1e-9)
            {
                return null;
            }

            double sweep = 4 * Math.Atan(Math.Abs(bulge));
            double radius = chord / (2 * Math.Sin(sweep / 2));
            Vector2 a = bulge > 0 ? start : end;
            Vector2 b = bulge > 0 ? end : start;
            Vector2 mid = (a + b) / 2;
            Vector2 left = (b - a).Normalized().PerpendicularLeft();
            double sagittaSide = radius * Math.Cos(sweep / 2); // tâm nằm bên trái dây a→b khi cung nhỏ hơn nửa vòng
            Vector2 center = mid + (left * sagittaSide);
            return Curve2.Arc(center, radius, (a - center).Angle, sweep);
        }

        /// <summary>Giãn một toạ độ kiểu STRETCH: dải đầu giữ, dải cuối dời theo mép, giữa giãn tuyến tính; dải không hợp lệ → phóng đều.</summary>
        public static double Stretch(double value, double size, double lo, double hi, double target)
        {
            if (size <= Tol || Math.Abs(target - size) < 1e-9)
            {
                return value;
            }

            if (lo < 0 || hi < 0 || lo + hi >= size - Tol || lo + hi >= target - Tol)
            {
                return value * target / size;
            }

            if (value <= lo)
            {
                return value;
            }

            if (value >= size - hi)
            {
                return value + (target - size);
            }

            return lo + ((value - lo) * (target - lo - hi) / (size - lo - hi));
        }

        private static double Band(IEnumerable<double> distances, double limit) =>
            distances.Where(d => d > Tol && d <= limit + Tol).DefaultIfEmpty(0).Max();

        /// <summary>Phần cánh / cung xoay quanh bản lề nào: cung → bản lề gần tâm cung; không cung → bản lề gần đỉnh của nét nhất.</summary>
        private static bool PivotIsLeft(List<List<BulgePoint>> loops, Vector2 left, Vector2 right)
        {
            foreach (List<BulgePoint> loop in loops)
            {
                for (int i = 0; i + 1 < loop.Count; i++)
                {
                    if (ArcOf(loop[i].Point, loop[i + 1].Point, loop[i].Bulge) is Curve2 arc)
                    {
                        return arc.Center.DistanceTo(left) <= arc.Center.DistanceTo(right);
                    }
                }
            }

            List<Vector2> points = loops.SelectMany(l => l).Select(p => p.Point).ToList();
            return points.Count == 0 || points.Min(p => p.DistanceTo(left)) <= points.Min(p => p.DistanceTo(right));
        }
    }
}
