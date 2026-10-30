using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using TPArch.Core.Settings;

namespace TPArch.Core.Bim3d
{
    /// <summary>Mẫu bề mặt trên mặt đứng / khai triển: lưới ô (gạch, trần thả), sọc (gỗ), hoặc tên mẫu hatch AutoCAD.</summary>
    public sealed class SurfacePattern
    {
        public const string GridKind = "grid";

        public const string LinesKind = "lines";

        public const string HatchKind = "hatch";

        public SurfacePattern(string kind, double sizeX, double sizeY, string hatch = "", double scale = 1)
        {
            Kind = kind;
            SizeX = sizeX;
            SizeY = sizeY;
            Hatch = hatch ?? string.Empty;
            Scale = scale > 0 ? scale : 1;
        }

        public string Kind { get; }

        /// <summary>Ô / bước theo phương ngang (mm).</summary>
        public double SizeX { get; }

        /// <summary>Ô theo phương đứng (mm); sọc: bỏ qua.</summary>
        public double SizeY { get; }

        public string Hatch { get; }

        public double Scale { get; }
    }

    /// <summary>
    /// Vật liệu hoàn thiện / kết cấu (chặng M6, spec docs/specs/model3d/README.md): màu 3D, hatch mặt cắt, hatch bề mặt. Hoàn thiện của phòng vẫn là
    /// CHỮ (đối tác sửa được thuộc tính) — tra vật liệu theo tên / ký hiệu / từ khóa. Thuần, test <c>MaterialLibraryTests</c>.
    /// </summary>
    public static class MaterialLibrary
    {
        public const string ConcreteId = "be-tong";
        public const string PlasterId = "vua-trat";
        public const string GlassId = "kinh";
        public const string DoorWoodId = "go-cua";
        public const string FrameId = "khung-nhom";
        public const string FurnitureId = "do-noi-that";

