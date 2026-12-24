using System;

namespace TPArch.Core.Diagnostics
{
    /// <summary>
    /// Con trỏ ảo của "người máy thử" (tools/robot, ADR-0034): thử trong AutoCAD riêng mà không đụng con trỏ thật của người dùng. Chỉ đầu dò thử đặt; bình thường null → tool dùng con trỏ thật.
    /// </summary>
    public static class VirtualMouse
    {
        /// <summary>Vị trí con trỏ ảo (pixel màn hình).</summary>
        public static (int X, int Y)? At { get; set; }

        /// <summary>Gửi lại một lần rê chuột ở chỗ con trỏ ảo (thay việc dịch con trỏ thật 1 điểm ảnh).</summary>
        public static Action? Nudge { get; set; }
    }
}
