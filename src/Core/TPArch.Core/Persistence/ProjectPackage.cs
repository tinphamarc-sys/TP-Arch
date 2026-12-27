using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Interop;

namespace TPArch.Core.Persistence
{
    /// <summary>
    /// Hồ sơ dự án TP-Arch (file <c>.tpaproj</c>, spec docs/specs/project/project-package.md, người dùng yêu cầu 27/10): MỌI thiết lập tool của một dự án —
    /// các bản ghi của bản vẽ (Named Objects Dictionary: thông tin dự án + tầng + lưới, ⚙ Tiêu chuẩn, kiểu tường / cửa / cột / dầm / sàn, kịch bản bản vẽ…)
    /// + thư viện cá nhân trong %AppData%\TPArch (cửa, đồ nội thất, ký hiệu, mẫu lưới…). Máy khác bấm Nạp → đủ thiết lập như máy này.
    /// </summary>
    [DataContract]
    public sealed class ProjectPackage
    {
        public const string FormatName = "tpa.package";

        public const int CurrentVersion = 1;

        [DataMember(Name = "format", Order = 1)]
        public string Format { get; set; } = FormatName;

        [DataMember(Name = "version", Order = 2)]
        public int Version { get; set; } = CurrentVersion;

        /// <summary>Thời điểm lưu (ISO 8601, UTC).</summary>
        [DataMember(Name = "created", Order = 3)]
        public string Created { get; set; } = string.Empty;

        /// <summary>Phiên bản TP-Arch lúc lưu.</summary>
        [DataMember(Name = "tool", Order = 4)]
        public string Tool { get; set; } = string.Empty;

        /// <summary>Tên file bản vẽ nguồn (chỉ để hiện).</summary>
        [DataMember(Name = "drawing", Order = 5)]
        public string Drawing { get; set; } = string.Empty;

        [DataMember(Name = "projectName", Order = 6)]
        public string ProjectName { get; set; } = string.Empty;

        [DataMember(Name = "records", Order = 7)]
        public List<PackageRecord> Records { get; set; } = new List<PackageRecord>();

