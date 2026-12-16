using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TPArch.Core.Persistence;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Các bộ tiêu chuẩn trong một thư mục (<c>TP Arch\Tiêu chuẩn</c> — spec settings/tp-arch-folder.md, ADR-0031): liệt kê, đọc, ghi (file tạm rồi thay), đổi tên.
    /// Bộ đang dùng ghi trong <c>tparch.json</c> (<see cref="TpaFolderInfo.Standards"/>). Chỉ đọc / ghi file — xóa vào Thùng rác ở lớp Windows.
    /// </summary>
    public static class StandardsLibrary
    {
        /// <summary>Tên các bộ trong <paramref name="folder"/> (theo tên, không phân biệt hoa thường); thư mục chưa có / lỗi → rỗng.</summary>
        public static IReadOnlyList<string> Names(string folder)
        {
            try
            {
                if (!Directory.Exists(folder))
                {
                    return Array.Empty<string>();
                }

                return Directory.GetFiles(folder, "*" + StandardsSets.Extension)
                    .Select(f => StandardsSets.NameOf(f).Normalize(NormalizationForm.FormC))
                    .Where(n => n.Length > 0)
                    .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return Array.Empty<string>();
            }
        }

        /// <summary>Đường dẫn file của bộ <paramref name="name"/>: file đã có (kể cả khác dạng Unicode / hoa thường) → file đó; chưa → tên gọn + .json. Tên rỗng → null.</summary>
        public static string? FileOf(string folder, string? name)
        {
            string? fileName = TpaFolderLayout.StandardsFileName(name);
            if (fileName is null)
            {
                return null;
            }

            string clean = StandardsSets.NameOf(fileName);
            try
            {
                if (Directory.Exists(folder))
                {
                    foreach (string file in Directory.GetFiles(folder, "*" + StandardsSets.Extension))
                    {
                        if (TpaFolderLayout.SameName(StandardsSets.NameOf(file), clean))
                        {
                            return file;
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // đọc thư mục lỗi → đường dẫn theo tên
            }

            return Path.Combine(folder, fileName);
        }

        public static bool Exists(string folder, string? name)
        {
            string? file = FileOf(folder, name);
            return file != null && File.Exists(file);
        }

        /// <summary>Bộ đang dùng: tên trong tparch.json nếu file còn; không thì bộ đầu tiên; thư mục trống → null (= tiêu chuẩn gốc của tool).</summary>
        public static string? ActiveName(string folder, string? recorded)
        {
            if (!string.IsNullOrWhiteSpace(recorded) && Exists(folder, recorded))
            {
                return Display(folder, recorded!);
            }

            IReadOnlyList<string> names = Names(folder);
            return names.Count > 0 ? names[0] : null;
        }

        /// <summary>Đọc bộ <paramref name="name"/>; không có → null; file hỏng / bản mới hơn tool → <see cref="InvalidDataException"/>.</summary>
        public static ProjectSettings? Read(string folder, string? name)
        {
            string? file = FileOf(folder, name);
            if (file is null || !File.Exists(file))
            {
                return null;
            }

            return StandardsSets.Parse(File.ReadAllText(file, Encoding.UTF8));
        }

        /// <summary>Ghi bộ <paramref name="name"/> (tạo thư mục nếu thiếu; ghi file tạm rồi thay — lỗi giữa chừng không làm hỏng bộ cũ). Trả về tên đã gọn.</summary>
        public static string Write(string folder, string name, ProjectSettings settings)
        {
            string file = FileOf(folder, name) ?? throw new ArgumentException("Tên bộ tiêu chuẩn trống.", nameof(name));
            Directory.CreateDirectory(folder);
            string temp = file + ".tmp";
            File.WriteAllText(temp, StandardsSets.Serialize(settings), new UTF8Encoding(false));
            if (File.Exists(file))
            {
                File.Delete(file);
            }

            File.Move(temp, file);
            return StandardsSets.NameOf(file);
        }

        /// <summary>Đổi tên bộ. Tên mới trống / trùng bộ khác → <see cref="ArgumentException"/> (lời báo tiếng Việt). Trả về tên mới đã gọn.</summary>
        public static string Rename(string folder, string oldName, string newName)
        {
            string? from = FileOf(folder, oldName);
            if (from is null || !File.Exists(from))
            {
                throw new ArgumentException("Không còn bộ \"" + oldName + "\".", nameof(oldName));
            }

            string clean = TpaFolderLayout.CleanName(newName);
            if (clean.Length == 0)
            {
                throw new ArgumentException("Tên bộ trống.", nameof(newName));
            }

            string to = Path.Combine(folder, clean + StandardsSets.Extension);
            bool sameFile = TpaFolderLayout.SameName(StandardsSets.NameOf(from), clean);
            if (!sameFile && Exists(folder, clean))
            {
                throw new ArgumentException("Đã có bộ \"" + clean + "\".", nameof(newName));
            }

            if (sameFile)
            {
                // chỉ đổi hoa thường / dạng Unicode: đi vòng qua tên tạm (Windows không phân biệt hoa thường)
                string temp = from + ".rename";
                File.Move(from, temp);
                File.Move(temp, to);
            }
            else
            {
                File.Move(from, to);
            }

            return clean;
        }

        /// <summary>Tên chưa dùng: "Tên", trùng → "Tên (2)", "Tên (3)"…</summary>
        public static string UniqueName(string folder, string? wanted)
        {
            string clean = TpaFolderLayout.CleanName(wanted);
            if (clean.Length == 0)
            {
                clean = StandardsSets.DefaultName;
            }

            if (!Exists(folder, clean))
            {
                return clean;
            }

            for (int i = 2; ; i++)
            {
                string candidate = clean + " (" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
                if (!Exists(folder, candidate))
                {
                    return candidate;
                }
            }
        }

        private static string Display(string folder, string name)
        {
            string? file = FileOf(folder, name);
            return file is null ? name : StandardsSets.NameOf(file).Normalize(NormalizationForm.FormC);
        }
    }
}
