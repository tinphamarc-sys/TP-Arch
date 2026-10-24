namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Một module TP-Arch (Shop Tường, Cửa, Cột...). Host tự tìm các lớp cài đặt interface này trong
    /// file TPArch.Module.*.dll cùng thư mục, tạo instance bằng constructor không tham số rồi gọi
    /// <see cref="Initialize"/> theo thứ tự <see cref="Order"/>.
    ///
    /// Lệnh AutoCAD ([CommandMethod]) của module được AutoCAD đăng ký khi Host nạp DLL module —
    /// module KHÔNG cần tự đăng ký lệnh.
    /// </summary>
    public interface ITpaModule
    {
        /// <summary>Mã ngắn, duy nhất, chữ thường: "walls", "doors".</summary>
        string Id { get; }

        /// <summary>Tên hiển thị: "Shop Tường".</summary>
        string DisplayName { get; }

        /// <summary>Thứ tự nạp và thứ tự tab trên palette (nhỏ trước).</summary>
        int Order { get; }

        /// <summary>Gọi một lần khi AutoCAD nạp TP-Arch. Chỉ đăng ký UI / dịch vụ, không làm việc nặng.</summary>
        void Initialize(ITpaHost host);

        /// <summary>Gọi khi AutoCAD đóng. Giải phóng tài nguyên (COM, file...).</summary>
        void Terminate();
    }
}
