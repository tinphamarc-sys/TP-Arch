using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Sections;

namespace TPArch.Core.Interior
{
    /// <summary>
    /// Khoảng trống để đứng đồ trên mặt cắt / mặt đứng: mặt sàn, đáy trần (nếu thấy), hai mặt tường, đồ và cửa đã có. Cùng kiểu dữ liệu với mặt bằng (<see cref="FurnitureScene"/>) nên luật hút, số đo ảo,
    /// dời bằng tay nắm dùng chung.
    /// </summary>
    public sealed class StandingRoom
    {
        internal StandingRoom(double floor, double? ceiling, double x0, double x1, IReadOnlyList<PlacedFurniture> things)
        {
            Floor = floor;
            Ceiling = ceiling;
            X0 = x0;
            X1 = x1;
            double top = ceiling ?? floor + FurnitureStanding.Reach;
            Vector2 a = new Vector2(x0, floor), b = new Vector2(x1, floor), c = new Vector2(x1, top), d = new Vector2(x0, top);
            var sides = new[] { new FurnitureFace(new Segment2(a, d), Vector2.UnitX, 1), new FurnitureFace(new Segment2(b, c), -Vector2.UnitX, 1) };
            Walls = new FurnitureScene(sides, null);
            Beside = new FurnitureScene(sides, things);
            var around = new List<FurnitureFace>(sides) { new FurnitureFace(Line, Vector2.UnitY, 1) };
            if (ceiling.HasValue)
            {
                around.Add(new FurnitureFace(new Segment2(d, c), -Vector2.UnitY, 1));
            }

            Scene = new FurnitureScene(around, things);
        }

        /// <summary>Cao độ mặt sàn (toạ độ bản vẽ).</summary>
        public double Floor { get; }

        public double? Ceiling { get; }

        public double X0 { get; }

        public double X1 { get; }

        public Segment2 Line => new Segment2(new Vector2(X0, Floor), new Vector2(X1, Floor));

        /// <summary>Sàn, trần, hai mặt tường, đồ, cửa: để đo số tới bốn phía và để hút khi dời.</summary>
        public FurnitureScene Scene { get; }

        /// <summary>Chỉ hai mặt tường.</summary>
        internal FurnitureScene Walls { get; }

        /// <summary>Hai mặt tường + đồ, cửa đứng cạnh (không có sàn, trần).</summary>
        internal FurnitureScene Beside { get; }
    }

    /// <summary>
    /// Đặt đồ thẳng lên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md mục 11): món đứng trên mặt sàn (hoặc đúng cách sàn), dừng sát tường, sát cửa, sát đồ bên cạnh; mặt bên quay lưng vào tường
    /// gần hơn. Không thấy sàn hoặc đang "Tự do" → giữa đáy món đúng con trỏ. Không bao giờ từ chối. Thuần — test <c>FurnitureStandingTests</c>.
    /// </summary>
    public static class FurnitureStanding
    {
        /// <summary>Phòng không thấy trần: hai mặt tường tính cao chừng này (mm).</summary>
        internal const double Reach = 9000;

        /// <summary>Dò mặt tường cách sàn chừng này (mm) — như len chân tường.</summary>
        private const double Probe = 30;

        /// <summary>Khoảng hẹp hơn chừng này (mm) là bề dày tường, không phải phòng.</summary>
        private const double Thick = 400;

        /// <summary>Nét ngang dài từ chừng này (mm) là sàn khi hình không vẽ tường hai bên.</summary>
        private const double LongFloor = 1500;

        private const double Same = 1;

        /// <summary>Dời món: hút về mặt sàn / cách sàn cũ rộng gấp chừng này lần tầm hút mép, nhưng không quá <see cref="LevelReach"/>.</summary>
        private const double LevelFactor = 4;

        private const double LevelReach = 300;

        /// <summary>Khung của một mặt món khi đứng trên sàn: <see cref="FurnitureBox.Base"/> là đường sẽ nằm trên mặt sàn.</summary>
        public static FurnitureBox Box(FurnitureBox face, double elevation) => new FurnitureBox(face.X0, face.Y0, face.X1, face.Y1, face.Y0 - elevation);

