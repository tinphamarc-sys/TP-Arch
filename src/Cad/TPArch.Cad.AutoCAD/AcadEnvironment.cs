using System;
using System.Collections.Generic;
using System.Reflection;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>Thông tin môi trường cho lệnh TPA_DIAG và file log.</summary>
    public static class AcadEnvironment
    {
#if ACAD2021
        public const string BuildTarget = "AutoCAD 2021–2024 (net48)";
#elif ACAD2025
        public const string BuildTarget = "AutoCAD 2025 (net8)";
#elif ACAD2026
        public const string BuildTarget = "AutoCAD 2026 (net8)";
#else
        public const string BuildTarget = "không xác định";
#endif

        public static IReadOnlyList<string> Describe(Assembly pluginAssembly)
        {
            var lines = new List<string>
            {
                $"TP-Arch: {pluginAssembly.GetName().Version}",
                $"Build cho: {BuildTarget}",
                $"AutoCAD đang chạy: {AcApp.Version}",
                $".NET runtime: {Environment.Version}",
                $"Tiến trình 64-bit: {Environment.Is64BitProcess}",
                $"Thư mục plugin: {System.IO.Path.GetDirectoryName(pluginAssembly.Location)}",
            };

            object? colorTheme = SafeGetSystemVariable("COLORTHEME");
            if (colorTheme != null)
            {
                lines.Add($"COLORTHEME: {colorTheme} (0 = tối, 1 = sáng)");
            }

            return lines;
        }

        public static object? SafeGetSystemVariable(string name)
        {
            try
            {
                return AcApp.GetSystemVariable(name);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
