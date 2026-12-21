using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;

namespace TPArch.Core.Persistence
{
    /// <summary>
    /// Cây thư mục TP Arch của người dùng (spec docs/specs/settings/tp-arch-folder.md, ADR-0031): một thư mục mang theo được (Google Drive, chép sang máy khác) chứa
    /// thư viện, bộ tiêu chuẩn, mẫu và thiết lập cá nhân. Chỉ tên + kế hoạch chép — đọc / ghi đĩa ở <see cref="TpaFolder"/>.
    /// </summary>
    public static class TpaFolderLayout
    {
        /// <summary>Tên thư mục tool tự tạo lần đầu trong Documents.</summary>
        public const string DefaultName = "TP Arch";

        /// <summary>Dấu nhận thư mục TP Arch + bộ tiêu chuẩn đang dùng (<see cref="TpaFolderInfo"/>).</summary>
        public const string MarkerFile = "tparch.json";

        public const string Library = "Thư viện";
        public const string Standards = "Tiêu chuẩn";
        public const string Templates = "Mẫu";
        public const string Settings = "Thiết lập";

        public const string Doors = "Cửa";
        public const string Symbols = "Ký hiệu";
        public const string Furniture = "Nội thất";
        public const string Hatch = "Hatch";
        public const string Dim = "Dim";
        public const string Moldings = "Chỉ trần";
        public const string Skirtings = "Len chân tường";

        public const string Grids = "Lưới trục";
        public const string Levels = "Cao độ";
        public const string Projects = "Dự án";
        public const string Deploy = "Triển khai";
        public const string Backups = "Sao lưu";

        /// <summary>Mọi thư mục tool tạo sẵn (đường dẫn tương đối, cha trước con).</summary>
        public static IReadOnlyList<string[]> Folders { get; } = new[]
        {
            new[] { Library }, new[] { Library, Doors }, new[] { Library, Symbols }, new[] { Library, Furniture }, new[] { Library, Hatch },
            new[] { Library, Dim }, new[] { Library, Moldings }, new[] { Library, Skirtings },
            new[] { Standards },
            new[] { Templates }, new[] { Templates, Grids }, new[] { Templates, Levels }, new[] { Templates, Projects }, new[] { Templates, Projects, Backups },
            new[] { Templates, Deploy },
            new[] { Settings },
        };

        /// <summary>Nhánh cấp một — có một trong số này (hoặc <see cref="MarkerFile"/>) là thư mục đã có dữ liệu TP Arch.</summary>
        public static IReadOnlyList<string> Branches { get; } = new[] { Library, Standards, Templates, Settings };

        /// <summary>
        /// Hai tên thư mục là một: không phân biệt hoa thường và dạng Unicode (chữ có dấu dựng sẵn / tổ hợp — thư mục tạo trên macOS hoặc qua Google Drive có thể ở dạng tổ hợp).
        /// </summary>
        public static bool SameName(string? a, string? b) =>
            string.Equals(Normal(a), Normal(b), StringComparison.OrdinalIgnoreCase);

        /// <summary>Thư mục có dữ liệu TP Arch: có dấu <see cref="MarkerFile"/> hoặc một nhánh đã biết trong <paramref name="entryNames"/> (tên file / thư mục cấp một).</summary>
        public static bool HasData(IEnumerable<string> entryNames) =>
            (entryNames ?? Enumerable.Empty<string>()).Any(n => SameName(n, MarkerFile) || Branches.Any(b => SameName(n, b)));

        /// <summary>
        /// Chép dữ liệu cũ (trước 16/12 nằm rải rác ở <c>%AppData%\TPArch</c> + thư viện cửa riêng) vào thư mục TP Arch: nguồn tuyệt đối → đích tương đối.
        /// <paramref name="appData"/> = <c>%AppData%\TPArch</c>; <paramref name="doorRoot"/> = thư mục thư viện cửa đang dùng (rỗng = không có).
        /// </summary>
        public static IReadOnlyList<CopyStep> LegacyPlan(string appData, string? doorRoot)
        {
            var steps = new List<CopyStep>
            {
                new CopyStep(Join(appData, "state.json"), new[] { Settings, "state.json" }, false),
                new CopyStep(Join(appData, "ui.json"), new[] { Settings, "ui.json" }, false),
                new CopyStep(Join(appData, "commands.json"), new[] { Settings, "commands.json" }, false),
                new CopyStep(Join(appData, "shortcuts.json"), new[] { Settings, "shortcuts.json" }, false),
                new CopyStep(Join(appData, "recent-folder.txt"), new[] { Settings, "recent-folder.txt" }, false),
                new CopyStep(Join(appData, "Symbols"), new[] { Library, Symbols }, true),
                new CopyStep(Join(appData, "Furniture"), new[] { Library, Furniture }, true),
                new CopyStep(Join(appData, "Hatch"), new[] { Library, Hatch }, true),
                new CopyStep(Join(appData, "Grids"), new[] { Templates, Grids }, true),
                new CopyStep(Join(appData, "Levels"), new[] { Templates, Levels }, true),
                new CopyStep(Join(appData, "Templates"), new[] { Templates, Projects }, true),
                new CopyStep(Join(appData, "Backups"), new[] { Templates, Projects, Backups }, true),
                new CopyStep(Join(appData, "RoomDeploy"), new[] { Templates, Deploy }, true),
            };
            if (!string.IsNullOrWhiteSpace(doorRoot))
            {
                steps.Add(new CopyStep(doorRoot!, new[] { Library, Doors }, true));
            }

            return steps;
        }

