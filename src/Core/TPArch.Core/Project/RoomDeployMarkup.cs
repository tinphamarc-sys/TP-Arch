using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Ký hiệu của bộ triển khai trên MẶT BẰNG GỐC (workflow v2 V3 + V4, người dùng chốt 08/11 — spec room-deploy mục "V3", "V4"): nét đứt bao phòng ÔM THEO HÌNH PHÒNG
    /// (cách mặt ngoài tường <see cref="OffsetPaper"/>, bo góc <see cref="RadiusPaper"/> — mm GIẤY × tỷ lệ bản vẽ; độc lập thông thủy), ký hiệu hướng nhìn (hình thoi 4 ô
    /// trên / phải / dưới / trái, ô của mặt cắt tắt để trống — hoặc block người dùng tự vẽ), ký hiệu trích đoạn (số thứ tự / số hiệu khung) + leader. Tag phòng = tag Nội thất.
    /// Người dùng dời ký hiệu / sửa chữ thuộc tính → ⟳ giữ. Kiểu chung (<see cref="DeployMarkupStyle"/>) là kiểu bắt đầu của bộ tạo SAU (23/12 — sửa ở mini panel chỉ đổi bộ đang chọn).
    /// </summary>
    [DataContract]
    public sealed class DeployMarkup
    {
        /// <summary>Cách mặt ngoài tường mặc định: 6 mm giấy (= 300 ở 1:50).</summary>
        public const double DefaultOffsetPaper = 6;

        /// <summary>Bo góc mặc định: 6 mm giấy (= R300 ở 1:50).</summary>
        public const double DefaultRadiusPaper = 6;

        public DeployMarkup()
        {
            SetDefaults();
        }

        /// <summary>Vẽ ký hiệu lên mặt bằng gốc.</summary>
        [DataMember(Name = "enabled", Order = 1)]
        public bool Enabled { get; set; }

        /// <summary>Nét đứt cách MẶT NGOÀI tường quanh phòng (mm giấy — nhân tỷ lệ bản vẽ).</summary>
        [DataMember(Name = "offsetPaper", Order = 2)]
        public double OffsetPaper { get; set; }

        /// <summary>Bán kính bo góc nét đứt (mm giấy); 0 = góc nhọn.</summary>
        [DataMember(Name = "radiusPaper", Order = 3)]
        public double RadiusPaper { get; set; }

        /// <summary>Số thứ tự trích đoạn trong bản vẽ (01, 02…); 0 = chưa đánh.</summary>
        [DataMember(Name = "number", Order = 4)]
        public int Number { get; set; }

        /// <summary>Số chi tiết người dùng sửa tay (EATTEDIT / mini panel); rỗng = tự (<see cref="Number"/>).</summary>
        [DataMember(Name = "detailText", Order = 5)]
        public string DetailText { get; set; } = null!;

        /// <summary>Số bản vẽ người dùng sửa tay; rỗng = tự (số hiệu khung bản vẽ chứa mặt bằng triển khai).</summary>
        [DataMember(Name = "sheetText", Order = 6)]
        public string SheetText { get; set; } = null!;

        /// <summary>Người dùng đã dời ký hiệu hướng nhìn → giữ chỗ <see cref="ElevX"/>, <see cref="ElevY"/>.</summary>
        [DataMember(Name = "elevPinned", Order = 7)]
        public bool ElevPinned { get; set; }

        /// <summary>Chỗ chèn ký hiệu hướng nhìn lần vẽ trước (toạ độ thật).</summary>
        [DataMember(Name = "elevX", Order = 8)]
        public double ElevX { get; set; }

        [DataMember(Name = "elevY", Order = 9)]
        public double ElevY { get; set; }

        [DataMember(Name = "calloutPinned", Order = 10)]
        public bool CalloutPinned { get; set; }

        /// <summary>Chỗ chèn ký hiệu trích đoạn lần vẽ trước (toạ độ thật).</summary>
        [DataMember(Name = "calloutX", Order = 11)]
        public double CalloutX { get; set; }

        [DataMember(Name = "calloutY", Order = 12)]
        public double CalloutY { get; set; }

        /// <summary>Chữ đã ghi lần vẽ trước (biết người dùng sửa thuộc tính chưa).</summary>
        [DataMember(Name = "lastDetail", Order = 13)]
        public string LastDetail { get; set; } = null!;

        [DataMember(Name = "lastSheet", Order = 14)]
        public string LastSheet { get; set; } = null!;

        /// <summary>Đã vẽ ít nhất một lần (chỗ lần trước có nghĩa).</summary>
        [DataMember(Name = "drawn", Order = 15)]
        public bool Drawn { get; set; }

        /// <summary>Ẩn nét đứt của RIÊNG phòng này (icon con mắt ở panel trích đoạn — V4b); ký hiệu vẫn vẽ. Kiểu chung không ẩn / hiện.</summary>
        [DataMember(Name = "boxHidden", Order = 16)]
        public bool BoxHidden { get; set; }

        /// <summary>Bản cũ (trước 23/12): nét đứt đặt riêng ("Phòng này"). Nay mỗi bộ luôn giữ nét của nó — chỉ còn đọc.</summary>
        [DataMember(Name = "custom", Order = 17)]
        public bool Custom { get; set; }

        /// <summary>Block ký hiệu hướng nhìn tự vẽ (thư viện); rỗng = mẫu của tool (hình thoi).</summary>
        [DataMember(Name = "elevSymbol", Order = 18)]
        public string ElevSymbol { get; set; } = null!;

        /// <summary>Block ký hiệu trích đoạn tự vẽ; rỗng = mẫu của tool (vòng tròn chia đôi).</summary>
        [DataMember(Name = "calloutSymbol", Order = 19)]
        public string CalloutSymbol { get; set; } = null!;

        /// <summary>Tên mặt cắt ở 4 ô (trên / phải / dưới / trái) lần vẽ trước, kể cả mặt cắt đang tắt; rỗng = ô không có — đọc lại chữ người dùng sửa đúng mặt cắt.</summary>
        [DataMember(Name = "lastSlots", Order = 20)]
        public List<string> LastSlots { get; set; } = null!;

        /// <summary>Bản sao mẫu hướng nhìn tự vẽ (tag, tâm, tỷ lệ) LƯU TRONG BẢN VẼ — máy khác / đối tác không có thư viện vẫn vẽ đúng (ADR-0011).</summary>
        [DataMember(Name = "elevItem", Order = 21, EmitDefaultValue = false)]
        public DeploySymbolItem? ElevItem { get; set; }

        /// <summary>Bản sao mẫu trích đoạn tự vẽ lưu trong bản vẽ.</summary>
        [DataMember(Name = "calloutItem", Order = 22, EmitDefaultValue = false)]
        public DeploySymbolItem? CalloutItem { get; set; }

        /// <summary>Nét của nét đứt bao phòng (V4b): độ dày, kiểu nét, tỉ lệ nét, layer, màu.</summary>
        [DataMember(Name = "line", Order = 23)]
        public DeployLineStyle Line { get; set; } = null!;

        /// <summary>
        /// Ẩn nét đứt đã là của riêng phòng (V4b). Dữ liệu trước V4b không có trường này: ẩn do KIỂU CHUNG (bộ không đặt riêng) → hiện lại — kiểu chung không còn ẩn
        /// (lỗi 09/11: phòng mới triển khai không có nét đứt mà không bấm vào để hiện lại được).
        /// </summary>
        [DataMember(Name = "hideLocal", Order = 24)]
        public bool HideLocal { get; set; }

        /// <summary>Tên chi tiết trên vai leader người dùng sửa tay (EATTEDIT / mini panel); rỗng = tự ("CHI TIẾT " + tên phòng — V4c, 10/11).</summary>
        [DataMember(Name = "titleText", Order = 25)]
        public string TitleText { get; set; } = null!;

        [DataMember(Name = "lastTitle", Order = 26)]
        public string LastTitle { get; set; } = null!;

        /// <summary>
        /// Ký hiệu hướng nhìn trên mặt bằng TRÍCH ĐOẠN (mặt bằng phòng) có mẫu riêng (23/12: sửa ký hiệu ở đâu chỉ đổi ký hiệu đó — <see
        /// cref="DeployMarkupRules.SetSymbol"/>). false = cùng mẫu với mặt bằng gốc (<see cref="ElevSymbol"/>).
        /// </summary>
        [DataMember(Name = "drawingElevOwn", Order = 27, EmitDefaultValue = false)]
        public bool DrawingElevOwn { get; set; }

        /// <summary>Mẫu hướng nhìn riêng của trích đoạn (khi <see cref="DrawingElevOwn"/>); rỗng = mẫu của tool.</summary>
        [DataMember(Name = "drawingElevSymbol", Order = 28, EmitDefaultValue = false)]
        public string DrawingElevSymbol { get; set; } = null!;

        /// <summary>Bản sao mẫu riêng của trích đoạn lưu trong bản vẽ (như <see cref="ElevItem"/>).</summary>
        [DataMember(Name = "drawingElevItem", Order = 29, EmitDefaultValue = false)]
        public DeploySymbolItem? DrawingElevItem { get; set; }

        /// <summary>Tên mặt cắt ở 4 ô ký hiệu hướng nhìn của TRÍCH ĐOẠN lần vẽ trước — đọc chữ người dùng sửa trên ký hiệu đó đúng mặt cắt (đồng bộ hai chiều).</summary>
        [DataMember(Name = "drawingSlots", Order = 30, EmitDefaultValue = false)]
        public List<string> DrawingSlots { get; set; } = null!;

        /// <summary>
        /// Tâm ký hiệu hướng nhìn trên MẶT BẰNG TRIỂN KHAI lần vẽ trước, theo toạ độ lưới của bộ (= hệ toạ độ <see cref="RoomDeployInput.Room"/>) — người dùng dời ký hiệu đó
        /// (độ dời trên giấy ÷ <see cref="DrawingElevMagnify"/>) → biết chỗ thật mới để cắt lại (R4).
        /// </summary>
        [DataMember(Name = "drawingElevX", Order = 31, EmitDefaultValue = false)]
        public double DrawingElevX { get; set; }

        [DataMember(Name = "drawingElevY", Order = 32, EmitDefaultValue = false)]
        public double DrawingElevY { get; set; }

        /// <summary>Hệ số phóng của mặt bằng triển khai lần vẽ trước (<see cref="RoomViewDrawing.Magnify"/>); 0 = chưa vẽ ký hiệu đó.</summary>
        [DataMember(Name = "drawingElevMagnify", Order = 33, EmitDefaultValue = false)]
        public double DrawingElevMagnify { get; set; }

        public Vector2 Elev => new Vector2(ElevX, ElevY);

        public Vector2 Callout => new Vector2(CalloutX, CalloutY);

        public DeployMarkup Clone()
        {
            var copy = (DeployMarkup)MemberwiseClone();
            copy.LastSlots = LastSlots.ToList();
            copy.ElevItem = ElevItem?.Clone();
            copy.CalloutItem = CalloutItem?.Clone();
            copy.DrawingElevItem = DrawingElevItem?.Clone();
            copy.DrawingSlots = DrawingSlots.ToList();
            copy.Line = Line.Clone();
            return copy;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            SetDefaults();
            HideLocal = false; // dữ liệu cũ không có trường → chuyển ở OnDeserialized
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            if (!HideLocal)
            {
                if (!Custom)
                {
                    BoxHidden = false; // ẩn do kiểu chung cũ
                }

                HideLocal = true;
            }

            Line ??= new DeployLineStyle();
            DetailText = (DetailText ?? string.Empty).Trim();
            SheetText = (SheetText ?? string.Empty).Trim();
            LastDetail ??= string.Empty;
            LastSheet ??= string.Empty;
            TitleText = (TitleText ?? string.Empty).Trim();
            LastTitle ??= string.Empty;
            ElevSymbol ??= string.Empty;
            CalloutSymbol ??= string.Empty;
            DrawingElevSymbol ??= string.Empty;
            DrawingSlots = (DrawingSlots ?? new List<string>()).Select(s => s ?? string.Empty).ToList();
            LastSlots = (LastSlots ?? new List<string>()).Select(s => s ?? string.Empty).ToList();
            OffsetPaper = Math.Max(0, OffsetPaper);
            RadiusPaper = Math.Max(0, RadiusPaper);
        }

        private void SetDefaults()
        {
            Enabled = true;
            OffsetPaper = DefaultOffsetPaper;
            RadiusPaper = DefaultRadiusPaper;
            Number = 0;
            DetailText = string.Empty;
            SheetText = string.Empty;
            LastDetail = string.Empty;
            LastSheet = string.Empty;
            TitleText = string.Empty;
            LastTitle = string.Empty;
            ElevSymbol = string.Empty;
            CalloutSymbol = string.Empty;
            DrawingElevSymbol = string.Empty;
            DrawingSlots = new List<string>();
            LastSlots = new List<string>();
            Line = new DeployLineStyle();
            HideLocal = true;
        }
    }

    /// <summary>
    /// Nét của nét đứt bao phòng (V4b, người dùng chốt 09/11 — ⚙ trên mini panel): độ dày polyline (mm giấy × tỷ lệ), kiểu nét, tỉ lệ nét, layer, màu. Rỗng / 0 / 256 = theo
    /// mặc định của tool (layer viền, kiểu nét của layer, tỉ lệ nét tự theo tỷ lệ bản vẽ, màu theo layer).
    /// </summary>
    [DataContract]
    public sealed class DeployLineStyle
    {
        /// <summary>Độ dày mặc định 0,25 mm giấy (polyline global width — 12,5 ở 1:50).</summary>
        public const double DefaultWidthPaper = 0.25;

        /// <summary>Màu theo layer (ACI 256).</summary>
        public const short ByLayer = 256;

        public DeployLineStyle()
        {
            SetDefaults();
        }

        /// <summary>Độ dày (mm giấy); 0 = nét mảnh (không bề rộng).</summary>
        [DataMember(Name = "widthPaper", Order = 1)]
        public double WidthPaper { get; set; }

        /// <summary>Tên kiểu nét; rỗng = theo layer.</summary>
        [DataMember(Name = "linetype", Order = 2)]
        public string Linetype { get; set; } = null!;

        /// <summary>Tỉ lệ nét; 0 = tự theo tỷ lệ bản vẽ.</summary>
        [DataMember(Name = "linetypeScale", Order = 3)]
        public double LinetypeScale { get; set; }

        /// <summary>Tên layer; rỗng = layer viền của tool.</summary>
        [DataMember(Name = "layer", Order = 4)]
        public string Layer { get; set; } = null!;

        /// <summary>Màu ACI 1–255; 256 = theo layer.</summary>
        [DataMember(Name = "color", Order = 5)]
        public short Color { get; set; }

        public DeployLineStyle Clone() => (DeployLineStyle)MemberwiseClone();

        /// <summary>Độ dày thật (đơn vị bản vẽ) ở tỷ lệ <paramref name="scale"/>.</summary>
        public double Width(double scale) => Math.Max(0, WidthPaper) * (scale > 0 ? scale : 1);

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Linetype = (Linetype ?? string.Empty).Trim();
            Layer = (Layer ?? string.Empty).Trim();
            if (string.Equals(Layer, DeployFrameSettings.DefaultLayer, StringComparison.OrdinalIgnoreCase))
            {
                Layer = string.Empty; // tên mặc định cũ (TPA_TK_VIEN) = "theo bảng ⚙ Tiêu chuẩn" (28/11)
            }

            WidthPaper = Math.Max(0, WidthPaper);
            LinetypeScale = Math.Max(0, LinetypeScale);
            Color = Color >= 1 && Color <= 255 ? Color : ByLayer;
        }

        private void SetDefaults()
        {
            WidthPaper = DefaultWidthPaper;
            Linetype = string.Empty;
            LinetypeScale = 0;
            Layer = string.Empty;
            Color = ByLayer;
        }
    }

    /// <summary>
    /// Kiểu CHUNG của ký hiệu mặt bằng gốc (mini panel — mặc định áp MỌI bộ triển khai, người dùng chốt 08/11): cách / bo góc nét đứt (mm giấy — mỗi bản vẽ tự nhân tỷ lệ của
    /// nó), ẩn nét đứt, mẫu ký hiệu. Nhớ trên máy (ToolState <c>deploy.markup.style</c>) cho bộ mới.
    /// </summary>
    [DataContract]
    public sealed class DeployMarkupStyle
    {
        public DeployMarkupStyle()
        {
            SetDefaults();
        }

        [DataMember(Name = "offsetPaper", Order = 1)]
        public double OffsetPaper { get; set; }

        [DataMember(Name = "radiusPaper", Order = 2)]
        public double RadiusPaper { get; set; }

        [DataMember(Name = "elevSymbol", Order = 4)]
        public string ElevSymbol { get; set; } = null!;

        [DataMember(Name = "calloutSymbol", Order = 5)]
        public string CalloutSymbol { get; set; } = null!;

        /// <summary>Nét chung của nét đứt (V4b). "boxHidden" cũ bỏ qua — kiểu chung không còn ẩn nét đứt.</summary>
        [DataMember(Name = "line", Order = 6)]
        public DeployLineStyle Line { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            OffsetPaper = Math.Max(0, OffsetPaper);
            RadiusPaper = Math.Max(0, RadiusPaper);
            ElevSymbol ??= string.Empty;
            CalloutSymbol ??= string.Empty;
            Line ??= new DeployLineStyle();
        }

        private void SetDefaults()
        {
            OffsetPaper = DeployMarkup.DefaultOffsetPaper;
            RadiusPaper = DeployMarkup.DefaultRadiusPaper;
            Line = new DeployLineStyle();
            ElevSymbol = string.Empty;
            CalloutSymbol = string.Empty;
        }
    }

    /// <summary>Đầu vào dựng ký hiệu mặt bằng gốc — mọi toạ độ là toạ độ THẬT của bản vẽ.</summary>
    public sealed class DeployMarkupInput
    {
        /// <summary>Biên thông thủy phòng (đa giác, chiều bất kỳ).</summary>
        public List<Vector2> Room { get; set; } = new List<Vector2>();

        /// <summary>Bề dày tường lớn nhất sát phòng (mặt ngoài tường cách thông thủy) — chỉ dùng khi không có <see cref="WallFaces"/>.</summary>
        public double WallMargin { get; set; }

        /// <summary>Mặt tường quanh phòng (toạ độ tường có thể khác toạ độ thật — xem <see cref="DeployWallFaces"/>): nét đứt cách đều mặt ngoài từng tường (27/11).</summary>
        public DeployWallFaces? WallFaces { get; set; }

        /// <summary>Điểm tag phòng (tab Nội thất) + các dòng chữ để ước khung tag.</summary>
        public Vector2 TagAt { get; set; }

        public IReadOnlyList<string> TagLines { get; set; } = Array.Empty<string>();

        /// <summary>
        /// Chữ 4 ô ký hiệu hướng nhìn theo thứ tự trên / phải / dưới / trái (khung phòng — <see cref="DeployMarkupRules.Slots"/>): tên mặt cắt đang bật, rỗng = tắt / không có.
        /// Cả 4 rỗng → không vẽ ký hiệu hướng nhìn.
        /// </summary>
        public string[] ElevSlots { get; set; } = { string.Empty, string.Empty, string.Empty, string.Empty };

        /// <summary>Phương chính của phòng (radian, toạ độ thật) — ký hiệu hướng nhìn xoay theo.</summary>
        public double AxisAngle { get; set; }

        /// <summary>Tỷ lệ mặt bằng gốc (mm giấy → mm thật).</summary>
        public double Scale { get; set; } = 50;

        /// <summary>Cao chữ trên mặt bằng gốc (chữ giấy × tỷ lệ bản vẽ).</summary>
        public double TextHeight { get; set; } = 125;

        /// <summary>Vật cản (đồ nội thất, ký hiệu khác) — ký hiệu hướng nhìn / trích đoạn né.</summary>
        public List<IReadOnlyList<Vector2>> Obstacles { get; } = new List<IReadOnlyList<Vector2>>();

        /// <summary>Số bản vẽ tự (số hiệu khung bản vẽ); rỗng = chưa đặt khung → "—".</summary>
        public string AutoSheet { get; set; } = string.Empty;

        /// <summary>Tên chi tiết tự trên vai leader ("CHI TIẾT PHÒNG NGỦ P2" — <see cref="DeployMarkupRules.AutoTitle"/>); rỗng = không ghi.</summary>
        public string AutoTitle { get; set; } = string.Empty;

        /// <summary>Mẫu hướng nhìn tự vẽ (đã nạp vào bản vẽ); null = mẫu của tool.</summary>
        public DeploySymbolItem? ElevItem { get; set; }

        /// <summary>Mẫu trích đoạn tự vẽ (đã nạp vào bản vẽ); null = mẫu của tool.</summary>
        public DeploySymbolItem? CalloutItem { get; set; }
    }

    /// <summary>Kết quả: một "hình" kiểu <see cref="RoomViewDrawing.MarkupKind"/> (toạ độ thật) + chữ đã ghi.</summary>
    public sealed class DeployMarkupDrawing
    {
        public RoomViewDrawing View { get; } = new RoomViewDrawing { Kind = RoomViewDrawing.MarkupKind, Key = DeployMarkupRules.ViewKey };

        public Vector2 Elev { get; set; }

        public bool HasElev { get; set; }

        public Vector2 Callout { get; set; }

        public string Detail { get; set; } = string.Empty;

        public string Sheet { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;
    }

    /// <summary>Quy tắc ký hiệu mặt bằng gốc (thuần — test <c>RoomDeployMarkupTests</c>).</summary>
    public static class DeployMarkupRules
    {
        public const string ViewKey = "markup";

        /// <summary>Nguồn của ký hiệu (thẻ TPA_REPR) — bộ vẽ tìm lại để đọc chỗ / chữ người dùng sửa.</summary>
        public const string SourceKind = "markup";

        public const string ElevId = "elev";

        public const string CalloutId = "callout";

        public const string BoxId = "box";

        public const string DetailTag = "SO_CT";

        public const string SheetTag = "SO_BV";

        /// <summary>Tên chi tiết trên vai leader (V4c).</summary>
        public const string TitleTag = "TEN_CT";

        public const string NoSheet = "—";

        /// <summary>Lệch chỗ dưới mức này (mm) coi như chưa dời.</summary>
        public const double MoveTolerance = 0.5;

        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>"Vẽ lại cả nét sửa tay": bỏ chỗ / chữ người dùng đã sửa, ký hiệu về chỗ tự đặt.</summary>
        public static void ResetEdits(DeployMarkup markup)
        {
            markup.ElevPinned = false;
            markup.CalloutPinned = false;
            markup.DetailText = string.Empty;
            markup.SheetText = string.Empty;
            markup.TitleText = string.Empty;
        }

        /// <summary>
        /// Khung bản vẽ mà ký hiệu trích đoạn chỉ tới (nút "Đến bản vẽ" / gõ tắt BV — 10/11): số bản vẽ sửa tay → khung có số hiệu đó (không phân biệt hoa thường); không sửa
        /// hoặc không có khung số đó → khung của bộ (<paramref name="ownSheet"/>). 0 = chưa có khung (lệnh zoom tới hình của bộ).
        /// </summary>
        public static long SheetTarget(DeployMarkup markup, long ownSheet, IEnumerable<(long Handle, string Number)>? frames)
        {
            string manual = markup?.SheetText ?? string.Empty;
            if (manual.Length > 0)
            {
                foreach ((long handle, string number) in frames ?? Enumerable.Empty<(long, string)>())
                {
                    if (handle != 0 && string.Equals((number ?? string.Empty).Trim(), manual, StringComparison.OrdinalIgnoreCase))
                    {
                        return handle;
                    }
                }
            }

            return ownSheet;
        }

        /// <summary>Tên chi tiết tự: "CHI TIẾT " + tên phòng của bộ (vd. "CHI TIẾT PHÒNG NGỦ P2"); tên phòng rỗng → rỗng.</summary>
        public static string AutoTitle(string? roomTitle) =>
            string.IsNullOrWhiteSpace(roomTitle) ? string.Empty : "CHI TIẾT " + roomTitle!.Trim();

        /// <summary>Tên chi tiết hiện: sửa tay → giữ; không → tự.</summary>
        public static string TitleOf(DeployMarkup markup, string? autoTitle) =>
            markup.TitleText.Length > 0 ? markup.TitleText : (autoTitle ?? string.Empty).Trim();

        /// <summary>Số thứ tự kế tiếp (lớn nhất đang dùng + 1).</summary>
        public static int NextNumber(IEnumerable<int> used) => (used ?? Enumerable.Empty<int>()).DefaultIfEmpty(0).Max() + 1;

        /// <summary>Số chi tiết hiện: sửa tay → giữ; không → "01", "02"….</summary>
        public static string DetailOf(DeployMarkup markup) =>
            markup.DetailText.Length > 0 ? markup.DetailText : Math.Max(1, markup.Number).ToString("00", Invariant);

        /// <summary>Số bản vẽ hiện: sửa tay → giữ; không → số hiệu khung; chưa có khung → "—".</summary>
        public static string SheetOf(DeployMarkup markup, string? autoSheet) =>
            markup.SheetText.Length > 0 ? markup.SheetText : string.IsNullOrWhiteSpace(autoSheet) ? NoSheet : autoSheet!.Trim();

        /// <summary>Ký hiệu hướng nhìn đang nằm ở <paramref name="at"/>: khác chỗ lần vẽ trước → người dùng đã dời → giữ chỗ mới. true = có đổi.</summary>
        public static bool AdoptElevation(DeployMarkup markup, Vector2 at)
        {
            if (!markup.Drawn || at.DistanceTo(markup.Elev) <= MoveTolerance)
            {
                return false;
            }

            markup.ElevPinned = true;
            markup.ElevX = at.X;
            markup.ElevY = at.Y;
            return true;
        }

        /// <summary>
        /// Nhớ tâm ký hiệu hướng nhìn của mặt bằng triển khai <paramref name="plan"/> (toạ độ lưới của bộ) + hệ số phóng — gọi sau mỗi lần dựng hình. Hình không có ký hiệu →
        /// <see cref="DeployMarkup.DrawingElevMagnify"/> = 0.
        /// </summary>
        public static void RememberDrawingElevation(DeployMarkup markup, RoomViewDrawing plan)
        {
            DeploySymbol? symbol = plan?.Symbols.FirstOrDefault(s => s.Source.Kind == SourceKind && s.Source.Id == ElevId);
            if (markup is null || plan is null || symbol is null)
            {
                if (markup != null)
                {
                    markup.DrawingElevMagnify = 0;
                }

                return;
            }

            double k = plan.Magnify > 0 ? plan.Magnify : 1;
            Vector2 at = plan.ModelOrigin + (symbol.At / k);
            markup.DrawingElevX = at.X;
            markup.DrawingElevY = at.Y;
            markup.DrawingElevMagnify = k;
        }

        /// <summary>
        /// Ký hiệu hướng nhìn trên mặt bằng triển khai bị dời <paramref name="sheetMove"/> (trên giấy, ngoài phần dời chung của cả hình) → chỗ thật mới theo toạ độ lưới của bộ
        /// (tay cầm của mặt cắt — AGENTS.md mục 32). Chưa nhớ chỗ lần trước / dời dưới <see cref="MoveTolerance"/> → null.
        /// </summary>
        public static Vector2? DrawingElevationMoved(DeployMarkup markup, Vector2 sheetMove)
        {
            if (markup is null || !(markup.DrawingElevMagnify > 0) || sheetMove.Length <= MoveTolerance)
            {
                return null;
            }

            return new Vector2(markup.DrawingElevX, markup.DrawingElevY) + (sheetMove / markup.DrawingElevMagnify);
        }

        /// <summary>Tag 4 ô ký hiệu hướng nhìn mẫu của tool — 1 trên, 2 phải, 3 dưới, 4 trái (như mẫu người dùng gửi 08/11).</summary>
        public static readonly IReadOnlyList<string> SlotTags = new[] { "HUONG1", "HUONG2", "HUONG3", "HUONG4" };

        /// <summary>Tên ô cho người dùng (mini panel, lời nhắc thuộc tính).</summary>
        public static readonly IReadOnlyList<string> SlotNames = new[] { "Trên", "Phải", "Dưới", "Trái" };

        /// <summary>Hướng của 4 ô trong khung phòng (radian, so với phương chính): trên, phải, dưới, trái.</summary>
        private static readonly double[] SlotAngles = { Math.PI / 2, 0, -Math.PI / 2, Math.PI };

        /// <summary>Phương chính của phòng (radian) — ký hiệu hướng nhìn xoay theo, 4 ô theo phương này.</summary>
        public static double AxisOf(IReadOnlyList<Vector2> room) =>
            room is null || room.Count < 3 ? 0 : RoomGeometry.Analyze(CounterClockwise(room)).AxisAngle;

        /// <summary>
        /// Ô của ký hiệu hướng nhìn (0 trên, 1 phải, 2 dưới, 3 trái) dưới con trỏ <paramref name="point"/> — theo hướng từ tâm ký hiệu, ký hiệu xoay <paramref name="rotation"/>
        /// (Tab "đến mặt cắt", người dùng chốt 10/11). Con trỏ trùng tâm → −1.
        /// </summary>
        public static int SlotAt(Vector2 center, double rotation, Vector2 point)
        {
            Vector2 d = point - center;
            return d.Length <= Tolerance.Length ? -1 : SlotOf(Math.Atan2(d.Y, d.X), rotation);
        }

        /// <summary>Ô (0 trên, 1 phải, 2 dưới, 3 trái) gần hướng nhìn <paramref name="look"/> nhất, trong khung phòng phương <paramref name="axis"/>.</summary>
        public static int SlotOf(double look, double axis)
        {
            int best = 0;
            double bestGap = double.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                double gap = Math.Abs(Math.IEEERemainder(look - axis - SlotAngles[i], 2 * Math.PI));
                if (gap < bestGap)
                {
                    bestGap = gap;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>
        /// Mặt cắt của bộ (bật hay tắt) xếp vào 4 ô theo hướng nhìn (toạ độ thật = <c>LookAngle + lookOffset</c>); hai mặt cắt cùng ô → giữ mặt cắt đầu. Ô trống = null.
        /// </summary>
        public static RoomDeployElevation?[] Slots(IEnumerable<RoomDeployElevation>? elevations, double lookOffset, double axis)
        {
            var slots = new RoomDeployElevation?[4];
            foreach (RoomDeployElevation e in (elevations ?? Enumerable.Empty<RoomDeployElevation>()).Where(e => e != null && !string.IsNullOrEmpty(e.Name)))
            {
                int slot = SlotOf(e.LookAngle + lookOffset, axis);
                slots[slot] ??= e;
            }

            return slots;
        }

        /// <summary>4 ô theo tên mặt cắt đã ghi lần vẽ trước (<see cref="DeployMarkup.LastSlots"/>) — để đọc chữ người dùng sửa trước khi dựng lại hình.</summary>
        public static RoomDeployElevation?[] SlotsByName(IReadOnlyList<string>? lastSlots, IEnumerable<RoomDeployElevation>? elevations)
        {
            List<RoomDeployElevation> list = (elevations ?? Enumerable.Empty<RoomDeployElevation>()).Where(e => e != null).ToList();
            var slots = new RoomDeployElevation?[4];
            for (int i = 0; i < 4 && i < (lastSlots?.Count ?? 0); i++)
            {
                string name = lastSlots![i] ?? string.Empty;
                slots[i] = name.Length == 0 ? null : list.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.Ordinal));
            }

            return slots;
        }

        /// <summary>Chữ 4 ô: tên mặt cắt ĐANG BẬT, ô tắt / trống → rỗng (người dùng chốt 08/11 — tắt mặt cắt thì ô để trống, hình giữ nguyên).</summary>
        public static string[] SlotTexts(RoomDeployElevation?[] slots) =>
            (slots ?? new RoomDeployElevation?[4]).Select(e => e != null && e.Enabled ? e.Name : string.Empty).ToArray();

        /// <summary>
        /// Chữ người dùng sửa trên 4 ô ký hiệu hướng nhìn (EATTEDIT; null = không đọc được) → ĐỔI TÊN mặt cắt của ô đó (hai chiều, không ghi đè im lặng). Bỏ qua ô trống / ô của
        /// mặt cắt đang tắt / chữ trùng tên mặt cắt đang BẬT khác (đổi chỗ hai chữ A ↔ B cùng lúc thì được). Tên của một mặt cắt đang tắt → lấy được, mặt cắt tắt nhận tên cũ.
        /// true = có đổi.
        /// </summary>
        public static bool AdoptElevationNames(RoomDeployElevation?[] slots, IEnumerable<RoomDeployElevation>? all, IReadOnlyList<string?> values)
        {
            List<RoomDeployElevation> list = (all ?? Enumerable.Empty<RoomDeployElevation>()).Where(e => e != null).ToList();
            var wanted = new List<(RoomDeployElevation Target, string Name)>();
            for (int i = 0; i < 4 && i < (slots?.Length ?? 0) && i < (values?.Count ?? 0); i++)
            {
                RoomDeployElevation? target = slots![i];
                string name = (values![i] ?? string.Empty).Trim();
                if (target != null && target.Enabled && name.Length > 0 && !string.Equals(name, target.Name, StringComparison.Ordinal)
                    && wanted.All(w => !ReferenceEquals(w.Target, target)))
                {
                    wanted.Add((target, name));
                }
            }

            // Trùng tên (sau khi đổi) với mặt cắt đang bật khác → bỏ chữ đó; bỏ một chữ có thể làm chữ khác thành trùng → xét lại. Ô trước được ưu tiên.
            string After(RoomDeployElevation e) => wanted.Where(w => ReferenceEquals(w.Target, e)).Select(w => w.Name).FirstOrDefault() ?? e.Name;
            for (int i = wanted.Count - 1; i >= 0; i--)
            {
                (RoomDeployElevation target, string name) = wanted[i];
                if (list.Any(e => !ReferenceEquals(e, target) && e.Enabled && string.Equals(After(e), name, StringComparison.OrdinalIgnoreCase)))
                {
                    wanted.RemoveAt(i);
                    i = wanted.Count;
                }
            }

            if (wanted.Count == 0)
            {
                return false;
            }

            List<string> before = list.Select(e => e.Name).ToList();
            foreach ((RoomDeployElevation target, string name) in wanted)
            {
                target.Name = name;
            }

            List<string> names = DeployPanelEdits.SwapTakenNames(before, list.Select(e => (e.Name, e.Enabled)).ToList());
            for (int i = 0; i < list.Count; i++)
            {
                list[i].Name = names[i];
            }

            return true;
        }

        /// <summary>Kiểu chung (lần trước, nhớ trên máy) → một bộ MỚI. Bộ đặt riêng (<see cref="DeployMarkup.Custom"/>) giữ cách / bo / ẩn của nó.</summary>
        public static void ApplyStyle(DeployMarkup markup, DeployMarkupStyle style)
        {
            if (markup is null || style is null)
            {
                return;
            }

            if (!markup.Custom)
            {
                markup.OffsetPaper = style.OffsetPaper;
                markup.RadiusPaper = style.RadiusPaper;
                markup.Line = (style.Line ?? new DeployLineStyle()).Clone();
            }

            markup.ElevSymbol = style.ElevSymbol ?? string.Empty;
            markup.CalloutSymbol = style.CalloutSymbol ?? string.Empty;
            if (markup.ElevItem != null && !string.Equals(markup.ElevItem.Block, markup.ElevSymbol, StringComparison.OrdinalIgnoreCase))
            {
                markup.ElevItem = null; // đổi mẫu → bỏ bản sao cũ (bộ vẽ lấy lại từ thư viện)
            }

            if (markup.CalloutItem != null && !string.Equals(markup.CalloutItem.Block, markup.CalloutSymbol, StringComparison.OrdinalIgnoreCase))
            {
                markup.CalloutItem = null;
            }
        }

        /// <summary>
        /// Đổi mẫu ký hiệu của MỘT bộ (23/12 — bỏ nút gạt: sửa chỉ đổi ký hiệu đang chọn). <paramref name="inDrawing"/> = ký hiệu hướng nhìn trên mặt bằng trích đoạn; đổi ở mặt bằng gốc
        /// thì ký hiệu trên trích đoạn (nếu có — <paramref name="hasDrawing"/>) giữ mẫu đang thấy. <paramref name="spread"/> (nút "Áp cho N ký hiệu khác"): cả hai chỗ cùng mẫu mới.
        /// Trả true nếu có gì đổi.
        /// </summary>
        public static bool SetSymbol(DeployMarkup markup, string kind, string? block, bool inDrawing, bool hasDrawing, bool spread)
        {
            string next = block ?? string.Empty;
            if (kind != ElevId)
            {
                if (SameBlock(markup.CalloutSymbol, next))
                {
                    return false;
                }

                markup.CalloutSymbol = next;
                markup.CalloutItem = null; // bộ vẽ lấy lại bản sao từ thư viện
                return true;
            }

            string plan = markup.ElevSymbol;
            string drawing = markup.DrawingElevOwn ? markup.DrawingElevSymbol : plan;
            bool changePlan = (spread || !inDrawing) && !SameBlock(plan, next);
            bool changeDrawing = (spread || inDrawing) && !SameBlock(drawing, next);
            if (spread)
            {
                markup.DrawingElevOwn = false;
                markup.DrawingElevSymbol = string.Empty;
                markup.DrawingElevItem = null;
            }
            else if (inDrawing && changeDrawing)
            {
                markup.DrawingElevOwn = true;
                markup.DrawingElevSymbol = next;
                markup.DrawingElevItem = null;
            }
            else if (changePlan && hasDrawing && !markup.DrawingElevOwn)
            {
                markup.DrawingElevOwn = true;
                markup.DrawingElevSymbol = plan;
                markup.DrawingElevItem = markup.ElevItem?.Clone();
            }

            if (changePlan)
            {
                markup.ElevSymbol = next;
                markup.ElevItem = null;
            }

            return changePlan || changeDrawing;
        }

        private static bool SameBlock(string? a, string? b) => string.Equals(a ?? string.Empty, b ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Mẫu tự vẽ dùng để vẽ: bản sao trong bản vẽ (<see cref="DeployMarkup.ElevItem"/>) nếu đúng block; không → lấy từ thư viện trên máy rồi GHI bản sao vào bộ (lần sau máy khác
        /// / đối tác vẫn vẽ đúng). Mẫu của tool → null.
        /// </summary>
        public static DeploySymbolItem? ResolveItem(DeployMarkup markup, string kind, DeploySymbolLibraryData? library)
        {
            bool elevation = kind == DeploySymbolKinds.Elevation;
            string block = elevation ? markup.ElevSymbol : markup.CalloutSymbol;
            if (string.IsNullOrEmpty(block))
            {
                return null;
            }

            DeploySymbolItem? stored = elevation ? markup.ElevItem : markup.CalloutItem;
            if (stored != null && string.Equals(stored.Block, block, StringComparison.OrdinalIgnoreCase))
            {
                return stored;
            }

            DeploySymbolItem? found = DeploySymbolRules.Find(library, kind, block)?.Clone();
            if (elevation)
            {
                markup.ElevItem = found;
            }
            else
            {
                markup.CalloutItem = found;
            }

            return found;
        }

        /// <summary>Kiểu của một bộ (để nạp mini panel / làm kiểu chung mới).</summary>
        public static DeployMarkupStyle StyleOf(DeployMarkup markup) => new DeployMarkupStyle
        {
            OffsetPaper = markup.OffsetPaper,
            RadiusPaper = markup.RadiusPaper,
            Line = markup.Line.Clone(),
            ElevSymbol = markup.ElevSymbol,
            CalloutSymbol = markup.CalloutSymbol,
        };

        /// <summary>Đánh số lại trích đoạn 1, 2, 3… theo số cũ (thứ tự tạo), bỏ số sửa tay.</summary>
        public static void Renumber(IEnumerable<DeployMarkup> markups)
        {
            int n = 1;
            foreach (DeployMarkup markup in (markups ?? Enumerable.Empty<DeployMarkup>()).Where(m => m != null).OrderBy(m => m.Number <= 0 ? int.MaxValue : m.Number).ToList())
            {
                markup.Number = n++;
                markup.DetailText = string.Empty;
            }
        }

        /// <summary>
        /// Ký hiệu trích đoạn ở <paramref name="at"/> với chữ <paramref name="detail"/> / <paramref name="sheet"/> (null = không đọc được): dời → giữ chỗ; chữ khác lần vẽ trước →
        /// thành chữ sửa tay (⟳ không đè). true = có đổi.
        /// </summary>
        public static bool AdoptCallout(DeployMarkup markup, Vector2 at, string? detail, string? sheet, string? title = null)
        {
            if (!markup.Drawn)
            {
                return false;
            }

            bool changed = false;
            if (at.DistanceTo(markup.Callout) > MoveTolerance)
            {
                markup.CalloutPinned = true;
                markup.CalloutX = at.X;
                markup.CalloutY = at.Y;
                changed = true;
            }

            if (detail != null && !string.Equals(detail.Trim(), markup.LastDetail, StringComparison.Ordinal))
            {
                markup.DetailText = detail.Trim();
                changed = true;
            }

            if (sheet != null && !string.Equals(sheet.Trim(), markup.LastSheet, StringComparison.Ordinal))
            {
                markup.SheetText = sheet.Trim();
                changed = true;
            }

            if (title != null && !string.Equals(title.Trim(), markup.LastTitle, StringComparison.Ordinal))
            {
                markup.TitleText = title.Trim();
                changed = true;
            }

            return changed;
        }

        /// <summary>Dựng nét đứt + ký hiệu hướng nhìn + trích đoạn + leader. Ghi lại chỗ / chữ đã vẽ vào <paramref name="markup"/>.</summary>
        public static DeployMarkupDrawing Build(DeployMarkupInput input, DeployMarkup markup)
        {
            if (input is null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (markup is null)
            {
                throw new ArgumentNullException(nameof(markup));
            }

            var result = new DeployMarkupDrawing();
            List<Vector2> room = CounterClockwise(input.Room);
            if (room.Count < 3)
            {
                return result;
            }

            double t = input.TextHeight > 0 ? input.TextHeight : 125;
            double scale = input.Scale > 0 ? input.Scale : 50;
            RoomViewDrawing view = result.View;

            // 1. Nét đứt ôm theo hình phòng, ngoài mặt tường, bo góc — số theo mm giấy × tỷ lệ (người dùng chốt 08/11).
            List<Vector2> outline = BoundaryOutline(room, input.WallMargin, markup.OffsetPaper * scale, input.WallFaces);
            DeployPolyline box = Rounded(outline, markup.RadiusPaper * scale);
            List<Vector2> boxPath = Flatten(box, scale * 0.05); // leader chạm đúng nét đứt ĐÃ BO (lỗi 10/11: chấm rơi vào góc nhọn ngoài cung bo)
            if (!markup.BoxHidden)
            {
                box.Kind = DeployStroke.Frame;
                box.Width = markup.Line.Width(scale);
                box.Line = markup.Line.Clone();
                box.Source = new DeploySource(SourceKind, BoxId);
                view.Polylines.Add(box);
            }

            // 2. Ký hiệu hướng nhìn cạnh tag (né tag + vật cản), chỗ người dùng đã dời thì giữ.
            var obstacles = new List<IReadOnlyList<Vector2>>(input.Obstacles);
            obstacles.Add(TagBox(input, t));
            string[] slots = Normalize(input.ElevSlots);
            if (slots.Any(s => s.Length > 0))
            {
                double size = ElevationSize(input, scale);
                Vector2 at = markup.ElevPinned
                    ? markup.Elev
                    : LabelPlacement.Find(room, size, size, obstacles, input.TagAt - new Vector2(0, (TagHeight(input, t) / 2) + (size / 2) + (t * 0.5)));
                view.Symbols.Add(input.ElevItem is DeploySymbolItem item
                    ? CustomSymbol(DeploySymbolKinds.Elevation, ElevId, at, item, slots, scale, input.AxisAngle)
                    : ElevationSymbol(at, slots, scale, input.AxisAngle));
                obstacles.Add(Square(at, size));
                result.Elev = at;
                result.HasElev = true;
                markup.ElevX = at.X;
                markup.ElevY = at.Y;
            }

            // 3. Ký hiệu trích đoạn ngoài góc nét đứt + leader gãy một lần, chấm tròn trên nét đứt. Mẫu của tool: leader bắt đầu ở vòng trong, né vật cản theo vòng ngoài.
            //    Mẫu của tool có tên chi tiết trên vai leader (V4c): vai ngang dài theo chữ, chữ nằm phía nét đứt.
            double rc = input.CalloutItem is DeploySymbolItem calloutItem ? Math.Max(t, calloutItem.Radius * ItemScale(calloutItem, scale)) : CalloutRadius * scale;
            double reach = input.CalloutItem is null ? CalloutOuterRadius * scale : rc;
            Vector2 callout = markup.CalloutPinned ? markup.Callout : CalloutPlace(outline, reach, obstacles);
            result.Detail = DetailOf(markup);
            result.Sheet = SheetOf(markup, input.AutoSheet);
            result.Title = input.CalloutItem is null ? TitleOf(markup, input.AutoTitle) : string.Empty;
            int side = LeaderSide(callout, boxPath);
            double shoulder = input.CalloutItem is null ? ShoulderPaper(result.Title) * scale : rc;
            view.Symbols.Add(input.CalloutItem is DeploySymbolItem custom
                ? CustomSymbol(DeploySymbolKinds.Callout, CalloutId, callout, custom, new[] { result.Detail, result.Sheet }, scale, 0)
                : CalloutSymbol(callout, result.Detail, result.Sheet, scale, result.Title, side));
            List<Vector2> leader = LeaderPoints(callout, rc, boxPath, shoulder);
            if (leader.Count >= 2)
            {
                view.Leaders.Add(new DeployLeader(leader, LeaderDotPaper, new DeploySource(SourceKind, CalloutId)));
            }

            result.Callout = callout;
            markup.CalloutX = callout.X;
            markup.CalloutY = callout.Y;
            markup.LastDetail = result.Detail;
            markup.LastSheet = result.Sheet;
            markup.LastTitle = result.Title;
            markup.Drawn = true;
            return result;
        }

        /// <summary>
        /// Đường bao ôm hình phòng (góc nhọn): biên thông thủy <paramref name="room"/> nới ra mặt ngoài tường (<paramref name="wallMargin"/>) + <paramref name="offset"/>
        /// (đơn vị bản vẽ). Dùng chung cho nét đứt mặt bằng gốc và đường bao cắt mặt bằng triển khai (ADR-0022 B4).
        /// </summary>
        /// <param name="faces">Mặt tường quanh phòng (27/11): có → mỗi cạnh nới tới mặt ngoài hoàn thiện của ĐÚNG tường giáp cạnh đó (<see cref="DeployWallFaces"/>) rồi
        /// + <paramref name="offset"/>; null / rỗng → mọi cạnh nới <paramref name="wallMargin"/> như trước.</param>
        public static List<Vector2> BoundaryOutline(IReadOnlyList<Vector2> room, double wallMargin, double offset, DeployWallFaces? faces = null)
        {
            List<Vector2> ccw = CounterClockwise(room);
            if (faces != null && !faces.IsEmpty && ccw.Count >= 3)
            {
                double gap = Math.Max(0, offset);
                List<Vector2> outline = Tidy(Straighten(OffsetEdges(ccw, faces.Margins(ccw).Select(m => m + gap).ToList())));
                return Cover(outline, faces.AdjacentBlocks(ccw), gap); // cột giáp phòng nằm trọn trong đường bao (06/12)
            }

            double distance = Math.Max(0, wallMargin) + Math.Max(0, offset);
            return distance > Tolerance.Length && ccw.Count >= 3 ? Tidy(Straighten(Polyline2.Offset(ccw, true, -distance, distance * 4))) : ccw;
        }

        /// <summary>Sai số dọn đường bao (mm bản vẽ): đỉnh cách đỉnh trước / lệch khỏi đường nối hai đỉnh kề không quá số này thì bỏ.</summary>
        public const double OutlineTolerance = 1;

        /// <summary>
        /// Dọn đường bao kín: bỏ đỉnh gần như trùng đỉnh trước và đỉnh gần như thẳng hàng (lệch ≤ <paramref name="tolerance"/>) — tường đo lệch vài phần nghìn mm sau khi nới / nắn
        /// để lại cạnh 0,0014 mm; XCLIP (SpatialFilter) từ chối → mặt bằng triển khai trên xref thiếu bản chèn "InvalidInput" (file thử ABC_HOUSE, phòng chữ L 50 m², 04/12).
        /// </summary>
        public static List<Vector2> Tidy(IReadOnlyList<Vector2> polygon, double tolerance = OutlineTolerance)
        {
            List<Vector2> list = (polygon ?? Array.Empty<Vector2>()).ToList();
            bool changed = true;
            while (changed && list.Count > 3)
            {
                changed = false;
                for (int i = 0; i < list.Count && list.Count > 3; i++)
                {
                    int n = list.Count;
                    Vector2 prev = list[(i - 1 + n) % n], cur = list[i], next = list[(i + 1) % n];
                    Vector2 chord = next - prev;
                    double length = chord.Length;
                    bool duplicate = cur.DistanceTo(prev) <= tolerance;
                    bool straight = length > tolerance && Math.Abs((cur - prev).Cross(chord)) / length <= tolerance
                        && (cur - prev).Dot(chord) > 0 && (next - cur).Dot(chord) > 0;
                    // Nếp gập ngược (đi tới rồi quay lại trên cùng một đường — 06/12: cột nhô vào phòng giữa tường, mặt ngoài phẳng mặt tường, hai cạnh bên hốc cột nới chéo qua
                    // nhau): đỉnh mũi không có diện tích → bỏ; để lại là ba nét trùng nhau + XCLIP tự đè.
                    Vector2 come = cur - prev, go = next - cur;
                    bool spike = come.Length > tolerance && go.Length > tolerance && come.Dot(go) < 0
                        && Math.Abs(come.Cross(go)) / Math.Max(come.Length, go.Length) <= tolerance;
                    if (duplicate || straight || spike)
                    {
                        list.RemoveAt(i);
                        changed = true;
                        i--;
                    }
                }
            }

            return list;
        }

        /// <summary>Bậc nhỏ hơn số này (mm) trên đường bao bị nắn thẳng ra ngoài (27/11).</summary>
        public const double OutlineJog = 500;

        /// <summary>
        /// Khe hẹp thọc vào trong phòng (cột / đầu tường nhô vào phòng — sau khi nới mỗi cạnh ra mặt ngoài, khe quanh vật nhô còn hẹp mà sâu) rộng không quá số này (mm) thì lấp:
        /// đường bao chạy thẳng qua miệng khe (người dùng 04/12, KIMTON phòng có cột 900 × 300 nhô vào: "ngón" viền dài 1 m đâm vào cột).
        /// </summary>
        public const double OutlinePocket = 600;

        /// <summary>Cạnh lệch khỏi phương chính không quá số này (độ) được kéo thẳng (27/11 — tường ngoài xiên nhẹ).</summary>
        public const double OutlineSlantDegrees = 10;

        /// <summary>
        /// Nắn đường bao (người dùng 27/11, kèm ảnh: "nét bao đang bị gấp khúc… tool nên tự động dời nét bao ra thêm để bao trọn hết các tường bên ngoài"): đa giác ngược chiều kim
        /// → (1) hai cạnh liền gần cùng phương (lệch ≤ <see cref="OutlineSlantDegrees"/>) thành MỘT cạnh song song cạnh dài hơn, dời ra tới đỉnh xa nhất (04/12); (2) bậc ngắn
        /// (&lt; <see cref="OutlineJog"/>) giữa hai cạnh song song cùng chiều → đẩy cạnh phía trong ra ngang cạnh phía ngoài. Không bao giờ thu đường bao vào trong.
        /// </summary>
        public static List<Vector2> Straighten(IReadOnlyList<Vector2> outline)
        {
            List<Vector2> pts = Components.RegionFinder.Simplify(CounterClockwise(outline));
            if (pts.Count < 4)
            {
                return pts;
            }

            List<Vector2> original = pts.ToList();

            double slantLimit = OutlineSlantDegrees * Math.PI / 180;
            for (int guard = 0; guard < 200; guard++)
            {
                bool changed = false;
                int n = pts.Count;
                for (int i = 0; i < n && !changed; i++)
                {
                    Vector2 a = pts[i], b = pts[(i + 1) % n];
                    Vector2 d = b - a;
                    if (d.Length < Tolerance.Length)
                    {
                        continue;
                    }

                    // (0) khe hẹp thọc vào phòng: a → b vào trong, b → c đáy khe (≤ OutlinePocket), c → d ra ngoài ngược chiều a → b, hai đỉnh đáy b, c lõm → bỏ b, c (đường bao đi
                    // thẳng a → d qua miệng khe). Chỉ lấp (đường bao rộng ra), không bao giờ thu vào.
                    if (n > 4)
                    {
                        Vector2 c0 = pts[(i + 2) % n], d0 = pts[(i + 3) % n];
                        Vector2 bottom = c0 - b, back = d0 - c0;
                        if (bottom.Length <= OutlinePocket && bottom.Length >= Tolerance.Length && back.Length >= Tolerance.Length
                            && d.Normalized().Dot(back.Normalized()) < -0.98 && d.Cross(bottom) < 0 && bottom.Cross(back) < 0
                            && a.DistanceTo(d0) <= OutlinePocket + Math.Abs(d.Length - back.Length))
                        {
                            int ib = (i + 1) % n, ic = (i + 2) % n;
                            pts.RemoveAt(Math.Max(ib, ic));
                            pts.RemoveAt(Math.Min(ib, ic));
                            changed = true;
                            continue;
                        }
                    }

                    // (1) hai cạnh liền gần cùng phương (lệch ≤ OutlineSlantDegrees, kể cả bậc đã nắn ở (2) nối vào tường xiên) → MỘT nét thẳng SONG SONG cạnh dài hơn (= tường), dời
                    // ra tới đỉnh xa nhất (người dùng 04/12, ảnh P2: "đường bao là nét thẳng sạch điểm, tự động tính toán song song với tường" — trước: kéo cạnh xiên về phương chính,
                    // còn gãy khúc ngang + xiên).
                    {
                        Vector2 c = pts[(i + 2) % n];
                        Vector2 e = c - b;
                        double angle = Math.Acos(Math.Max(-1, Math.Min(1, d.Normalized().Dot(e.Length < Tolerance.Length ? d.Normalized() : e.Normalized()))));
                        if (e.Length >= Tolerance.Length && angle > 1e-6 && angle <= slantLimit)
                        {
                            Vector2 dir = (d.Length >= e.Length ? d : e).Normalized();
                            var normal = new Vector2(dir.Y, -dir.X); // ngoài = bên phải (ngược chiều kim)
                            double offset = Math.Max(a.Dot(normal), Math.Max(b.Dot(normal), c.Dot(normal)));
                            Vector2 prev = pts[(i - 1 + n) % n], next = pts[(i + 3) % n];
                            if (n > 4 && OnLine(prev, a, normal, offset) is Vector2 na && OnLine(next, c, normal, offset) is Vector2 nc)
                            {
                                pts[i] = na;
                                pts[(i + 2) % n] = nc;
                                pts.RemoveAt((i + 1) % n);
                                changed = true;
                                continue;
                            }
                        }
                    }

                    // (2) bậc ngắn giữa hai cạnh song song cùng chiều → đẩy cạnh trong ra.
                    if (d.Length >= OutlineJog)
                    {
                        continue;
                    }

                    int ip = (i - 1 + n) % n, inx = (i + 1) % n;
                    Vector2 pa = pts[ip], pb = pts[i], na2 = pts[inx], nb2 = pts[(i + 2) % n];
                    Vector2 up = pb - pa, un = nb2 - na2;
                    if (up.Length < Tolerance.Length || un.Length < Tolerance.Length || up.Normalized().Dot(un.Normalized()) < 0.999)
                    {
                        continue;
                    }

                    Vector2 u = up.Normalized();
                    var nrm = new Vector2(u.Y, -u.X);
                    double op = pb.Dot(nrm), on = na2.Dot(nrm);
                    if (Math.Abs(op - on) < Tolerance.Length)
                    {
                        continue;
                    }

                    if (op < on)
                    {
                        Vector2 shift = nrm * (on - op);
                        pts[ip] = pa + shift;
                        pts[i] = pb + shift;
                    }
                    else
                    {
                        Vector2 shift = nrm * (op - on);
                        pts[inx] = na2 + shift;
                        pts[(i + 2) % n] = nb2 + shift;
                    }

                    changed = true;
                }

                if (!changed)
                {
                    break;
                }

                pts = Components.RegionFinder.Simplify(Polyline2.RemoveLoops(pts));
                if (pts.Count < 4)
                {
                    break;
                }
            }

            // Chặn an toàn: nắn chỉ được đẩy ra một chút — vượt khung bao ban đầu quá một bậc → giữ đường bao chưa nắn.
            double reach = OutlineJog + 1000;
            bool inside(Vector2 p) => p.X >= original.Min(q => q.X) - reach && p.X <= original.Max(q => q.X) + reach
                && p.Y >= original.Min(q => q.Y) - reach && p.Y <= original.Max(q => q.Y) + reach;
            return pts.Count >= 3 && pts.All(inside) ? pts : original;
        }

        /// <summary>
        /// Bảo đảm cuối của đường bao (người dùng 06/12, ảnh KIMTON P4 "sửa lỗi viền bao" — lần sửa thứ hai về cột, sau "ngón viền" 04/12 → sửa mọi ca một lần): mọi đỉnh của
        /// các khối giáp phòng <paramref name="blocks"/> (cột, tường vùng tự do — <see cref="DeployWallFaces.AdjacentBlocks"/>) phải nằm TRONG đường bao và cách nó ít nhất
        /// <paramref name="clearance"/> (trừ <see cref="DeployWallFaces.BlockStep"/>). Đỉnh nào thiếu → cạnh gần nó nhất dời SONG SONG ra ngoài vừa đủ (cả cạnh — nét thẳng
        /// sạch điểm, không bướu), rồi nắn lại. Chỉ nới ra, không bao giờ thu vào; kết quả hỏng (tự cắt, vượt xa khung ban đầu) → giữ đường bao đưa vào.
        /// </summary>
        public static List<Vector2> Cover(IReadOnlyList<Vector2> outline, IEnumerable<IReadOnlyList<Vector2>>? blocks, double clearance)
        {
            List<Vector2> original = (outline ?? Array.Empty<Vector2>()).ToList();
            List<Vector2> targets = (blocks ?? Enumerable.Empty<IReadOnlyList<Vector2>>()).Where(b => b != null).SelectMany(b => b).ToList();
            if (original.Count < 3 || targets.Count == 0)
            {
                return original;
            }

            List<Vector2> pts = CounterClockwise(original);
            double slack = DeployWallFaces.BlockStep;
            double gap = Math.Max(0, clearance);
            double pushed = 0;
            for (int guard = 0; guard < (2 * targets.Count) + 8; guard++)
            {
                int n = pts.Count;
                int edge = -1;
                double push = 0;
                foreach (Vector2 v in targets)
                {
                    double nearest = double.MaxValue;
                    for (int i = 0; i < n; i++)
                    {
                        nearest = Math.Min(nearest, new Segment2(pts[i], pts[(i + 1) % n]).DistanceTo(v));
                    }

                    double signed = PolygonClip.Contains(pts, v) ? nearest : -nearest;
                    if (gap - signed <= slack)
                    {
                        continue;
                    }

                    // Cạnh gần nhất (đỉnh nằm chéo ngoài một góc → hai cạnh cùng gần: lấy cạnh phải dời nhiều hơn; cạnh kia tới lượt ở vòng sau).
                    for (int i = 0; i < n; i++)
                    {
                        Vector2 a = pts[i], b = pts[(i + 1) % n];
                        if (a.DistanceTo(b) < Tolerance.Length || new Segment2(a, b).DistanceTo(v) > nearest + 1e-6)
                        {
                            continue;
                        }

                        Vector2 dir = (b - a).Normalized();
                        double need = (v - a).Dot(new Vector2(dir.Y, -dir.X)) + gap;
                        if (need > slack && need > push && need <= DeployWallFaces.MaxBlockDepth + gap) // xa quá = không phải cột giáp phòng → không kéo viền theo
                        {
                            push = need;
                            edge = i;
                        }
                    }
                }

                if (edge < 0)
                {
                    break;
                }

                pts = Components.RegionFinder.Simplify(Polyline2.RemoveLoops(PushEdge(pts, edge, push)));
                pushed += push;
                if (pts.Count < 3)
                {
                    return original;
                }
            }

            if (pushed <= 0)
            {
                return original;
            }

            List<Vector2> result = Tidy(Straighten(pts));
            double reach = Math.Min(pushed, 4 * (DeployWallFaces.MaxBlockDepth + gap)) + OutlineJog;
            double minX = original.Min(p => p.X) - reach, maxX = original.Max(p => p.X) + reach, minY = original.Min(p => p.Y) - reach, maxY = original.Max(p => p.Y) + reach;
            bool sane = result.Count >= 3 && result.All(p => p.X >= minX && p.X <= maxX && p.Y >= minY && p.Y <= maxY)
                && Math.Abs(Polyline2.SignedArea(result)) >= Math.Abs(Polyline2.SignedArea(original)) - 1 // chỉ nới
                && original.All(p => PolygonClip.Contains(result, p) || Enumerable.Range(0, result.Count).Any(i => new Segment2(result[i], result[(i + 1) % result.Count]).DistanceTo(p) <= OutlineTolerance));
            return sane ? result : original;
        }

        /// <summary>Dời cạnh <paramref name="index"/> (đỉnh index → index + 1) của đa giác ngược chiều kim ra ngoài <paramref name="delta"/>, song song chính nó: hai đầu trượt theo cạnh kề; cạnh kề gần song song → bậc vuông.</summary>
        private static List<Vector2> PushEdge(IReadOnlyList<Vector2> ccw, int index, double delta)
        {
            int n = ccw.Count;
            Vector2 a = ccw[index], b = ccw[(index + 1) % n];
            Vector2 dir = (b - a).Normalized();
            var normal = new Vector2(dir.Y, -dir.X);
            double offset = a.Dot(normal) + delta;
            Vector2 prev = ccw[(index - 1 + n) % n], next = ccw[(index + 2) % n];
            Vector2? na = n > 3 ? OnLine(prev, a, normal, offset) : null, nb = n > 3 ? OnLine(next, b, normal, offset) : null;
            var result = new List<Vector2>(n + 2);
            for (int i = 0; i < n; i++)
            {
                if (i == index)
                {
                    if (na is null)
                    {
                        result.Add(a);
                    }

                    result.Add(na ?? (a + (normal * delta)));
                }
                else if (i == (index + 1) % n)
                {
                    result.Add(nb ?? (b + (normal * delta)));
                    if (nb is null)
                    {
                        result.Add(b);
                    }
                }
                else
                {
                    result.Add(ccw[i]);
                }
            }

            return result;
        }

        /// <summary>Giao đường thẳng qua <paramref name="from"/>→<paramref name="at"/> với đường { p · normal = offset }; song song → null.</summary>
        private static Vector2? OnLine(Vector2 from, Vector2 at, Vector2 normal, double offset)
        {
            Vector2 d = at - from;
            double den = d.Dot(normal);
            if (d.Length < Tolerance.Length || Math.Abs(den) < 0.5 * d.Length)
            {
                return null; // cạnh kề gần song song đường mới (lệch &lt; 30°) → giao điểm văng xa (thử nền đối tác 27/11: viền dài hàng chục km)
            }

            double t = (offset - from.Dot(normal)) / den;
            return from + (d * t);
        }

        /// <summary>
        /// Nới từng cạnh của đa giác ngược chiều kim ra ngoài một khoảng riêng <paramref name="distances"/>[i] (cạnh i = đỉnh i → i + 1); hai cạnh liền thẳng hàng khác khoảng →
        /// bậc vuông; góc quá nhọn → vát (không mũi dài).
        /// </summary>
        public static List<Vector2> OffsetEdges(IReadOnlyList<Vector2> ccw, IReadOnlyList<double> distances)
        {
            int count = ccw.Count;
            var result = new List<Vector2>();
            if (count < 3 || distances.Count != count)
            {
                return ccw.ToList();
            }

            Vector2 Normal(int i)
            {
                Vector2 u = (ccw[(i + 1) % count] - ccw[i]).Normalized();
                return new Vector2(u.Y, -u.X);
            }

            double limit = 4 * Math.Max(1, distances.Max());
            for (int i = 0; i < count; i++)
            {
                int prev = (i + count - 1) % count;
                Vector2 p = ccw[i];
                Vector2 np = Normal(prev), ni = Normal(i);
                Vector2 a = p + (np * distances[prev]), b = p + (ni * distances[i]);
                Vector2 up = (ccw[i] - ccw[prev]).Normalized(), ui = (ccw[(i + 1) % count] - ccw[i]).Normalized();
                double cross = up.Cross(ui);
                if (Math.Abs(cross) < 1e-9)
                {
                    result.Add(a);
                    if (a.DistanceTo(b) > Tolerance.Length)
                    {
                        result.Add(b); // cạnh thẳng hàng, tường hai bên dày khác nhau → bậc
                    }

                    continue;
                }

                double s = (b - a).Cross(ui) / cross;
                Vector2 corner = a + (up * s);
                if (corner.DistanceTo(p) > limit)
                {
                    result.Add(a);
                    result.Add(b);
                }
                else
                {
                    result.Add(corner);
                }
            }

            return Polyline2.RemoveLoops(result); // cạnh ngắn (gờ cột) nới xa bị lật → nút thắt, XCLIP từ chối (thử nền đối tác 27/11)
        }

        /// <summary>Đường bao bo góc (<see cref="BoundaryOutline"/> + <see cref="Rounded"/>) — toạ độ như <paramref name="room"/>.</summary>
        public static DeployPolyline Boundary(IReadOnlyList<Vector2> room, double wallMargin, double offset, double radius, DeployWallFaces? faces = null) =>
            Rounded(BoundaryOutline(room, wallMargin, offset, faces), Math.Max(0, radius));

        /// <summary>Polyline có cung → các điểm (cung chia dây cung lệch không quá <paramref name="sagitta"/>) — để tìm điểm gần nhất trên nét bo góc.</summary>
        public static List<Vector2> Flatten(DeployPolyline polyline, double sagitta)
        {
            var result = new List<Vector2>();
            int n = polyline?.Points.Count ?? 0;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = polyline!.Points[i];
                result.Add(a);
                if (!polyline.Closed && i == n - 1)
                {
                    break;
                }

                Vector2 b = polyline.Points[(i + 1) % n];
                double bulge = i < polyline.Bulges.Count ? polyline.Bulges[i] : 0;
                if (Math.Abs(bulge) < 1e-9 || a.DistanceTo(b) <= Tolerance.Length)
                {
                    continue;
                }

                List<Vector2> arc = Grids.GridCurves.FromBulge(a, b, bulge).Tessellate(sagitta).ToList();
                if (bulge < 0)
                {
                    arc.Reverse(); // cung luôn quét ngược chiều kim đồng hồ → bulge âm đi từ b về a
                }

                result.AddRange(arc.Skip(1).Take(arc.Count - 2));
            }

            return result;
        }

        /// <summary>
        /// Vai ngang của leader (mm giấy, tính từ mép vòng trong): có tên chi tiết → qua vòng ngoài + khe + bề rộng chữ ước + đuôi; không tên → bằng bán kính vòng trong.
        /// </summary>
        public static double ShoulderPaper(string? title)
        {
            string text = (title ?? string.Empty).Trim();
            return text.Length == 0
                ? CalloutRadius
                : (CalloutOuterRadius - CalloutRadius) + TitleGap + (text.Length * CalloutTitleHeight * TitleCharWidth) + TitleTail;
        }

        private static readonly Lazy<string> ElevBlock = new Lazy<string>(() => ElevationSymbol(Vector2.Zero, new string[4], 1, 0).BlockName);

        /// <summary>Hai bản mẫu trích đoạn: tên chi tiết bên trái / bên phải.</summary>
        private static readonly Lazy<string[]> CalloutBlocks = new Lazy<string[]>(() => new[]
        {
            CalloutSymbol(Vector2.Zero, string.Empty, string.Empty, 1, string.Empty, -1).BlockName,
            CalloutSymbol(Vector2.Zero, string.Empty, string.Empty, 1, string.Empty, 1).BlockName,
        });

        /// <summary>
        /// Ký hiệu mẫu của tool vẽ theo quy chuẩn cũ: block cùng tiền tố (TPA_TK_HUONG_ / TPA_TK_TRICH_) mà khác tên mẫu hiện tại (vd. trích đoạn trước 10/11) → ⟳ vẽ lại theo mẫu
        /// mới. Block người dùng tự vẽ (tên khác tiền tố) không tính.
        /// </summary>
        public static bool IsOutdatedBlock(string sourceId, string? blockName)
        {
            string name = TPArch.Core.Interop.ToolBlockNames.Canonical(blockName ?? string.Empty);
            (string prefix, string[] current) = sourceId == ElevId ? (DeploySymbolKinds.Prefix(DeploySymbolKinds.Elevation), new[] { ElevBlock.Value })
                : sourceId == CalloutId ? (DeploySymbolKinds.Prefix(DeploySymbolKinds.Callout), CalloutBlocks.Value)
                : (string.Empty, Array.Empty<string>());
            return prefix.Length > 0 && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && !current.Any(c => string.Equals(name, c, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Hệ số chèn block tự vẽ: vẽ ở tỷ lệ lúc chọn → bản vẽ tỷ lệ khác thì to / nhỏ theo.</summary>
        public static double ItemScale(DeploySymbolItem item, double scale) => item.CaptureScale > 0 && scale > 0 ? scale / item.CaptureScale : 1;

        private static double ElevationSize(DeployMarkupInput input, double scale) => ElevationSymbolSize(input.ElevItem, scale);

        /// <summary>Cỡ (cạnh ô vuông bao) ký hiệu hướng nhìn ở tỷ lệ <paramref name="scale"/>: mẫu của tool hoặc ký hiệu tự vẽ <paramref name="item"/>.</summary>
        public static double ElevationSymbolSize(DeploySymbolItem? item, double scale) =>
            item is DeploySymbolItem custom ? Math.Max(scale * 2.0, 2 * custom.Radius * ItemScale(custom, scale)) : 2 * DiamondHalf(scale);

        private static string[] Normalize(string[]? slots)
        {
            var result = new string[4];
            for (int i = 0; i < 4; i++)
            {
                result[i] = slots != null && i < slots.Length ? (slots[i] ?? string.Empty).Trim() : string.Empty;
            }

            return result;
        }

        /// <summary>
        /// Bo góc mọi đỉnh của đa giác kín bằng cung bán kính <paramref name="radius"/> (cạnh ngắn → bán kính tự nhỏ lại, không vượt nửa cạnh). Góc lồi và góc lõm đều bo
        /// (bulge âm ở góc lõm). Bán kính 0 → giữ góc nhọn.
        /// </summary>
        public static DeployPolyline Rounded(IReadOnlyList<Vector2> polygon, double radius)
        {
            var result = new DeployPolyline { Closed = true };
            int n = polygon?.Count ?? 0;
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = polygon![(i - 1 + n) % n];
                Vector2 cur = polygon[i];
                Vector2 next = polygon[(i + 1) % n];
                Vector2 toPrev = prev - cur;
                Vector2 toNext = next - cur;
                double lenPrev = toPrev.Length;
                double lenNext = toNext.Length;
                double turn = (cur - prev).Cross(next - cur);
                if (radius <= Tolerance.Length || lenPrev <= Tolerance.Length || lenNext <= Tolerance.Length || Math.Abs(turn) <= Tolerance.Length * Math.Max(lenPrev, lenNext))
                {
                    result.Points.Add(cur);
                    result.Bulges.Add(0);
                    continue;
                }

                Vector2 d1 = toPrev / lenPrev;
                Vector2 d2 = toNext / lenNext;
                double inner = Math.Acos(Math.Max(-1, Math.Min(1, d1.Dot(d2)))); // góc giữa hai cạnh tại đỉnh
                double tangent = radius / Math.Tan(inner / 2);
                tangent = Math.Min(tangent, Math.Min(lenPrev, lenNext) / 2);
                if (tangent <= Tolerance.Length)
                {
                    result.Points.Add(cur);
                    result.Bulges.Add(0);
                    continue;
                }

                double sweep = Math.PI - inner;
                double bulge = Math.Tan(sweep / 4) * Math.Sign(turn);
                result.Points.Add(cur + (d1 * tangent));
                result.Bulges.Add(bulge);
                result.Points.Add(cur + (d2 * tangent));
                result.Bulges.Add(0);
            }

            return result;
        }

        /// <summary>Bán kính vòng tròn ký hiệu hướng nhìn trong block 1:1 (mm giấy): 3,5 → đường kính 700 ở 1/100 (người dùng chốt 09/11, trước 650).</summary>
        public const double ElevationRadius = 3.5;

        /// <summary>Nửa đường chéo hình thoi (tâm → đỉnh) của ký hiệu hướng nhìn mẫu: R × √2 (1/100: 350 × √2 ≈ 494,97).</summary>
        public static double DiamondHalf(double scale) => ElevationRadius * scale * Math.Sqrt(2);

        /// <summary>
        /// Ký hiệu hướng nhìn mẫu của tool (quy chuẩn 09/11):
        /// - Block chuẩn 1:1 (mm giấy): đường kính vòng tròn = 7 (R = <see cref="ElevationRadius"/>), chữ cao = 2.
        /// - Khi chèn vào bản vẽ: BlockReference có Scale X/Y/Z = scale (ví dụ tỷ lệ 1/100 thì Scale = 100 -> đường kính thật 700, chữ cao thật 200).
        /// - Font: Arial, Width factor: 0.8, Justification: Center.
        /// - HÌNH THOI 4 đỉnh chỉ 4 hướng, vòng tròn nội tiếp, hai đường chéo chia 4 ô (trên / phải / dưới / trái),
        ///   phần giữa hình thoi và vòng tròn tô xám đậm; mỗi ô một thuộc tính HUONG1…4 — tên mặt cắt đang bật, ô tắt để trống. Xoay theo phương phòng.
        /// </summary>
        public static DeploySymbol ElevationSymbol(Vector2 at, IReadOnlyList<string> slots, double scale, double rotation)
        {
            var symbol = new DeploySymbol(DeploySymbolKinds.Elevation, at)
            {
                Source = new DeploySource(SourceKind, ElevId),
                Rotation = rotation,
                Scale = scale > 0 ? scale : 100,
            };

            // Kích thước chuẩn trong block (tỷ lệ 1:1, mm giấy): R = 3.5 (D = 7) -> nhân scale ra đúng kích thước thật (D = 700 tại 1/100)
            const double r = ElevationRadius;
            const double d = r * 1.4142135623730951; // R * sqrt(2) ≈ 4.950
            var diamond = new List<Vector2> { new Vector2(0, d), new Vector2(-d, 0), new Vector2(0, -d), new Vector2(d, 0) };
            for (int i = 0; i < 4; i++)
            {
                symbol.Lines.Add(new Segment2(diamond[i], diamond[(i + 1) % 4]));
            }

            const double a = r / 1.4142135623730951; // tiếp điểm vòng tròn với cạnh hình thoi (hướng 45°) ≈ 2.298
            symbol.Lines.Add(new Segment2(new Vector2(-a, -a), new Vector2(a, a)));
            symbol.Lines.Add(new Segment2(new Vector2(-a, a), new Vector2(a, -a)));
            symbol.Circles.Add((Vector2.Zero, r));
            var circle = new List<Vector2>();
            for (int i = 0; i < 48; i++)
            {
                double angle = 2 * Math.PI * i / 48;
                circle.Add(new Vector2(r * Math.Cos(angle), r * Math.Sin(angle)));
            }

            symbol.HatchLoops.Add(diamond);
            symbol.HatchLoops.Add(circle); // đảo — chỉ tô phần ngoài vòng tròn
            const double textHeight = 2.0; // chiều cao chữ chuẩn trong block 1:1 (tại 1/100 Scale = 100 -> ra chữ 200)

            // Vị trí chân chữ (baseline) cho 4 hướng (Justification: Center) để tâm chữ nằm chính giữa khoảng trống — tâm chữ tỉ lệ theo R (chữ cao giữ 2):
            // - Ô trên / dưới: tâm cách tâm vòng 0,585 R (R = 3,5: 2,05) → chân chữ ±2,05 − 1
            // - Ô phải / trái: tâm cách tâm vòng 0,6 R (R = 3,5: 2,1), chân chữ thấp hơn tâm nửa chữ
            double vertical = Math.Round(r * 0.585, 2);
            double horizontal = Math.Round(r * 0.6, 2);
            double half = textHeight / 2;
            var slotPositions = new[]
            {
                new Vector2(0, vertical - half),
                new Vector2(horizontal, -half),
                new Vector2(0, -vertical - half),
                new Vector2(-horizontal, -half),
            };

            for (int i = 0; i < 4; i++)
            {
                string value = slots != null && i < slots.Count ? slots[i] ?? string.Empty : string.Empty;
                var attr = new DeployAttribute(SlotTags[i], "Mặt cắt hướng " + SlotNames[i].ToLowerInvariant(), value, slotPositions[i], textHeight, centered: true, widthFactor: 0.8, textStyle: "Arial")
                {
                    UseCenterJustification = true
                };
                symbol.Attributes.Add(attr);
            }

            return symbol;
        }

        /// <summary>Bán kính vòng trong ký hiệu trích đoạn (mm giấy, block 1:1): 4 → Ø800 ở 1/100 (người dùng chốt 10/11 theo mẫu "trich2").</summary>
        public const double CalloutRadius = 4.0;

        /// <summary>Bán kính vòng ngoài nét mảnh: 4,5 → Ø900 ở 1/100.</summary>
        public const double CalloutOuterRadius = 4.5;

        /// <summary>Chữ số chi tiết cao 2 mm giấy (200 ở 1/100), như ký hiệu hướng nhìn.</summary>
        public const double CalloutTextHeight = 2.0;

        /// <summary>Chữ số bản vẽ cao 1,5 mm giấy (150 ở 1/100 — người dùng chốt 10/11).</summary>
        public const double CalloutSheetHeight = 1.5;

        /// <summary>Tên chi tiết trên vai leader cao 2 mm giấy.</summary>
        public const double CalloutTitleHeight = 2.0;

        /// <summary>Khe giữa vòng ngoài và chữ tên chi tiết (mm giấy).</summary>
        public const double TitleGap = 1.0;

        /// <summary>Đuôi vai leader thò quá đầu chữ tên chi tiết (mm giấy).</summary>
        public const double TitleTail = 1.0;

        /// <summary>
        /// Bề rộng ước một ký tự chữ HOA Arial width 0,8 (× cao chữ). Đo AutoCAD 10/11: "CHI TIẾT PHÒNG P2" (17 ký tự, cao 2) rộng 21,5 mm giấy = 0,63 — lấy dư 0,68 để vai luôn
        /// thò qua đầu chữ.
        /// </summary>
        public const double TitleCharWidth = 0.68;

        /// <summary>Chữ cách vạch ngang 0,5 mm giấy (chữ trên: chân chữ; chữ dưới: đỉnh chữ).</summary>
        public const double CalloutTextGap = 0.5;

        /// <summary>Chấm tròn đầu leader 1 mm giấy (100 ở 1/100).</summary>
        public const double LeaderDotPaper = 1.0;

        /// <summary>
        /// Ký hiệu trích đoạn mẫu của tool (quy chuẩn như ký hiệu hướng nhìn — người dùng chốt 10/11): block 1:1 mm giấy chèn với Scale X/Y/Z = tỷ lệ bản vẽ
        /// (1/100 → vòng trong Ø800, vòng ngoài Ø900). Mọi nét theo layer ký hiệu (layer 0 ByBlock, block đặt trên A_Symbol), chữ trên layer chữ (A_Text) — như ký hiệu hướng
        /// nhìn. Chữ Arial, Width factor 0,8: trên = số chi tiết SO_CT cao 200, dưới = số bản vẽ SO_BV cao 150 (Justification Center); tên chi tiết TEN_CT cao 200 trên vai
        /// leader phía <paramref name="side"/> (−1 trái: căn phải sát vòng; +1 phải: căn trái), chân chữ cách vai 0,5.
        /// </summary>
        public static DeploySymbol CalloutSymbol(Vector2 at, string detail, string sheet, double scale, string? title = null, int side = -1)
        {
            var symbol = new DeploySymbol(DeploySymbolKinds.Callout, at)
            {
                Source = new DeploySource(SourceKind, CalloutId),
                Scale = scale > 0 ? scale : 100,
            };
            const double r = CalloutRadius;
            symbol.Circles.Add((Vector2.Zero, r));
            symbol.Circles.Add((Vector2.Zero, CalloutOuterRadius));
            symbol.Lines.Add(new Segment2(new Vector2(-r, 0), new Vector2(r, 0)));
            symbol.Attributes.Add(new DeployAttribute(DetailTag, "Số chi tiết", detail, new Vector2(0, CalloutTextGap), CalloutTextHeight, centered: true, widthFactor: 0.8,
                textStyle: "Arial")
            {
                UseCenterJustification = true,
            });
            symbol.Attributes.Add(new DeployAttribute(SheetTag, "Số bản vẽ", sheet, new Vector2(0, -CalloutTextGap - CalloutSheetHeight), CalloutSheetHeight, centered: true,
                widthFactor: 0.8, textStyle: "Arial")
            {
                UseCenterJustification = true,
            });
            double x = (side < 0 ? -1 : 1) * (CalloutOuterRadius + TitleGap);
            symbol.Attributes.Add(new DeployAttribute(TitleTag, "Tên chi tiết", (title ?? string.Empty).Trim(), new Vector2(x, CalloutTextGap), CalloutTitleHeight,
                centered: false, widthFactor: 0.8, textStyle: "Arial")
            {
                RightAligned = side < 0,
            });
            return symbol;
        }

        /// <summary>
        /// Ký hiệu bằng block người dùng tự vẽ (thư viện): chèn block có sẵn, tâm hình đặt tại <paramref name="at"/>, co giãn theo tỷ lệ, chữ theo thứ tự tag của mẫu (hướng nhìn:
        /// trên / phải / dưới / trái; trích đoạn: số chi tiết / số bản vẽ).
        /// </summary>
        public static DeploySymbol CustomSymbol(string kind, string sourceId, Vector2 at, DeploySymbolItem item, IReadOnlyList<string> values, double scale, double rotation)
        {
            var symbol = new DeploySymbol(kind, at)
            {
                Source = new DeploySource(SourceKind, sourceId),
                Rotation = rotation,
                CustomBlock = item.Block,
                CustomScale = ItemScale(item, scale),
                CustomCenter = new Vector2(item.CenterX, item.CenterY),
            };
            for (int i = 0; i < item.Tags.Count; i++)
            {
                symbol.Attributes.Add(new DeployAttribute(item.Tags[i], item.Tags[i], values != null && i < values.Count ? values[i] ?? string.Empty : string.Empty, Vector2.Zero, 0));
            }

            return symbol;
        }

        /// <summary>
        /// Chỗ ký hiệu trích đoạn: ngoài góc khung bao nét đứt theo phương chính của phòng — thử trên-phải, trên-trái, dưới-phải, dưới-trái; chỗ đầu tiên không chạm vật cản.
        /// </summary>
        public static Vector2 CalloutPlace(IReadOnlyList<Vector2> outline, double radius, IReadOnlyList<IReadOnlyList<Vector2>> obstacles)
        {
            double angle = RoomGeometry.Analyze(outline.ToList()).AxisAngle;
            var u = new Vector2(Math.Cos(angle), Math.Sin(angle));
            Vector2 v = u.PerpendicularLeft();
            Vector2 o = outline[0];
            double a0 = outline.Min(p => (p - o).Dot(u));
            double a1 = outline.Max(p => (p - o).Dot(u));
            double b0 = outline.Min(p => (p - o).Dot(v));
            double b1 = outline.Max(p => (p - o).Dot(v));
            var candidates = new List<Vector2>();
            foreach ((double a, double b, double sa, double sb) in new[] { (a1, b1, 1.0, 1.0), (a0, b1, -1.0, 1.0), (a1, b0, 1.0, -1.0), (a0, b0, -1.0, -1.0) })
            {
                candidates.Add(o + (u * (a + (sa * radius * 2.5))) + (v * (b + (sb * radius * 1.5))));
            }

            foreach (Vector2 c in candidates)
            {
                IReadOnlyList<Vector2> square = Square(c, radius * 2.4);
                if (!(obstacles ?? Array.Empty<IReadOnlyList<Vector2>>()).Any(ob => Overlaps(square, ob)))
                {
                    return c;
                }
            }

            return candidates[0];
        }

        /// <summary>
        /// Điểm leader gãy một lần, từ ĐẦU CHẤM: điểm gần nhất trên nét đứt → khuỷu → mép vòng tròn (đoạn ngang về phía nét đứt dài bằng bán kính). Khuỷu nằm trên nét đứt →
        /// chỉ hai điểm.
        /// </summary>
        public static List<Vector2> LeaderPoints(Vector2 callout, double radius, IReadOnlyList<Vector2> outline, double shoulder = -1)
        {
            var result = new List<Vector2>();
            if (outline is null || outline.Count < 2)
            {
                return result;
            }

            int side = LeaderSide(callout, outline);
            Vector2 start = callout + new Vector2(side * radius, 0);
            Vector2 elbow = start + new Vector2(side * (shoulder >= 0 ? shoulder : radius), 0);
            Vector2 end = Nearest(outline, elbow);
            if (end.DistanceTo(elbow) > Tolerance.Length)
            {
                result.Add(end);
            }

            result.Add(elbow);
            result.Add(start);
            return result;
        }

        /// <summary>Phía leader rời ký hiệu: +1 phải / −1 trái — về phía điểm gần nhất của nét đứt (tên chi tiết cũng nằm phía này).</summary>
        public static int LeaderSide(Vector2 callout, IReadOnlyList<Vector2> outline) =>
            outline != null && outline.Count >= 2 && Nearest(outline, callout).X < callout.X ? -1 : 1;

        /// <summary>Điểm gần nhất trên đa giác kín.</summary>
        public static Vector2 Nearest(IReadOnlyList<Vector2> polygon, Vector2 point)
        {
            Vector2 best = polygon[0];
            double bestDistance = double.MaxValue;
            foreach (Segment2 segment in Polyline2.Segments(polygon, true))
            {
                double length = segment.Vector.Length;
                if (length <= Tolerance.Length)
                {
                    continue;
                }

                double p = Math.Max(0, Math.Min(1, segment.ProjectParameter(point)));
                Vector2 q = segment.PointAt(p);
                double d = q.DistanceTo(point);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = q;
                }
            }

            return best;
        }

        private static List<Vector2> CounterClockwise(IReadOnlyList<Vector2>? points)
        {
            List<Vector2> list = (points ?? Array.Empty<Vector2>()).ToList();
            if (list.Count > 3 && list[0].DistanceTo(list[list.Count - 1]) <= Tolerance.Length)
            {
                list.RemoveAt(list.Count - 1);
            }

            if (list.Count >= 3 && Polyline2.SignedArea(list) < 0)
            {
                list.Reverse();
            }

            return list;
        }

        private static double TagHeight(DeployMarkupInput input, double t) => Math.Max(1, input.TagLines.Count) * t * 1.6;

        /// <summary>Khung ước của tag phòng (căn giữa tại điểm tag).</summary>
        private static IReadOnlyList<Vector2> TagBox(DeployMarkupInput input, double t)
        {
            double width = input.TagLines.Count == 0 ? t * 6 : input.TagLines.Max(l => ViewRules.EstimateWidth(l, t));
            double height = TagHeight(input, t);
            Vector2 c = input.TagAt;
            return new[]
            {
                c + new Vector2(-width / 2, -height / 2), c + new Vector2(width / 2, -height / 2),
                c + new Vector2(width / 2, height / 2), c + new Vector2(-width / 2, height / 2),
            };
        }

        private static IReadOnlyList<Vector2> Square(Vector2 c, double size) => new[]
        {
            c + new Vector2(-size / 2, -size / 2), c + new Vector2(size / 2, -size / 2), c + new Vector2(size / 2, size / 2), c + new Vector2(-size / 2, size / 2),
        };

        private static bool Overlaps(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b) =>
            b != null && b.Count > 0 && a.Min(p => p.X) < b.Max(p => p.X) && b.Min(p => p.X) < a.Max(p => p.X)
            && a.Min(p => p.Y) < b.Max(p => p.Y) && b.Min(p => p.Y) < a.Max(p => p.Y);
    }
}
