namespace TPArch.Module.Interior.Services
{
    /// <summary>Một thay đổi từ mini panel đồ nội thất (R4b).</summary>
    public sealed class FurnitureQuickPatch
    {
        /// <summary>Rộng / sâu nhỏ nhất (mm).</summary>
        public const double MinSize = 100;

        /// <summary>Đổi sang lựa chọn khác (<see cref="FurnitureChoice.Id"/>).</summary>
        public string? ChoiceId { get; set; }

        public double? Width { get; set; }

        public double? Depth { get; set; }

        public bool Rotate90 { get; set; }

        /// <summary>Lật gương trái ↔ phải của món, giữ chỗ chiếm.</summary>
        public bool Flip { get; set; }

        /// <summary>Đổi áp tường / bước kéo (chỉ khi đặt; giá trị đã ghi vào chỗ nhớ).</summary>
        public bool Options { get; set; }

        /// <summary>Dời món (mm, WCS) — gõ số trên số đo ảo.</summary>
        public double MoveX { get; set; }

        public double MoveY { get; set; }

        public bool Moves => MoveX != 0 || MoveY != 0;

        public bool Delete { get; set; }
    }
}
