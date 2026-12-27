using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Sections
{
    /// <summary>
    /// Khoảng trống quanh con trỏ: trên mặt cắt là một phòng (mặt sàn hoặc đáy trần, hai mặt tường hoàn thiện), trên mặt đứng là một mảng tường. Chỗ để chỉ trần, len, đồ tự nằm vào.
    /// </summary>
    public sealed class SectionBay
    {
        public SectionBay(double level, double x0, double x1, bool openLeft = false, bool openRight = false, IReadOnlyList<SectionGap>? gaps = null)
        {
            Level = level;
            X0 = x0;
            X1 = x1;
            OpenLeft = openLeft;
            OpenRight = openRight;
            Gaps = gaps ?? Array.Empty<SectionGap>();
        }

        /// <summary>Cao độ mặt sàn / đáy trần (toạ độ bản vẽ).</summary>
        public double Level { get; }

        public double X0 { get; }

        public double X1 { get; }

        /// <summary>Đầu trái là ô cửa: đường cắt đi qua cửa, mặt tường chỉ còn thấy ở phía sau.</summary>
        public bool OpenLeft { get; }

        public bool OpenRight { get; }

        /// <summary>Khúc bị cửa, tủ chiếm ở ngay mặt sàn / trần, trái sang phải, không chồng nhau.</summary>
        public IReadOnlyList<SectionGap> Gaps { get; }

        public double Width => X1 - X0;
    }

    /// <summary>Một khúc ngang [From, To].</summary>
    public readonly struct SectionGap
    {
        public SectionGap(double from, double to)
        {
            From = Math.Min(from, to);
            To = Math.Max(from, to);
        }

        public double From { get; }

        public double To { get; }
    }

    /// <summary>
    /// Tìm khoảng trống từ nét đang có quanh con trỏ (spec docs/specs/ui/draw-any-view.md mục 10), đúng cả trên bản vẽ của đối tác chỉ có LINE. Cửa, tủ thấy ở tường phía sau không bị nhầm là phòng:
    /// nét ngang phải chạy gần hết khoảng giữa hai mặt tường mới là sàn / trần, nét đứng phải lên tới trần mới là mặt tường.
    /// </summary>
    public static class SectionBays
    {
        /// <summary>Sàn, trần cách con trỏ tới chừng này (mm): đủ cho không gian thông tầng.</summary>
        private const double ReachUp = 9000;

        /// <summary>Hai mặt tường cách con trỏ tới chừng này (mm).</summary>
        private const double ReachSide = 30000;

        /// <summary>Trần: phần phải có nét (trừ khe rèm, khe đèn, hộp máy lạnh).</summary>
        private const double CeilingCover = 0.6;

        /// <summary>Sàn: mặt bàn, giường thấy ở phía sau ngắn hơn chừng này.</summary>
        private const double FloorCover = 0.9;

        /// <summary>Nét đứng dài từ chừng này xuống khỏi mức đang xét là má cửa, hông tủ; ngắn hơn là bậc trần giật cấp.</summary>
        private const double Tall = 1500;

        /// <summary>Hình kín không rõ loại rộng từ chừng này có thể là lòng phòng vẽ bằng một polyline.</summary>
        private const double RoomWidth = 800;

        private const double Same = 1;

        /// <param name="way">+1 dò lên tìm đáy trần, −1 dò xuống tìm mặt sàn.</param>
        /// <param name="probe">Dò mặt tường ở cách mặt sàn / trần chừng này (mm) — trong bề cao của chỉ, len.</param>
        /// <param name="slack">Con trỏ lấn qua mặt sàn / trần chừng này (mm) vẫn tính là ở trong phòng.</param>
        /// <param name="elevation">Mặt đứng: con trỏ nằm TRÊN mảng tường, ô cửa là khúc hở của mảng đó.</param>
        public static SectionBay? Find(SectionScene scene, Vector2 cursor, int way, double probe, double slack, bool elevation)
        {
            if (scene is null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            return way < 0 ? Floor(scene, cursor, probe, slack, elevation) : Ceiling(scene, cursor, probe, slack, elevation);
        }

        /// <summary>Hai mặt tường quanh <paramref name="x"/> ngay ở cao độ này — chỗ đặt trần. Tấm đứng của trần không phải mặt tường; thiếu một bên → null.</summary>
        public static SectionBay? Faces(SectionScene scene, double x, double level, bool elevation) =>
            Between(scene ?? throw new ArgumentNullException(nameof(scene)), x, level, 0, elevation, h => h.Edge.Kind != SectionCeilingKinds.Ceiling);

        private static SectionBay? Ceiling(SectionScene scene, Vector2 cursor, double probe, double slack, bool elevation)
        {
            List<SectionHit> flats = Flats(scene, cursor, 1, slack, elevation);
            for (int i = 0; i < flats.Count; i++)
            {
                SectionHit flat = flats[i];
                if (!(Between(scene, cursor.X, flat.At, -probe, elevation, _ => true) is SectionBay bay) || !Fits(flat, 1, bay, elevation))
                {
                    continue;
                }

                bool touches = Math.Min(flat.Edge.Line.Start.X, flat.Edge.Line.End.X) <= bay.X0 + Same || Math.Max(flat.Edge.Line.Start.X, flat.Edge.Line.End.X) >= bay.X1 - Same;
                if (!touches && Covered(scene, flat.At, bay.X0, bay.X1) < CeilingCover * bay.Width)
                {
                    continue;
                }

                if (!elevation && SeenBehind(scene, bay, probe) && flats.Skip(i + 1).Any(f => Between(scene, cursor.X, f.At, -probe, false, _ => true) is SectionBay wider
                    && wider.X0 <= bay.X0 + Same && wider.X1 >= bay.X1 - Same && wider.Width > bay.Width + (2 * Same)))
                {
                    continue; // lòng cửa, tủ ở tường phía sau: phòng thật ở trên, rộng hơn
                }

                return bay;
            }

            return null;
        }

        private static SectionBay? Floor(SectionScene scene, Vector2 cursor, double probe, double slack, bool elevation)
        {
            double? top = Ceiling(scene, cursor, probe, slack, elevation)?.Level;
            HashSet<long> atTop = top is double level ? new HashSet<long>(scene.UprightsAt(level - probe).Where(h => IsUpright(h.Edge)).SelectMany(h => Near(h.At))) : new HashSet<long>();
            bool IsFace(SectionHit hit) => top is null || hit.Edge.Kind.Length > 0 || atTop.Contains((long)Math.Round(hit.At));
            foreach (SectionHit flat in Flats(scene, cursor, -1, slack, elevation))
            {
                if (Between(scene, cursor.X, flat.At, probe, elevation, IsFace) is SectionBay bay && Fits(flat, -1, bay, elevation)
                    && Covered(scene, flat.At, bay.X0, bay.X1) >= FloorCover * bay.Width)
                {
                    return new SectionBay(bay.Level, bay.X0, bay.X1, bay.OpenLeft, bay.OpenRight, Occupied(scene, bay, probe, top));
                }
            }

            return null;
        }

        /// <summary>Nét ngang có thể là sàn / trần ở cột con trỏ, gần trước.</summary>
        private static List<SectionHit> Flats(SectionScene scene, Vector2 cursor, int way, double slack, bool elevation) =>
            scene.FlatsAt(cursor.X).Where(h => IsLevel(h.Edge) && !SectionHoleKinds.Is(h.Edge.Kind) && (h.At - cursor.Y) * way >= -slack && (h.At - cursor.Y) * way <= ReachUp)
                .Where(h => elevation || h.Edge.Facing != way || h.Edge.Kind.Length == 0) // con trỏ đang ở trong lòng sàn, dầm
                .OrderBy(h => (h.At - cursor.Y) * way).ToList();

        /// <summary>Con trỏ ở trong một hình kín không rõ loại: hình đó phải đủ rộng để là lòng phòng.</summary>
        private static bool Fits(SectionHit flat, int way, SectionBay bay, bool elevation) => elevation || flat.Edge.Facing != way || bay.Width >= RoomWidth;

        /// <summary>Hai mặt tường quanh <paramref name="x"/> ở sát mức sàn / trần; thiếu một bên hoặc đang ở trong lòng một cấu kiện → null.</summary>
        private static SectionBay? Between(SectionScene scene, double x, double level, double probe, bool elevation, Func<SectionHit, bool> isFace)
        {
            List<SectionHit> hits = scene.UprightsAt(level + probe).Where(h => IsUpright(h.Edge) && Math.Abs(h.At - x) <= ReachSide).ToList();
            List<SectionHit> faces = hits.Where(h => !(elevation && SectionHoleKinds.Is(h.Edge.Kind)) && isFace(h)).ToList();
            List<SectionHit> left = faces.Where(h => h.At <= x).ToList(), right = faces.Where(h => h.At > x).ToList();
            if (left.Count == 0 || right.Count == 0)
            {
                return null;
            }

            double x0 = left.Max(h => h.At), x1 = right.Min(h => h.At);
            left.RemoveAll(h => h.At < x0 - Same);
            right.RemoveAll(h => h.At > x1 + Same);
            if (!elevation && left.Any(l => l.Edge.Kind.Length > 0 && l.Edge.Kind != SectionCeilingKinds.Ceiling && right.Any(r => r.Edge.Source == l.Edge.Source)))
            {
                return null; // trong lòng tường, cột, hay ngay trên ô cửa (phần giữa của trần giật cấp thì vẫn là chỗ trống)
            }

            return new SectionBay(level, x0, x1, left.All(h => SectionHoleKinds.Is(h.Edge.Kind)), right.All(h => SectionHoleKinds.Is(h.Edge.Kind)),
                hits.Where(h => SectionHoleKinds.Is(h.Edge.Kind)).GroupBy(h => h.Edge.Source).Where(g => g.Count() > 1)
                    .Select(g => new SectionGap(g.Min(h => h.At), g.Max(h => h.At))).Where(g => g.From >= x0 - Same && g.To <= x1 + Same).OrderBy(g => g.From).ToList());
        }

        /// <summary>Một bên của khoảng chỉ là má cửa, hông tủ thấy ở phía sau: nét rời cao (hoặc hình kín không rõ loại đang chứa con trỏ), không phải mặt tường.</summary>
        private static bool SeenBehind(SectionScene scene, SectionBay bay, double probe)
        {
            List<SectionHit> sides = scene.UprightsAt(bay.Level - probe).Where(h => IsUpright(h.Edge)).ToList();
            List<SectionHit> left = sides.Where(h => Math.Abs(h.At - bay.X0) <= Same).ToList(), right = sides.Where(h => Math.Abs(h.At - bay.X1) <= Same).ToList();
            return IsLoose(left, right) || IsLoose(right, left);

            bool IsLoose(List<SectionHit> side, List<SectionHit> other) => side.All(h => h.Edge.Kind.Length == 0
                && bay.Level - Math.Min(h.Edge.Line.Start.Y, h.Edge.Line.End.Y) >= Tall && (h.Edge.IsOpen || other.Any(o => o.Edge.Source == h.Edge.Source)));
        }

        /// <summary>
        /// Khúc mặt sàn có cửa, tủ, giường: giữa hai nét đứng liền nhau có một nét ngang thấp hơn trần đậy kín (đỉnh cửa, nóc tủ). Bậu cửa sổ, tủ treo ngắn hơn khúc trống nên không tính.
        /// </summary>
        private static List<SectionGap> Occupied(SectionScene scene, SectionBay bay, double probe, double? top)
        {
            List<double> stops = scene.UprightsAt(bay.Level + probe).Where(h => IsUpright(h.Edge) && h.At > bay.X0 + Same && h.At < bay.X1 - Same).Select(h => h.At)
                .Concat(new[] { bay.X0, bay.X1 }).OrderBy(x => x).ToList();
            var found = new List<SectionGap>(bay.Gaps);
            for (int i = 1; i < stops.Count; i++)
            {
                double a = stops[i - 1], b = stops[i];
                if (b - a <= Same || (a <= bay.X0 && b >= bay.X1))
                {
                    continue;
                }

                if (scene.Up((a + b) / 2, bay.Level + probe, Same, (top ?? bay.Level + ReachUp) - bay.Level - probe - (2 * Same), IsLevel) is SectionHit lid
                    && Covered(scene, lid.At, a, b) >= FloorCover * (b - a))
                {
                    found.Add(new SectionGap(a, b));
                }
            }

            var merged = new List<SectionGap>();
            foreach (SectionGap gap in found.OrderBy(g => g.From))
            {
                if (merged.Count > 0 && gap.From <= merged[merged.Count - 1].To + Same)
                {
                    merged[merged.Count - 1] = new SectionGap(merged[merged.Count - 1].From, Math.Max(merged[merged.Count - 1].To, gap.To));
                }
                else
                {
                    merged.Add(gap);
                }
            }

            return merged;
        }

        /// <summary>Tổng chiều dài nét ngang ở cao độ này trong khoảng [x0, x1] (nét chồng nhau tính một lần).</summary>
        private static double Covered(SectionScene scene, double level, double x0, double x1)
        {
            double sum = 0, reached = x0;
            foreach (Segment2 line in scene.FlatsIn(x0, x1).Where(e => IsLevel(e) && Math.Abs(e.Line.Start.Y - level) <= Same).Select(e => e.Line)
                .OrderBy(l => Math.Min(l.Start.X, l.End.X)))
            {
                double from = Math.Max(reached, Math.Min(line.Start.X, line.End.X)), to = Math.Min(x1, Math.Max(line.Start.X, line.End.X));
                if (to > from)
                {
                    sum += to - from;
                    reached = to;
                }
            }

            return sum;
        }

        private static bool IsLevel(SectionEdge edge) => Math.Abs(edge.Line.Vector.Y) <= Math.Max(0.5, Math.Abs(edge.Line.Vector.X) * 0.001);

        private static bool IsUpright(SectionEdge edge) => Math.Abs(edge.Line.Vector.X) <= Math.Max(0.5, Math.Abs(edge.Line.Vector.Y) * 0.01);

        private static IEnumerable<long> Near(double x)
        {
            long at = (long)Math.Round(x);
            yield return at - 1;
            yield return at;
            yield return at + 1;
        }
    }
}
