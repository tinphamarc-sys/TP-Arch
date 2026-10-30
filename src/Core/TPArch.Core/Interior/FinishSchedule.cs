using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Sheets;

namespace TPArch.Core.Interior
{
    /// <summary>Một dòng bảng hoàn thiện: phần (sàn / tường / trần) × vật liệu → tổng diện tích + danh sách phòng.</summary>
    public sealed class FinishScheduleRow
    {
        public FinishScheduleRow(string part, string finish, double area, IEnumerable<string> rooms)
        {
            Part = part;
            Finish = finish;
            Area = area;
            Rooms = rooms.ToList();
        }

        public string Part { get; }

        public string Finish { get; }

        /// <summary>m².</summary>
        public double Area { get; }

        public List<string> Rooms { get; }
    }

    /// <summary>
    /// Bảng hoàn thiện (chặng M9, spec docs/specs/model3d/README.md): gom diện tích sàn / tường / trần theo chữ hoàn thiện của phòng — tường = chu vi ×
    /// cao trần (như cột TƯỜNG của thống kê phòng), trần = diện tích sàn ("Không trần" bỏ). Thuần, test <c>FinishScheduleTests</c>.
    /// </summary>
    public static class FinishScheduleRules
    {
        public const string Floor = "Sàn";
        public const string Wall = "Tường";
        public const string Ceiling = "Trần";

        public static readonly IReadOnlyList<string> Heads = new[] { "STT", "PHẦN", "VẬT LIỆU HOÀN THIỆN", "DIỆN TÍCH (m²)", "PHÒNG" };

        public static readonly IReadOnlyList<double> Widths = new[] { 10.0, 16, 50, 24, 60 };

        public static List<FinishScheduleRow> Rows(IEnumerable<Room> rooms)
        {
            List<Room> list = (rooms ?? Enumerable.Empty<Room>()).Where(r => r != null).ToList();
            var result = new List<FinishScheduleRow>();
            void Group(string part, Func<Room, string> finish, Func<Room, double> area)
            {
                foreach (IGrouping<string, Room> group in list
                    .Where(r => (finish(r) ?? string.Empty).Trim().Length > 0 && !IsNone(finish(r)))
                    .GroupBy(r => finish(r).Trim(), StringComparer.OrdinalIgnoreCase)
                    .OrderBy(g => g.Key, StringComparer.Ordinal))
                {
                    result.Add(new FinishScheduleRow(part, group.First().Let(finish).Trim(), group.Sum(area),
                        group.Select(r => r.Number.Length > 0 ? r.Number : r.Name).Distinct()));
                }
            }

            Group(Floor, r => r.FloorFinish, RoomRules.Area);
            Group(Wall, r => r.WallFinish, RoomRules.WallArea);
            Group(Ceiling, r => r.CeilingFinish, RoomRules.Area);
            return result;
        }

        public static TableSpec Table(IReadOnlyList<Room> rooms, RoomSchedule schedule)
        {
            string title = "BẢNG HOÀN THIỆN" + (string.IsNullOrEmpty(schedule.LevelName) ? string.Empty : " — " + schedule.LevelName.ToUpperInvariant());
            List<FinishScheduleRow> rows = Rows(rooms);
            var body = rows.Select((r, i) => (IReadOnlyList<string>)new[]
            {
                (i + 1).ToString(CultureInfo.InvariantCulture), r.Part, r.Finish, r.Area.ToString("0.00", CultureInfo.InvariantCulture), string.Join(", ", r.Rooms),
            }).ToList();
            string[] totals =
            {
                string.Empty, string.Empty, "TỔNG (" + rooms.Count.ToString(CultureInfo.InvariantCulture) + " phòng)",
                rows.Sum(r => r.Area).ToString("0.00", CultureInfo.InvariantCulture), string.Empty,
            };
            return new TableSpec(title, Heads, Widths, body, schedule.Scale, new[] { 1, 2, 4 }, totals);
        }

        private static bool IsNone(string text) => string.Equals((text ?? string.Empty).Trim(), "Không trần", StringComparison.OrdinalIgnoreCase);

        private static string Let(this Room room, Func<Room, string> pick) => pick(room) ?? string.Empty;
    }
}
