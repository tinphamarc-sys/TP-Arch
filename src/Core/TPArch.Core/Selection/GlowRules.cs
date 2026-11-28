namespace TPArch.Core.Selection
{
    /// <summary>
    /// Sáng nổi đối tượng đang sửa bằng mini panel (người dùng 28/11: "khi chọn các đối tượng để hiệu chỉnh với minitab thì các đối tượng đó phải hilight nổi bật lên"):
    /// nét cam dày vài điểm ảnh đè lên đối tượng (hình tạm, không ghi bản vẽ). Giới hạn để chọn cả bản vẽ không làm chậm AutoCAD.
    /// </summary>
    public static class GlowRules
    {
        /// <summary>Bề dày nét sáng (điểm ảnh màn hình).</summary>
        public const double PixelWidth = 2; // 28/11: 5 điểm ảnh "quá dày => xấu"

        /// <summary>Chọn nhiều hơn số này → không sáng (AutoCAD đã tô vùng chọn; tránh dựng hàng nghìn hình tạm).</summary>
        public const int MaxEntities = 300;

        /// <summary>Tổng số nét sáng tối đa (block lớn bung ra nhiều nét).</summary>
        public const int MaxPrimitives = 4000;

        /// <summary>Độ trong suốt của nét sáng (0 = đặc, 255 = trong hẳn) — vẫn thấy nét gốc bên dưới.</summary>
        public const byte Transparency = 50;

        /// <summary>Bề dày nét sáng theo đơn vị bản vẽ: chiều cao khung nhìn (VIEWSIZE) / chiều cao khung nhìn tính bằng điểm ảnh × số điểm ảnh; số không hợp lệ → 0 (nét mảnh).</summary>
        public static double Width(double viewHeight, double screenHeightPixels, double pixels = PixelWidth) =>
            viewHeight > 0 && screenHeightPixels > 0 && pixels > 0 ? viewHeight / screenHeightPixels * pixels : 0;

        /// <summary>Có sáng vùng chọn <paramref name="count"/> đối tượng không.</summary>
        public static bool Allowed(int count) => count > 0 && count <= MaxEntities;
    }
}
