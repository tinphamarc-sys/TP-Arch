using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Mặt tường quanh phòng để nét đứt bao phòng cách ĐỀU mặt ngoài tường (ảnh thử 27/11: "nét border không cách đều tường" — trước đây nới mọi cạnh một khoảng = tường DÀY
    /// NHẤT quanh phòng, cạnh giáp tường mỏng bị đẩy xa, tường dày hơn thì nét đứt cắt vào tường). Mỗi cạnh phòng nới tới mặt ngoài HOÀN THIỆN (kể cả vữa) của đúng tường giáp
    /// cạnh đó; cạnh không giáp tường → 0. Thuần — test <c>DeployWallFacesTests</c>.
    /// </summary>
    public sealed class DeployWallFaces
    {
        /// <summary>Mặt lõi tường cách cạnh phòng không quá khoảng này (mm) mới coi là tường giáp cạnh (biên phòng = mặt lõi).</summary>
        public const double Near = 30;

        /// <summary>Sin góc lệch tối đa giữa mặt tường và cạnh phòng.</summary>
        public const double ParallelSine = 0.05;

        private readonly List<(List<Segment2> Core, List<Segment2> Outer)> _bands = new List<(List<Segment2>, List<Segment2>)>();
        private readonly Func<Vector2, Vector2> _toWalls;

        /// <param name="toWalls">Toạ độ của đa giác phòng → toạ độ của tường (dời / xoay); null = cùng hệ.</param>
        public DeployWallFaces(IEnumerable<Wall> walls, Func<Vector2, Vector2>? toWalls = null)
        {
            _toWalls = toWalls ?? (p => p);
            foreach (Wall wall in walls ?? Enumerable.Empty<Wall>())
            {
                List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
                if (path.Count < 2 || wall.Thickness <= 0)
                {
                    continue;
                }

                var layout = new WallLayout(wall, useJoins: false);
                double maxMiter = 4 * Math.Max(wall.Thickness, 1);
                List<Segment2> Face(double offset) => Polyline2.Segments(Polyline2.Offset(path, wall.Closed, offset, maxMiter), wall.Closed);
                var core = Face(layout.LeftFace).Concat(Face(layout.RightFace)).ToList();
                var outer = Face(layout.LeftFinish).Concat(Face(layout.RightFinish)).ToList();
                _bands.Add((core, outer));
            }
        }

        public bool IsEmpty => _bands.Count == 0;

        /// <summary>
        /// Khoảng từ cạnh phòng <paramref name="a"/>→<paramref name="b"/> (đa giác NGƯỢC chiều kim — ngoài phòng ở bên phải cạnh) tới mặt ngoài hoàn thiện xa nhất của các
        /// tường giáp cạnh; không tường nào giáp → 0.
        /// </summary>
        public double MarginOf(Vector2 a, Vector2 b)
        {
            Vector2 wa = _toWalls(a), wb = _toWalls(b);
            double length = wa.DistanceTo(wb);
            if (length < Tolerance.Length)
            {
                return 0;
            }

            Vector2 u = (wb - wa) / length;
            var n = new Vector2(u.Y, -u.X);
            double best = 0;
            foreach ((List<Segment2> core, List<Segment2> outer) in _bands)
            {
                if (!core.Any(f => Along(f, wa, u, n, length)))
                {
                    continue;
                }

                foreach (Segment2 face in outer.Where(f => Overlaps(f, wa, u, length) && Parallel(f, u)))
                {
                    best = Math.Max(best, (((face.Start + face.End) / 2) - wa).Dot(n));
                }
            }

            return best;
        }

        /// <summary>Khoảng nới từng cạnh của đa giác <paramref name="ccw"/> (đã ngược chiều kim; cạnh i = đỉnh i → i + 1).</summary>
        public List<double> Margins(IReadOnlyList<Vector2> ccw)
        {
            var result = new List<double>(ccw.Count);
            for (int i = 0; i < ccw.Count; i++)
            {
                result.Add(MarginOf(ccw[i], ccw[(i + 1) % ccw.Count]));
            }

            return result;
        }

        private static bool Along(Segment2 face, Vector2 a, Vector2 u, Vector2 n, double length) =>
            Parallel(face, u) && Overlaps(face, a, u, length) && Math.Abs((((face.Start + face.End) / 2) - a).Dot(n)) <= Near;

        private static bool Parallel(Segment2 face, Vector2 u)
        {
            Vector2 d = face.End - face.Start;
            return d.Length > Tolerance.Length && Math.Abs(d.Normalized().Cross(u)) <= ParallelSine;
        }

        private static bool Overlaps(Segment2 face, Vector2 a, Vector2 u, double length)
        {
            double t0 = (face.Start - a).Dot(u), t1 = (face.End - a).Dot(u);
            return Math.Min(Math.Max(t0, t1), length) - Math.Max(Math.Min(t0, t1), 0) > 1;
        }
    }
}
