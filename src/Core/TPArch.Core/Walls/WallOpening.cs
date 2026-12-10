using System;
using System.Runtime.Serialization;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Một lỗ mở / cửa trong tường. Spec: docs/specs/walls/opening.md
    /// Vị trí = <see cref="Station"/>: khoảng cách dọc đường vẽ tường (Wall.Path) từ điểm đầu tới TÂM ô cửa (mm).
    /// </summary>
    [DataContract]
    public sealed class WallOpening
    {
        public WallOpening()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Id loại cửa trong Cài đặt (Cửa đi, Cửa sổ...).</summary>
        [DataMember(Name = "doorTypeId", Order = 2)]
        public string DoorTypeId { get; set; } = null!;

        /// <summary>Số hiệu cửa (D-1...) — đánh số ở P4; rỗng = chưa đánh số.</summary>
        [DataMember(Name = "name", Order = 3)]
        public string Name { get; set; } = null!;

        [DataMember(Name = "station", Order = 4)]
        public double Station { get; set; }

        /// <summary>Bề rộng ô cửa B (mm).</summary>
        [DataMember(Name = "width", Order = 5)]
        public double Width { get; set; }

        /// <summary>Chiều cao ô cửa H (mm).</summary>
        [DataMember(Name = "height", Order = 6)]
        public double Height { get; set; }

        /// <summary>Cao độ đáy ô cửa so với chân tường (mm).</summary>
        [DataMember(Name = "sillHeight", Order = 7)]
        public double SillHeight { get; set; }

        /// <summary><see cref="OpeningHinge"/>.</summary>
        [DataMember(Name = "hinge", Order = 8)]
        public string Hinge { get; set; } = null!;

        /// <summary><see cref="OpeningSwing"/>.</summary>
        [DataMember(Name = "swing", Order = 9)]
        public string Swing { get; set; } = null!;

        /// <summary>
        /// Kiểu ký hiệu riêng của cửa này (DoorSymbol); rỗng = theo loại cửa trong Cài đặt.
        /// Bảng "Thông tin cửa" cho chọn khác loại (vd. Cửa đi nhưng 2 cánh).
        /// </summary>
        [DataMember(Name = "symbol", Order = 10)]
        public string Symbol { get; set; } = null!;

        /// <summary>Chi tiết vẽ (khuôn, cánh dày, góc mở, block) + model thư viện đã dùng. Spec door-library.md.</summary>
        [DataMember(Name = "style", Order = 11)]
        public OpeningStyle Style { get; set; } = null!;

        /// <summary>Kiểu cửa (R2c, <see cref="DoorType"/>); rỗng = cửa cũ / thông số riêng. Sửa kiểu → cửa đổi theo.</summary>
        [DataMember(Name = "typeId", Order = 12, EmitDefaultValue = false)]
        public string TypeId { get; set; } = null!;

        /// <summary>
        /// Tắt lớp vữa bọc má cửa (người dùng yêu cầu 28/10: "phần cửa đặt vào tường thì tường phải có lớp vữa, có thể on / off"). Mặc định bọc: lõi tường lùi
        /// vào bằng lớp trát, nét trát quay vào má cửa. Thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "noJambCoat", Order = 13, EmitDefaultValue = false)]
        public bool NoJambCoat { get; set; }

        /// <summary>
        /// Đà lanh tô TRÊN cửa (spec deploy-components câu 4 — bật / tắt từng cửa ở mini panel); null = mặc định (có). Cao / gối dùng chung thiết lập lanh tô của bản vẽ.
        /// Thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "lintelTop", Order = 14, EmitDefaultValue = false)]
        public bool? LintelTop { get; set; }

        /// <summary>Đà lanh tô DƯỚI (dưới bậu) — null = mặc định: cửa sổ có, cửa đi không (<see cref="Components.LintelRules.HasBottom"/>).</summary>
        [DataMember(Name = "lintelBottom", Order = 15, EmitDefaultValue = false)]
        public bool? LintelBottom { get; set; }

        /// <summary>
        /// Chỗ cửa trong bề dày tường do người dùng DỜI TAY (10/12 — "cấm tool ngăn cản thao tác tự do"): khoảng (mm) từ mặt tường phía mở tới mép thân cửa gần nhất (khuôn / khung
        /// trong tường — <see cref="OpeningDepth"/>), dương = lùi vào tường; null = theo nút Phía mở / Giữa / Phía kia của kiểu (<see cref="OpeningStyle.DepthPlacement"/>). Riêng
        /// cửa này (đổi kiểu không xóa). Thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "depth", Order = 16, EmitDefaultValue = false)]
        public double? Depth { get; set; }

        /// <summary>Station của mép ô cửa phía điểm đầu tường.</summary>
        public double Start => Station - (Width / 2);

        /// <summary>Station của mép ô cửa phía điểm cuối tường.</summary>
        public double End => Station + (Width / 2);

        public static WallOpening CreateNew() => new WallOpening { Id = Guid.NewGuid().ToString("D") };

        public WallOpening Clone()
        {
            var copy = (WallOpening)MemberwiseClone();
            copy.Style = Style.Clone();
            return copy;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            DoorTypeId ??= string.Empty;
            TypeId ??= string.Empty;
            Name ??= string.Empty;
            Symbol ??= string.Empty;
            Style = (Style ?? new OpeningStyle()).Normalize();
            Hinge = Hinge == OpeningHinge.End ? OpeningHinge.End : OpeningHinge.Start;
            Swing = Swing == OpeningSwing.Right ? OpeningSwing.Right : OpeningSwing.Left;
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            DoorTypeId = string.Empty;
            TypeId = string.Empty;
            Name = string.Empty;
            Symbol = string.Empty;
            Station = 0;
            Width = 900;
            Height = 2200;
            SillHeight = 0;
            Hinge = OpeningHinge.Start;
            Swing = OpeningSwing.Left;
            NoJambCoat = false;
            Style = new OpeningStyle();
        }
    }

    /// <summary>Bản lề nằm ở mép ô cửa phía điểm đầu (start) hay điểm cuối (end) của tường.</summary>
    public static class OpeningHinge
    {
        public const string Start = "start";
        public const string End = "end";
    }

    /// <summary>Cửa mở về mặt trái / phải của tường (theo chiều vẽ).</summary>
    public static class OpeningSwing
    {
        public const string Left = "left";
        public const string Right = "right";
    }
}
