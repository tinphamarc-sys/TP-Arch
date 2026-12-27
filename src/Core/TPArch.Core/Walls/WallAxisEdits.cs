using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Walls
{
    /// <summary>Kết quả đọc nét tim bị sửa đỉnh.</summary>
    public sealed class WallAxisEditResult
    {
        public bool Unchanged { get; set; }

        /// <summary>Tường theo nét tim mới (bản sao). Null khi không đổi / không hiểu.</summary>
        public Wall? Updated { get; set; }

        /// <summary>Không áp được → trả nét tim về như cũ (vẽ lại theo dữ liệu) + báo (người dùng chốt 11/11).</summary>
        public string Reason { get; set; } = string.Empty;

        public bool Failed => Reason.Length > 0;

        public List<string> Notes { get; } = new List<string>();
    }

    /// <summary>
    /// Nét tim tường nét rời (ADR-0021) bị sửa ĐỈNH bằng grip / PEDIT / Properties của AutoCAD (W5a, spec walls/wall-loose.md "Ghi chú W5"): người dùng chốt 11/11
    /// "nét tim mới = đường vẽ tường" — kể cả thêm / bớt đỉnh, cung, đóng / mở. Nét tim vẽ ở đường TIM (đường vẽ lệch <see cref="Wall.CenterOffset"/>) nên đổi ngược
    /// về đường vẽ; tường cong vẽ lệch tim → chuyển thành vẽ từ tim (hình không đổi). Cửa GIỮ CHỖ trên bản vẽ (chiếu tâm cửa lên đường mới, như grip R2e); cửa rời khỏi
    /// thân tường / tường không hợp lệ → không áp. Chỗ nối giữ nguyên — tự trim tính lại sau (như grip). Thuần — test <c>WallAxisEditsTests</c>.
    /// </summary>
    public static class WallAxisEdits
    {
        private const double BulgeTolerance = 1e-4;

        /// <summary>Nét tim như tool vẽ (đỉnh + bulge — <see cref="ArcFit.Compress"/> đường tim của <see cref="WallGeometry"/>).</summary>
        public static List<BulgePoint> Drawn(Wall wall)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            return ArcFit.Compress(WallGeometry.Compute(wall).Axis, wall.Closed);
        }

        /// <summary>
        /// Nét tim CHƯA bị sửa đỉnh: trùng nét tim tool vẽ từ dữ liệu GỐC <paramref name="raw"/> (chưa gộp phép dời) sau phép dời / xoay / lật cứng <paramref name="map"/>
        /// (mốc XData — MIRROR của AutoCAD giữ thứ tự đỉnh, đổi dấu bulge), kể cả bị đảo chiều (REVERSE) hay tường kín bắt đầu ở đỉnh khác. Đúng → không phải sửa đỉnh
        /// (MOVE / ROTATE / MIRROR do bước dời tường lo).
        /// </summary>
        public static bool Matches(Wall raw, IReadOnlyList<BulgePoint> current, bool closed, Func<Vector2, Vector2>? map = null, bool mirrored = false)
        {
            if (raw is null)
            {
                throw new ArgumentNullException(nameof(raw));
            }

            if (closed != raw.Closed)
            {
                return false;
            }

            List<BulgePoint> expected = Drawn(raw)
                .Select(v => map is null ? v : new BulgePoint(map(v.Point), mirrored ? -v.Bulge : v.Bulge))
                .ToList();
            if (!closed && expected.Count > 0)
            {
                expected[expected.Count - 1] = new BulgePoint(expected[expected.Count - 1].Point, 0);
            }

            List<BulgePoint> now = Clean(current, closed);
            return SameLoop(expected, now, closed) || SameLoop(Reverse(expected, closed), now, closed);
        }

        /// <param name="wall">Tường theo dữ liệu (đã gộp phép dời / xoay của nét tim nếu có).</param>
        /// <param name="current">Đỉnh + bulge nét tim hiện tại.</param>
        /// <param name="closed">Nét tim hiện tại kín.</param>
        public static WallAxisEditResult Apply(Wall wall, IReadOnlyList<BulgePoint> current, bool closed)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            var result = new WallAxisEditResult();
            if (wall.IsFree)
            {
                result.Reason = WallFree.NotEditable;
                return result;
            }

            if (!closed && LoopsBack(current))
            {
                closed = true; // kéo / PEDIT cho hai đầu nét tim trùng nhau = tường kín, góc liền (24/12)
            }

            List<BulgePoint> now = Clean(current, closed);
            if (now.Count < 2)
            {
                result.Reason = "Nét tim còn ít hơn 2 đỉnh.";
                return result;
            }

            List<BulgePoint> drawn = Drawn(wall);
            if (closed == wall.Closed && Same(drawn, now))
            {
                result.Unchanged = true;
                return result;
            }

            Wall copy = JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(wall));
            WallPathFrame before = WallGripRules.FrameOf(wall);
            // Tâm cửa trên đường TIM (giữa bề dày) — đường vẽ có thể là một mặt tường.
            var centers = wall.Openings.Select(o => (o.Id, Point: WallGripRules.PointAtStation(before, o.Station, wall.CenterOffset))).ToList();

            double offset = wall.CenterOffset;
            bool arcs = now.Any(v => Math.Abs(v.Bulge) > BulgeTolerance);
            if (Math.Abs(offset) <= Tolerance.Length)
            {
                copy.Path = now.Select(v => new WallVertex(v.Point.X, v.Point.Y, v.Bulge)).ToList();
            }
            else if (!arcs)
            {
                // Đường vẽ = nét tim lệch ngược −CenterOffset (đoạn thẳng: chính xác).
                List<Vector2> path = Polyline2.Offset(now.Select(v => v.Point).ToList(), closed, -offset, (Math.Abs(offset) * 20) + (wall.Thickness * 10));
                copy.Path = path.Select(p => new WallVertex(p.X, p.Y)).ToList();
            }
            else
            {
                copy.Path = now.Select(v => new WallVertex(v.Point.X, v.Point.Y, v.Bulge)).ToList();
                copy.Justification = WallJustification.Center;
                copy.AxisOffset = 0;
                result.Notes.Add($"tường {wall.Name}: tường cong vẽ lệch tim → chuyển thành vẽ từ tim (hình không đổi)");
            }

            copy.Closed = closed;
            WallPathFrame after = WallGripRules.FrameOf(copy);
            foreach ((string id, Vector2? point) in centers)
            {
                WallOpening opening = copy.Openings.First(o => o.Id == id);
                if (point is null)
                {
                    continue;
                }

                double station = after.Project(point.Value, out double side);
                if (Math.Abs(side - copy.CenterOffset) > Math.Max(copy.Thickness / 2, Tolerance.Length))
                {
                    result.Reason = $"Cửa {(opening.Name.Length > 0 ? opening.Name : opening.Id)} không còn nằm trên tường {wall.Name}.";
                    return result;
                }

                opening.Station = station;
            }

            IReadOnlyList<string> errors = WallValidator.Validate(copy);
            if (errors.Count > 0)
            {
                result.Reason = $"Tường {wall.Name}: {errors[0]}";
                return result;
            }

            result.Updated = copy;
            return result;
        }

        private static bool LoopsBack(IReadOnlyList<BulgePoint>? current)
        {
            if (current is null || current.Count < 3)
            {
                return false;
            }

            WallPath.CloseLoop(current.Select(v => new WallVertex(v.Point.X, v.Point.Y, v.Bulge)), 0, out bool closed);
            return closed;
        }

        private static List<BulgePoint> Clean(IReadOnlyList<BulgePoint>? current, bool closed)
        {
            var list = new List<BulgePoint>();
            foreach (BulgePoint vertex in current ?? Array.Empty<BulgePoint>())
            {
                if (list.Count > 0 && list[list.Count - 1].Point.DistanceTo(vertex.Point) <= Tolerance.Length)
                {
                    list[list.Count - 1] = new BulgePoint(list[list.Count - 1].Point, vertex.Bulge); // đỉnh trùng: giữ bulge của đỉnh sau
                    continue;
                }

                list.Add(vertex);
            }

            if (closed && list.Count > 1 && list[0].Point.DistanceTo(list[list.Count - 1].Point) <= WallPath.LoopGap)
            {
                list.RemoveAt(list.Count - 1); // polyline kín vẽ lặp đỉnh đầu
            }

            if (!closed && list.Count > 0)
            {
                list[list.Count - 1] = new BulgePoint(list[list.Count - 1].Point, 0); // polyline hở: bulge đỉnh cuối không có nghĩa
            }

            return list;
        }

        /// <summary>Đảo chiều: đoạn i→i+1 bulge b thành đoạn i+1→i bulge −b.</summary>
        private static List<BulgePoint> Reverse(List<BulgePoint> points, bool closed)
        {
            int n = points.Count;
            var reversed = new List<BulgePoint>(n);
            for (int k = 0; k < n; k++)
            {
                int from = n - 1 - k;
                // Đoạn mới bắt đầu ở points[from], đi tới points[from − 1] — chính là đoạn cũ (from − 1 → from) đi ngược.
                int segment = from - 1 >= 0 ? from - 1 : (closed ? n - 1 : -1);
                reversed.Add(new BulgePoint(points[from].Point, segment >= 0 ? -points[segment].Bulge : 0));
            }

            return reversed;
        }

        /// <summary>Hai nét trùng nhau; tường kín: cho phép bắt đầu ở đỉnh khác (xoay vòng).</summary>
        private static bool SameLoop(List<BulgePoint> a, List<BulgePoint> b, bool closed)
        {
            if (!closed)
            {
                return Same(a, b);
            }

            if (a.Count != b.Count)
            {
                return false;
            }

            for (int shift = 0; shift < a.Count; shift++)
            {
                if (Same(a.Skip(shift).Concat(a.Take(shift)).ToList(), b))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Same(IReadOnlyList<BulgePoint> a, IReadOnlyList<BulgePoint> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].Point.DistanceTo(b[i].Point) > WallRegionEdits.Tolerance || Math.Abs(a[i].Bulge - b[i].Bulge) > BulgeTolerance)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
