using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TPArch.Core.Persistence;

namespace TPArch.Core.Interior
{
    /// <summary>
    /// Biên dạng chỉ trần của người dùng: mỗi mẫu một file <c>&lt;mã&gt;.json</c> trong <c>TP Arch\Thư viện\Chỉ trần</c> (<see cref="TpaFolder.MoldingsFolder"/>). Mẫu tool không ghi ra đĩa
    /// (<see cref="MoldingProfiles.BuiltIn"/>). Ghi file tạm rồi thay; file hỏng bỏ qua.
    /// </summary>
    public static class MoldingLibraryStore
    {
        public const string Extension = ".json";

        /// <summary>Mẫu tool + mẫu của người dùng (<see cref="MoldingLibraryRules.Merge"/>).</summary>
        public static List<MoldingProfile> All(string folder) => MoldingLibraryRules.Merge(ReadUser(folder));

        public static List<MoldingProfile> ReadUser(string folder)
        {
            var result = new List<MoldingProfile>();
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                {
                    return result;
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

            return result;
        }

        /// <summary>Ghi mẫu của người dùng (cùng mã → ghi đè). Mã rỗng / trùng mẫu tool → không ghi, trả null; ngược lại trả mã đã ghi.</summary>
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

            Directory.CreateDirectory(folder);
            MoldingProfile copy = profile.Clone();
            copy.Code = code;
            string path = Path.Combine(folder, code + Extension);
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonCodec.Serialize(copy), new UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            File.Move(temp, path);
            return code;
        }

        /// <summary>Xóa mẫu của người dùng (mẫu tool → false).</summary>
        public static bool Delete(string folder, string code)
        {
            if (MoldingProfiles.IsBuiltIn(code) || string.IsNullOrWhiteSpace(code) || !Directory.Exists(folder))
            {
                return false;
            }

            string? file = Directory.GetFiles(folder, "*" + Extension)
                .FirstOrDefault(f => TpaFolderLayout.SameName(Path.GetFileNameWithoutExtension(f), TpaFolderLayout.CleanName(code)));
            if (file is null)
            {
                return false;
            }

            File.Delete(file);
            return true;
        }

        /// <summary>Đổi mã: ghi mã mới rồi xóa file mã cũ. Mã mới trùng mẫu khác / mẫu tool → false.</summary>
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

            if (Write(folder, profile) is null)
            {
                return false;
            }

            if (!same)
            {
                Delete(folder, oldCode);
            }

            return true;
        }
    }
}
