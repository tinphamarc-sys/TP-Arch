using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TPArch.Core.Persistence;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Mẫu dim hút từ bản vẽ (mục KIỂU DIM, spec docs/specs/settings/dim-style.md): mỗi mẫu một file <c>&lt;tên&gt;.json</c> trong <c>TP Arch\Thư viện\Dim</c>
    /// (thông số trên giấy, <see cref="DimStyleSpec.Sample"/> = tên mẫu). Ghi khi bấm Lưu; cùng tên → ghi đè.
    /// </summary>
    public static class DimSampleLibrary
    {
        public const string Extension = ".json";

        /// <summary>Mọi mẫu trong thư mục, xếp theo tên; file hỏng bỏ qua; thư mục chưa có → rỗng.</summary>
        public static IReadOnlyList<DimStyleSpec> ReadAll(string folder)
        {
            var samples = new List<DimStyleSpec>();
            try
            {
                if (!Directory.Exists(folder))
                {
                    return samples;
                }

                foreach (string file in Directory.GetFiles(folder, "*" + Extension))
                {
                    DimStyleSpec? spec = Read(file);
                    if (spec != null)
                    {
                        samples.Add(spec);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // thư mục lỗi → những mẫu đã đọc được
            }

            return samples.GroupBy(s => s.Sample, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
                .OrderBy(s => s.Sample, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        /// <summary>Ghi mẫu (file tạm rồi thay); tên rỗng → không ghi, trả null. Trả tên đã ghi.</summary>
        public static string? Write(string folder, DimStyleSpec spec)
        {
            if (spec is null)
            {
                return null;
            }

            string name = TpaFolderLayout.CleanName(spec.Sample);
            if (name.Length == 0)
            {
                return null;
            }

            Directory.CreateDirectory(folder);
            DimStyleSpec copy = DimStyleRules.Clone(spec);
            copy.Sample = name;
            string path = Path.Combine(folder, name + Extension);
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonCodec.Serialize(copy), new UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            File.Move(temp, path);
            return name;
        }

        private static DimStyleSpec? Read(string file)
        {
            try
            {
                DimStyleSpec spec = JsonCodec.Deserialize<DimStyleSpec>(File.ReadAllText(file, Encoding.UTF8));
                if (spec is null)
                {
                    return null;
                }

                if (string.IsNullOrWhiteSpace(spec.Sample))
                {
                    spec.Sample = Path.GetFileNameWithoutExtension(file).Normalize(NormalizationForm.FormC);
                }

                return spec;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
