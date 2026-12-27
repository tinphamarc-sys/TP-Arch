using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Palette;
using TPArch.Core.Project;

namespace TPArch.Core.Sections
{
    /// <summary>Cách bấm của một công cụ.</summary>
    public enum SectionGesture
    {
        /// <summary>Bấm nhiều điểm như PLINE (sàn).</summary>
        Path,

        /// <summary>Một lần bấm đặt một món (dầm cắt, cột, tường cắt, cửa, hốc).</summary>
        Place,

        /// <summary>Bấm hai đầu (dầm nhìn dọc, tường mặt đứng).</summary>
        Run,
    }

    /// <summary>Số trên dim tạm: mã, hai đầu, giá trị, hướng đặt chữ ra ngoài.</summary>
    public sealed class SectionDim
    {
        public const string Left = "left";
        public const string Right = "right";
        public const string Height = "height";
        public const string Length = "length";

        /// <summary>Đáy ô cửa / hốc cao hơn sàn.</summary>
        public const string Sill = "sill";

        public SectionDim(string key, Vector2 a, Vector2 b, Vector2 outward)
        {
            Key = key;
            A = a;
            B = b;
            Outward = outward;
        }

        public string Key { get; }

        public Vector2 A { get; }

        public Vector2 B { get; }

        /// <summary>Hướng (đơn vị) từ hình ra phía dim.</summary>
        public Vector2 Outward { get; }

        public double Value => A.DistanceTo(B);
    }

    /// <summary>Hình tính được tại con trỏ.</summary>
    public sealed class SectionDraft
    {
        public List<Vector2> Outline { get; set; } = new List<Vector2>();

        /// <summary>Lớp phụ (mặt, vòng kín).</summary>
        public List<(string Side, List<Vector2> Points)> Layers { get; } = new List<(string, List<Vector2>)>();

        public List<SectionDim> Dims { get; } = new List<SectionDim>();

        /// <summary>Phần cao dầm nằm trong sàn.</summary>
        public double Cover { get; set; }

        /// <summary>Đã chạm mặt sàn / đáy dầm, đáy sàn có thật trên bản vẽ.</summary>
        public bool OnFloor { get; set; }

        public bool UnderCeiling { get; set; }

        /// <summary>Đối tượng kết cấu hình đang chạm (tường xếp dưới chúng).</summary>
        public List<int> Touches { get; } = new List<int>();

        /// <summary>Dữ liệu đã theo chỗ con trỏ — cửa, hốc: bề dày tường, chỗ khoét, cao đáy thật; trần: các khoảng, cao trần, sàn trên. Loại khác null.</summary>
        public SectionPart? Fitted { get; set; }

        /// <summary>Nét đi theo sẽ vẽ — cửa, hốc: khung, kính, lanh tô, vữa bọc; trần: khung xương, đèn.</summary>
        public List<SectionBit> Bits { get; } = new List<SectionBit>();

        /// <summary>Trần: đang thêm vào trần này (<see cref="SectionScene.Ceilings"/>) thay vì vẽ trần mới; null = món mới.</summary>
        public int? Target { get; set; }

        /// <summary>Trần: riêng cái khe đang rê (hai mép nhìn thấy) — thứ được dóng thẳng hàng, canh giữa; null = cả hình.</summary>
        public (Vector2 From, Vector2 To)? Piece { get; set; }

        /// <summary>Cửa, hốc, trần: mặt sàn / chân tường đang tính cao; null = không có gì ở dưới.</summary>
        public double? Floor { get; set; }

        /// <summary>Cửa, hốc: nằm trên một tường cắt (bề ngang theo tường, không theo con trỏ).</summary>
        public bool InWall { get; set; }

        /// <summary>Cửa, hốc: chỗ quen (theo cao đáy) đã có ô khác, hoặc không có sàn → đáy đi theo con trỏ.</summary>
        public bool Loose { get; set; }
    }

    /// <summary>Lựa chọn lúc vẽ (nhớ trên máy).</summary>
    public sealed class SectionDrawOptions
    {
        /// <summary>Cao tường / cột khi phía trên không có gì để chạm.</summary>
        public double DefaultHeight { get; set; } = 3600;