        [DataMember(Name = "files", Order = 8)]
        public List<PackageFile> Files { get; set; } = new List<PackageFile>();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Format ??= string.Empty;
            Created ??= string.Empty;
            Tool ??= string.Empty;
            Drawing ??= string.Empty;
            ProjectName ??= string.Empty;
            Records ??= new List<PackageRecord>();
            Files ??= new List<PackageFile>();
            Records.RemoveAll(r => r is null);
            Files.RemoveAll(f => f is null);
        }
    }

    /// <summary>Một bản ghi của bản vẽ (khóa NOD + phong bì dữ liệu nguyên vẹn — nạp lại thì migration của từng loại tự chạy).</summary>
    [DataContract]
    public sealed class PackageRecord
    {
        [DataMember(Name = "key", Order = 1)]
        public string Key { get; set; } = string.Empty;

        [DataMember(Name = "type", Order = 2)]
        public string Type { get; set; } = string.Empty;

        [DataMember(Name = "schemaVersion", Order = 3)]
        public int SchemaVersion { get; set; }

        [DataMember(Name = "payload", Order = 4)]
        public string Payload { get; set; } = string.Empty;

        public static PackageRecord From(string key, DataEnvelope envelope) =>
            new PackageRecord { Key = key, Type = envelope.Type, SchemaVersion = envelope.SchemaVersion, Payload = envelope.Payload };

        public DataEnvelope ToEnvelope() => new DataEnvelope(Type, SchemaVersion, Payload);
    }

    /// <summary>Một file thư viện cá nhân (đường dẫn tương đối trong %AppData%\TPArch, dùng '/'; nội dung base64).</summary>
    [DataContract]
    public sealed class PackageFile
    {
        [DataMember(Name = "path", Order = 1)]
        public string Path { get; set; } = string.Empty;

        [DataMember(Name = "data", Order = 2)]
        public string Data { get; set; } = string.Empty;

        public static PackageFile From(string relativePath, byte[] content) =>
            new PackageFile { Path = ProjectPackages.Normalize(relativePath), Data = Convert.ToBase64String(content ?? Array.Empty<byte>()) };

        public byte[] Bytes() => Convert.FromBase64String(Data ?? string.Empty);
    }

    /// <summary>Quy tắc hồ sơ dự án: chọn bản ghi / file nào, đọc / ghi file, mô tả, về mặc định. Thuần — test <c>ProjectPackageTests</c>.</summary>
    public static class ProjectPackages
    {
        public const string Extension = ".tpaproj";

        public const string FileFilter = "Mẫu dự án TP-Arch (*.tpaproj)|*.tpaproj";

        /// <summary>Thư mục sao lưu tự động trong %AppData%\TPArch (không đưa vào hồ sơ).</summary>
        public const string BackupFolder = "Backups";

        /// <summary>Thư mục template dự án trên máy trong %AppData%TPArch (V5) — không đưa vào hồ sơ / bản sao lưu (mỗi template đã là một hồ sơ).</summary>
        public const string TemplateFolder = "Templates";

        /// <summary>File nhớ thư mục xuất / nạp hồ sơ gần nhất trong %AppData%\TPArch (riêng từng máy, không đưa vào hồ sơ).</summary>
        public const string RecentFolderFile = "recent-folder.txt";

        /// <summary>File lớn hơn (byte) không đưa vào hồ sơ.</summary>
        public const long MaxFileBytes = 50L * 1024 * 1024;

        /// <summary>Bản ghi riêng của TỪNG file bản vẽ (mục lục vân tay, nhật ký đối tác, số đếm bước Ctrl+Z) — không mang sang dự án / máy khác.</summary>
        public static readonly IReadOnlyCollection<string> FileOnlyKeys = new[] { "TPA_INDEX", "TPA_CHANGELOG", UndoGroups.StepKey };

        /// <summary>"Về mặc định của tool": ⚙ Tiêu chuẩn + kịch bản bản vẽ. Giữ thông tin dự án, tầng, lưới, kiểu tường / cửa / cấu kiện và mọi đối tượng.</summary>
        public static readonly IReadOnlyCollection<string> ResetKeys = new[] { "TPA_SETTINGS", "TPA_VIEWTEMPLATES" };

        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["TPA_PROJECT"] = "thông tin dự án, tầng & cao độ, lưới trục",
            ["TPA_SETTINGS"] = "⚙ Tiêu chuẩn (tỷ lệ, vật liệu, layer, đặt tên, dim, ký hiệu tag, khung tên)",
            ["TPA_WALLTYPES"] = "kiểu tường",
            ["TPA_DOORTYPES"] = "kiểu cửa",
            ["TPA_COLUMNTYPES"] = "kiểu cột",
            ["TPA_BEAMTYPES"] = "kiểu dầm",
            ["TPA_SLABTYPES"] = "kiểu sàn",
            ["TPA_LINTELS"] = "lanh tô",
            ["TPA_VIEWTEMPLATES"] = "kịch bản bản vẽ",
            ["TPA_GRID_LAST"] = "lưới dùng lần cuối",
        };

        /// <summary>Bản ghi NOD có đưa vào hồ sơ không: khóa của TP-Arch ("TPA_…"), trừ bản ghi riêng từng file.</summary>
        public static bool IncludeKey(string? key) =>
            !string.IsNullOrEmpty(key) && key!.StartsWith("TPA_", StringComparison.OrdinalIgnoreCase)
            && !FileOnlyKeys.Contains(key, StringComparer.OrdinalIgnoreCase);

        /// <summary>File thư viện cá nhân có đưa vào hồ sơ không: đường dẫn an toàn, không phải thư mục sao lưu.</summary>
        public static bool IncludeFile(string? relativePath)
        {
            string path = Normalize(relativePath);
            return IsSafeRelativePath(path) && !path.StartsWith(BackupFolder + "/", StringComparison.OrdinalIgnoreCase)
                && !path.StartsWith(TemplateFolder + "/", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(path, RecentFolderFile, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Đường dẫn tương đối hợp lệ để GHI khi nạp (không tuyệt đối, không "..", không ổ đĩa) — chặn file hồ sơ lạ ghi ra ngoài thư mục TP-Arch.</summary>
        public static bool IsSafeRelativePath(string? relativePath)
        {
            string path = Normalize(relativePath);
            if (path.Length == 0 || path.StartsWith("/", StringComparison.Ordinal) || path.Contains(":"))
            {
                return false;
            }

            return path.Split('/').All(part => part.Length > 0 && part != "." && part != "..");
        }

        /// <summary>Đường dẫn tương đối dùng '/'.</summary>
        public static string Normalize(string? relativePath) => (relativePath ?? string.Empty).Trim().Replace('\\', '/');

        public static string Serialize(ProjectPackage package) => JsonCodec.Serialize(package ?? throw new ArgumentNullException(nameof(package)));

        /// <summary>Đọc file hồ sơ; không phải hồ sơ TP-Arch / phiên bản mới hơn tool → <see cref="InvalidDataException"/> (lời báo tiếng Việt).</summary>
        public static ProjectPackage Deserialize(string json)
        {
            ProjectPackage package;
            try
            {
                package = JsonCodec.Deserialize<ProjectPackage>(json ?? string.Empty);
            }
            catch (Exception ex) when (!(ex is InvalidDataException))
            {
                throw new InvalidDataException("File không phải mẫu dự án TP-Arch (đọc không được).", ex);
            }

            if (package is null || !string.Equals(package.Format, ProjectPackage.FormatName, StringComparison.Ordinal))
            {
                throw new InvalidDataException("File không phải mẫu dự án TP-Arch.");
            }

            if (package.Version > ProjectPackage.CurrentVersion)
            {
                throw new InvalidDataException("Hồ sơ lưu bằng TP-Arch mới hơn — cập nhật TP-Arch trên máy này rồi nạp lại.");
            }

            return package;
        }

        /// <summary>Tên dễ đọc của một bản ghi.</summary>
        public static string DisplayName(string key) => Names.TryGetValue(key ?? string.Empty, out string? name) ? name : key ?? string.Empty;

        /// <summary>Mô tả ngắn: "Dự án …, lưu 27/10/2026 10:30 — 6 mục thiết lập (…), 14 file thư viện cá nhân".</summary>
        public static string Describe(ProjectPackage package)
        {
            if (package is null)
            {
                throw new ArgumentNullException(nameof(package));
            }

            var text = new StringBuilder();
            text.Append(package.ProjectName.Length > 0 ? $"Dự án \"{package.ProjectName}\"" : "Hồ sơ dự án");
            if (DateTime.TryParse(package.Created, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime created))
            {
                text.Append(", lưu ").Append(created.ToLocalTime().ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture));
            }

            if (package.Drawing.Length > 0)
            {
                text.Append(" từ ").Append(package.Drawing);
            }

            text.Append($" — {package.Records.Count} mục thiết lập");
            List<string> known = package.Records.Select(r => DisplayName(r.Key)).Where(n => !n.StartsWith("TPA_", StringComparison.Ordinal)).ToList();
            if (known.Count > 0)
            {
                text.Append(" (").Append(string.Join("; ", known)).Append(')');
            }

            text.Append($", {package.Files.Count} file thư viện cá nhân.");
            return text.ToString();
        }

        /// <summary>
        /// Thư mục mở sẵn của hộp chọn file hồ sơ: thư mục dùng lần trước (nếu còn) → thư mục bản vẽ → rỗng (để AutoCAD tự chọn).
        /// <paramref name="exists"/> kiểm tra thư mục có trên máy (truyền <c>Directory.Exists</c>).
        /// </summary>
        public static string PickFolder(string? remembered, string? drawingFolder, Func<string, bool> exists)
        {
            if (exists is null)
            {
                throw new ArgumentNullException(nameof(exists));
            }

            foreach (string? folder in new[] { remembered, drawingFolder })
            {
                if (!string.IsNullOrWhiteSpace(folder) && exists(folder!.Trim()))
                {
                    return folder.Trim();
                }
            }

            return string.Empty;
        }

        /// <summary>File hồ sơ chọn sẵn khi nạp: file .tpaproj sửa gần nhất trong danh sách (đường dẫn, thời điểm sửa); không có → null.</summary>
        public static string? NewestPackage(IEnumerable<KeyValuePair<string, DateTime>> files) =>
            (files ?? Enumerable.Empty<KeyValuePair<string, DateTime>>())
                .Where(f => !string.IsNullOrEmpty(f.Key) && f.Key.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => f.Value)
                .Select(f => (string?)f.Key)
                .FirstOrDefault();

        /// <summary>Tên file gợi ý khi lưu: tên dự án (bỏ ký tự cấm) hoặc tên bản vẽ + đuôi .tpaproj.</summary>
        public static string SuggestFileName(string? projectName, string? drawingName)
        {
            string name = string.IsNullOrWhiteSpace(projectName) ? Path.GetFileNameWithoutExtension(drawingName ?? string.Empty) : projectName!.Trim();
            foreach (char c in Path.GetInvalidFileNameChars().Concat(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' }))
            {
                name = name.Replace(c, '_');
            }

            return (name.Length == 0 ? "Du an TP-Arch" : name) + Extension;
        }
    }
}
