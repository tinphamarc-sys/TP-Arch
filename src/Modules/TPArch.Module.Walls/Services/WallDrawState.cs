using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Thông số đặt tường khi VẼ (R2b — mini panel, nhớ trong phiên): Vẽ từ, lệch tim, cao. Kiểu tường ở <see cref="WallTypeStore.CurrentId"/>.
    /// Không dùng AutoCAD API.
    /// </summary>
    public sealed class WallDrawState
    {
        public string Justification { get; set; } = WallJustification.Left;

        /// <summary>Lệch tim (mm, dương = sang trái đường vẽ).</summary>
        public double AxisOffset { get; set; }

        public bool ManualHeight { get; set; }

        public double ManualHeightValue { get; set; } = 3200;

        /// <summary>Phím F (đổi đường vẽ, 29/10 — trước là Tab): Trái → Tim → Phải → Trái.</summary>
        public void CycleJustification() => Justification = Justification == WallJustification.Left
            ? WallJustification.Center
            : Justification == WallJustification.Center ? WallJustification.Right : WallJustification.Left;

        /// <summary>Nút lật trên mini panel: lật phía thân tường so với đường vẽ (trái ↔ phải, lệch đổi dấu).</summary>
        public void Flip()
        {
            Justification = WallQuickPatch.Mirror(Justification);
            AxisOffset = -AxisOffset;
        }

        /// <summary>Đưa Vẽ từ / lệch / cao vào bộ thông số vẽ.</summary>
        public void ApplyTo(WallTemplate template)
        {
            template.Justification = Justification;
            template.AxisOffset = AxisOffset;
            template.ManualHeight = ManualHeight;
            template.ManualHeightValue = ManualHeightValue;
        }
    }
}
