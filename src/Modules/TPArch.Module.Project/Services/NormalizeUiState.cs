using System;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Báo phiên chuẩn hóa (tab xref / block đang mở — V7, spec docs/specs/project/normalize.md mục 1) vừa bắt đầu / kết thúc → thanh "Đang chuẩn hóa" ở đầu palette đọc lại.
    /// Không gọi API AutoCAD.
    /// </summary>
    internal static class NormalizeUiState
    {
        public static event EventHandler? Changed;

        public static void Raise() => Changed?.Invoke(null, EventArgs.Empty);
    }
}
