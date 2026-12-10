using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Thiết lập "nền đối tác" của MỘT bản vẽ (spec <c>docs/specs/project/partner-base.md</c>, người dùng chốt 27/11): layer tường / cột / cửa của đối tác (bấm một lần,
    /// nhớ theo bản vẽ) + chiều cao hỏi một lần cho cả file. Lưu NOD <see cref="PartnerBaseStorage.Key"/>.
    /// </summary>
    [DataContract]
    public sealed class PartnerBaseSettings
    {
        public PartnerBaseSettings()
        {
            SetDefaults();
        }

        /// <summary>Layer nét tường của đối tác (mặt tường — line / polyline, kể cả nằm trong block).</summary>
        [DataMember(Name = "wallLayers", Order = 1)]
        public List<string> WallLayers { get; set; } = null!;

        /// <summary>Layer nét cột (đường bao cột — đóng kín vùng phòng ở góc).</summary>
        [DataMember(Name = "columnLayers", Order = 2)]
        public List<string> ColumnLayers { get; set; } = null!;

        /// <summary>Layer block cửa đi / cửa sổ — khung bao block = ô cửa (bắc cầu khe tường để vùng phòng khép kín).</summary>
        [DataMember(Name = "openingLayers", Order = 3)]
        public List<string> OpeningLayers { get; set; } = null!;

        /// <summary>Đã hỏi chiều cao (câu 5 — một lần cho cả file).</summary>
        [DataMember(Name = "heightsSet", Order = 4)]
        public bool HeightsSet { get; set; }

        /// <summary>Cao trần mặc định của phòng mới (mm, từ sàn hoàn thiện).</summary>
        [DataMember(Name = "ceilingHeight", Order = 5)]
        public double CeilingHeight { get; set; }

        /// <summary>Lớp hoàn thiện sàn mặc định (mm).</summary>
        [DataMember(Name = "floorFinish", Order = 6)]
        public double FloorFinish { get; set; }

        /// <summary>Bề dày tường khi không đo được từ nét đối tác (mm).</summary>
        [DataMember(Name = "fallbackThickness", Order = 7)]
        public double FallbackThickness { get; set; }

        /// <summary>Mẫu cửa đã hỏi (đợt 2, câu 4 — mỗi mẫu block hỏi MỘT lần cho cả bản vẽ): tên block → cửa đi / cửa sổ, cao, bậu, mã.</summary>
        [DataMember(Name = "openingTypes", Order = 8, EmitDefaultValue = false)]
        public List<PartnerOpeningType> OpeningTypes { get; set; } = null!;

        /// <summary>Sửa riêng từng ô cửa (đợt 2b — mini panel "Riêng"): khóa vị trí ô cửa → loại / cao / bậu.</summary>
        [DataMember(Name = "openingOverrides", Order = 9, EmitDefaultValue = false)]
        public List<PartnerOpeningOverride> OpeningOverrides { get; set; } = null!;

        /// <summary>Ô cửa người dùng bấm 2 mép (đợt 2b — chỗ không có block cửa): cũng khép kín vùng phòng khi dò.</summary>
        [DataMember(Name = "manualOpenings", Order = 10, EmitDefaultValue = false)]
        public List<PartnerManualOpening> ManualOpenings { get; set; } = null!;

        /// <summary>Kiểu tường cho tường suy từ nền (mini panel Tường nền — spec deploy-components C1c); rỗng = kiểu tường của bảng triển khai. Thêm trường có mặc định.</summary>
        [DataMember(Name = "wallTypeId", Order = 11, EmitDefaultValue = false)]
        public string WallTypeId { get; set; } = string.Empty;

        /// <summary>Đủ để dò phòng: đã chỉ ít nhất một layer tường.</summary>
        public bool HasLayers => WallLayers.Count > 0;

        public static bool Contains(IEnumerable<string> layers, string layer) =>
            layers.Any(l => string.Equals(l, layer, StringComparison.OrdinalIgnoreCase));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            WallLayers ??= new List<string>();
            ColumnLayers ??= new List<string>();
            OpeningLayers ??= new List<string>();
            OpeningTypes ??= new List<PartnerOpeningType>();
            OpeningTypes.RemoveAll(o => o is null || string.IsNullOrWhiteSpace(o.Block));
            OpeningOverrides ??= new List<PartnerOpeningOverride>();
            OpeningOverrides.RemoveAll(o => o is null || string.IsNullOrWhiteSpace(o.Key));
            ManualOpenings ??= new List<PartnerManualOpening>();
            ManualOpenings.RemoveAll(o => o is null);
            WallTypeId ??= string.Empty;
            WallLayers.RemoveAll(string.IsNullOrWhiteSpace);
            ColumnLayers.RemoveAll(string.IsNullOrWhiteSpace);
            OpeningLayers.RemoveAll(string.IsNullOrWhiteSpace);
        }

        private void SetDefaults()
        {
            WallLayers = new List<string>();
            ColumnLayers = new List<string>();
            OpeningLayers = new List<string>();
            OpeningTypes = new List<PartnerOpeningType>();
            OpeningOverrides = new List<PartnerOpeningOverride>();
            ManualOpenings = new List<PartnerManualOpening>();
            HeightsSet = false;
            CeilingHeight = 2700;
            FloorFinish = 50;
            FallbackThickness = PartnerRooms.FallbackThickness;
        }
    }

    public static class PartnerBaseStorage
    {
        public const string DataType = "tpa.partnerbase";

        public const string Key = "TPA_PARTNERBASE";

        public static readonly EnvelopeSerializer<PartnerBaseSettings> Serializer = new EnvelopeSerializer<PartnerBaseSettings>(DataType, 1);
    }

    /// <summary>Chiều cao hỏi một lần cho cả file (spec partner-base câu 5): cos sàn + cao tầng ghi vào tầng đang vẽ + tầng trên; cao trần / lớp sàn là mặc định của phòng mới.</summary>
    public static class PartnerHeights
    {
        public const double DefaultStorey = 3300;

        /// <summary>Số điền sẵn: cos tầng đang vẽ, cao tầng (tầng trên cùng → <see cref="DefaultStorey"/>).</summary>
        public static (double Floor, double Storey) Current(ProjectModel project)
        {
            BuildingLevel? level = project?.CurrentLevel;
            if (project is null || level is null)
            {
                return (0, DefaultStorey);
            }

            return (level.Elevation, ProjectRules.StoreyHeight(project, level) ?? DefaultStorey);
        }

        /// <summary>Lỗi của bộ số (rỗng = dùng được).</summary>
        public static string Validate(double storey, double ceiling, double floorFinish)
        {
            if (storey < 2000 || storey > 10000)
            {
                return "Cao tầng từ 2000 đến 10000 mm.";
            }

            if (ceiling < 1800 || ceiling >= storey)
            {
                return "Cao trần từ 1800 mm và thấp hơn cao tầng.";
            }

            return floorFinish < 0 || floorFinish > 300 ? "Lớp sàn từ 0 đến 300 mm." : string.Empty;
        }

        /// <summary>
        /// Ghi cos sàn + cao tầng vào <paramref name="project"/> (sửa tại chỗ): tầng đang vẽ (chưa có → "Tầng 1") đặt cos <paramref name="floor"/>; tầng ngay trên đặt
        /// cos sàn + cao tầng (chưa có → thêm "Mái"). Tầng trên đó nữa không đổi — cos mới phải thấp hơn nó, không thì trả lỗi và không sửa gì.
        /// </summary>
        public static string Apply(ProjectModel project, double floor, double storey)
        {
            if (project is null)
            {
                throw new ArgumentNullException(nameof(project));
            }

            BuildingLevel? level = project.CurrentLevel;
            BuildingLevel? above = level is null ? null : ProjectRules.Above(project, level);
            BuildingLevel? next = above is null ? null : ProjectRules.Above(project, above);
            BuildingLevel? below = level is null ? null : ProjectRules.Sorted(project.Levels).LastOrDefault(l => l.Elevation < level.Elevation - Tolerance.Length);
            if (below != null && floor <= below.Elevation + Tolerance.Length)
            {
                return $"Cos sàn phải cao hơn tầng dưới ({below.Name}).";
            }

            if (next != null && floor + storey >= next.Elevation - Tolerance.Length)
            {
                return $"Cao tầng vượt tầng {next.Name} — sửa ở bảng Tầng & cao độ.";
            }

            if (level is null)
            {
                level = new BuildingLevel("Tầng 1", floor);
                project.Levels.Add(level);
                project.CurrentLevelId = level.Id;
            }

            level.Elevation = floor;
            if (above is null)
            {
                project.Levels.Add(new BuildingLevel(ProjectRules.RoofName, floor + storey));
            }
            else
            {
                above.Elevation = floor + storey;
            }

            project.Levels = ProjectRules.Sorted(project.Levels);
            return string.Empty;
        }
    }

    /// <summary>Mẫu cửa của đối tác (theo tên block): loại, cao, bậu, mã — hỏi một lần cho cả bản vẽ.</summary>
    [DataContract]
    public sealed class PartnerOpeningType
    {
        public const string Door = "door";
        public const string Window = "window";

        /// <summary>Không phải ô cửa (block khác nằm trên layer cửa) — bỏ qua.</summary>
        public const string Skip = "skip";

        [DataMember(Name = "block", Order = 1)]
        public string Block { get; set; } = string.Empty;

        [DataMember(Name = "kind", Order = 2)]
        public string Kind { get; set; } = Door;

        /// <summary>Cao ô cửa (mm).</summary>
        [DataMember(Name = "height", Order = 3)]
        public double Height { get; set; } = 2200;

        /// <summary>Bậu (mm, từ sàn hoàn thiện).</summary>
        [DataMember(Name = "sill", Order = 4)]
        public double Sill { get; set; }

        /// <summary>Mã ghi trên bản vẽ (D1, S1…).</summary>
        [DataMember(Name = "code", Order = 5)]
        public string Code { get; set; } = string.Empty;

        /// <summary>Đà lanh tô trên / dưới (spec deploy-components câu 4); null = mặc định (trên: có; dưới: cửa sổ có).</summary>
        [DataMember(Name = "lintelTop", Order = 6, EmitDefaultValue = false)]
        public bool? LintelTop { get; set; }

        [DataMember(Name = "lintelBottom", Order = 7, EmitDefaultValue = false)]
        public bool? LintelBottom { get; set; }

        /// <summary>Mẫu 3 mặt của cửa (spec walls/door-views.md); null = chưa chọn mẫu (hình mặc định).</summary>
        [DataMember(Name = "style", Order = 8, EmitDefaultValue = false)]
        public Walls.OpeningStyle? Style { get; set; }

        /// <summary>
        /// Mã theo bề rộng (người dùng 30/11: "cửa cùng model nhưng khác kích thước thì phải phân biệt mã ra … 800 và 900 thì phải tách 2 mã khác nhau d1 và d2"): cùng mẫu block,
        /// mỗi bề rộng (làm tròn — <see cref="TPArch.Core.Walls.DoorSamples.RoundWidth"/>) một mã. Rỗng = mọi ô dùng <see cref="Code"/>.
        /// </summary>
        [DataMember(Name = "sizes", Order = 9, EmitDefaultValue = false)]
        public List<PartnerSizeCode>? Sizes { get; set; }

        /// <summary>Mã của ô rộng <paramref name="width"/>; chưa có mã theo cỡ → <see cref="Code"/>.</summary>
        public string CodeFor(double width)
        {
            double w = TPArch.Core.Walls.DoorSamples.RoundWidth(width);
            return (Sizes ?? new List<PartnerSizeCode>()).FirstOrDefault(s => Math.Abs(s.Width - w) < 0.5)?.Code ?? Code;
        }

        public bool IsWindow => string.Equals(Kind, Window, StringComparison.Ordinal);

        /// <summary>Số mặc định theo loại: cửa đi cao 2200 bậu 0; cửa sổ cao 1400 bậu 900.</summary>
        public static (double Height, double Sill) Defaults(string kind) => kind == Window ? (1400, 900) : (2200, 0);

        /// <summary>Đoán loại theo tên block / layer (có "win", "sổ", "cua so", "_cs" → cửa sổ), không chắc → cửa đi.</summary>
        public static string Guess(string? block, string? layer)
        {
            string text = ((block ?? string.Empty) + " " + (layer ?? string.Empty)).ToLowerInvariant();
            return text.Contains("win") || text.Contains("sổ") || text.Contains("cua so") || text.Contains("_cs") || text.Contains("-cs") ? Window : Door;
        }

        /// <summary>Mã kế tiếp theo loại: cửa đi D1, D2…; cửa sổ S1, S2… = số LỚN NHẤT đang dùng + 1 (bỏ một mã giữa chừng không làm mã mới trùng).</summary>
        public static string NextCode(IEnumerable<string> codes, string kind)
        {
            string prefix = kind == Window ? "S" : "D";
            int max = 0;
            foreach (string code in codes ?? Enumerable.Empty<string>())
            {
                if (code != null && code.StartsWith(prefix, StringComparison.Ordinal)
                    && int.TryParse(code.Substring(prefix.Length), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n))
                {
                    max = Math.Max(max, n);
                }
            }

            return prefix + (max + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Mã kế tiếp xét MỌI mã của bản vẽ: mẫu block + ô cửa tự thêm, trừ <paramref name="except"/> (chính ô đang đổi loại).</summary>
        public static string NextCode(PartnerBaseSettings settings, string kind, object? except = null) =>
            NextCode(settings.OpeningTypes.Where(t => !ReferenceEquals(t, except)).Select(t => t.Code)
                .Concat(settings.OpeningTypes.SelectMany(t => t.Sizes ?? new List<PartnerSizeCode>()).Select(s => s.Code))
                .Concat(settings.ManualOpenings.Where(m => !ReferenceEquals(m, except)).Select(m => m.Code)), kind);
    }

    /// <summary>Một bề rộng của mẫu cửa đối tác và mã của nó (D1, D2…).</summary>
    [DataContract]
    public sealed class PartnerSizeCode
    {
        [DataMember(Name = "width", Order = 1)]
        public double Width { get; set; }

        [DataMember(Name = "code", Order = 2)]
        public string Code { get; set; } = string.Empty;
    }

    /// <summary>
    /// Tách mã cửa đối tác theo bề rộng (người dùng 30/11): mẫu block có ô nhiều bề rộng → bề rộng nhiều ô nhất (bằng nhau → nhỏ hơn) giữ mã của mẫu, bề rộng khác lấy mã kế tiếp
    /// (D2, D3… / S2…). Mã đã cấp giữ nguyên; chỉ cấp cho bề rộng mới. Thuần — test <c>PartnerRoomsTests</c>.
    /// </summary>
    public static class PartnerOpeningCodes
    {
        /// <summary>Cấp mã cho bề rộng chưa có mã; true = có thêm.</summary>
        public static bool Assign(PartnerBaseSettings settings, IEnumerable<(string Block, double Width)> openings)
        {
            if (settings is null)
            {
                return false;
            }

            bool changed = false;
            List<(string Block, double Width)> list = (openings ?? Enumerable.Empty<(string, double)>()).Where(o => o.Width > 1)
                .Select(o => (o.Block, TPArch.Core.Walls.DoorSamples.RoundWidth(o.Width))).ToList();
            foreach (PartnerOpeningType type in settings.OpeningTypes.Where(t => t.Kind != PartnerOpeningType.Skip && t.Code.Length > 0))
            {
                List<(double Width, int Count)> widths = list.Where(o => string.Equals(o.Block, type.Block, StringComparison.OrdinalIgnoreCase))
                    .GroupBy(o => o.Width).Select(g => (g.Key, g.Count())).OrderByDescending(g => g.Item2).ThenBy(g => g.Key).ToList();
                if (widths.Count == 0)
                {
                    continue;
                }

                type.Sizes ??= new List<PartnerSizeCode>();
                if (type.Sizes.Count == 0)
                {
                    type.Sizes.Add(new PartnerSizeCode { Width = widths[0].Width, Code = type.Code });
                    changed = true;
                }

                foreach ((double width, int _) in widths.OrderBy(w => w.Width))
                {
                    if (type.Sizes.Any(s => Math.Abs(s.Width - width) < 0.5))
                    {
                        continue;
                    }

                    type.Sizes.Add(new PartnerSizeCode { Width = width, Code = PartnerOpeningType.NextCode(settings, type.Kind) });
                    changed = true;
                }
            }

            return changed;
        }
    }

    /// <summary>Sửa riêng MỘT ô cửa (mini panel "Riêng"): khóa = vị trí giữa khe (toạ độ thật, làm tròn 10 mm — <see cref="PartnerRooms.OpeningKey"/>).</summary>
    [DataContract]
    public sealed class PartnerOpeningOverride
    {
        [DataMember(Name = "key", Order = 1)]
        public string Key { get; set; } = string.Empty;

        [DataMember(Name = "kind", Order = 2)]
        public string Kind { get; set; } = PartnerOpeningType.Door;

        [DataMember(Name = "height", Order = 3)]
        public double Height { get; set; }

        [DataMember(Name = "sill", Order = 4)]
        public double Sill { get; set; }

        [DataMember(Name = "lintelTop", Order = 5, EmitDefaultValue = false)]
        public bool? LintelTop { get; set; }

        [DataMember(Name = "lintelBottom", Order = 6, EmitDefaultValue = false)]
        public bool? LintelBottom { get; set; }

        /// <summary>Mẫu 3 mặt của cửa (spec walls/door-views.md); null = chưa chọn mẫu (hình mặc định).</summary>
        [DataMember(Name = "style", Order = 7, EmitDefaultValue = false)]
        public Walls.OpeningStyle? Style { get; set; }

        /// <summary>Mã riêng của ô này (người dùng đổi tên trên mini panel lúc Riêng — 09/12); null = mã của mẫu theo bề rộng.</summary>
        [DataMember(Name = "code", Order = 8, EmitDefaultValue = false)]
        public string? Code { get; set; }
    }

    /// <summary>Ô cửa bấm 2 mép (toạ độ thật, trên mặt trong tường): loại / cao / bậu / mã riêng.</summary>
    [DataContract]
    public sealed class PartnerManualOpening
    {
        [DataMember(Name = "ax", Order = 1)]
        public double Ax { get; set; }

        [DataMember(Name = "ay", Order = 2)]
        public double Ay { get; set; }

        [DataMember(Name = "bx", Order = 3)]
        public double Bx { get; set; }

        [DataMember(Name = "by", Order = 4)]
        public double By { get; set; }

        [DataMember(Name = "kind", Order = 5)]
        public string Kind { get; set; } = PartnerOpeningType.Door;

        [DataMember(Name = "height", Order = 6)]
        public double Height { get; set; } = 2200;

        [DataMember(Name = "sill", Order = 7)]
        public double Sill { get; set; }

        [DataMember(Name = "code", Order = 8)]
        public string Code { get; set; } = string.Empty;

        [DataMember(Name = "lintelTop", Order = 9, EmitDefaultValue = false)]
        public bool? LintelTop { get; set; }

        [DataMember(Name = "lintelBottom", Order = 10, EmitDefaultValue = false)]
        public bool? LintelBottom { get; set; }

        /// <summary>Mẫu 3 mặt của cửa (spec walls/door-views.md); null = chưa chọn mẫu (hình mặc định).</summary>
        [DataMember(Name = "style", Order = 11, EmitDefaultValue = false)]
        public Walls.OpeningStyle? Style { get; set; }

        public Segment2 Gap => new Segment2(new Vector2(Ax, Ay), new Vector2(Bx, By));
    }

    /// <summary>Một thay đổi từ mini panel cửa nền đối tác (đợt 2b). Trường null = giữ.</summary>
    public sealed class PartnerOpeningPatch
    {
        public string? Kind { get; set; }

        /// <summary>Bề rộng ô cửa (mm) — chỉ cửa xref đổi được (người dùng 09/12 "thêm độ rộng cửa vào bảng"); cửa nền đối tác rộng theo nét đối tác.</summary>
        public double? Width { get; set; }

        public double? Height { get; set; }

        public double? Sill { get; set; }

        /// <summary>true = chuyển sang Riêng (chỉ ô này), false = về Đồng bộ (theo mẫu).</summary>
        public bool? Own { get; set; }

        /// <summary>Bật / tắt đà lanh tô trên / dưới.</summary>
        public bool? LintelTop { get; set; }

        public bool? LintelBottom { get; set; }

        /// <summary>Mặt cửa (<see cref="Walls.DoorViewKind"/>) đặt mẫu <see cref="Sample"/> (null = bỏ mẫu mặt đó).</summary>
        public string? SampleView { get; set; }

        public Walls.DoorSample? Sample { get; set; }

        /// <summary>Mẫu thư viện chọn trên panel: thay mọi mặt mẫu + vị trí trong tường bằng của mẫu này.</summary>
        public Walls.OpeningStyle? LibraryStyle { get; set; }

        /// <summary>Xoay / lật mẫu đang có của mặt <see cref="SampleView"/> (<see cref="Walls.DoorSampleTransform"/>) thay cho <see cref="Sample"/>.</summary>
        public string? SampleTransform { get; set; }

        /// <summary>Vị trí mẫu trong bề dày tường (<see cref="Walls.DoorDepthPlacement"/>).</summary>
        public string? DepthPlacement { get; set; }

        /// <summary>Đổi tên mã cửa (bấm mã trên đầu mini panel — người dùng 09/12 "tự do đổi tên"); rỗng / null = giữ.</summary>
        public string? Code { get; set; }

        /// <summary>Mã mới đã bỏ khoảng trắng hai đầu; null = patch không đổi mã.</summary>
        public string? CleanCode => string.IsNullOrWhiteSpace(Code) ? null : Code!.Trim();

        /// <summary>Cấu tạo theo MÃ (10/12, ô ▸ Cấu tạo) — ghi bản ghi cấu tạo của bản vẽ cho <see cref="BuildCode"/>; trống = bỏ. Không đổi cửa.</summary>
        public string? Construction { get; set; }

        /// <summary>Mã cửa lúc gõ cấu tạo (panel có thể đã sang cửa khác khi lệnh chạy).</summary>
        public string? BuildCode { get; set; }
    }

    /// <summary>Trạng thái một ô cửa nền đối tác cho mini panel.</summary>
    public sealed class PartnerOpeningState
    {
        public string Kind { get; set; } = PartnerOpeningType.Door;

        /// <summary>Bề rộng ô cửa (mm): cửa xref = rộng cửa; nền đối tác = khoảng giữa hai mép (chỉ xem).</summary>
        public double Width { get; set; }

        public double Height { get; set; }

        public double Sill { get; set; }

        /// <summary>Đang sửa riêng (có <see cref="PartnerOpeningOverride"/>).</summary>
        public bool Own { get; set; }

        /// <summary>Ô cửa bấm 2 mép (không có mẫu — Đồng bộ / Riêng không áp).</summary>
        public bool Manual { get; set; }

        /// <summary>Cửa tool nằm trong xref đã chuẩn hóa: "Bỏ" là Ô trống, có nút mở tab xref (<see cref="XrefDoorEdits"/>).</summary>
        public bool Xref { get; set; }

        public string Code { get; set; } = string.Empty;

        /// <summary>Đà lanh tô trên / dưới đang có (đã tính mặc định theo loại).</summary>
        public bool LintelTop { get; set; } = true;

        public bool LintelBottom { get; set; }

        /// <summary>Mẫu 3 mặt đang dùng (bản chép) — ảnh xem trước trên panel.</summary>
        public Walls.OpeningStyle Style { get; set; } = new Walls.OpeningStyle();
    }

    /// <summary>
    /// Sửa ô cửa nền đối tác từ mini panel (đợt 2b, người dùng 28/11 "làm 2b"): Đồng bộ = sửa MẪU (mọi ô cùng block — cũng là cách đổi mẫu đã hỏi); Riêng = chỉ ô này
    /// (<see cref="PartnerOpeningOverride"/> theo khóa vị trí); ô bấm 2 mép = sửa thẳng ô đó, "Bỏ" = xóa ô. Thuần — test <c>PartnerRoomsTests</c>.
    /// </summary>
    public static class PartnerOpeningEdits
    {
        /// <summary>Bề rộng ô cửa nhỏ nhất gõ được trên mini panel (mm).</summary>
        public const double MinWidth = 100;

        public static PartnerOpeningState Current(PartnerBaseSettings settings, string key, string block, double width = 0)
        {
            PartnerOpeningState state = CurrentState(settings, key, block, width);
            state.Width = width;
            return state;
        }

        private static PartnerOpeningState CurrentState(PartnerBaseSettings settings, string key, string block, double width)
        {
            if (Manual(settings, block) is PartnerManualOpening hand)
            {
                return Lintels(new PartnerOpeningState { Kind = hand.Kind, Height = hand.Height, Sill = hand.Sill, Manual = true, Code = hand.Code, Style = Copy(hand.Style) }, hand.LintelTop, hand.LintelBottom);
            }

            PartnerOpeningType type = Type(settings, block) ?? new PartnerOpeningType { Block = block };
            if (settings.OpeningOverrides.FirstOrDefault(o => o.Key == key) is PartnerOpeningOverride own)
            {
                return Lintels(new PartnerOpeningState { Kind = own.Kind, Height = own.Height, Sill = own.Sill, Own = true, Code = string.IsNullOrWhiteSpace(own.Code) ? type.CodeFor(width) : own.Code!, Style = Copy(own.Style ?? type.Style) }, own.LintelTop, own.LintelBottom);
            }

            return Lintels(new PartnerOpeningState { Kind = type.Kind, Height = type.Height, Sill = type.Sill, Code = type.CodeFor(width), Style = Copy(type.Style) }, type.LintelTop, type.LintelBottom);
        }

        private static Walls.OpeningStyle Copy(Walls.OpeningStyle? style) => style?.Clone() ?? new Walls.OpeningStyle();

        /// <summary>Đặt / bỏ mẫu một mặt + vị trí trong tường (spec door-views.md); kiểu không còn mẫu và vị trí mặc định → null (JSON gọn). true = có đổi.</summary>
        private static bool SetStyle(Walls.OpeningStyle? current, PartnerOpeningPatch patch, out Walls.OpeningStyle? result)
        {
            result = current;
            if (!ChangeStyle(current, patch, out Walls.OpeningStyle style))
            {
                return false;
            }

            result = style.Samples.Count == 0 && style.DepthPlacement == Walls.DoorDepthPlacement.Open ? null : style;
            return true;
        }

        /// <summary>Bản chép chi tiết vẽ đã áp phần mẫu 3 mặt / vị trí trong tường của <paramref name="patch"/>; false = không đổi (dùng chung cửa nền đối tác + cửa xref).</summary>
        internal static bool ChangeStyle(Walls.OpeningStyle? current, PartnerOpeningPatch patch, out Walls.OpeningStyle style)
        {
            style = current?.Clone() ?? new Walls.OpeningStyle();
            if (patch.SampleView is null && patch.DepthPlacement is null && patch.LibraryStyle is null)
            {
                return false;
            }

            string before = Persistence.JsonCodec.Serialize(style);
            if (patch.LibraryStyle != null)
            {
                style.Samples = patch.LibraryStyle.Clone().Samples; // mẫu thư viện: đủ 3 mặt + vị trí trong tường
                style.DepthPlacement = patch.LibraryStyle.DepthPlacement;
            }
            else if (patch.SampleView != null && patch.SampleTransform != null)
            {
                if (style.Sample(patch.SampleView) is Walls.DoorSample existing)
                {
                    style.SetSample(patch.SampleView, TPArch.Core.Walls.DoorSamples.Transformed(existing, patch.SampleTransform));
                }
            }
            else if (patch.SampleView != null)
            {
                style.SetSample(patch.SampleView, patch.Sample);
            }

            if (patch.DepthPlacement != null)
            {
                Walls.DoorSamples.Place(style, patch.DepthPlacement); // bỏ khoảng trống mẫu → Phía mở sát mặt (10/12)
            }

            style.Normalize();
            return Persistence.JsonCodec.Serialize(style) != before;
        }

        /// <summary>Đà trên / dưới đang có: nút đã bấm, không thì mặc định theo loại (cửa sổ có đà dưới).</summary>
        private static PartnerOpeningState Lintels(PartnerOpeningState state, bool? top, bool? bottom)
        {
            state.LintelTop = top ?? true;
            state.LintelBottom = bottom ?? state.Kind == PartnerOpeningType.Window;
            return state;
        }

        /// <summary>
        /// Cao ô cửa khi gõ ĐỈNH cửa trên mini panel (người dùng 09/12 — như ô "Cao độ đỉnh cửa" của bảng cửa 26/11): cao = đỉnh − bậu, bậu giữ. null = đỉnh không cao hơn bậu.
        /// </summary>
        public static double? HeightFromTop(double top, double sill)
        {
            double height = top - sill;
            return double.IsNaN(height) || double.IsInfinity(height) || height < 1 ? (double?)null : height;
        }

        /// <summary>Áp <paramref name="patch"/>; true = có đổi.</summary>
        /// <param name="width">Bề rộng ô cửa đang sửa — đổi tên mã Đồng bộ đổi đúng mã theo cỡ của ô này (<see cref="PartnerOpeningType.Sizes"/>); 0 = không rõ.</param>
        public static bool Apply(PartnerBaseSettings settings, string key, string block, PartnerOpeningPatch patch, double width = 0)
        {
            if (settings is null || patch is null)
            {
                return false;
            }

            if (Manual(settings, block) is PartnerManualOpening hand)
            {
                if (patch.Kind == PartnerOpeningType.Skip)
                {
                    settings.ManualOpenings.Remove(hand); // "Bỏ" ô cửa tay = xóa ô
                    return true;
                }

                return Set(hand, patch, settings);
            }

            PartnerOpeningType? type = Type(settings, block);
            if (type is null)
            {
                string kind0 = patch.Kind ?? PartnerOpeningType.Door;
                (double h0, double s0) = PartnerOpeningType.Defaults(kind0);
                type = new PartnerOpeningType { Block = block, Kind = kind0, Height = h0, Sill = s0, Code = PartnerOpeningType.NextCode(settings, kind0) };
                settings.OpeningTypes.Add(type);
            }

            PartnerOpeningOverride? own = settings.OpeningOverrides.FirstOrDefault(o => o.Key == key);
            bool changed = false;
            if (patch.Own == true && own is null)
            {
                own = new PartnerOpeningOverride { Key = key, Kind = type.Kind, Height = type.Height, Sill = type.Sill, LintelTop = type.LintelTop, LintelBottom = type.LintelBottom, Style = type.Style?.Clone() };
                settings.OpeningOverrides.Add(own);
                changed = true;
            }
            else if (patch.Own == false && own != null)
            {
                settings.OpeningOverrides.Remove(own);
                own = null;
                changed = true;
            }

            if (own != null)
            {
                changed |= Set(own, patch);
                if (patch.CleanCode is string ownCode && ownCode != (string.IsNullOrWhiteSpace(own.Code) ? type.CodeFor(width) : own.Code))
                {
                    own.Code = ownCode; // Riêng: chỉ ô này mang mã mới
                    changed = true;
                }

                return changed;
            }

            string before = type.Kind;
            changed |= Set(type, patch);
            if (type.Kind != before && type.Kind != PartnerOpeningType.Skip && !Prefixed(type.Code, type.Kind))
            {
                type.Code = PartnerOpeningType.NextCode(settings, type.Kind, type); // cửa đi → cửa sổ: D… → S…
            }

            if (patch.CleanCode is string code)
            {
                changed |= Rename(type, code, width);
            }

            return changed;
        }

        /// <summary>
        /// Đổi tên mã của mẫu (Đồng bộ, 09/12): ô rộng <paramref name="width"/> có mã theo cỡ → đổi mã cỡ đó (cỡ đang mang mã của mẫu → đổi cả mã mẫu); chưa tách mã theo cỡ
        /// → mã mẫu (kèm các cỡ đang mang mã đó).
        /// </summary>
        private static bool Rename(PartnerOpeningType type, string code, double width)
        {
            if (type.CodeFor(width) == code)
            {
                return false;
            }

            double w = TPArch.Core.Walls.DoorSamples.RoundWidth(width);
            PartnerSizeCode? size = width > 1 ? type.Sizes?.FirstOrDefault(s => Math.Abs(s.Width - w) < 0.5) : null;
            if (size is null)
            {
                foreach (PartnerSizeCode same in (type.Sizes ?? new List<PartnerSizeCode>()).Where(s => s.Code == type.Code))
                {
                    same.Code = code;
                }

                type.Code = code;
                return true;
            }

            if (size.Code == type.Code)
            {
                type.Code = code;
            }

            size.Code = code;
            return true;
        }

        private static bool Set(PartnerOpeningOverride target, PartnerOpeningPatch patch)
        {
            bool changed = false;
            if (patch.Kind != null && patch.Kind != target.Kind)
            {
                target.Kind = patch.Kind;
                changed = true;
            }

            if (patch.Height is double h && Math.Abs(h - target.Height) > 1e-6)
            {
                target.Height = h;
                changed = true;
            }

            if (patch.Sill is double s && Math.Abs(s - target.Sill) > 1e-6)
            {
                target.Sill = s;
                changed = true;
            }

            if (patch.LintelTop is bool top && target.LintelTop != top)
            {
                target.LintelTop = top;
                changed = true;
            }

            if (patch.LintelBottom is bool bottom && target.LintelBottom != bottom)
            {
                target.LintelBottom = bottom;
                changed = true;
            }

            if (SetStyle(target.Style, patch, out Walls.OpeningStyle? style))
            {
                target.Style = style;
                changed = true;
            }

            return changed;
        }

        private static bool Set(PartnerOpeningType target, PartnerOpeningPatch patch)
        {
            var temp = new PartnerOpeningOverride { Kind = target.Kind, Height = target.Height, Sill = target.Sill, LintelTop = target.LintelTop, LintelBottom = target.LintelBottom, Style = target.Style };
            bool changed = Set(temp, patch);
            target.Kind = temp.Kind;
            target.Height = temp.Height;
            target.Sill = temp.Sill;
            target.LintelTop = temp.LintelTop;
            target.LintelBottom = temp.LintelBottom;
            target.Style = temp.Style;
            return changed;
        }

        private static bool Set(PartnerManualOpening target, PartnerOpeningPatch patch, PartnerBaseSettings settings)
        {
            var temp = new PartnerOpeningOverride { Kind = target.Kind, Height = target.Height, Sill = target.Sill, LintelTop = target.LintelTop, LintelBottom = target.LintelBottom, Style = target.Style };
            bool changed = Set(temp, patch);
            target.Style = temp.Style;
            if (temp.Kind != target.Kind && !Prefixed(target.Code, temp.Kind))
            {
                target.Code = PartnerOpeningType.NextCode(settings, temp.Kind, target);
            }

            target.Kind = temp.Kind;
            target.Height = temp.Height;
            target.Sill = temp.Sill;
            target.LintelTop = temp.LintelTop;
            target.LintelBottom = temp.LintelBottom;
            if (patch.CleanCode is string code && code != target.Code)
            {
                target.Code = code;
                changed = true;
            }

            return changed;
        }

        private static bool Prefixed(string code, string kind) => (code ?? string.Empty).StartsWith(kind == PartnerOpeningType.Window ? "S" : "D", StringComparison.Ordinal);

        private static PartnerOpeningType? Type(PartnerBaseSettings settings, string block) =>
            settings.OpeningTypes.FirstOrDefault(t => string.Equals(t.Block, block, StringComparison.OrdinalIgnoreCase));

        private static PartnerManualOpening? Manual(PartnerBaseSettings settings, string block)
        {
            if (block is null || !block.StartsWith(PartnerRooms.ManualPrefix, StringComparison.Ordinal)
                || !int.TryParse(block.Substring(PartnerRooms.ManualPrefix.Length), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int index))
            {
                return null;
            }

            return index >= 0 && index < settings.ManualOpenings.Count ? settings.ManualOpenings[index] : null;
        }
    }

    /// <summary>Ô cửa của đối tác = khung bao chữ nhật (4 góc theo thứ tự, toạ độ thật) của một block cửa.</summary>
    public sealed class PartnerOpening
    {
        public PartnerOpening(IReadOnlyList<Vector2> corners)
        {
            if (corners is null || corners.Count != 4)
            {
                throw new ArgumentException("Ô cửa cần đúng 4 góc.", nameof(corners));
            }

            Corners = corners.ToList();
        }

        public IReadOnlyList<Vector2> Corners { get; }

        /// <summary>Tên mẫu block (block động → tên block gốc) — khóa hỏi loại / cao / bậu một lần.</summary>
        public string Block { get; set; } = string.Empty;

        /// <summary>Layer hiệu dụng của bản chèn (gợi ý loại cửa).</summary>
        public string Layer { get; set; } = string.Empty;

        /// <summary>Khung nới ra mỗi phía <paramref name="margin"/> theo hai cạnh của chính khung (khung xoay vẫn đúng).</summary>
        public List<Vector2> Grown(double margin)
        {
            Vector2 p0 = Corners[0], p1 = Corners[1], p3 = Corners[3];
            Vector2 u = (p1 - p0).Length > Tolerance.Length ? (p1 - p0).Normalized() : new Vector2(1, 0);
            Vector2 v = (p3 - p0).Length > Tolerance.Length ? (p3 - p0).Normalized() : u.PerpendicularLeft();
            return new List<Vector2>
            {
                p0 - (u * margin) - (v * margin),
                Corners[1] + (u * margin) - (v * margin),
                Corners[2] + (u * margin) + (v * margin),
                p3 - (u * margin) + (v * margin),
            };
        }
    }

    /// <summary>Nét đối tác đã gom (toạ độ thật): mặt tường, đường bao cột, ô cửa.</summary>
    public sealed class PartnerOutline
    {
        public List<Segment2> Walls { get; } = new List<Segment2>();

        public List<IReadOnlyList<Vector2>> Columns { get; } = new List<IReadOnlyList<Vector2>>();

        public List<PartnerOpening> Openings { get; } = new List<PartnerOpening>();

        /// <summary>Ô cửa bấm 2 mép (từ thiết lập) — vừa là khe khép phòng, vừa là ô cửa.</summary>
        public List<PartnerManualOpening> Manual { get; } = new List<PartnerManualOpening>();

        /// <summary>
        /// Bản chèn block KHÁC (layer chưa chỉ là cửa, cỡ ≤ <see cref="PartnerRooms.AutoMaxGap"/>) — ứng viên cửa cho khe tự khép: block nằm vắt qua khe tường = cửa (người dùng
        /// 28/11: cửa sổ đối tác để layer khác, chỉ một layer cửa thì phòng không kín).
        /// </summary>
        public List<PartnerOpening> Blocks { get; } = new List<PartnerOpening>();

        internal string? AutoKey;

        internal List<PartnerAutoGap>? AutoCache;
    }

    /// <summary>Khe tự khép (<see cref="PartnerRooms.AutoGaps"/>): đoạn nối hai đầu nét tường thẳng hàng.</summary>
    public sealed class PartnerAutoGap
    {
        public PartnerAutoGap(Segment2 gap, PartnerOpening? block, bool twin, IEnumerable<PartnerOpening>? covering = null)
        {
            Gap = gap;
            Block = block;
            Twin = twin;
            Covering = covering?.ToList() ?? (block is null ? new List<PartnerOpening>() : new List<PartnerOpening> { block });
        }

        /// <summary>MỌI block cùng phủ khe (hai cửa sổ liền nhau phủ khe 2800 — 28/11) — đều là cửa khi chép nền ("sai layer cửa").</summary>
        public IReadOnlyList<PartnerOpening> Covering { get; }

        public Segment2 Gap { get; }

        /// <summary>Block (mọi layer) phủ kín khe — cửa / cửa sổ của đối tác; null = khe trống.</summary>
        public PartnerOpening? Block { get; }

        /// <summary>Mặt tường bên kia cũng hở đúng chỗ này (khe xuyên tường hai mặt) — ô cửa / lối đi chắc chắn.</summary>
        public bool Twin { get; }

        /// <summary>Luôn khép khi dò phòng: có block phủ hoặc xuyên tường hai mặt.</summary>
        public bool Sure => Block != null || Twin;
    }

    /// <summary>
    /// Dò phòng + suy tường trên nền đối tác (spec partner-base câu 3, đã thử trên file mẫu của người dùng 27/11). Mặt tường đối tác là nét RỜI, hở ở ô cửa → bắc cầu khe
    /// giữa hai đầu nét thẳng hàng nằm trong khung ô cửa, rồi tìm vùng kín như lệnh BOUNDARY (<see cref="RegionFinder"/>). Thuần — test <c>PartnerRoomsTests</c>.
    /// </summary>
    public static class PartnerRooms
    {
        /// <summary>Khung ô cửa nới ra (mm) để lấy đầu nét mặt trong của tường — block cửa thường chỉ phủ một phần bề dày tường (cửa sổ sát mặt ngoài).</summary>
        public const double OpeningMargin = 250;

        public const double MinBridge = 300;

        public const double MaxBridge = 6000;

        /// <summary>Bề dày tường khi không có nét song song nào đo được.</summary>
        public const double FallbackThickness = 200;

        /// <summary>Mặt ngoài cách mặt trong tối thiểu / tối đa (mm) mới coi là bề dày tường.</summary>
        public const double MinThickness = 50;

        public const double MaxThickness = 600;

        /// <summary>Cạnh biên phòng ngắn nhất (mm) khi dò trên nét đối tác: gờ cột / má tường 50 mm là hình thật (thử file mẫu 27/11), chỉ loại cạnh gần bằng 0.</summary>
        public const double MinEdge = 10;

        private const double ParallelSine = 0.02;

        /// <summary>
        /// Đoạn bắc qua ô cửa: hai đầu nét tường cùng nằm trong một khung ô cửa (đã nới), đoạn nối thẳng hàng với cả hai nét, khe nằm GIỮA hai đầu (mỗi nét đi ra xa
        /// đầu kia), mọi điểm của đoạn nằm trong khung ô cửa; mỗi đầu lấy đoạn ngắn nhất.
        /// </summary>
        public static List<Segment2> Bridges(IReadOnlyList<Segment2> walls, IReadOnlyList<PartnerOpening> openings) =>
            OpeningGaps(walls, openings).Select(g => g.Gap).ToList();

        /// <summary>Như <see cref="Bridges"/>, kèm ô cửa chứa khe (khung chứa trung điểm; không có → khung gần nhất).</summary>
        public static List<(Segment2 Gap, PartnerOpening Opening)> OpeningGaps(IReadOnlyList<Segment2> walls, IReadOnlyList<PartnerOpening> openings)
        {
            var gaps = new List<(Segment2, PartnerOpening)>();
            if (walls is null || openings is null || openings.Count == 0)
            {
                return gaps;
            }

            var result = new List<Segment2>();

            List<List<Vector2>> boxes = openings.Select(o => o.Grown(OpeningMargin)).ToList();
            bool Inside(Vector2 p) => boxes.Any(b => RegionFinder.Contains(b, p));
            var ends = new List<(Vector2 P, Vector2 Dir, Vector2 Away)>();
            foreach (Segment2 w in walls.Where(w => w.Length > Tolerance.Length))
            {
                if (Inside(w.Start))
                {
                    ends.Add((w.Start, w.Direction, w.Direction));
                }

                if (Inside(w.End))
                {
                    ends.Add((w.End, w.Direction, w.Direction * -1));
                }
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach ((Vector2 P, Vector2 Dir, Vector2 Away) a in ends)
            {
                Vector2? best = null;
                double bestLength = double.MaxValue;
                foreach ((Vector2 P, Vector2 Dir, Vector2 Away) b in ends)
                {
                    Vector2 d = b.P - a.P;
                    double length = d.Length;
                    if (length < MinBridge || length > MaxBridge || length >= bestLength)
                    {
                        continue;
                    }

                    Vector2 u = d / length;
                    if (Math.Abs(u.Cross(a.Dir)) > ParallelSine || Math.Abs(u.Cross(b.Dir)) > ParallelSine || u.Dot(a.Away) > -0.9 || u.Dot(b.Away) < 0.9)
                    {
                        continue;
                    }

                    bool inside = true;
                    for (int k = 1; k < 10 && inside; k++)
                    {
                        inside = Inside(a.P + (d * (k / 10.0)));
                    }

                    if (inside)
                    {
                        best = b.P;
                        bestLength = length;
                    }
                }

                if (best is Vector2 other)
                {
                    string key = Key(a.P, other);
                    if (seen.Add(key))
                    {
                        result.Add(new Segment2(a.P, other));
                    }
                }
            }

            foreach (Segment2 gap in result)
            {
                Vector2 mid = (gap.Start + gap.End) / 2;
                int index = boxes.FindIndex(b => RegionFinder.Contains(b, mid));
                if (index < 0)
                {
                    index = Enumerable.Range(0, openings.Count).OrderBy(i => ((openings[i].Corners[0] + openings[i].Corners[2]) / 2).DistanceTo(mid)).First();
                }

                gaps.Add((gap, openings[index]));
            }

            return gaps;
        }

        /// <summary>
        /// Bề rộng từng ô cửa theo mẫu block trên cả nền (một số cho mỗi bản chèn — khe dài nhất của nó; khe tự khép chỉ khi một block phủ) — để tách mã theo cỡ
        /// (<see cref="PartnerOpeningCodes.Assign"/>).
        /// </summary>
        public static List<(string Block, double Width)> OpeningWidths(PartnerOutline outline)
        {
            var result = new List<(string Block, double Width)>();
            if (outline is null)
            {
                return result;
            }

            foreach (IGrouping<PartnerOpening, (Segment2 Gap, PartnerOpening Opening)> group in OpeningGaps(outline.Walls, outline.Openings).GroupBy(g => g.Opening))
            {
                result.Add((group.Key.Block, group.Max(g => g.Gap.Length)));
            }

            foreach (PartnerAutoGap auto in AutoGaps(outline).Where(g => g.Block != null && g.Covering.Count <= 1))
            {
                result.Add((auto.Block!.Block, auto.Gap.Length));
            }

            return result;
        }

        /// <summary>Khóa CHUNG của một bản chèn cửa (nhiều khe — hai mặt tường): khóa nhỏ nhất theo thứ tự chữ.</summary>
        public static string CanonicalKey(IEnumerable<Segment2> gaps) =>
            (gaps ?? Enumerable.Empty<Segment2>()).Select(OpeningKey).OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault() ?? string.Empty;

        /// <summary>Khóa vị trí một ô cửa: giữa khe, toạ độ thật làm tròn 10 mm ("x;y") — dùng cho sửa riêng (<see cref="PartnerOpeningOverride"/>) và mã ô cửa.</summary>
        public static string OpeningKey(Segment2 gap)
        {
            Vector2 mid = (gap.Start + gap.End) / 2;
            string R(double v) => (Math.Round(v / 10) * 10).ToString("0", System.Globalization.CultureInfo.InvariantCulture);
            return R(mid.X) + ";" + R(mid.Y);
        }

        /// <summary>Tiền tố mã ô cửa của nền đối tác ("nen:o:&lt;khóa&gt;") — bấm cửa trên hình triển khai nhận ra ô cửa nền đối tác.</summary>
        public const string OpeningIdPrefix = "nen:o:";

        /// <summary>Tiền tố mẫu của ô cửa bấm 2 mép ("tay:&lt;số&gt;").</summary>
        public const string ManualPrefix = "tay:";

        /// <summary>Khe tự khép dài nhất (mm) — ô cửa / lối đi trong một bức tường thẳng.</summary>
        public const double AutoMaxGap = 4000;

        /// <summary>Hai đầu nét coi là thẳng hàng khi lệch ngang tối đa (mm).</summary>
        private const double CollinearOffset = 10;

        /// <summary>
        /// Khe TỰ KHÉP (người dùng 28/11 "tool nên tự động đóng kín"): hai đầu nét tường thẳng hàng, quay mặt vào nhau, cách <see cref="MinBridge"/>…<see cref="AutoMaxGap"/>,
        /// đoạn nối không cắt / không chạy dọc nét tường hay cạnh cột nào, chưa là khe ô cửa / ô tự thêm. Kèm block phủ kín khe (mọi layer — <see cref="PartnerOutline.Blocks"/>,
        /// nhiều block nối nhau cũng được: thử 28/11 hai cửa sổ liền phủ khe 2800) và cờ xuyên tường hai mặt. Tính một lần mỗi bộ nét.
        /// </summary>
        public static List<PartnerAutoGap> AutoGaps(PartnerOutline outline)
        {
            if (outline is null)
            {
                throw new ArgumentNullException(nameof(outline));
            }

            string key = outline.Walls.Count + "|" + outline.Columns.Count + "|" + outline.Openings.Count + "|" + outline.Blocks.Count + "|" + outline.Manual.Count;
            if (outline.AutoCache != null && outline.AutoKey == key)
            {
                return outline.AutoCache;
            }

            List<Segment2> walls = outline.Walls.Where(w => w.Length > Tolerance.Length).ToList();
            List<Segment2> obstacles = walls.Concat(outline.Columns.Where(c => c != null && c.Count >= 3).SelectMany(c => Polyline2.Segments(c, true))).ToList();
            var taken = new List<Segment2>(OpeningGaps(walls, outline.Openings).Select(g => g.Gap));
            taken.AddRange(outline.Manual.Select(m => m.Gap));
            bool Taken(Vector2 p) => taken.Any(g => g.Start.DistanceTo(p) < 1 || g.End.DistanceTo(p) < 1);

            var ends = new List<(Vector2 P, Vector2 Dir, Vector2 Away)>();
            foreach (Segment2 w in walls)
            {
                ends.Add((w.Start, w.Direction, w.Direction));
                ends.Add((w.End, w.Direction, w.Direction * -1));
            }

            // Sắp theo X để chỉ xét cặp gần nhau (bản vẽ cả nhà có vài nghìn đầu nét).
            ends.Sort((x, y) => x.P.X.CompareTo(y.P.X));
            var gaps = new List<Segment2>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < ends.Count; i++)
            {
                (Vector2 P, Vector2 Dir, Vector2 Away) a = ends[i];
                if (Taken(a.P))
                {
                    continue;
                }

                Vector2? best = null;
                double bestLength = double.MaxValue;
                for (int j = 0; j < ends.Count; j++)
                {
                    (Vector2 P, Vector2 Dir, Vector2 Away) b = ends[j];
                    if (Math.Abs(b.P.X - a.P.X) > AutoMaxGap)
                    {
                        if (b.P.X > a.P.X)
                        {
                            break;
                        }

                        continue;
                    }

                    Vector2 d = b.P - a.P;
                    double length = d.Length;
                    if (length < MinBridge || length > AutoMaxGap || length >= bestLength)
                    {
                        continue;
                    }

                    Vector2 u = d / length;
                    if (Math.Abs(d.Cross(a.Dir)) > CollinearOffset || Math.Abs(u.Cross(b.Dir)) > ParallelSine || u.Dot(a.Away) > -0.9 || u.Dot(b.Away) < 0.9 || Taken(b.P))
                    {
                        continue;
                    }

                    if (!Blocked(new Segment2(a.P, b.P), obstacles))
                    {
                        best = b.P;
                        bestLength = length;
                    }
                }

                if (best is Vector2 other && seen.Add(Key(a.P, other)))
                {
                    gaps.Add(new Segment2(a.P, other));
                }
            }

            List<PartnerAutoGap> result = gaps.Select((g, i) =>
            {
                PartnerOpening? best = BlockOn(g, outline.Blocks, out List<PartnerOpening> covering);
                return new PartnerAutoGap(g, best, gaps.Where((h, j) => j != i).Any(h => Twins(g, h)), covering);
            }).ToList();
            outline.AutoKey = key;
            outline.AutoCache = result;
            return result;
        }

        /// <summary>Hai khe song song, cách nhau bằng một bề dày tường (<see cref="MinThickness"/>…<see cref="MaxThickness"/>), trùng nhau ≥ 80 % theo chiều dài.</summary>
        private static bool Twins(Segment2 g, Segment2 h)
        {
            Vector2 u = g.Direction;
            if (Math.Abs(u.Cross(h.Direction)) > ParallelSine)
            {
                return false;
            }

            double offset = Math.Abs((h.Start - g.Start).Cross(u));
            if (offset < MinThickness - 1 || offset > MaxThickness + 1)
            {
                return false;
            }

            double g0 = 0, g1 = g.Length;
            double h0 = (h.Start - g.Start).Dot(u), h1 = (h.End - g.Start).Dot(u);
            double overlap = Math.Min(g1, Math.Max(h0, h1)) - Math.Max(g0, Math.Min(h0, h1));
            return overlap >= 0.8 * Math.Min(g.Length, h.Length);
        }

        /// <summary>Đoạn nối bị nét khác cắt ngang / chạy dọc trong lòng (không tính chạm ở hai đầu).</summary>
        private static bool Blocked(Segment2 gap, IReadOnlyList<Segment2> obstacles)
        {
            double length = gap.Length;
            foreach (Segment2 o in obstacles)
            {
                // Khung bao loại nhanh.
                if (Math.Max(o.Start.X, o.End.X) < Math.Min(gap.Start.X, gap.End.X) - 1 || Math.Min(o.Start.X, o.End.X) > Math.Max(gap.Start.X, gap.End.X) + 1
                    || Math.Max(o.Start.Y, o.End.Y) < Math.Min(gap.Start.Y, gap.End.Y) - 1 || Math.Min(o.Start.Y, o.End.Y) > Math.Max(gap.Start.Y, gap.End.Y) + 1)
                {
                    continue;
                }

                if (gap.TryIntersectLines(o, out _, out double t, out double s))
                {
                    double margin = 1 / length;
                    if (t > margin && t < 1 - margin && s >= -1e-6 && s <= 1 + 1e-6)
                    {
                        return true;
                    }
                }

                // Chạy dọc trong lòng khe: nét thẳng hàng phủ một đoạn bên trong khe (dù ngắn — thử 28/11: khe 1150 vắt qua đoạn tường 250 ở đầu ô cửa 900 → cửa "D1 D1"
                // chồng nhau; trước đây chỉ xét 3 điểm 1/4, 1/2, 3/4 nên lọt).
                if (o.Length > Tolerance.Length && Math.Abs(o.Direction.Cross(gap.Direction)) < ParallelSine
                    && Math.Abs((o.Start - gap.Start).Cross(gap.Direction)) < 1 && Math.Abs((o.End - gap.Start).Cross(gap.Direction)) < 1)
                {
                    double a = (o.Start - gap.Start).Dot(gap.Direction), b = (o.End - gap.Start).Dot(gap.Direction);
                    if (Math.Min(length - 1, Math.Max(a, b)) - Math.Max(1, Math.Min(a, b)) > 1)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Block phủ kín khe: mọi điểm trên khe (cách ≤ 100 mm, cả hai đầu) nằm trong khung nới <see cref="OpeningMargin"/> của một block nào đó; trả block phủ nhiều điểm nhất
        /// (mẫu cửa của khe). Không phủ kín → null.
        /// </summary>
        private static PartnerOpening? BlockOn(Segment2 gap, IReadOnlyList<PartnerOpening> blocks, out List<PartnerOpening> covering)
        {
            covering = new List<PartnerOpening>();
            var near = new List<(PartnerOpening Block, List<Vector2> Grown)>();
            foreach (PartnerOpening block in blocks)
            {
                List<Vector2> grown = block.Grown(OpeningMargin);
                if (grown.Max(p => p.X) < Math.Min(gap.Start.X, gap.End.X) || grown.Min(p => p.X) > Math.Max(gap.Start.X, gap.End.X)
                    || grown.Max(p => p.Y) < Math.Min(gap.Start.Y, gap.End.Y) || grown.Min(p => p.Y) > Math.Max(gap.Start.Y, gap.End.Y))
                {
                    continue;
                }

                near.Add((block, grown));
            }

            if (near.Count == 0)
            {
                return null;
            }

            int steps = Math.Max(2, (int)Math.Ceiling(gap.Length / 100));
            var hits = new int[near.Count];
            for (int k = 0; k <= steps; k++)
            {
                Vector2 p = gap.PointAt(k / (double)steps);
                bool covered = false;
                for (int i = 0; i < near.Count; i++)
                {
                    if (RegionFinder.Contains(near[i].Grown, p))
                    {
                        hits[i]++;
                        covered = true;
                    }
                }

                if (!covered)
                {
                    return null;
                }
            }

            int bestIndex = 0;
            for (int i = 1; i < near.Count; i++)
            {
                if (hits[i] > hits[bestIndex])
                {
                    bestIndex = i;
                }
            }

            covering = near.Where((n, i) => hits[i] > 0).Select(n => n.Block).ToList();
            return near[bestIndex].Block;
        }

        /// <summary>
        /// Mã ô cửa trên hình triển khai: "nen:o:&lt;khóa&gt;;&lt;mẫu block&gt;" (tên block AutoCAD không chứa ";"); ô bấm 2 mép chỉ "nen:o:&lt;khóa&gt;". Bấm cửa → mini panel đọc
        /// lại khóa + mẫu (<see cref="TryParseOpeningId"/>).
        /// </summary>
        public static string OpeningId(string key, string? block, double width = 0) =>
            OpeningIdPrefix + key + (string.IsNullOrEmpty(block) || block!.StartsWith(ManualPrefix, StringComparison.Ordinal) ? string.Empty : ";" + block)
            + (width > 1 ? WidthMark + Math.Round(TPArch.Core.Walls.DoorSamples.RoundWidth(width)).ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty);

        /// <summary>Dấu bề rộng cuối mã ô cửa ("|900" — tên block AutoCAD không chứa "|"): panel biết mã theo cỡ (D1 / D2).</summary>
        public const string WidthMark = "|";

        /// <summary>Như <see cref="TryParseOpeningId(string?, PartnerBaseSettings?, out string, out string)"/>, kèm bề rộng (0 = mã cũ không có).</summary>
        public static bool TryParseOpeningId(string? id, PartnerBaseSettings? settings, out string key, out string block, out double width)
        {
            width = 0;
            string? plain = id;
            int mark = id?.LastIndexOf(WidthMark, StringComparison.Ordinal) ?? -1;
            if (id != null && mark > 0 && double.TryParse(id.Substring(mark + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double w))
            {
                width = w;
                plain = id.Substring(0, mark);
            }

            return TryParseOpeningId(plain, settings, out key, out block);
        }

        /// <summary>Tách mã ô cửa nền đối tác → khóa vị trí + mẫu block (ô bấm 2 mép → mẫu "tay:&lt;số&gt;" theo khóa trong <paramref name="settings"/>). Sai dạng → false.</summary>
        public static bool TryParseOpeningId(string? id, PartnerBaseSettings? settings, out string key, out string block)
        {
            key = string.Empty;
            block = string.Empty;
            if (id is null || !id.StartsWith(OpeningIdPrefix, StringComparison.Ordinal))
            {
                return false;
            }

            int widthMark = id.LastIndexOf(WidthMark, StringComparison.Ordinal);
            string rest = id.Substring(OpeningIdPrefix.Length, (widthMark > 0 ? widthMark : id.Length) - OpeningIdPrefix.Length);
            string[] parts = rest.Split(new[] { ';' }, 3);
            if (parts.Length < 2 || parts[0].Length == 0 || parts[1].Length == 0)
            {
                return false;
            }

            key = parts[0] + ";" + parts[1];
            if (parts.Length == 3 && parts[2].Length > 0)
            {
                block = parts[2];
                return true;
            }

            List<PartnerManualOpening> manual = settings?.ManualOpenings ?? new List<PartnerManualOpening>();
            for (int i = 0; i < manual.Count; i++)
            {
                if (OpeningKey(manual[i].Gap) == key)
                {
                    block = ManualPrefix + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Đặt ô cửa vào tường ngầm (đợt 2): mỗi khe tường bắc cầu nằm TRÊN cạnh phòng (mặt trong, cách ≤ 30 mm, trong phạm vi cạnh) → một <see cref="WallOpening"/>:
        /// tâm = giữa khe, rộng = dài khe, loại / cao / bậu / mã theo mẫu block (<paramref name="types"/>; mẫu "bỏ qua" → không đặt). Mẫu chưa có → vẫn đặt cửa đi mặc định và
        /// thêm ô cửa vào <paramref name="unknown"/> (lệnh hỏi người dùng). Ô bấm 2 mép (<see cref="PartnerOutline.Manual"/>) đặt như cửa của chính nó; sửa riêng theo khóa vị trí
        /// (<paramref name="overrides"/>). Trả số ô cửa đã đặt.
        /// </summary>
        public static int PlaceOpenings(IReadOnlyList<Wall> walls, PartnerOutline outline, IReadOnlyList<PartnerOpeningType> types, ICollection<PartnerOpening> unknown,
            IReadOnlyList<PartnerOpeningOverride>? overrides = null)
        {
            int placed = 0;
            if (walls is null || outline is null)
            {
                return placed;
            }

            List<(Segment2 Gap, PartnerOpening Opening)> gaps = OpeningGaps(outline.Walls, outline.Openings);
            var manual = new Dictionary<PartnerOpening, PartnerManualOpening>();
            for (int i = 0; i < outline.Manual.Count; i++)
            {
                Segment2 g = outline.Manual[i].Gap;
                var box = new PartnerOpening(new[] { g.Start, g.End, g.End, g.Start }) { Block = ManualPrefix + i.ToString(System.Globalization.CultureInfo.InvariantCulture) };
                manual[box] = outline.Manual[i];
                gaps.Add((g, box));
            }

            // Khe tự khép có block vắt qua (cửa trên layer chưa chỉ — 28/11): cửa theo mẫu block đó, hỏi một lần như ô cửa thường.
            gaps.AddRange(AutoGaps(outline).Where(x => x.Block != null).Select(x => (x.Gap, x.Block!)));

            // Khóa ô cửa CHUNG cho mọi khe của một bản chèn (hai mặt tường): mặt bằng phòng (bấm cửa trong block nền) và mặt cắt dùng cùng mã (30/11).
            Dictionary<PartnerOpening, List<string>> keysOf = gaps.GroupBy(x => x.Opening)
                .ToDictionary(g => g.Key, g => g.Select(x => OpeningKey(x.Gap)).Distinct().OrderBy(k => k, StringComparer.Ordinal).ToList());
            var taken = new List<(Wall Host, double From, double To)>();
            foreach ((Segment2 gap, PartnerOpening source) in gaps)
            {
                // Mỗi khe vào ĐÚNG một tường: tường (cạnh phòng) chứa phần dài nhất của khe — cạnh thẳng hàng bị gờ 50 mm chia đôi không nhận cửa hai lần (thử 28/11: "D1 D1").
                Wall? host = null;
                double hostFrom = 0, hostTo = 0, best = 0;
                foreach (Wall wall in walls)
                {
                    if (wall.Path.Count < 2)
                    {
                        continue;
                    }

                    var a = new Vector2(wall.Path[0].X, wall.Path[0].Y);
                    var b = new Vector2(wall.Path[1].X, wall.Path[1].Y);
                    double length = a.DistanceTo(b);
                    if (length < Tolerance.Length)
                    {
                        continue;
                    }

                    Vector2 u = (b - a) / length;
                    var n = new Vector2(u.Y, -u.X);
                    if (Math.Abs(gap.Direction.Cross(u)) > ParallelSine || Math.Abs((gap.Start - a).Dot(n)) > 30 || Math.Abs((gap.End - a).Dot(n)) > 30)
                    {
                        continue;
                    }

                    double s0 = (gap.Start - a).Dot(u), s1 = (gap.End - a).Dot(u);
                    double from = Math.Max(Math.Min(s0, s1), 0), to = Math.Min(Math.Max(s0, s1), length);
                    if (to - from > best)
                    {
                        best = to - from;
                        host = wall;
                        hostFrom = from;
                        hostTo = to;
                    }
                }

                if (host is null || best < MinBridge - 1)
                {
                    continue;
                }

                // Một chỗ trên tường chỉ MỘT ô cửa (28/11 — "cửa trùng nhau"): khe chồng lên ô đã đặt (khe ô cửa trước, ô bấm 2 mép, rồi khe tự khép) → bỏ.
                Wall owner = host;
                double spanFrom = hostFrom, spanTo = hostTo;
                if (taken.Any(x => ReferenceEquals(x.Host, owner) && Math.Min(x.To, spanTo) - Math.Max(x.From, spanFrom) > 1))
                {
                    continue;
                }

                taken.Add((owner, spanFrom, spanTo));
                PartnerOpeningType? type = manual.TryGetValue(source, out PartnerManualOpening? hand)
                    ? new PartnerOpeningType { Block = source.Block, Kind = hand.Kind, Height = hand.Height, Sill = hand.Sill, Code = hand.Code, LintelTop = hand.LintelTop, LintelBottom = hand.LintelBottom, Style = hand.Style }
                    : (types ?? Array.Empty<PartnerOpeningType>()).FirstOrDefault(x => string.Equals(x.Block, source.Block, StringComparison.OrdinalIgnoreCase));
                if (type is null)
                {
                    if (unknown != null && !unknown.Contains(source))
                    {
                        unknown.Add(source);
                    }

                    type = new PartnerOpeningType { Block = source.Block, Kind = PartnerOpeningType.Door };
                }

                List<string> siblings = keysOf.TryGetValue(source, out List<string>? all) ? all : new List<string> { OpeningKey(gap) };
                string key = siblings[0];
                string kind = type.Kind;
                double height = type.Height, sill = type.Sill;
                bool? lintelTop = type.LintelTop, lintelBottom = type.LintelBottom;
                Walls.OpeningStyle? style = type.Style;
                string name = type.CodeFor(hostTo - hostFrom); // khác bề rộng → khác mã (30/11)
                if ((overrides?.FirstOrDefault(o => o.Key == key) ?? overrides?.FirstOrDefault(o => siblings.Contains(o.Key))) is PartnerOpeningOverride own)
                {
                    kind = own.Kind; // sửa riêng ô này (mini panel "Riêng")
                    height = own.Height;
                    sill = own.Sill;
                    lintelTop = own.LintelTop;
                    lintelBottom = own.LintelBottom;
                    style = own.Style ?? type.Style; // ô Riêng tạo trước khi có mẫu → theo mẫu của kiểu
                    if (!string.IsNullOrWhiteSpace(own.Code))
                    {
                        name = own.Code!; // mã riêng đổi trên mini panel (09/12)
                    }
                }

                if (kind == PartnerOpeningType.Skip)
                {
                    continue;
                }

                bool window = kind == PartnerOpeningType.Window;
                host.Openings.Add(new WallOpening
                {
                    Id = OpeningId(key, source.Block, hostTo - hostFrom),
                    TypeId = source.Block, // mẫu — mini panel cửa đọc lại (Đồng bộ = sửa mẫu)
                    Name = name,
                    DoorTypeId = window ? "window" : string.Empty,
                    Symbol = window ? Settings.DoorSymbol.Window : Settings.DoorSymbol.Door1,
                    Station = (hostFrom + hostTo) / 2,
                    Width = hostTo - hostFrom,
                    Height = height,
                    SillHeight = sill,
                    LintelTop = lintelTop,
                    LintelBottom = lintelBottom,
                    Style = style?.Clone() ?? new Walls.OpeningStyle(), // mẫu 3 mặt (door-views.md) — mặt cắt / mặt đứng vẽ block mẫu
                });
                placed++;
            }

            return placed;
        }

        /// <summary>Mọi nét dùng để dò: mặt tường + cạnh cột + đoạn bắc qua ô cửa + ô tự thêm + khe tự khép chắc chắn (<paramref name="emptyGaps"/>: cả khe trống một mặt).</summary>
        public static List<Segment2> Lines(PartnerOutline outline, bool emptyGaps = false)
        {
            if (outline is null)
            {
                throw new ArgumentNullException(nameof(outline));
            }

            var lines = new List<Segment2>(outline.Walls.Where(w => w.Length > Tolerance.Length));
            foreach (IReadOnlyList<Vector2> column in outline.Columns.Where(c => c != null && c.Count >= 3))
            {
                lines.AddRange(Polyline2.Segments(column, true).Where(s => s.Length > Tolerance.Length));
            }

            lines.AddRange(Bridges(outline.Walls, outline.Openings));
            lines.AddRange(outline.Manual.Select(m => m.Gap).Where(g => g.Length > Tolerance.Length)); // ô cửa bấm 2 mép khép phòng như khe bắc cầu
            lines.AddRange(AutoGaps(outline).Where(x => emptyGaps || x.Sure).Select(x => x.Gap)); // khe tự khép (28/11)
            return lines;
        }

        /// <summary>Vùng kín nhỏ nhất quanh <paramref name="seed"/> (ngược chiều kim); không có → null.</summary>
        /// <summary>
        /// Vùng kín quanh <paramref name="seed"/>: nét + khe ô cửa + khe tự khép chắc chắn (<see cref="PartnerAutoGap.Sure"/>). Vẫn hở → thêm các khe trống một mặt gần
        /// đó rồi bỏ bớt từng khe nếu bỏ đi vùng vẫn kín — chỉ giữ khe THẬT CẦN (thử 28/11: khép cả lối 1100 vào tủ áo làm mất nửa phòng chữ L). null = không khép được.
        /// </summary>
        public static List<Vector2>? FindRoom(PartnerOutline outline, Vector2 seed)
        {
            List<Segment2> lines = Lines(outline);
            List<Vector2>? room = RegionFinder.Find(lines, seed);
            if (room != null)
            {
                return room;
            }

            List<Segment2> spare = AutoGaps(outline).Where(x => !x.Sure && x.Gap.DistanceTo(seed) <= SpareReach).Select(x => x.Gap).ToList();
            room = spare.Count == 0 ? null : RegionFinder.Find(lines.Concat(spare).ToList(), seed);
            if (room is null)
            {
                return null;
            }

            foreach (Segment2 gap in spare.OrderBy(g => g.Length).ToList())
            {
                int at = spare.IndexOf(gap);
                List<Segment2> fewer = spare.Where((g, j) => j != at).ToList(); // Segment2 là struct — bỏ theo vị trí
                if (RegionFinder.Find(lines.Concat(fewer).ToList(), seed) is List<Vector2> wider)
                {
                    spare = fewer;
                    room = wider;
                }
            }

            return room;
        }

        /// <summary>Khe trống xét khi vùng còn hở: cách điểm bấm tối đa (mm).</summary>
        private const double SpareReach = 30000;

        /// <summary>Bước tối đa (mm) giữa hai nét song song liền nhau của CÙNG một tường (lớp vữa, mặt cột nhô) khi đo bề dày theo chuỗi.</summary>
        public const double ChainStep = 150;

        /// <summary>
        /// Bề dày tường ngoài cạnh phòng a→b (đa giác ngược chiều kim — ngoài phòng ở bên phải) đo theo CHUỖI nét song song phía ngoài (27/11 — người dùng: đường bao phải
        /// bao trọn tường ngoài): nét đầu tiên cách ≤ <see cref="MaxThickness"/>, rồi nét kế tiếp cách nét trước ≤ <see cref="ChainStep"/> (vữa, mặt cột nhô) — mỗi nét chồng
        /// lên cạnh ít nhất 100 mm (hoặc nửa cạnh ngắn); dày &lt; <see cref="MinThickness"/> hoặc không có → null.
        /// </summary>
        public static double? Thickness(Vector2 a, Vector2 b, IReadOnlyList<Segment2> walls)
        {
            double length = a.DistanceTo(b);
            if (length < Tolerance.Length || walls is null)
            {
                return null;
            }

            Vector2 u = (b - a) / length;
            var n = new Vector2(u.Y, -u.X);
            double need = Math.Min(100, length / 2);
            var distances = new List<double>();
            foreach (Segment2 w in walls)
            {
                if (w.Length < Tolerance.Length || Math.Abs(w.Direction.Cross(u)) > ParallelSine)
                {
                    continue;
                }

                double d = (((w.Start + w.End) / 2) - a).Dot(n);
                double t0 = (w.Start - a).Dot(u), t1 = (w.End - a).Dot(u);
                double overlap = Math.Min(Math.Max(t0, t1), length) - Math.Max(Math.Min(t0, t1), 0);
                if (d > 5 && overlap >= need)
                {
                    distances.Add(d);
                }
            }

            double reach = 0;
            foreach (double d in distances.OrderBy(x => x))
            {
                if (reach == 0 ? d <= MaxThickness : d - reach <= ChainStep)
                {
                    reach = d;
                }
                else
                {
                    break;
                }
            }

            return reach >= MinThickness ? reach : (double?)null;
        }

        /// <summary>
        /// Tường "chỉ để tính đường bao" (27/11): cạnh có tường ngầm mà mặt ngoài thật nhô xa hơn (cột) → thêm một tường cùng cạnh dày tới mặt ngoài cùng — chỉ đưa vào
        /// <see cref="RoomDeployInput.OutlineWalls"/> (nét đứt bao phòng / đường cắt bao trọn cột), KHÔNG vào dim / mặt cắt.
        /// </summary>
        public static List<Wall> OutlineWalls(IReadOnlyList<Wall> walls, IReadOnlyList<Segment2> faces)
        {
            var result = new List<Wall>();
            foreach (Wall wall in walls ?? Array.Empty<Wall>())
            {
                if (wall.Path.Count < 2)
                {
                    continue;
                }

                var a = new Vector2(wall.Path[0].X, wall.Path[0].Y);
                var b = new Vector2(wall.Path[1].X, wall.Path[1].Y);
                if (Thickness(a, b, faces) is double outer && outer > wall.Thickness + 1)
                {
                    Wall copy = JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(wall));
                    copy.Id = wall.Id + ":o";
                    copy.Thickness = outer;
                    result.Add(copy);
                }
            }

            return result;
        }

        /// <summary>
        /// Tường suy từ phòng (tường "ngầm" — không vẽ lên nền đối tác): mỗi cạnh một tường thẳng, đường vẽ = cạnh phòng (mặt trong), thân phía ngoài, bề dày đo bằng
        /// <see cref="Thickness"/> (không đo được mà có nét tường dọc cạnh → <paramref name="fallback"/>; cạnh hở không có nét tường → không có tường), không trát, hatch gạch (mặt cắt), không nối. Mã tường cố định theo phòng + số cạnh (vẽ lại ổn định).
        /// </summary>
        public static List<Wall> Walls(string roomId, IReadOnlyList<Vector2> boundary, IReadOnlyList<Segment2> walls, double fallback, string levelId)
        {
            var result = new List<Wall>();
            if (boundary is null || boundary.Count < 3)
            {
                return result;
            }

            List<Vector2> ccw = Polyline2.SignedArea(boundary) < 0 ? boundary.Reverse().ToList() : boundary.ToList();
            double thicknessFallback = fallback > 0 ? fallback : FallbackThickness;
            for (int i = 0; i < ccw.Count; i++)
            {
                Vector2 a = ccw[i], b = ccw[(i + 1) % ccw.Count];
                if (a.DistanceTo(b) < Tolerance.Length)
                {
                    continue;
                }

                double? thickness = Thickness(a, b, walls) ?? (OnEdge(a, b, walls) ? thicknessFallback : (double?)null);
                if (thickness is null)
                {
                    continue; // cạnh hở (bấm góc qua chỗ thông sang không gian khác — thử file mẫu 27/11): không bịa tường
                }

                Wall wall = new Wall
                {
                    Id = $"nen:{roomId}:{i}",
                    Name = "NEN",
                    Thickness = thickness.Value,
                    Justification = WallJustification.Left, // đường vẽ = mép trái = mặt trong phòng; ngược chiều kim → thân bên phải = ngoài phòng
                    // Mặt cắt: tường cắt hatch gạch (28/11 — "mất hatch"; vật liệu cùng mã ở ⚙ Tiêu chuẩn thì theo bản vẽ). Mặt bằng = bản chèn nền đối tác, hatch tường chỉ xem trước.
                    Hatch = true,
                    MaterialId = ConstructionMaterials.Brick,
                    NoJoin = true,
                    LevelId = levelId ?? string.Empty,
                    Path = new List<WallVertex> { new WallVertex(a.X, a.Y), new WallVertex(b.X, b.Y) },
                };
                result.Add(wall);
            }

            return result;
        }

        /// <summary>Có nét tường nằm DỌC cạnh a→b (song song, cách ≤ 30 mm, phủ ít nhất nửa cạnh) — cạnh là mặt tường dù không đo được bề dày.</summary>
        public static bool OnEdge(Vector2 a, Vector2 b, IReadOnlyList<Segment2> walls)
        {
            double length = a.DistanceTo(b);
            if (length < Tolerance.Length || walls is null)
            {
                return false;
            }

            Vector2 u = (b - a) / length;
            var n = new Vector2(u.Y, -u.X);
            var spans = new List<(double From, double To)>();
            foreach (Segment2 w in walls)
            {
                if (w.Length < Tolerance.Length || Math.Abs(w.Direction.Cross(u)) > ParallelSine || Math.Abs((((w.Start + w.End) / 2) - a).Dot(n)) > 30)
                {
                    continue;
                }

                double t0 = (w.Start - a).Dot(u), t1 = (w.End - a).Dot(u);
                double from = Math.Max(Math.Min(t0, t1), 0), to = Math.Min(Math.Max(t0, t1), length);
                if (to > from)
                {
                    spans.Add((from, to));
                }
            }

            // Gộp khoảng chồng: nét trùng / chồng (hay gặp ở file đối tác) không tính hai lần.
            double covered = 0, reach = double.MinValue;
            foreach ((double from, double to) in spans.OrderBy(s => s.From))
            {
                double start = Math.Max(from, reach);
                if (to > start)
                {
                    covered += to - start;
                }

                reach = Math.Max(reach, to);
            }

            return covered >= length / 2;
        }

        /// <summary>Tường ngầm của nền đối tác (mã bắt đầu "nen:") — không phải tường tool trong bản vẽ.</summary>
        public static bool IsPartnerWall(Wall wall) => wall?.Id?.StartsWith("nen:", StringComparison.Ordinal) == true;

        private static string Key(Vector2 a, Vector2 b)
        {
            string sa = $"{Math.Round(a.X)},{Math.Round(a.Y)}", sb = $"{Math.Round(b.X)},{Math.Round(b.Y)}";
            return string.CompareOrdinal(sa, sb) < 0 ? sa + "|" + sb : sb + "|" + sa;
        }
    }
}
