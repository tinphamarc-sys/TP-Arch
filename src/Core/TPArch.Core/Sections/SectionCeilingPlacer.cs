using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;

namespace TPArch.Core.Sections
{
    /// <summary>
    /// Chỗ đặt trần trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md mục 12): bấm MỘT lần trong phòng là có trần chạy từ mặt tường này sang mặt tường kia, cao tính từ sàn, ty treo tới đáy sàn trên;
    /// phòng đã có trần của tool thì hình thêm thẳng vào trần đó; chỗ không có tường hai bên thì bấm hai đầu. Thuần — test <c>SectionCeilingPlacerTests</c>.
    /// </summary>
    public static class SectionCeilingPlacer
    {
        /// <summary>Con trỏ ở dưới trần tới chừng này vẫn là đang chỉ vào trần đó.</summary>
        private const double BelowReach = 6000;

        /// <summary>Con trỏ ở trên trần (khoảng treo) tới chừng này.</summary>
        private const double AboveReach = 1500;

        /// <summary>Ty treo dài nhất.</summary>
        private const double HangerReach = 3000;

        /// <summary>Trần tự chọn cao độ thì thấp hơn đáy dầm ít nhất chừng này.</summary>
        private const double UnderBeam = 50;

        /// <summary>Không thấy sàn dưới: trần thấp hơn đáy sàn trên chừng này.</summary>
        private const double UnderSlab = 300;

        /// <summary>Dưới mức này không phải chiều cao một phòng: kệ nó, lấy số thường dùng.</summary>
        private const double MinHeight = 1500;

        private const double MinRoom = 300;

        /// <summary>Dò mặt tường cách cao độ đang xét chừng này: trên trần không còn tủ, chỉ trần che mặt tường.</summary>
        private const double FaceProbe = 60;

        private const double Tol = SectionShapes.Tol;

        /// <summary>Hình trần tại con trỏ. Trần ở đó không thêm được hình này nữa, chưa đủ hai đầu → null.</summary>
        /// <param name="clicks">Đầu trần đã bấm (chỉ khi chỗ đó không phải một phòng — <see cref="IsOpen"/>).</param>
        public static SectionDraft? Build(SectionPart part, SectionDrawOptions options, IReadOnlyList<Vector2> clicks, Vector2 cursor, SectionScene scene)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (scene is null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            options ??= new SectionDrawOptions();
            clicks ??= Array.Empty<Vector2>();
            SectionCeiling template = part.Ceiling ?? SectionCeilings.Template(part.TypeId);
            string shape = SectionCeilingKinds.Shapes.Contains(part.TypeId) ? part.TypeId : SectionCeilings.ShapeOf(template);
            double thickness = part.Width > 0 ? part.Width : SectionCeilings.DefaultThickness;
            if (clicks.Count == 0 && Target(scene, cursor) is int source)
            {
                return Add(scene, source, template, shape, cursor);
            }

            double x0, x1;
            double? floor;
            bool byHand = clicks.Count > 0;
            if (byHand)
            {
                (x0, x1) = (Math.Min(clicks[0].X, cursor.X), Math.Max(clicks[0].X, cursor.X));
                floor = FloorBelow(scene, x0, x1, clicks[0].Y);
            }
            else if (RoomAt(scene, cursor, options.Elevation) is (double left, double right, double at))
            {
                (x0, x1, floor) = (left, right, double.IsNaN(at) ? (double?)null : at);
            }
            else
            {
                return null;
            }

            double hand = byHand ? clicks[0].Y : cursor.Y;
            double? fixedLevel = options.FixedHeight > 0 && floor is double ground ? ground + options.FixedHeight : byHand ? hand : (double?)null;
            SectionCeiling? ceiling = null;
            int main = 0;
            double level = fixedLevel ?? hand;
            for (int pass = 0; pass < 2; pass++)
            {
                double at = !byHand ? cursor.X : shape == SectionCeilingKinds.Curtain ? clicks[0].X : (x0 + x1) / 2; // bấm hai đầu: khe rèm ở đầu bấm trước
                ceiling = SectionCeilings.Fill(template, shape, thickness, x1 - x0, at - x0, out main);
                if (ceiling is null)
                {
                    return null;
                }

                level = fixedLevel ?? LevelFor(ceiling, thickness, Undersides(scene, x0, x1, floor is double f ? f + MinHeight : hand, (floor ?? hand) + SectionPlacer.Reach), x0, floor, hand, options.DefaultHeight);
                if (byHand || pass > 0 || !(FacesAt(scene, cursor.X, level, options.Elevation) is (double wall0, double wall1)) || (Math.Abs(wall0 - x0) < 1 && Math.Abs(wall1 - x1) < 1))
                {
                    break;
                }

                (x0, x1) = (wall0, wall1); // mặt tường ở ngay cao độ trần khác dưới chân tường (cửa, bậc tường)
            }

            SectionCeilings.KeepBelow(ceiling!, null, thickness, Headroom(scene, x0, x1, level, thickness, 1, false)); // cao trần gõ tay, phòng thấp: phần lõm không chọc vào sàn
            SectionPart fitted = part.Clone();
            fitted.Ceiling = ceiling;
            fitted.Width = thickness;
            fitted.Height = floor is double below ? Math.Round(level - below, 3) : 0;
            ceiling!.Over = Hangers(scene, x0, x1, level, thickness, x0);
            var origin = new Vector2(x0, level);
            var draft = new SectionDraft { Fitted = fitted, Outline = SectionCeilings.Outline(ceiling, thickness).Select(p => p + origin).ToList(), Floor = floor, OnFloor = floor != null, UnderCeiling = ceiling.Over != null };
            if (byHand)
            {
                draft.Dims.Add(new SectionDim(SectionDim.Length, clicks[0], new Vector2(cursor.X, clicks[0].Y), new Vector2(0, -1)));
            }

            Describe(draft, ceiling, shape, main, origin, new Vector2(1, 0));
            if (floor is double foot)
            {
                double x = x0 + LowAt(ceiling, cursor.X - x0);
                draft.Dims.Add(new SectionDim(SectionDim.Height, new Vector2(x, foot), new Vector2(x, level), new Vector2(1, 0)));
            }

            draft.Bits.AddRange(SectionBits.Sketch(fitted, draft.Outline));
            return draft;
        }

