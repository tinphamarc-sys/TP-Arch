using TPArch.Core.Abstractions;
using TPArch.Standards;

namespace TPArch.Module.Settings
{
    /// <summary>
    /// Đối tượng dùng chung giữa module và lệnh: AutoCAD tự tạo instance lớp lệnh nên lệnh lấy dịch vụ ở đây.
    /// Gán đúng một lần trong <see cref="SettingsModule.Initialize"/>.
    /// </summary>
    internal static class SettingsRuntime
    {
        public static SettingsService? Service { get; set; }

        public static ITpaLogger? Logger { get; set; }
    }
}
