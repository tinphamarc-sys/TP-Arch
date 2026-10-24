using TPArch.Core.Abstractions;
using TPArch.Module.Sheets.Services;

namespace TPArch.Module.Sheets
{
    /// <summary>Dịch vụ dùng chung cho lệnh. Gán trong <see cref="SheetsModule.Initialize"/>.</summary>
    internal static class SheetsRuntime
    {
        public static SheetService? Service { get; set; }

        public static ISettingsService? Settings { get; set; }

        public static IProjectService? Project { get; set; }

        public static ITpaLogger? Logger { get; set; }
    }
}
