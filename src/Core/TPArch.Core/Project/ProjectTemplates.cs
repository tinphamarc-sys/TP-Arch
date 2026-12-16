using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TPArch.Core.Components;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Các NHÓM của template dự án (V5, spec docs/specs/ui/free-drawing.md câu 5 + V5-1 → V5-4): nạp template = bảng tick nhóm, nhóm tick lấy theo template, nhóm bỏ tick
    /// giữ của bản vẽ. Thứ tự = thứ tự hiện trên bảng.
    /// </summary>
    public static class TemplateGroups
    {
        public const string Layers = "layers";

        public const string Materials = "materials";

        public const string Text = "text";

        public const string Symbols = "symbols";

        public const string Types = "types";

        public const string Deploy = "deploy";

        public const string TitleBlock = "titleblock";

        /// <summary>Bảng cao độ (V5-2): nhóm riêng, mặc định KHÔNG tick — tầng là của từng công trình.</summary>
        public const string Levels = "levels";

        public static readonly IReadOnlyList<string> All = new[] { Layers, Materials, Text, Symbols, Types, Deploy, TitleBlock, Levels };

        public static string Title(string? id) => id switch
        {
            Layers => "Layer, nét",
            Materials => "Vật liệu, hatch",
            Text => "Chữ, dim, tỷ lệ",
            Symbols => "Ký hiệu, tag, đặt tên",
            Types => "Kiểu tường, cửa, cấu kiện",
            Deploy => "Mẫu triển khai",
            TitleBlock => "Khung tên",
            Levels => "Bảng cao độ",
            _ => id ?? string.Empty,
        };

        /// <summary>Tick sẵn lần đầu (sau đó nhớ lựa chọn của người dùng trên máy): mọi nhóm trừ Bảng cao độ.</summary>
        public static bool OnByDefault(string? id) => id != Levels;
    }

    /// <summary>Một dòng của bảng tick nhóm: nhóm có trong template + tóm tắt ngắn thứ sẽ lấy.</summary>
    public sealed class TemplateGroupInfo
    {
        public TemplateGroupInfo(string id, string summary)
        {
            Id = id;
            Title = TemplateGroups.Title(id);
            Summary = summary ?? string.Empty;
        }

        public string Id { get; }

        public string Title { get; }

        public string Summary { get; }
    }

    /// <summary>
    /// Template dự án (V5): cùng định dạng file với hồ sơ dự án (<see cref="ProjectPackage"/>, đuôi .tpaproj — hồ sơ cũ vẫn nạp được) nhưng CHỈ gồm thiết lập dùng lại
    /// được giữa các dự án, chia theo <see cref="TemplateGroups"/>; không gồm thông tin dự án, lưới, hình đã vẽ, bản ghi riêng từng file (mặt bằng đã quét, sổ trục cos…).
    /// Nạp: danh sách (layer, vật liệu, kiểu…) TRÙNG MÃ lấy theo template, mục khác của bản vẽ GIỮ (V5-3 — không đối tượng nào mất kiểu); thư viện trên máy chỉ THÊM
    /// mục / file chưa có (V5-4). Thuần — test <c>ProjectTemplatesTests</c>.
    /// </summary>
    public static class ProjectTemplates
    {
        /// <summary>Thư mục template trên máy trong %AppData%\TPArch (dùng ở mọi bản vẽ — V5-1).</summary>
        public const string Folder = ProjectPackages.TemplateFolder;

        /// <summary>Bản ghi của bản vẽ có trong template (danh sách đóng — bản ghi mới của tool KHÔNG tự vào template).</summary>
        public static readonly IReadOnlyList<string> RecordKeys = new[]
        {
            SettingsStorage.DictionaryKey, ProjectStorage.Key, WallTypeStorage.Key, DoorTypeStorage.Key, ColumnTypeStorage.Key, BeamTypeStorage.Key, SlabTypeStorage.Key,
            LintelStorage.Key, ScenarioStorage.TemplatesKey,
        };

        private static readonly IReadOnlyList<string> TypeKeys = new[]
        {
            WallTypeStorage.Key, DoorTypeStorage.Key, ColumnTypeStorage.Key, BeamTypeStorage.Key, SlabTypeStorage.Key, LintelStorage.Key,
        };

        private const string SymbolsFolder = "Symbols/";

        private const string DoorFolder = "DoorLibrary/";

        private const string FurnitureFolder = "Furniture/";

        private const string DeployFolder = "RoomDeploy/";

        private const string LevelMarksFile = SymbolsFolder + "level-marks.json";

        private const string TagSymbolsFile = SymbolsFolder + "tag-symbols.json";

        private const string DeploySymbolsFile = SymbolsFolder + "deploy-symbols.json";

        private const string DoorLibraryFile = DoorFolder + "door-library.json";

        private const string PresetsFile = DeployFolder + "presets.json";

        private const string NotesFile = DeployFolder + "notes.json";

        /// <summary>
        /// Nhóm của một file thư viện trên máy (đường dẫn tương đối trong %AppData%\TPArch); null = không thuộc template (thiết lập cá nhân: phím tắt, ui.json, state.json,
        /// lưới đã lưu, bản sao lưu, file tạm .bak / .bad-*).
        /// </summary>
        public static string? GroupOfFile(string? relativePath)
        {
            string path = ProjectPackages.Normalize(relativePath);
            if (!ProjectPackages.IsSafeRelativePath(path))
            {
                return null;
            }

            bool dwg = path.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase);
            if (Under(path, SymbolsFolder))
            {
                return dwg || Same(path, LevelMarksFile) || Same(path, TagSymbolsFile) || Same(path, DeploySymbolsFile) ? TemplateGroups.Symbols : null;
            }

            if (Under(path, DoorFolder))
            {
                return dwg || Same(path, DoorLibraryFile) ? TemplateGroups.Types : null;
            }

            if (Under(path, FurnitureFolder))
            {
                return dwg ? TemplateGroups.Types : null;
            }

            if (Under(path, DeployFolder))
            {
                return Same(path, PresetsFile) || Same(path, NotesFile) ? TemplateGroups.Deploy : null;
            }

            return null;
        }

        /// <summary>
        /// Template từ bản vẽ đang mở: <paramref name="full"/> = hồ sơ đủ của bản vẽ (mọi bản ghi + file thư viện); <paramref name="settings"/> = ⚙ Tiêu chuẩn ĐANG DÙNG (bản
        /// vẽ chưa lưu → mặc định máy); <paramref name="project"/> = khung công trình đang dùng. Bản ghi bản vẽ chưa lưu (đang dùng mặc định) được ghi rõ vào template —
        /// template tự đủ, nạp ở đâu cũng ra đúng thứ đang thấy lúc lưu. Không mang thông tin dự án / lưới. <paramref name="backup"/> (bản sao lưu tool tự ghi trước khi nạp):
        /// giữ cả Bảng cao độ TRỐNG để khôi phục xóa được tầng template vừa thêm.
        /// </summary>
        public static ProjectPackage Create(ProjectPackage full, ProjectSettings settings, ProjectModel? project, bool backup = false)
        {
            if (full is null)
            {
                throw new ArgumentNullException(nameof(full));
            }

            if (settings is null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (project != null)
            {
                // Khối Khung tên của tab Dự án (kiểu C 15/12) nằm trong thông tin dự án → chép vào nhóm Khung tên của template (trống → giữ giá trị ⚙ cũ).
                settings = SettingsStorage.Clone(settings);
                TitleBlockSettings title = settings.TitleBlock;
                title.Company = TitleBlockSettings.Pick(project.Info.Company, title.Company);
                title.Author = TitleBlockSettings.Pick(project.Info.Author, title.Author);
                title.Lead = TitleBlockSettings.Pick(project.Info.Lead, title.Lead);
                title.Checker = TitleBlockSettings.Pick(project.Info.Checker, title.Checker);
                title.Phase = TitleBlockSettings.Pick(project.Info.Phase, title.Phase);
            }

            ProjectPackage template = Defaults(settings);
            template.Created = full.Created;
            template.Tool = full.Tool;
            template.Drawing = full.Drawing;
            foreach (PackageRecord record in full.Records)
            {
                if (TypeKeys.Contains(record.Key) || record.Key == ScenarioStorage.TemplatesKey)
                {
                    template.Records.RemoveAll(r => r.Key == record.Key);
                    template.Records.Add(record);
                }
            }

            if (project != null && (backup || project.Levels.Count > 0))
            {
                var levels = new ProjectModel { DefaultBeamDepth = project.DefaultBeamDepth, Levels = project.Levels.Select(l => l.Clone()).ToList() };
                template.Records.Add(PackageRecord.From(ProjectStorage.Key, ProjectStorage.Serializer.Wrap(levels)));
            }

            template.Files.AddRange(full.Files.Where(f => GroupOfFile(f.Path) != null));
            return template;
        }

        /// <summary>"Gốc" = template dựng sẵn của tool: ⚙ Tiêu chuẩn mặc định của máy (standards/) + kiểu / kịch bản / lanh tô mặc định. Không có Bảng cao độ, không thư viện.</summary>
        public static ProjectPackage Defaults(ProjectSettings defaults)
        {
            if (defaults is null)
            {
                throw new ArgumentNullException(nameof(defaults));
            }

            var package = new ProjectPackage();
            package.Records.Add(PackageRecord.From(SettingsStorage.DictionaryKey, SettingsStorage.Serializer.Wrap(defaults)));
            package.Records.Add(PackageRecord.From(WallTypeStorage.Key, WallTypeStorage.Serializer.Wrap(new WallTypeSet { Types = WallTypeRules.Defaults(defaults) })));
            package.Records.Add(PackageRecord.From(DoorTypeStorage.Key, DoorTypeStorage.Serializer.Wrap(new DoorTypeSet { Types = DoorTypeRules.Defaults(defaults) })));
            package.Records.Add(PackageRecord.From(ColumnTypeStorage.Key, ColumnTypeStorage.Serializer.Wrap(new ColumnTypeSet { Types = ColumnRules.Defaults() })));
            package.Records.Add(PackageRecord.From(BeamTypeStorage.Key, BeamTypeStorage.Serializer.Wrap(new BeamTypeSet { Types = BeamRules.Defaults() })));
            package.Records.Add(PackageRecord.From(SlabTypeStorage.Key, SlabTypeStorage.Serializer.Wrap(new SlabTypeSet { Types = SlabRules.Defaults() })));
            package.Records.Add(PackageRecord.From(LintelStorage.Key, LintelStorage.Serializer.Wrap(new LintelSettings())));
            package.Records.Add(PackageRecord.From(ScenarioStorage.TemplatesKey, ScenarioStorage.Templates.Wrap(new ViewTemplateSet { Items = ScenarioRules.Defaults() })));
            return package;
        }

        /// <summary>
        /// Các nhóm CÓ trong template (theo thứ tự bảng) kèm tóm tắt — nhóm template không có thì không hiện. <paramref name="exact"/> (khôi phục bản sao lưu): Bảng cao độ
        /// hiện cả khi bản sao lưu không có tầng nào (khôi phục = về lại lúc chưa có tầng).
        /// </summary>
        public static List<TemplateGroupInfo> Describe(ProjectPackage template, bool exact = false)
        {
            if (template is null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            var groups = new List<TemplateGroupInfo>();
            ProjectSettings? settings = Read(template, SettingsStorage.DictionaryKey, SettingsStorage.Serializer);
            int Files(string group) => template.Files.Count(f => GroupOfFile(f.Path) == group && f.Path.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase));
            if (settings != null)
            {
                groups.Add(new TemplateGroupInfo(TemplateGroups.Layers, $"{settings.Layers.Count} layer"));
                groups.Add(new TemplateGroupInfo(TemplateGroups.Materials, $"{settings.Materials.Count} vật liệu"));
                groups.Add(new TemplateGroupInfo(TemplateGroups.Text, $"1:{N(settings.DrawingScale)} · chữ {N(settings.PaperTextHeightMm)} mm"));
            }

            int symbols = Files(TemplateGroups.Symbols);
            if (settings != null || symbols > 0)
            {
                groups.Add(new TemplateGroupInfo(TemplateGroups.Symbols, Join(settings != null ? "tag tường, cửa" : null, symbols > 0 ? $"{symbols} ký hiệu tự vẽ" : null)));
            }

            int types = Count(template, WallTypeStorage.Key, WallTypeStorage.Serializer, s => s.Types.Count)
                + Count(template, DoorTypeStorage.Key, DoorTypeStorage.Serializer, s => s.Types.Count)
                + Count(template, ColumnTypeStorage.Key, ColumnTypeStorage.Serializer, s => s.Types.Count)
                + Count(template, BeamTypeStorage.Key, BeamTypeStorage.Serializer, s => s.Types.Count)
                + Count(template, SlabTypeStorage.Key, SlabTypeStorage.Serializer, s => s.Types.Count);
            int blocks = Files(TemplateGroups.Types);
            if (types > 0 || blocks > 0 || template.Records.Any(r => r.Key == LintelStorage.Key))
            {
                groups.Add(new TemplateGroupInfo(TemplateGroups.Types, Join(types > 0 ? $"{types} kiểu" : null, blocks > 0 ? $"{blocks} block thư viện" : null)));
            }

            int scenarios = Count(template, ScenarioStorage.TemplatesKey, ScenarioStorage.Templates, s => s.Items.Count);
            int presets = LibraryCount<RoomDeployPresetSet>(template, PresetsFile, s => s.Presets.Count);
            if (scenarios > 0 || presets > 0 || settings != null)
            {
                groups.Add(new TemplateGroupInfo(TemplateGroups.Deploy,
                    Join(scenarios > 0 ? $"{scenarios} kịch bản" : null, presets > 0 ? $"{presets} mẫu phòng" : null, settings != null ? "cấu tạo sàn, trần" : null)));
            }

            if (settings != null)
            {
                groups.Add(new TemplateGroupInfo(TemplateGroups.TitleBlock, settings.TitleBlock.Company.Trim()));
            }

            ProjectModel? project = Read(template, ProjectStorage.Key, ProjectStorage.Serializer);
            if (project != null && project.Levels.Count > 0)
            {
                List<BuildingLevel> sorted = ProjectRules.Sorted(project.Levels);
                groups.Add(new TemplateGroupInfo(TemplateGroups.Levels,
                    $"{sorted.Count} tầng · {ProjectRules.FormatCos(sorted[0].Elevation)} → {ProjectRules.FormatCos(sorted[sorted.Count - 1].Elevation)}"));
            }
            else if (project != null && exact)
            {
                groups.Add(new TemplateGroupInfo(TemplateGroups.Levels, "chưa có tầng"));
            }

            return groups;
        }

        /// <summary>
        /// Nạp các nhóm tick của template vào bản vẽ → các bản ghi PHẢI GHI (khóa → phong bì); bản ghi không đổi thì không có trong kết quả (không tạo bước UNDO thừa, mục 33).
        /// <paramref name="settings"/> = ⚙ Tiêu chuẩn đang dùng của bản vẽ, <paramref name="project"/> = khung công trình đang dùng, <paramref name="records"/> = bản ghi đang có
        /// trong bản vẽ (thiếu = đang dùng mặc định). <paramref name="exact"/> (khôi phục bản sao lưu của CHÍNH bản vẽ): danh sách lấy đúng như template, không gộp.
        /// Hình đã vẽ không đổi — người dùng bấm ⟳ khi muốn vẽ lại theo thiết lập mới.
        /// </summary>
        public static Dictionary<string, DataEnvelope> Apply(ProjectSettings settings, ProjectModel project, IReadOnlyDictionary<string, DataEnvelope> records,
            ProjectPackage template, ICollection<string> groups, bool exact = false)
        {
            if (settings is null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (project is null)
            {
                throw new ArgumentNullException(nameof(project));
            }

            if (template is null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            records ??= new Dictionary<string, DataEnvelope>();
            groups ??= Array.Empty<string>();
            var result = new Dictionary<string, DataEnvelope>(StringComparer.Ordinal);
            ProjectSettings? source = Read(template, SettingsStorage.DictionaryKey, SettingsStorage.Serializer);
            ProjectSettings next = SettingsStorage.Clone(settings);
            bool Has(string group) => groups.Contains(group);

            if (source != null)
            {
                if (Has(TemplateGroups.Layers))
                {
                    next.Layers = MergeBy(next.Layers, source.Layers, l => l.Id, exact);
                }

                if (Has(TemplateGroups.Materials))
                {
                    next.Materials = MergeBy(next.Materials, source.Materials, m => m.Id, exact);
                    next.SeenMaterials = (next.SeenMaterials ?? new List<string>()).Union(source.SeenMaterials ?? new List<string>()).ToList();
                }

                if (Has(TemplateGroups.Text))
                {
                    next.DrawingScale = source.DrawingScale;
                    next.PaperTextHeightMm = source.PaperTextHeightMm;
                    next.Dim = source.Dim;
                    next.Grid = source.Grid;
                }

                if (Has(TemplateGroups.Symbols))
                {
                    next.TagSymbols = source.TagSymbols;
                    next.Naming = source.Naming;
                }

                if (Has(TemplateGroups.Types))
                {
                    next.DoorTypes = MergeBy(next.DoorTypes, source.DoorTypes, d => d.Id, exact);
                    if (!Has(TemplateGroups.Materials))
                    {
                        // Kiểu của template dùng vật liệu bản vẽ chưa có → thêm vật liệu đó (chỉ thêm, không đè) để kiểu vẽ ra đúng hatch.
                        next.Materials.AddRange(source.Materials.Where(m => next.Materials.All(have => !SameKey(have.Id, m.Id))));
                    }
                }

                if (Has(TemplateGroups.Deploy))
                {
                    next.Construction = source.Construction;
                }

                if (Has(TemplateGroups.TitleBlock))
                {
                    next.TitleBlock = source.TitleBlock;
                }

                if (Has(TemplateGroups.Levels))
                {
                    next.Levels = source.Levels;
                    next.WallHeight = source.WallHeight;
                }

                if (JsonCodec.Serialize(next) != JsonCodec.Serialize(settings))
                {
                    result[SettingsStorage.DictionaryKey] = SettingsStorage.Serializer.Wrap(next);
                }
            }

            if (Has(TemplateGroups.Types))
            {
                Types(result, records, template, WallTypeStorage.Key, WallTypeStorage.Serializer, s => s.Types, (s, list) => s.Types = list,
                    () => new WallTypeSet { Types = WallTypeRules.Defaults(settings) }, t => t.Code, t => t.Id, (t, id) => t.Id = id, exact);
                Types(result, records, template, DoorTypeStorage.Key, DoorTypeStorage.Serializer, s => s.Types, (s, list) => s.Types = list,
                    () => new DoorTypeSet { Types = DoorTypeRules.Defaults(settings) }, t => t.Code, t => t.Id, (t, id) => t.Id = id, exact);
                Types(result, records, template, ColumnTypeStorage.Key, ColumnTypeStorage.Serializer, s => s.Types, (s, list) => s.Types = list,
                    () => new ColumnTypeSet { Types = ColumnRules.Defaults() }, t => t.Code, t => t.Id, (t, id) => t.Id = id, exact);
                Types(result, records, template, BeamTypeStorage.Key, BeamTypeStorage.Serializer, s => s.Types, (s, list) => s.Types = list,
                    () => new BeamTypeSet { Types = BeamRules.Defaults() }, t => t.Code, t => t.Id, (t, id) => t.Id = id, exact);
                Types(result, records, template, SlabTypeStorage.Key, SlabTypeStorage.Serializer, s => s.Types, (s, list) => s.Types = list,
                    () => new SlabTypeSet { Types = SlabRules.Defaults() }, t => t.Code, t => t.Id, (t, id) => t.Id = id, exact);
                if (Read(template, LintelStorage.Key, LintelStorage.Serializer) is LintelSettings lintel)
                {
                    Put(result, records, LintelStorage.Key, LintelStorage.Serializer.Wrap(lintel),
                        () => LintelStorage.Serializer.Wrap(new LintelSettings()));
                }
            }

            if (Has(TemplateGroups.Deploy))
            {
                Types(result, records, template, ScenarioStorage.TemplatesKey, ScenarioStorage.Templates, s => s.Items, (s, list) => s.Items = list,
                    () => new ViewTemplateSet { Items = ScenarioRules.Defaults() }, t => t.Name, t => t.Id, (t, id) => t.Id = id, exact);
            }

            ProjectModel changed = project.Clone();
            if (source != null && Has(TemplateGroups.TitleBlock))
            {
                // Nhóm Khung tên → khối Khung tên của tab Dự án (thông tin dự án), kiểu C 15/12. Ô trống trong template không xóa ô đang có.
                ProjectInfo info = changed.Info;
                info.Company = TitleBlockSettings.Pick(source.TitleBlock.Company, info.Company);
                info.Author = TitleBlockSettings.Pick(source.TitleBlock.Author, info.Author);
                info.Lead = TitleBlockSettings.Pick(source.TitleBlock.Lead, info.Lead);
                info.Checker = TitleBlockSettings.Pick(source.TitleBlock.Checker, info.Checker);
                info.Phase = TitleBlockSettings.Pick(source.TitleBlock.Phase, info.Phase);
            }

            if (Has(TemplateGroups.Levels) && Read(template, ProjectStorage.Key, ProjectStorage.Serializer) is ProjectModel levels && (exact || levels.Levels.Count > 0))
            {
                changed.Levels = exact ? levels.Levels.Select(l => l.Clone()).ToList() : MergeLevels(project.Levels, levels.Levels);
                changed.DefaultBeamDepth = levels.DefaultBeamDepth;
                if (changed.Levels.All(l => l.Id != changed.CurrentLevelId))
                {
                    changed.CurrentLevelId = string.Empty;
                }
            }

            if (JsonCodec.Serialize(changed) != JsonCodec.Serialize(project))
            {
                result[ProjectStorage.Key] = ProjectStorage.Serializer.Wrap(changed);
            }

            return result;
        }

        /// <summary>
        /// Bảng cao độ của template thay bảng của bản vẽ: tầng TRÙNG TÊN giữ mã + tỷ lệ riêng của bản vẽ (đối tượng đang gắn tầng đó không rời tầng); tầng bản vẽ có mà
        /// template không có → bỏ (đối tượng thành tự do — như xóa tầng ở Bảng cao độ).
        /// </summary>
        public static List<BuildingLevel> MergeLevels(IReadOnlyList<BuildingLevel> current, IReadOnlyList<BuildingLevel> template)
        {
            var result = new List<BuildingLevel>();
            var free = (current ?? Array.Empty<BuildingLevel>()).ToList();
            foreach (BuildingLevel level in template ?? Array.Empty<BuildingLevel>())
            {
                BuildingLevel copy = level.Clone();
                BuildingLevel? same = free.FirstOrDefault(l => SameKey(l.Name, level.Name));
                if (same != null)
                {
                    free.Remove(same);
                    copy.Id = same.Id;
                    copy.Scale = same.Scale;
                }
                else if (string.IsNullOrEmpty(copy.Id) || (current ?? Array.Empty<BuildingLevel>()).Any(l => l.Id == copy.Id) || result.Any(l => l.Id == copy.Id))
                {
                    copy.Id = Guid.NewGuid().ToString("D");
                }

                result.Add(copy);
            }

            return result;
        }

        /// <summary>
        /// Một file thư viện của template so với file đang có trên máy → nội dung phải GHI, hoặc null = giữ nguyên file trên máy (V5-4: chỉ thêm, không bao giờ ghi đè).
        /// File danh mục (.json) được gộp từng mục: mục trên máy giữ, mục template chưa có trên máy thêm vào cuối. File khác (.dwg): chỉ ghi khi máy chưa có.
        /// </summary>
        public static byte[]? MergeLibraryFile(string? relativePath, byte[]? existing, byte[] incoming)
        {
            if (incoming is null)
            {
                throw new ArgumentNullException(nameof(incoming));
            }

            if (existing is null)
            {
                return incoming;
            }

            string path = ProjectPackages.Normalize(relativePath);
            try
            {
                if (Same(path, LevelMarksFile))
                {
                    return MergeJson<LevelMarkLibraryData>(existing, incoming, (have, add) => AddMissing(have.Items, add.Items, i => i.Block));
                }

                if (Same(path, TagSymbolsFile))
                {
                    return MergeJson<TagSymbolLibraryData>(existing, incoming, (have, add) => AddMissing(have.Items, add.Items, i => i.Name));
                }

                if (Same(path, DeploySymbolsFile))
                {
                    return MergeJson<DeploySymbolLibraryData>(existing, incoming, (have, add) => AddMissing(have.Items, add.Items, i => i.Kind + "|" + i.Block));
                }

                if (Same(path, DoorLibraryFile))
                {
                    return MergeJson<DoorLibrary>(existing, incoming, (have, add) =>
                        AddMissing(have.Models, add.Models.Where(m => have.Models.All(h => !SameKey(h.Name, m.Name))).ToList(), m => m.Id));
                }

                if (Same(path, PresetsFile))
                {
                    return MergeJson<RoomDeployPresetSet>(existing, incoming, (have, add) => AddMissing(have.Presets, add.Presets, p => p.Name));
                }

                if (Same(path, NotesFile))
                {
                    return MergeJson<NotePresetLibrary>(existing, incoming, (have, add) => AddMissing(have.Items, add.Items, i => i.Kind + "|" + i.Text));
                }
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                return null; // file trên máy / trong template đọc không được → không đụng file trên máy
            }

            return null;
        }

        /// <summary>Tên file template hợp lệ từ tên người dùng gõ (bỏ ký tự cấm); rỗng → "Template".</summary>
        public static string FileName(string? name)
        {
            string text = (name ?? string.Empty).Trim();
            foreach (char c in System.IO.Path.GetInvalidFileNameChars().Concat(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' }))
            {
                text = text.Replace(c, '_');
            }

            text = text.Trim().TrimEnd('.');
            return (text.Length == 0 ? "Template" : text) + ProjectPackages.Extension;
        }

        /// <summary>Tên chưa dùng trong danh sách: "Tên", "Tên (2)", "Tên (3)"… (nhập file trùng tên template đang có — không ghi đè).</summary>
        public static string UniqueName(string? name, IEnumerable<string>? taken)
        {
            string typed = (name ?? string.Empty).Trim();
            if (typed.EndsWith(ProjectPackages.Extension, StringComparison.OrdinalIgnoreCase))
            {
                typed = typed.Substring(0, typed.Length - ProjectPackages.Extension.Length);
            }

            string file = FileName(typed);
            string text = file.Substring(0, file.Length - ProjectPackages.Extension.Length);
            var used = new HashSet<string>(taken ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            if (!used.Contains(text))
            {
                return text;
            }

            for (int i = 2; ; i++)
            {
                string candidate = $"{text} ({i})";
                if (!used.Contains(candidate))
                {
                    return candidate;
                }
            }
        }

        /// <summary>Các nhóm tick sẵn khi mở bảng: nhóm có trong template, trừ nhóm người dùng đã bỏ tick lần trước (<paramref name="off"/>; null = lần đầu → mặc định).</summary>
        public static List<string> Ticked(IEnumerable<TemplateGroupInfo> available, IEnumerable<string>? off)
        {
            HashSet<string>? skip = off is null ? null : new HashSet<string>(off, StringComparer.Ordinal);
            return (available ?? Enumerable.Empty<TemplateGroupInfo>())
                .Where(g => skip is null ? TemplateGroups.OnByDefault(g.Id) : !skip.Contains(g.Id))
                .Select(g => g.Id)
                .ToList();
        }

        /// <summary>Câu báo sau khi nạp: "Layer, nét · Vật liệu, hatch" theo thứ tự bảng.</summary>
        public static string Titles(IEnumerable<string> groups) =>
            string.Join(" · ", TemplateGroups.All.Where(g => (groups ?? Enumerable.Empty<string>()).Contains(g)).Select(TemplateGroups.Title));

        // ---------- phần riêng ----------

        /// <summary>Danh sách gộp: mục trùng mã lấy theo template (tại chỗ cũ), mục khác của bản vẽ giữ, mục mới của template thêm cuối. <paramref name="exact"/> → đúng như template.</summary>
        private static List<T> MergeBy<T>(IReadOnlyList<T> current, IReadOnlyList<T> template, Func<T, string> key, bool exact)
        {
            if (exact)
            {
                return template.ToList();
            }

            List<T> result = current.ToList();
            foreach (T item in template)
            {
                int at = result.FindIndex(c => SameKey(key(c), key(item)));
                if (at >= 0)
                {
                    result[at] = item;
                }
                else
                {
                    result.Add(item);
                }
            }

            return result;
        }

        /// <summary>
        /// Bộ kiểu có mã (T110, D1…) + mã trong: kiểu TRÙNG MÃ lấy theo template nhưng GIỮ mã trong của bản vẽ (đối tượng đang dùng kiểu đó vẫn nối đúng); kiểu khác của
        /// bản vẽ giữ hết (V5-3); kiểu mới của template thêm cuối (mã trong trùng một kiểu khác của bản vẽ → cấp mã trong mới).
        /// </summary>
        private static void Types<TSet, T>(Dictionary<string, DataEnvelope> result, IReadOnlyDictionary<string, DataEnvelope> records, ProjectPackage template, string recordKey,
            EnvelopeSerializer<TSet> serializer, Func<TSet, List<T>> get, Action<TSet, List<T>> set, Func<TSet> defaults, Func<T, string> code, Func<T, string> id,
            Action<T, string> setId, bool exact)
            where TSet : class
        {
            TSet? source = Read(template, recordKey, serializer);
            if (source is null)
            {
                return;
            }

            TSet current = (records.TryGetValue(recordKey, out DataEnvelope? stored) ? TryUnwrap(serializer, stored) : null) ?? defaults();
            if (exact)
            {
                Put(result, records, recordKey, serializer.Wrap(source), () => serializer.Wrap(defaults()));
                return;
            }

            List<T> merged = (get(current) ?? new List<T>()).ToList();
            foreach (T item in get(source) ?? new List<T>())
            {
                int at = merged.FindIndex(c => SameKey(code(c), code(item)));
                if (at >= 0)
                {
                    setId(item, id(merged[at]));
                    merged[at] = item;
                    continue;
                }

                if (string.IsNullOrEmpty(id(item)) || merged.Any(c => id(c) == id(item)))
                {
                    setId(item, Guid.NewGuid().ToString("N"));
                }

                merged.Add(item);
            }

            set(current, merged);
            Put(result, records, recordKey, serializer.Wrap(current), () => serializer.Wrap(defaults()));
        }

        /// <summary>Ghi vào kết quả khi khác bản đang có (bản vẽ chưa có bản ghi → so với mặc định đang dùng).</summary>
        private static void Put(Dictionary<string, DataEnvelope> result, IReadOnlyDictionary<string, DataEnvelope> records, string key, DataEnvelope next, Func<DataEnvelope> whenMissing)
        {
            DataEnvelope before = records.TryGetValue(key, out DataEnvelope? stored) && stored != null ? stored : whenMissing();
            if (before.Type != next.Type || before.SchemaVersion != next.SchemaVersion || before.Payload != next.Payload)
            {
                result[key] = next;
            }
        }

        private static T? Read<T>(ProjectPackage package, string key, EnvelopeSerializer<T> serializer)
            where T : class
        {
            PackageRecord? record = package.Records.FirstOrDefault(r => string.Equals(r.Key, key, StringComparison.OrdinalIgnoreCase));
            return record is null ? null : TryUnwrap(serializer, record.ToEnvelope());
        }

        /// <summary>Bản ghi đọc không được (file hỏng, loại lạ) → bỏ qua nhóm đó, không làm hỏng cả lần nạp.</summary>
        private static T? TryUnwrap<T>(EnvelopeSerializer<T> serializer, DataEnvelope? envelope)
            where T : class
        {
            if (envelope is null)
            {
                return null;
            }

            try
            {
                return serializer.Unwrap(envelope);
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                return null;
            }
        }

        private static int Count<T>(ProjectPackage package, string key, EnvelopeSerializer<T> serializer, Func<T, int> count)
            where T : class =>
            Read(package, key, serializer) is T value ? count(value) : 0;

        private static int LibraryCount<T>(ProjectPackage package, string path, Func<T, int> count)
            where T : class
        {
            PackageFile? file = package.Files.FirstOrDefault(f => Same(ProjectPackages.Normalize(f.Path), path));
            if (file is null)
            {
                return 0;
            }

            try
            {
                return JsonCodec.Deserialize<T>(Text(file.Bytes())) is T value ? count(value) : 0;
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                return 0;
            }
        }

        private static byte[]? MergeJson<T>(byte[] existing, byte[] incoming, Func<T, T, bool> addMissing)
            where T : class
        {
            T have = JsonCodec.Deserialize<T>(Text(existing));
            T add = JsonCodec.Deserialize<T>(Text(incoming));
            if (have is null || add is null || !addMissing(have, add))
            {
                return null;
            }

            return new UTF8Encoding(false).GetBytes(JsonCodec.Serialize(have));
        }

        private static bool AddMissing<T>(List<T> have, IReadOnlyList<T> add, Func<T, string> key)
        {
            bool changed = false;
            foreach (T item in add)
            {
                if (item != null && have.All(h => !SameKey(key(h), key(item))))
                {
                    have.Add(item);
                    changed = true;
                }
            }

            return changed;
        }

        private static string Text(byte[] bytes)
        {
            string text = Encoding.UTF8.GetString(bytes);
            return text.Length > 0 && text[0] == '﻿' ? text.Substring(1) : text;
        }

        private static bool Under(string path, string folder) => path.StartsWith(folder, StringComparison.OrdinalIgnoreCase);

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static bool SameKey(string? a, string? b) => string.Equals((a ?? string.Empty).Trim(), (b ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);

        private static string Join(params string?[] parts) => string.Join(" · ", parts.Where(p => !string.IsNullOrEmpty(p)));

        private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
