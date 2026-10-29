using System;
using System.Collections.Generic;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// MỘT thay đổi người dùng vừa làm trên mini panel sửa tường (R2b). Lệnh TPA_WALL_QUICKEDIT áp vào mọi tường đang chọn —
    /// mỗi thay đổi một bước UNDO. Trường null = không đổi.
    /// </summary>
    public sealed class WallQuickPatch
    {
        public string? TypeId { get; set; }

        public string? Justification { get; set; }

        public double? AxisOffset { get; set; }

        /// <summary>true = cao nhập tay (<see cref="HeightValue"/>), false = theo tầng.</summary>
        public bool? ManualHeight { get; set; }

        public double? HeightValue { get; set; }

        public bool? NoJoin { get; set; }

        /// <summary>Bọc vữa đầu "thấp" (trái / dưới — <see cref="WallEnds"/>) của mỗi tường: true bật, false tắt.</summary>
        public bool? EndCoatLow { get; set; }

        /// <summary>Bọc vữa đầu "cao" (phải / trên).</summary>
        public bool? EndCoatHigh { get; set; }

        /// <summary>Bo / vát đặc ở góc của tường (28/10): true = xây rỗng (chỉ vỏ đặc), false = đặc hết.</summary>
        public bool? FillHollow { get; set; }

        /// <summary>Bề dày vỏ khi xây rỗng (mm).</summary>
        public double? FillShell { get; set; }

        /// <summary>Lật thân tường sang phía kia đường vẽ.</summary>
        public bool Flip { get; set; }

        public bool Delete { get; set; }

        /// <summary>Dim tạm thứ mấy (thứ tự của TempDimRules.WallDims) được gõ số (R2f).</summary>
        public int? DimIndex { get; set; }

        public double? DimValue { get; set; }

        public static string Mirror(string justification) => justification == WallJustification.Left
            ? WallJustification.Right
            : justification == WallJustification.Right ? WallJustification.Left : WallJustification.Center;

        /// <summary>
        /// Áp vào một tường (không gồm Xóa). <paramref name="types"/> = bộ kiểu của bản vẽ; <paramref name="levelSettings"/> = cài đặt
        /// theo tầng của tường (để tính lại cao khi về "theo tầng"); <paramref name="exteriorSide"/> = phía ngoài nhà
        /// (<see cref="WallExterior.ExteriorSide"/>) — đổi kiểu tường ngoài giữ mặt ngoài (tags-v2 T2). Ném <see cref="ArgumentException"/>
        /// nếu tường thành không hợp lệ.
        /// </summary>
        public void ApplyTo(Wall wall, IEnumerable<WallType> types, ProjectSettings levelSettings, int exteriorSide = 0)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (TypeId != null)
            {
                WallType type = WallTypeRules.Find(types, TypeId) ?? throw new ArgumentException("Kiểu tường không còn trong bản vẽ.");
                WallTypeRules.ApplyTo(type, wall, exteriorSide);
            }

            if (Justification != null)
            {
                wall.Justification = Justification;
            }

            if (AxisOffset.HasValue)
            {
                wall.AxisOffset = AxisOffset.Value;
            }

            if (Flip)
            {
                wall.Justification = Mirror(wall.Justification);
                wall.AxisOffset = -wall.AxisOffset;
            }

            if (ManualHeight == true)
            {
                wall.HeightMode = WallHeightMode.Manual;
                wall.Height = HeightValue ?? wall.Height;
            }
            else if (ManualHeight == false)
            {
                wall.HeightMode = WallHeightMode.Auto;
                WallTemplate.RefreshFromSettings(wall, levelSettings);
            }

            if (NoJoin.HasValue)
            {
                wall.NoJoin = NoJoin.Value;
            }

            if (EndCoatLow.HasValue)
            {
                WallEnds.SetCoat(wall, low: true, EndCoatLow.Value);
            }

            if (EndCoatHigh.HasValue)
            {
                WallEnds.SetCoat(wall, low: false, EndCoatHigh.Value);
            }

            foreach (CornerFill fill in wall.CornerFills ?? new List<CornerFill>())
            {
                if (FillHollow.HasValue)
                {
                    fill.Hollow = FillHollow.Value;
                }

                if (FillShell.HasValue)
                {
                    fill.Shell = FillShell.Value;
                }
            }

            IReadOnlyList<string> errors = WallValidator.Validate(wall);
            if (errors.Count > 0)
            {
                throw new ArgumentException(string.Join(" ", errors));
            }
        }
    }
}
