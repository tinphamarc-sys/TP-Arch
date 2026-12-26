using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Sections;

namespace TPArch.Core.Interior
{
    /// <summary>
    /// Chỗ của chỉ trần / len tại con trỏ trên mặt cắt, mặt đứng: cả dải giữa hai mặt tường (<see cref="Runs"/>, một lần bấm là xong) hoặc một góc (<see cref="Corner"/>, bấm rồi đi tiếp các góc gấp).
    /// </summary>
    public sealed class MoldingSpot
    {
        public MoldingSpot(Vector2 corner, bool flip)
        {
            Corner = corner;
            Flip = flip;
            Runs = Array.Empty<MoldingRun>();
        }

        public MoldingSpot(IReadOnlyList<MoldingRun> runs)
        {
            Runs = runs ?? throw new ArgumentNullException(nameof(runs));
            Corner = runs.Count > 0 ? new Vector2(runs[0].StartX, runs[0].OriginY) : Vector2.Zero;
        }

        /// <summary>Góc trần – tường / sàn – tường.</summary>
        public Vector2 Corner { get; }

        /// <summary>Biên dạng quay sang trái (góc nằm ở mặt tường bên phải phòng).</summary>
        public bool Flip { get; }

        public IReadOnlyList<MoldingRun> Runs { get; }

        public bool IsWhole => Runs.Count > 0;
    }

    /// <summary>
    /// Chỉ trần, len tự nằm vào góc trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md mục 10). Rê giữa phòng: cả dải từ mặt tường này sang mặt tường kia; rê sát tường: một góc, biên dạng tự
    /// quay vào phòng. Không thấy phòng quanh con trỏ → null, bên gọi đặt theo con trỏ như thường.
    /// </summary>
    public static class MoldingSpots
    {
        /// <summary>Dò mặt tường cách sàn / trần chừng này (mm), không quá nửa bề cao biên dạng.</summary>
        private const double Probe = 30;

        /// <summary>Điểm lệch dưới chừng này (mm) là đúng góc.</summary>
        private const double AtCorner = 1;

        /// <summary>Lớp hoàn thiện, khe hở dày tới chừng này (mm) tính là của tường.</summary>
        private const double Coat = 60;

        /// <summary>Hai nét đứng rời cách nhau dưới chừng này (mm) là bề dày một bức tường, không phải phòng (bản vẽ của đối tác chỉ có LINE).</summary>
        private const double Thick = 400;

        /// <param name="near">Con trỏ cách mặt tường chừng này (mm) là đang chỉ vào góc.</param>
        /// <param name="endA">Kiểu đầu ở phía trái (<see cref="MoldingEnds"/>) khi chạm tường.</param>
        /// <param name="endB">Kiểu đầu ở phía phải.</param>
        public static MoldingSpot? Find(SectionScene scene, Vector2 cursor, CeilingMolding molding, double near, bool elevation, int endA = MoldingEnds.Cut, int endB = MoldingEnds.Cut)
        {
            if (molding is null)
            {
                throw new ArgumentNullException(nameof(molding));
            }

            SectionBay? bay = Bay(scene, cursor, molding, near, elevation);
            if (!elevation)
            {
                SectionGap? wall = WallAt(scene, cursor.X, cursor.Y) ?? (bay != null && bay.Width < Thick ? new SectionGap(bay.X0, bay.X1) : (SectionGap?)null);
                if (wall is SectionGap body && Beside(scene, body, cursor, molding) is MoldingSpot beside)
                {
                    return beside; // trỏ vào bề dày tường: góc phòng ở mặt gần nhất
                }
            }

            // Trỏ đúng ngay trên nét mặt tường: xét từng bên của nét.
            bay ??= Bay(scene, new Vector2(cursor.X - (2 * AtCorner), cursor.Y), molding, near, elevation) ?? Bay(scene, new Vector2(cursor.X + (2 * AtCorner), cursor.Y), molding, near, elevation);
            if (bay is null || bay.Width < molding.Width)
            {
                return null;
            }

            double corner = Math.Min(near, bay.Width / 4);
            if (cursor.X - bay.X0 <= corner)
            {
                return new MoldingSpot(new Vector2(bay.X0, bay.Level), false);
            }

            if (bay.X1 - cursor.X <= corner)
            {
                return new MoldingSpot(new Vector2(bay.X1, bay.Level), true);
            }

            List<MoldingRun> runs = Runs(bay, molding, endA, endB);
            return runs.Count == 0 ? null : new MoldingSpot(runs);
        }

