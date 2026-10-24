using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Phía ngoài nhà của tường (spec docs/specs/project/tags-v2.md T2, quyết định 3): đứng sát một mặt tường, đi thẳng ra xa theo pháp
    /// tuyến mà không gặp tường nào, còn đi từ mặt kia vào thì gặp → mặt đó là mặt ngoài. Dùng chung cho tag (vào trong nhà) và đổi kiểu
    /// tường ngoài (giữ mặt ngoài). Giới hạn: góc trong của nhà chữ L (đi ra vẫn gặp cánh kia) coi như tường trong.
    /// </summary>
    public static class WallExterior
    {
        /// <summary>Đường giữa bề dày của mọi đoạn tường (đường vẽ dời <see cref="Wall.CenterOffset"/>), kèm tường + chỉ số đoạn.</summary>
        public static List<(Wall Wall, int Segment, Segment2 Line)> CenterLines(IEnumerable<Wall> walls)
        {
            var result = new List<(Wall, int, Segment2)>();
            foreach (Wall wall in (walls ?? Array.Empty<Wall>()).Where(w => w != null))
            {
                List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
                if (path.Count < 2)
                {
                    continue;
                }

                var frame = new WallPathFrame(path, wall.Closed);
                for (int k = 0; k < frame.Segments.Count; k++)
                {
                    if (frame.Segments[k].Length > Tolerance.Length)
                    {
                        result.Add((wall, k, frame.Segments[k].Offset(wall.CenterOffset)));
                    }
                }
            }

            return result;
        }

        /// <summary>Đi từ <paramref name="from"/> theo <paramref name="direction"/> có gặp đường nào trong <paramref name="lines"/> (khe đầu mút 1 mm)?</summary>
        public static bool Hits(Vector2 from, Vector2 direction, IEnumerable<Segment2> lines)
        {
            var ray = new Segment2(from, from + direction);
            foreach (Segment2 line in lines)
            {
                if (ray.TryIntersectLines(line, out _, out double along, out double t)
                    && along > 0 && t >= -1 / line.Length && t <= 1 + (1 / line.Length))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Mặt ngoài của <paramref name="wall"/> giữa các tường <paramref name="neighbours"/> (có thể chứa chính nó): +1 = mặt TRÁI (theo chiều
        /// vẽ) là mặt ngoài (bản khác cùng Id của chính tường bị bỏ qua), −1 = mặt PHẢI, 0 = tường trong / đứng riêng / không rõ. Bỏ phiếu theo chiều dài từng đoạn, cần hơn nửa chiều dài.
        /// </summary>
        public static int ExteriorSide(Wall wall, IEnumerable<Wall> neighbours)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            // Bản đọc lại của chính tường này (cùng Id, khác đối tượng) không tính là tường bên cạnh.
            IEnumerable<Wall> others = (neighbours ?? Array.Empty<Wall>())
                .Where(w => w != null && (ReferenceEquals(w, wall) || string.IsNullOrEmpty(wall.Id) || !string.Equals(w.Id, wall.Id, StringComparison.Ordinal)));
            List<(Wall Wall, int Segment, Segment2 Line)> all = CenterLines(others.Append(wall).Distinct());
            List<(Wall Wall, int Segment, Segment2 Line)> own = all.Where(x => ReferenceEquals(x.Wall, wall)).ToList();
            double total = own.Sum(x => x.Line.Length), left = 0, right = 0;
            foreach ((Wall _, int segment, Segment2 line) in own)
            {
                Vector2 n = line.LeftNormal;
                Vector2 mid = line.PointAt(0.5);
                double reach = (wall.Thickness / 2) + 1;
                List<Segment2> rest = all.Where(x => !(ReferenceEquals(x.Wall, wall) && x.Segment == segment)).Select(x => x.Line).ToList();
                bool outLeft = !Hits(mid + (n * reach), n, rest);
                bool outRight = !Hits(mid - (n * reach), -n, rest);
                if (outLeft && !outRight)
                {
                    left += line.Length;
                }
                else if (outRight && !outLeft)
                {
                    right += line.Length;
                }
            }

            return left > total / 2 ? 1 : right > total / 2 ? -1 : 0;
        }

        /// <summary>Như <see cref="ExteriorSide"/> nhưng chỉ xét tường cùng tầng (<see cref="Wall.LevelId"/>) với <paramref name="wall"/>.</summary>
        public static int ExteriorSideOnLevel(Wall wall, IEnumerable<Wall> all)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            string level = wall.LevelId ?? string.Empty;
            return ExteriorSide(wall, (all ?? Array.Empty<Wall>()).Where(w => w != null && string.Equals(w.LevelId ?? string.Empty, level, StringComparison.Ordinal)));
        }
    }
}
