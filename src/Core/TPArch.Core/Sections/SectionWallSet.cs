using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Sections
{
    /// <summary>Một tường (mảnh tường) phải ghi lại sau khi khoét / liền.</summary>
    public sealed class SectionWallChange
    {
        internal SectionWallChange(int key, int from, SectionPart part, List<Vector2> outline)
        {
            Key = key;
            From = from;
            Part = part;
            Outline = outline;
        }

        /// <summary>Tường đang có được sửa tại chỗ (giữ màu, layer); −1 = mảnh mới.</summary>
        public int Key { get; }

        /// <summary>Mảnh mới tách từ tường nào (chép màu, layer); −1 = dựng lại từ đầu.</summary>
        public int From { get; }

        public SectionPart Part { get; }

        public List<Vector2> Outline { get; }
    }

    /// <summary>Ô phải ghi lại vì tường của nó vừa đổi.</summary>
    public sealed class SectionHoleChange
    {
        internal SectionHoleChange(int key, SectionPart part, List<Vector2> outline)
        {
            Key = key;
            Part = part;
            Outline = outline;
        }

        public int Key { get; }

        public SectionPart Part { get; }

        public List<Vector2> Outline { get; }
    }

    /// <summary>Một ô vừa được dời / đổi hình / đặt mới (<see cref="SectionWallSet.Move"/>).</summary>
    public sealed class SectionHoleMove
    {
        public SectionHoleMove(int key, SectionPart part, IReadOnlyList<Vector2> outline, SectionPart? before = null, IReadOnlyList<Vector2>? from = null)
        {
            Key = key;
            Part = part ?? throw new ArgumentNullException(nameof(part));
            Outline = outline?.ToList() ?? throw new ArgumentNullException(nameof(outline));
            Before = before;
            From = from?.ToList();
        }

        public int Key { get; }

        /// <summary>Dữ liệu và hình bây giờ.</summary>
        public SectionPart Part { get; }

        public List<Vector2> Outline { get; }

        /// <summary>Dữ liệu và hình lúc còn khoét tường ở chỗ cũ; null = ô mới có (chép, dán, hoàn lại).</summary>
        public SectionPart? Before { get; }

        public List<Vector2>? From { get; }

        /// <summary>Ép ô theo bề dày tường (true), giữ đúng hình (false); null = tự quyết: còn trong tường cũ thì giữ, sang tường khác thì theo tường.</summary>
        public bool? Adapt { get; set; }
    }

    /// <summary>Cột tường đứng ở một chỗ: hai mặt lõi, hai mặt hoàn thiện, chân – đỉnh, các ô đã có.</summary>
    public sealed class SectionColumn
    {
        internal SectionColumn(double x0, double x1, double face0, double face1, double bottom, double top, List<(double Y0, double Y1)> taken)
        {
            X0 = x0;
            X1 = x1;
            Face0 = face0;
            Face1 = face1;
            Bottom = bottom;
            Top = top;
            Taken = taken;
        }

        public double X0 { get; }

        public double X1 { get; }

        public double Face0 { get; }

        public double Face1 { get; }

        public double Bottom { get; }

        public double Top { get; }

        /// <summary>Khoảng cao các ô đang có trên cột.</summary>
        public IReadOnlyList<(double Y0, double Y1)> Taken { get; }
    }

    /// <summary>
    /// Tường CẮT quanh cửa, cửa sổ, hốc (spec docs/specs/ui/draw-any-view.md mục 9): khoét khi đặt ô, liền lại khi ô dời đi hoặc bị xóa. Mỗi mảnh tường vẫn là một polyline kín bình thường, không
    /// ai "giữ" ai: tường tự biết hình của nó, ô nhớ chỗ đã khoét (<see cref="SectionBed"/>). Hai mảnh hai bên ô không còn đứng đúng chỗ lúc khoét (người dùng đã sửa) thì KHÔNG liền — hình của người dùng
    /// giữ nguyên (AGENTS.md mục 37). Thuần — test <c>SectionWallSetTests</c>.
    /// </summary>
    public sealed class SectionWallSet
    {
        private const double Tol = SectionShapes.Tol;

        /// <summary>Hai món chạm nhau (mm) — số ghi trên bản vẽ có làm tròn.</summary>
        private const double Near = 1;

        /// <summary>Dao khoét thò ra ngoài mặt tường (mm).</summary>
        private const double Over = 10;

        private readonly Dictionary<int, (SectionPart Part, List<Vector2> Outline)> _walls = new Dictionary<int, (SectionPart, List<Vector2>)>();
        private readonly Dictionary<int, (SectionPart Part, List<Vector2> Outline)> _holes = new Dictionary<int, (SectionPart, List<Vector2>)>();
        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly HashSet<int> _gone = new HashSet<int>();
        private readonly HashSet<int> _edited = new HashSet<int>();

        /// <summary>Có tường cắt nào không.</summary>
        public bool HasWalls => _walls.Count > 0;

        /// <summary>Số này là một tường cắt trong bộ (tường có cung, tường mặt đứng thì không).</summary>
        public bool IsWall(int key) => _walls.ContainsKey(key);

        /// <summary>Các ô đang có (cả mặt cắt lẫn mặt đứng).</summary>
        public IReadOnlyDictionary<int, (SectionPart Part, List<Vector2> Outline)> Holes => _holes;

        /// <summary>Thêm / thay một món đang có trên bản vẽ. Chỉ nhận tường cắt và ô; món khác bỏ qua.</summary>
        public void Put(int key, SectionPart part, IReadOnlyList<Vector2> outline)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            Remove(key);
            if (outline is null || outline.Count < 3)
            {
                return;
            }

            if (part.IsHole)
            {
                _holes[key] = (part.Clone(), outline.ToList());
            }
            else if (part.IsWall && part.IsCut)
            {
                SectionPart own = part.Clone();
                List<Vector2> ring = outline.ToList();
                _walls[key] = (own, ring);
                _pieces.Add(new Piece(own, ring, StripsOf(own, ring), new[] { key }, false));
            }
        }

        public void Remove(int key)
        {
            _holes.Remove(key);
            if (_walls.Remove(key))
            {
                _pieces.RemoveAll(p => p.Origins.Contains(key));
            }
        }

        /// <summary>Bản riêng để khoét, liền mà không đụng bản này (hình đang có trên bản vẽ).</summary>
        public SectionWallSet Copy()
        {
            var copy = new SectionWallSet();
            foreach (KeyValuePair<int, (SectionPart Part, List<Vector2> Outline)> item in _walls.Concat(_holes))
            {
                copy.Put(item.Key, item.Value.Part, item.Value.Outline);
            }

            return copy;
        }

        /// <summary>Cột tường thẳng đứng ở chỗ con trỏ (gần nhất trong tầm <paramref name="reach"/>); không có → null.</summary>
        public SectionColumn? ColumnAt(Vector2 at, double reach)
        {
            SectionColumn? best = null;
            double nearest = double.MaxValue;
            foreach (Piece piece in _pieces)
            {
                if (piece.Frame is null || Math.Abs(piece.Frame.X.Y) > 1e-3)
                {
                    continue;
                }

                double x0 = piece.Ring.Min(p => p.X), x1 = piece.Ring.Max(p => p.X);
                double left = x0 - piece.Strips.Where(s => s.Toward.X < -Tol).Select(s => s.Toward.Length).DefaultIfEmpty(0).Max();
                double right = x1 + piece.Strips.Where(s => s.Toward.X > Tol).Select(s => s.Toward.Length).DefaultIfEmpty(0).Max();
                double aside = Outside(at.X, left, right);
                if (aside > reach || aside >= nearest)
                {
                    continue;
                }

                double middle = (x0 + x1) / 2, y = (piece.Ring.Min(p => p.Y) + piece.Ring.Max(p => p.Y)) / 2;
                (double bottom, double top) = Extend(middle, y, y, p => p);
                double off = Math.Max(aside, Outside(at.Y, bottom, top));
                if (off <= reach && off < nearest)
                {
                    nearest = off;
                    best = new SectionColumn(x0, x1, left, right, bottom, top, _holes.Values.Where(h => h.Part.IsCut)
                        .SelectMany(h => Spans(h.Outline, middle)).Where(s => s.Y0 < top && s.Y1 > bottom).ToList());
                }
            }

            return best;
        }

        /// <summary>
        /// Ô đứng trên tường nào: đọc mặt lõi, lớp trát, phần tường còn lại trên dưới vào <see cref="SectionHole.Bed"/> (không có tường → null, ô đứng riêng). Không đụng tường.
        /// </summary>
        /// <param name="adapt">Ô mới đặt / vừa sang tường khác: bề dày ô theo tường, miệng hốc áp mặt tường. false = giữ đúng chỗ người dùng để.</param>
        public (SectionPart Part, List<Vector2> Outline) Fit(SectionPart hole, IReadOnlyList<Vector2> outline, bool adapt)
        {
            if (hole is null)
            {
                throw new ArgumentNullException(nameof(hole));
            }

            SectionPart part = hole.Clone();
            List<Vector2> shape = outline.ToList();
            part.Hole ??= new SectionHole();
            part.Hole.Bed = null;
            if (!part.IsCut || !(SectionFrame.Of(shape) is SectionFrame frame) || !(HostOf(frame) is Host host))
            {
                return (part, shape);
            }

            double x0 = host.X0, x1 = host.X1, drawn = frame.Width;
            if (adapt && SectionShapes.IsRect(shape))
            {
                double face = x0 - host.Coat0, depth = part.IsNiche ? frame.Width : x1 + host.Coat1 - face;
                shape = frame.Rect(face, face + depth, 0, frame.Height);
                frame = SectionFrame.Of(shape)!;
                x0 -= face;
                x1 -= face;
            }

            bool through = !part.IsNiche || frame.Width >= x1 - Tol;
            double end = through ? x1 : frame.Width;
            if (end - x0 <= Tol)
            {
                return (part, shape); // hốc nông hơn lớp vữa: lõi tường không bị khoét
            }

            (double below, double above) = Rest(frame.ToLocal(host.Piece.Ring), new[] { 0.1, 0.5, 0.9 }.Select(s => x0 + ((end - x0) * s)), frame.Height);
            part.Hole.Depth = Short(frame.Width);
            part.Hole.Bed = new SectionBed
            {
                Core0 = Fine(x0),
                Core1 = Fine(end),
                Coat = part.IsNiche ? 0 : Fine(Math.Max(host.Coat0, host.Coat1)),
                Below = Fine(below),
                Above = Fine(above),
                Through = part.IsNiche && through,
            };
            if (part.Hole.Offset is double hand && Math.Abs(frame.Width - drawn) > Tol && SectionBody.Of(part, shape) is SectionBody body
                && (hand < -Tol || hand + (body.Width * body.Pose.X.Length) > frame.Width + Tol))
            {
                part.Hole.Offset = null; // sang tường dày khác, chỗ dời tay làm thân thò ra ngoài: về chỗ canh sẵn
            }

            return (part, shape);
        }

        /// <summary>Khoét tường theo ô (tính lại chỗ đứng trước). Trả về ô đã gắn vào tường.</summary>
        public (SectionPart Part, List<Vector2> Outline) Cut(int key, SectionPart hole, IReadOnlyList<Vector2> outline, bool adapt)
        {
            (SectionPart part, List<Vector2> shape) = Fit(hole, outline, adapt);
            if (part.Hole!.Bed != null && !Open(part, shape))
            {
                part.Hole.Bed = null;
            }

            _holes[key] = (part.Clone(), shape.ToList());
            return (part, shape);
        }

        /// <summary>Tường quanh ô vẫn đúng như lúc khoét (cả cụm vừa được dời, chép, kéo cùng nhau) → không phải làm gì.</summary>
        public bool Stands(SectionPart hole, IReadOnlyList<Vector2> outline)
        {
            if (hole is null || !(SectionFrame.Of(outline) is SectionFrame frame))
            {
                return false;
            }

            if (!(hole.Hole?.Bed is SectionBed bed))
            {
                return !hole.IsCut || HostOf(frame) is null;
            }

            SectionHoleCut cut = SectionHoles.CutOf(hole, frame.Height);
            if (Around(hole, frame, cut) is null)
            {
                return false;
            }

            // Không mảnh tường nào còn nằm trong chỗ hở.
            List<Vector2> gap = SectionShapes.Rect(bed.Core0 + Near, bed.Core1 - Near, cut.Low + Near, cut.High - Near);
            return !_pieces.Any(p => p.Frame != null && p.Frame.IsParallel(frame) && Shared(frame.ToLocal(p.Ring), gap) > 100);
        }

        /// <summary>Liền tường ở chỗ ô đứng: lõi, vữa hai mặt nối lại như chưa từng có ô. false = tường quanh ô đã khác lúc khoét → để yên.</summary>
        /// <param name="prefer">Mảnh giữ dữ liệu (vật liệu, kiểu) khi hai mảnh khác nhau; mặc định mảnh lớn.</param>
        public bool Heal(int key, SectionPart hole, IReadOnlyList<Vector2> outline, int prefer = -1)
        {
            _holes.Remove(key);
            if (!(hole?.Hole?.Bed is SectionBed bed) || !(SectionFrame.Of(outline) is SectionFrame frame))
            {
                return false;
            }

            SectionHoleCut cut = SectionHoles.CutOf(hole, frame.Height);
            if (!(Around(hole, frame, cut) is List<Piece> around))
            {
                return false;
            }

            List<Vector2> ring = SectionShapes.Rect(bed.Core0, bed.Core1, cut.Low, cut.High);
            if (around.Count > 0)
            {
                var loops = around.Select(p => new SourcedLoop(Counter(frame.ToLocal(p.Ring)))).ToList();
                loops.Add(new SourcedLoop(ring));
                if (!PolygonBoolean.TryUnion(loops, out List<SourcedRegion> union, Tol) || union.Count != 1 || union[0].Holes.Count > 0)
                {
                    return false;
                }

                ring = union[0].Outer.Points;
            }
            else if (bed.Wall is null)
            {
                return false; // ô từng chiếm hết tường mà không còn dữ liệu để dựng lại
            }

            Piece? lead = around.FirstOrDefault(p => p.Origins.Contains(prefer)) ?? around.OrderByDescending(p => Math.Abs(Polyline2.SignedArea(p.Ring))).FirstOrDefault();
            List<Strip> strips = around.SelectMany(p => p.Strips).Concat((bed.Coats ?? new List<SectionStrip>()).Select(s => Strip.Of(s, frame))).ToList();
            var merged = new Piece(
                lead?.Part ?? bed.Wall!, Ordered(frame.ToWorld(ring), lead?.Frame ?? frame), Join(strips, frame, !hole.IsNiche || bed.Through, frame.Height, ring),
                around.SelectMany(p => p.Origins).Distinct(), true);
            _pieces.RemoveAll(around.Contains);
            _pieces.Add(merged);
            return true;
        }

        /// <summary>
        /// Các ô vừa đổi chỗ / đổi hình / mới có: liền tường ở MỌI chỗ cũ trước rồi mới khoét chỗ mới (hai cửa cùng tường dời một lượt không vướng nhau). Còn trong tường cũ → giữ đúng bề ngang người dùng
        /// để (kể cả đã xê vài mm), cao đáy cộng thêm đoạn dời; sang tường khác → theo bề dày và chân tường mới.
        /// </summary>
        public List<SectionHoleChange> Move(IReadOnlyList<SectionHoleMove> moves)
        {
            if (moves is null)
            {
                throw new ArgumentNullException(nameof(moves));
            }

            foreach (SectionHoleMove move in moves)
            {
                _holes.Remove(move.Key);
            }

            var closed = new List<(SectionHoleMove Move, SectionFrame Frame)>();
            foreach (SectionHoleMove move in moves)
            {
                if (move.Before != null && move.From != null && Heal(move.Key, move.Before, move.From) && SectionFrame.Of(move.From) is SectionFrame from)
                {
                    closed.Add((move, from));
                }
            }

            // Ô nào còn ở đúng tường cũ: xét khi mọi chỗ cũ đã liền, chưa khoét chỗ nào.
            var stay = new Dictionary<SectionHoleMove, SectionFrame>();
            foreach ((SectionHoleMove move, SectionFrame from) in closed)
            {
                if (SectionFrame.Of(move.Outline) is SectionFrame to && to.IsParallel(from) && HostOf(to)?.Piece is Piece host && ReferenceEquals(host, HostOf(from)?.Piece))
                {
                    stay[move] = from;
                }
            }

            var result = new List<SectionHoleChange>();
            foreach (SectionHoleMove move in moves)
            {
                bool same = stay.TryGetValue(move, out SectionFrame? from);
                (SectionPart part, List<Vector2> shape) = Cut(move.Key, move.Part, move.Outline, move.Adapt ?? !same);
                if (part.Hole!.Bed != null && same && SectionFrame.Of(shape) is SectionFrame to && to.Y.Dot(from!.Y) > 0)
                {
                    part.Hole.Sill = Short(move.Before!.Hole!.Sill + (to.Origin - from.Origin).Dot(to.Y));
                }
                else if (SillOf(part, shape) is double sill)
                {
                    part.Hole.Sill = sill;
                }

                _holes[move.Key] = (part.Clone(), shape.ToList());
                result.Add(new SectionHoleChange(move.Key, part, shape));
            }

            return result;
        }

        /// <summary>Hốc nhận từ nét có sẵn: miệng là cạnh sát mặt tường nhất.</summary>
        public List<Vector2> Faced(SectionPart part, IReadOnlyList<Vector2> outline)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            return part.IsNiche && part.IsCut && SectionFrame.Of(outline) is SectionFrame frame && HostOf(frame) is Host host
                && Math.Abs(host.X1 + host.Coat1 - frame.Width) < Math.Abs(host.X0 - host.Coat0)
                ? SectionHoles.Flip(outline)
                : outline.ToList();
        }

        /// <summary>Đáy ô cao bao nhiêu so với chân cột tường (qua cả các ô khác ở dưới); ô đứng riêng → null.</summary>
        public double? SillOf(SectionPart hole, IReadOnlyList<Vector2> outline)
        {
            if (!(hole?.Hole?.Bed is SectionBed bed) || !(SectionFrame.Of(outline) is SectionFrame frame))
            {
                return null;
            }

            double low = SectionHoles.CutOf(hole, frame.Height).Low;
            return Short(-Extend((bed.Core0 + bed.Core1) / 2, low, low, frame.ToLocal).Bottom);
        }

        /// <summary>
        /// Sửa một tường đang có cửa: liền cả cột tường, đổi, rồi khoét lại đúng các ô — đổi bề dày hay kiểu ở mảnh nào thì cả tường đổi, cửa theo bề dày mới. Mảnh cùng cột đã sửa trong lượt này → bỏ qua.
        /// </summary>
        /// <param name="change">Nhận dữ liệu + hình tường liền; trả dữ liệu mới + hình mới (null = giữ hình).</param>
        /// <returns>Các ô phải ghi lại.</returns>
        public List<SectionHoleChange> EditWall(int key, Func<SectionPart, List<Vector2>, (SectionPart Part, List<Vector2>? Outline)> change)
        {
            if (change is null)
            {
                throw new ArgumentNullException(nameof(change));
            }

            var result = new List<SectionHoleChange>();
            if (_edited.Contains(key) || !(PieceOf(key) is Piece piece))
            {
                return result;
            }

            List<(int Key, SectionPart Part, List<Vector2> Outline)> holes = Linked(piece).Select(h => (h, _holes[h].Part, _holes[h].Outline)).ToList();
            foreach ((int hole, SectionPart part, List<Vector2> outline) in holes)
            {
                Heal(hole, part, outline, key);
            }

            piece = PieceOf(key)!;
            _edited.UnionWith(piece.Origins);
            (SectionPart next, List<Vector2>? shape) = change(Describe(piece.Part, piece.Ring, piece.Strips), piece.Ring.ToList());
            List<Vector2> ring = shape ?? piece.Ring;
            _pieces.Remove(piece);
            _pieces.Add(new Piece(next, ring, StripsOf(next, ring), piece.Origins, true));
            foreach ((int hole, SectionPart part, List<Vector2> outline) in holes)
            {
                (SectionPart fitted, List<Vector2> fit) = Cut(hole, part, outline, adapt: true);
                result.Add(new SectionHoleChange(hole, fitted, fit));
            }

            return result;
        }

        /// <summary>Tường vừa vẽ chạy qua các ô đang đứng riêng → khoét theo từng ô, ô nhận bề dày của tường.</summary>
        public List<SectionHoleChange> Take(int wall)
        {
            var result = new List<SectionHoleChange>();
            foreach (int key in _holes.Where(h => h.Value.Part.IsCut && h.Value.Part.Hole?.Bed is null).Select(h => h.Key).ToList())
            {
                (SectionPart part, List<Vector2> outline) = _holes[key];
                if (SectionFrame.Of(outline) is SectionFrame frame && HostOf(frame) is Host host && host.Piece.Origins.Contains(wall))
                {
                    (SectionPart fitted, List<Vector2> fit) = Cut(key, part, outline, adapt: true);
                    result.Add(new SectionHoleChange(key, fitted, fit));
                }
            }

            return result;
        }

        /// <summary>Chỗ này đã có đúng tường đó, chỉ là đang bị cửa / hốc khoét (bấm vẽ tường lần nữa không được sinh nét trùng).</summary>
        public bool HasWall(IReadOnlyList<Vector2> outline)
        {
            if (!(SectionFrame.Of(outline) is SectionFrame frame))
            {
                return false;
            }

            var cover = new List<SourcedLoop>();
            foreach (Piece piece in _pieces.Where(p => p.Frame != null && p.Frame.IsParallel(frame)))
            {
                List<Vector2> ring = frame.ToLocal(piece.Ring);
                if (Math.Abs(ring.Min(p => p.X)) <= Tol && Math.Abs(ring.Max(p => p.X) - frame.Width) <= Tol)
                {
                    cover.Add(new SourcedLoop(Counter(ring)));
                }
            }

            if (cover.Count == 0)
            {
                return false;
            }

            foreach ((SectionPart part, List<Vector2> shape) in _holes.Values)
            {
                if (GapOf(part, shape) is List<Vector2> gap)
                {
                    cover.Add(new SourcedLoop(Counter(frame.ToLocal(gap))));
                }
            }

            return PolygonBoolean.TryDifference(new[] { new SourcedLoop(Counter(frame.ToLocal(outline))) }, cover, out List<SourcedRegion> left, Tol)
                && left.Sum(r => r.Area) < frame.Width * frame.Height * 0.005;
        }

        /// <summary>Tường phải ghi lại xuống bản vẽ. Mảnh nào giống tường cũ nhất thì sửa ngay trên tường đó → màu, layer người dùng đã đổi còn nguyên.</summary>
        /// <param name="erased">Tường không còn mảnh nào.</param>
        public List<SectionWallChange> Changes(out List<int> erased)
        {
            List<Piece> changed = _pieces.Where(p => p.Changed).ToList();
            var pairs = new List<(Piece Piece, int Key, double Area)>();
            foreach (Piece piece in changed)
            {
                pairs.AddRange(piece.Origins.Where(_walls.ContainsKey).Select(k => (piece, k, Shared(_walls[k].Outline, piece.Ring))));
            }

            var keys = new Dictionary<Piece, int>();
            var used = new HashSet<int>();
            foreach ((Piece piece, int key, double _) in pairs.OrderByDescending(p => p.Area))
            {
                if (!keys.ContainsKey(piece) && used.Add(key))
                {
                    keys[piece] = key;
                }
            }

            var result = new List<SectionWallChange>();
            foreach (Piece piece in changed)
            {
                bool known = keys.TryGetValue(piece, out int key);
                int from = known ? key : pairs.Where(p => ReferenceEquals(p.Piece, piece)).OrderByDescending(p => p.Area).Select(p => p.Key).DefaultIfEmpty(-1).First();
                List<Vector2> ring = Ordered(piece.Ring, from >= 0 ? SectionFrame.Of(_walls[from].Outline) : piece.Frame);
                SectionPart part = Describe(piece.Part, ring, piece.Strips);
                if (known && SectionShapes.Same(ring, _walls[key].Outline, 1e-6) && JsonCodec.Serialize(part) == JsonCodec.Serialize(_walls[key].Part))
                {
                    continue; // khoét rồi liền lại y như cũ
                }

                part.Id = known ? _walls[key].Part.Id : string.Empty;
                result.Add(new SectionWallChange(known ? key : -1, from, part, ring));
            }

            erased = changed.SelectMany(p => p.Origins).Concat(_gone).Where(k => _walls.ContainsKey(k) && !used.Contains(k)).Distinct().ToList();
            return result;
        }

        private Piece? PieceOf(int key) => _pieces.FirstOrDefault(p => p.Origins.Contains(key));

        /// <summary>Tường chứa ô: cùng phương, ô nằm quá nửa trong bề dày hoàn thiện, chồng nhau nhiều nhất.</summary>
        private Host? HostOf(SectionFrame frame)
        {
            Host? best = null;
            double most = 0;
            foreach (Piece piece in _pieces)
            {
                if (piece.Frame is null || !piece.Frame.IsParallel(frame))
                {
                    continue;
                }

                List<Vector2> ring = frame.ToLocal(piece.Ring);
                double x0 = ring.Min(p => p.X), x1 = ring.Max(p => p.X), coat0 = 0, coat1 = 0;
                foreach (Strip strip in piece.Strips)
                {
                    if (strip.In(frame) is SectionStrip s)
                    {
                        coat0 = s.Thickness < 0 && Math.Abs(s.X - x0) <= Tol ? Math.Max(coat0, -s.Thickness) : coat0;
                        coat1 = s.Thickness > 0 && Math.Abs(s.X - x1) <= Tol ? Math.Max(coat1, s.Thickness) : coat1;
                    }
                }

                double across = Math.Min(x1 + coat1, frame.Width) - Math.Max(x0 - coat0, 0), along = Math.Min(ring.Max(p => p.Y), frame.Height) - Math.Max(ring.Min(p => p.Y), 0);
                if (across < Math.Min(frame.Width, x1 + coat1 - x0 + coat0) * 0.5 || across <= Tol || along <= Near || across * along <= most)
                {
                    continue;
                }

                most = across * along;
                best = new Host(piece, x0, x1, coat0, coat1);
            }

            return best;
        }

        /// <summary>Khoét mọi mảnh tường cùng trục trong tầm ô.</summary>
        private bool Open(SectionPart part, List<Vector2> shape)
        {
            SectionFrame frame = SectionFrame.Of(shape)!;
            SectionBed bed = part.Hole!.Bed!;
            SectionHoleCut cut = SectionHoles.CutOf(part, frame.Height);
            bool through = !part.IsNiche || bed.Through, any = false;
            double low = Math.Min(cut.Low, 0), high = Math.Max(cut.High, frame.Height);
            var loose = new List<SectionStrip>();
            SectionPart? last = null;
            foreach (Piece piece in _pieces.Where(p => p.Frame != null && p.Frame.IsParallel(frame)).ToList())
            {
                List<Vector2> ring = frame.ToLocal(piece.Ring);
                double x0 = ring.Min(p => p.X), x1 = ring.Max(p => p.X);
                if (Math.Min(x1, bed.Core1) - Math.Max(x0, bed.Core0) < Math.Min(x1 - x0, bed.Core1 - bed.Core0) * 0.5 || ring.Max(p => p.Y) <= low + Tol || ring.Min(p => p.Y) >= high - Tol)
                {
                    continue;
                }

                List<Vector2> knife = SectionShapes.Rect(Math.Min(x0, bed.Core0) - Over, through ? Math.Max(x1, bed.Core1) + Over : bed.Core1, cut.Low, cut.High);
                if (!PolygonBoolean.TryDifference(new[] { new SourcedLoop(Counter(ring)) }, new[] { new SourcedLoop(knife) }, out List<SourcedRegion> left, Tol))
                {
                    continue;
                }

                List<(List<Vector2> Ring, List<Strip> Strips)> rest = left.Where(r => r.Holes.Count == 0 && r.Area > Near).Select(r => (r.Outer.Points, new List<Strip>())).ToList();
                foreach (SectionStrip strip in piece.Strips.Select(s => s.In(frame)).Where(s => s != null).SelectMany(s => Remaining(s!, frame.Height, through)))
                {
                    List<Strip>? owner = rest.Select(r => (r.Strips, Along: Beside(r.Ring, strip))).Where(r => r.Along > Tol).OrderByDescending(r => r.Along).Select(r => r.Strips).FirstOrDefault();
                    if (owner != null)
                    {
                        owner.Add(Strip.Of(strip, frame));
                    }
                    else
                    {
                        loose.Add(strip);
                    }
                }

                _pieces.Remove(piece);
                _pieces.AddRange(rest.Select(r => new Piece(piece.Part, Ordered(frame.ToWorld(r.Ring), piece.Frame), r.Strips, piece.Origins, true)));
                if (rest.Count == 0)
                {
                    _gone.UnionWith(piece.Origins);
                    last = piece.Part.Clone();
                    last.Layers.Clear();
                    last.Id = string.Empty;
                }

                any = true;
            }

            bed.Coats = loose.Count > 0 ? loose : null;
            bed.Wall = Needs(part, cut).Count == 0 ? last : null;
            return any;
        }

        /// <summary>Phần còn lại của một dải vữa sau khi hở đúng cao ô; mặt sau lưng hốc không bị hở.</summary>
        private static IEnumerable<SectionStrip> Remaining(SectionStrip strip, double height, bool through)
        {
            if (!through && strip.Thickness > 0)
            {
                yield return strip;
                yield break;
            }

            foreach ((double from, double to) in new[] { (strip.From, Math.Min(strip.To, 0)), (Math.Max(strip.From, height), strip.To) })
            {
                if (to - from > Tol)
                {
                    yield return new SectionStrip { X = Fine(strip.X), From = Fine(from), To = Fine(to), Thickness = Fine(strip.Thickness) };
                }
            }
        }

        /// <summary>Cạnh mà tường phải đang ôm quanh chỗ hở (hệ trục của ô): trên, dưới, đáy hốc — chỉ những phía lúc khoét còn tường.</summary>
        private static List<Segment2> Needs(SectionPart hole, SectionHoleCut cut)
        {
            SectionBed bed = hole.Hole!.Bed!;
            var needs = new List<Segment2>();
            if (bed.Above - (cut.High - cut.Height) > SectionHoles.MinRest)
            {
                needs.Add(new Segment2(new Vector2(bed.Core0, cut.High), new Vector2(bed.Core1, cut.High)));
            }

            if (bed.Below + cut.Low > SectionHoles.MinRest)
            {
                needs.Add(new Segment2(new Vector2(bed.Core0, cut.Low), new Vector2(bed.Core1, cut.Low)));
            }

            if (hole.IsNiche && !bed.Through)
            {
                needs.Add(new Segment2(new Vector2(bed.Core1, cut.Low), new Vector2(bed.Core1, cut.High)));
            }

            return needs;
        }

        /// <summary>Các mảnh tường đang ôm quanh chỗ hở; thiếu một phía → null.</summary>
        private List<Piece>? Around(SectionPart hole, SectionFrame frame, SectionHoleCut cut)
        {
            var result = new List<Piece>();
            foreach (Segment2 need in Needs(hole, cut))
            {
                Piece? holder = Holder(need, frame);
                if (holder is null)
                {
                    return null;
                }

                if (!result.Contains(holder))
                {
                    result.Add(holder);
                }
            }

            return result;
        }

        private Piece? Holder(Segment2 need, SectionFrame frame) =>
            _pieces.Where(p => p.Frame != null && p.Frame.IsParallel(frame))
                .Select(p => (Piece: p, Length: Covered(frame.ToLocal(p.Ring), need)))
                .Where(p => p.Length >= need.Length * 0.9).OrderByDescending(p => p.Length).Select(p => p.Piece).FirstOrDefault();

        /// <summary>Ô nối với mảnh tường này, trực tiếp hoặc qua mảnh khác của cùng cột.</summary>
        private List<int> Linked(Piece piece)
        {
            var found = new List<int>();
            var group = new List<Piece> { piece };
            for (bool more = true; more;)
            {
                more = false;
                foreach (KeyValuePair<int, (SectionPart Part, List<Vector2> Outline)> hole in _holes)
                {
                    if (found.Contains(hole.Key) || hole.Value.Part.Hole?.Bed is null || !(SectionFrame.Of(hole.Value.Outline) is SectionFrame frame))
                    {
                        continue;
                    }

                    List<Piece> holders = Needs(hole.Value.Part, SectionHoles.CutOf(hole.Value.Part, frame.Height)).Select(n => Holder(n, frame)).Where(p => p != null).Select(p => p!).ToList();
                    if (holders.Any(group.Contains))
                    {
                        found.Add(hole.Key);
                        group.AddRange(holders.Where(p => !group.Contains(p)));
                        more = true;
                    }
                }
            }

            return found;
        }

        /// <summary>Kéo khoảng [from, to] trên đường đứng x ra hết phần tường + chỗ ô nối liền nhau.</summary>
        /// <param name="map">Đưa điểm bản vẽ về hệ trục đang dò.</param>
        private (double Bottom, double Top) Extend(double x, double from, double to, Func<Vector2, Vector2> map)
        {
            IEnumerable<List<Vector2>> gaps = _holes.Values.Select(h => GapOf(h.Part, h.Outline)).Where(g => g != null).Select(g => g!);
            List<(double Y0, double Y1)> spans = _pieces.Select(p => p.Ring).Concat(gaps).SelectMany(r => Spans(r.Select(map).ToList(), x)).ToList();
            for (bool more = true; more;)
            {
                more = false;
                foreach ((double y0, double y1) in spans)
                {
                    if (y0 <= to + Near && y1 >= from - Near && (y0 < from - Tol || y1 > to + Tol))
                    {
                        from = Math.Min(from, y0);
                        to = Math.Max(to, y1);
                        more = true;
                    }
                }
            }

            return (from, to);
        }

        /// <summary>Chỗ lõi tường đang hở của một ô (kể cả lanh tô, vữa bọc); ô đứng riêng → null.</summary>
        private static List<Vector2>? GapOf(SectionPart part, List<Vector2> outline)
        {
            if (!(part.Hole?.Bed is SectionBed bed) || !(SectionFrame.Of(outline) is SectionFrame frame))
            {
                return null;
            }

            SectionHoleCut cut = SectionHoles.CutOf(part, frame.Height);
            return frame.Rect(bed.Core0, bed.Core1, cut.Low, cut.High);
        }

        /// <summary>Tường còn lại dưới đáy / trên đỉnh ô, lấy chỗ ít nhất.</summary>
        private static (double Below, double Above) Rest(List<Vector2> ring, IEnumerable<double> stations, double height)
        {
            double below = double.MaxValue, above = double.MaxValue;
            foreach (double x in stations)
            {
                List<(double Y0, double Y1)> spans = Spans(ring, x).Where(s => s.Y1 > Tol && s.Y0 < height - Tol).ToList();
                if (spans.Count > 0)
                {
                    below = Math.Min(below, Math.Max(0, -spans.Min(s => s.Y0)));
                    above = Math.Min(above, Math.Max(0, spans.Max(s => s.Y1) - height));
                }
            }

            return below < double.MaxValue ? (below, above) : (0, 0);
        }

        /// <summary>Đường đứng x đi qua hình ở những khoảng cao nào.</summary>
        private static List<(double Y0, double Y1)> Spans(IReadOnlyList<Vector2> ring, double x)
        {
            var cuts = new List<double>();
            for (int i = 0; i < ring.Count; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % ring.Count];
                if (a.X > x != b.X > x)
                {
                    cuts.Add(a.Y + ((x - a.X) * (b.Y - a.Y) / (b.X - a.X)));
                }
            }

            cuts.Sort();
            return Enumerable.Range(0, cuts.Count / 2).Select(i => (cuts[2 * i], cuts[(2 * i) + 1])).ToList();
        }

        /// <summary>Vữa hai mặt nối qua chỗ ô: đoạn dừng ở đáy ô + đoạn bắt đầu ở đỉnh ô → một dải; chỉ còn một đoạn → kéo dài hết ô.</summary>
        private static List<Strip> Join(List<Strip> strips, SectionFrame frame, bool through, double height, List<Vector2> ring)
        {
            var result = new List<Strip>();
            var open = new List<SectionStrip>();
            foreach (Strip strip in strips)
            {
                if (strip.In(frame) is SectionStrip s && (through || s.Thickness < 0))
                {
                    open.Add(s);
                }
                else
                {
                    result.Add(strip);
                }
            }

            double low = ring.Min(p => p.Y), high = ring.Max(p => p.Y);
            foreach (IGrouping<(double, int), SectionStrip> face in open.GroupBy(s => (Math.Round(s.X), Math.Sign(s.Thickness))))
            {
                List<SectionStrip> all = face.OrderBy(s => s.From).ToList();
                SectionStrip? under = all.FirstOrDefault(s => Math.Abs(s.To) <= Near), over = all.FirstOrDefault(s => Math.Abs(s.From - height) <= Near);
                if (under != null && over != null && Math.Abs(under.Thickness - over.Thickness) <= Tol)
                {
                    under.To = over.To;
                    all.Remove(over);
                }
                else if (under != null)
                {
                    under.To = Math.Max(under.To, Math.Min(height, high));
                }
                else if (over != null)
                {
                    over.From = Math.Min(over.From, Math.Max(0, low));
                }

                result.AddRange(all.Select(s => Strip.Of(s, frame)));
            }

            return result;
        }

        /// <summary>Dữ liệu của mảnh: số đo và các dải vữa theo đúng cạnh của hình mới.</summary>
        private static SectionPart Describe(SectionPart part, List<Vector2> ring, List<Strip> strips)
        {
            SectionPart result = part.Clone();
            result.Layers = strips.Select(s => SectionShapes.LayerOn(ring, s.A, s.B, s.Toward)).Where(l => l != null).Select(l => l!)
                .GroupBy(l => l.Key).Select(g => g.First()).OrderBy(l => l.Key, StringComparer.Ordinal).ToList();
            foreach (SectionLayer layer in result.Layers)
            {
                layer.Thickness = Short(layer.Thickness);
            }

            if (SectionFrame.Of(ring) is SectionFrame frame)
            {
                result.Width = Short(frame.Width);
                result.Height = Short(frame.Height);
            }

            return result;
        }

        private static List<Strip> StripsOf(SectionPart part, IReadOnlyList<Vector2> ring) =>
            part.Layers.Select(l => SectionShapes.Layer(part.Kind, ring, l)).Where(p => p != null).Select(p => new Strip(p![0], p[1], p[3] - p[0])).ToList();

        /// <summary>
        /// Đỉnh theo quy ước của tường (<see cref="SectionShapes"/>): bắt đầu ở cạnh thấp nhất tính theo hệ trục của tường gốc, đi về bên phải của nó — mặt trái, mặt phải không đổi sau khi khoét.
        /// </summary>
        private static List<Vector2> Ordered(List<Vector2> ring, SectionFrame? own)
        {
            List<Vector2> points = Polyline2.RemoveDuplicates(ring, true);
            if (own is null || points.Count < 3)
            {
                return points;
            }

            List<Vector2> local = Counter(own.ToLocal(points));
            int n = local.Count;
            int start = Enumerable.Range(0, n).Where(i => local[(i + 1) % n].X > local[i].X + Tol)
                .OrderBy(i => Math.Round(local[i].Y + local[(i + 1) % n].Y, 1)).ThenBy(i => local[i].X).DefaultIfEmpty(0).First();
            return own.ToWorld(Enumerable.Range(0, n).Select(i => local[(start + i) % n]));
        }

        private static List<Vector2> Counter(List<Vector2> ring) => Polyline2.SignedArea(ring) < 0 ? Enumerable.Reverse(ring).ToList() : ring;

        /// <summary>Diện tích chung của hai hình.</summary>
        private static double Shared(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b)
        {
            if (a.Min(p => p.X) >= b.Max(p => p.X) || b.Min(p => p.X) >= a.Max(p => p.X) || a.Min(p => p.Y) >= b.Max(p => p.Y) || b.Min(p => p.Y) >= a.Max(p => p.Y))
            {
                return 0;
            }

            double whole = Math.Abs(Polyline2.SignedArea(a));
            return PolygonBoolean.TryDifference(new[] { new SourcedLoop(Counter(a.ToList())) }, new[] { new SourcedLoop(Counter(b.ToList())) }, out List<SourcedRegion> left, Tol)
                ? whole - left.Sum(r => r.Area)
                : 0;
        }

        /// <summary>Phần của đoạn nằm trên biên hình.</summary>
        private static double Covered(List<Vector2> ring, Segment2 line)
        {
            Vector2 way = line.Direction, normal = way.PerpendicularLeft();
            double sum = 0;
            for (int i = 0; i < ring.Count; i++)
            {
                Vector2 a = ring[i] - line.Start, b = ring[(i + 1) % ring.Count] - line.Start;
                if (Math.Abs(a.Dot(normal)) <= Near && Math.Abs(b.Dot(normal)) <= Near)
                {
                    sum += Math.Max(0, Math.Min(line.Length, Math.Max(a.Dot(way), b.Dot(way))) - Math.Max(0, Math.Min(a.Dot(way), b.Dot(way))));
                }
            }

            return sum;
        }

        /// <summary>Dải vữa chạm mặt hình dài bao nhiêu.</summary>
        private static double Beside(List<Vector2> ring, SectionStrip strip) => Covered(ring, new Segment2(new Vector2(strip.X, strip.From), new Vector2(strip.X, strip.To)));

        private static double Outside(double value, double low, double high) => value < low ? low - value : value > high ? value - high : 0;

        private static double Short(double value) => Math.Round(value, 1);

        private static double Fine(double value) => Math.Round(value, 3);

        /// <summary>Dải vữa: chân trên mặt tường, <see cref="Toward"/> = hướng ra ngoài × bề dày.</summary>
        private readonly struct Strip
        {
            public Strip(Vector2 a, Vector2 b, Vector2 toward)
            {
                A = a;
                B = b;
                Toward = toward;
            }

            public Vector2 A { get; }

            public Vector2 B { get; }

            public Vector2 Toward { get; }

            public static Strip Of(SectionStrip strip, SectionFrame frame) =>
                new Strip(frame.ToWorld(new Vector2(strip.X, strip.From)), frame.ToWorld(new Vector2(strip.X, strip.To)), frame.X * strip.Thickness);

            /// <summary>Theo hệ trục của ô; dải không đứng song song mặt ô → null.</summary>
            public SectionStrip? In(SectionFrame frame)
            {
                Vector2 a = frame.ToLocal(A), b = frame.ToLocal(B);
                double across = Toward.Dot(frame.X);
                return Math.Abs(a.X - b.X) > Tol || Math.Abs(across) < Toward.Length * 0.999
                    ? null
                    : new SectionStrip { X = (a.X + b.X) / 2, From = Math.Min(a.Y, b.Y), To = Math.Max(a.Y, b.Y), Thickness = across };
            }
        }

        private readonly struct Host
        {
            public Host(Piece piece, double x0, double x1, double coat0, double coat1)
            {
                Piece = piece;
                X0 = x0;
                X1 = x1;
                Coat0 = coat0;
                Coat1 = coat1;
            }

            public Piece Piece { get; }

            public double X0 { get; }

            public double X1 { get; }

            public double Coat0 { get; }

            public double Coat1 { get; }
        }

        private sealed class Piece
        {
            public Piece(SectionPart part, List<Vector2> ring, List<Strip> strips, IEnumerable<int> origins, bool changed)
            {
                Part = part;
                Ring = ring;
                Strips = strips;
                Origins = origins.ToList();
                Changed = changed;
                Frame = part.IsCut ? SectionFrame.Of(ring) : null; // tường vừa đổi sang nét thấy: không còn gì để khoét
            }

            public SectionPart Part { get; }

            public List<Vector2> Ring { get; }

            public List<Strip> Strips { get; }

            /// <summary>Tường trên bản vẽ đã góp vào mảnh này.</summary>
            public List<int> Origins { get; }

            public bool Changed { get; }

            public SectionFrame? Frame { get; }
        }
    }
}