        /// <summary>Chỗ trống: không có trần của tool, không đủ hai mặt tường → người dùng bấm hai đầu trần.</summary>
        public static bool IsOpen(SectionScene scene, Vector2 cursor, bool elevation) =>
            Target(scene ?? throw new ArgumentNullException(nameof(scene)), cursor) is null && RoomAt(scene, cursor, elevation) is null;

        /// <summary>Trần của tool mà con trỏ đang chỉ (dưới, trong hoặc ngay trên trần, cùng một tầng).</summary>
        public static int? Target(SectionScene scene, Vector2 cursor)
        {
            if (scene is null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            int? best = null;
            double nearest = double.MaxValue;
            foreach (KeyValuePair<int, (SectionPart Part, List<Vector2> Outline)> item in scene.Ceilings)
            {
                List<Vector2> outline = item.Value.Outline;
                double x0 = outline.Min(p => p.X), x1 = outline.Max(p => p.X), y0 = outline.Min(p => p.Y), y1 = outline.Max(p => p.Y);
                double away = cursor.Y < y0 ? y0 - cursor.Y : cursor.Y > y1 ? cursor.Y - y1 : 0;
                if (cursor.X < x0 - 1 || cursor.X > x1 + 1 || away >= nearest || away > (cursor.Y < y0 ? BelowReach : AboveReach))
                {
                    continue;
                }

                double low = Math.Min(cursor.Y, y0) + 1, high = Math.Max(cursor.Y, y1) - 1;
                if (scene.FlatsAt(cursor.X).Any(h => h.Edge.IsStructure && h.At > (cursor.Y < y0 ? low : y1) && h.At < (cursor.Y < y0 ? y0 : high)))
                {
                    continue; // có sàn chen giữa: trần của tầng khác
                }

                (best, nearest) = (item.Key, away);
            }

            return best;
        }

        /// <summary>
        /// Dữ liệu theo đúng hình và sàn quanh nó: các khoảng, bề dày đọc từ nét bao (hình tự do: giữ số cũ); cao trần tính từ sàn; ty treo tới đáy sàn trên. Không thấy sàn trên → ty treo giữ như cũ.
        /// </summary>
        /// <param name="scene">Nét quanh trần, KHÔNG gồm chính nó; null = chỉ đọc hình.</param>
        public static void Measure(SectionPart part, IReadOnlyList<Vector2> outline, SectionScene? scene) =>
            Measure(part, (outline ?? throw new ArgumentNullException(nameof(outline))).Select(p => new BulgePoint(p, 0)).ToList(), scene);

        /// <summary>Như trên, nét bao có thể có cạnh cong: cao trần tính từ chỗ thấp nhất của đường cong.</summary>
        public static void Measure(SectionPart part, IReadOnlyList<BulgePoint> loop, SectionScene? scene)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (!(part.Ceiling is SectionCeiling ceiling) || !(SectionCeilings.Look(loop, ceiling.Zoom) is (SectionFrame frame, List<Vector2> outline, var numbers)))
            {
                return;
            }

            double was = SectionCeilings.WidthOf(ceiling), width = frame.Width, thickness = part.Width;
            if (numbers is (List<SectionCeilingSpan> spans, double board))
            {
                ceiling.Spans = spans;
                part.Width = thickness = board;
                SectionPartEdits.Retype(part, null);
            }

            List<SectionCeilingOver>? over = null;
            if (scene != null && frame.Y.Y > 0.9999)
            {
                double x0 = outline.Min(p => p.X), x1 = outline.Max(p => p.X), level = outline.Min(p => p.Y);
                part.Height = FloorBelow(scene, x0, x1, level) is double floor ? Math.Round(level - floor, 3) : 0;
                over = Hangers(scene, x0, x1, level, thickness, x0);
                over = over is null || frame.FacesRight ? over : over.Select(o => new SectionCeilingOver(width - o.To, width - o.From, o.Level)).Reverse().ToList();
            }

            over ??= ceiling.Over?.Where(o => o.From < width - Tol).Select(o => new SectionCeilingOver(o.From, o.To >= was - 1 ? width : Math.Min(o.To, width), o.Level)).ToList();
            ceiling.Over = over?.Count > 0 ? over : null;
        }

