using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Kết quả gắn cửa đứng riêng vào tường.</summary>
    public enum StandingAttach
    {
        /// <summary>Không tường nào đi qua cửa (hoặc tường đi ngang hướng khác) — cửa vẫn đứng riêng.</summary>
        NotOnWall,

        /// <summary>Tường đi qua đúng cửa nhưng ô cửa không vừa (chạm nách / cửa khác) — giữ đứng riêng, báo.</summary>
        NoRoom,

        Attached,
    }

    /// <summary>
    /// Cửa ĐỨNG RIÊNG (spec walls/door-free-place.md câu 2): đặt ở chỗ chưa có tường, tường tool vẽ đi qua sau → thành ô cửa của tường đó, giữ mã ô cửa, kiểu / Riêng, bản lề và phía mở
    /// như đang thấy. Thuần — test <c>StandingDoorsTests</c>.
    /// </summary>
    public static class StandingDoors
    {
        /// <summary>Cửa và tường coi là cùng hướng khi sin góc lệch ≤ số này (~3°).</summary>
        private const double ParallelSine = 0.05;

        /// <summary>Tường trong bộ nhớ (KHÔNG vẽ, không lưu) đúng bằng ô cửa, tâm tại <paramref name="center"/> — jig vẽ hình tạm bằng cùng bộ dựng hình cửa trên tường.</summary>
        public static Wall Carrier(Vector2 center, double angle, double width, double thickness)
        {
            double half = Math.Max(width, 1) / 2;
            var u = new Vector2(Math.Cos(angle), Math.Sin(angle));
            Vector2 a = center - (u * half), b = center + (u * half);
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(a.X, a.Y), new WallVertex(b.X, b.Y) };
            wall.Thickness = thickness > 1 ? thickness : FreeDoors.DefaultThickness;
            wall.Justification = WallJustification.Center;
            wall.Height = 3000;
            return wall;
        }

        /// <summary>Vị trí cửa phủ kín tường của <see cref="Carrier"/> (không có nách).</summary>
        public static OpeningSpot Spot(double width) => new OpeningSpot
        {
            Valid = true,
            Start = 0,
            End = width,
            Lower = 0,
            Upper = width,
            Center = width / 2,
            CursorOnLeft = true, // không có phía con trỏ (con trỏ ở tâm cửa) — V đổi phía mở
        };

        /// <summary>
        /// Gắn cửa vào tường đi qua nó: tâm cửa trong dải tường (nới nửa dày cửa), tường cùng hướng cửa; nhiều tường → tường có tim gần tâm cửa nhất mà còn vừa chỗ.
        /// <paramref name="placed"/> = tường mang ảo theo bản chèn (<see cref="FreeDoors.Placed"/> — bản lề / phía mở đã tính lật). Gắn được → thêm ô cửa vào
        /// <paramref name="walls"/>[<paramref name="host"/>] (sửa tại chỗ).
        /// </summary>
        public static StandingAttach Attach(IReadOnlyList<Wall> walls, FreeDoor door, Wall placed, out int host)
        {
            if (door is null)
            {
                throw new ArgumentNullException(nameof(door));
            }

            if (placed is null || placed.Path.Count != 2 || placed.Openings.Count != 1)
            {
                throw new ArgumentException("Không phải tường mang ảo của cửa tự do.", nameof(placed));
            }

            host = -1;
            var a = new Vector2(placed.Path[0].X, placed.Path[0].Y);
            var b = new Vector2(placed.Path[1].X, placed.Path[1].Y);
            Vector2 center = (a + b) / 2, u = (b - a).Normalized();
            var candidates = new List<(int Index, WallPathFrame Frame, double Station, bool Reversed, double Off)>();
            for (int i = 0; i < (walls?.Count ?? 0); i++)
            {
                Wall wall = walls![i];
                List<Vector2> path = wall.IsFree ? new List<Vector2>() : Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
                if (path.Count < 2)
                {
                    continue;
                }

                var frame = new WallPathFrame(path, wall.Closed);
                double station = frame.Project(center, out double side);
                double off = Math.Abs(side - wall.CenterOffset);
                if (off > (wall.Thickness + placed.Thickness) / 2 || !frame.Locate(station, out int k, out double t)
                    || center.DistanceTo(frame.PointAt(k, t, side)) > 1 // quá đầu tường
                    || Math.Abs(frame.Direction(k).Cross(u)) > ParallelSine)
                {
                    continue;
                }

                candidates.Add((i, frame, station, frame.Direction(k).Dot(u) < 0, off));
            }

            foreach ((int index, WallPathFrame frame, double station, bool reversed, double _) in candidates.OrderBy(c => c.Off))
            {
                Wall wall = walls![index];
                WallOpening opening = door.Opening.Clone();
                if (string.IsNullOrEmpty(opening.Id) || walls.Any(w => w.Openings.Any(o => o.Id == opening.Id)))
                {
                    opening.Id = Guid.NewGuid().ToString("D"); // bản COPY của cửa đã gắn
                }

                opening.Station = station;
                opening.Hinge = Flip(placed.Openings[0].Hinge, reversed, OpeningHinge.Start, OpeningHinge.End);
                opening.Swing = Flip(placed.Openings[0].Swing, reversed, OpeningSwing.Left, OpeningSwing.Right);
                if (!OpeningSync.Fits(wall, opening, frame))
                {
                    continue;
                }

                wall.Openings.Add(opening);
                if (WallValidator.Validate(wall).Count > 0)
                {
                    wall.Openings.Remove(opening);
                    continue;
                }

                host = index;
                return StandingAttach.Attached;
            }

            return candidates.Count > 0 ? StandingAttach.NoRoom : StandingAttach.NotOnWall;
        }

        /// <summary>Tường vẽ ngược hướng cửa → đầu / cuối và trái / phải đổi nhau (hình trên bản vẽ giữ nguyên).</summary>
        private static string Flip(string value, bool reversed, string first, string second) => !reversed ? value : value == first ? second : first;
    }
}
