using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;

namespace TPArch.Core.Walls
{
    /// <summary>Tên thuộc tính (ATTDEF, ẩn) trên block tường — đối tác sửa trong Properties / EATTEDIT (ADR-0011, I4).</summary>
    public static class WallAttributeTags
    {
        public const string TypeCode = "MA_KIEU";
        public const string Thickness = "DAY";
        public const string Height = "CAO";
        public const string BaseElevation = "CAO_DO_CHAN";

        public static readonly IReadOnlyList<(string Tag, string Prompt)> All = new[]
        {
            (TypeCode, "Mã kiểu tường"),
            (Thickness, "Dày (mm)"),
            (Height, "Cao (mm)"),
            (BaseElevation, "Cao độ chân tường (mm)"),
        };
    }

    /// <summary>
    /// Tường là block reference có TÊN dễ đọc + thuộc tính ẩn (ADR-0011, spec interop I4): tên block, giá trị thuộc tính, bản sao. Thuần — test
    /// <c>WallObjectsTests</c>. Dữ liệu tường (<c>tpa.wall</c> trên block reference) vẫn là nguồn chuẩn; block chỉ là hình + thuộc tính.
    /// </summary>
    public static class WallObjects
    {
        /// <summary>Tiền tố tên block tường do tool tạo.</summary>
        public const string BlockPrefix = "TPA_TUONG_";

        /// <summary>
        /// Tên block tường: <see cref="BlockPrefix"/> + mã kiểu (chữ / số) + "_" + 8 hex băm từ mã + dữ liệu tường (bỏ handle block cửa — đổi mỗi
        /// lần vẽ). Tường khác nhau → tên khác nhau; vẽ lại không đổi gì → giữ tên.
        /// </summary>
        public static string BlockName(Wall wall, string? typeCode)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            Dictionary<string, long> refs = wall.OpeningRefs;
            string json;
            try
            {
                wall.OpeningRefs = new Dictionary<string, long>(StringComparer.Ordinal);
                json = JsonCodec.Serialize(wall);
            }
            finally
            {
                wall.OpeningRefs = refs;
            }

            uint hash = 2166136261; // FNV-1a 32 bit
            foreach (char c in json)
            {
                hash ^= c;
                hash *= 16777619;
            }

            string code = new string((typeCode ?? string.Empty).ToUpperInvariant().Where(c => (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')).ToArray());
            return BlockPrefix + (code.Length > 0 ? code : "T") + "_" + hash.ToString("X8", CultureInfo.InvariantCulture);
        }

        /// <summary>Giá trị các thuộc tính ẩn của block tường (theo thứ tự <see cref="WallAttributeTags.All"/>).</summary>
        public static Dictionary<string, string> AttributeValues(Wall wall, string? typeCode)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [WallAttributeTags.TypeCode] = typeCode ?? string.Empty,
                [WallAttributeTags.Thickness] = Number(wall.Thickness),
                [WallAttributeTags.Height] = Number(wall.Height),
                [WallAttributeTags.BaseElevation] = Number(wall.BaseElevation),
            };
        }

        /// <summary>Mã BIM của block tường = mã tường (ổn định qua các lần vẽ lại).</summary>
        public static string BimId(Wall wall) => wall?.Id ?? string.Empty;

        /// <summary>
        /// Biến <paramref name="wall"/> (dữ liệu chép từ tường khác: COPY của AutoCAD, bản sao đối tác) thành tường MỚI: mã mới, lỗ mở mã mới,
        /// bỏ liên kết block cửa của tường gốc.
        /// </summary>
        public static void MakeCopy(Wall wall)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            wall.Id = Guid.NewGuid().ToString("D");
            foreach (WallOpening opening in wall.Openings)
            {
                opening.Id = Guid.NewGuid().ToString("D");
            }

            wall.OpeningRefs.Clear();
        }

        private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    /// <summary>Kết quả áp thay đổi trên block tường vào dữ liệu tường.</summary>
    public sealed class WallSyncResult
    {
        public bool Changed { get; set; }

        /// <summary>Lỗi → KHÔNG đổi gì.</summary>
        public List<string> Errors { get; } = new List<string>();

        /// <summary>Trường bỏ qua / lưu ý (vẫn áp phần còn lại).</summary>
        public List<string> Notes { get; } = new List<string>();

        public bool Ok => Errors.Count == 0;
    }

    /// <summary>
    /// Áp thay đổi trên block tường (sửa thuộc tính MA_KIEU / DAY / CAO / CAO_DO_CHAN; dời / xoay / lật cả block) vào dữ liệu tường — dùng
    /// chung cho đồng bộ trong phiên và bộ áp file đối tác (ADR-0011, I4). Kiểm tra hết trước khi đổi: có lỗi thì không đổi gì. Thuần — test
    /// <c>WallObjectsTests</c>.
    /// </summary>
    public static class WallSync
    {
        /// <summary>
        /// Sửa thuộc tính. <paramref name="exteriorSide"/> như <see cref="WallTypeRules.ApplyTo(WallType, Wall, int)"/>: tường ngoài đổi bề dày
        /// giữ mặt ngoài, tường trong giữ tim.
        /// </summary>
        public static WallSyncResult ApplyAttributes(Wall wall, IReadOnlyList<FieldChange> fields, IReadOnlyList<WallType> types, int exteriorSide = 0)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            var result = new WallSyncResult();
            List<FieldChange> list = (fields ?? Array.Empty<FieldChange>()).ToList();
            IReadOnlyList<WallType> typeList = types ?? Array.Empty<WallType>();