        /// <summary>Chép cả thư mục TP Arch đang dùng sang thư mục mới (đổi thư mục, người dùng bấm Chép): mỗi nhánh cấp một + dấu nhận.</summary>
        public static IReadOnlyList<CopyStep> MovePlan(string currentRoot) =>
            Branches.Select(b => new CopyStep(Join(currentRoot, b), new[] { b }, true))
                .Concat(new[] { new CopyStep(Join(currentRoot, MarkerFile), new[] { MarkerFile }, false) })
                .ToList();

        /// <summary>
        /// Thư mục trong hồ sơ / template dự án (.tpaproj — đường dẫn tương đối kiểu cũ của <c>%AppData%\TPArch</c>, giữ nguyên để hồ sơ cũ / mới đọc chung) → thư mục trong TP Arch.
        /// <c>DoorLibrary/</c> (thư viện cửa kiểu cũ) không có ở đây — vẫn ở <c>%AppData%\TPArch\DoorLibrary</c> để bước chuyển cũ đọc.
        /// </summary>
        public static IReadOnlyList<KeyValuePair<string, string[]>> PackageFolders { get; } = new[]
        {
            new KeyValuePair<string, string[]>("Symbols", new[] { Library, Symbols }),
            new KeyValuePair<string, string[]>("Furniture", new[] { Library, Furniture }),
            new KeyValuePair<string, string[]>("RoomDeploy", new[] { Templates, Deploy }),
        };

        /// <summary>Đường dẫn trong hồ sơ (vd. <c>Symbols/level-marks.json</c>) → (thư mục TP Arch, phần còn lại); không thuộc thư mục nào → null.</summary>
        public static KeyValuePair<string[], string>? PackageTarget(string? relativePath)
        {
            string path = (relativePath ?? string.Empty).Trim().Replace('\\', '/');
            int slash = path.IndexOf('/');
            if (slash <= 0 || slash == path.Length - 1)
            {
                return null;
            }

            string head = path.Substring(0, slash);
            foreach (KeyValuePair<string, string[]> folder in PackageFolders)
            {
                if (string.Equals(folder.Key, head, StringComparison.OrdinalIgnoreCase))
                {
                    return new KeyValuePair<string[], string>(folder.Value, path.Substring(slash + 1));
                }
            }

            return null;
        }

        /// <summary>Tên file của một bộ tiêu chuẩn (bỏ ký tự Windows không cho phép, gộp khoảng trắng); rỗng → null.</summary>
        public static string? StandardsFileName(string? name)
        {
            string clean = CleanName(name);
            return clean.Length == 0 ? null : clean + ".json";
        }

        /// <summary>Tên bộ gọn: bỏ ký tự cấm trong tên file, gộp khoảng trắng, bỏ dấu chấm / khoảng trắng hai đầu.</summary>
        public static string CleanName(string? name)
        {
            var sb = new StringBuilder();
            foreach (char c in (name ?? string.Empty).Normalize(NormalizationForm.FormC))
            {
                sb.Append(InvalidNameChars.IndexOf(c) >= 0 || char.IsControl(c) ? ' ' : c);
            }

            string joined = string.Join(" ", sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            return joined.Trim().Trim('.').Trim();
        }

        private const string InvalidNameChars = "\\/:*?\"<>|";

        private static string Normal(string? name) => (name ?? string.Empty).Normalize(NormalizationForm.FormC);

        private static string Join(string folder, string name) => System.IO.Path.Combine(folder ?? string.Empty, name);
    }

    /// <summary>Một bước chép: nguồn tuyệt đối (file hoặc thư mục) → đích tương đối trong thư mục TP Arch.</summary>
    public sealed class CopyStep
    {
        public CopyStep(string source, string[] target, bool isFolder)
        {
            Source = source ?? string.Empty;
            Target = target ?? Array.Empty<string>();
            IsFolder = isFolder;
        }

        public string Source { get; }

        public IReadOnlyList<string> Target { get; }

        public bool IsFolder { get; }
    }

    /// <summary>Nội dung <see cref="TpaFolderLayout.MarkerFile"/>.</summary>
    [DataContract]
    public sealed class TpaFolderInfo
    {
        public const int CurrentVersion = 1;

        [DataMember(Name = "version", Order = 0)]
        public int Version { get; set; } = CurrentVersion;

        /// <summary>Bộ tiêu chuẩn đang dùng (tên, không đuôi); rỗng = tiêu chuẩn gốc của tool.</summary>
        [DataMember(Name = "standards", Order = 1)]
        public string Standards { get; set; } = string.Empty;

        public static TpaFolderInfo Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new TpaFolderInfo();
            }

            try
            {
                TpaFolderInfo info = JsonCodec.Deserialize<TpaFolderInfo>(json!);
                info.Standards ??= string.Empty;
                return info;
            }
            catch (Exception)
            {
                return new TpaFolderInfo();
            }
        }

        public string Serialize() => JsonCodec.Serialize(this);
    }
}
