using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TPArch.Core.Persistence;

namespace TPArch.Core.Interior
{
    /// <summary>
    /// Biên dạng chỉ trần của người dùng: mỗi mẫu một file <c>&lt;mã&gt;.json</c> trong <c>TP Arch\Thư viện\Chỉ trần</c> (<see cref="TpaFolder.MoldingsFolder"/>) — file ngay trong thư mục =
    /// bộ "Của tôi", mỗi THƯ MỤC CON = một bộ (catalog nhà cung cấp…, người dùng chốt 21/12). Mẫu tool không ghi ra đĩa (<see cref="MoldingProfiles.BuiltIn"/>). Ghi file tạm rồi thay;
    /// file hỏng bỏ qua.
    /// </summary>
    public static class MoldingLibraryStore
    {
        public const string Extension = ".json";

        /// <summary>Mẫu tool + mẫu của người dùng (<see cref="MoldingLibraryRules.Merge"/>).</summary>
        public static List<MoldingProfile> All(string folder, string? place = null) => MoldingLibraryRules.Merge(ReadUser(folder), place);

        /// <summary>Mẫu của người dùng ở mọi bộ ("Của tôi" trước, rồi các bộ theo tên); <see cref="MoldingProfile.Set"/> = bộ chứa.</summary>
        public static List<MoldingProfile> ReadUser(string folder)
        {
            var result = new List<MoldingProfile>();
            ReadSet(folder, string.Empty, result);
            foreach (string set in Sets(folder))
            {
                ReadSet(Path.Combine(folder, set), set, result);
            }

            return result;
        }

        /// <summary>Tên các bộ (thư mục con), xếp theo tên.</summary>
        public static List<string> Sets(string folder)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                {
                    return new List<string>();
                }

                return Directory.GetDirectories(folder).Select(d => Path.GetFileName(d).Normalize(NormalizationForm.FormC))
                    .Where(n => n.Length > 0 && !n.StartsWith(".", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return new List<string>();
            }
        }

        /// <summary>Tạo bộ mới (thư mục con); trả tên đã làm sạch, null = tên rỗng.</summary>
        public static string? CreateSet(string folder, string name)
        {
            string clean = TpaFolderLayout.CleanName(name ?? string.Empty);
            if (clean.Length == 0 || string.Equals(clean, MoldingLibraryRules.ToolSet, StringComparison.Ordinal))
            {
                return null;
            }

            Directory.CreateDirectory(Path.Combine(folder, clean));
            return clean;
        }

        /// <summary>Thư mục của một bộ (rỗng = "Của tôi").</summary>
        public static string SetFolder(string folder, string? set) =>
            string.IsNullOrEmpty(set) || string.Equals(set, MoldingLibraryRules.ToolSet, StringComparison.Ordinal) ? folder : Path.Combine(folder, TpaFolderLayout.CleanName(set!));

        /// <summary>Ghi mẫu của người dùng vào bộ của nó (<see cref="MoldingProfile.Set"/>; cùng mã → ghi đè). Mã rỗng / trùng mẫu tool → không ghi, trả null; ngược lại trả mã đã ghi.</summary>
        public static string? Write(string folder, MoldingProfile profile)
        {
            if (profile is null || MoldingProfiles.IsBuiltIn(profile.Code))
            {
                return null;
            }

            string code = TpaFolderLayout.CleanName(profile.Code);
            if (code.Length == 0 || profile.Points.Count < 3)
            {
                return null;
            }

            string target = SetFolder(folder, profile.Set);
            Directory.CreateDirectory(target);
            MoldingProfile copy = profile.Clone();
            copy.Code = code;
            string path = Path.Combine(target, code + Extension);
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonCodec.Serialize(copy), new UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            File.Move(temp, path);
            return code;
        }

        /// <summary>Xóa mẫu của người dùng (tìm ở mọi bộ; mẫu tool → false).</summary>
        public static bool Delete(string folder, string code)
        {
            if (MoldingProfiles.IsBuiltIn(code) || string.IsNullOrWhiteSpace(code) || string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                return false;
            }

            string? file = Files(folder).FirstOrDefault(f => TpaFolderLayout.SameName(Path.GetFileNameWithoutExtension(f), TpaFolderLayout.CleanName(code)));
            if (file is null)
            {
                return false;
            }

            File.Delete(file);
            return true;
        }

        /// <summary>Đổi mã: ghi mã mới (cùng bộ) rồi xóa file mã cũ. Mã mới trùng mẫu khác / mẫu tool → false.</summary>
        public static bool Rename(string folder, string oldCode, MoldingProfile profile)
        {
            if (profile is null || MoldingProfiles.IsBuiltIn(oldCode) || MoldingProfiles.IsBuiltIn(profile.Code))
            {
                return false;
            }

            bool same = TpaFolderLayout.SameName(TpaFolderLayout.CleanName(oldCode), TpaFolderLayout.CleanName(profile.Code));
            if (!same && ReadUser(folder).Any(p => TpaFolderLayout.SameName(p.Code, profile.Code)))
            {
                return false;
            }

            if (!same)
            {
                Delete(folder, oldCode);
            }

            return Write(folder, profile) != null;
        }

        private static IEnumerable<string> Files(string folder)
        {
            var files = new List<string>();
            try
            {
                files.AddRange(Directory.GetFiles(folder, "*" + Extension));
                foreach (string set in Sets(folder))
                {
                    files.AddRange(Directory.GetFiles(Path.Combine(folder, set), "*" + Extension));
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // thư mục lỗi → những file đã thấy
            }

            return files;
        }

        private static void ReadSet(string folder, string set, List<MoldingProfile> result)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                {
                    return;
                }

                foreach (string file in Directory.GetFiles(folder, "*" + Extension))
                {
                    try
                    {
                        MoldingProfile? profile = JsonCodec.Deserialize<MoldingProfile>(File.ReadAllText(file, Encoding.UTF8));
                        if (profile != null && profile.Points.Count >= 3)
                        {
                            if (string.IsNullOrWhiteSpace(profile.Code))
                            {
                                profile.Code = Path.GetFileNameWithoutExtension(file).Normalize(NormalizationForm.FormC);
                            }

                            profile.Set = set;
                            result.Add(profile);
                        }
                    }
                    catch (Exception)
                    {
                        // file hỏng → bỏ qua
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // thư mục lỗi → những mẫu đã đọc được
            }
        }
    }
}
