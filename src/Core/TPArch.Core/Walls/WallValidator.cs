using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Kiểm tra dữ liệu tường. Spec: wall-data.md mục "Hợp lệ".</summary>
    public static class WallValidator
    {
        public static IReadOnlyList<string> Validate(Wall wall)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            var errors = new List<string>();
            if (!(wall.Thickness > 0))
            {
                errors.Add("Bề dày tường phải lớn hơn 0.");
            }

            if (!(wall.Height > 0))
            {
                errors.Add("Chiều cao tường phải lớn hơn 0.");
            }

            if (!WallJustification.All.Contains(wall.Justification))
            {
                errors.Add($"Kiểu 'Vẽ từ' không hợp lệ: '{wall.Justification}'.");
            }

            // Đoạn cong (G5): mép / nét trát phía trong cung phải còn bán kính dương (không lộn qua tâm).
            if (wall.Thickness > 0)
            {
                double left = wall.LeftFaceOffset + (wall.Finishes.Left.IsApplied ? Math.Max(wall.Finishes.Left.Thickness, 0) : 0);
                double right = wall.LeftFaceOffset - wall.Thickness - (wall.Finishes.Right.IsApplied ? Math.Max(wall.Finishes.Right.Thickness, 0) : 0);
                foreach (WallArc arc in WallPath.Arcs(wall))
                {
                    if (Math.Min(arc.RadiusAt(left), arc.RadiusAt(right)) <= Tolerance.Length)
                    {
                        errors.Add($"Đoạn cong bán kính {arc.Radius:0} mm quá nhỏ so với bề dày tường.");
                        break;
                    }
                }
            }

            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            int minPoints = wall.Closed ? 3 : 2;
            if (path.Count < minPoints)
            {
                errors.Add(wall.Closed ? "Tường kín cần ít nhất 3 điểm khác nhau." : "Tường cần ít nhất 2 điểm khác nhau.");
            }

            if (errors.Count == 0 && wall.Openings.Count > 0)
            {
                CheckOpenings(wall, path, errors);
            }

            CheckFinish("trái", wall.Finishes.Left, errors);
            CheckFinish("phải", wall.Finishes.Right, errors);
            CheckFinish("trên", wall.Finishes.Top, errors);
            CheckFinish("dưới", wall.Finishes.Bottom, errors);
            return errors;
        }

        /// <summary>
        /// Spec opening.md: mỗi ô cửa nằm gọn trong MỘT đoạn (thẳng hoặc cung — G5), không vượt qua nách tường (điểm nối vát của mép / nét trát
        /// ở hai đầu đoạn — WallGeometry.SegmentLimits), không chồng ô khác.
        /// </summary>
        private static void CheckOpenings(Wall wall, List<Vector2> path, List<string> errors)
        {
            var frame = new WallPathFrame(path, wall.Closed);
            IReadOnlyList<(double Lo, double Hi)> limits = WallGeometry.SegmentLimits(wall);

            foreach (WallOpening o in wall.Openings)
            {
                string label = string.IsNullOrEmpty(o.Name) ? "Lỗ mở" : $"Cửa {o.Name}";
                if (!(o.Width > 0) || !(o.Height > 0))
                {
                    errors.Add($"{label}: rộng và cao phải lớn hơn 0.");
                    continue;
                }

                if (o.SillHeight < 0)
                {
                    errors.Add($"{label}: cao độ đáy không được âm.");
                    continue;
                }

                if (!frame.Locate(o.Station, out int segment, out double center))
                {
                    errors.Add($"{label}: nằm ngoài tường.");
                    continue;
                }

                (double lo, double hi) = limits[segment];
                if (center - (o.Width / 2) < lo - Tolerance.Length || center + (o.Width / 2) > hi + Tolerance.Length)
                {
                    errors.Add(hi - lo < o.Width
                        ? $"{label}: đoạn tường chỉ còn {Math.Max(hi - lo, 0):0} mm giữa hai nách, không đủ rộng {o.Width:0} mm."
                        : $"{label}: phải nằm gọn trong một đoạn tường, không vượt qua nách tường.");
                }
            }

            // Không đè lên chỗ giao tường (khoảng hở của mép kết cấu, vùng bỏ hatch ở giao X) — spec wall-joins.md.
            if (!wall.NoJoin && wall.Joins != null)
            {
                List<(double A, double B)> blocked = JoinBlocks(wall);
                foreach (WallOpening o in wall.Openings)
                {
                    if (blocked.Any(g => o.Start < g.B - Tolerance.Length && o.End > g.A + Tolerance.Length))
                    {
                        string label = string.IsNullOrEmpty(o.Name) ? "Lỗ mở" : $"Cửa {o.Name}";
                        errors.Add($"{label}: đè lên chỗ giao với tường khác.");
                    }
                }
            }

            List<WallOpening> sorted = wall.Openings.OrderBy(o => o.Start).ToList();
            for (int i = 0; i + 1 < sorted.Count; i++)
            {
                if (sorted[i + 1].Start < sorted[i].End - Tolerance.Length)
                {
                    errors.Add("Hai lỗ mở / cửa chồng lên nhau.");
                    break;
                }
            }
        }

        /// <summary>Các đoạn (station) chỗ giao tường chiếm: khoảng hở của mép kết cấu, vùng bỏ hatch ở giao X — cửa không đè lên được.</summary>
        internal static List<(double A, double B)> JoinBlocks(Wall wall)
        {
            var result = new List<(double A, double B)>();
            if (!wall.NoJoin && wall.Joins != null)
            {
                result.AddRange(wall.Joins.Gaps.Where(g => !LineKind.IsFinish(g.Line)).Select(g => (g.From, g.To)));
                result.AddRange(wall.Joins.HatchGaps.Select(g => (Math.Min(g.LeftFrom, g.RightFrom), Math.Max(g.LeftTo, g.RightTo))));
            }

            return result;
        }

        private static void CheckFinish(string face, WallFinish finish, List<string> errors)
        {
            if (!FinishType.All.Contains(finish.Type))
            {
                errors.Add($"Kiểu trát mặt {face} không hợp lệ: '{finish.Type}'.");
            }

            if (finish.Thickness < 0 || finish.Height < 0)
            {
                errors.Add($"Trát mặt {face}: dày và cao không được âm.");
            }
        }
    }
}
