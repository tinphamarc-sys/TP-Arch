using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Bốn phần của thư viện cửa TP_Doors (spec walls/door-folder-library.md câu 1): mẫu rời mặt bằng / mặt đứng / mặt cắt + Bộ cửa (cả 3 mặt).
    /// Mã phần của mẫu rời trùng <see cref="DoorViewKind"/> (mb / md / mc).
    /// </summary>
    public static class DoorLibrarySection
    {
        public const string Plan = DoorViewKind.Plan;
        public const string Elevation = DoorViewKind.Elevation;
        public const string Section = DoorViewKind.Section;
        public const string Set = "bo";

        public static readonly IReadOnlyList<string> All = new[] { Plan, Elevation, Section, Set };

        /// <summary>Tên thư mục con của TP_Doors (số đầu để Explorer xếp đúng thứ tự; không dấu như spec).</summary>
        public static string Folder(string section)
        {
            switch (section)
            {
                case Plan:
                    return "1 Mat bang";
                case Elevation:
                    return "2 Mat dung";
                case Section:
                    return "3 Mat cat";
                default:
                    return "4 Bo cua";
            }
        }

        public static string Label(string section)
        {
            switch (section)
            {
                case Plan:
                    return "Mặt bằng";
                case Elevation:
                    return "Mặt đứng";
                case Section:
                    return "Mặt cắt";
                default:
                    return "Bộ cửa";
            }
        }

        /// <summary>Phần theo tên thư mục (không phân biệt hoa thường); null = thư mục khác.</summary>
        public static string? FromFolder(string? folder) =>
            All.FirstOrDefault(s => string.Equals(Folder(s), (folder ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase));

        public static bool IsView(string? section) => section == Plan || section == Elevation || section == Section;
    }

    /// <summary>Luật thư mục thư viện cửa TP_Doors: nhóm mặc định, tên file an toàn / không trùng, đường dẫn mẫu, chuyển thư viện cũ. Thuần, có test.</summary>
    public static class DoorFolderLibrary
    {
        public const string RootName = "TP_Doors";

        /// <summary>Block tự vẽ kiểu cũ (model có BlockName) — <c>TP_Doors\_Block\&lt;tên&gt;.dwg</c>.</summary>
        public const string BlockFolder = "_Block";

        public const string Extension = ".dwg";

        public const string DoorGroup = "Cửa đi";
        public const string WindowGroup = "Cửa sổ";
        public const string HoleGroup = "Ô trống";

        /// <summary>Nhóm tạo sẵn lần đầu trong mỗi phần (câu 3) — xóa / đổi tên được.</summary>
        public static readonly IReadOnlyList<string> DefaultGroups = new[] { DoorGroup, WindowGroup, HoleGroup };

        private const int MaxNameLength = 80;

        private static readonly HashSet<string> Reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        /// <summary>Nhóm hợp loại cửa cho mẫu mới (câu 3): cửa sổ / vách kính → Cửa sổ, lỗ thủng → Ô trống, còn lại → Cửa đi.</summary>
        public static string DefaultGroup(string? symbol)
        {
            switch (symbol)
            {
                case DoorSymbol.Window:
                case DoorSymbol.Glass:
                    return WindowGroup;
                case DoorSymbol.Hole:
                    return HoleGroup;
                default:
                    return DoorGroup;
            }
        }

        /// <summary>
        /// Tên dùng làm tên file / tên nhóm: bỏ ký tự Windows cấm (<c>&lt;&gt;:"/\|?*</c>, ký tự điều khiển), bỏ dấu chấm / cách ở cuối, tránh tên dành riêng (CON…),
        /// tối đa 80 ký tự. Giữ chữ có dấu. Rỗng → <paramref name="fallback"/>.
        /// </summary>
        public static string SafeName(string? name, string fallback = "Mau cua")
        {
            var sb = new StringBuilder();
            char[] invalid = { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };
            foreach (char c in (name ?? string.Empty).Trim())
            {
                sb.Append(c < 32 || invalid.Contains(c) ? '-' : c);
            }

            string safe = sb.ToString();
            if (safe.Length > MaxNameLength)
            {
                safe = safe.Substring(0, MaxNameLength);
            }

            safe = safe.TrimEnd('.', ' ').Trim();
            if (safe.Length == 0 || safe.All(c => c == '-'))
            {
                return fallback;
            }

            return Reserved.Contains(safe) ? safe + "_" : safe;
        }

        /// <summary>Tên chưa dùng trong <paramref name="taken"/> (so không phân biệt hoa thường — như tên file Windows): "Tên", "Tên (2)"...</summary>
        public static string UniqueName(string? name, IEnumerable<string> taken)
        {
            string baseName = SafeName(name);
            var set = new HashSet<string>(taken ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            if (!set.Contains(baseName))
            {
                return baseName;
            }

            for (int i = 2; ; i++)
            {
                string candidate = $"{baseName} ({i})";
                if (!set.Contains(candidate))
                {
                    return candidate;
                }
            }
        }

        public static string SectionPath(string root, string section) => Path.Combine(root, DoorLibrarySection.Folder(section));

        public static string GroupPath(string root, string section, string group) =>
            string.IsNullOrEmpty(group) ? SectionPath(root, section) : Path.Combine(SectionPath(root, section), group);

        public static string ItemPath(string root, string section, string group, string name) =>
            Path.Combine(GroupPath(root, section, group), SafeName(name) + Extension);

        /// <summary>
        /// Đọc vị trí của một file mẫu so với gốc: <c>&lt;phần&gt;\&lt;nhóm&gt;\&lt;tên&gt;.dwg</c> (file nằm thẳng trong thư mục phần → nhóm rỗng).
        /// False = không phải file mẫu (ngoài 4 phần, sâu hơn một nhóm, không phải .dwg).
        /// </summary>
        public static bool TryParse(string relativePath, out string section, out string group, out string name)
        {
            section = string.Empty;
            group = string.Empty;
            name = string.Empty;
            string[] parts = (relativePath ?? string.Empty).Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || parts.Length > 3 || !parts[parts.Length - 1].EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string? found = DoorLibrarySection.FromFolder(parts[0]);
            if (found is null)
            {
                return false;
            }

            section = found;
            group = parts.Length == 3 ? parts[1] : string.Empty;
            name = Path.GetFileNameWithoutExtension(parts[parts.Length - 1]);
            return name.Length > 0;
        }

        /// <summary>
        /// Chuyển thư viện cũ (<c>door-library.json</c>) sang Bộ cửa (câu 5): mỗi model một mục, nhóm theo kiểu ký hiệu, tên file không trùng trong nhóm.
        /// <paramref name="symbolOfType"/>: kiểu ký hiệu theo loại cửa khi model không ghi kiểu.
        /// </summary>
        public static List<DoorLibraryMigration> Migrate(DoorLibrary? old, Func<string, string> symbolOfType)
        {
            var result = new List<DoorLibraryMigration>();
            var taken = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (DoorModel model in old?.Models ?? new List<DoorModel>())
            {
                string symbol = DoorSymbol.IsValid(model.Symbol) ? model.Symbol : symbolOfType(model.DoorTypeId ?? string.Empty);
                string group = DefaultGroup(symbol);
                if (!taken.TryGetValue(group, out List<string>? names))
                {
                    taken[group] = names = new List<string>();
                }

                string name = UniqueName(model.Name, names);
                names.Add(name);
                DoorModel copy = model.Clone();
                copy.Name = name;
                result.Add(new DoorLibraryMigration(group, name, DoorLibraryRecord.ForSet(copy)));
            }

            return result;
        }
    }

    /// <summary>Một model cũ chuyển sang Bộ cửa: nhóm + tên file + dữ liệu.</summary>
    public sealed class DoorLibraryMigration
    {
        public DoorLibraryMigration(string group, string name, DoorLibraryRecord entry)
        {
            Group = group;
            Name = name;
            Entry = entry;
        }

        public string Group { get; }

        public string Name { get; }

        public DoorLibraryRecord Entry { get; }
    }

    /// <summary>
    /// Dữ liệu một mẫu trong thư viện TP_Doors — ghi vào NOD XRecord <c>TPA_DOORLIB</c> của chính file .dwg (nguồn chuẩn, spec câu "Hệ quả").
    /// Mẫu rời: <see cref="Sample"/> (+ <see cref="Placement"/> cho mặt bằng). Bộ cửa: <see cref="Model"/> (Style.Samples đủ 3 mặt + vị trí trong tường + thông số cửa).
    /// Tên hiển thị = tên file (đổi tên trong Explorer vẫn đúng); <see cref="Name"/> chỉ là tên lúc ghi.
    /// </summary>
    [DataContract]
    public sealed class DoorLibraryRecord
    {
        public const int CurrentVersion = 1;

        public DoorLibraryRecord()
        {
            SetDefaults();
        }

        [DataMember(Name = "version", Order = 1)]
        public int Version { get; set; }

        [DataMember(Name = "id", Order = 2)]
        public string Id { get; set; } = null!;

        /// <summary>Phần (<see cref="DoorLibrarySection"/>): mb / md / mc / bo.</summary>
        [DataMember(Name = "kind", Order = 3)]
        public string Kind { get; set; } = null!;

        [DataMember(Name = "name", Order = 4)]
        public string Name { get; set; } = null!;

        [DataMember(Name = "note", Order = 5, EmitDefaultValue = false)]
        public string? Note { get; set; }

        [DataMember(Name = "sample", Order = 6, EmitDefaultValue = false)]
        public DoorSample? Sample { get; set; }

        /// <summary>Mẫu mặt bằng rời: vị trí trong tường (<see cref="DoorDepthPlacement"/>).</summary>
        [DataMember(Name = "placement", Order = 7, EmitDefaultValue = false)]
        public string? Placement { get; set; }

        [DataMember(Name = "model", Order = 8, EmitDefaultValue = false)]
        public DoorModel? Model { get; set; }

        /// <summary>Giờ sửa (ISO 8601, giờ máy) — hiện trong thư viện.</summary>
        [DataMember(Name = "modified", Order = 9, EmitDefaultValue = false)]
        public string? Modified { get; set; }

        public bool IsSet => Kind == DoorLibrarySection.Set;

        public static DoorLibraryRecord ForPart(string view, string name, DoorSample sample, string? placement = null) => new DoorLibraryRecord
        {
            Id = Guid.NewGuid().ToString("D"),
            Kind = DoorLibrarySection.IsView(view) ? view : DoorLibrarySection.Elevation,
            Name = name ?? string.Empty,
            Sample = Copy(sample),
            Placement = view == DoorViewKind.Plan ? DoorDepthPlacement.Normalize(placement) : null,
        };

        /// <summary>Bộ cửa từ một model (id của bộ = id model — cửa đã đặt theo model cũ vẫn nhận ra).</summary>
        public static DoorLibraryRecord ForSet(DoorModel model)
        {
            if (model is null)
            {
                throw new ArgumentNullException(nameof(model));
            }

            DoorModel copy = model.Clone();
            copy.Style.Normalize();
            return new DoorLibraryRecord { Id = copy.Id, Kind = DoorLibrarySection.Set, Name = copy.Name, Note = copy.Note, Model = copy };
        }

        /// <summary>Mẫu của một mặt: mẫu rời đúng mặt → chính nó; Bộ cửa → mặt tương ứng; khác → null.</summary>
        public DoorSample? SampleOf(string view) => IsSet ? Model?.Style.Sample(view) : Kind == view ? Sample : null;

        /// <summary>Vị trí trong tường đi kèm (mặt bằng rời / Bộ cửa); rỗng = không có.</summary>
        public string PlacementOrEmpty => IsSet ? Model?.Style.DepthPlacement ?? string.Empty : Kind == DoorViewKind.Plan ? Placement ?? string.Empty : string.Empty;

        /// <summary>Kích thước hiển thị: Bộ cửa = R × C của model; mẫu rời = khung mẫu (mặt bằng: rộng × sâu trong tường).</summary>
        public (double Width, double Height) Size
        {
            get
            {
                if (IsSet)
                {
                    return Model is null ? (0, 0) : (Model.Width, Model.Height);
                }

                if (Sample is null)
                {
                    return (0, 0);
                }

                return Kind == DoorViewKind.Plan ? (Sample.Width, Sample.Depth) : (Sample.Width, Sample.Height);
            }
        }

        public DoorLibraryRecord Clone(bool newId = false)
        {
            DoorLibraryRecord copy = JsonCodec.Deserialize<DoorLibraryRecord>(JsonCodec.Serialize(this));
            if (newId)
            {
                copy.Id = Guid.NewGuid().ToString("D");
                if (copy.Model != null)
                {
                    copy.Model.Id = copy.Id;
                }
            }

            return copy;
        }

        /// <summary>Lỗi dữ liệu (rỗng = dùng được).</summary>
        public IReadOnlyList<string> Validate()
        {
            var errors = new List<string>();
            if (!DoorLibrarySection.All.Contains(Kind))
            {
                errors.Add($"Phần \"{Kind}\" không hợp lệ.");
            }
            else if (IsSet)
            {
                if (Model is null)
                {
                    errors.Add("Bộ cửa thiếu dữ liệu cửa.");
                }
                else
                {
                    errors.AddRange(Model.Validate());
                }
            }
            else if (Sample is null || Sample.Shapes.Count == 0)
            {
                errors.Add("Mẫu chưa có nét.");
            }

            return errors;
        }

        private static DoorSample Copy(DoorSample sample) =>
            JsonCodec.Deserialize<DoorSample>(JsonCodec.Serialize(sample ?? throw new ArgumentNullException(nameof(sample))));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Kind ??= DoorLibrarySection.Set;
            Name ??= string.Empty;
            if (Model != null && Id.Length == 0)
            {
                Id = Model.Id;
            }

            if (Id.Length == 0)
            {
                Id = Guid.NewGuid().ToString("D");
            }

            if (Model != null)
            {
                Model.Id = Id; // id bộ = id model (cửa đã đặt nhận ra model)
            }
        }

        private void SetDefaults()
        {
            Version = CurrentVersion;
            Id = string.Empty;
            Kind = DoorLibrarySection.Set;
            Name = string.Empty;
        }
    }

    /// <summary>
    /// Bộ nhớ đệm đọc thư mục TP_Doors (<c>%AppData%\TPArch\door-library-cache.json</c>): đường dẫn tương đối + cỡ + giờ sửa → dữ liệu mẫu.
    /// Chỉ mở .dwg mới / đổi (Google Drive đổi trên máy khác → giờ sửa khác → đọc lại).
    /// </summary>
    [DataContract]
    public sealed class DoorLibraryCache
    {
        public const int CurrentVersion = 1;

        public DoorLibraryCache()
        {
            SetDefaults();
        }

        [DataMember(Name = "version", Order = 1)]
        public int Version { get; set; }

        /// <summary>Thư mục gốc lúc ghi — gốc khác → bỏ hết (đổi đường dẫn).</summary>
        [DataMember(Name = "root", Order = 2)]
        public string Root { get; set; } = null!;

        [DataMember(Name = "files", Order = 3)]
        public List<DoorLibraryCacheItem> Files { get; set; } = null!;

        /// <summary>Dữ liệu đã đọc của file nếu cỡ + giờ sửa còn khớp; null = phải đọc lại.</summary>
        public DoorLibraryCacheItem? Lookup(string relativePath, long size, long ticks) =>
            Files.FirstOrDefault(f => string.Equals(f.Path, relativePath, StringComparison.OrdinalIgnoreCase) && f.Size == size && f.Ticks == ticks);

        public void Put(string relativePath, long size, long ticks, DoorLibraryRecord? entry)
        {
            Files.RemoveAll(f => string.Equals(f.Path, relativePath, StringComparison.OrdinalIgnoreCase));
            Files.Add(new DoorLibraryCacheItem { Path = relativePath, Size = size, Ticks = ticks, Entry = entry });
        }

        /// <summary>Bỏ mục của file không còn (đã xóa / dời). Trả về số mục bỏ.</summary>
        public int Prune(IEnumerable<string> existing)
        {
            var set = new HashSet<string>(existing ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            return Files.RemoveAll(f => !set.Contains(f.Path));
        }

        /// <summary>Gốc khác (đổi đường dẫn / máy khác) → bộ nhớ trống cho gốc mới.</summary>
        public DoorLibraryCache For(string root)
        {
            if (string.Equals(Root, root, StringComparison.OrdinalIgnoreCase))
            {
                return this;
            }

            return new DoorLibraryCache { Root = root };
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Root ??= string.Empty;
            Files = (Files ?? new List<DoorLibraryCacheItem>()).Where(f => f != null && !string.IsNullOrEmpty(f.Path)).ToList();
        }

        private void SetDefaults()
        {
            Version = CurrentVersion;
            Root = string.Empty;
            Files = new List<DoorLibraryCacheItem>();
        }
    }

    [DataContract]
    public sealed class DoorLibraryCacheItem
    {
        [DataMember(Name = "path", Order = 1)]
        public string Path { get; set; } = string.Empty;

        [DataMember(Name = "size", Order = 2)]
        public long Size { get; set; }

        [DataMember(Name = "ticks", Order = 3)]
        public long Ticks { get; set; }

        /// <summary>null = file không có dữ liệu TP-Arch (chưa chuẩn hóa).</summary>
        [DataMember(Name = "entry", Order = 4, EmitDefaultValue = false)]
        public DoorLibraryRecord? Entry { get; set; }
    }
}

namespace TPArch.Core.Walls
{
    /// <summary>Khóa NOD XRecord chứa dữ liệu mẫu trong file .dwg của thư viện TP_Doors.</summary>
    public static class DoorLibraryRecordStorage
    {
        public const string DataType = "tpa.doorlib";

        public const string Key = "TPA_DOORLIB";

        public static readonly EnvelopeSerializer<DoorLibraryRecord> Serializer = new EnvelopeSerializer<DoorLibraryRecord>(DataType, DoorLibraryRecord.CurrentVersion);
    }
}
