using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Bo / vát góc tường (spec walls/wall-split.md mục "Bo góc / vát góc", người dùng gửi ảnh 27/10): góc = đỉnh giữa hai đoạn THẲNG của đường vẽ.
    /// Kích thước tính trên MẶT TRONG của góc (mặt phía trong chỗ rẽ) như người vẽ đo: bo = bán kính mặt trong (cung tiếp tuyến), vát = khoảng vát dọc mặt
    /// trong tính từ góc trong. Đường vẽ đổi theo (đường vẽ ở mép ngoài / tim → bán kính / khoảng vát trên đường vẽ lớn hơn). Cửa giữ vị trí thật.
    /// Thuần — test <c>WallCornerTests</c>.
    /// </summary>
    public static class WallCorner
    {
        /// <summary>Đỉnh góc (chỉ số trong <see cref="Wall.Path"/> đã làm sạch) gần <paramref name="near"/> nhất: hai đoạn kề đều thẳng, không thẳng hàng. Không có → −1.</summary>
        public static int NearestCorner(Wall wall, Vector2 near, out double distance)
        {
            distance = double.MaxValue;
            List<WallVertex> path = WallPath.Clean(wall.Path, wall.Closed);
            int best = -1;
            for (int i = 0; i < path.Count; i++)
            {
                if (Corner(path, wall.Closed, i) is null)
                {
                    continue;
                }

                double d = new Vector2(path[i].X, path[i].Y).DistanceTo(near);
                if (d < distance)
                {
                    distance = d;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>Bo góc tại đỉnh <paramref name="vertex"/> với bán kính mặt trong <paramref name="innerRadius"/> (≥ 0) — trả về tường mới.</summary>
        public static WallEditResult Fillet(Wall wall, int vertex, double innerRadius) => Apply(wall, vertex, innerRadius, chamfer: false);

        /// <summary>Vát góc tại đỉnh <paramref name="vertex"/>, khoảng vát <paramref name="innerDistance"/> (&gt; 0) dọc hai mặt trong tính từ góc trong.</summary>
        public static WallEditResult Chamfer(Wall wall, int vertex, double innerDistance) => Apply(wall, vertex, innerDistance, chamfer: true);

        private static WallEditResult Apply(Wall wall, int vertex, double size, bool chamfer)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (wall.IsFree)
            {
                return WallEditResult.Fail(WallFree.NotEditable);
            }

            if (size < 0 || (chamfer && size <= Tolerance.Length))
            {
                return WallEditResult.Fail(chamfer ? "Khoảng vát phải lớn hơn 0." : "Bán kính không được âm.");
            }

            List<WallVertex> path = WallPath.Clean(wall.Path, wall.Closed);
            if (!(Corner(path, wall.Closed, vertex) is (Vector2 prev, Vector2 at, Vector2 next)))
            {
                return WallEditResult.Fail("Chỗ bấm không phải góc giữa hai đoạn thẳng của tường.");
            }

            if (!chamfer && size <= Tolerance.Length)
            {
                // Bán kính 0 = góc vuông: giữ nguyên (dùng khi bấm chỗ hai tường chạm nhau → chỉ gộp).
                return new WallEditResult { Wall = WallStorage.Clone(wall) };
            }

            Vector2 uIn = (at - prev) / at.DistanceTo(prev);
            Vector2 uOut = (next - at) / next.DistanceTo(at);
            double turn = Math.Sign(uIn.Cross(uOut)); // +1 rẽ trái (mặt trong = mặt trái)
            double phi = Math.Acos(Math.Max(-1, Math.Min(1, (-uIn).Dot(uOut)))); // góc trong giữa hai đoạn
            double inner = turn > 0 ? wall.LeftFaceOffset : wall.Thickness - wall.LeftFaceOffset; // đường vẽ → mặt trong (về phía trong góc)

            double cut; // khoảng từ đỉnh tới điểm cắt trên đường vẽ (mỗi phía)
            double bulge = 0;
            if (chamfer)
            {
                cut = size + (2 * inner / Math.Sin(phi));
            }
            else
            {
                double radius = size + inner; // bán kính trên đường vẽ
                if (radius <= Tolerance.Length)
                {
                    return WallEditResult.Fail("Bán kính mặt trong quá nhỏ so với vị trí đường vẽ.");
                }

                cut = radius / Math.Tan(phi / 2);
                bulge = turn * Math.Tan((Math.PI - phi) / 4);
            }

            if (cut >= at.DistanceTo(prev) - Tolerance.Length || cut >= next.DistanceTo(at) - Tolerance.Length)
            {
                return WallEditResult.Fail($"{(chamfer ? "Khoảng vát" : "Bán kính")} quá lớn so với cạnh tường (cần cắt {cut:0} mm mỗi phía).");
            }

            WallPathFrame before = WallGripRules.FrameOf(wall);
            List<(WallOpening Opening, Vector2? Point)> centers = wall.Openings.Select(o => (o, WallGripRules.PointAtStation(before, o.Station))).ToList();

            Wall result = WallStorage.Clone(wall);
            Vector2 t1 = at - (uIn * cut);
            Vector2 t2 = at + (uOut * cut);
            path[vertex] = new WallVertex(t1.X, t1.Y, bulge);
            path.Insert(vertex + 1, new WallVertex(t2.X, t2.Y, 0));
            result.Path = path;
            result.Joins = new WallJoins();

            var edit = new WallEditResult();
            WallPathFrame after = WallGripRules.FrameOf(result);
            List<WallOpening> openings = result.Openings;
            for (int k = 0; k < openings.Count; k++)
            {
                Vector2? point = centers[k].Point;
                if (!point.HasValue)
                {
                    continue;
                }

                openings[k].Station = after.Project(point.Value, out _);
                if (point.Value.DistanceTo(at) < cut + (openings[k].Width / 2))
                {
                    edit.Notes.Add($"Cửa {openings[k].Name} sát góc vừa {(chamfer ? "vát" : "bo")} — kiểm tra lại vị trí.");
                }
            }

            edit.Wall = result;
            return edit;
        }

        /// <summary>(đỉnh trước, đỉnh góc, đỉnh sau) nếu <paramref name="i"/> là góc giữa hai đoạn thẳng không thẳng hàng; còn lại null.</summary>
        private static (Vector2 Prev, Vector2 At, Vector2 Next)? Corner(List<WallVertex> path, bool closed, int i)
        {
            int n = path.Count;
            if (n < 3 || i < 0 || i >= n || (!closed && (i == 0 || i == n - 1)))
            {
                return null;
            }

            WallVertex prev = path[(i - 1 + n) % n], at = path[i], next = path[(i + 1) % n];
            if (Math.Abs(prev.Bulge) > WallPath.StraightBulge || Math.Abs(at.Bulge) > WallPath.StraightBulge)
            {
                return null;
            }

            var p = new Vector2(prev.X, prev.Y);
            var a = new Vector2(at.X, at.Y);
            var q = new Vector2(next.X, next.Y);
            Vector2 u = a - p, w = q - a;
            if (u.Length <= Tolerance.Length || w.Length <= Tolerance.Length || Math.Abs(u.Cross(w)) / (u.Length * w.Length) < 1e-6)
            {
                return null;
            }

            return (p, a, q);
        }
    }
}
