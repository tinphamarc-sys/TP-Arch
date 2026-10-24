using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Hatching;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Mẫu hatch có sẵn: đọc acadiso.pat (ưu tiên, bản vẽ mm) rồi acad.pat của AutoCAD đang chạy.
    /// Dùng để kiểm tra tên mẫu khi vẽ và để vẽ ảnh xem trước trong bảng chọn hatch.
    /// </summary>
    public static class HatchPatternCatalog
    {
        /// <summary>Dùng khi không tìm thấy file .pat.</summary>
        public static readonly IReadOnlyList<string> Common = new[]
        {
            "SOLID", "ANSI31", "ANSI32", "ANSI33", "ANSI34", "ANSI35", "ANSI36", "ANSI37", "ANSI38",
            "AR-B816", "AR-B88", "AR-BRSTD", "AR-CONC", "AR-SAND", "BRICK", "CROSS", "DOTS", "EARTH",
            "GRAVEL", "HONEY", "LINE", "NET", "NET3", "SQUARE",
        };

        private static IReadOnlyList<HatchPattern>? _patterns;
        private static IReadOnlyList<string>? _names;

        /// <summary>Định nghĩa đầy đủ các mẫu (theo thứ tự trong file .pat). Rỗng nếu không đọc được file.</summary>
        public static IReadOnlyList<HatchPattern> GetPatterns(Database? db)
        {
            if (_patterns != null)
            {
                return _patterns;
            }

            var result = new List<HatchPattern>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in new[] { "acadiso.pat", "acad.pat" })
            {
                string? path = FindSupportFile(file, db);
                if (path is null)
                {
                    continue;
                }

                try
                {
                    foreach (HatchPattern pattern in PatFileParser.Parse(File.ReadAllText(path)))
                    {
                        if (seen.Add(pattern.Name))
                        {
                            result.Add(pattern);
                        }
                    }
                }
                catch (IOException)
                {
                    // File đang bị khóa / lỗi đọc: thử file còn lại.
                }
            }

            _patterns = result;
            return _patterns;
        }

        public static IReadOnlyList<string> GetNames(Database? db)
        {
            if (_names != null)
            {
                return _names;
            }

            IReadOnlyList<HatchPattern> patterns = GetPatterns(db);
            var names = new SortedSet<string>(patterns.Select(p => p.Name), StringComparer.OrdinalIgnoreCase) { "SOLID" };
            _names = names.Count > 1 ? names.ToList() : Common;
            return _names;
        }

        private static string? FindSupportFile(string fileName, Database? db)
        {
            try
            {
                string path = HostApplicationServices.Current.FindFile(fileName, db ?? HostApplicationServices.WorkingDatabase, FindFileHint.Default);
                return string.IsNullOrEmpty(path) || !File.Exists(path) ? null : path;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null; // FindFile ném lỗi khi không thấy file
            }
        }
    }
}
