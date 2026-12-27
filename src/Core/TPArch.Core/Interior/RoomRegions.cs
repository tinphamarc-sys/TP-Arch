using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;

namespace TPArch.Core.Interior
{
    /// <summary>Phòng ra sao sau khi tường quanh nó đổi (<see cref="RoomRegions.Follow"/>).</summary>
    public enum RoomFollow
    {
        /// <summary>Biên y như đang có.</summary>
        Same,

        /// <summary>Biên, diện tích đã đổi theo tường.</summary>
        Changed,

        /// <summary>Tường cạnh phòng đã tách thành nét người dùng, nét vẫn ở đó: phòng giữ nguyên.</summary>
        Held,

        /// <summary>Quanh phòng không còn vùng kín: giữ biên đang có.</summary>
        Open,
    }

    /// <summary>
    /// Các vùng kín của một tầng theo mặt tường, dựng MỘT lần cho mọi phòng (AGENTS mục 33: trước đây mỗi phòng dựng lại cả tầng). Thuần — test <c>RoomRegionsTests</c>.
    /// </summary>
    public sealed class RoomRegions
    {
        /// <summary>Vùng tìm bằng điểm dự phòng phải còn ít nhất phần này của phòng cũ — tủ âm, hộp kỹ thuật nằm trong phòng không phải là phòng.</summary>
        private const double MinRemains = 0.25;

        /// <summary>Lưới điểm rải trong phòng cũ (mỗi chiều) để biết vùng nào là phần còn lại của nó.</summary>
        private const int Grid = 6;

        private readonly List<(List<Vector2> Polygon, double Area)> _faces;

        public RoomRegions(IReadOnlyList<Segment2> faceLines, double extend)
        {
            Lines = faceLines ?? throw new ArgumentNullException(nameof(faceLines));
            _faces = RegionFinder.Faces(RoomRules.CloseGaps(faceLines), RegionFinder.DefaultGap, extend)
                .Select(f => (f, Polyline2.SignedArea(f)))
                .OrderBy(f => f.Item2)
                .ToList();
        }

        /// <summary>Mặt tường của tầng.</summary>
        public IReadOnlyList<Segment2> Lines { get; }

        /// <summary>Vùng kín nhỏ nhất chứa điểm; không có → null.</summary>
        public List<Vector2>? At(Vector2 point) => _faces.FirstOrDefault(f => RegionFinder.Contains(f.Polygon, point)).Polygon;

        /// <summary>
        /// Biên mới của phòng sau khi tường đổi, dò từ <see cref="RoomRules.Seed"/>. Tường kéo lấn QUA tên phòng (điểm dò rơi ra ngoài nhà hoặc sang phòng bên) → lấy vùng chứa nhiều phần của phòng
        /// cũ nhất. Không còn vùng kín nào → null (phòng giữ biên cũ).
        /// </summary>
        /// <param name="others">Điểm dò của các phòng khác cùng tầng: hai phòng không cùng nhận một vùng khi còn chỗ khác hợp hơn.</param>
        public List<Vector2>? Of(Room room, IReadOnlyCollection<Vector2>? others = null)
        {
            if (room is null)
            {
                throw new ArgumentNullException(nameof(room));
            }

            List<Vector2>? found = At(RoomRules.Seed(room));
            if (found != null && (others is null || !others.Any(p => RegionFinder.Contains(found, p))))
            {
                return found;
            }

            IReadOnlyList<Vector2> old = room.Points;
            if (old.Count < 3)
            {
                return found;
            }

            double least = Math.Abs(Polyline2.SignedArea(old)) * MinRemains;
            List<(List<Vector2> Region, int Count)> votes = Spots(old).Select(At).Where(r => r != null).GroupBy(r => r!).Select(g => (g.Key, g.Count())).ToList();
            (List<Vector2>? best, int count) = votes.Where(v => Polyline2.SignedArea(v.Region) >= least).OrderByDescending(v => v.Count).FirstOrDefault();
            return found is null || (best != null && count > votes.Where(v => ReferenceEquals(v.Region, found)).Sum(v => v.Count)) ? best : found;
        }

        /// <summary>
        /// Đưa phòng về đúng tường hiện tại (sửa thẳng <paramref name="room"/>). Tường cạnh phòng đã EXPLODE / đóng block mà nét còn nguyên chỗ thì phòng không đổi
        /// (<see cref="Room.CadSides"/>), kể cả ở những lần sau.
        /// </summary>
        /// <param name="freed">Tường cạnh phòng vừa tách thành nét người dùng.</param>
        /// <param name="cad">Nét CAD quanh biên đang có, chỉ đọc khi cần.</param>
        public RoomFollow Follow(Room room, IReadOnlyCollection<Vector2>? others, bool freed, Func<IReadOnlyList<Segment2>> cad)
        {
            List<Vector2>? found = Of(room, others);
            IReadOnlyList<Vector2> old = room.Points;
            if ((freed || room.CadSides) && old.Count >= 3
                && (found is null || Polyline2.SignedArea(found) > Math.Abs(Polyline2.SignedArea(old)) * 1.001) && RoomCarry.HeldByCad(old, Lines, cad()))
            {
                bool known = room.CadSides;
                room.CadSides = true;
                return known ? RoomFollow.Same : RoomFollow.Held;
            }

            if (found is null)
            {
                return RoomFollow.Open;
            }

            bool same = !room.CadSides && RoomRules.SameBoundary(old, found);
            room.CadSides = false;
            if (!same)
            {
                RoomRules.SetBoundary(room, found);
            }

            return same ? RoomFollow.Same : RoomFollow.Changed;
        }

