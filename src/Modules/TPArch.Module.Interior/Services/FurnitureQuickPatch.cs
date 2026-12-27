using System.Collections.Generic;
using TPArch.Core.Interior;

namespace TPArch.Module.Interior.Services
{
    /// <summary>Một thay đổi từ mini panel đồ nội thất. Mọi số đo để trống = không đổi.</summary>
    public sealed class FurnitureQuickPatch
    {
        /// <summary>Rộng / sâu nhỏ nhất (mm) — gương, vách kính chỉ dày vài phân.</summary>
        public const double MinSize = 10;

        /// <summary>Đổi sang lựa chọn khác (<see cref="TPArch.Core.Interior.FurnitureChoice.Id"/>).</summary>
        public string? ChoiceId { get; set; }

        public double? Width { get; set; }

        public double? Depth { get; set; }

        public double? Height { get; set; }

        public double? Elevation { get; set; }

        /// <summary>Vùng trống phía trước.</summary>
        public double? Clear { get; set; }

        /// <summary>Tim món cách tường bên.</summary>
        public double? Middle { get; set; }

        public bool HasSize => Width.HasValue || Depth.HasValue;

        public bool HasValues => HasSize || Height.HasValue || Elevation.HasValue || Clear.HasValue || Middle.HasValue;

        /// <summary>Xoay 90°; món trên mặt cắt / mặt đứng: đổi mặt đứng ↔ mặt bên.</summary>
        public bool Rotate90 { get; set; }

        /// <summary>Vẽ mặt này của món (ba ô hình ở đầu bảng). Lúc đặt: mặt bằng = về mặt bằng, mặt đứng / mặt bên = sang mặt đứng, mặt cắt.</summary>
        public FurnitureView? Face { get; set; }

        /// <summary>Lật gương trái ↔ phải của món, giữ chỗ chiếm.</summary>
        public bool Flip { get; set; }

        /// <summary>Đổi áp tường / bước kéo (chỉ khi đặt; giá trị đã ghi vào chỗ nhớ).</summary>
        public bool Options { get; set; }

        /// <summary>Dời món (mm, WCS) — gõ số trên số đo ảo.</summary>
        public double MoveX { get; set; }

        public double MoveY { get; set; }

        public bool Moves => MoveX != 0 || MoveY != 0;

        public bool Delete { get; set; }

        /// <summary>Đặt lần lượt các món này (chỉ khi đặt).</summary>
        public IReadOnlyList<string>? Queue { get; set; }

        /// <summary>Nhảy tới món thứ mấy trong danh sách đặt lần lượt.</summary>
        public int? QueueStep { get; set; }

        /// <summary>Thôi đặt lần lượt, giữ món đang rê.</summary>
        public bool QueueStop { get; set; }

        /// <summary>Áp cho các món này (handle) thay vì món đang chọn — nút "Áp cho N món … khác".</summary>
        public IReadOnlyList<long>? Targets { get; set; }

        /// <summary>Hình món trên con trỏ đã đổi (Giãn | Cố định, xoay / lật một mặt) — chỉ khi đặt; thư viện chỉ đổi khi bấm Lưu vào mẫu.</summary>
        public FurnitureModel? Model { get; set; }

        /// <summary>Lấy mẫu mới từ bản vẽ (như phím S).</summary>
        public bool Sample { get; set; }

        /// <summary>Quét lại hình một mặt của món trên con trỏ.</summary>
        public FurnitureView? ScanFace { get; set; }

        /// <summary>Thư viện vừa đổi (xếp lại, hoàn tác…): nạp lại danh sách, không đụng bản vẽ.</summary>
        public bool Refresh { get; set; }

        /// <summary>Gộp số đo vừa đổi vào lần đổi trước (đổi Rộng rồi Cao → nút phạm vi áp cả hai).</summary>
        public FurnitureQuickPatch Then(FurnitureQuickPatch next) => new FurnitureQuickPatch
        {
            ChoiceId = next.ChoiceId ?? ChoiceId,
            Width = next.Width ?? Width,
            Depth = next.Depth ?? Depth,
            Height = next.Height ?? Height,
            Elevation = next.Elevation ?? Elevation,
            Clear = next.Clear ?? Clear,
            Middle = next.Middle ?? Middle,
        };
    }
}