        /// <summary>Trần đang có chạy lại cho khít hai mặt tường, cao theo sàn trên (tường, sàn vừa đổi chỗ). Đã xoay, hình tự do, không thấy phòng → null.</summary>
        /// <param name="scene">Nét quanh trần, KHÔNG gồm chính nó.</param>
        public static (SectionPart Part, List<Vector2> Outline)? Refit(SectionPart part, IReadOnlyList<Vector2> outline, SectionScene scene, double defaultHeight, bool elevation)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (scene is null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            if (!(part.Ceiling is SectionCeiling now) || !(SectionCeilings.Read(outline, now.Zoom) is (List<SectionCeilingSpan> spans, double thickness)) || !(SectionFrame.Of(outline) is SectionFrame frame) || frame.Y.Y < 0.9999)
            {
                return null;
            }

            double old0 = outline.Min(p => p.X), old1 = outline.Max(p => p.X), low = outline.Min(p => p.Y);
            if (!(RoomAt(scene, new Vector2((old0 + old1) / 2, low - 1), elevation) is (double x0, double x1, double at)))
            {
                return null;
            }

            SectionPart result = part.Clone();
            SectionCeiling ceiling = result.Ceiling!;
            ceiling.Spans = spans;
            double left = old0 - x0, right = x1 - old1;
            spans[0].Width += frame.FacesRight ? left : right;
            spans[spans.Count - 1].Width += frame.FacesRight ? right : left;
            if (spans.Any(s => s.Width < 1))
            {
                return null; // phòng hẹp hơn chính các khe đang có
            }

            double? floor = double.IsNaN(at) ? (double?)null : at;
            double level = LevelFor(ceiling, thickness, Undersides(scene, x0, x1, floor is double f ? f + MinHeight : low, (floor ?? low) + SectionPlacer.Reach), x0, floor, low, defaultHeight, !frame.FacesRight);
            Vector2 origin = new Vector2(frame.FacesRight ? x0 : x1, level);
            List<Vector2> moved = SectionCeilings.Outline(ceiling, thickness).Select(p => new Vector2(origin.X + (frame.FacesRight ? p.X : -p.X), origin.Y + p.Y)).ToList();
            Measure(result, moved, scene);
            return (result, moved);
        }

