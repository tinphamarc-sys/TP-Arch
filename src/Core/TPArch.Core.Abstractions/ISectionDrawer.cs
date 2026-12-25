namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Vẽ cấu kiện trên mặt cắt / mặt đứng (module Cấu kiện đăng ký, spec docs/specs/ui/draw-any-view.md). Lệnh vẽ của module khác (Vẽ tường, Đặt cửa, Hốc tường) hỏi ĐẦU lệnh, ngoài transaction: cùng một nút, vẽ theo
    /// hình đang chọn ở nút gạt Bằng · Cắt · Đứng.
    /// </summary>
    public interface ISectionDrawer
    {
        /// <summary>
        /// Vẽ loại cấu kiện <paramref name="kind"/> (SolidKinds, SectionHoleKinds). true = đã vẽ ở mặt cắt / mặt đứng, lệnh xong; false = đang chọn mặt bằng (hoặc người dùng vừa đổi về mặt bằng) → bên gọi vẽ mặt bằng.
        /// </summary>
        bool Draw(string kind);

        /// <summary>Đang vẽ đúng loại này trên mặt cắt / mặt đứng → đổi sang kiểu <paramref name="typeId"/> ngay, vẽ tiếp; không thì false.</summary>
        bool UseType(string kind, string typeId);
    }
}
