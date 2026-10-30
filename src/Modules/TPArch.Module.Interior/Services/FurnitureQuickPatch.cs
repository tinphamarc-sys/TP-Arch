namespace TPArch.Module.Interior.Services
{
    /// <summary>Một thay đổi từ mini panel đồ nội thất (R4b).</summary>
    public sealed class FurnitureQuickPatch
    {
        /// <summary>Đổi sang lựa chọn khác (<see cref="FurnitureChoice.Id"/>).</summary>
        public string? ChoiceId { get; set; }

        public double? Width { get; set; }

        public double? Depth { get; set; }

        /// <summary>Cao đồ cho 3D / khai triển (chặng M6); 0 = theo loại.</summary>
        public double? Height { get; set; }

        public bool Rotate90 { get; set; }

        public bool Flip { get; set; }

        /// <summary>Bật / tắt áp tường (chỉ khi đặt).</summary>
        public bool? SnapToWall { get; set; }

        public bool Delete { get; set; }
    }
}