        /// <summary>Trần người dùng đã sửa thành hình tự do, bấm một ô hình trên bảng nhỏ: dựng lại hình đó đúng chỗ đang đứng — hai đầu giữ nguyên, mặt dưới theo khúc ngang thấp nhất đang có. Hẹp quá → null.</summary>
        /// <param name="template">Hình với bộ số đang dùng.</param>
        /// <param name="scene">Nét quanh trần, KHÔNG gồm chính nó.</param>
        public static (SectionPart Part, List<Vector2> Outline)? Remake(SectionPart part, SectionCeiling? template, string shape, IReadOnlyList<Vector2> outline, SectionScene scene)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (!(part.Ceiling is SectionCeiling now) || !(SectionCeilings.FrameOf(outline, now.Zoom) is SectionFrame frame))
            {
                return null;
            }

            double zoom = now.Zoom, board = part.Width > 0 ? part.Width / zoom : SectionCeilings.DefaultThickness, width = frame.Width / zoom;
            if (!(SectionCeilings.Fill(template ?? SectionCeilings.Template(shape), shape, board, width, shape == SectionCeilingKinds.Curtain ? 0 : width / 2) is SectionCeiling ceiling))
            {
                return null;
            }

            // Một đỉnh kéo lệch xuống không kéo cả trần xuống theo; trần dốc không có khúc ngang nào thì lấy đầu thấp.
            List<Vector2> at = frame.ToLocal(outline);
            double level = at.Select((p, i) => (P: p, Q: at[(i + 1) % at.Count])).Where(e => Math.Abs(e.P.Y - e.Q.Y) <= Tol && Math.Abs(e.P.X - e.Q.X) >= 100 * zoom).Select(e => e.P.Y).DefaultIfEmpty(0).Min();
            SectionPart result = part.Clone();
            result.Ceiling = ceiling;
            result.Width = board;
            SectionCeilings.Rescale(result, zoom);
            result.Height = part.Height > 0 ? Math.Round(part.Height + level, 3) : 0;
            (ceiling.Off, ceiling.Over) = (now.Off, now.Over?.Select(o => new SectionCeilingOver(o.From, o.To, o.Level - level)).ToList());
            List<Vector2> Ring() => SectionCeilings.Outline(ceiling, result.Width).Select(p => frame.ToWorld(p + new Vector2(0, level))).ToList();
            KeepUnder(result, null, Ring(), scene);
            SectionPartEdits.Retype(result, null);
            return (result, Ring());
        }

        /// <summary>Giật cấp, khe vừa thêm vào trần đang có chui vừa dưới sàn, dầm phía trên; chỗ đã có sẵn để yên. Trần đã xoay → không đổi gì.</summary>
        /// <param name="was">Trần lúc chưa thêm.</param>
        /// <param name="outline">Nét bao lúc chưa thêm.</param>
        /// <param name="scene">Nét quanh trần.</param>
        public static void KeepUnder(SectionPart part, SectionCeiling? was, IReadOnlyList<Vector2> outline, SectionScene scene)
        {
            if (part?.Ceiling is SectionCeiling ceiling && scene != null && SectionCeilings.FrameOf(outline, ceiling.Zoom) is SectionFrame frame && frame.Y.Y > 0.9999)
            {
                SectionCeilings.KeepBelow(ceiling, was, part.Width, Headroom(scene, outline.Min(p => p.X), outline.Max(p => p.X), outline.Min(p => p.Y), part.Width, ceiling.Zoom, !frame.FacesRight));
            }
        }

