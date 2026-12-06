using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Mặt bằng đã quét (V6-3 / V6-4 / V6-7, spec docs/specs/ui/free-drawing.md "V6"): khung chữ nhật trên Model + tầng / cos + điểm gốc. Mặt cắt, mặt đứng, nút Mặt bằng dùng
    /// lại: một đường cắt bấm trên mặt bằng này áp lên mặt bằng khác qua điểm gốc (cùng chỗ trên công trình). Không vẽ gì trên bản vẽ — chỉ dữ liệu (NOD <c>TPA_PLAN_SCANS</c>).
    /// </summary>
    [DataContract]
    public sealed class PlanScan
    {
        public PlanScan()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Tên hiện ở dòng lệnh / panel (vd. "Tầng 2") — theo tầng lúc quét.</summary>
        [DataMember(Name = "name", Order = 2)]
        public string Name { get; set; } = null!;

        /// <summary>Tầng trong Bảng cao độ; rỗng = cos gõ tay (<see cref="Cos"/>).</summary>
        [DataMember(Name = "levelId", Order = 3, EmitDefaultValue = false)]
        public string LevelId { get; set; } = null!;

        /// <summary>Cos sàn của mặt bằng (mm) — cấu kiện tự do (không gắn tầng) trên mặt bằng này đứng ở cos này.</summary>
        [DataMember(Name = "cos", Order = 4)]
        public double Cos { get; set; }

        [DataMember(Name = "minX", Order = 5)]
        public double MinX { get; set; }

        [DataMember(Name = "minY", Order = 6)]
        public double MinY { get; set; }

        [DataMember(Name = "maxX", Order = 7)]
        public double MaxX { get; set; }

        [DataMember(Name = "maxY", Order = 8)]
        public double MaxY { get; set; }

        /// <summary>Điểm gốc (cùng một chỗ trên công trình ở mọi mặt bằng — vd. góc nhà, giao trục 1-A).</summary>
        [DataMember(Name = "originX", Order = 9)]
        public double OriginX { get; set; }

        [DataMember(Name = "originY", Order = 10)]
        public double OriginY { get; set; }

        public Vector2 Min => new Vector2(MinX, MinY);

        public Vector2 Max => new Vector2(MaxX, MaxY);

        public Vector2 Origin => new Vector2(OriginX, OriginY);

        public PlanScan Clone() => (PlanScan)MemberwiseClone();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = string.Empty;
            LevelId = string.Empty;
        }
    }

    /// <summary>Danh sách mặt bằng đã quét của bản vẽ (một XRecord trong NOD).</summary>
    [DataContract]
    public sealed class PlanScanSet
    {
        public PlanScanSet()
        {
            Items = new List<PlanScan>();
        }

        [DataMember(Name = "items", Order = 1)]
        public List<PlanScan> Items { get; set; }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Items ??= new List<PlanScan>();
    }

    /// <summary>Kết quả câu hỏi "Tầng của mặt bằng này": tầng có sẵn hoặc cos gõ tay.</summary>
    public sealed class PlanLevelChoice
    {
        public PlanLevelChoice(BuildingLevel? level, double cos)
        {
            Level = level;
            Cos = cos;
        }

        /// <summary>Tầng chọn theo số thứ tự; null = cos gõ tay.</summary>
        public BuildingLevel? Level { get; }

        public double Cos { get; }
    }

    /// <summary>Luật mặt bằng đã quét — thuần, test <c>PlanScanTests</c>.</summary>
    public static class PlanScans
    {
        public const string NodKey = "TPA_PLAN_SCANS";

        public static readonly EnvelopeSerializer<PlanScanSet> Serializer = new EnvelopeSerializer<PlanScanSet>("tpa.planscans", 1);

        /// <summary>Tạo mặt bằng quét từ hai góc (thứ tự bất kỳ) + gốc + tầng.</summary>
        public static PlanScan Create(Vector2 corner1, Vector2 corner2, Vector2 origin, PlanLevelChoice level)
        {
            if (level is null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            return new PlanScan
            {
                MinX = Math.Min(corner1.X, corner2.X),
                MinY = Math.Min(corner1.Y, corner2.Y),
                MaxX = Math.Max(corner1.X, corner2.X),
                MaxY = Math.Max(corner1.Y, corner2.Y),
                OriginX = origin.X,
                OriginY = origin.Y,
                LevelId = level.Level?.Id ?? string.Empty,
                Cos = level.Level?.Elevation ?? level.Cos,
                Name = level.Level?.Name ?? ("Cos " + ProjectRules.FormatCos(level.Cos)),
            };
        }

        /// <summary>Điểm nằm trong khung quét (kể cả biên).</summary>
        public static bool Contains(PlanScan scan, Vector2 point) =>
            scan != null && point.X >= scan.MinX - Tolerance.Length && point.X <= scan.MaxX + Tolerance.Length
            && point.Y >= scan.MinY - Tolerance.Length && point.Y <= scan.MaxY + Tolerance.Length;

        /// <summary>Mặt bằng chứa điểm (khung nhỏ nhất khi lồng nhau); không có → null.</summary>
        public static PlanScan? At(IEnumerable<PlanScan> scans, Vector2 point) =>
            scans?.Where(s => Contains(s, point)).OrderBy(s => (s.MaxX - s.MinX) * (s.MaxY - s.MinY)).FirstOrDefault();

        /// <summary>Độ dời đưa một điểm trên mặt bằng <paramref name="from"/> sang chỗ tương ứng trên mặt bằng <paramref name="to"/> (qua điểm gốc).</summary>
        public static Vector2 Offset(PlanScan from, PlanScan to) => to.Origin - from.Origin;

        /// <summary>Cos thật của mặt bằng theo Bảng cao độ hiện tại (tầng đổi cos → mặt bằng theo); tầng đã xóa / cos tay → cos đã lưu.</summary>
        public static double CosOf(PlanScan scan, IEnumerable<BuildingLevel> levels)
        {
            if (scan is null)
            {
                return 0;
            }

            BuildingLevel? level = string.IsNullOrEmpty(scan.LevelId) ? null : levels?.FirstOrDefault(l => l.Id == scan.LevelId);
            return level?.Elevation ?? scan.Cos;
        }

        /// <summary>Tên theo tầng hiện tại (tầng đổi tên → tên mới).</summary>
        public static string NameOf(PlanScan scan, IEnumerable<BuildingLevel> levels)
        {
            if (scan is null)
            {
                return string.Empty;
            }

            BuildingLevel? level = string.IsNullOrEmpty(scan.LevelId) ? null : levels?.FirstOrDefault(l => l.Id == scan.LevelId);
            return level?.Name ?? (scan.Name.Length > 0 ? scan.Name : "Cos " + ProjectRules.FormatCos(scan.Cos));
        }

        /// <summary>Danh sách dòng lệnh: "1. Tầng 1  ±0.000" — sắp theo cos rồi tên.</summary>
        public static List<PlanScan> Ordered(IEnumerable<PlanScan> scans, IEnumerable<BuildingLevel> levels)
        {
            List<BuildingLevel> list = levels?.ToList() ?? new List<BuildingLevel>();
            return (scans ?? Enumerable.Empty<PlanScan>()).OrderBy(s => CosOf(s, list)).ThenBy(s => NameOf(s, list), StringComparer.CurrentCulture).ToList();
        }

        /// <summary>
        /// Tầng gợi ý cho mặt bằng quét kế tiếp: tầng thấp nhất CHƯA có mặt bằng quét (theo thứ tự <paramref name="sorted"/>); hết → tầng cuối. Trả chỉ số 0-based, -1 = không có tầng.
        /// </summary>
        public static int NextLevelIndex(IReadOnlyList<BuildingLevel> sorted, IEnumerable<PlanScan> scans)
        {
            if (sorted is null || sorted.Count == 0)
            {
                return -1;
            }

            var used = new HashSet<string>((scans ?? Enumerable.Empty<PlanScan>()).Select(s => s.LevelId).Where(id => !string.IsNullOrEmpty(id)), StringComparer.Ordinal);
            for (int i = 0; i < sorted.Count; i++)
            {
                if (!used.Contains(sorted[i].Id))
                {
                    return i;
                }
            }

            return sorted.Count - 1;
        }

        /// <summary>
        /// Đọc câu trả lời "Tầng của mặt bằng này": rỗng → tầng gợi ý; "2" → tầng thứ 2 (1-based theo <paramref name="sorted"/>); "+3300" / "3.3" / "-450" → cos gõ tay (có dấu, có
        /// dấu chấm, hoặc số ngoài 1…N). Lỗi → null + <paramref name="error"/>.
        /// </summary>
        public static PlanLevelChoice? ParseLevel(string? text, IReadOnlyList<BuildingLevel> sorted, int defaultIndex, out string error)
        {
            error = string.Empty;
            sorted ??= Array.Empty<BuildingLevel>();
            string value = (text ?? string.Empty).Trim();
            if (value.Length == 0)
            {
                if (defaultIndex >= 0 && defaultIndex < sorted.Count)
                {
                    return new PlanLevelChoice(sorted[defaultIndex], sorted[defaultIndex].Elevation);
                }

                return new PlanLevelChoice(null, 0);
            }

            bool signed = value[0] == '+' || value[0] == '-' || value.StartsWith("±", StringComparison.Ordinal);
            if (!signed && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index) && index >= 1 && index <= sorted.Count)
            {
                return new PlanLevelChoice(sorted[index - 1], sorted[index - 1].Elevation);
            }

            if (ProjectRules.TryParseCos(value, out double cos))
            {
                return new PlanLevelChoice(null, cos);
            }

            error = sorted.Count > 0 ? $"Gõ số tầng 1–{sorted.Count} hoặc cos (vd. +3300)." : "Gõ cos (vd. +3300).";
            return null;
        }

        /// <summary>
        /// Mặt bằng của một mặt cắt: mặt bằng trong <paramref name="chosen"/> chứa điểm <paramref name="at"/> (chỗ bấm đường cắt); không có → mặt bằng đầu trong danh sách chọn.
        /// </summary>
        public static PlanScan? CutPlan(IReadOnlyList<PlanScan> chosen, Vector2 at) =>
            chosen is null || chosen.Count == 0 ? null : At(chosen, at) ?? chosen[0];
    }
}