        /// <summary>
        /// Điểm người dùng bắt vào nét hoặc gõ số: giữ đúng chỗ đó, chỉ chọn giúp phía quay vào phòng. true = quay sang trái; null = không phải góc của phòng nào.
        /// </summary>
        public static bool? SideAt(SectionScene scene, Vector2 at, CeilingMolding molding, bool elevation)
        {
            if (molding is null)
            {
                throw new ArgumentNullException(nameof(molding));
            }

            foreach (int side in new[] { 1, -1 })
            {
                var inside = new Vector2(at.X + (side * AtCorner * 2), at.Y + (molding.Away * AtCorner * 2));
                if (Bay(scene, inside, molding, 0, elevation) is SectionBay bay && bay.Width >= molding.Width
                    && Math.Abs(bay.Level - at.Y) <= AtCorner && Math.Abs((side > 0 ? bay.X0 : bay.X1) - at.X) <= AtCorner)
                {
                    return side < 0;
                }
            }

            return null;
        }

        /// <summary>
        /// Điểm bắt (OSNAP) có nói đúng MỘT chỗ không: đầu nét, giao nét, tâm… thì giữ đúng chỗ đó. Bắt giữa chừng một nét (gần nhất, vuông góc, giữa) hay trúng nét trong lòng tường chỉ nói "tường này"
        /// → coi như rê tự do, chỉ / len tự nằm vào mặt hoàn thiện.
        /// </summary>
        public static bool IsPlace(SectionScene scene, Vector2 at, bool elevation)
        {
            if (scene is null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            if (!elevation && (WallAt(scene, at.X, at.Y - (2 * AtCorner)) ?? WallAt(scene, at.X, at.Y + (2 * AtCorner))) != null)
            {
                return false;
            }

            List<SectionEdge> uprights = scene.UprightsAt(at.Y).Where(h => Math.Abs(h.At - at.X) <= AtCorner).Select(h => h.Edge).ToList(),
                flats = scene.FlatsAt(at.X).Where(h => Math.Abs(h.At - at.Y) <= AtCorner).Select(h => h.Edge).ToList();
            bool crossing = uprights.Count > 0 && flats.Count > 0, alone = uprights.Count + flats.Count == 0; // giao hai nét; tâm cung, điểm chèn… không nằm trên nét thẳng nào
            return crossing || alone
                || uprights.Concat(flats).Any(e => e.Line.Start.DistanceTo(at) <= AtCorner || e.Line.End.DistanceTo(at) <= AtCorner);
        }

        /// <summary>
        /// Mặt tường, góc gấp gần <paramref name="x"/> nhất ở ngay cao độ chỉ / len; trúng nét lõi, nét vữa hay bề dày tường → mặt hoàn thiện ở phía dải đang tới. Không có trong tầm → null.
        /// </summary>
        /// <param name="from">Điểm bấm trước (dải đi từ đây tới <paramref name="x"/>).</param>
        public static double? FaceNear(SectionScene scene, double from, double x, double level, CeilingMolding molding, double near, bool elevation)
        {
            if (scene is null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            if (molding is null)
            {
                throw new ArgumentNullException(nameof(molding));
            }

            double row = level + (molding.Away * ProbeOf(molding));
            List<double> faces = scene.UprightsAt(row).Select(h => h.At).Where(at => Math.Abs(at - x) <= Math.Max(near, AtCorner)).OrderBy(at => Math.Abs(at - x)).ToList();
            double? nearest = faces.Count > 0 ? faces[0] : (double?)null;
            return !elevation && (WallAt(scene, x, row) ?? (nearest is double line ? WallAt(scene, line, row) : null)) is SectionGap wall ? (from <= x ? wall.From : wall.To) : nearest;
        }

        /// <summary>Tường, cột đang chứa <paramref name="x"/> ở hàng <paramref name="row"/>, kể cả các lớp hoàn thiện hai bên; không nằm trong cấu kiện nào → null.</summary>
        public static SectionGap? WallAt(SectionScene scene, double x, double row)
        {
            if (scene is null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            List<SectionHit> hits = scene.UprightsAt(row).Where(h => Math.Abs(h.Edge.Line.Vector.X) <= Math.Abs(h.Edge.Line.Vector.Y) * 0.01).OrderBy(h => h.At).ToList();
            foreach (IGrouping<int, SectionHit> solid in hits.Where(h => !h.Edge.IsOpen && IsUprightPart(h.Edge.Kind)).GroupBy(h => h.Edge.Source))
            {
                double[] sides = solid.Select(h => h.At).ToArray();
                for (int i = 1; i < sides.Length; i += 2)
                {
                    double x0 = sides[i - 1], x1 = sides[i];
                    foreach (double at in hits.Select(h => h.At).Reverse().Where(at => at < sides[i - 1] && at > sides[i - 1] - (Coat * 3)))
                    {
                        x0 = x0 - at <= Coat ? at : x0;
                    }

                    foreach (double at in hits.Select(h => h.At).Where(at => at > sides[i] && at < sides[i] + (Coat * 3)))
                    {
                        x1 = at - x1 <= Coat ? at : x1;
                    }

                    if (x >= x0 - AtCorner && x <= x1 + AtCorner)
                    {
                        return new SectionGap(x0, x1);
                    }
                }
            }

            return null;
        }

        private static bool IsUprightPart(string kind) => kind == SolidKinds.Wall || kind == SolidKinds.Column || kind == SolidKinds.Beam;

        private static double ProbeOf(CeilingMolding molding) => Math.Min(Probe, molding.Height / 2);

        private static SectionBay? Bay(SectionScene scene, Vector2 at, CeilingMolding molding, double slack, bool elevation) =>
            SectionBays.Find(scene, at, -molding.Away, ProbeOf(molding), slack, elevation);

        /// <summary>Góc phòng ở mặt gần con trỏ nhất của một bức tường; mặt đó không giáp phòng nào thì lấy mặt kia.</summary>
        private static MoldingSpot? Beside(SectionScene scene, SectionGap wall, Vector2 cursor, CeilingMolding molding)
        {
            int first = cursor.X - wall.From <= wall.To - cursor.X ? -1 : 1;
            foreach (int side in new[] { first, -first })
            {
                double face = side < 0 ? wall.From : wall.To;
                if (Bay(scene, new Vector2(face + (side * 2 * AtCorner), cursor.Y), molding, 2 * AtCorner, false) is SectionBay bay && bay.Width >= Math.Max(molding.Width, Thick)
                    && Math.Abs((side < 0 ? bay.X1 : bay.X0) - face) <= AtCorner)
                {
                    return new MoldingSpot(new Vector2(face, bay.Level), side < 0);
                }
            }

            return null;
        }

        /// <summary>Cả khoảng trống: dừng ở má cửa, hông tủ (len gạt Liền thì chạy suốt), mỗi khúc một dải.</summary>
        public static List<MoldingRun> Runs(SectionBay bay, CeilingMolding molding, int endA, int endB)
        {
            var runs = new List<MoldingRun>();
            double from = bay.X0;
            int start = bay.OpenLeft ? MoldingEnds.Seen : endA;
            foreach (SectionGap gap in molding.Continuous ? Array.Empty<SectionGap>() : bay.Gaps)
            {
                Add(from, gap.From, start, MoldingEnds.Open);
                from = Math.Max(from, gap.To);
                start = MoldingEnds.Open;
            }

            Add(from, bay.X1, start, bay.OpenRight ? MoldingEnds.Seen : endB);
            return runs;

            void Add(double x0, double x1, int a, int b)
            {
                if (x1 - x0 >= molding.Width && MoldingRunRules.FromClicks(new[] { new Vector2(x0, bay.Level), new Vector2(x1, bay.Level) }, null, a, b) is MoldingRun run)
                {
                    runs.Add(run);
                }
            }
        }
    }
}