        /// <summary>Thêm hình của mẫu vào trần đang có; hình tự do, hết chỗ, đã có khe ở đó → null.</summary>
        private static SectionDraft? Add(SectionScene scene, int source, SectionCeiling template, string shape, Vector2 cursor)
        {
            (SectionPart on, List<Vector2> outline) = scene.Ceilings[source];
            if (!(on.Ceiling is SectionCeiling now) || !(SectionCeilings.Read(outline, now.Zoom) is (List<SectionCeilingSpan> spans, double thickness)) || !(SectionFrame.Of(outline) is SectionFrame frame))
            {
                return null;
            }

            SectionPart changed = on.Clone();
            changed.Ceiling!.Spans = spans;
            changed.Width = thickness;
            if (!(SectionCeilings.With(changed.Ceiling, template, shape, thickness, frame.ToLocal(cursor).X, out int main) is SectionCeiling ceiling))
            {
                return null;
            }

            SectionCeiling was = changed.Ceiling;
            changed.Ceiling = ceiling;
            KeepUnder(changed, was, outline, scene);
            changed.TypeId = SectionCeilings.ShapeOf(ceiling);
            var draft = new SectionDraft { Fitted = changed, Target = source, Outline = frame.ToWorld(SectionCeilings.Outline(ceiling, thickness)) };
            Describe(draft, ceiling, shape, main, frame.Origin, frame.X);
            draft.Bits.AddRange(SectionBits.Sketch(changed, draft.Outline));
            return draft;
        }

        /// <summary>Dim tạm của hình đang thêm: rộng rìa / khe; khe LED còn có hai khoảng cách để gõ chỗ đặt và nắn khi rê.</summary>
        /// <param name="main">Khoảng thứ mấy là rìa / khe của hình.</param>
        private static void Describe(SectionDraft draft, SectionCeiling ceiling, string shape, int main, Vector2 origin, Vector2 along)
        {
            if (shape == SectionCeilingKinds.Flat)
            {
                return;
            }

            // Số ghi ở mép thấp của khe: đó là chỗ nhìn thấy từ dưới.
            double from = ceiling.Spans.Take(main).Sum(s => s.Width), to = from + ceiling.Spans[main].Width;
            double level = Math.Min(ceiling.Spans[main].Raise, Beside(ceiling, main));
            Vector2 At(double x) => origin + (along * x) + new Vector2(0, level);
            var down = new Vector2(0, -1);
            bool led = shape == SectionCeilingKinds.Led;
            if (led)
            {
                bool right = along.X >= 0;
                if (main > 0)
                {
                    draft.Dims.Add(new SectionDim(right ? SectionDim.Left : SectionDim.Right, At(from - ceiling.Spans[main - 1].Width), At(from), down));
                }

                if (main + 1 < ceiling.Spans.Count)
                {
                    draft.Dims.Add(new SectionDim(right ? SectionDim.Right : SectionDim.Left, At(to), At(to + ceiling.Spans[main + 1].Width), down));
                }

                draft.Piece = (At(from), At(to));
            }

            draft.Dims.Add(new SectionDim(SectionCeilings.SpanPrefix + (led ? 1 : 0), At(from), At(to), down)); // mã theo MẪU: gõ số là đổi mẫu đang vẽ
        }

        private static double Beside(SectionCeiling ceiling, int i) =>
            new[] { i - 1, i + 1 }.Where(k => k >= 0 && k < ceiling.Spans.Count).Select(k => ceiling.Spans[k].Raise).DefaultIfEmpty(ceiling.Spans[i].Raise).Min();

        /// <summary>Chỗ ghi cao trần: giữa khoảng thấp gần con trỏ nhất.</summary>
        private static double LowAt(SectionCeiling ceiling, double x)
        {
            double edge = 0, best = 0, nearest = double.MaxValue;
            foreach (SectionCeilingSpan span in ceiling.Spans)
            {
                double from = edge, to = edge += span.Width, away = x < from ? from - x : x > to ? x - to : 0;
                if (span.Raise <= Tol && away < nearest)
                {
                    (best, nearest) = (away > 0 || span.Width < 1200 ? (from + to) / 2 : Math.Max(from + 400, Math.Min(to - 400, x + 300)), away);
                }
            }

            return best;
        }

