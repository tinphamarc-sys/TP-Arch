using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;
using TPArch.Core.Sheets;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Bảng thống kê tường theo KIỂU (R2d) đặt trên Model — BlockReference mang "tpa.wallschedule". Tự cập nhật sau mỗi lệnh sửa tường /
    /// kiểu tường / ⟳. Spec docs/specs/walls/wall-schedule.md.
    /// </summary>
    [DataContract]
    public sealed class WallSchedule
    {
        public WallSchedule()
        {
            SetDefaults();
        }

        /// <summary>Tỷ lệ bản vẽ chứa bảng (cỡ chữ 2,5 mm giấy × tỷ lệ).</summary>
        [DataMember(Name = "scale", Order = 1)]
        public double Scale { get; set; }

        /// <summary>Chỉ tường của tầng này; rỗng = mọi tầng.</summary>
        [DataMember(Name = "levelId", Order = 2)]
        public string LevelId { get; set; } = null!;

        /// <summary>Tên tầng để ghi trên tiêu đề (lúc tạo).</summary>
        [DataMember(Name = "levelName", Order = 3)]
        public string LevelName { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        private void SetDefaults()
        {
            Scale = 100;
            LevelId = string.Empty;
            LevelName = string.Empty;
        }
    }

    /// <summary>Một dòng thống kê: một kiểu tường.</summary>
    public sealed class WallScheduleRow
    {
        /// <summary>Khóa dòng trên bảng (<see cref="TableKeys"/>): đổi mã, đổi mô tả của kiểu vẫn là dòng ấy.</summary>
        public string Key { get; set; } = string.Empty;

        public string Code { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public int Count { get; set; }

        /// <summary>Tổng chiều dài (m, sau khi nối).</summary>
        public double Length { get; set; }

        /// <summary>Khối xây (m³, đã trừ lỗ cửa).</summary>
        public double Masonry { get; set; }

        /// <summary>Diện tích trát (m², mọi mặt).</summary>
        public double Finish { get; set; }
    }

    public static class WallScheduleRules
    {
        public static readonly IReadOnlyList<string> Heads = new[] { "STT", "KIỂU", "MÔ TẢ", "SL", "DÀI (m)", "XÂY (m³)", "TRÁT (m²)" };

        public static readonly IReadOnlyList<double> Widths = new[] { 10.0, 16, 56, 10, 18, 18, 18 };

        /// <summary>
        /// Gộp tường theo kiểu (thứ tự như danh sách kiểu); tường chưa có kiểu / kiểu đã xóa gộp theo bề dày "T110?".
        /// <paramref name="levelId"/> rỗng = mọi tường. <paramref name="lintels"/> (R6a): bật lanh tô → khối xây trừ thêm khối lanh tô
        /// (bê tông nằm trong thân tường trên đầu cửa, tính ở bảng cấu kiện).
        /// </summary>
        public static List<WallScheduleRow> Rows(IEnumerable<Wall> walls, IReadOnlyList<WallType> types, string? levelId,
            TPArch.Core.Components.LintelSettings? lintels = null)
        {
            var rows = new Dictionary<string, WallScheduleRow>(StringComparer.Ordinal);
            var order = new Dictionary<string, int>(StringComparer.Ordinal);
            List<WallType> typeList = (types ?? Array.Empty<WallType>()).ToList();
            foreach (Wall wall in walls ?? Enumerable.Empty<Wall>())
            {
                if (!string.IsNullOrEmpty(levelId) && !string.Equals(wall.LevelId, levelId, StringComparison.Ordinal))
                {
                    continue;
                }

                WallType? type = WallTypeRules.Find(typeList, wall.TypeId);
                string key;
                if (type != null)
                {
                    key = "type:" + type.Id;
                    if (!rows.ContainsKey(key))
                    {
                        rows[key] = new WallScheduleRow { Key = key, Code = type.Code, Description = type.Description };
                        order[key] = typeList.IndexOf(type);
                    }
                }
                else
                {
                    string thickness = wall.Thickness.ToString("0.#", CultureInfo.InvariantCulture);
                    key = "thk:" + thickness;
                    if (!rows.ContainsKey(key))
                    {
                        rows[key] = new WallScheduleRow { Key = key, Code = "T" + thickness + "?", Description = "(chưa có kiểu) dày " + thickness };
                        order[key] = 10000 + (int)Math.Round(wall.Thickness);
                    }
                }

                WallQuantities q = WallQuantities.Compute(wall);
                WallScheduleRow row = rows[key];
                row.Count++;
                row.Length += WallQuantities.ToMeters(q.Length);
                row.Masonry += MasonryVolume(wall, q, lintels);
                row.Finish += WallQuantities.ToSquareMeters(q.TotalFinishArea);
            }

            return rows.OrderBy(p => order[p.Key]).Select(p => p.Value).ToList();
        }

        /// <summary>Khối xây một tường (m³): đã trừ lỗ cửa, trừ thêm lanh tô khi bật — không âm.</summary>
        public static double MasonryVolume(Wall wall, WallQuantities quantities, TPArch.Core.Components.LintelSettings? lintels)
        {
            double volume = WallQuantities.ToCubicMeters(quantities.MasonryVolume);
            if (lintels != null && lintels.Enabled)
            {
                volume -= TPArch.Core.Components.LintelRules.ForWall(wall, lintels).Sum(l => l.Volume);
            }

            return Math.Max(0, volume);
        }

        public static TableSpec Table(IReadOnlyList<WallScheduleRow> rows, WallSchedule schedule)
        {
            string title = "THỐNG KÊ TƯỜNG" + (string.IsNullOrEmpty(schedule.LevelName) ? string.Empty : " — " + schedule.LevelName.ToUpperInvariant());
            var body = rows.Select((r, i) => (IReadOnlyList<string>)new[]
            {
                (i + 1).ToString(CultureInfo.InvariantCulture), r.Code, r.Description, r.Count.ToString(CultureInfo.InvariantCulture),
                N2(r.Length), N3(r.Masonry), N2(r.Finish),
            }).ToList();
            string[] totals =
            {
                string.Empty, "TỔNG", string.Empty, rows.Sum(r => r.Count).ToString(CultureInfo.InvariantCulture),
                N2(rows.Sum(r => r.Length)), N3(rows.Sum(r => r.Masonry)), N2(rows.Sum(r => r.Finish)),
            };
            return new TableSpec(title, Heads, Widths, body, schedule.Scale, new[] { 2 }, totals, rows.Select(r => r.Key).ToList(),
                gone => Table(rows.Where(r => !gone.Contains(r.Key)).ToList(), schedule));
        }

        private static string N2(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        private static string N3(double v) => v.ToString("0.000", CultureInfo.InvariantCulture);
    }

    public static class WallScheduleStorage
    {
        public const string DataType = "tpa.wallschedule";

        public static readonly EnvelopeSerializer<WallSchedule> Serializer = new EnvelopeSerializer<WallSchedule>(DataType, 1);

        public static bool IsSchedule(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }
}
