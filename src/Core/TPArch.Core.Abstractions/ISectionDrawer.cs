namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Vẽ cấu kiện trên mặt cắt / mặt đứng (module Cấu kiện đăng ký, spec docs/specs/ui/draw-any-view.md). Lệnh vẽ của module khác (Vẽ tường, Đặt cửa, Hốc tường, trần) hỏi ĐẦU lệnh, ngoài transaction: cùng một nút, vẽ theo
    /// hình đang vẽ (từ khóa M / C / D trên dòng lệnh).
    /// </summary>
    public interface ISectionDrawer
    {
        /// <summary>
        /// Vẽ loại cấu kiện <paramref name="kind"/> (SolidKinds, SectionHoleKinds, SectionCeilingKinds). true = đã vẽ ở mặt cắt / mặt đứng, lệnh xong; false = đang chọn mặt bằng (hoặc người dùng vừa đổi về mặt
        /// bằng) → bên gọi vẽ mặt bằng.
        /// </summary>
        /// <param name="typeId">Bắt đầu bằng kiểu này (nút Khe rèm → hình khe rèm); rỗng = kiểu đang dùng.</param>
        bool Draw(string kind, string typeId = "");
    }
}
