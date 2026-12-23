using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;

namespace TPArch.Core.Interior
{
    /// <summary>
    /// Thuộc tính trên block tag phòng (ADR-0011, I6): 2 dòng HIỆN — tên (chữ HOA, đậm) + diện tích (tag v2, người dùng 25/11: "Tên phòng 1 dòng size 250 in đậm, dưới tên
    /// phòng là diện tích m2") — + thông số ẩn (cos sàn chuyển sang ẩn: cos mặt bằng là ký hiệu cos riêng dưới tag, spec room-deploy câu 23).
    /// </summary>
    public static class RoomAttributeTags
    {
        public const string Name = "TEN_PHONG";
        public const string AreaLine = "DIEN_TICH";
        public const string Level = "COS";
        public const string Number = "SO_PHONG";
        public const string FloorFinish = "VAT_LIEU_SAN";
        public const string WallFinish = "VAT_LIEU_TUONG";
        public const string CeilingFinish = "VAT_LIEU_TRAN";
        public const string CeilingHeight = "CAO_TRAN";

        /// <summary>Kiểu chữ dòng tên (đậm) / dòng diện tích — font tương ứng <see cref="FontFor"/>.</summary>
        public const string NameStyle = "Arial Bold";

        public const string AreaStyle = "Arial";

        /// <summary>Dòng hiện theo thứ tự <see cref="RoomRules.TagLines"/> (2 dòng đầu).</summary>
        public static readonly IReadOnlyList<(string Tag, string Prompt)> Visible = new[]
        {
            (Name, "Tên phòng"),
            (AreaLine, "Diện tích (tool tự tính)"),
        };

        public static readonly IReadOnlyList<(string Tag, string Prompt)> Hidden = new[]
        {
            (Level, "Cos sàn (tool tự tính)"),
            (Number, "Số phòng"),
            (FloorFinish, "Vật liệu sàn"),
            (WallFinish, "Vật liệu tường"),
            (CeilingFinish, "Vật liệu trần"),
            (CeilingHeight, "Cao trần (mm)"),
        };

        /// <summary>Kiểu chữ của dòng hiện (tên = đậm).</summary>
        public static string StyleOf(string tag) => tag == Name ? NameStyle : AreaStyle;

        /// <summary>File font TrueType của kiểu chữ tool dùng ("Arial Bold" → arialbd.ttf; khác → arial.ttf).</summary>
        public static string FontFor(string? style) =>
            string.Equals(style, NameStyle, StringComparison.OrdinalIgnoreCase) ? "arialbd.ttf" : "arial.ttf";

        /// <summary>Dòng hiện đang ẩn của phòng (nút mắt trên mini panel phòng — Đồng bộ mọi hình).</summary>
        public static IReadOnlyCollection<string> HiddenLines(Room room)
        {
            var hidden = new List<string>();
            if (room != null && room.TagHideName)
            {
                hidden.Add(Name);
            }

            if (room != null && room.TagHideArea)
            {
                hidden.Add(AreaLine);
            }

            return hidden;
        }
    }

    /// <summary>Thuộc tính ẩn trên block đồ nội thất DỰNG SẴN (block thư viện / của bạn giữ nguyên, không thêm thuộc tính).</summary>
    public static class FurnitureAttributeTags
    {
        public const string Name = "TEN";
        public const string Width = "RONG";
        public const string Depth = "SAU";
        public const string Code = "MA";
        public const string Height = "CAO";
        public const string Elevation = "CACH_SAN";

        public static readonly IReadOnlyList<(string Tag, string Prompt)> All = new[]
        {
            (Name, "Tên đồ"),
            (Width, "Rộng (mm)"),
            (Depth, "Sâu (mm)"),
            (Code, "Mã đồ"),
            (Height, "Cao (mm)"),
            (Elevation, "Cách sàn (mm)"),
        };
    }

    /// <summary>
    /// Phòng / đồ nội thất là block reference có TÊN + thuộc tính (ADR-0011, spec interop I6). Thuần — test <c>InteriorObjectsTests</c>.
    /// Dữ liệu (<c>tpa.room / tpa.furniture</c>) vẫn là nguồn chuẩn.
    /// </summary>
    public static class InteriorObjects
    {
        public const string RoomPrefix = "TPA_PHONG_";

