namespace TPArch.Module.Walls.Services
{
    /// <summary>MỘT thay đổi trên mini panel cửa (R2c) — lệnh TPA_OPENING_QUICKEDIT áp cho cửa đang chọn (một bước UNDO).</summary>
    public sealed class DoorQuickPatch
    {
        public string? TypeId { get; set; }

        /// <summary>Loại (cửa đi / cửa sổ / ô trống — <see cref="TPArch.Core.Project.PartnerOpeningType"/>) — panel cửa dùng chung (11/12); null = giữ.</summary>
        public string? Kind { get; set; }

        /// <summary>Rộng / cao / bậu (mm) — panel cửa dùng chung (11/12): Đồng bộ = sửa kiểu (mọi cửa cùng kiểu), Riêng = chỉ cửa này.</summary>
        public double? Width { get; set; }

        public double? Height { get; set; }

        public double? Sill { get; set; }

        /// <summary>true = Riêng (cửa rời kiểu), false = về Đồng bộ (theo kiểu cùng mã).</summary>
        public bool? Own { get; set; }

        /// <summary>Đổi tên mã (bấm mã trên đầu panel — như cửa xref ở file tổng): Đồng bộ = mã của kiểu, Riêng = mã cửa này.</summary>
        public string? Code { get; set; }

        /// <summary>Có đổi loại / kích thước / phạm vi (đi đường <see cref="TPArch.Core.Project.DoorPanelEdits"/>).</summary>
        public bool HasShape => Kind != null || Code != null || Width.HasValue || Height.HasValue || Sill.HasValue || Own.HasValue;

        /// <summary>Chỉ mang số / lựa chọn của ô (loại, kích thước, phạm vi, lanh tô, cấu tạo) — gộp được với patch chờ khác cùng dạng (<see cref="Queue"/>).</summary>
        internal bool IsPanelValue => (HasShape || LintelTop.HasValue || LintelBottom.HasValue || Construction != null)
            && TypeId is null && !FlipHinge && !FlipSwing && !Delete && !JambCoat.HasValue && !DimIndex.HasValue;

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

            if (pending.IsPanelValue && next.IsPanelValue)
            {
                // Gõ Rộng rồi Cao (hay bấm Riêng rồi gõ số) liền tay trước khi lệnh chạy → giữ cả hai; lệnh áp phạm vi trước, số sau.
                next.Kind ??= pending.Kind;
                next.Width ??= pending.Width;
                next.Height ??= pending.Height;
                next.Sill ??= pending.Sill;
                next.Own ??= pending.Own;
                next.Code ??= pending.Code;
                next.LintelTop ??= pending.LintelTop;
                next.LintelBottom ??= pending.LintelBottom;
                next.Construction ??= pending.Construction;
                next.WithOther = next.Construction != null && (next.HasShape || next.LintelTop.HasValue || next.LintelBottom.HasValue);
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
