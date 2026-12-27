using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Hatching;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Mẫu hatch có sẵn trên máy (bảng chọn hatch, ảnh xem trước, vẽ hatch):
    /// - acadiso.pat (ưu tiên, bản vẽ mm) rồi acad.pat của AutoCAD — mẫu "PreDefined";
    /// - mẫu người dùng đã cài: file &lt;tên&gt;.pat chỉ có một mẫu đúng tên file, trong các thư mục Support của AutoCAD (ACADPREFIX) và thư mục thư viện của
    ///   TP-Arch <see cref="UserFolder"/> — mẫu "Custom" (02/11, người dùng yêu cầu nhận hatch đã cài trên máy + thêm thư viện).
    /// File đọc đúng mã chữ như AutoCAD (Core <see cref="PatLibrary.Decode"/>) — trước 02/11 đọc UTF-8 cứng làm tên mẫu tiếng Việt / Trung thành ô vuông.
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

        private const int MaxCustomFiles = 3000;

        private static readonly HashSet<string> Custom = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Dictionary<string, HatchPattern>> ByFile =
            new Dictionary<string, Dictionary<string, HatchPattern>>(StringComparer.OrdinalIgnoreCase);
        private static IReadOnlyList<HatchPattern>? _patterns;
        private static IReadOnlyList<string>? _names;

        static HatchPatternCatalog() => TPArch.Core.Persistence.TpaFolder.Changed += () => { _patterns = null; _names = null; }; // mẫu .pat người dùng theo thư mục TP Arch mới
        private static Encoding? _ansi;
        private static bool _supportChecked;

        /// <summary>Thư viện hatch người dùng thêm qua TP-Arch: %AppData%\TPArch\Hatch (mỗi mẫu một file, được thêm vào đường dẫn Support của AutoCAD).</summary>
        public static string UserFolder =>
            TPArch.Core.Persistence.TpaFolder.HatchFolder;

        /// <summary>Định nghĩa đầy đủ các mẫu: của AutoCAD trước (theo thứ tự trong file), rồi mẫu người dùng (theo tên). Rỗng nếu không đọc được file.</summary>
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

                foreach (HatchPattern pattern in ReadFile(path))
                {
                    if (seen.Add(pattern.Name))
                    {
                        result.Add(pattern);
                    }
                }
            }

            // Chưa đọc được (AutoCAD vừa mở, chưa có bản vẽ…) → KHÔNG nhớ danh sách rỗng, lần sau đọc lại (lỗi 28/10: hình mẫu tường mất hoa văn).
            if (result.Count == 0)
            {
                return result;
            }

            if (!_supportChecked)
            {
                _supportChecked = true;
                EnsureUserFolderOnSupportPath();
            }

            lock (Custom)
            {
                Custom.Clear();
                foreach (HatchPattern pattern in ReadCustom().OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
                {
                    if (seen.Add(pattern.Name))
                    {
                        result.Add(pattern);
                        Custom.Add(pattern.Name);
                    }
                }
            }

            _patterns = result;
            return result;
        }

        public static IReadOnlyList<string> GetNames(Database? db)
        {
            if (_names != null)
            {
                return _names;
            }

            IReadOnlyList<HatchPattern> patterns = GetPatterns(db);
            if (patterns.Count == 0)
            {
                return Common; // chưa đọc được file .pat — không nhớ, lần sau thử lại
            }

            var names = new SortedSet<string>(patterns.Select(p => p.Name), StringComparer.OrdinalIgnoreCase) { "SOLID" };
            _names = names.ToList();
            return _names;
        }

        /// <summary>Kiểu mẫu để gọi <c>Hatch.SetHatchPattern</c>: mẫu người dùng (file riêng) = CustomDefined, còn lại PreDefined.</summary>
        public static HatchPatternType TypeOf(string pattern)
        {
            GetPatterns(null);
            lock (Custom)
            {
                return Custom.Contains(pattern ?? string.Empty) ? HatchPatternType.CustomDefined : HatchPatternType.PreDefined;
            }
        }

        /// <summary>
        /// Thêm thư viện .pat của người dùng: tách mỗi mẫu thành &lt;tên&gt;.pat trong <see cref="UserFolder"/> (giữ mã chữ của file gốc), thêm thư mục vào Support của
        /// AutoCAD, đọc lại danh sách. Trả số mẫu đã thêm; <paramref name="message"/> = lỗi gặp (rỗng nếu không có). Gọi trên luồng giao diện.
        /// </summary>
        public static int ImportLibrary(IEnumerable<string> files, out string message)
        {
            var problems = new List<string>();
            int added = 0;
            Directory.CreateDirectory(UserFolder);
            foreach (string file in files ?? Enumerable.Empty<string>())
            {
                try
                {
                    string text = PatLibrary.Decode(File.ReadAllBytes(file), Ansi(), out Encoding encoding);
                    List<PatEntry> entries = PatLibrary.Split(text);
                    if (entries.Count == 0)
                    {
                        problems.Add(Path.GetFileName(file) + ": không có mẫu nào");
                        continue;
                    }

                    foreach (PatEntry entry in entries)
                    {
                        File.WriteAllText(Path.Combine(UserFolder, entry.FileName), entry.Content, encoding);
                        added++;
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    problems.Add(Path.GetFileName(file) + ": " + ex.Message);
                }
            }

            if (added > 0)
            {
                EnsureSupportPath(UserFolder);
                Reset();
            }

            message = string.Join("; ", problems);
            return added;
        }

        /// <summary>
        /// Lưu MỘT mẫu (nội dung .pat) vào <see cref="UserFolder"/> là &lt;TÊN&gt;.pat — Lưu bộ chuẩn chép mẫu chưa có trong thư viện (19/12, spec settings/harvest.md). Đã có file → giữ nguyên, trả false.
        /// Ghi xong: thêm thư mục vào Support, đọc lại danh sách mẫu. Lỗi đĩa ném ra (lệnh báo).
        /// </summary>
        public static bool SaveUserPattern(string name, string content)
        {
            Directory.CreateDirectory(UserFolder);
            string path = Path.Combine(UserFolder, PatWriter.FileName(name));
            if (File.Exists(path))
            {
                return false;
            }

            File.WriteAllText(path, content, Ansi());
            EnsureSupportPath(UserFolder);
            Reset();
            return true;
        }

        /// <summary>Thư viện TP Arch đã có file &lt;TÊN&gt;.pat của mẫu này.</summary>
        public static bool InUserFolder(string name) =>
            !string.IsNullOrWhiteSpace(name) && File.Exists(Path.Combine(UserFolder, PatWriter.FileName(name)));

        /// <summary>
        /// Dựng lại định nghĩa mẫu từ nét của một hatch (mọi kiểu trừ User-defined; bỏ tỉ lệ / góc của hatch) — dùng khi máy không có file .pat của mẫu
        /// (hatch đối tác, mẫu công ty chép thêm vào acadiso.pat máy khác). Không có nét (SOLID…) → null.
        /// </summary>
        public static HatchPattern? FromHatch(Hatch hatch)
        {
            if (hatch is null || hatch.PatternType == HatchPatternType.UserDefined || string.IsNullOrWhiteSpace(hatch.PatternName)
                || hatch.NumberOfPatternDefinitions == 0)
            {
                return null;
            }

            var lines = new List<HatchLineFamily>();
            for (int i = 0; i < hatch.NumberOfPatternDefinitions; i++)
            {
                PatternDefinition definition = hatch.GetPatternDefinitionAt(i);
                lines.Add(new HatchLineFamily(definition.Angle * 180 / Math.PI, definition.BaseX, definition.BaseY,
                    definition.OffsetX, definition.OffsetY, definition.GetDashes().Cast<double>().ToArray()));
            }

            return PatWriter.FromDrawnLines(hatch.PatternName.Trim().ToUpperInvariant(), lines, hatch.PatternScale, hatch.PatternAngle * 180 / Math.PI);
        }

        /// <summary>Hatch đầu tiên trong bản vẽ (model, layout, định nghĩa block — không vào xref) dùng mẫu <paramref name="name"/> → định nghĩa mẫu dựng lại; không có → null.</summary>
        public static HatchPattern? FindInDrawing(Transaction tr, Database db, string name)
        {
            Autodesk.AutoCAD.Runtime.RXClass hatchClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Hatch));
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId recordId in table)
            {
                if (!(tr.GetObject(recordId, OpenMode.ForRead) is BlockTableRecord record) || record.IsFromExternalReference || record.IsDependent)
                {
                    continue;
                }

                foreach (ObjectId id in record)
                {
                    if (id.ObjectClass.IsDerivedFrom(hatchClass) && tr.GetObject(id, OpenMode.ForRead) is Hatch hatch
                        && string.Equals(hatch.PatternName?.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        HatchPattern? pattern = FromHatch(hatch);
                        if (pattern != null)
                        {
                            return pattern;
                        }
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Thư mục <see cref="UserFolder"/> có mẫu nhưng chưa nằm trong Support của AutoCAD (máy mới chép thư mục sang, AutoCAD đặt lại hồ sơ…) → thêm vào, để hatch
        /// vẽ bằng mẫu đó không lỗi. Chỉ THÊM một thư mục, không đổi gì khác của AutoCAD.
        /// </summary>
        public static void EnsureUserFolderOnSupportPath()
        {
            if (Directory.Exists(UserFolder) && Directory.EnumerateFiles(UserFolder, "*.pat").Any())
            {
                EnsureSupportPath(UserFolder);
            }
        }

        /// <summary>
        /// Định nghĩa mẫu ĐÚNG file AutoCAD dùng khi vẽ trong <paramref name="db"/>: mẫu người dùng = file riêng của nó; mẫu có sẵn = acadiso.pat nếu bản vẽ hệ mét
        /// (MEASUREMENT 1), acad.pat nếu hệ inch — hai file chênh nhau 25,4 lần. Không thấy → null.
        /// </summary>
        public static HatchPattern? Find(string? name, Database? db)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            string key = name!.Trim();
            IReadOnlyList<HatchPattern> all = GetPatterns(db);
            lock (Custom)
            {
                if (Custom.Contains(key))
                {
                    return all.FirstOrDefault(p => string.Equals(p.Name, key, StringComparison.OrdinalIgnoreCase));
                }
            }

            Database? source = db ?? HostApplicationServices.WorkingDatabase;
            string file = source is null || source.Measurement == MeasurementValue.Metric ? "acadiso.pat" : "acad.pat";
            if (PredefinedIn(file, db).TryGetValue(key, out HatchPattern? found))
            {
                return found;
            }

            return all.FirstOrDefault(p => string.Equals(p.Name, key, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Tỉ lệ hatch tự tính (ADR-0018): mật độ <paramref name="paperSpacingMm"/> trên giấy ở tỷ lệ 1:<paramref name="viewScale"/>.</summary>
        public static double ScaleFor(Database? db, string pattern, double paperSpacingMm, double viewScale, double fallbackScale) =>
            HatchDensity.Scale(Find(pattern, db), paperSpacingMm, viewScale, fallbackScale);

        private static Dictionary<string, HatchPattern> PredefinedIn(string file, Database? db)
        {
            lock (ByFile)
            {
                if (ByFile.TryGetValue(file, out Dictionary<string, HatchPattern>? cached))
                {
                    return cached;
                }

                var map = new Dictionary<string, HatchPattern>(StringComparer.OrdinalIgnoreCase);
                string? path = FindSupportFile(file, db);
                if (path is null)
                {
                    return map; // chưa đọc được (AutoCAD vừa mở) — không nhớ, lần sau thử lại
                }

                foreach (HatchPattern pattern in ReadFile(path))
                {
                    if (!map.ContainsKey(pattern.Name))
                    {
                        map.Add(pattern.Name, pattern);
                    }
                }

                ByFile[file] = map;
                return map;
            }
        }

        /// <summary>Quên danh sách đã đọc (sau khi thêm thư viện) — lần gọi sau đọc lại file.</summary>
        public static void Reset()
        {
            _patterns = null;
            _names = null;
            lock (ByFile)
            {
                ByFile.Clear();
            }
        }

        private static IEnumerable<HatchPattern> ReadCustom()
        {
            var folders = new List<string>();
            string prefix = (AcApp.GetSystemVariable("ACADPREFIX") as string) ?? string.Empty;
            folders.AddRange(prefix.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(f => f.Trim()));
            folders.Add(UserFolder);

            int count = 0;
            foreach (string folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                IEnumerable<string> files;
                try
                {
                    if (!Directory.Exists(folder))
                    {
                        continue;
                    }

                    files = Directory.EnumerateFiles(folder, "*.pat").ToList();
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    continue;
                }

                foreach (string file in files)
                {
                    string stem = Path.GetFileNameWithoutExtension(file);
                    if (string.Equals(stem, "acad", StringComparison.OrdinalIgnoreCase) || string.Equals(stem, "acadiso", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (++count > MaxCustomFiles)
                    {
                        yield break;
                    }

                    List<HatchPattern> patterns = ReadFile(file);
                    if (PatLibrary.IsSinglePatternFile(stem, patterns))
                    {
                        yield return patterns[0];
                    }
                }
            }
        }

        private static List<HatchPattern> ReadFile(string path)
        {
            try
            {
                return PatFileParser.Parse(PatLibrary.Decode(File.ReadAllBytes(path), Ansi(), out _));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return new List<HatchPattern>(); // file bị khóa / lỗi đọc: bỏ qua file này
            }
        }

        /// <summary>Mã chữ Windows của máy ("ngôn ngữ cho chương trình không Unicode") — AutoCAD đọc .pat không BOM theo mã này.</summary>
        private static Encoding Ansi()
        {
            if (_ansi != null)
            {
                return _ansi;
            }

            try
            {
#if NET8_0_OR_GREATER
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
#endif
                _ansi = Encoding.GetEncoding(GetACP());
            }
            catch (Exception)
            {
                _ansi = Encoding.Default;
            }

            return _ansi;
        }

        [DllImport("kernel32.dll")]
        private static extern int GetACP();

        /// <summary>Thêm thư mục vào Tùy chọn › Files › Support File Search Path (COM AcadPreferences, gọi qua phản chiếu — không cần thư viện COM).</summary>
        private static void EnsureSupportPath(string folder)
        {
            if (TPArch.Core.Persistence.TpaFolder.IsDevHome)
            {
                return; // AutoCAD thử: không ghi hồ sơ AutoCAD thật
            }

            object? preferences = null;
            object? files = null;
            try
            {
                preferences = AcApp.Preferences;
                files = preferences.GetType().InvokeMember("Files", BindingFlags.GetProperty, null, preferences, null);
                if (files is null)
                {
                    return;
                }

                string current = (files.GetType().InvokeMember("SupportPath", BindingFlags.GetProperty, null, files, null) as string) ?? string.Empty;
                string normalized = folder.TrimEnd('\\');
                bool present = current.Split(';').Any(p => string.Equals(p.Trim().TrimEnd('\\'), normalized, StringComparison.OrdinalIgnoreCase));
                if (!present)
                {
                    string updated = current.Length == 0 ? normalized : current.TrimEnd(';') + ";" + normalized;
                    files.GetType().InvokeMember("SupportPath", BindingFlags.SetProperty, null, files, new object[] { updated });
                }
            }
            catch (Exception)
            {
                // Không sửa được (chính sách công ty khóa hồ sơ…): mẫu vẫn xem trước được; vẽ hatch bằng mẫu đó có thể báo lỗi — người dùng tự thêm thư mục.
            }
            finally
            {
                if (files != null && Marshal.IsComObject(files))
                {
                    Marshal.ReleaseComObject(files);
                }

                if (preferences != null && Marshal.IsComObject(preferences))
                {
                    Marshal.ReleaseComObject(preferences);
                }
            }
        }

        private static string? FindSupportFile(string fileName, Database? db)
        {
            try
            {
                string path = HostApplicationServices.Current.FindFile(fileName, db ?? HostApplicationServices.WorkingDatabase, FindFileHint.Default);
                return string.IsNullOrEmpty(path) || !File.Exists(path) ? null : path;
            }
            catch (System.Exception)
            {
                return null; // FindFile ném lỗi khi không thấy file / chưa có bản vẽ làm việc
            }
        }
    }
}