        /// <summary>Phòng quanh con trỏ: hai mặt tường, mặt sàn (NaN = không thấy). Thiếu một mặt tường → null.</summary>
        private static (double X0, double X1, double Floor)? RoomAt(SectionScene scene, Vector2 cursor, bool elevation)
        {
            SectionBay? bay = SectionBays.Find(scene, cursor, -1, 100, 50, elevation);
            (double X0, double X1)? faces = bay is null ? FacesAt(scene, cursor.X, cursor.Y, elevation) : (bay.X0, bay.X1);
            if (!(faces is (double x0, double x1)) || x1 - x0 < MinRoom)
            {
                return null;
            }

            return (x0, x1, bay?.Level ?? FloorBelow(scene, x0, x1, cursor.Y) ?? double.NaN);
        }

        /// <summary>Hai mặt tường ở cao độ này: xem cả ngay trên lẫn ngay dưới, lấy khoảng rộng hơn (tủ sát trần, chỉ trần chỉ che một phía).</summary>
        private static (double X0, double X1)? FacesAt(SectionScene scene, double x, double level, bool elevation) =>
            new[] { level + FaceProbe, level - FaceProbe }.Select(y => SectionBays.Faces(scene, x, y, elevation)).Where(b => b != null && b.Width >= MinRoom)
                .OrderByDescending(b => b!.Width).Select(b => ((double, double)?)(b!.X0, b.X1)).FirstOrDefault();

        /// <summary>Mặt sàn dưới trần: sàn của tool, chân mảng tường mặt đứng; không có thì nét ngang chạy gần hết phòng.</summary>
        private static double? FloorBelow(SectionScene scene, double x0, double x1, double y)
        {
            double[] stations = { (x0 + x1) / 2, x0 + ((x1 - x0) / 4), x1 - ((x1 - x0) / 4) };
            double? Highest(double reach, Func<SectionEdge, bool> accept) =>
                stations.Select(x => scene.Down(x, y, 1, reach, accept)).Where(h => h != null).Select(h => (double?)h!.Value.At).DefaultIfEmpty(null).Max();
            return Highest(SectionPlacer.Reach, e => (e.Kind == SolidKinds.Slab && e.Facing > 0) || (e.Kind == SolidKinds.Wall && e.Facing < 0))
                ?? Highest(SectionPlacer.PlainReach, e => e.Kind.Length == 0 && Math.Abs(e.Line.Vector.Y) <= 1 && e.Line.Length >= Math.Max(MinRoom, (x1 - x0) * 0.9));
        }

        /// <summary>Đáy sàn, đáy dầm thấp nhất ở từng khúc trong [<paramref name="x0"/>, <paramref name="x1"/>], trái sang phải; không có kết cấu nào → nét ngang thấp nhất chạy gần hết bề ngang.</summary>
        private static List<(double From, double To, double Level, bool Beam)> Undersides(SectionScene scene, double x0, double x1, double low, double high)
        {
            var result = new List<(double From, double To, double Level, bool Beam)>();
            List<SectionEdge> flats = scene.FlatsIn(x0, x1).Where(e => Math.Abs(e.Line.Vector.Y) <= 1 && e.Line.Start.Y > low && e.Line.Start.Y < high).ToList();
            List<SectionEdge> solid = flats.Where(e => e.IsStructure && e.Facing < 0).ToList();
            if (solid.Count == 0)
            {
                SectionEdge? plain = flats.Where(e => e.Kind.Length == 0 && e.Line.Length >= (x1 - x0) * 0.9).OrderBy(e => e.Line.Start.Y).FirstOrDefault();
                if (plain != null)
                {
                    result.Add((x0, x1, plain.Line.Start.Y, false));
                }

                return result;
            }

            List<double> stops = solid.SelectMany(e => new[] { e.Line.Start.X, e.Line.End.X }).Where(x => x > x0 && x < x1).Concat(new[] { x0, x1 }).OrderBy(x => x).ToList();
            for (int i = 1; i < stops.Count; i++)
            {
                double a = stops[i - 1], b = stops[i], middle = (a + b) / 2;
                SectionEdge? edge = b - a <= Tol ? null : solid.Where(e => Math.Min(e.Line.Start.X, e.Line.End.X) <= middle && Math.Max(e.Line.Start.X, e.Line.End.X) >= middle).OrderBy(e => e.Line.Start.Y).FirstOrDefault();
                if (edge is null)
                {
                    continue;
                }

                bool beam = edge.Kind == SolidKinds.Beam;
                if (result.Count > 0 && result[result.Count - 1] is var last && Math.Abs(last.To - a) <= Tol && Math.Abs(last.Level - edge.Line.Start.Y) <= Tol && last.Beam == beam)
                {
                    result[result.Count - 1] = (last.From, b, last.Level, beam);
                }
                else
                {
                    result.Add((a, b, edge.Line.Start.Y, beam));
                }
            }

            return result;
        }