        /// <summary>Cao gõ tay: đứng trên sàn, cao đúng số này; 0 = tự chạm sàn trên.</summary>
        public double FixedHeight { get; set; }

        /// <summary>Cửa, hốc trên mặt cắt: con trỏ cách tường chừng này (mm) vẫn là đang chỉ vào tường.</summary>
        public double Grab { get; set; }

        /// <summary>Cửa trên mặt cắt khi chưa có tường ở đó: bề dày tường hoàn thiện (kiểu tường đang dùng).</summary>
        public double WallDepth { get; set; } = 230;

        /// <summary>Hốc: miệng ở phía kia của con trỏ. Cửa: phía mở ở phía kia của con trỏ (mặt cắt), lật trái phải (mặt đứng).</summary>
        public bool Flip { get; set; }

        /// <summary>Đang vẽ trên mặt đứng: con trỏ nằm TRÊN mảng tường (trần không tự biết vì hai hình vẽ như nhau).</summary>
        public bool Elevation { get; set; }
    }

    /// <summary>
    /// Hình cấu kiện tại con trỏ trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md). Thuần, test <c>SectionPlacerTests</c>:
    /// <list type="bullet">
    /// <item>Tường, cột: MỘT lần bấm là đầy từ mặt sàn tới đáy dầm / đáy sàn trên; không có gì để chạm thì cao theo số gần nhất.</item>
    /// <item>Dầm: MỘT lần bấm, treo dưới sàn, mặt trên bằng mặt sàn; không có sàn thì mặt trên ở điểm bấm.</item>
    /// <item>Sàn: bấm theo mặt trên như PLINE, bề dày xuống dưới.</item>
    /// <item>Cửa, hốc: MỘT lần bấm vào tường, bề ngang theo tường, đáy theo cao đáy của kiểu; chỗ đó đã có cửa thì đáy theo con trỏ.</item>
    /// <item>Trần: MỘT lần bấm trong phòng (<see cref="SectionCeilingPlacer"/>).</item>
    /// </list>
    /// </summary>
    public static class SectionPlacer
    {
        /// <summary>Xa hơn số này thì không coi là sàn / trần của chỗ đang vẽ.</summary>
        public const double Reach = 12000;

        /// <summary>Trần thấp hơn số này tính từ sàn thì bỏ qua (nét hoàn thiện, len).</summary>
        public const double MinRoom = 300;

        /// <summary>Nét thường (không phải cấu kiện của tool) chỉ được coi là sàn / trần trong tầm một tầng — khỏi bắt nhầm khung tên, đường dim.</summary>
        public const double PlainReach = 6000;

        private const double MinSlab = 50;
        private const double MaxSlab = SectionShapes.MaxSlab;
        private const double SlabReach = 3000;
        private const double SlabNearTop = 150;
        private const double GapReach = 20000;

        public static SectionGesture GestureOf(SectionPart part)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            return part.IsSlab ? SectionGesture.Path : part.IsRun ? SectionGesture.Run : SectionGesture.Place;
        }

        /// <summary>Cấu kiện ghi xuống bản vẽ từ hình vừa tính: cao thật của tường / cột, phần dầm nằm trong sàn.</summary>
        public static SectionPart Finish(SectionPart part, SectionDraft draft)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (draft is null)
            {
                throw new ArgumentNullException(nameof(draft));
            }

            SectionPart result = (draft.Fitted ?? part).Clone();
            result.Id = string.Empty;
            result.Cover = draft.Cover;
            if (result.IsWall || result.IsColumn)
            {
                result.Height = draft.Outline.Max(p => p.Y) - draft.Outline.Min(p => p.Y);
            }

