using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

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

    /// <summary>Cửa của tường mà người dùng vừa đặt lại bằng lệnh AutoCAD (dời / xoay / lật / chép block): thông số + chỗ đang đứng — gắn sang tường khác, không thì đứng riêng ngay đó.</summary>
    public sealed class LooseDoor
    {
        internal LooseDoor(FreeDoor door, Vector2 at, double angle, bool mirrored, Wall placed)
        {
            Door = door;
            At = at;
            Angle = angle;
            Mirrored = mirrored;
            Placed = placed;
        }

        public FreeDoor Door { get; }

        /// <summary>Tâm ô cửa, giữa bề dày tường.</summary>
        public Vector2 At { get; }

        public double Angle { get; }

        /// <summary>Hình bị lật như MIRROR (tỷ lệ X âm).</summary>
        public bool Mirrored { get; }

        /// <summary>Tường mang ảo ở chỗ đó (<see cref="FreeDoors.Placed"/>).</summary>
        public Wall Placed { get; }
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
        /// Cửa <paramref name="source"/> của <paramref name="wall"/> như người dùng vừa đặt lại: neo cũ qua đúng phép biến đổi của block (vân tay lúc tool vẽ → hiện trạng) nên bản lề, phía
        /// mở giữ như đang thấy. <paramref name="wanted"/> = thông số mới (<see cref="OpeningSyncResult.Wanted"/>); null = như cửa gốc. Block thường chèn ngay tại neo → đọc neo từ vân tay
        /// (cửa gốc có thể đã dời sau lúc chép); block động chèn ở mép bản lề → neo tính theo tường, cửa nằm ngoài đường vẽ → null.
        /// </summary>
        public static LooseDoor? Loosen(Wall wall, WallOpening source, WallOpening? wanted, BimFingerprint stored, BimFingerprint actual)
        {
            (Vector2 Point, double Angle)? drawn = source.Style.IsDynamic ? OpeningObjects.Anchor(wall, source) : (new Vector2(stored.X, stored.Y), stored.Rotation);
            if (!(drawn is (Vector2 anchor, double direction)))
            {
                return null;
            }

            (Vector2 at, double angle, double scaleY) = BimPose.Apply(BimPose.Map(stored, actual), anchor, direction, 1, 1);
            bool mirrored = scaleY < 0;
            if (mirrored)
            {
                angle += Math.PI; // lật trục Y = lật trục X rồi quay nửa vòng (block cửa tự do lật bằng tỷ lệ X)
            }

            FreeDoor door = FreeDoor.CreateNew((wanted ?? source).Clone(), wall.Thickness);
            return new LooseDoor(door, at, angle, mirrored, FreeDoors.Placed(door, at, angle, mirrored ? -1 : 1, 1, actual.Handle));
        }

        /// <summary>
        /// Gắn cửa vào tường đi qua nó: tâm cửa trong dải tường (nới nửa dày cửa), tường cùng hướng cửa; nhiều tường → tường có tim gần tâm cửa nhất mà còn vừa chỗ.
        /// <paramref name="placed"/> = tường mang ảo theo bản chèn (<see cref="FreeDoors.Placed"/> — bản lề / phía mở đã tính lật). Gắn được → thêm ô cửa vào
        /// <paramref name="walls"/>[<paramref name="host"/>] (sửa tại chỗ).
        /// </summary>
        /// <param name="turn">Tường lệch hướng cũng nhận, cửa quay theo tường (người dùng DỜI cửa sang tường đó); tường cùng hướng vẫn được chọn trước.</param>
        /// <param name="inside">Cửa đã bị kéo ra khỏi tường (<see cref="RawDoorMark.Pulled"/>): chỉ nhận khi thân cửa nằm hẳn trong bề dày tường, đứng sát tường thì để yên.</param>
        public static StandingAttach Attach(IReadOnlyList<Wall> walls, FreeDoor door, Wall placed, out int host, bool turn = false, bool inside = false)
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
            Vector2 center = (a + b) / 2, u = (b - a).Normalized(), body = inside ? BodyCenter(placed, center, u) : center;
            var candidates = new List<(int Index, WallPathFrame Frame, double Station, bool Reversed, bool Turned, double Off)>();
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
                frame.Project(body, out double bodySide);
                double off = Math.Abs(bodySide - wall.CenterOffset);
                if (off > (wall.Thickness + (inside ? 0 : placed.Thickness)) / 2 || !frame.Locate(station, out int k, out double t)
                    || center.DistanceTo(frame.PointAt(k, t, side)) > 1) // quá đầu tường
                {
                    continue;
                }

                Vector2 way = frame.Direction(k);
                bool turned = Math.Abs(way.Cross(u)) > ParallelSine;
                if (turned && !turn)
                {
                    continue;
                }

                double along = way.Dot(u);
                candidates.Add((i, frame, station, (Math.Abs(along) > ParallelSine ? along : way.Dot(QuarterTurn(u))) < 0, turned, off));
            }

            foreach ((int index, WallPathFrame frame, double station, bool reversed, bool _, double _) in candidates.OrderBy(c => c.Turned).ThenBy(c => c.Off))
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
                if (Math.Abs(wall.Thickness - door.Thickness) > 1)
                {
                    opening.Depth = null; // chỗ trong bề dày tường cũ không còn nghĩa ở tường dày khác
                }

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

        /// <summary>
        /// Cửa hướng <paramref name="u"/> vào tường vuông góc: tường ngang sang đứng quay ngược chiều kim đồng hồ, đứng sang ngang quay thuận chiều — kéo sang rồi kéo về thì y như cũ. Đổi
        /// chiều quay ở hướng 67,5° và −22,5°: tường ngang / đứng / chéo 45° vẽ hơi lệch vẫn quay như nhau.
        /// </summary>
        private static Vector2 QuarterTurn(Vector2 u)
        {
            double angle = ((u.Angle % Math.PI) + (Math.PI * 9 / 8)) % Math.PI; // 0–180°, tính từ −22,5°
            return angle < Math.PI / 2 ? u.PerpendicularLeft() : u.PerpendicularLeft() * -1;
        }

        /// <summary>Tâm thân cửa trên bản vẽ: khuôn / mẫu sát mặt tường hay đã dời tay (<see cref="OpeningDepth"/>) thì lệch khỏi tim ô cửa.</summary>
        private static Vector2 BodyCenter(Wall placed, Vector2 center, Vector2 u)
        {
            WallOpening opening = placed.Openings[0];
            (double top, double body) = OpeningDepth.Current(opening, placed.Thickness);
            double into = top + (body / 2) - (placed.Thickness / 2); // từ mặt phía mở lùi vào
            return center + (u.PerpendicularLeft() * (opening.Swing == OpeningSwing.Right ? into : -into));
        }

        /// <summary>Tường vẽ ngược hướng cửa → đầu / cuối và trái / phải đổi nhau (hình trên bản vẽ giữ nguyên).</summary>
        private static string Flip(string value, bool reversed, string first, string second) => !reversed ? value : value == first ? second : first;
    }
}
