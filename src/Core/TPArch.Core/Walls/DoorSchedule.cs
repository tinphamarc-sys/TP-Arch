using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;

namespace TPArch.Core.Walls
{
    /// <summary>Bảng thống kê cửa (R6a, spec docs/specs/walls/door-schedule.md): dữ liệu trên BlockReference của bảng.</summary>
    [DataContract]
    public sealed class DoorSchedule
    {
        public DoorSchedule()
        {
            SetDefaults();
        }

        [DataMember(Name = "scale", Order = 1)]
        public double Scale { get; set; }

        /// <summary>Rỗng = mọi tầng.</summary>
        [DataMember(Name = "levelId", Order = 2)]
        public string LevelId { get; set; } = null!;

        [DataMember(Name = "levelName", Order = 3)]
        public string LevelName { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            LevelId ??= string.Empty;
            LevelName ??= string.Empty;
        }

        private void SetDefaults()
        {
            Scale = 100;
            LevelId = string.Empty;
            LevelName = string.Empty;
        }
    }

    public sealed class DoorScheduleRow
    {
        /// <summary>Khóa dòng trên bảng (<see cref="TableKeys"/>): kiểu cửa + cỡ; đổi cỡ vẫn là dòng của kiểu ấy.</summary>
        public string Key { get; set; } = string.Empty;

        public string Code { get; set; } = string.Empty;

        public string Category { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public double Width { get; set; }

        public double Height { get; set; }

        public double Sill { get; set; }

        public int Count { get; set; }

        /// <summary>Tổng diện tích lỗ (m²) = B × H × SL.</summary>
        public double Area => Width * Height * Count / 1e6;

        public string SizeText => string.Format(CultureInfo.InvariantCulture, "{0:0.#}×{1:0.#}", Width, Height);
    }

    public static class DoorScheduleRules
    {
        public static readonly IReadOnlyList<string> Heads = new[] { "STT", "KÝ HIỆU", "LOẠI", "MÔ TẢ", "B×H (mm)", "BẬU (mm)", "SL", "DT (m²)" };

        public static readonly IReadOnlyList<double> Widths = new[] { 10.0, 16, 24, 48, 22, 18, 10, 16 };

        private static readonly Regex CodeParts = new Regex(@"^(\D*)(\d*)(.*)$", RegexOptions.CultureInvariant);

        /// <summary>
        /// Gộp cửa theo kiểu (D1, S1…); cửa chưa có kiểu / kiểu đã xóa gộp theo ký hiệu + B × H + bậu, mã "?" + kích thước.
        /// Mỗi nhóm lấy B × H / bậu của chính cửa (kiểu sửa → cửa đổi theo khi lưu kiểu). Sắp theo chữ rồi số: D1, D2, D10, S1.
        /// <paramref name="categoryName"/>: tên loại cửa ở Cài đặt theo id (null = để trống). <paramref name="levelId"/> rỗng = mọi tầng.
        /// </summary>
        public static List<DoorScheduleRow> Rows(IEnumerable<Wall> walls, IReadOnlyList<DoorType>? types, Func<string, string>? categoryName, string? levelId)
        {
            var rows = new Dictionary<string, DoorScheduleRow>(StringComparer.Ordinal);
            List<DoorType> typeList = (types ?? Array.Empty<DoorType>()).ToList();
            foreach (Wall wall in walls ?? Enumerable.Empty<Wall>())
            {
                if (!string.IsNullOrEmpty(levelId) && !string.Equals(wall.LevelId, levelId, StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (WallOpening opening in wall.Openings ?? new List<WallOpening>())
                {
                    if (opening.Width <= 0)
                    {
                        continue;
                    }

                    DoorType? type = DoorTypeRules.Find(typeList, opening.TypeId);
                    string size = string.Format(CultureInfo.InvariantCulture, "{0:0.#}×{1:0.#}", opening.Width, opening.Height);
                    string key = type != null
                        ? "type:" + type.Id + "|" + size + "|" + opening.SillHeight.ToString("0.#", CultureInfo.InvariantCulture)
                        : "free:" + opening.Symbol + "|" + size + "|" + opening.SillHeight.ToString("0.#", CultureInfo.InvariantCulture);
                    if (!rows.TryGetValue(key, out DoorScheduleRow? row))
                    {
                        string categoryId = type?.DoorTypeId ?? opening.DoorTypeId ?? string.Empty;
                        row = new DoorScheduleRow
                        {
                            Key = TableKeys.Row(type != null ? "type:" + type.Id : "free:" + opening.Symbol, opening.Width, opening.Height, opening.SillHeight),
                            Code = type?.Code ?? (string.IsNullOrWhiteSpace(opening.Name) ? "?" : opening.Name.Trim() + "?"),
                            Category = categoryName?.Invoke(categoryId) ?? string.Empty,
                            Description = type?.Description ?? "(chưa có kiểu)",
                            Width = opening.Width,
                            Height = opening.Height,
                            Sill = opening.SillHeight,
                        };
                        rows[key] = row;
                    }

                    row.Count++;
                }
            }

            return rows.Values
                .OrderBy(r => r.Code.EndsWith("?", StringComparison.Ordinal) ? 1 : 0)
                .ThenBy(r => Prefix(r.Code), StringComparer.Ordinal)
                .ThenBy(r => Number(r.Code))
                .ThenBy(r => r.Code, StringComparer.Ordinal)
                .ThenBy(r => r.Width)
                .ToList();
        }

        public static TableSpec Table(IReadOnlyList<DoorScheduleRow> rows, DoorSchedule schedule)
        {
            string title = "THỐNG KÊ CỬA" + (string.IsNullOrEmpty(schedule.LevelName) ? string.Empty : " — " + schedule.LevelName.ToUpperInvariant());
            var body = rows.Select((r, i) => (IReadOnlyList<string>)new[]
            {
                (i + 1).ToString(CultureInfo.InvariantCulture), r.Code, r.Category, r.Description, r.SizeText,
                r.Sill.ToString("0.#", CultureInfo.InvariantCulture), r.Count.ToString(CultureInfo.InvariantCulture), N2(r.Area),
            }).ToList();
            string[] totals =
            {
                string.Empty, "TỔNG", string.Empty, string.Empty, string.Empty, string.Empty,
                rows.Sum(r => r.Count).ToString(CultureInfo.InvariantCulture), N2(rows.Sum(r => r.Area)),
            };
            return new TableSpec(title, Heads, Widths, body, schedule.Scale, new[] { 2, 3 }, totals, rows.Select(r => r.Key).ToList(),
                gone => Table(rows.Where(r => !gone.Contains(r.Key)).ToList(), schedule));
        }

        /// <summary>Tên loại cửa ở Cài đặt theo id (không có → rỗng).</summary>
        public static Func<string, string> CategoryNames(ProjectSettings? settings) =>
            id => settings?.FindDoorType(id)?.Name ?? string.Empty;

        private static string Prefix(string code) => CodeParts.Match(code ?? string.Empty).Groups[1].Value.ToUpperInvariant();

        private static int Number(string code)
        {
            string digits = CodeParts.Match(code ?? string.Empty).Groups[2].Value;
            return int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : int.MaxValue;
        }

        private static string N2(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    }

    public static class DoorScheduleStorage
    {
        public const string DataType = "tpa.doorschedule";

        public static readonly EnvelopeSerializer<DoorSchedule> Serializer = new EnvelopeSerializer<DoorSchedule>(DataType, 1);

        public static bool IsSchedule(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }
}