        /// <summary>Tiền tố block đồ dựng sẵn / nạp từ file thư viện (<see cref="FurnitureRules.BlockName"/>, <c>TPA_NTF_</c>).</summary>
        public const string FurniturePrefix = "TPA_NT";

        /// <summary>Block tag phòng DÙNG CHUNG (chỉ có thuộc tính, toạ độ cục bộ quanh điểm tag): theo cỡ chữ + layer.</summary>
        public static string RoomBlockName(double textHeight, string? layer)
        {
            string key = "v3|" + Number(textHeight) + "|" + (layer ?? string.Empty); // v2 (25/11): 2 dòng, tên đậm, cos ẩn; v3: chữ layer chữ chuẩn + hệ số rộng 0,8 + khe 0,6 → định nghĩa mới
            uint hash = 2166136261; // FNV-1a 32 bit
            foreach (char c in key)
            {
                hash ^= c;
                hash *= 16777619;
            }

            return RoomPrefix + Number(textHeight) + "_" + hash.ToString("X8", CultureInfo.InvariantCulture);
        }

        /// <summary>Cỡ dòng diện tích so với dòng tên (2,0 / 2,5 mm giấy — người dùng chốt 25/11).</summary>
        public const double AreaRatio = 0.8;

        /// <summary>Khe giữa hai dòng (× cỡ chữ tên) — 0,6 (người dùng 25/11: "diện tích đang hơi sát tên phòng"; trước 0,4).</summary>
        public const double LineGap = 0.6;

        /// <summary>Hệ số rộng chữ tag theo quy chuẩn ký hiệu (0,8 như cos / hướng nhìn — người dùng 25/11 "factor theo quy chuẩn").</summary>
        public const double WidthFactor = 0.8;

        /// <summary>
        /// Vị trí (so với điểm tag) + cỡ chữ các dòng tag v2: tên = <paramref name="textHeight"/> (2,5 mm giấy × tỷ lệ), diện tích = 0,8 ×, cách 0,6 ×, cụm chữ giữa điểm tag.
        /// </summary>
        public static List<(double OffsetY, double Height)> TagLayout(double textHeight, int lines = 2)
        {
            double h = textHeight > 0 ? textHeight : 250;
            double[] heights = { h, h * AreaRatio };
            double gap = h * LineGap;
            int count = Math.Max(1, Math.Min(lines, heights.Length));
            double total = heights.Take(count).Sum() + (gap * (count - 1));
            double y = total / 2;
            var result = new List<(double, double)>();
            for (int i = 0; i < count; i++)
            {
                y -= heights[i] / 2;
                result.Add((y, heights[i]));
                y -= (heights[i] / 2) + gap;
            }

            return result;
        }

        /// <summary>Khối chữ tag (rộng, cao — mm bản vẽ) với cỡ chữ tên <paramref name="textHeight"/> (dòng ẩn vẫn giữ chỗ).</summary>
        public static (double Width, double Height) TagSize(Room room, double textHeight)
        {
            IReadOnlyList<string> lines = RoomRules.TagLines(room);
            List<(double OffsetY, double Height)> layout = TagLayout(textHeight, RoomAttributeTags.Visible.Count);
            double width = Enumerable.Range(0, layout.Count).Max(i => TPArch.Core.Project.ViewRules.EstimateWidth(i < lines.Count ? lines[i] : string.Empty, layout[i].Height)) + textHeight;
            double height = (layout[0].OffsetY + (layout[0].Height / 2)) - (layout[layout.Count - 1].OffsetY - (layout[layout.Count - 1].Height / 2));
            return (width, height);
        }

        public static Dictionary<string, string> RoomValues(Room room)
        {
            if (room is null)
            {
                throw new ArgumentNullException(nameof(room));
            }

            IReadOnlyList<string> lines = RoomRules.TagLines(room);
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [RoomAttributeTags.Name] = lines[0],
                [RoomAttributeTags.AreaLine] = lines[1],
                [RoomAttributeTags.Level] = lines[2],
                [RoomAttributeTags.Number] = room.Number ?? string.Empty,
                [RoomAttributeTags.FloorFinish] = room.FloorFinish ?? string.Empty,
                [RoomAttributeTags.WallFinish] = room.WallFinish ?? string.Empty,
                [RoomAttributeTags.CeilingFinish] = room.CeilingFinish ?? string.Empty,
                [RoomAttributeTags.CeilingHeight] = Number(room.CeilingHeight),
            };
        }

