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

        /// <summary>Một lần bấm đặt một món (dầm cắt, cột, tường cắt).</summary>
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
    }

    /// <summary>Lựa chọn lúc vẽ (nhớ trên máy).</summary>
    public sealed class SectionDrawOptions
    {
        /// <summary>Cao tường / cột khi phía trên không có gì để chạm.</summary>
        public double DefaultHeight { get; set; } = 3600;

        /// <summary>Cao gõ tay: đứng trên sàn, cao đúng số này; 0 = tự chạm sàn trên.</summary>
        public double FixedHeight { get; set; }
    }

    /// <summary>
    /// Hình cấu kiện tại con trỏ trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md). Thuần, test <c>SectionPlacerTests</c>:
    /// <list type="bullet">
    /// <item>Tường, cột: MỘT lần bấm là đầy từ mặt sàn tới đáy dầm / đáy sàn trên; không có gì để chạm thì cao theo số gần nhất.</item>
    /// <item>Dầm: MỘT lần bấm, treo dưới sàn, mặt trên bằng mặt sàn; không có sàn thì mặt trên ở điểm bấm.</item>
    /// <item>Sàn: bấm theo mặt trên như PLINE, bề dày xuống dưới.</item>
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

            SectionPart result = part.Clone();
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
            bool Round(double value) => Math.Abs(value - Math.Round(value, 1)) < 1e-6;
            double length = typed && !Round(along) && Round(distance) ? distance * (along < 0 ? -1 : 1) : along;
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

            if (GestureOf(part) == SectionGesture.Place)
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

            switch (key)
            {
                case SectionDim.Left:
                    return new Vector2(cursor.X + value - dim.Value, cursor.Y);
                case SectionDim.Right:
                    return new Vector2(cursor.X - value + dim.Value, cursor.Y);
                case SectionDim.Length when clicks != null && clicks.Count > 0 && value > 0:
                    Vector2 from = clicks[clicks.Count - 1];
                    Vector2 way = GestureOf(part) == SectionGesture.Run ? new Vector2(cursor.X - from.X, 0) : cursor - from;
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
            if (!SectionShapes.IsRect(rect) || solid is null || solid.Count < 4 || Math.Abs(rect[1].Y - rect[0].Y) > SectionShapes.Tol)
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

            return (rect.Select(p => p.Y > (y0 + y1) / 2 ? new Vector2(p.X, p.Y - down) : p).ToList(), down);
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
                dims.Add(new SectionDim(SectionDim.Left, new Vector2(l.At, y), new Vector2(left, y), new Vector2(0, 1)));
            }

            if (scene.Right(right, y, 1, GapReach, Face) is SectionHit r)
            {
                dims.Add(new SectionDim(SectionDim.Right, new Vector2(right, y), new Vector2(r.At, y), new Vector2(0, 1)));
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