        /// <summary>
        /// Phòng quanh con trỏ. Trỏ vào bề dày tường → phòng ở phía gần hơn. Hình đang chọn (cắt / đứng) không khớp bản vẽ thì thử hình kia; không có tường hai bên thì lấy nét sàn dài ngay dưới con trỏ.
        /// </summary>
        /// <param name="items">Khung bao (toạ độ bản vẽ) của đồ đã có trên mặt cắt / mặt đứng.</param>
        /// <param name="slack">Con trỏ lấn xuống dưới mặt sàn chừng này (mm) vẫn tính là ở trong phòng.</param>
        public static StandingRoom? RoomAt(SectionScene scene, IEnumerable<IReadOnlyList<Vector2>>? items, Vector2 cursor, double slack, bool elevation)
        {
            if (scene is null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            if (!(BayAt(scene, cursor, slack, elevation, out bool? view) is SectionBay bay))
            {
                return null;
            }

            double? ceiling = null;
            if (view.HasValue)
            {
                var inside = new Vector2(Math.Min(Math.Max(cursor.X, bay.X0 + Same), bay.X1 - Same), Math.Max(cursor.Y, bay.Level + Probe));
                ceiling = SectionBays.Find(scene, inside, 1, Probe, slack, view.Value)?.Level;
            }

            return Room(scene, bay, ceiling > bay.Level + Thick ? ceiling : null, items);
        }

        /// <summary>Chỗ của món theo con trỏ.</summary>
        /// <param name="room">Phòng quanh con trỏ; null = đặt theo con trỏ.</param>
        /// <param name="face">Khung của mặt đang vẽ (đáy hình ở <see cref="FurnitureBox.Y0"/>).</param>
        /// <param name="flipped">Người dùng đang lật (F): mặt đứng lật trái ↔ phải, mặt bên quay lưng ra phía kia.</param>
        public static FurnitureSpot Solve(StandingRoom? room, FurnitureBox face, double elevation, FurnitureView view, bool flipped, Vector2 cursor, FurnitureSnapOptions? options)
        {
            options ??= new FurnitureSnapOptions();
            bool side = view == FurnitureView.Side, mirrored = flipped, pressed = false;
            double x = cursor.X;
            if (room != null && side)
            {
                bool right = room.X1 - x < x - room.X0;
                mirrored = right != flipped; // lưng món về phía tường gần hơn
                pressed = !flipped && (right ? room.X1 - x : x - room.X0) <= Math.Max(options.Reach, face.Width);
                x = !pressed ? x : right ? room.X1 - (face.Width / 2) : room.X0 + (face.Width / 2);
            }

            if (room is null || !options.SnapToWall)
            {
                return Free(face, mirrored, cursor, side);
            }

            var own = new FurnitureSnapOptions
            {
                Step = options.Step,
                FlushMagnet = options.FlushMagnet,
                CenterMagnet = options.CenterMagnet,
                AlignMagnet = pressed ? 0 : options.AlignMagnet,
                AxisMagnet = pressed ? 0 : options.AxisMagnet,
                Middle = side ? 0 : options.Middle,
                Mirrored = mirrored,
                Bottom = elevation,
                Top = elevation + face.Depth,
            };

            x = Math.Min(Math.Max(x, room.X0 + (2 * Same)), room.X1 - (2 * Same)); // trỏ vào tường: chỗ sát tường đó

            // Lưng áp tường nhìn từ bên hông: đồ đứng cùng bức tường nằm trước / sau nhau, không chắn nhau.
            FurnitureSpot spot = FurniturePlacement.OnFloor(pressed ? room.Walls : room.Beside, room.Line, Box(face, elevation), new Vector2(x, cursor.Y), own);
            spot.Sideways = side;
            return spot;
        }

        /// <summary>Đặt lại món đúng số vừa gõ: mép trái cách biên trái <paramref name="fromLower"/>. Không vừa → null.</summary>
        public static FurnitureSpot? AtClearance(FurnitureSpot reference, FurnitureBox face, double elevation, double fromLower)
        {
            if (reference is null)
            {
                throw new ArgumentNullException(nameof(reference));
            }

            return FurniturePlacement.AtClearance(reference, Box(face, elevation), new FurnitureSnapOptions { Mirrored = reference.Pose.Mirrored }, fromLower);
        }

        /// <summary>Phòng chứa một món đã đặt (theo bốn góc của nó).</summary>
        public static StandingRoom? RoomOf(SectionScene scene, IEnumerable<IReadOnlyList<Vector2>>? others, IReadOnlyList<Vector2> corners, bool elevation)
        {
            if (corners is null)
            {
                throw new ArgumentNullException(nameof(corners));
            }

            double y0 = corners.Min(p => p.Y), y1 = corners.Max(p => p.Y), slack = Math.Min(50, (y1 - y0) / 2);
            return RoomAt(scene, others, new Vector2(corners.Average(p => p.X), y0 + Math.Min(2 * Probe, (y1 - y0) / 2)), slack, elevation);
        }

        /// <summary>
        /// Đang dời một món: độ nhích đứng để đáy nó về mặt sàn của phòng đang rê tới, hoặc về đúng cách sàn cũ (mức nào gần hơn). Tay kéo ngang thường lệch lên xuống một chút nên tầm hút này rộng hơn
        /// hút mép; lệch nhiều hơn = muốn nâng / hạ thật → null, món theo con trỏ.
        /// </summary>
        /// <param name="corners">Bốn góc ở chỗ đang rê tới.</param>
        /// <param name="lift">Cách sàn của món lúc chưa dời.</param>
        /// <param name="reach">Tầm hút mép (mm); ≤ 0 = không hút. Đáy món sát mặt trên một món khác trong tầm này = đang đặt lên món đó → null.</param>
        public static double? KeepLevel(SectionScene scene, IEnumerable<IReadOnlyList<Vector2>>? others, IReadOnlyList<Vector2> corners, double lift, double reach, bool elevation)
        {
            if (corners is null)
            {
                throw new ArgumentNullException(nameof(corners));
            }

            double x0 = corners.Min(p => p.X), x1 = corners.Max(p => p.X), y0 = corners.Min(p => p.Y), y1 = corners.Max(p => p.Y);
            if (reach <= 0 || (others ?? Enumerable.Empty<IReadOnlyList<Vector2>>()).Any(o => o.Count > 2 && Math.Abs(o.Max(p => p.Y) - y0) <= reach
                && o.Max(p => p.X) > x0 + Same && o.Min(p => p.X) < x1 - Same))
            {
                return null;
            }

            // Phòng chứa khúc giữa của món: đáy đang lún dưới sàn vẫn ra đúng phòng, món treo sát trần không bị kéo lên tầng trên.
            if (!(BayAt(scene, new Vector2((x0 + x1) / 2, (y0 + y1) / 2), Math.Min(50, (y1 - y0) / 2), elevation, out _) is SectionBay bay))
            {
                return null;
            }

            double floor = bay.Level - y0, old = floor + Math.Max(0, lift), shift = Math.Abs(floor) <= Math.Abs(old) ? floor : old;
            return Math.Abs(shift) <= Math.Max(reach, Math.Min(LevelFactor * reach, LevelReach)) ? shift : (double?)null;
        }

        private static StandingRoom Room(SectionScene scene, SectionBay bay, double? ceiling, IEnumerable<IReadOnlyList<Vector2>>? items)
        {
            double floor = bay.Level, top = ceiling ?? floor + Reach;
            var things = new List<PlacedFurniture>();
            foreach (IReadOnlyList<Vector2> corners in items ?? Enumerable.Empty<IReadOnlyList<Vector2>>())
            {
                if (corners.Count < 3)
                {
                    continue;
                }

                double y0 = corners.Min(p => p.Y), y1 = corners.Max(p => p.Y);
                if (corners.Max(p => p.X) > bay.X0 + Same && corners.Min(p => p.X) < bay.X1 - Same && (y0 + y1) / 2 > floor && (y0 + y1) / 2 < top)
                {
                    things.Add(new PlacedFurniture(corners, Vector2.UnitX, y0 - floor, y1 - floor));
                }
            }

            foreach (SectionGap gap in bay.Gaps)
            {
                double height = Math.Min(SideTop(scene, gap.From, floor), SideTop(scene, gap.To, floor)) - floor; // cửa, tủ vẽ bằng nét: cao tới đầu má cửa, hông tủ
                double lid = floor + (height > Same ? height : top - floor);
                things.Add(new PlacedFurniture(
                    new[] { new Vector2(gap.From, floor), new Vector2(gap.To, floor), new Vector2(gap.To, lid), new Vector2(gap.From, lid) }, Vector2.UnitX, 0, Math.Max(0, height)));
            }

            return new StandingRoom(floor, ceiling, bay.X0, bay.X1, things);
        }

        private static double SideTop(SectionScene scene, double x, double floor) => scene.UprightsAt(floor + Probe).Where(h => Math.Abs(h.At - x) <= Same)
            .Select(h => Math.Max(h.Edge.Line.Start.Y, h.Edge.Line.End.Y)).DefaultIfEmpty(floor).Max();

        /// <summary>Lòng phòng quanh một điểm: hình đang chọn (cắt / đứng) → hình kia → nét sàn dài ngay bên dưới (<paramref name="view"/> = null: không thấy tường hai bên).</summary>
        private static SectionBay? BayAt(SectionScene scene, Vector2 cursor, double slack, bool elevation, out bool? view)
        {
            foreach (bool sheet in new[] { elevation, !elevation })
            {
                if (Between(scene, cursor, slack, sheet) is SectionBay bay)
                {
                    view = sheet;
                    return bay;
                }
            }

            view = null;
            return Ground(scene, cursor, slack);
        }

        private static SectionBay? Between(SectionScene scene, Vector2 cursor, double slack, bool elevation)
        {
            SectionBay? Find(double x) => SectionBays.Find(scene, new Vector2(x, cursor.Y), -1, Probe, slack, elevation);
            SectionBay? bay = Find(cursor.X);
            double row = Math.Max(cursor.Y, (bay?.Level ?? cursor.Y) + Probe);
            SectionGap? wall = elevation ? null : MoldingSpots.WallAt(scene, cursor.X, row) ?? DoorwayAt(scene, cursor.X, row)
                ?? (bay != null && bay.Width < Thick ? new SectionGap(bay.X0, bay.X1) : (SectionGap?)null);
            if (wall is SectionGap body)
            {
                double left = body.From - (2 * Same), right = body.To + (2 * Same);
                bool near = cursor.X - body.From <= body.To - cursor.X;
                bay = Wide(Find(near ? left : right)) ?? Wide(Find(near ? right : left));
            }

            return Wide(bay) ?? Wide(Find(cursor.X - (2 * Same))) ?? Wide(Find(cursor.X + (2 * Same))); // trỏ đúng ngay trên nét mặt tường: xét từng bên của nét
        }

        /// <summary>Ô cửa của tường bị cắt (hẹp như bề dày tường) đang chứa con trỏ; cửa nhìn thấy ở tường phía sau rộng hơn nên không tính.</summary>
        private static SectionGap? DoorwayAt(SectionScene scene, double x, double row)
        {
            foreach (IGrouping<int, SectionHit> hole in scene.UprightsAt(row).Where(h => SectionHoleKinds.Is(h.Edge.Kind)).GroupBy(h => h.Edge.Source))
            {
                var body = new SectionGap(hole.Min(h => h.At), hole.Max(h => h.At));
                if (body.To - body.From < Thick && x >= body.From - Same && x <= body.To + Same)
                {
                    return body;
                }
            }

            return null;
        }

        private static SectionBay? Wide(SectionBay? bay) => bay != null && bay.Width >= Thick ? bay : null;

        /// <summary>Hình chỉ vẽ sàn, không có tường hai bên: nét ngang dài gần nhất ngay dưới con trỏ, nối các khúc liền nhau.</summary>
        private static SectionBay? Ground(SectionScene scene, Vector2 cursor, double slack)
        {
            foreach (SectionHit hit in scene.FlatsAt(cursor.X).Where(h => IsFloor(h.Edge) && h.At <= cursor.Y + slack && h.At >= cursor.Y - Reach).OrderByDescending(h => h.At))
            {
                double x0 = Math.Min(hit.Edge.Line.Start.X, hit.Edge.Line.End.X), x1 = Math.Max(hit.Edge.Line.Start.X, hit.Edge.Line.End.X);
                for (bool grew = true; grew;)
                {
                    grew = false;
                    foreach (Segment2 line in scene.FlatsIn(x0 - (2 * Same), x1 + (2 * Same)).Where(e => IsFloor(e) && Math.Abs(e.Line.Start.Y - hit.At) <= Same).Select(e => e.Line).ToList())
                    {
                        double a = Math.Min(line.Start.X, line.End.X), b = Math.Max(line.Start.X, line.End.X);
                        grew |= a < x0 - Same || b > x1 + Same;
                        (x0, x1) = (Math.Min(x0, a), Math.Max(x1, b));
                    }
                }

                if (x1 - x0 >= LongFloor)
                {
                    return new SectionBay(hit.At, x0, x1, true, true);
                }
            }

            return null;
        }

        private static bool IsFloor(SectionEdge edge) => Math.Abs(edge.Line.Vector.Y) <= Math.Max(0.5, Math.Abs(edge.Line.Vector.X) * 0.001) && !SectionHoleKinds.Is(edge.Kind)
            && (edge.Facing >= 0 || edge.Kind.Length == 0);

        private static FurnitureSpot Free(FurnitureBox face, bool mirrored, Vector2 cursor, bool side)
        {
            double middle = (face.X0 + face.X1) / 2, half = face.Width / 2;
            return new FurnitureSpot
            {
                Pose = new FurniturePose(cursor - new Vector2(mirrored ? -middle : middle, face.Y0), 0, mirrored),
                Origin = cursor - new Vector2(half, 0),
                Along = Vector2.UnitX,
                Normal = Vector2.UnitY,
                Front = face.Depth,
                Sideways = side,
                Span = new Walls.OpeningSpot { Valid = true, Lower = 0, Start = 0, Center = half, End = face.Width, Upper = face.Width },
            };
        }
    }
}
