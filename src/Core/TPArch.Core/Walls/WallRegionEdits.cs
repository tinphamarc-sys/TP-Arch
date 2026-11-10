using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Một nguồn cạnh (mặt / đầu tường) bị dời song song.</summary>
    public sealed class WallRegionShift
    {
        public WallRegionShift(string wallId, string role, double distance)
        {
            WallId = wallId;
            Role = role;
            Distance = distance;
        }

        public string WallId { get; }

        /// <summary><see cref="WallRegionRoles"/>.</summary>
        public string Role { get; }

        /// <summary>Dời ra NGOÀI vùng (mm, dương = vùng to ra: tường dày lên / dài ra), âm = vào trong.</summary>
        public double Distance { get; }
    }

    /// <summary>Kết quả đọc một vòng vùng gộp đã bị sửa.</summary>
    public sealed class WallRegionEdit
    {
        public bool Unchanged { get; set; }

        /// <summary>Cả vòng dời nguyên khối (MOVE) — <see cref="Translation"/>.</summary>
        public bool Moved { get; set; }

        public Vector2 Translation { get; set; }

        public List<WallRegionShift> Shifts { get; } = new List<WallRegionShift>();

        /// <summary>Không hiểu được (thêm / bớt đỉnh, cạnh xiên, một mặt dời không đều) → giữ hình đối tác, báo tab Thay đổi.</summary>
        public bool Unknown => Reason.Length > 0;

        public string Reason { get; set; } = string.Empty;
    }

    /// <summary>
    /// Hiểu lại vòng vùng gộp bị sửa bằng grip / STRETCH / MOVE (ADR-0021 — "dò cạnh → tường"): so đỉnh hiện tại với đỉnh lúc vẽ (cùng số đỉnh, cùng thứ tự). Cạnh dời song
    /// song → nguồn của cạnh (mặt trái / phải / đầu tường) dời một khoảng; mọi đỉnh dời cùng một véc-tơ → dời cả vùng; còn lại → không hiểu. Thuần — test <c>WallRegionTests</c>.
    /// </summary>
    public static class WallRegionEdits
    {
        /// <summary>Lệch dưới mức này (mm) coi như không đổi.</summary>
        public const double Tolerance = 0.5;

        /// <summary>Cạnh lệch góc quá mức này (radian) → không còn song song.</summary>
        public const double AngleTolerance = 1e-3;

        public static WallRegionEdit Interpret(WallRegionLoop original, IReadOnlyList<Vector2> current)
        {
            var edit = new WallRegionEdit();
            List<Vector2> now = Polyline2.RemoveDuplicates(current ?? Array.Empty<Vector2>(), true);
            List<Vector2> was = original.Points;
            if (now.Count != was.Count)
            {
                edit.Reason = $"Số đỉnh đổi ({was.Count} → {now.Count}).";
                return edit;
            }

            int n = was.Count;
            Vector2 first = now[0] - was[0];
            if (Enumerable.Range(0, n).All(i => (now[i] - was[i]).DistanceTo(first) <= Tolerance))
            {
                if (first.Length <= Tolerance)
                {
                    edit.Unchanged = true;
                }
                else
                {
                    edit.Moved = true;
                    edit.Translation = first;
                }

                return edit;
            }

            // Biên ngoài ngược chiều kim đồng hồ → ngoài là bên phải cạnh; lỗ cùng chiều → ngoài vùng (trong lỗ) cũng bên phải.
            var shifts = new Dictionary<string, List<double>>(StringComparer.Ordinal);
            for (int i = 0; i < n; i++)
            {
                var before = new Segment2(was[i], was[(i + 1) % n]);
                var after = new Segment2(now[i], now[(i + 1) % n]);
                if (before.Start.DistanceTo(after.Start) <= Tolerance && before.End.DistanceTo(after.End) <= Tolerance)
                {
                    continue;
                }

                if (before.Vector.Length <= Tolerance || after.Vector.Length <= Tolerance)
                {
                    edit.Reason = "Có cạnh bị kéo về một điểm.";
                    return edit;
                }

                double angle = Math.Abs(Math.Atan2(before.Direction.Cross(after.Direction), before.Direction.Dot(after.Direction)));
                if (angle > AngleTolerance)
                {
                    edit.Reason = "Có cạnh bị kéo xiên (không còn song song mặt tường cũ).";
                    return edit;
                }

                double distance = (after.Start - before.Start).Dot(-before.LeftNormal);
                if (Math.Abs(distance) <= Tolerance)
                {
                    continue; // cạnh chỉ dài / ngắn ra do cạnh bên cạnh dời
                }

                string source = i < original.Sources.Count ? original.Sources[i] : string.Empty;
                if (!shifts.TryGetValue(source, out List<double>? list))
                {
                    list = new List<double>();
                    shifts[source] = list;
                }

                list.Add(distance);
            }

            foreach (KeyValuePair<string, List<double>> shift in shifts)
            {
                if (shift.Value.Max() - shift.Value.Min() > Tolerance)
                {
                    edit.Reason = "Một mặt tường bị dời không đều (đoạn dời, đoạn không).";
                    edit.Shifts.Clear();
                    return edit;
                }

                (string wallId, string role) = WallRegionRoles.Parse(shift.Key);
                edit.Shifts.Add(new WallRegionShift(wallId, role, shift.Value.Average()));
            }

            edit.Unchanged = edit.Shifts.Count == 0;
            return edit;
        }
    }
}
