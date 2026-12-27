using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Gộp phép biến đổi của AutoCAD (MOVE / ROTATE / MIRROR trên BlockReference) vào dữ liệu tường: đường vẽ, đường cắt của
    /// chỗ nối. MIRROR đảo chiều trái / phải → đảo chiều đường vẽ để mép trái vẫn đúng phía; station của cửa / khoảng hở,
    /// bản lề và đầu nối đổi theo.
    /// </summary>
    public static class WallTransform
    {
        /// <param name="map">Phép dời / xoay / lật / phóng đều của mặt bằng.</param>
        /// <param name="mirrored"><paramref name="map"/> có lật.</param>
        /// <param name="scale"><paramref name="map"/> phóng bao nhiêu lần (SCALE — 1 = không).</param>
        public static void Apply(Wall wall, Func<Vector2, Vector2> map, bool mirrored, double scale = 1)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            foreach (WallVertex vertex in wall.Path)
            {
                Vector2 moved = map(new Vector2(vertex.X, vertex.Y));
                vertex.X = moved.X;
                vertex.Y = moved.Y;
            }

            WallFree.Transform(wall, map); // tường vùng tự do: đường bao đi cùng
            foreach (WallVertex vertex in (wall.Shared ?? new List<SharedEnd>()).SelectMany(s => s.Path))
            {
                Vector2 moved = map(new Vector2(vertex.X, vertex.Y));
                vertex.X = moved.X;
                vertex.Y = moved.Y;
            }

            if (Math.Abs(scale - 1) > 1e-9)
            {
                Resize(wall, scale);
            }

            WallJoins joins = wall.Joins ?? new WallJoins();
            foreach (EndJoin? join in new[] { joins.Start, joins.End })
            {
                if (join != null)
                {
                    join.Cut = join.Cut.Transform(map);
                    join.FinishCut = join.FinishCut.Transform(map);
                }
            }

            if (mirrored)
            {
                // Đối xứng đảo chiều quay của cung (G5) → bulge đổi dấu; rồi đảo chiều đường vẽ.
                foreach (WallVertex vertex in wall.Path)
                {
                    vertex.Bulge = -vertex.Bulge;
                }

                ReversePath(wall);
            }
        }

        /// <summary>
        /// Các số đo MẶT BẰNG theo hình phóng to / nhỏ (bề dày, lệch trục, lớp trát, bo góc, chỗ và rộng cửa); số đo đứng (cao tường, cao cửa, bậu) giữ nguyên. Tường thôi bám nhịp
        /// lưới vì không còn vừa nhịp.
        /// </summary>
        private static void Resize(Wall wall, double scale)
        {
            wall.Thickness = Math.Round(wall.Thickness * scale, 1);
            wall.AxisOffset *= scale;
            wall.Host = null;
            foreach (WallFinish finish in new[] { wall.Finishes.Left, wall.Finishes.Right }.Where(f => f.IsApplied))
            {
                finish.Thickness = Math.Round(finish.Thickness * scale, 1);
            }

            foreach (CornerFill fill in wall.CornerFills ?? new List<CornerFill>())
            {
                fill.Radius *= scale;
                fill.Shell *= scale;
            }

            foreach (WallOpening opening in wall.Openings)
            {
                opening.Station *= scale;
                opening.Width = Math.Round(opening.Width * scale, 1);
                opening.Depth = opening.Depth * scale;
            }

            WallJoins joins = wall.Joins ?? new WallJoins();
            foreach (LineGap gap in joins.Gaps)
            {
                gap.From *= scale;
                gap.To *= scale;
            }

            foreach (HatchGap gap in joins.HatchGaps)
            {
                gap.LeftFrom *= scale;
                gap.LeftTo *= scale;
                gap.RightFrom *= scale;
                gap.RightTo *= scale;
            }
        }

        /// <summary>
        /// Đảo chiều đường vẽ (tường kín: giữ điểm đầu, đi vòng ngược lại). Station s → L − s; bản lề đầu ↔ cuối;
        /// đầu nối đầu ↔ cuối. Dùng sau MIRROR (mặt trái / phải đã bị lật bởi phép đối xứng).
        /// </summary>
        public static void ReversePath(Wall wall)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            double total = Polyline2.Length(Polyline2.RemoveDuplicates(wall.Points, wall.Closed), wall.Closed);
            int n = wall.Path.Count;
            List<double> bulges = wall.Path.Select(v => v.Bulge).ToList();
            if (wall.Closed && n > 1)
            {
                WallVertex first = wall.Path[0];
                List<WallVertex> rest = wall.Path.Skip(1).Reverse().ToList();
                wall.Path.Clear();
                wall.Path.Add(first);
                wall.Path.AddRange(rest);

                // Đoạn mới k đi ngược đoạn cũ: k = 0 ↔ đoạn khép (n − 1); k ≥ 1 ↔ đoạn n − k − 1 (G5: bulge đổi dấu khi đi ngược).
                for (int k = 0; k < n; k++)
                {
                    wall.Path[k].Bulge = -bulges[k == 0 ? n - 1 : n - k - 1];
                }
            }
            else
            {
                wall.Path.Reverse();
                for (int k = 0; k < n; k++)
                {
                    wall.Path[k].Bulge = k < n - 1 ? -bulges[n - 2 - k] : 0;
                }
            }

            if (!wall.Closed)
            {
                (wall.NoStartCoat, wall.NoEndCoat) = (wall.NoEndCoat, wall.NoStartCoat); // bọc vữa đầu ↔ cuối đi theo đầu tường
                foreach (CornerFill fill in wall.CornerFills ?? new List<CornerFill>())
                {
                    fill.End = fill.AtStart ? CornerFill.EndEnd : CornerFill.StartEnd; // bo góc đặc đi theo đầu tường
                }

                foreach (SharedEnd shared in wall.Shared ?? new List<SharedEnd>())
                {
                    shared.End = shared.AtStart ? CornerFill.EndEnd : CornerFill.StartEnd;
                }
            }

            double Flip(double station)
            {
                double s = total - station;
                if (wall.Closed && total > Tolerance.Length)
                {
                    s %= total;
                    if (s < 0)
                    {
                        s += total;
                    }
                }

                return s;
            }

            foreach (WallOpening opening in wall.Openings)
            {
                opening.Station = Flip(opening.Station);
                opening.Hinge = opening.Hinge == OpeningHinge.End ? OpeningHinge.Start : OpeningHinge.End;
            }

            WallJoins joins = wall.Joins ?? new WallJoins();
            EndJoin? start = joins.Start;
            joins.Start = joins.End;
            joins.End = start;
            foreach (LineGap gap in joins.Gaps)
            {
                double from = total - gap.To;
                double to = total - gap.From;
                gap.From = from;
                gap.To = to;
            }

            foreach (HatchGap gap in joins.HatchGaps)
            {
                double lf = total - gap.LeftTo;
                double lt = total - gap.LeftFrom;
                double rf = total - gap.RightTo;
                double rt = total - gap.RightFrom;
                gap.LeftFrom = lf;
                gap.LeftTo = lt;
                gap.RightFrom = rf;
                gap.RightTo = rt;
            }
        }
    }
}
