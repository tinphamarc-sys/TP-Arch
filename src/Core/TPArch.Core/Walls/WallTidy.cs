using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Một tường cần cân chỉnh: bề dày mới + mặt giữ (+1 trái theo chiều vẽ, −1 phải, 0 giữ tim — đúng quy ước <see cref="WallTypeRules.ApplyTo(WallType, Wall, int)"/>).</summary>
    public readonly struct WallTidyChange
    {
        public WallTidyChange(int index, double thickness, int keepSide)
        {
            Index = index;
            Thickness = thickness;
            KeepSide = keepSide;
        }

        public int Index { get; }

        public double Thickness { get; }

        public int KeepSide { get; }
    }

    /// <summary>
    /// "Chuẩn hóa lại" tường ĐÃ là tường tool (spec deploy-precision P4, người dùng 16/12: bấm lại bước Tường trên file đã chuẩn hóa = cân chỉnh tại chỗ): bề dày lẻ về số tròn
    /// (<see cref="LineSnap.Round"/> — 98 → 100, 197 → 200, 174 → 175), giữ MẶT thẳng hàng với tường bên cạnh (P3), không có → giữ tim. Ô cửa: bề rộng về số tròn
    /// (<see cref="DoorSamples.RoundWidth"/>), mép cách đầu tường ≤ 4 mm → khít. Thuần, test <c>WallTidyTests</c>.
    /// </summary>
    public static class WallTidy
    {
        /// <summary>Tường (chỉ số trong <paramref name="walls"/>, lọc theo <paramref name="include"/>) có bề dày lẻ → bề dày mới + mặt giữ. Tường vùng tự do / cung bỏ qua.</summary>
        public static List<WallTidyChange> Thicknesses(IReadOnlyList<Wall> walls, Func<int, bool>? include = null)
        {
            var result = new List<WallTidyChange>();
            if (walls is null || walls.Count == 0)
            {
                return result;
            }

            List<(int Wall, Segment2 Left, Segment2 Right)> faces = Faces(walls);
            for (int i = 0; i < walls.Count; i++)
            {
                Wall wall = walls[i];
                if ((include != null && !include(i)) || wall.Outline != null || wall.Path is null || wall.Path.Any(v => Math.Abs(v.Bulge) > 1e-9) || Coated(wall))
                {
                    continue;
                }

                double rounded = LineSnap.Round(wall.Thickness);
                if (Math.Abs(rounded - wall.Thickness) < 1e-6 || rounded < WallTrace.MinThickness)
                {
                    continue;
                }

                double left = 0, right = 0;
                foreach ((int _, Segment2 ownLeft, Segment2 ownRight) in faces.Where(f => f.Wall == i))
                {
                    left += Aligned(ownLeft, faces.Where(f => f.Wall != i && !SameWall(walls[f.Wall], wall))) ? ownLeft.Length : 0;
                    right += Aligned(ownRight, faces.Where(f => f.Wall != i && !SameWall(walls[f.Wall], wall))) ? ownRight.Length : 0;
                }

                int keep = left > 0 && right <= 0 ? 1 : right > 0 && left <= 0 ? -1 : 0;
                result.Add(new WallTidyChange(i, rounded, keep));
            }

            return result;
        }

        /// <summary>Ô cửa của tường: bề rộng về số tròn, mép cách đầu tường ≤ 4 mm → khít (giữ mép kia). true = có đổi.</summary>
        public static bool Openings(Wall wall)
        {
            if (wall?.Openings is null || wall.Openings.Count == 0)
            {
                return false;
            }

            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            if (path.Count < 2 || wall.Closed)
            {
                return false;
            }

            double total = new WallPathFrame(path, false).Total;
            bool changed = false;
            foreach (WallOpening opening in wall.Openings)
            {
                double lo = opening.Station - (opening.Width / 2), hi = opening.Station + (opening.Width / 2);
                bool atStart = lo > -Tolerance.Draft && lo <= Tolerance.Draft, atEnd = total - hi > -Tolerance.Draft && total - hi <= Tolerance.Draft;
                lo = atStart ? 0 : lo;
                hi = atEnd ? total : hi;
                double width = DoorSamples.RoundWidth(hi - lo);
                double station = atStart && !atEnd ? width / 2 : atEnd && !atStart ? total - (width / 2) : (lo + hi) / 2;
                if (Math.Abs(width - opening.Width) > 1e-6 || Math.Abs(station - opening.Station) > 1e-6)
                {
                    opening.Width = width;
                    opening.Station = station;
                    changed = true;
                }
            }

            return changed;
        }

        /// <summary>Tường có lớp trát (kiểu người dùng tự đặt) → không tự đổi bề dày.</summary>
        private static bool Coated(Wall wall) => Coat(wall.Finishes?.Left) + Coat(wall.Finishes?.Right) > 0;

        private static double Coat(WallFinish? finish) => finish is null || !finish.IsApplied || finish.Thickness < 0 ? 0 : finish.Thickness;

        private static bool SameWall(Wall a, Wall b) => !string.IsNullOrEmpty(a.Id) && string.Equals(a.Id, b.Id, StringComparison.Ordinal);

        /// <summary>Mặt nằm trên cùng đường (lệch ≤ 4 mm, song song) với mặt một tường khác cách dọc đường không quá <see cref="LineSnap.Near"/>.</summary>
        private static bool Aligned(Segment2 face, IEnumerable<(int Wall, Segment2 Left, Segment2 Right)> others)
        {
            Vector2 u = face.Direction, n = face.LeftNormal;
            double a = face.Start.Dot(u), b = face.End.Dot(u), row = face.Start.Dot(n);
            foreach ((int _, Segment2 l, Segment2 r) in others)
            {
                foreach (Segment2 other in new[] { l, r })
                {
                    if (Math.Abs(other.Direction.Cross(u)) > 1e-3 || Math.Abs(other.Start.Dot(n) - row) > Tolerance.Draft)
                    {
                        continue;
                    }

                    double p = Math.Min(other.Start.Dot(u), other.End.Dot(u)), q = Math.Max(other.Start.Dot(u), other.End.Dot(u));
                    if (p <= b + LineSnap.Near && q >= a - LineSnap.Near)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static List<(int Wall, Segment2 Left, Segment2 Right)> Faces(IReadOnlyList<Wall> walls)
        {
            var result = new List<(int, Segment2, Segment2)>();
            for (int i = 0; i < walls.Count; i++)
            {
                Wall wall = walls[i];
                if (wall?.Path is null)
                {
                    continue;
                }

                List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
                if (path.Count < 2)
                {
                    continue;
                }

                foreach (Segment2 segment in new WallPathFrame(path, wall.Closed).Segments.Where(s => s.Length > Tolerance.Length))
                {
                    result.Add((i, segment.Offset(wall.LeftFaceOffset), segment.Offset(wall.LeftFaceOffset - wall.Thickness)));
                }
            }

            return result;
        }
    }
}
