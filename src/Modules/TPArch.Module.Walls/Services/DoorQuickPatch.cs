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

        /// <summary>Cấu tạo theo MÃ của cửa (10/12, ô ▸ Cấu tạo) — ghi bản ghi cấu tạo của bản vẽ, không vẽ lại tường; trống = bỏ.</summary>
        public string? Construction { get; set; }

        /// <summary>Cấu tạo đi KÈM một sửa khác (gõ cấu tạo rồi bấm ngay ô khác trước khi lệnh chạy): ghi cấu tạo xong vẫn áp phần còn lại.</summary>
        public bool WithOther { get; set; }

        /// <summary>
        /// Xếp thay đổi chờ lệnh sửa nhanh: chỉ giữ được MỘT thay đổi, nên cấu tạo đang chờ không bị thay đổi sau ghi đè mất (cad-api-reviewer 10/12) — gộp vào cùng patch.
        /// </summary>
        public static DoorQuickPatch Queue(DoorQuickPatch? pending, DoorQuickPatch next)
        {
            if (pending is null || ReferenceEquals(pending, next))
            {
                return next;
            }

            if (pending.Construction != null && next.Construction == null)
            {
                next.Construction = pending.Construction;
                next.WithOther = true;
                return next;
            }

            if (next.Construction != null && pending.Construction == null)
            {
                pending.Construction = next.Construction;
                pending.WithOther = true;
                return pending;
            }

            return next;
        }
    }
}