        /// <summary>Điểm rải đều, chỉ những điểm nằm trong phòng (phòng hẹp, xiên: ít nhất có điểm đặt chữ của nó).</summary>
        private static IEnumerable<Vector2> Spots(IReadOnlyList<Vector2> polygon)
        {
            double x0 = polygon.Min(p => p.X), x1 = polygon.Max(p => p.X), y0 = polygon.Min(p => p.Y), y1 = polygon.Max(p => p.Y);
            yield return RoomGeometry.LabelPoint(polygon);
            for (int i = 0; i < Grid * Grid; i++)
            {
                var spot = new Vector2(x0 + ((x1 - x0) * ((i % Grid) + 0.5) / Grid), y0 + ((y1 - y0) * ((i / Grid) + 0.5) / Grid));
                if (RegionFinder.Contains(polygon, spot))
                {
                    yield return spot;
                }
            }
        }
    }

    /// <summary>
    /// Tag phòng đổi chỗ: CẢ PHÒNG (tường, nét CAD) đi cùng, hay chỉ có chữ đổi chỗ — nhìn biên nào đang nằm trên nét thật (AGENTS mục 29: đọc ra người dùng vừa làm gì). Thuần — test
    /// <c>RoomRegionsTests</c>.
    /// </summary>
    public static class RoomCarry
    {
        /// <summary>Phần chu vi tối thiểu phải nằm trên nét thật (cửa, chỗ hở, nét đứt là bình thường).</summary>
        private const double Enough = 0.6;

        private const double Step = 250;

        private const int MaxSamples = 240;

        /// <summary>Phần chu vi (0–1) của đa giác chạy trên các nét (lệch ≤ <paramref name="tolerance"/> mm).</summary>
        public static double OnLines(IReadOnlyList<Vector2> polygon, IReadOnlyList<Segment2> lines, double tolerance = 5)
        {
            if (polygon is null || polygon.Count < 3 || lines is null || lines.Count == 0)
            {
                return 0;
            }

            double total = 0, on = 0;
            foreach ((Vector2 point, double weight) in Samples(polygon))
            {
                total += weight;
                on += On(lines, point, tolerance) ? weight : 0;
            }

            return total > 0 ? on / total : 0;
        }

        /// <summary>
        /// Khúc biên không còn mặt tường của tool vẫn có nét CAD chạy đúng chỗ đó → tường vừa EXPLODE / đóng block thành nét của người dùng: phòng không đổi (diện tích, biên giữ nguyên). Tường bị xóa
        /// hay thu ngắn thì chỗ đó không còn nét nào. Chỉ hỏi khi biết có tường đã tách: lưng tủ kê sát tường cũ cũng là nét CAD nằm đúng biên.
        /// </summary>
        public static bool HeldByCad(IReadOnlyList<Vector2> stored, IReadOnlyList<Segment2> faces, IReadOnlyList<Segment2> cad, double tolerance = 1)
        {
            if (stored is null || stored.Count < 3 || cad is null || cad.Count == 0)
            {
                return false;
            }

            double bare = 0, held = 0;
            foreach ((Vector2 point, double weight) in Samples(stored))
            {
                if (!On(faces, point, tolerance))
                {
                    bare += weight;
                    held += On(cad, point, tolerance) ? weight : 0;
                }
            }

            return bare > 0 && held >= bare * 0.3; // ô cửa trên tường đã tách không có nét
        }

        /// <summary>
        /// Có cả một cạnh dài không nằm trên nét nào: biên đang nằm nhờ trên nét của phòng khác (chép riêng tên sang phòng bên cùng bề sâu), không phải cả phòng được chép sang.
        /// </summary>
        public static bool HasBareSide(IReadOnlyList<Vector2> polygon, IReadOnlyList<Segment2> lines, double tolerance = 5) =>
            Polyline2.Segments(polygon, true).Where(e => e.Length >= Step).Any(e => Enumerable.Range(0, 8).All(i => !On(lines, e.PointAt((i + 0.5) / 8), tolerance)));

        private static bool On(IReadOnlyList<Segment2> lines, Vector2 point, double tolerance) => lines.Any(l => l.DistanceTo(point) <= tolerance);

        /// <summary>Điểm đo rải đều trên chu vi + chiều dài nó đại diện.</summary>
        private static IEnumerable<(Vector2 Point, double Weight)> Samples(IReadOnlyList<Vector2> polygon)
        {
            List<Segment2> edges = Polyline2.Segments(polygon, true).Where(e => !e.IsDegenerate).ToList();
            double step = Math.Max(Step, edges.Sum(e => e.Length) / MaxSamples);
            foreach (Segment2 edge in edges)
            {
                int count = Math.Max(2, (int)Math.Ceiling(edge.Length / step));
                for (int i = 0; i < count; i++)
                {
                    yield return (edge.PointAt((i + 0.5) / count), edge.Length / count);
                }
            }
        }

        /// <summary>Biên dời theo tag nằm trên nét thật, biên cũ thì không còn (hoặc còn ít hơn hẳn) → cả phòng đã đi cùng tag.</summary>
        public static bool Whole(IReadOnlyList<Vector2> stored, IReadOnlyList<Vector2> carried, IReadOnlyList<Segment2> lines)
        {
            double after = OnLines(carried, lines);
            return after >= Enough && after > OnLines(stored, lines) + 0.1;
        }

        /// <summary>Biên đang có còn nằm trên nét thật.</summary>
        public static bool Stays(IReadOnlyList<Vector2> stored, IReadOnlyList<Segment2> lines) => OnLines(stored, lines) >= Enough;
    }
}