            // 1. Đọc + kiểm tra hết.
            WallType? type = null;
            if (Find(list, WallAttributeTags.TypeCode) is FieldChange code)
            {
                type = typeList.FirstOrDefault(t => string.Equals(t.Code?.Trim(), code.After.Trim(), StringComparison.OrdinalIgnoreCase));
                if (type is null)
                {
                    result.Errors.Add($"Không có kiểu tường \"{code.After}\" trong bản vẽ — tạo kiểu đó (bảng Kiểu tường) rồi áp lại.");
                }
            }

            double? thickness = Positive(list, WallAttributeTags.Thickness, "Dày", result);
            double? height = Positive(list, WallAttributeTags.Height, "Cao", result);
            double? elevation = null;
            if (Find(list, WallAttributeTags.BaseElevation) is FieldChange level)
            {
                if (AttributeValues.TryParseNumber(level.After, out double e))
                {
                    elevation = e;
                }
                else
                {
                    result.Errors.Add($"Cao độ chân tường \"{level.After}\" không phải số.");
                }
            }

            if (!result.Ok)
            {
                return result;
            }

            // 2. Áp: kiểu trước, rồi số gõ tay đè lên.
            string before = JsonCodec.Serialize(wall);
            if (type != null)
            {
                WallTypeRules.ApplyTo(type, wall, exteriorSide);
            }

            if (thickness.HasValue && Math.Abs(thickness.Value - wall.Thickness) > Tolerance.Length)
            {
                SetThickness(wall, thickness.Value, exteriorSide);
                WallType? match = WallTypeRules.Match(typeList, wall);
                wall.TypeId = match?.Id ?? string.Empty;
                if (match is null)
                {
                    result.Notes.Add($"Dày {thickness.Value:0.#} không khớp kiểu tường nào — tường thành thông số riêng.");
                }
            }

            if (height.HasValue)
            {
                wall.HeightMode = WallHeightMode.Manual;
                wall.Height = height.Value;
            }

            if (elevation.HasValue)
            {
                wall.BaseElevation = elevation.Value;
            }

            result.Changed = !string.Equals(before, JsonCodec.Serialize(wall), StringComparison.Ordinal);
            return result;
        }

        /// <summary>
        /// Dời / xoay / lật cả block tường: phép biến đổi đưa tư thế <paramref name="before"/> sang <paramref name="after"/> (vị trí, góc, dấu tỷ lệ
        /// của block reference) áp vào đường vẽ (cửa, chỗ nối đi theo). Co giãn → lỗi (tường không co giãn được).
        /// </summary>
        public static WallSyncResult ApplyPose(Wall wall, BimFingerprint before, BimFingerprint after)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (before is null)
            {
                throw new ArgumentNullException(nameof(before));
            }

            if (after is null)
            {
                throw new ArgumentNullException(nameof(after));
            }

            var result = new WallSyncResult();
            if (!Unit(before.ScaleX) || !Unit(before.ScaleY) || !Unit(after.ScaleX) || !Unit(after.ScaleY))
            {
                result.Errors.Add("Tường không co giãn được (SCALE) — chỉ dời / xoay / lật; muốn đổi dày thì sửa thuộc tính DAY.");
                return result;
            }

            Func<Vector2, Vector2> map = Map(before, after);
            bool mirrored = BimPose.MirrorChanged(before, after);
            Vector2 probe = map(new Vector2(1000, 0)) - map(new Vector2(0, 0));
            bool moved = map(new Vector2(0, 0)).DistanceTo(new Vector2(0, 0)) > Tolerance.Length
                || probe.DistanceTo(new Vector2(1000, 0)) > Tolerance.Length || mirrored;
            if (!moved)
            {
                return result;
            }

            WallTransform.Apply(wall, map, mirrored);
            result.Changed = true;
            return result;
        }

        /// <summary>Phép biến đổi phẳng: tư thế <paramref name="before"/> → <paramref name="after"/> (<see cref="BimPose.Map"/>).</summary>
        public static Func<Vector2, Vector2> Map(BimFingerprint before, BimFingerprint after) => BimPose.Map(before, after);

        private static void SetThickness(Wall wall, double thickness, int exteriorSide)
        {
            double center = exteriorSide > 0
                ? wall.LeftFaceOffset - (thickness / 2)
                : exteriorSide < 0
                    ? wall.CenterOffset - (wall.Thickness / 2) + (thickness / 2)
                    : wall.CenterOffset;
            wall.Justification = WallJustification.Center;
            wall.AxisOffset = center;
            wall.Thickness = thickness;
        }

        private static double? Positive(List<FieldChange> list, string tag, string label, WallSyncResult result)
        {
            if (!(Find(list, tag) is FieldChange field))
            {
                return null;
            }

            if (AttributeValues.TryParseNumber(field.After, out double value) && value > 0)
            {
                return value;
            }

            result.Errors.Add($"{label} \"{field.After}\" không phải số dương.");
            return null;
        }

        private static bool Unit(double scale) => Math.Abs(Math.Abs(scale) - 1) <= 1e-6;

        private static FieldChange? Find(List<FieldChange> fields, string tag) =>
            fields.FirstOrDefault(f => string.Equals(f.Field, ChangeFields.AttributePrefix + tag, StringComparison.OrdinalIgnoreCase));
    }
}
