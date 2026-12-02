using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Kiểu tường có tên (R2a, ADR-0007 — kiểu Revit): mã (T110), mô tả, vật liệu, bề dày, hatch, trát 4 mặt.
    /// Tường mang <see cref="Wall.TypeId"/>; sửa kiểu → mọi tường cùng kiểu đổi theo. Vị trí (Vẽ từ, lệch tim), cao, tầng
    /// là của TỪNG tường, không thuộc kiểu. Spec docs/specs/walls/wall-types.md.
    /// </summary>
    [DataContract]
    public sealed class WallType
    {
        public WallType()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Mã ngắn hiện trên tag / thống kê, vd. "T110".</summary>
        [DataMember(Name = "code", Order = 2)]
        public string Code { get; set; } = null!;

        /// <summary>Mô tả, vd. "Tường gạch 110 trát 2 mặt".</summary>
        [DataMember(Name = "description", Order = 3)]
        public string Description { get; set; } = null!;

        [DataMember(Name = "materialId", Order = 4)]
        public string MaterialId { get; set; } = null!;

        [DataMember(Name = "thickness", Order = 5)]
        public double Thickness { get; set; }

        [DataMember(Name = "hatch", Order = 6)]
        public bool Hatch { get; set; }

        [DataMember(Name = "finishes", Order = 7)]
        public WallFinishes Finishes { get; set; } = null!;

        /// <summary>"T110 · Tường gạch 110".</summary>
        public string Label => Description.Length == 0 ? Code : Code + " · " + Description;

        public WallType Clone() => JsonCodec.Deserialize<WallType>(JsonCodec.Serialize(this));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Code ??= string.Empty;
            Description ??= string.Empty;
            MaterialId ??= string.Empty;
            Finishes ??= new WallFinishes();
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            Code = "T110";
            Description = string.Empty;
            MaterialId = string.Empty;
            Thickness = 110;
            Hatch = true;
            Finishes = new WallFinishes();
        }
    }

    /// <summary>Bộ kiểu tường của một bản vẽ (NOD <see cref="WallTypeStorage.Key"/>).</summary>
    [DataContract]
    public sealed class WallTypeSet
    {
        public WallTypeSet()
        {
            Types = new List<WallType>();
        }

        [DataMember(Name = "types", Order = 1)]
        public List<WallType> Types { get; set; }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => Types = new List<WallType>();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Types ??= new List<WallType>();
            Types.RemoveAll(t => t is null);
        }
    }

    public static class WallTypeRules
    {
        /// <summary>Id cố định của bộ kiểu mặc định — bản vẽ chưa lưu kiểu vẫn gắn tường vào đúng kiểu sau khi lưu.</summary>
        public const string DefaultIdPrefix = "wt-default-";

        /// <summary>
        /// Bộ kiểu mặc định khi bản vẽ chưa có (quy chuẩn tiết diện người dùng chốt 07/11): tường KHÔNG trát T100, T200 (lõi 100 / 200); tường có trát T110 =
        /// 15 + 80 + 15 (tường ngăn, trát trong 2 mặt), T230 = 15 + 200 + 15 (tường bao: trong trái, ngoài phải). Mã = bề dày TỔNG (lõi + trát).
        /// Vật liệu = vật liệu đầu tiên trong Cài đặt.
        /// </summary>
        public static List<WallType> Defaults(ProjectSettings? settings)
        {
            string material = settings?.Materials.FirstOrDefault()?.Id ?? string.Empty;
            return new List<WallType>
            {
                Make(100, 0, "Tường 100 không trát", material, false),
                Make(80, 15, "Tường 110 (15 + 80 + 15)", material, false),
                Make(200, 0, "Tường 200 không trát", material, false),
                Make(200, 15, "Tường 230 (15 + 200 + 15)", material, true),
            };
        }

        /// <summary>Bề dày tổng của kiểu (mm): lõi + trát hai mặt đứng (mặt nào có trát).</summary>
        public static double TotalThickness(WallType type)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            return type.Thickness + Coat(type.Finishes?.Left) + Coat(type.Finishes?.Right);
        }

        private static double Coat(WallFinish? finish) => finish is null || !finish.IsApplied || finish.Thickness < 0 ? 0 : finish.Thickness;

        public static WallType? Find(IEnumerable<WallType>? types, string? id) =>
            string.IsNullOrEmpty(id) ? null : types?.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.Ordinal));

        /// <summary>Mã mới chưa trùng: "T{dày}", rồi "T{dày}-2", "-3"…</summary>
        public static string NextCode(IEnumerable<WallType> types, double thickness)
        {
            var used = new HashSet<string>((types ?? Enumerable.Empty<WallType>()).Select(t => t.Code), StringComparer.OrdinalIgnoreCase);
            string baseCode = "T" + thickness.ToString("0.#", CultureInfo.InvariantCulture);
            if (!used.Contains(baseCode))
            {
                return baseCode;
            }

            for (int i = 2; ; i++)
            {
                string code = baseCode + "-" + i.ToString(CultureInfo.InvariantCulture);
                if (!used.Contains(code))
                {
                    return code;
                }
            }
        }

        /// <summary>
        /// Kiểu cho tường dò từ nét đối tác (spec project/xref-normalize.md câu 5 — "tự tạo kiểu T&lt;dày&gt;, không hỏi"): kiểu có bề dày TỔNG đúng <paramref name="thickness"/> (±0,5 mm)
        /// thì dùng; chưa có → kiểu mới KHÔNG trát (nét đối tác là mặt hoàn thiện — dày đúng nét), vật liệu + hatch như kiểu không trát đầu tiên (hoặc kiểu đầu), mã "T&lt;dày&gt;" (số
        /// lẻ giữ một chữ số), thêm vào <paramref name="types"/>. <paramref name="created"/> = vừa tạo.
        /// </summary>
        public static WallType ForThickness(List<WallType> types, double thickness, out bool created)
        {
            if (types is null)
            {
                throw new ArgumentNullException(nameof(types));
            }

            created = false;
            WallType? hit = types.FirstOrDefault(t => Math.Abs(TotalThickness(t) - thickness) <= 0.5 && Coat(t.Finishes?.Left) + Coat(t.Finishes?.Right) <= 0)
                ?? types.FirstOrDefault(t => Math.Abs(TotalThickness(t) - thickness) <= 0.5);
            if (hit != null)
            {
                return hit;
            }

            WallType basis = types.FirstOrDefault(t => Coat(t.Finishes?.Left) + Coat(t.Finishes?.Right) <= 0) ?? types.FirstOrDefault() ?? new WallType();
            WallType type = basis.Clone();
            type.Id = Guid.NewGuid().ToString("D");
            type.Thickness = Math.Round(thickness, 3);
            type.Finishes = new WallFinishes();
            type.Code = NextCode(types, type.Thickness);
            type.Description = "Tường " + type.Thickness.ToString("0.#", CultureInfo.InvariantCulture) + " (chuẩn hóa xref)";
            types.Add(type);
            created = true;
            return type;
        }

        /// <summary>
        /// Kiểu cho tường người dùng kéo dày / mỏng đi bằng tay (02/12 — "kéo tường 200 → 300 thì tool tự tạo loại tường mới và nhận ngầm, đặt tên đúng"): cùng lõi, vật liệu, hai lớp
        /// trát (đảo mặt cũng được) thì dùng kiểu có sẵn; chưa có → kiểu mới mã "T&lt;dày tổng&gt;" chép vật liệu, hatch, lớp trát của chính tường, thêm vào <paramref name="types"/>.
        /// </summary>
        public static WallType ForEdited(List<WallType> types, Wall wall, out bool created)
        {
            if (types is null)
            {
                throw new ArgumentNullException(nameof(types));
            }

            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            bool Same(WallFinish? a, WallFinish b) => a is null ? !b.IsApplied
                : a.IsApplied == b.IsApplied && (!b.IsApplied || (string.Equals(a.Type, b.Type, StringComparison.Ordinal) && Math.Abs(a.Thickness - b.Thickness) <= Tolerance.Length));
            created = false;
            WallType? hit = types.FirstOrDefault(t => Math.Abs(t.Thickness - wall.Thickness) <= 0.5 && string.Equals(t.MaterialId, wall.MaterialId, StringComparison.Ordinal)
                && ((Same(t.Finishes?.Left, wall.Finishes.Left) && Same(t.Finishes?.Right, wall.Finishes.Right))
                    || (Same(t.Finishes?.Left, wall.Finishes.Right) && Same(t.Finishes?.Right, wall.Finishes.Left))));
            if (hit != null)
            {
                return hit;
            }

            var type = new WallType
            {
                Id = Guid.NewGuid().ToString("D"),
                MaterialId = wall.MaterialId,
                Thickness = Math.Round(wall.Thickness, 1),
                Hatch = wall.Hatch,
                Finishes = CloneFinishes(wall.Finishes),
            };
            double total = Math.Round(TotalThickness(type), 1);
            type.Code = NextCode(types, total);
            type.Description = "Tường " + total.ToString("0.#", CultureInfo.InvariantCulture);
            types.Add(type);
            created = true;
            return type;
        }

        /// <summary>
        /// Kiểu cho tường vùng tự do (bề dày thay đổi — <see cref="WallFree"/>): kiểu KHÔNG trát có sẵn gần bề dày trung bình nhất (không tạo kiểu lẻ cho từng tường vát); bảng kiểu
        /// trống → tạo theo bề dày làm tròn 10 mm.
        /// </summary>
        public static WallType ForFree(List<WallType> types, double meanThickness, out bool created)
        {
            if (types is null)
            {
                throw new ArgumentNullException(nameof(types));
            }

            created = false;
            WallType? near = types.Where(t => Coat(t.Finishes?.Left) + Coat(t.Finishes?.Right) <= 0).OrderBy(t => Math.Abs(TotalThickness(t) - meanThickness)).FirstOrDefault()
                ?? types.OrderBy(t => Math.Abs(TotalThickness(t) - meanThickness)).FirstOrDefault();
            return near ?? ForThickness(types, Math.Max(10, Math.Round(meanThickness / 10) * 10), out created);
        }

        /// <summary>Kiểu mới (Id mới) chép từ <paramref name="source"/> với mã chưa trùng.</summary>
        public static WallType Duplicate(IEnumerable<WallType> types, WallType source)
        {
            WallType copy = (source ?? throw new ArgumentNullException(nameof(source))).Clone();
            copy.Id = Guid.NewGuid().ToString("D");
            copy.Code = NextCode(types, TotalThickness(copy));
            return copy;
        }

        /// <summary>Lỗi của bộ kiểu (rỗng = hợp lệ): mã trống / trùng, bề dày ≤ 0, trát âm.</summary>
        public static IReadOnlyList<string> Validate(IEnumerable<WallType> types)
        {
            var errors = new List<string>();
            List<WallType> list = (types ?? Enumerable.Empty<WallType>()).ToList();
            if (list.Count == 0)
            {
                errors.Add("Cần ít nhất một kiểu tường.");
            }

            foreach (WallType type in list)
            {
                string name = type.Code.Length == 0 ? "(chưa có mã)" : type.Code;
                if (type.Code.Trim().Length == 0)
                {
                    errors.Add("Có kiểu tường chưa có mã (vd. T110).");
                }

                if (!(type.Thickness > 0))
                {
                    errors.Add($"Kiểu {name}: bề dày phải > 0.");
                }

                foreach (WallFinish finish in new[] { type.Finishes.Left, type.Finishes.Right, type.Finishes.Top, type.Finishes.Bottom })
                {
                    if (finish.IsApplied && finish.Thickness < 0)
                    {
                        errors.Add($"Kiểu {name}: lớp trát không được dày âm.");
                    }
                }
            }

            foreach (IGrouping<string, WallType> duplicate in list.Where(t => t.Code.Trim().Length > 0)
                .GroupBy(t => t.Code.Trim(), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            {
                errors.Add($"Mã \"{duplicate.Key}\" bị trùng.");
            }

            return errors.Distinct().ToList();
        }

        /// <summary>Đưa thông số của kiểu vào bộ thông số vẽ (giữ Vẽ từ, lệch tim, cao — là của từng tường).</summary>
        public static void ApplyTo(WallType type, WallTemplate template)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            if (template is null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            template.TypeId = type.Id;
            template.MaterialId = type.MaterialId;
            template.Thickness = type.Thickness;
            template.Hatch = type.Hatch;
            template.Finishes = CloneFinishes(type.Finishes);
        }

        /// <summary>
        /// Kiểu vừa sửa / kiểu mới → áp vào một tường. Đổi bề dày: tường TRONG giữ tim thân tường (dày ra đều hai bên); tường NGOÀI
        /// (<paramref name="exteriorSide"/> = <see cref="WallExterior.ExteriorSide"/>: +1 mặt trái, −1 mặt phải) giữ MẶT NGOÀI, dày thêm
        /// vào trong (như Revit — spec tags-v2 T2, người dùng chốt 24/10). Trả về true nếu tường thay đổi.
        /// </summary>
        public static bool ApplyTo(WallType type, Wall wall, int exteriorSide = 0)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            string before = JsonCodec.Serialize(wall);
            if (Math.Abs(wall.Thickness - type.Thickness) > Tolerance.Length)
            {
                double center = exteriorSide > 0
                    ? wall.LeftFaceOffset - (type.Thickness / 2) // mặt trái (ngoài) đứng yên
                    : exteriorSide < 0
                        ? wall.CenterOffset - (wall.Thickness / 2) + (type.Thickness / 2) // mặt phải (ngoài) đứng yên
                        : wall.CenterOffset;
                wall.Justification = WallJustification.Center;
                wall.AxisOffset = center;
                wall.Thickness = type.Thickness;
            }

            wall.TypeId = type.Id;
            wall.MaterialId = type.MaterialId;
            wall.Hatch = type.Hatch;
            wall.Finishes = CloneFinishes(type.Finishes);
            return !string.Equals(before, JsonCodec.Serialize(wall), StringComparison.Ordinal);
        }

        /// <summary>Kiểu khớp với thông số một tường cũ (chưa có kiểu): cùng vật liệu + bề dày; không có → null.</summary>
        public static WallType? Match(IEnumerable<WallType> types, Wall wall) =>
            types?.FirstOrDefault(t => Math.Abs(t.Thickness - wall.Thickness) <= Tolerance.Length
                && string.Equals(t.MaterialId, wall.MaterialId, StringComparison.Ordinal));

        /// <summary>Kiểu mặc định: lõi <paramref name="core"/> mm, trát <paramref name="coat"/> mm mỗi mặt (0 = không trát); mã + id theo bề dày tổng.</summary>
        private static WallType Make(double core, double coat, string description, string material, bool exterior)
        {
            string total = (core + (2 * coat)).ToString("0", CultureInfo.InvariantCulture);
            return new WallType
            {
                // Id theo MÃ (wt-default-t110) — khác Id bộ cũ (wt-default-110 = lõi 110 + trát): tường cũ không bị đổi nghĩa kiểu.
                Id = DefaultIdPrefix + "t" + total,
                Code = "T" + total,
                Description = description,
                MaterialId = material,
                Thickness = core,
                Hatch = true,
                Finishes = new WallFinishes
                {
                    Left = coat > 0 ? new WallFinish(FinishType.Inner, coat, true, 0) : WallFinish.None(),
                    Right = coat <= 0 ? WallFinish.None()
                        : exterior ? new WallFinish(FinishType.Outer, coat, true, 0) : new WallFinish(FinishType.Inner, coat, true, 0),
                    Top = WallFinish.None(),
                    Bottom = WallFinish.None(),
                },
            };
        }

        private static WallFinishes CloneFinishes(WallFinishes finishes) =>
            JsonCodec.Deserialize<WallFinishes>(JsonCodec.Serialize(finishes ?? new WallFinishes()));
    }

    /// <summary>Lưu bộ kiểu tường trong NOD bản vẽ (rule data-schema: khai báo một chỗ).</summary>
    public static class WallTypeStorage
    {
        public const string DataType = "tpa.walltypes";

        public const string Key = "TPA_WALLTYPES";

        public static readonly EnvelopeSerializer<WallTypeSet> Serializer = new EnvelopeSerializer<WallTypeSet>(DataType, 1);
    }
}
