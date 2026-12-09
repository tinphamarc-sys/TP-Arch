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
    /// cạnh đó; cạnh không giáp tường → 0. Cột / tường vùng tự do giáp cạnh cũng được bao trọn (06/12). Thuần — test <c>DeployWallFacesTests</c>.
    /// Chỗ cần mặt tường của một bộ triển khai: <see cref="RoomDeployRules.WallFaces"/> (tường + cột của bộ) — không tự gom lại.
    /// </summary>
    public sealed class DeployWallFaces
    {
        /// <summary>Mặt lõi tường cách cạnh phòng không quá khoảng này (mm) mới coi là tường giáp cạnh (biên phòng = mặt lõi).</summary>
        public const double Near = 30;

        /// <summary>Sin góc lệch tối đa giữa mặt tường và cạnh phòng.</summary>
        public const double ParallelSine = 0.05;

        /// <summary>Khối nhô ra khỏi mặt ngoài đã tính không quá số này (mm) thì bỏ qua — vẫn nằm gọn trong khoảng "Cách tường" của nét đứt.</summary>
        public const double BlockStep = 10;

        /// <summary>Khối nhô xa hơn mặt đã tính quá số này (mm) thì không phải cột giáp phòng (trụ dài, khối lạ) — không kéo viền theo.</summary>
        public const double MaxBlockDepth = 1500;

        private readonly List<(List<Segment2> Core, List<Segment2> Outer, List<Vector2>? Shape, double Thickness)> _bands =
            new List<(List<Segment2>, List<Segment2>, List<Vector2>?, double)>();
        private readonly List<List<Vector2>> _blocks = new List<List<Vector2>>();
        private readonly Func<Vector2, Vector2> _toWalls;

        /// <param name="toWalls">Toạ độ của đa giác phòng → toạ độ của tường (dời / xoay); null = cùng hệ.</param>
        /// <param name="blocks">Khối đặc giáp phòng mà KHÔNG phải tường (cột — toạ độ như tường; ảnh thử 06/12, KIMTON phòng P4: cạnh phòng chạy dọc mặt cột, không có tường
        /// → cạnh đó nới 0, nét đứt cắt ngang cột). Khối chạm cạnh phòng / lấn vào thân tường giáp cạnh → cạnh nới tới mặt xa nhất của khối. Tường vùng tự do
        /// (<see cref="Wall.Outline"/>) KHÔNG là khối: chỉ khi tường đó đã giáp cạnh (song song, sát cạnh) thì mặt ngoài lấy theo hình thật thay bề dày trung bình.</param>
        public DeployWallFaces(IEnumerable<Wall> walls, Func<Vector2, Vector2>? toWalls = null, IEnumerable<IReadOnlyList<Vector2>>? blocks = null)
        {
            _toWalls = toWalls ?? (p => p);
            foreach (IReadOnlyList<Vector2> block in blocks ?? Enumerable.Empty<IReadOnlyList<Vector2>>())
            {
                if (block != null && block.Count >= 3)
                {
                    _blocks.Add(block.ToList());
                }
            }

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
                // Tường vùng tự do: đường vẽ + bề dày trung bình không cho mặt đúng → giữ hình thật để đo mặt ngoài (chỉ dùng khi tường đã giáp cạnh — Measure).
                List<Vector2>? shape = wall.IsFree ? wall.Outline!.Select(v => new Vector2(v.X, v.Y)).ToList() : null;
                _bands.Add((core, outer, shape, wall.Thickness));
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
            return Measure(wa, u, new Vector2(u.Y, -u.X), length, out _);
        }

        /// <summary>
        /// Khoảng nới của một cạnh (toạ độ tường): mặt ngoài hoàn thiện xa nhất của tường giáp cạnh, rồi khối (cột) chạm cạnh / lấn vào thân tường.
        /// <paramref name="solid"/> = mặt ĐẶC xa nhất (lõi tường / khối, không kể lớp hoàn thiện) — mốc để biết khối khác lấn vào thân hay chỉ áp ngoài.
        /// </summary>
        private double Measure(Vector2 wa, Vector2 u, Vector2 n, double length, out double solid)
        {
            double best = 0;
            solid = 0;
            foreach ((List<Segment2> core, List<Segment2> outer, List<Vector2>? shape, double thickness) in _bands)
            {
                if (!core.Any(f => Along(f, wa, u, n, length)))
                {
                    continue;
                }

                foreach (Segment2 face in outer.Where(f => Overlaps(f, wa, u, length) && Parallel(f, u)))
                {
                    best = Math.Max(best, (((face.Start + face.End) / 2) - wa).Dot(n));
                }

                foreach (Segment2 face in core.Where(f => Overlaps(f, wa, u, length) && Parallel(f, u)))
                {
                    solid = Math.Max(solid, (((face.Start + face.End) / 2) - wa).Dot(n));
                }

                // Tường vùng tự do ĐÃ giáp cạnh: mặt ngoài theo hình thật trong bề dài cạnh (tường vát: mặt xa nhất). Chặn 4 lần bề dày — tường dài vuông góc không kéo viền.
                if (shape != null && Extent(shape, wa, u, n, length) is (double _, double far) && far > best && far <= 4 * Math.Max(thickness, 1))
                {
                    best = far;
                    solid = Math.Max(solid, far);
                }
            }

            // Khối (cột): chạm cạnh phòng hoặc lấn vào THÂN tường vừa tính → nới tới mặt xa nhất của khối trong bề dài cạnh. Khối chỉ áp sát mặt ngoài tường (cột của phòng
            // bên kia — kể cả áp mặt lõi sau lớp hoàn thiện) không tính; khối nhô quá MaxBlockDepth không tính. Lặp vì khối này có thể nối tiếp khối kia.
            for (bool grown = _blocks.Count > 0; grown;)
            {
                grown = false;
                foreach (List<Vector2> block in _blocks)
                {
                    if (Extent(block, wa, u, n, length) is (double lo, double hi) && hi > best + BlockStep && hi <= Math.Max(best, solid) + MaxBlockDepth
                        && lo <= Math.Max(Near, solid - Near))
                    {
                        best = hi;
                        solid = hi;
                        grown = true;
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// Các khối (cột) GIÁP phòng — chạm một cạnh của đa giác <paramref name="ccw"/> (hoặc lấn vào thân tường giáp cạnh đó) và nằm phía ngoài — đổi về toạ độ
        /// của đa giác phòng. Đường bao phải bao trọn các khối này (<see cref="DeployMarkupRules.Cover"/>): cột góc nhô khỏi mặt ngoài tường nằm ngoài bề dài mọi cạnh nên
        /// <see cref="MarginOf"/> không thấy.
        /// </summary>
        public List<List<Vector2>> AdjacentBlocks(IReadOnlyList<Vector2> ccw)
        {
            var result = new List<List<Vector2>>();
            if (_blocks.Count == 0 || ccw is null || ccw.Count < 3)
            {
                return result;
            }

            var found = new HashSet<int>();
            for (int i = 0; i < ccw.Count; i++)
            {
                Vector2 wa = _toWalls(ccw[i]), wb = _toWalls(ccw[(i + 1) % ccw.Count]);
                double length = wa.DistanceTo(wb);
                if (length < Tolerance.Length)
                {
                    continue;
                }

                Vector2 u = (wb - wa) / length;
                var n = new Vector2(u.Y, -u.X);
                Measure(wa, u, n, length, out double solid);
                double reach = Math.Max(Near, solid - Near);
                for (int k = 0; k < _blocks.Count; k++)
                {
                    if (!found.Contains(k) && Extent(_blocks[k], wa, u, n, length) is (double lo, double hi) && lo <= reach && hi > Near)
                    {
                        found.Add(k);
                    }
                }
            }

            // Khối chạm đa giác phòng ở chỗ khác (cột ở góc ngoài chỉ chạm ĐỈNH phòng — không phủ bề dài cạnh nào).
            List<Vector2> room = ccw.Select(_toWalls).ToList();
            for (int k = 0; k < _blocks.Count; k++)
            {
                if (!found.Contains(k) && Touches(_blocks[k], room))
                {
                    found.Add(k);
                }
            }

            if (found.Count == 0)
            {
                return result;
            }

            // Ngược của toWalls (dời / xoay): đo trên ba điểm mẫu.
            Vector2 origin = _toWalls(new Vector2(0, 0));
            Vector2 ex = (_toWalls(new Vector2(1000, 0)) - origin) / 1000, ey = (_toWalls(new Vector2(0, 1000)) - origin) / 1000;
            double det = ex.Cross(ey);
            if (Math.Abs(det) < 1e-9)
            {
                return result;
            }

            Vector2 Back(Vector2 p)
            {
                Vector2 d = p - origin;
                return new Vector2(d.Cross(ey) / det, ex.Cross(d) / det);
            }

            result.AddRange(found.OrderBy(k => k).Select(k => _blocks[k].Select(Back).ToList()));
            return result;
        }

        /// <summary>
        /// Phần của đa giác <paramref name="block"/> nằm trong bề dài cạnh (0 … <paramref name="length"/> dọc <paramref name="u"/> từ <paramref name="a"/>): khoảng cách nhỏ nhất /
        /// lớn nhất tới cạnh theo pháp tuyến ngoài <paramref name="n"/>; không phủ cạnh (dưới 1 mm) → null.
        /// </summary>
        private static (double Lo, double Hi)? Extent(IReadOnlyList<Vector2> block, Vector2 a, Vector2 u, Vector2 n, double length)
        {
            // Cắt đa giác theo hai nửa mặt phẳng t ≥ 0 và t ≤ length (Sutherland–Hodgman) trong hệ (t, d) của cạnh.
            List<(double T, double D)> points = block.Select(p => ((p - a).Dot(u), (p - a).Dot(n))).ToList();
            points = Clip(points, 0, keepAbove: true);
            points = Clip(points, length, keepAbove: false);
            if (points.Count < 3 || points.Max(p => p.T) - points.Min(p => p.T) <= 1)
            {
                return null;
            }

            return (points.Min(p => p.D), points.Max(p => p.D));
        }

        /// <summary>Hai đa giác kín cách nhau không quá <see cref="Near"/> (đỉnh gần cạnh hoặc cạnh cắt nhau).</summary>
        private static bool Touches(IReadOnlyList<Vector2> block, IReadOnlyList<Vector2> room)
        {
            List<Segment2> blockEdges = Polyline2.Segments(block, true), roomEdges = Polyline2.Segments(room, true);
            if (block.Any(p => roomEdges.Any(e => e.DistanceTo(p) <= Near)) || room.Any(p => blockEdges.Any(e => e.DistanceTo(p) <= Near)))
            {
                return true;
            }

            foreach (Segment2 e in blockEdges)
            {
                foreach (Segment2 r in roomEdges)
                {
                    if (e.TryIntersectLines(r, out _, out double te, out double tr) && te >= 0 && te <= 1 && tr >= 0 && tr <= 1)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static List<(double T, double D)> Clip(List<(double T, double D)> polygon, double at, bool keepAbove)
        {
            var result = new List<(double T, double D)>();
            bool Inside((double T, double D) p) => keepAbove ? p.T >= at : p.T <= at;
            for (int i = 0; i < polygon.Count; i++)
            {
                (double T, double D) cur = polygon[i], next = polygon[(i + 1) % polygon.Count];
                bool curIn = Inside(cur), nextIn = Inside(next);
                if (curIn)
                {
                    result.Add(cur);
                }

                if (curIn != nextIn && Math.Abs(next.T - cur.T) > 1e-12)
                {
                    double k = (at - cur.T) / (next.T - cur.T);
                    result.Add((at, cur.D + ((next.D - cur.D) * k)));
                }
            }

            return result;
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
