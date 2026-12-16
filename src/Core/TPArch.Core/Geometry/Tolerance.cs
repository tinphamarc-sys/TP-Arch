namespace TPArch.Core.Geometry
{
    /// <summary>
    /// Sai số dùng chung cho mọi phép so sánh hình học. Đơn vị bản vẽ là mm.
    /// </summary>
    public static class Tolerance
    {
        /// <summary>Hai điểm cách nhau không quá giá trị này (mm) được coi là trùng nhau.</summary>
        public const double Length = 1e-4;

        /// <summary>Sai số cho tích vô hướng / tích có hướng đã chuẩn hóa (song song, vuông góc).</summary>
        public const double Unit = 1e-9;

        /// <summary>
        /// Sai số BẢN VẼ (mm — người dùng chốt 16/12, spec deploy-precision P1): mặt bằng CAD thật lệch do bắt điểm không chuẩn → hai nét song song cách ≤ 4 mm coi là MỘT nét,
        /// hai mốc dim cách ≤ 4 mm là MỘT mốc, tường / cửa lệch ≤ 4 mm tự cân chỉnh khi chuẩn hóa. Nhỏ hơn chi tiết mỏng thật nhỏ nhất tool dựng (khe LED 5, tấm trần 9).
        /// </summary>
        public const double Draft = 4;
    }
}