        private static readonly Regex Size = new Regex(@"(\d{2,4})\s*[x×*]\s*(\d{2,4})", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>Bộ mặc định của tool (khi bản vẽ / hồ sơ chưa có — standards/materials.json mục "finishes" cùng nội dung).</summary>
        public static List<MaterialDefinition> DefaultFinishes() => new List<MaterialDefinition>
        {
            Make(ConcreteId, "Bê tông cốt thép", "BTCT", "AR-CONC", 20, "#B9BCC0"), // tỉ lệ hatch ở 1:50, tỷ lệ khác nhân theo
            Make(PlasterId, "Trát vữa", "VXM", string.Empty, 1, "#EFECE5"),
            Make("son-nuoc", "Sơn nước", "SON", string.Empty, 1, "#F4F1EA"),
            Make("son-ngoai-that", "Sơn ngoại thất", "SNT", string.Empty, 1, "#EDE3D0"),
            Make("op-gach", "Ốp gạch cao 2,7 m", "OG", string.Empty, 1, "#E3E6E8", "LUOI 300x600"),
            Make("op-go", "Ốp gỗ", "OGO", string.Empty, 1, "#B98B5E", "SOC 150"),
            Make("giay-dan-tuong", "Giấy dán tường", "GDT", string.Empty, 1, "#E8DCC8"),
            Make("gach-600", "Gạch 600×600", "G60", string.Empty, 1, "#DCD6CA", "LUOI 600x600"),
            Make("gach-800", "Gạch 800×800", "G80", string.Empty, 1, "#E2DDD3", "LUOI 800x800"),
            Make("gach-300", "Gạch chống trơn 300×300", "G30", string.Empty, 1, "#C9C6BE", "LUOI 300x300"),
            Make("san-go", "Sàn gỗ", "SG", string.Empty, 1, "#C49A6C", "SOC 150"),
            Make("da-granite", "Đá granite", "DG", string.Empty, 1, "#8F8C88", "LUOI 600x600"),
            Make("lang-vua", "Láng vữa XM", "LV", string.Empty, 1, "#C8C5BF"),
            Make("son-epoxy", "Sơn epoxy", "EP", string.Empty, 1, "#9DB7A5"),
            Make("tran-thach-cao", "Trần thạch cao", "TTC", string.Empty, 1, "#F7F7F4"),
            Make("tran-thach-cao-am", "Trần thạch cao chống ẩm", "TCA", string.Empty, 1, "#F1F4F4"),
            Make("son-tran", "Sơn trần", "ST", string.Empty, 1, "#F9F8F4"),
            Make("tran-nhom", "Trần nhôm", "TN", string.Empty, 1, "#D5D8DB", "SOC 100"),
            Make("tran-go", "Trần gỗ", "TG", string.Empty, 1, "#B68A5C", "SOC 120"),
            Make(GlassId, "Kính", "K", string.Empty, 1, "#9FC9E8", transparency: 0.6),
            Make(DoorWoodId, "Gỗ cửa", "GC", string.Empty, 1, "#A97E55"),
            Make(FrameId, "Khung nhôm", "KN", string.Empty, 1, "#8E959C"),
            Make(FurnitureId, "Đồ nội thất", "NT", string.Empty, 1, "#CDBBA0"),
        };

        /// <summary>Bộ vật liệu hoàn thiện đang dùng: của bản vẽ, thiếu thì bộ mặc định.</summary>
        public static List<MaterialDefinition> Finishes(ProjectSettings? settings) =>
            settings?.FinishMaterials != null && settings.FinishMaterials.Count > 0
                ? settings.FinishMaterials.Select(m => m.Clone()).ToList()
                : DefaultFinishes();

        /// <summary>Vật liệu theo mã / tên / ký hiệu (không phân biệt hoa thường).</summary>
        public static MaterialDefinition? Find(IEnumerable<MaterialDefinition>? materials, string? key)
        {
            string text = Normalize(key);
            if (materials is null || text.Length == 0)
            {
                return null;
            }

            List<MaterialDefinition> list = materials.Where(m => m != null).ToList();
            return list.FirstOrDefault(m => Normalize(m.Id) == text)
                ?? list.FirstOrDefault(m => Normalize(m.Name) == text)
                ?? list.FirstOrDefault(m => m.Code.Length > 0 && Normalize(m.Code) == text);
        }

        /// <summary>
        /// Vật liệu của một chữ hoàn thiện (phòng): trùng tên / ký hiệu, không thì gần đúng theo từ khóa (gạch → gạch cùng cỡ, gỗ, sơn, thạch cao…).
        /// </summary>
        public static MaterialDefinition? ForFinish(IEnumerable<MaterialDefinition>? materials, string? finish)
        {
            List<MaterialDefinition> list = (materials ?? Array.Empty<MaterialDefinition>()).Where(m => m != null).ToList();
            MaterialDefinition? exact = Find(list, finish);
            if (exact != null)
            {
                return exact;
            }

            string text = Normalize(finish);
            if (text.Length == 0)
            {
                return null;
            }

            Match size = Size.Match(text);
            if (size.Success)
            {
                MaterialDefinition? sameSize = list.FirstOrDefault(m => Size.Match(Normalize(m.Name)) is Match other && other.Success
                    && other.Groups[1].Value == size.Groups[1].Value && other.Groups[2].Value == size.Groups[2].Value);
                if (sameSize != null)
                {
                    return sameSize;
                }
            }

            string[] keys = { "thạch cao", "gỗ", "ốp gạch", "gạch", "granite", "đá", "epoxy", "vữa", "nhôm", "giấy", "kính", "sơn" };
            foreach (string word in keys)
            {
                if (!text.Contains(word))
                {
                    continue;
                }

                MaterialDefinition? match = list.FirstOrDefault(m => Normalize(m.Name).Contains(word));
                if (match != null)
                {
                    return match;
                }
            }

            return null;
        }

        /// <summary>Màu "#RRGGBB" → ARGB; sai / rỗng → <paramref name="fallback"/>.</summary>
        public static uint ParseColor(string? hex, uint fallback)
        {
            string text = (hex ?? string.Empty).Trim().TrimStart('#');
            if (text.Length == 6 && uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
            {
                return 0xFF000000u | rgb;
            }

            return fallback;
        }

        /// <summary>
        /// Mẫu bề mặt của vật liệu: "LUOI 300x600" = lưới ô rộng × cao, "SOC 150" = sọc đứng bước 150, tên khác = mẫu hatch AutoCAD; rỗng → theo
        /// chữ (gạch 600×600 → lưới) như lát sàn của kịch bản.
        /// </summary>
        public static SurfacePattern? Surface(MaterialDefinition? material, string? finishText = null)
        {
            string spec = (material?.SurfaceHatch ?? string.Empty).Trim();
            if (spec.Length > 0)
            {
                string upper = spec.ToUpperInvariant();
                Match size = Size.Match(upper);
                if (upper.StartsWith("LUOI", StringComparison.Ordinal) && size.Success)
                {
                    return new SurfacePattern(SurfacePattern.GridKind, Num(size.Groups[1].Value), Num(size.Groups[2].Value));
                }

                if (upper.StartsWith("SOC", StringComparison.Ordinal))
                {
                    Match step = Regex.Match(upper, @"(\d{2,4})");
                    return new SurfacePattern(SurfacePattern.LinesKind, step.Success ? Num(step.Value) : 150, 0);
                }

                return new SurfacePattern(SurfacePattern.HatchKind, 0, 0, upper, material!.SurfaceHatchScale);
            }

            Match fromText = Size.Match(Normalize(finishText ?? material?.Name));
            return fromText.Success
                ? new SurfacePattern(SurfacePattern.GridKind, Num(fromText.Groups[1].Value), Num(fromText.Groups[2].Value))
                : null;
        }

        private static double Num(string text) => double.Parse(text, CultureInfo.InvariantCulture);

        private static string Normalize(string? text) => (text ?? string.Empty).Trim().ToLowerInvariant().Replace('×', 'x');

        private static MaterialDefinition Make(string id, string name, string code, string hatch, double hatchScale, string color,
            string surface = "", double transparency = 0) =>
            new MaterialDefinition(id, name, code, hatch, hatchScale)
            {
                Color = color,
                SurfaceHatch = surface,
                SurfaceHatchScale = surface.Length > 0 ? 1 : 0,
                Transparency = transparency,
            };
    }
}