        public static Dictionary<string, string> FurnitureValues(Furniture item) =>
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [FurnitureAttributeTags.Name] = item?.Name ?? string.Empty,
                [FurnitureAttributeTags.Width] = Number(item?.Width ?? 0),
                [FurnitureAttributeTags.Depth] = Number(item?.Depth ?? 0),
                [FurnitureAttributeTags.Code] = item?.Code ?? string.Empty,
                [FurnitureAttributeTags.Height] = Number(item?.Height ?? 0),
                [FurnitureAttributeTags.Elevation] = Number(item?.Elevation ?? 0),
            };

        internal static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    /// <summary>Kết quả áp thay đổi trên block phòng / đồ.</summary>
    public sealed class InteriorSyncResult
    {
        public bool Changed { get; set; }

        /// <summary>Đồ dựng sẵn đổi kích thước → cần block mới.</summary>
        public bool Resized { get; set; }

        public List<string> Errors { get; } = new List<string>();

        public List<string> Notes { get; } = new List<string>();

        public bool Ok => Errors.Count == 0;
    }

    /// <summary>Áp sửa trên block phòng / đồ nội thất vào dữ liệu (ADR-0011, I6). Kiểm tra hết trước khi đổi. Thuần.</summary>
    public static class InteriorSync
    {
        public static InteriorSyncResult ApplyRoom(Room room, IReadOnlyList<FieldChange> fields)
        {
            if (room is null)
            {
                throw new ArgumentNullException(nameof(room));
            }

            var result = new InteriorSyncResult();
            List<FieldChange> list = (fields ?? Array.Empty<FieldChange>()).ToList();
            double? ceiling = null;
            if (Find(list, RoomAttributeTags.CeilingHeight) is FieldChange height)
            {
                if (AttributeValues.TryParseNumber(height.After, out double h) && h > 0)
                {
                    ceiling = h;
                }
                else
                {
                    result.Errors.Add($"Cao trần \"{height.After}\" không phải số dương.");
                }
            }

            if (Find(list, RoomAttributeTags.Name) is FieldChange name && name.After.Trim().Length == 0)
            {
                result.Errors.Add("Tên phòng không được để trống.");
            }

            if (!result.Ok)
            {
                return result;
            }

            string before = JsonCodec.Serialize(room);
            if (Find(list, RoomAttributeTags.Name) is FieldChange newName)
            {
                room.Name = newName.After.Trim();
            }

            if (Find(list, RoomAttributeTags.Number) is FieldChange number)
            {
                room.Number = number.After.Trim();
            }

            if (Find(list, RoomAttributeTags.FloorFinish) is FieldChange floor)
            {
                room.FloorFinish = floor.After.Trim();
            }

            if (Find(list, RoomAttributeTags.WallFinish) is FieldChange wall)
            {
                room.WallFinish = wall.After.Trim();
            }

            if (Find(list, RoomAttributeTags.CeilingFinish) is FieldChange top)
            {
                room.CeilingFinish = top.After.Trim();
            }

            if (ceiling.HasValue)
            {
                room.CeilingHeight = ceiling.Value;
            }

            if (Find(list, RoomAttributeTags.AreaLine) != null || Find(list, RoomAttributeTags.Level) != null)
            {
                result.Notes.Add("Bỏ qua dòng diện tích / cos (tool tự tính theo tường và tầng).");
            }

            result.Changed = !string.Equals(before, JsonCodec.Serialize(room), StringComparison.Ordinal);
            return result;
        }

        /// <summary>Dời / xoay / lật cả tag phòng: điểm tag + biên theo phép biến đổi (biên được tính lại theo tường ở lần cập nhật phòng sau).</summary>
        public static InteriorSyncResult MoveRoom(Room room, BimFingerprint before, BimFingerprint after)
        {
            if (room is null)
            {
                throw new ArgumentNullException(nameof(room));
            }

            Func<Vector2, Vector2> map = BimPose.Map(before, after);
            var result = new InteriorSyncResult();
            Vector2 label = map(room.Label);
            result.Changed = label.DistanceTo(room.Label) > Tolerance.Length || room.Points.Any(p => map(p).DistanceTo(p) > Tolerance.Length);
            List<Vector2> points = room.Points.Select(map).ToList();
            room.Label = label;
            if (points.Count >= 3)
            {
                RoomRules.SetBoundary(room, points);
            }

            return result;
        }

        /// <summary>
        /// Đồ thư viện / block của bạn là BLOCK ĐỘNG (ADR-0011 I8c): kéo tham số (rộng, sâu, kiểu…) → kích thước đồ = khung bao hình block hiện tại
        /// (<paramref name="width"/> × <paramref name="depth"/>, mm, làm tròn 1 mm). Đồ dựng sẵn (tool vẽ theo tham số riêng) → không đổi. Trả true nếu đổi.
        /// </summary>
        public static bool ResizeFromBlock(Furniture item, double width, double depth)
        {
            if (item is null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            if (item.Source == FurnitureSource.Builtin || width <= 0 || depth <= 0)
            {
                return false;
            }

            double w = Math.Round(width);
            double d = Math.Round(depth);
            if (Math.Abs(w - item.Width) < 0.5 && Math.Abs(d - item.Depth) < 0.5)
            {
                return false;
            }

            item.Width = w;
            item.Depth = d;
            return true;
        }

        /// <summary>Sửa TEN / RONG / SAU của đồ dựng sẵn (đồ từ thư viện / bản vẽ: chỉ đổi tên được).</summary>
        /// <param name="canResize">Mẫu thư viện "Giãn" (block mang dữ liệu mẫu) cũng đổi được rộng × sâu.</param>
        public static InteriorSyncResult ApplyFurniture(Furniture item, IReadOnlyList<FieldChange> fields, bool canResize = false)
        {
            if (item is null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            var result = new InteriorSyncResult();
            List<FieldChange> list = (fields ?? Array.Empty<FieldChange>()).ToList();
            double? width = Positive(list, FurnitureAttributeTags.Width, "Rộng", result);
            double? depth = Positive(list, FurnitureAttributeTags.Depth, "Sâu", result);
            double? height = Positive(list, FurnitureAttributeTags.Height, "Cao", result, true);
            double? elevation = Positive(list, FurnitureAttributeTags.Elevation, "Cách sàn", result, true);
            if ((width.HasValue || depth.HasValue) && item.Source != FurnitureSource.Builtin && !canResize)
            {
                result.Errors.Add("Đồ từ thư viện / bản vẽ không đổi kích thước được — đổi bằng tool (chọn mẫu khác).");
            }

            if (!result.Ok)
            {
                return result;
            }

            string before = JsonCodec.Serialize(item);
            if (Find(list, FurnitureAttributeTags.Name) is FieldChange name && name.After.Trim().Length > 0)
            {
                item.Name = name.After.Trim();
            }

            if (Find(list, FurnitureAttributeTags.Code) is FieldChange code)
            {
                item.Code = code.After.Trim();
            }

            item.Height = height ?? item.Height;
            item.Elevation = elevation ?? item.Elevation;
            if (width.HasValue || depth.HasValue)
            {
                result.Resized = Math.Abs((width ?? item.Width) - item.Width) > Tolerance.Length || Math.Abs((depth ?? item.Depth) - item.Depth) > Tolerance.Length;
                item.Width = width ?? item.Width;
                item.Depth = depth ?? item.Depth;
            }

            result.Changed = !string.Equals(before, JsonCodec.Serialize(item), StringComparison.Ordinal);
            return result;
        }

        private static double? Positive(List<FieldChange> list, string tag, string label, InteriorSyncResult result, bool zero = false)
        {
            if (!(Find(list, tag) is FieldChange field))
            {
                return null;
            }

            if (AttributeValues.TryParseNumber(field.After, out double value) && (value > 0 || (zero && value == 0)))
            {
                return value;
            }

            result.Errors.Add($"{label} \"{field.After}\" không phải số dương.");
            return null;
        }

        private static FieldChange? Find(List<FieldChange> fields, string tag) =>
            fields.FirstOrDefault(f => string.Equals(f.Field, ChangeFields.AttributePrefix + tag, StringComparison.OrdinalIgnoreCase));
    }
}
