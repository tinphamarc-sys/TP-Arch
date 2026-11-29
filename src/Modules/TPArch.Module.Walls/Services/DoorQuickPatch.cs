namespace TPArch.Module.Walls.Services
{
    /// <summary>MỘT thay đổi trên mini panel cửa (R2c) — lệnh TPA_OPENING_QUICKEDIT áp cho cửa đang chọn (một bước UNDO).</summary>
    public sealed class DoorQuickPatch
    {
        public string? TypeId { get; set; }

        public bool FlipHinge { get; set; }

        public bool FlipSwing { get; set; }

        public bool Delete { get; set; }

        /// <summary>Vữa bọc má cửa: true bật, false tắt (<see cref="TPArch.Core.Walls.WallOpening.NoJambCoat"/>).</summary>
        public bool? JambCoat { get; set; }

        /// <summary>Đà lanh tô trên / dưới của cửa (spec deploy-components câu 4 — <see cref="TPArch.Core.Walls.WallOpening.LintelTop"/> / <c>LintelBottom</c>).</summary>
        public bool? LintelTop { get; set; }

        public bool? LintelBottom { get; set; }

        /// <summary>Dim tạm thứ mấy (0 = nách đầu, 1 = nách cuối) được gõ số (R2f).</summary>
        public int? DimIndex { get; set; }

        public double? DimValue { get; set; }
    }
}
