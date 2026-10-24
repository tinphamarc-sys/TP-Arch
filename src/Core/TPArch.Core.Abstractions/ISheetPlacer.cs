namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Tạo khung bản vẽ trên Model từ module khác (R5a: kịch bản bản vẽ "đặt sẵn vào khung"). Module Bộ bản vẽ cung cấp; module dùng
    /// lấy lúc chạy lệnh qua <see cref="ITpaHost.GetService{T}"/> (Bộ bản vẽ nạp sau Công trình). Gọi trong lệnh, NGOÀI transaction
    /// đang mở: khung được tạo + cả bộ đánh số lại trong transaction riêng của bản vẽ đang mở.
    /// </summary>
    public interface ISheetPlacer
    {
        /// <summary>Tạo khung tại góc trái dưới (<paramref name="originX"/>, <paramref name="originY"/>) — trả handle khung (0 = lỗi).</summary>
        long CreateSheet(string name, string group, string paper, bool landscape, double scale, double originX, double originY);
    }
}
