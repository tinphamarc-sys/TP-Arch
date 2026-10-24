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
    }
}
