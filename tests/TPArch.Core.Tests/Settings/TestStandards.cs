using System;
using System.IO;
using TPArch.Core.Settings;

namespace TPArch.Core.Tests.Settings
{
    /// <summary>Đọc thư mục standards/ thật của repo để test luôn khớp với file mặc định đang phát hành.</summary>
    internal static class TestStandards
    {
        public static string Directory { get; } = FindStandardsDirectory();

        public static ProjectSettings Load() =>
            StandardsParser.Parse(name =>
            {
                string path = Path.Combine(Directory, name);
                return File.Exists(path) ? File.ReadAllText(path) : null;
            });

        private static string FindStandardsDirectory()
        {
            DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "standards");
                if (File.Exists(Path.Combine(candidate, StandardsParser.MaterialsFile)))
                {
                    return candidate;
                }

                dir = dir.Parent;
            }

            throw new DirectoryNotFoundException("Không tìm thấy thư mục standards/ của repo.");
        }
    }
}