        /// <summary>Mặt dưới tấm trần lên được tới đâu trong từng khúc (tính từ đầu trần, từ cao độ trần): dưới đáy sàn, đáy dầm, chừa tấm và khung xương.</summary>
        /// <param name="mirrored">Đầu trần nằm bên phải.</param>
        private static Func<double, double, double> Headroom(SectionScene scene, double x0, double x1, double level, double thickness, double zoom, bool mirrored)
        {
            List<(double From, double To, double Level, bool Beam)> above = Undersides(scene, x0, x1, level + thickness, level + HangerReach);
            double need = thickness + (RoomDeployRules.CeilingFrameDepth * zoom);
            return (from, to) =>
            {
                (double a, double b) = mirrored ? (x1 - to, x1 - from) : (x0 + from, x0 + to);
                return above.Where(u => u.From < b - 1 && u.To > a + 1).Select(u => u.Level - level - need).DefaultIfEmpty(double.MaxValue).Min();
            };
        }

        /// <summary>Ty treo bám vào đáy sàn, bỏ chỗ có dầm; toạ độ tính từ <paramref name="origin"/> và cao độ trần. Không thấy sàn → null.</summary>
        private static List<SectionCeilingOver>? Hangers(SectionScene scene, double x0, double x1, double level, double thickness, double origin)
        {
            List<SectionCeilingOver> over = Undersides(scene, x0, x1, level + thickness, level + HangerReach).Where(u => !u.Beam)
                .Select(u => new SectionCeilingOver(Math.Round(u.From - origin, 3), Math.Round(u.To - origin, 3), Math.Round(u.Level - level, 3))).ToList();
            return over.Count > 0 ? over : null;
        }

        /// <summary>Cao độ trần tự chọn: theo đáy sàn trên như cao trần mặc định của phòng, chui dưới dầm, phần lõm lên (giật cấp, khe) không chạm sàn.</summary>
        /// <param name="mirrored">Khoảng đầu của trần nằm bên phải.</param>
        private static double LevelFor(SectionCeiling ceiling, double thickness, List<(double From, double To, double Level, bool Beam)> undersides, double x0, double? floor, double cursor, double defaultHeight, bool mirrored = false)
        {
            double? slab = undersides.Where(u => !u.Beam).Select(u => (double?)u.Level).DefaultIfEmpty(null).Min() ?? undersides.Select(u => (double?)u.Level).DefaultIfEmpty(null).Min();
            if (!(floor is double ground))
            {
                return slab is double above ? above - UnderSlab : cursor;
            }

            double height = RoomRules.DefaultCeiling(slab is double top ? top - ground + 100 : defaultHeight), most = double.MaxValue, edge = 0, width = SectionCeilings.WidthOf(ceiling), frame = RoomDeployRules.CeilingFrameDepth;
            foreach (SectionCeilingSpan span in ceiling.Spans)
            {
                double a = x0 + (mirrored ? width - edge - span.Width : edge), b = a + span.Width;
                edge += span.Width;
                foreach ((double from, double to, double level, bool beam) in undersides.Where(u => u.From < b - 1 && u.To > a + 1))
                {
                    most = Math.Min(most, level - ground - span.Raise - thickness - (beam && span.Raise <= Tol ? UnderBeam : frame));
                }
            }

            double fits = Math.Floor(most / 50) * 50;
            return ground + (fits >= MinHeight ? Math.Min(height, fits) : height);
        }
    }
}
