using System;
using TPArch.Core.Abstractions;
using TPArch.Core.Settings;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Dùng khi module Cài đặt không được nạp (thiếu DLL): cài đặt mặc định trong code, layer dự phòng TPA_KHAC.
    /// Tường vẫn vẽ được; log đã ghi cảnh báo lúc khởi tạo.
    /// </summary>
    internal sealed class FallbackSettingsService : ISettingsService
    {
        public event EventHandler? Changed
        {
            add { }
            remove { }
        }

        public bool CurrentDrawingHasSettings => false;

        public ProjectSettings GetCurrent() => new ProjectSettings();

        public ProjectSettings GetDefaults() => new ProjectSettings();

        public string SaveShared(ProjectSettings settings) => string.Empty;

        public void RaiseChanged()
        {
        }
    }
}