            return result;
        }

        /// <summary>
        /// Tường / cột ĐANG CÓ chạm lại sàn dưới – dầm / sàn trên (sàn vừa đổi chỗ, dầm vừa đổi cao). Đã xoay, hình tự do, không có gì để chạm → null.
        /// </summary>
        public static SectionDraft? Retouch(SectionPart part, IReadOnlyList<Vector2> outline, SectionScene scene)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (scene is null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            if ((!part.IsWall && !part.IsColumn) || !SectionShapes.IsRect(outline) || Math.Abs(outline[1].Y - outline[0].Y) > SectionShapes.Tol)
            {
                return null;
            }

            double x0 = outline.Min(p => p.X), x1 = outline.Max(p => p.X), y0 = outline.Min(p => p.Y), height = outline.Max(p => p.Y) - y0;
            SectionDraft? draft = Upright(part, new SectionDrawOptions { DefaultHeight = height }, x0, x1, y0 + Math.Min(300, height / 4), scene);
            return draft != null && (draft.OnFloor || draft.UnderCeiling) ? draft : null;
        }

        /// <summary>
        /// Đầu kia của dầm nhìn dọc / mảng tường: chỉ lấy phương ngang. Người dùng GÕ một chiều dài khi con trỏ đang chếch thì AutoCAD trả điểm chếch cách đúng số đó → vẫn vẽ đúng chiều dài đã gõ.
        /// </summary>
        public static Vector2 RunEnd(Vector2 from, Vector2 point, bool typed)
        {
            double along = point.X - from.X, distance = from.DistanceTo(point);
            double length = typed && !SectionSteering.IsRound(along, 1) && SectionSteering.IsRound(distance, 1) ? distance * (along < 0 ? -1 : 1) : along;
            return new Vector2(from.X + length, from.Y);
        }

        /// <param name="clicks">Các điểm đã bấm của hình đang vẽ (đặt một lần bấm: rỗng).</param>
        /// <returns>null khi chưa đủ điểm.</returns>
        public static SectionDraft? Build(SectionPart part, SectionDrawOptions options, IReadOnlyList<Vector2> clicks, Vector2 cursor, SectionScene scene)
        {
            if (scene is null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            options ??= new SectionDrawOptions();
            clicks ??= Array.Empty<Vector2>();
            SectionDraft? draft;
            switch (GestureOf(part))
            {
                case SectionGesture.Path:
                    draft = Slab(part, clicks, cursor);
                    break;
                case SectionGesture.Run:
                    draft = clicks.Count == 0 ? null : part.IsBeam ? Beam(part, clicks[0], cursor.X, scene) : Upright(part, options, clicks[0].X, cursor.X, clicks[0].Y, scene);
                    break;
                case SectionGesture.Place when part.IsHole:
                    draft = Hole(part, options, cursor, scene);
                    break;
                case SectionGesture.Place when part.IsCeiling:
                    return SectionCeilingPlacer.Build(part, options, clicks, cursor, scene);
                default:
                    (double x0, double x1) = Span(cursor.X, part.Width, part.Align);
                    draft = part.IsBeam ? Beam(part, new Vector2(x0, cursor.Y), x1, scene) : Upright(part, options, x0, x1, cursor.Y, scene);
                    break;
            }

            if (draft is null || draft.Outline.Count < 3)
            {
                return null;
            }

            foreach (SectionLayer layer in part.Layers)
            {
                if (SectionShapes.Layer(part.Kind, draft.Outline, layer.Side, layer.Thickness) is List<Vector2> points)
                {
                    draft.Layers.Add((layer.Side, points));
                }
            }

            if (GestureOf(part) == SectionGesture.Place && !draft.InWall)
            {
                Gaps(part, draft, cursor, scene);
            }

            return draft;
        }

        /// <summary>
        /// Gõ số trên dim tạm: khoảng trống hai bên → con trỏ mới để đặt ngay; dài → điểm cuối. Dim cao không đổi con trỏ (đổi <see cref="SectionDrawOptions.FixedHeight"/>).
        /// </summary>
        public static Vector2? CursorFor(SectionPart part, SectionDraft? draft, string key, double value, Vector2 cursor, IReadOnlyList<Vector2> clicks)
        {
            SectionDim? dim = draft?.Dims.FirstOrDefault(d => d.Key == key);
            if (dim is null || value < 0)
            {
                return null;
            }

            cursor = draft!.Piece is (Vector2 a, Vector2 b) ? new Vector2((a.X + b.X) / 2, cursor.Y) : cursor; // khe trần bị chặn ở mép tường: tính từ chỗ khe đang nằm, không phải từ con trỏ
            switch (key)
            {
                case SectionDim.Left:
                    return new Vector2(cursor.X + value - dim.Value, cursor.Y);
                case SectionDim.Right:
                    return new Vector2(cursor.X - value + dim.Value, cursor.Y);
                case SectionDim.Length when clicks != null && clicks.Count > 0 && value > 0:
                    Vector2 from = clicks[clicks.Count - 1];
                    Vector2 way = GestureOf(part) == SectionGesture.Run || part.IsCeiling ? new Vector2(cursor.X - from.X, 0) : cursor - from;
                    return way.Length < Tolerance.Length ? (Vector2?)null : from + (way.Normalized() * value);
                default:
                    return null;
            }
        }

        /// <summary>Bề rộng quanh điểm bấm theo cách canh.</summary>
        public static (double X0, double X1) Span(double x, double width, int align) =>
            align < 0 ? (x, x + width) : align > 0 ? (x - width, x) : (x - (width / 2), x + (width / 2));

        /// <summary>
        /// Vẽ sàn (dầm) SAU dầm / cột / tường: món có đỉnh nằm trong bề dày của <paramref name="solid"/> thì hạ đỉnh xuống đáy nó (sàn vẽ phần đó — như hình triển khai). Trả
        /// về hình mới + phần đã nhường; không chạm, chỉ chạm một phần bề rộng, đã xoay → null (để yên).
        /// </summary>
        public static (List<Vector2> Outline, double Cover)? TrimUnder(IReadOnlyList<Vector2> rect, IReadOnlyList<Vector2> solid)
        {
            if ((!SectionShapes.IsRect(rect) && !SectionShapes.IsNotched(rect)) || solid is null || solid.Count < 4 || Math.Abs(rect[1].Y - rect[0].Y) > SectionShapes.Tol)
            {
                return null;
            }

            double x0 = rect.Min(p => p.X), x1 = rect.Max(p => p.X), y0 = rect.Min(p => p.Y), y1 = rect.Max(p => p.Y);
            var scene = new SectionScene();
            scene.AddShape(solid, true, SolidKinds.Slab);
            double inset = Math.Min(1, (x1 - x0) / 10), down = double.MaxValue;
            foreach (double x in new[] { (x0 + x1) / 2, x0 + inset, x1 - inset })
            {
                SectionHit? under = scene.Up(x, y0, 10, Reach, e => e.Facing < 0);
                SectionHit? over = under is null ? null : scene.Up(x, under.Value.At, 1, Reach, e => e.Facing > 0);
                if (under is null || over is null || y1 <= under.Value.At + SectionShapes.Tol || y1 > over.Value.At + SectionShapes.Tol)
                {
                    return null;
                }

                down = Math.Min(down, y1 - under.Value.At); // đáy dốc: tới chỗ cao nhất, phần thừa nằm dưới bê tông
            }

            double next = rect.Where(p => p.Y < y1 - SectionShapes.Tol).Max(p => p.Y);
            return y1 - down > next + 1 ? (rect.Select(p => p.Y > next + SectionShapes.Tol ? new Vector2(p.X, p.Y - down) : p).ToList(), down) : ((List<Vector2>, double)?)null;
        }

        private static SectionDraft? Slab(SectionPart part, IReadOnlyList<Vector2> clicks, Vector2 cursor)
        {
            if (clicks.Count == 0)
            {
                return null;
            }

            List<Vector2>? outline = SectionShapes.Band(clicks.Concat(new[] { cursor }).ToList(), part.Width, onTop: part.Align <= 0);
            if (outline is null)
            {
                return null;
            }

            var draft = new SectionDraft { Outline = outline };
            Vector2 last = clicks[clicks.Count - 1];
            if (!last.IsEqualTo(cursor, 1))
            {
                draft.Dims.Add(new SectionDim(SectionDim.Length, last, cursor, Above((cursor - last).Normalized())));
            }

            return draft;
        }

        /// <summary>Dầm từ x của <paramref name="start"/> tới <paramref name="x1"/>: treo dưới sàn gần nhất, không có sàn thì mặt trên ở cao độ bấm.</summary>
        private static SectionDraft? Beam(SectionPart part, Vector2 start, double x1, SectionScene scene)
        {
            double x0 = start.X;
            if (Math.Abs(x1 - x0) < 1 || !(part.Height > 0))
            {
                return null;
            }

            var draft = new SectionDraft();
            double middle = (x0 + x1) / 2, top = start.Y;
            (double Top, double Bottom, int Source)? slab = SlabNear(scene, middle, start.Y)
                ?? SlabNear(scene, x0 + (Math.Sign(x1 - x0) * 5), start.Y) ?? SlabNear(scene, x1 - (Math.Sign(x1 - x0) * 5), start.Y);
            if (slab is (double slabTop, double slabBottom, int source))
            {
                top = slabTop;
                draft.UnderCeiling = true;
                if (part.Height > slabTop - slabBottom + 1)
                {
                    draft.Cover = slabTop - slabBottom; // dầm mỏng hơn sàn: vẽ đủ cao, không trừ
                }

                if (source > 0)
                {
                    draft.Touches.Add(source);
                }
            }

            draft.Outline = SectionShapes.Rect(x0, x1, top - part.Height, top - draft.Cover);
            if (part.Along)
            {
                draft.Dims.Add(new SectionDim(SectionDim.Length, new Vector2(x0, top - part.Height), new Vector2(x1, top - part.Height), new Vector2(0, -1)));
            }

            return draft;
        }

        /// <summary>Tường / cột: đầy từ sàn tới đáy dầm (sàn).</summary>
        private static SectionDraft? Upright(SectionPart part, SectionDrawOptions options, double x0, double x1, double y, SectionScene scene)
        {
            if (Math.Abs(x1 - x0) < 1)
            {
                return null;
            }

            var draft = new SectionDraft();
            (SectionHit? floor, SectionHit? ceiling) = Room(scene, x0, x1, y);
            double bottom, top;
            if (options.FixedHeight > 0)
            {
                bottom = floor?.At ?? (ceiling != null ? ceiling.Value.At - options.FixedHeight : y);
                top = bottom + options.FixedHeight;
                ceiling = ceiling != null && Math.Abs(ceiling.Value.At - top) < 1 ? ceiling : null;
            }
            else
            {
                double height = options.DefaultHeight > 0 ? options.DefaultHeight : 3600;
                bottom = floor?.At ?? (ceiling != null ? ceiling.Value.At - height : y);
                top = ceiling?.At ?? (bottom + height);
            }

            draft.OnFloor = floor != null;
            draft.UnderCeiling = ceiling != null;
            foreach (SectionHit? hit in new[] { floor, ceiling })
            {
                if (hit != null && hit.Value.Edge.IsStructure)
                {
                    draft.Touches.Add(hit.Value.Edge.Source);
                }
            }

            draft.Outline = SectionShapes.Rect(x0, x1, bottom, top);
            double right = Math.Max(x0, x1);
            draft.Dims.Add(new SectionDim(SectionDim.Height, new Vector2(right, bottom), new Vector2(right, top), new Vector2(1, 0)));
            if (GestureOf(part) == SectionGesture.Run)
            {
                draft.Dims.Insert(0, new SectionDim(SectionDim.Length, new Vector2(x0, bottom), new Vector2(x1, bottom), new Vector2(0, -1)));
            }

            return draft;
        }

        /// <summary>
        /// Cửa, hốc. Mặt cắt: con trỏ chỉ vào tường nào thì ô nằm gọn trong tường đó, chỉ còn chọn cao. Không có tường → ô đứng riêng, vẽ tường qua sau thì tường tự hở. Đè lên ô đang có → null.
        /// </summary>
        private static SectionDraft? Hole(SectionPart part, SectionDrawOptions options, Vector2 cursor, SectionScene scene)
        {
            SectionHole hole = part.Hole ?? new SectionHole();
            if (!(part.Height > 0) || (!part.IsCut && !(part.Width > 0)) || (part.IsNiche && part.IsCut && !(hole.Depth > 0)))
            {
                return null;
            }

            var draft = new SectionDraft();
            SectionColumn? column = part.IsCut ? scene.Walls.ColumnAt(cursor, Math.Max(0, options.Grab)) : null;
            double x0, x1; // x0 = miệng hốc, phía cửa mở
            IEnumerable<(double Y0, double Y1)> taken;
            if (column != null)
            {
                bool right = cursor.X > (column.X0 + column.X1) / 2 != options.Flip;
                (x0, x1) = right ? (column.Face1, column.Face0) : (column.Face0, column.Face1);
                x1 = !part.IsNiche ? x1 : right ? x0 - hole.Depth : x0 + hole.Depth;
                taken = column.Taken;
                draft.InWall = true;
                draft.Floor = FloorOf(part, column, column.X0, column.X1, cursor.Y, scene);
            }
            else
            {
                if (!part.IsCut)
                {
                    (x0, x1) = Span(cursor.X, part.Width, part.Align);
                    (x0, x1) = part.IsOpening && options.Flip ? (x1, x0) : (x0, x1);
                }
                else if (part.IsNiche)
                {
                    (x0, x1) = (cursor.X, cursor.X + (options.Flip ? -hole.Depth : hole.Depth));
                }
                else
                {
                    (x0, x1) = Span(cursor.X, options.WallDepth, 0);
                    (x0, x1) = options.Flip ? (x1, x0) : (x0, x1);
                }

                double low = Math.Min(x0, x1), high = Math.Max(x0, x1);
                taken = scene.Walls.Holes.Values.Where(h => h.Part.IsCut == part.IsCut && h.Outline.Min(p => p.X) < high - 1 && h.Outline.Max(p => p.X) > low + 1)
                    .Select(h => (h.Outline.Min(p => p.Y), h.Outline.Max(p => p.Y)));
                draft.Floor = FloorOf(part, null, x0, x1, cursor.Y, scene);
            }

            bool Free(double bottom) => !taken.Any(t => t.Y0 < bottom + part.Height - 1 && t.Y1 > bottom + 1);
            double y = draft.Floor is double floor ? floor + hole.Sill : cursor.Y;
            draft.Loose = draft.Floor is null || !Free(y);
            y = draft.Loose ? cursor.Y : y;
            if (!Free(y))
            {
                return null;
            }

            List<Vector2> outline = new List<Vector2> { new Vector2(x0, y), new Vector2(x1, y), new Vector2(x1, y + part.Height), new Vector2(x0, y + part.Height) };
            (draft.Fitted, draft.Outline) = scene.Walls.Fit(part, outline, adapt: true);
            draft.Fitted.Hole!.Sill = draft.Floor is double from ? y - from : hole.Sill;
            draft.Bits.AddRange(SectionHoles.Sketch(draft.Fitted, draft.Outline));
            double side = Math.Max(x0, x1);
            if (draft.Floor is double below && Math.Abs(y - below) >= 1)
            {
                draft.Dims.Add(new SectionDim(SectionDim.Sill, new Vector2(side, below), new Vector2(side, y), new Vector2(1, 0)));
            }

            draft.Dims.Add(new SectionDim(SectionDim.Height, new Vector2(side, y), new Vector2(side, y + part.Height), new Vector2(1, 0)));
            return draft;
        }

        /// <summary>
        /// Cao đáy THẬT của ô đang có trên bản vẽ (người dùng vừa kéo, chép; sàn đã đổi): đo từ chân tường / mặt sàn dưới nó, cùng cách tính với lúc đặt. Ô xoay nghiêng, lộn ngược, không có gì ở dưới → null.
        /// </summary>
        public static double? SillOf(SectionPart part, IReadOnlyList<Vector2> outline, SectionScene scene)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (scene is null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            if (!part.IsHole || !(SectionFrame.Of(outline) is SectionFrame frame) || frame.Y.Y < 0.9999)
            {
                return null;
            }

            double x0 = outline.Min(p => p.X), x1 = outline.Max(p => p.X), y0 = outline.Min(p => p.Y), y1 = outline.Max(p => p.Y);
            var middle = new Vector2((x0 + x1) / 2, (y0 + y1) / 2);
            double? floor = FloorOf(part, part.Hole?.Bed is null ? null : scene.Walls.ColumnAt(middle, 0), x0, x1, middle.Y, scene);
            return floor is double at && at <= y0 + 1 ? Math.Round(Math.Max(0, y0 - at), 1) : (double?)null;
        }

        /// <summary>Chỗ tính cao đáy của ô: trên tường cắt → chân tường hoặc sàn nối vào cạnh tường (chỗ cao hơn); trên mảng tường mặt đứng → chân mảng; còn lại → sàn / nét ngang bên dưới.</summary>
        private static double? FloorOf(SectionPart part, SectionColumn? column, double x0, double x1, double y, SectionScene scene)
        {
            if (column != null)
            {
                return Math.Max(column.Bottom, SlabBeside(scene, column, y) ?? double.MinValue);
            }

            SectionHit? face = part.IsCut ? null : scene.Down((x0 + x1) / 2, y, -1, Reach, e => e.Kind == SolidKinds.Wall);
            return face != null && face.Value.Edge.Facing < 0 ? face.Value.At : Room(scene, x0, x1, y).Floor?.At;
        }

        /// <summary>Mặt sàn nối vào hai bên tường, dưới con trỏ — tường ngoài chạy suốt nhiều tầng vẫn tính cao đáy từ sàn của tầng đang chỉ.</summary>
        private static double? SlabBeside(SectionScene scene, SectionColumn column, double y)
        {
            double? best = null;
            foreach (double x in new[] { column.Face0 - 20, column.Face1 + 20 })
            {
                if (scene.Down(x, y, -1, Reach, e => e.Kind == SolidKinds.Slab && e.Facing > 0) is SectionHit slab && slab.At < column.Top - 1)
                {
                    best = Math.Max(best ?? slab.At, slab.At);
                }
            }

            return best;
        }

        /// <summary>
        /// Sàn dưới và chỗ dừng phía trên của khoảng [x0, x1] quanh cao độ y. Kết cấu (sàn, dầm) ưu tiên hơn nét thường; dò ở giữa trước, hai mép sau.
        /// </summary>
        private static (SectionHit? Floor, SectionHit? Ceiling) Room(SectionScene scene, double x0, double x1, double y)
        {
            double inset = Math.Min(5, Math.Abs(x1 - x0) / 10) * Math.Sign(x1 - x0);
            double[] stations = { (x0 + x1) / 2, x0 + inset, x1 - inset };

            SectionHit? First(Func<double, SectionHit?> cast) => stations.Select(cast).FirstOrDefault(h => h != null);

            bool Solid(SectionEdge e, int facing) => e.IsStructure && e.Facing == facing;
            SectionHit? floor = First(x =>
            {
                // Bấm ngay trong bề dày sàn: mặt sàn ở ngay trên con trỏ.
                SectionHit? above = scene.Up(x, y, 0, MaxSlab, e => e.Kind == SolidKinds.Slab);
                return above != null && above.Value.Edge.Facing > 0 ? above : scene.Down(x, y, -1, Reach, e => Solid(e, 1));
            });
            double from = Math.Max(y, floor?.At ?? double.NegativeInfinity);
            SectionHit? ceiling = First(x => scene.Up(x, from, floor != null && from <= floor.Value.At + 1 ? MinRoom : -1, Reach, e => Solid(e, -1)));
            bool Plain(SectionEdge e) => e.Kind.Length == 0 && e.Line.Length >= Math.Max(100, Math.Abs(x1 - x0) * 0.9);
            floor ??= First(x => scene.Down(x, y, -1, PlainReach, e => Plain(e)));
            double base0 = floor?.At ?? y;
            ceiling ??= First(x => scene.Up(x, Math.Max(y, base0), floor != null ? Math.Max(1, MinRoom - (Math.Max(y, base0) - base0)) : 1, PlainReach, e => Plain(e)));
            return (floor, ceiling);
        }

        /// <summary>Sàn ở gần con trỏ: mặt trên, đáy. Con trỏ trong hoặc sát sàn → sàn đó; dưới trần → sàn phía trên.</summary>
        private static (double Top, double Bottom, int Source)? SlabNear(SectionScene scene, double x, double y)
        {
            bool Is(SectionEdge e, int facing) => e.Kind == SolidKinds.Slab && e.Facing == facing;

            // Đang ở trong bề dày / ngay trên mặt sàn: đáy ở dưới, mặt ở trên hoặc dưới một chút.
            if (scene.Down(x, y, -1, MaxSlab + SlabNearTop, e => Is(e, -1)) is SectionHit under && scene.Up(x, under.At, 1, MaxSlab, e => Is(e, 1)) is SectionHit over && over.At >= y - SlabNearTop)
            {
                return (over.At, under.At, over.Edge.Source);
            }

            if (scene.Up(x, y, -1, SlabReach, e => Is(e, -1)) is SectionHit bottom && scene.Up(x, bottom.At, 1, MaxSlab, e => Is(e, 1)) is SectionHit top)
            {
                return (top.At, bottom.At, bottom.Edge.Source);
            }

            // Nét thường: hai nét ngang cách nhau bằng bề dày một sàn; đang bắt điểm vào nét trên cùng thì sàn nằm ngay dưới nó.
            bool Plain(SectionEdge e) => e.Kind.Length == 0 && e.Line.Length >= 300;
            if (scene.Down(x, y, 1, MaxSlab, Plain) is SectionHit low && scene.Up(x, y, 1, MaxSlab, Plain) is SectionHit high && high.At - low.At >= MinSlab && high.At - low.At <= MaxSlab)
            {
                return (high.At, low.At, 0);
            }

            if (scene.Up(x, y, -1, SlabReach / 2, Plain) is SectionHit first)
            {
                if (scene.Up(x, first.At, MinSlab, MaxSlab, Plain) is SectionHit second)
                {
                    return (second.At, first.At, 0);
                }

                SectionHit? below = Math.Abs(first.At - y) <= 1 ? scene.Down(x, first.At, MinSlab, MaxSlab, Plain) : null;
                return (first.At, below?.At ?? first.At, 0);
            }

            return null;
        }

        /// <summary>Dim tạm tới cấu kiện / nét gần nhất hai bên, ngang cao độ con trỏ, đo từ mặt hoàn thiện.</summary>
        private static void Gaps(SectionPart part, SectionDraft draft, Vector2 cursor, SectionScene scene)
        {
            IEnumerable<Vector2> all = draft.Outline.Concat(draft.Layers.SelectMany(l => l.Points));
            double left = all.Min(p => p.X), right = all.Max(p => p.X), bottom = draft.Outline.Min(p => p.Y), top = draft.Outline.Max(p => p.Y);
            double margin = Math.Min(50, (top - bottom) / 4), y = Math.Min(Math.Max(cursor.Y, bottom + margin), top - margin);
            if (part.IsBeam)
            {
                y = (top + bottom) / 2;
            }

            bool Face(SectionEdge e) => Math.Abs(e.Line.Vector.Y) >= 100;
            var dims = new List<SectionDim>();
            if (scene.Left(left, y, 1, GapReach, Face) is SectionHit l)
            {
                dims.Add(new SectionDim(SectionDim.Left, new Vector2(l.At, y), new Vector2(left, y), new Vector2(0, -1))); // dưới sợi ngang của con trỏ
            }

            if (scene.Right(right, y, 1, GapReach, Face) is SectionHit r)
            {
                dims.Add(new SectionDim(SectionDim.Right, new Vector2(right, y), new Vector2(r.At, y), new Vector2(0, -1)));
            }

            draft.Dims.InsertRange(0, dims);
        }

        /// <summary>Pháp tuyến phía trên của hướng đi (đường đứng: bên trái).</summary>
        private static Vector2 Above(Vector2 direction)
        {
            Vector2 n = direction.PerpendicularLeft();
            return n.Y < -1e-9 ? -n : n;
        }
    }
}
