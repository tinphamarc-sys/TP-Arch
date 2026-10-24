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
        public static void Apply(Wall wall, Func<Vector2, Vector2> map, bool mirrored)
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
                ReversePath(wall);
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
            if (wall.Closed && wall.Path.Count > 1)
            {
                WallVertex first = wall.Path[0];
                List<WallVertex> rest = wall.Path.Skip(1).Reverse().ToList();
                wall.Path.Clear();
                wall.Path.Add(first);
                wall.Path.AddRange(rest);
            }
            else
            {
                wall.Path.Reverse();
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
