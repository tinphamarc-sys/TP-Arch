using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Khung công trình (ADR-0006, spec docs/specs/project/README.md): thông tin chung, tầng / cao độ, lưới trục chung.
    /// Xương sống cho mặt bằng các tầng, mặt cắt, trích đoạn. Lưu trong bản vẽ (NOD <see cref="ProjectStorage.Key"/>).
    /// </summary>
    [DataContract]
    public sealed class ProjectModel
    {
        public ProjectModel()
        {
            SetDefaults();
        }

        [DataMember(Name = "info", Order = 1)]
        public ProjectInfo Info { get; set; } = null!;

        [DataMember(Name = "levels", Order = 2)]
        public List<BuildingLevel> Levels { get; set; } = null!;

        /// <summary>Cao dầm mặc định (mm) cho tầng không đặt riêng.</summary>
        [DataMember(Name = "defaultBeamDepth", Order = 3)]
        public double DefaultBeamDepth { get; set; }

        /// <summary>Tầng đang vẽ: tường mới lấy chân / cao theo tầng này.</summary>
        [DataMember(Name = "currentLevelId", Order = 4)]
        public string CurrentLevelId { get; set; } = null!;

        /// <summary>
        /// Lưới trục chung v2 (toạ độ lưới, gốc 0 góc 0; điểm gốc / góc của từng block lưới nằm trên block — <see cref="PlacedGrid"/>). G1b: thay
        /// trường <c>grid</c> (<see cref="AxisGrid"/>, schema 1) — đọc bản cũ qua migration.
        /// </summary>
        [DataMember(Name = "gridSystem", Order = 5)]
        public GridSystem Grid { get; set; } = null!;

        /// <summary>Block ký hiệu cos trong thư viện cá nhân; rỗng = mẫu của tool.</summary>
        [DataMember(Name = "levelMarkerBlock", Order = 6)]
        public string LevelMarkerBlock { get; set; } = null!;

        /// <summary>Tỷ lệ bản vẽ lúc người dùng vẽ block ký hiệu (để chèn đúng cỡ ở tỷ lệ khác); 0 = coi như tỷ lệ hiện tại.</summary>
        [DataMember(Name = "levelMarkerScale", Order = 7)]
        public double LevelMarkerScale { get; set; }

        /// <summary>Block động ký hiệu mặt cắt của công ty + bảng ánh xạ (ADR-0011 I8d); tên block rỗng = đường cắt của tool. Trường tùy chọn.</summary>
        [DataMember(Name = "sectionCutBlock", Order = 8, EmitDefaultValue = false)]
        public SectionCutBlockMap SectionCutBlock { get; set; } = null!;

        /// <summary>Tầng đang vẽ (hoặc tầng thấp nhất có cos ≥ 0, hoặc tầng đầu tiên).</summary>
        public BuildingLevel? CurrentLevel =>
            Levels.FirstOrDefault(l => l.Id == CurrentLevelId)
            ?? ProjectRules.Sorted(Levels).FirstOrDefault(l => l.Elevation >= -Tolerance.Length)
            ?? ProjectRules.Sorted(Levels).FirstOrDefault();

        public ProjectModel Clone() => JsonCodec.Deserialize<ProjectModel>(JsonCodec.Serialize(this));

        /// <summary>Lưới mặc định khi chưa thiết lập: 3 × 3 nhịp như v1 (<see cref="AxisGrid.Default"/>).</summary>
        public static GridSystem DefaultGrid() => GridMigration.FromAxisGrid(AxisGrid.Default());

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Info ??= new ProjectInfo();
            Levels = (Levels ?? new List<BuildingLevel>()).Where(l => l != null).ToList();
            CurrentLevelId ??= string.Empty;
            Grid ??= DefaultGrid();
            LevelMarkerBlock ??= string.Empty;
            SectionCutBlock = (SectionCutBlock ?? new SectionCutBlockMap()).Normalize();
        }

        private void SetDefaults()
        {
            Info = new ProjectInfo();
            Levels = new List<BuildingLevel>();
            DefaultBeamDepth = 400;
            CurrentLevelId = string.Empty;
            Grid = DefaultGrid();
            LevelMarkerBlock = string.Empty;
            SectionCutBlock = new SectionCutBlockMap();
        }
    }

    [DataContract]
    public sealed class ProjectInfo
    {
        public ProjectInfo()
        {
            SetDefaults();
        }

        [DataMember(Name = "name", Order = 1)]
        public string Name { get; set; } = null!;

        [DataMember(Name = "address", Order = 2)]
        public string Address { get; set; } = null!;

        /// <summary>
        /// Cũ (trước schema 3): ghi chú cos ±0.000. Từ schema 3 chuyển vào <see cref="Note"/> (migration); giữ trường để đọc bản vẽ cũ, không còn hiện trên tab.
        /// </summary>
        [DataMember(Name = "zeroElevation", Order = 3)]
        public string ZeroElevation { get; set; } = null!;

        /// <summary>Chủ đầu tư (khung tên).</summary>
        [DataMember(Name = "owner", Order = 4)]
        public string Owner { get; set; } = null!;

        /// <summary>Đơn vị thiết kế (khung tên).</summary>
        [DataMember(Name = "company", Order = 5)]
        public string Company { get; set; } = null!;

        /// <summary>Người vẽ / chủ trì (khung tên).</summary>
        [DataMember(Name = "author", Order = 6)]
        public string Author { get; set; } = null!;

        /// <summary>Ghi chú dự án (nhiều dòng) — vd. cos ±0.000 ứng với cao độ tuyệt đối, giai đoạn, lưu ý chung (schema 3, 27/10).</summary>
        [DataMember(Name = "note", Order = 7)]
        public string Note { get; set; } = null!;

        /// <summary>Mã dự án viết tắt (không dấu) — phần {DA} của tên block nhóm (ADR-0022); trống → rút từ <see cref="Name"/>.</summary>
        [DataMember(Name = "code", Order = 8)]
        public string Code { get; set; } = null!;

        /// <summary>
        /// Mã dự án đã dùng trong tên block trước khi đổi (người dùng 27/11: block tool mang mã dự án — <see cref="TPArch.Core.Interop.ToolBlockNames"/>): để vẫn nhận ra block mang
        /// mã cũ (chưa ⟳) mà không nhận nhầm block của người dùng. Thêm trường có mặc định → không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "pastCodes", Order = 9, EmitDefaultValue = false)]
        public List<string>? PastCodes { get; set; }

        /// <summary>Chủ trì (khung tên — kiểu C 15/12, tab Dự án › Khung tên). Thêm trường có mặc định → không tăng phiên bản.</summary>
        [DataMember(Name = "lead", Order = 10, EmitDefaultValue = false)]
        public string Lead { get; set; } = null!;

        /// <summary>Kiểm tra (khung tên).</summary>
        [DataMember(Name = "checker", Order = 11, EmitDefaultValue = false)]
        public string Checker { get; set; } = null!;

        /// <summary>Giai đoạn thiết kế (khung tên), vd. "Thiết kế cơ sở".</summary>
        [DataMember(Name = "phase", Order = 12, EmitDefaultValue = false)]
        public string Phase { get; set; } = null!;

        /// <summary>Ngày ghi trên khung tên (chung mọi khung; khung có ngày riêng thì giữ ngày riêng). Trống = ngày của từng khung.</summary>
        [DataMember(Name = "date", Order = 13, EmitDefaultValue = false)]
        public string Date { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Name ??= string.Empty;
            Address ??= string.Empty;
            ZeroElevation ??= string.Empty;
            Owner ??= string.Empty;
            Company ??= string.Empty;
            Author ??= string.Empty;
            Note ??= string.Empty;
            Code ??= string.Empty;
            Lead ??= string.Empty;
            Checker ??= string.Empty;
            Phase ??= string.Empty;
            Date ??= string.Empty;
        }

        private void SetDefaults()
        {
            Name = string.Empty;
            Address = string.Empty;
            ZeroElevation = string.Empty;
            Owner = string.Empty;
            Company = string.Empty;
            Author = string.Empty;
            Note = string.Empty;
            Code = string.Empty;
            Lead = string.Empty;
            Checker = string.Empty;
            Phase = string.Empty;
            Date = string.Empty;
        }
    }

    /// <summary>Một tầng / mốc cao độ.</summary>
    [DataContract]
    public sealed class BuildingLevel
    {
        public BuildingLevel()
        {
            Id = string.Empty;
            Name = string.Empty;
            BeamDepth = -1;
        }

        public BuildingLevel(string name, double elevation, double beamDepth = -1)
        {
            Id = Guid.NewGuid().ToString("D");
            Name = name ?? string.Empty;
            Elevation = elevation;
            BeamDepth = beamDepth;
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; }

        [DataMember(Name = "name", Order = 2)]
        public string Name { get; set; }

        /// <summary>Cos sàn (mm) so với ±0.000.</summary>
        [DataMember(Name = "elevation", Order = 3)]
        public double Elevation { get; set; }

        /// <summary>Cao dầm riêng của tầng (mm); &lt; 0 = theo cao dầm mặc định của công trình.</summary>
        [DataMember(Name = "beamDepth", Order = 4)]
        public double BeamDepth { get; set; }

        /// <summary>
        /// Tỷ lệ riêng của tầng 1:n (B6c — chú thích mặt bằng tầng vẽ theo tỷ lệ này); 0 = tỷ lệ bản vẽ ở Cài đặt (<see cref="LevelScales"/>). Thêm trường có mặc định
        /// → không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "scale", Order = 5, EmitDefaultValue = false)]
        public double Scale { get; set; }

        public BuildingLevel Clone() => (BuildingLevel)MemberwiseClone();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            Id = string.Empty;
            Name = string.Empty;
            BeamDepth = -1;
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Name ??= string.Empty;
            if (string.IsNullOrEmpty(Id))
            {
                Id = Guid.NewGuid().ToString("D");
            }
        }
    }

    /// <summary>Quy tắc tính của khung công trình (spec project/README.md mục "Quy tắc"). Thuần, có test.</summary>
    public static class ProjectRules
    {
        public const string RoofName = "Mái";

        public const string BaseName = "Nền";

        /// <summary>Tên tầng hầm: "Hầm 1" ngay dưới tầng 1, "Hầm 2" dưới nữa…</summary>
        public const string BasementPrefix = "Hầm";

        /// <summary>Tiền tố Id tầng của khung tạm tạo từ cao độ ở Cài đặt.</summary>
        public const string LegacyLevelId = "legacy-level-";

        public static List<BuildingLevel> Sorted(IEnumerable<BuildingLevel> levels) =>
            (levels ?? Enumerable.Empty<BuildingLevel>()).OrderBy(l => l.Elevation).ToList();

        /// <summary>
        /// Tầng ngay trên (null nếu là tầng trên cùng). Tầng hầm bỏ qua "Nền" (nền đất / sân không phải sàn trên hầm) → tầng trên hầm 1 là tầng 1.
        /// </summary>
        public static BuildingLevel? Above(ProjectModel project, BuildingLevel level)
        {
            bool basement = IsBasement(project.Levels, level);
            return Sorted(project.Levels).FirstOrDefault(l => l.Elevation > level.Elevation + Tolerance.Length
                && !(basement && string.Equals((l.Name ?? string.Empty).Trim(), BaseName, StringComparison.OrdinalIgnoreCase)));
        }

        /// <summary>Cao tầng = cos tầng trên − cos tầng; null nếu là tầng trên cùng.</summary>
        public static double? StoreyHeight(ProjectModel project, BuildingLevel level)
        {
            BuildingLevel? above = Above(project, level);
            return above is null ? (double?)null : above.Elevation - level.Elevation;
        }

        public static double BeamDepth(ProjectModel project, BuildingLevel level) =>
            level.BeamDepth >= 0 ? level.BeamDepth : project.DefaultBeamDepth;

        /// <summary>Cao tường mặc định của tầng = cao tầng − cao dầm; tầng trên cùng → null.</summary>
        public static double? WallHeight(ProjectModel project, BuildingLevel level)
        {
            double? storey = StoreyHeight(project, level);
            return storey.HasValue ? storey.Value - BeamDepth(project, level) : (double?)null;
        }

        /// <summary>
        /// Cao độ cho công thức tường cũ (SettingsRules): chân = cos tầng đang vẽ, sàn trên = cos tầng trên, dầm = cao dầm tầng.
        /// Tầng trên cùng: giữ sàn trên = chân + cao tầng dưới nó (hoặc 3600) để không ra chiều cao âm.
        /// </summary>
        public static LevelSettings ToLevelSettings(ProjectModel project, BuildingLevel level)
        {
            BuildingLevel? above = Above(project, level);
            double fallback = Sorted(project.Levels)
                .Where(l => l.Elevation < level.Elevation - Tolerance.Length)
                .Select(l => level.Elevation - l.Elevation)
                .DefaultIfEmpty(3600)
                .Min();
            return new LevelSettings
            {
                WallBaseElevation = level.Elevation,
                UpperSlabElevation = above?.Elevation ?? level.Elevation + fallback,
                BeamDepth = BeamDepth(project, level),
                LevelId = level.Id,
            };
        }

        /// <summary>
        /// Tầng dùng để VẼ (vạch cos mặt cắt / mặt đứng…): bản vẽ đã có tầng → đúng các tầng đó; chưa có → hai vạch theo cao độ ⚙ Cài đặt (chân tường "Tầng 1", sàn trên
        /// "Tầng 2") để lệnh vẫn chạy trên bản vẽ trống (vẽ trước, định nghĩa sau — ADR-0025). Chỉ để vẽ, KHÔNG ghi vào dữ liệu dự án.
        /// </summary>
        public static IReadOnlyList<BuildingLevel> EffectiveLevels(IReadOnlyList<BuildingLevel>? levels, LevelSettings? fallback)
        {
            if (levels != null && levels.Count > 0)
            {
                return levels;
            }

            LevelSettings f = fallback ?? new LevelSettings();
            var result = new List<BuildingLevel> { new BuildingLevel("Tầng 1", f.WallBaseElevation) { Id = f.LevelId ?? string.Empty } };
            if (f.UpperSlabElevation > f.WallBaseElevation + Tolerance.Length)
            {
                result.Add(new BuildingLevel("Tầng 2", f.UpperSlabElevation) { Id = string.Empty });
            }

            return result;
        }

        /// <summary>Chữ cos (m, 3 số lẻ): ±0.000, +3.600, -0.450.</summary>
        public static string FormatCos(double elevationMm)
        {
            double m = Math.Round(elevationMm / 1000.0, 3);
            if (Math.Abs(m) < 0.0005)
            {
                return "±0.000";
            }

            return (m > 0 ? "+" : "-") + Math.Abs(m).ToString("0.000", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Gõ nhanh: cos tầng 1 + chiều cao các tầng (+ cos nền tùy chọn, + chiều cao các tầng hầm từ trên xuống) → Hầm n…1, Nền, Tầng 1…n, Mái (tầng
        /// trên cùng). <paramref name="keepNames"/>: tên đã sửa của các tầng cũ (theo thứ tự từ dưới lên, không kể Nền / hầm) được giữ;
        /// <paramref name="keepBasementNames"/>: tên đã sửa của các tầng hầm cũ (từ trên xuống).
        /// </summary>
        /// <param name="basementHeights">Cao từng tầng hầm từ trên xuống: [3000, 3300] → Hầm 1 = cos tầng 1 − 3000, Hầm 2 = Hầm 1 − 3300.</param>
        public static List<BuildingLevel> Generate(double firstElevation, IReadOnlyList<double> storeyHeights, double? baseElevation,
            IReadOnlyList<string>? keepNames = null, IReadOnlyList<double>? basementHeights = null, IReadOnlyList<string>? keepBasementNames = null)
        {
            var levels = new List<BuildingLevel>();
            double below = firstElevation;
            for (int k = 0; k < (basementHeights?.Count ?? 0); k++)
            {
                below -= basementHeights![k];
                string suggested = $"{BasementPrefix} {k + 1}";
                string name = keepBasementNames != null && k < keepBasementNames.Count && !string.IsNullOrWhiteSpace(keepBasementNames[k])
                    ? keepBasementNames[k]
                    : suggested;
                levels.Insert(0, new BuildingLevel(name, below));
            }

            if (baseElevation.HasValue && baseElevation.Value < firstElevation - Tolerance.Length
                && !levels.Any(l => Math.Abs(l.Elevation - baseElevation.Value) < Tolerance.Length))
            {
                levels.Add(new BuildingLevel(BaseName, baseElevation.Value));
            }

            double elevation = firstElevation;
            int count = storeyHeights.Count + 1;
            for (int i = 0; i < count; i++)
            {
                string suggested = i == count - 1 && count > 1 ? RoofName : $"Tầng {i + 1}";
                string name = keepNames != null && i < keepNames.Count && !string.IsNullOrWhiteSpace(keepNames[i]) ? keepNames[i] : suggested;
                levels.Add(new BuildingLevel(name, elevation));
                if (i < storeyHeights.Count)
                {
                    elevation += storeyHeights[i];
                }
            }

            return Sorted(levels);
        }

        /// <summary>
        /// "Tạo tầng" khi công trình đã có tầng: dựng lại bảng theo các ô gõ nhanh, tầng nào còn thì VẪN LÀ tầng đó: giữ mã (mặt bằng, tường, ký hiệu cos đã vẽ gắn theo mã này), tên đã sửa, cao
        /// dầm, tỷ lệ riêng. Khớp theo thứ tự: tầng đếm từ dưới lên, hầm đếm từ trên xuống, Nền với Nền; thêm bớt tầng thì Mái trên cùng vẫn là Mái.
        /// </summary>
        public static List<BuildingLevel> Regenerate(IEnumerable<BuildingLevel> existing, double firstElevation, IReadOnlyList<double> storeyHeights, double? baseElevation,
            IReadOnlyList<double>? basementHeights = null)
        {
            bool Named(BuildingLevel level, string name) => string.Equals((level.Name ?? string.Empty).Trim(), name, StringComparison.OrdinalIgnoreCase);
            List<BuildingLevel> old = Sorted(existing);
            BuildingLevel? ground = old.FirstOrDefault(l => Named(l, BaseName));
            List<BuildingLevel> basements = old.Where(l => l != ground && IsBasement(old, l)).Reverse().ToList();
            List<BuildingLevel> floors = old.Where(l => l != ground && !basements.Contains(l)).ToList();
            int count = storeyHeights.Count + 1, top = count - 1;
            BuildingLevel? roof = floors.Count > 1 && top > 0 && floors.Count != count && Named(floors[floors.Count - 1], RoofName) ? floors[floors.Count - 1] : null;
            floors.RemoveAll(l => l == roof);

            BuildingLevel? Was(int floor) => floor == top && roof != null ? roof : floor < floors.Count ? floors[floor] : null;
            string NameOf(int floor)
            {
                BuildingLevel? was = Was(floor);
                bool untouched = was != null && was.Id.StartsWith(LegacyLevelId, StringComparison.Ordinal) && Named(was, $"Tầng {floor + 1}"); // khung tạm của bản vẽ chưa đặt tầng
                return was != null && !untouched ? was.Name
                    : floor == top && floors.Take(top).Any(l => Named(l, RoofName)) ? $"Tầng {count}" // đã có một tầng tên Mái ở dưới
                    : string.Empty;
            }

            List<BuildingLevel> levels = Generate(firstElevation, storeyHeights, baseElevation, Enumerable.Range(0, count).Select(NameOf).ToList(), basementHeights,
                basements.Select(l => l.Name).ToList());
            List<BuildingLevel> lower = levels.Where(l => l.Elevation < firstElevation - Tolerance.Length).Reverse().ToList();
            BuildingLevel? below = lower.FirstOrDefault(l => Named(l, BaseName));
            lower.RemoveAll(l => l == below);
            void Keep(BuildingLevel? level, BuildingLevel? was)
            {
                if (level != null && was != null)
                {
                    (level.Id, level.BeamDepth, level.Scale) = (was.Id, was.BeamDepth, was.Scale);
                }
            }

            Keep(below, ground);
            for (int i = 0; i < lower.Count; i++)
            {
                Keep(lower[i], i < basements.Count ? basements[i] : null);
            }

            List<BuildingLevel> upper = levels.Where(l => l.Elevation >= firstElevation - Tolerance.Length).ToList();
            for (int i = 0; i < upper.Count; i++)
            {
                Keep(upper[i], Was(i));
            }

            return levels;
        }

        /// <summary>
        /// Cos mặt đất của công trình: tầng "Nền" (cos sân / nền đất tự nhiên) nếu có và không cao hơn ±0.000; không có → ±0.000.
        /// Tầng thấp hơn mặt đất là tầng hầm (<see cref="IsBasement"/>).
        /// </summary>
        public static double GroundElevation(IEnumerable<BuildingLevel> levels)
        {
            BuildingLevel? ground = (levels ?? Enumerable.Empty<BuildingLevel>())
                .FirstOrDefault(l => string.Equals((l.Name ?? string.Empty).Trim(), BaseName, StringComparison.OrdinalIgnoreCase));
            return ground != null && ground.Elevation <= Tolerance.Length ? ground.Elevation : 0;
        }

        /// <summary>Tầng nằm dưới mặt đất (<see cref="GroundElevation"/>) — tầng hầm.</summary>
        public static bool IsBasement(IEnumerable<BuildingLevel> levels, BuildingLevel level) =>
            level != null && level.Elevation < GroundElevation(levels) - Tolerance.Length;

        /// <summary>
        /// Đọc cos người dùng gõ → mm. Có dấu chấm / phẩy thập phân hoặc số nhỏ (|x| &lt; 100) = MÉT như chữ cos trên bản vẽ ("+3.600", "-0,45", "-3",
        /// "±0.000"); còn lại = mm ("3600", "-3000"). Sai → false.
        /// </summary>
        public static bool TryParseCos(string? text, out double elevationMm)
        {
            elevationMm = 0;
            string t = (text ?? string.Empty).Trim().Replace(" ", string.Empty).Replace("±", string.Empty).Replace(',', '.');
            if (t.EndsWith("mm", StringComparison.OrdinalIgnoreCase))
            {
                return double.TryParse(t.Substring(0, t.Length - 2), NumberStyles.Float, CultureInfo.InvariantCulture, out elevationMm);
            }

            bool meters = t.EndsWith("m", StringComparison.OrdinalIgnoreCase);
            if (meters)
            {
                t = t.Substring(0, t.Length - 1);
            }

            if (t.Length == 0 || !double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
            {
                return false;
            }

            meters |= t.Contains(".") || Math.Abs(value) < 100;
            elevationMm = Math.Round(meters ? value * 1000 : value, 3);
            return true;
        }

        /// <summary>Bản vẽ chưa có khung công trình → tạo từ cao độ cũ ở tab Cài đặt.</summary>
        public static ProjectModel FromLegacy(LevelSettings legacy)
        {
            if (legacy is null)
            {
                throw new ArgumentNullException(nameof(legacy));
            }

            var project = new ProjectModel { DefaultBeamDepth = legacy.BeamDepth };
            // Id cố định: khung tạm tạo lại mỗi lần đọc vẫn nhận ra "tầng đang vẽ" đã chọn.
            project.Levels.Add(new BuildingLevel("Tầng 1", legacy.WallBaseElevation) { Id = LegacyLevelId + "1" });
            if (legacy.UpperSlabElevation > legacy.WallBaseElevation + Tolerance.Length)
            {
                project.Levels.Add(new BuildingLevel("Tầng 2", legacy.UpperSlabElevation) { Id = LegacyLevelId + "2" });
            }

            project.CurrentLevelId = project.Levels[0].Id;
            return project;
        }

        public static IReadOnlyList<string> Validate(ProjectModel project)
        {
            if (project is null)
            {
                throw new ArgumentNullException(nameof(project));
            }

            var errors = new List<string>();
            if (project.Levels.Count == 0)
            {
                errors.Add("Công trình cần ít nhất một tầng.");
            }

            if (project.Levels.Any(l => string.IsNullOrWhiteSpace(l.Name)))
            {
                errors.Add("Tên tầng không được để trống.");
            }

            foreach (string name in project.Levels.GroupBy(l => l.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Key.Length > 0 && g.Count() > 1).Select(g => g.Key))
            {
                errors.Add($"Trùng tên tầng \"{name}\".");
            }

            List<BuildingLevel> sorted = Sorted(project.Levels);
            for (int i = 1; i < sorted.Count; i++)
            {
                if (sorted[i].Elevation - sorted[i - 1].Elevation < Tolerance.Length)
                {
                    errors.Add($"Tầng \"{sorted[i - 1].Name}\" và \"{sorted[i].Name}\" trùng cos {FormatCos(sorted[i].Elevation)}.");
                }
            }

            if (project.DefaultBeamDepth < 0)
            {
                errors.Add("Cao dầm mặc định không được âm.");
            }

            foreach (BuildingLevel level in sorted)
            {
                double? storey = StoreyHeight(project, level);
                if (storey.HasValue && BeamDepth(project, level) >= storey.Value)
                {
                    errors.Add($"Tầng \"{level.Name}\": cao dầm {BeamDepth(project, level):0} ≥ cao tầng {storey.Value:0}.");
                }
            }

            errors.AddRange(project.Grid.Validate());
            return errors;
        }
    }

    /// <summary>Serializer + khóa lưu khung công trình — khai báo ở MỘT chỗ (rule data-schema).</summary>
    public static class ProjectStorage
    {
        public const string DataType = "tpa.project";

        /// <summary>
        /// 2 (G1b, 26/10): lưới chung <c>grid</c> (<see cref="AxisGrid"/>) → <c>gridSystem</c> (<see cref="GridSystem"/>).
        /// 3 (27/10): ghi chú cos ±0.000 (<c>info.zeroElevation</c>) → ghi chú dự án <c>info.note</c>.
        /// </summary>
        public const int CurrentVersion = 3;

        /// <summary>Khóa trong Named Objects Dictionary của bản vẽ.</summary>
        public const string Key = "TPA_PROJECT";

        public static readonly EnvelopeSerializer<ProjectModel> Serializer = new EnvelopeSerializer<ProjectModel>(DataType, CurrentVersion)
            .AddMigration(1, MigrateGrid)
            .AddMigration(2, MigrateNote);

        /// <summary>Schema 2 → 3: "Cos ±0.000 = …" thành dòng đầu của ghi chú dự án.</summary>
        private static string MigrateNote(string json)
        {
            ProjectModel project = JsonCodec.Deserialize<ProjectModel>(json);
            string zero = (project.Info.ZeroElevation ?? string.Empty).Trim();
            if (zero.Length > 0)
            {
                string line = "Cos ±0.000 = " + zero;
                project.Info.Note = string.IsNullOrWhiteSpace(project.Info.Note) ? line : line + "\n" + project.Info.Note;
            }

            project.Info.ZeroElevation = string.Empty;
            return JsonCodec.Serialize(project);
        }

        /// <summary>Schema 1 → 2: lưới v1 (gốc 0, góc 0) → hai nhóm song song, mã trục tất định (<see cref="GridMigration"/>).</summary>
        private static string MigrateGrid(string json)
        {
            AxisGrid legacy = JsonCodec.Deserialize<LegacyGrid>(json).Grid ?? AxisGrid.Default();
            legacy.OriginX = 0;
            legacy.OriginY = 0;
            legacy.Angle = 0;
            ProjectModel project = JsonCodec.Deserialize<ProjectModel>(json);
            project.Grid = GridMigration.FromAxisGrid(legacy);
            return JsonCodec.Serialize(project);
        }

        /// <summary>Chỉ trường lưới của schema 1 (đọc khi migration).</summary>
        [DataContract]
        internal sealed class LegacyGrid
        {
            [DataMember(Name = "grid", Order = 5)]
            public AxisGrid? Grid { get; set; }
        }

        public static bool IsProject(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }
}
