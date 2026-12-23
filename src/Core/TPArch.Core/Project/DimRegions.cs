using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Project
{
    /// <summary>Một dim của bộ dim quét chọn: khóa đoạn đo + handle + chữ ký lúc tool vẽ (để biết người dùng đã sửa tay hay chưa).</summary>
    [DataContract]
    public sealed class DimRegionItem
    {
        public DimRegionItem()
        {
            SetDefaults();
        }

        /// <summary>Khóa đoạn đo: "&lt;phía&gt;&lt;hàng&gt;/&lt;đầu&gt;&gt;&lt;cuối&gt;" (mm, so với gốc bộ) — <see cref="DimRegionRules.Key"/>.</summary>
        [DataMember(Name = "key", Order = 1)]
        public string Key { get; set; } = null!;

        [DataMember(Name = "handle", Order = 2)]
        public long Handle { get; set; }

        /// <summary>Chữ ký Ý ĐỊNH của tool (chỗ đường dim, chân gióng, chỗ chữ — so với gốc bộ): đổi → vẽ lại dim này.</summary>
        [DataMember(Name = "sig", Order = 3)]
        public string Sig { get; set; } = null!;

        /// <summary>Vân tay HÌNH lúc tool vẽ, không phụ thuộc chỗ đặt (<see cref="DimRegionRules.Shape"/>): hình hiện tại khác → người dùng đã sửa tay.</summary>
        [DataMember(Name = "shape", Order = 4)]
        public string Shape { get; set; } = null!;

        /// <summary>Điểm gốc gióng thứ nhất lúc tool vẽ (toạ độ thật) — dim bị dời riêng (không cùng cả mặt bằng) = sửa tay.</summary>
        [DataMember(Name = "ax", Order = 5)]
        public double AnchorX { get; set; }

        [DataMember(Name = "ay", Order = 6)]
        public double AnchorY { get; set; }

        public Vector2 Anchor => new Vector2(AnchorX, AnchorY);

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        private void SetDefaults()
        {
            Key = string.Empty;
            Sig = string.Empty;
            Shape = string.Empty;
        }
    }

    /// <summary>
    /// Bộ dim quét chọn (V8a, spec <c>docs/specs/project/annotate-free.md</c> mục 1 — người dùng chốt 08/12: "Quét chọn vùng", "Tự theo, giữ chỗ sửa tay"): các đối tượng đã
    /// quét + các dim AutoCAD RỜI tool đã vẽ cho chúng. Không cần lưới, không cần tầng. Lưu trong NOD <see cref="DimRegionRules.NodKey"/>.
    /// </summary>
    [DataContract]
    public sealed class DimRegion
    {
        public DimRegion()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Handle các đối tượng đã quét (tường, cột, nét / block CAD).</summary>
        [DataMember(Name = "members", Order = 2)]
        public List<long> Members { get; set; } = null!;

        /// <summary>Các phía có dim: chữ trong "BTLR" (<see cref="DimSides"/>).</summary>
        [DataMember(Name = "sides", Order = 3)]
        public string Sides { get; set; } = null!;

        /// <summary>Góc khung dim so với trục X thật (radian) — UCS lúc quét.</summary>
        [DataMember(Name = "angle", Order = 4)]
        public double Angle { get; set; }

        /// <summary>true = đứng yên: không tự theo khi đối tượng đổi, tới khi bấm Cập nhật / Gốc trên mini panel (23/12 — bỏ nút gạt; bản cũ đặt Riêng vẫn đọc). Mặc định tự theo.</summary>
        [DataMember(Name = "own", Order = 5, EmitDefaultValue = false)]
        public bool Own { get; set; }

        [DataMember(Name = "items", Order = 6)]
        public List<DimRegionItem> Items { get; set; } = null!;

        /// <summary>Khóa các đoạn người dùng đã XÓA dim — không vẽ lại tới khi đoạn đo đổi.</summary>
        [DataMember(Name = "removed", Order = 7)]
        public List<string> Removed { get; set; } = null!;

        /// <summary>Gốc của khóa đoạn đo (toạ độ khung): chỉ dời khi cả mặt bằng dời nguyên khối → khóa không đổi khi một tường đổi chỗ.</summary>
        [DataMember(Name = "ox", Order = 8)]
        public double OriginX { get; set; }

        [DataMember(Name = "oy", Order = 9)]
        public double OriginY { get; set; }

        /// <summary>Khung bao (toạ độ khung) lúc vẽ lần gần nhất — nhận biết dời nguyên khối.</summary>
        [DataMember(Name = "minX", Order = 10)]
        public double MinX { get; set; }

        [DataMember(Name = "minY", Order = 11)]
        public double MinY { get; set; }

        [DataMember(Name = "maxX", Order = 12)]
        public double MaxX { get; set; }

        [DataMember(Name = "maxY", Order = 13)]
        public double MaxY { get; set; }

        public Vector2 Origin => new Vector2(OriginX, OriginY);

        public bool Follows => !Own;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Members ??= new List<long>();
            Items ??= new List<DimRegionItem>();
            Removed ??= new List<string>();
            Sides = DimRegionRules.NormalizeSides(Sides);
        }

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("N");
            Members = new List<long>();
            Sides = DimSides.All;
            Items = new List<DimRegionItem>();
            Removed = new List<string>();
        }
    }

    /// <summary>Mọi bộ dim quét chọn của bản vẽ (một XRecord trong NOD).</summary>
    [DataContract]
    public sealed class DimRegionSet
    {
        public DimRegionSet()
        {
            Regions = new List<DimRegion>();
        }

        [DataMember(Name = "regions", Order = 1)]
        public List<DimRegion> Regions { get; set; }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Regions ??= new List<DimRegion>();
    }

    /// <summary>Một dim tool MUỐN có (toạ độ khung của bộ): đoạn đo a → b dọc hàng, đường dim tại <see cref="Line"/>.</summary>
    public sealed class DimWanted
    {
        public string Key { get; set; } = string.Empty;

        public string Sig { get; set; } = string.Empty;

        /// <summary>true = dim nằm ngang (đo theo X của khung).</summary>
        public bool Horizontal { get; set; }

        public double A { get; set; }

        public double B { get; set; }

        /// <summary>Toạ độ ngang hàng của đường dim.</summary>
        public double Line { get; set; }

        /// <summary>Toạ độ ngang hàng của gốc gióng (chân gióng 1 × dimspace về phía hình).</summary>
        public double Foot { get; set; }

        /// <summary>Chỗ chữ dọc hàng; bằng giữa đoạn + <see cref="TextRow"/> = 0 → để AutoCAD tự đặt.</summary>
        public double TextAt { get; set; }

        public int TextRow { get; set; }

        public bool TextMoved => TextRow > 0 || Math.Abs(TextAt - ((A + B) / 2)) > AnnotationRules.Merge;

        /// <summary>Điểm (dọc hàng, ngang hàng) → toạ độ khung.</summary>
        public Vector2 Point(double along, double across) => Horizontal ? new Vector2(along, across) : new Vector2(across, along);
    }

    /// <summary>Trạng thái hiện tại của một dim đã vẽ (đọc từ bản vẽ).</summary>
    public sealed class DimItemState
    {
        public DimItemState(string shape, Vector2 anchor, double rotation = double.NaN)
        {
            Shape = shape ?? string.Empty;
            Anchor = anchor;
            Rotation = rotation;
        }

        public string Shape { get; }

        public Vector2 Anchor { get; }

        /// <summary>Góc của dim (radian) — nhận biết cả cụm bị xoay; NaN = không biết.</summary>
        public double Rotation { get; }
    }

    /// <summary>Việc phải làm để bộ dim khớp mô hình (<see cref="DimRegionRules.Reconcile"/>).</summary>
    public sealed class DimPlan
    {
        /// <summary>Dim giữ nguyên (kể cả dim sửa tay còn đoạn đo) — đã cập nhật điểm neo khi dời nguyên khối.</summary>
        public List<DimRegionItem> Keep { get; } = new List<DimRegionItem>();

        /// <summary>Handle dim tool vẽ phải xóa (đoạn đo hết còn / đổi chỗ).</summary>
        public List<long> Erase { get; } = new List<long>();

        /// <summary>Dim phải vẽ mới.</summary>
        public List<DimWanted> Create { get; } = new List<DimWanted>();

        /// <summary>Handle dim sửa tay mà đoạn đo hết còn → thả thành dim thường (gỡ dấu của bộ, KHÔNG xóa).</summary>
        public List<long> Release { get; } = new List<long>();

        /// <summary>Khóa các đoạn người dùng đã xóa dim (còn hiệu lực).</summary>
        public List<string> Removed { get; } = new List<string>();

        /// <summary>Số dim sửa tay được giữ.</summary>
        public int Hand { get; set; }

        public bool Changes => Erase.Count > 0 || Create.Count > 0 || Release.Count > 0;
    }

    /// <summary>Luật bộ dim quét chọn — thuần, test <c>DimRegionsTests</c>.</summary>
    public static class DimRegionRules
    {
        public const string NodKey = "TPA_DIM_REGIONS";

        /// <summary>Dấu XData trên từng dim của bộ (giá trị: mã bộ) — bấm dim → mini panel Bộ dim.</summary>
        public const string XDataApp = "TPA_DIMSET";

        /// <summary>Trục cách khung bao vùng quét quá mức này (mm) thì không tính là trục của vùng.</summary>
        public const double AxisReach = 1500;

        /// <summary>Hai điểm neo lệch dưới mức này (mm) coi là không dời.</summary>
        public const double Still = 0.5;

        public static readonly EnvelopeSerializer<DimRegionSet> Serializer = new EnvelopeSerializer<DimRegionSet>("tpa.dimregions", 1);

        /// <summary>Chỉ giữ chữ B / T / L / R, không lặp, đúng thứ tự "BTLR"; rỗng → đủ 4 phía.</summary>
        public static string NormalizeSides(string? sides)
        {
            string upper = (sides ?? string.Empty).ToUpperInvariant();
            string result = new string(DimSides.All.Where(c => upper.IndexOf(c) >= 0).ToArray());
            return result.Length == 0 ? DimSides.All : result;
        }

        /// <summary>Bật / tắt một phía; không cho tắt hết (phía cuối cùng giữ nguyên).</summary>
        public static string ToggleSide(string? sides, char side)
        {
            string current = NormalizeSides(sides);
            char s = char.ToUpperInvariant(side);
            if (DimSides.All.IndexOf(s) < 0)
            {
                return current;
            }

            if (current.IndexOf(s) < 0)
            {
                return NormalizeSides(current + s);
            }

            return current.Length == 1 ? current : current.Replace(s.ToString(), string.Empty);
        }

        /// <summary>Toạ độ thật → toạ độ khung (xoay −<paramref name="angle"/> quanh gốc toạ độ).</summary>
        public static Vector2 ToFrame(Vector2 world, double angle) => Rotate(world, -angle);

        public static Vector2 ToWorld(Vector2 frame, double angle) => Rotate(frame, angle);

        /// <summary>
        /// Toạ độ các trục lưới đi qua vùng (toạ độ khung): Xs = trục chạy dọc Y (dim phía dưới / trên đo giữa chúng), Ys = trục chạy dọc X. Chỉ trục thẳng, song song phương
        /// khung (lệch ≤ 0,5°), cách khung bao vùng không quá <paramref name="reach"/> và có đoạn nằm ngang tầm vùng.
        /// </summary>
        public static (List<double> Xs, List<double> Ys) AxisStations(IEnumerable<Segment2>? axes, Vector2 min, Vector2 max, double reach = AxisReach)
        {
            var xs = new List<double>();
            var ys = new List<double>();
            double tolerance = Math.Sin(Angles.ToRadians(0.5));
            foreach (Segment2 axis in axes ?? Array.Empty<Segment2>())
            {
                Vector2 d = axis.End - axis.Start;
                double length = d.Length;
                if (length <= AnnotationRules.Merge)
                {
                    continue;
                }

                if (Math.Abs(d.X) <= tolerance * length)
                {
                    double x = (axis.Start.X + axis.End.X) / 2;
                    double lo = Math.Min(axis.Start.Y, axis.End.Y), hi = Math.Max(axis.Start.Y, axis.End.Y);
                    if (x >= min.X - reach && x <= max.X + reach && hi >= min.Y && lo <= max.Y)
                    {
                        xs.Add(x);
                    }
                }
                else if (Math.Abs(d.Y) <= tolerance * length)
                {
                    double y = (axis.Start.Y + axis.End.Y) / 2;
                    double lo = Math.Min(axis.Start.X, axis.End.X), hi = Math.Max(axis.Start.X, axis.End.X);
                    if (y >= min.Y - reach && y <= max.Y + reach && hi >= min.X && lo <= max.X)
                    {
                        ys.Add(y);
                    }
                }
            }

            return (Distinct(xs), Distinct(ys));
        }

        /// <summary>Khóa đoạn đo: phía + hàng + hai đầu (mm tròn, so với gốc bộ theo phương đo).</summary>
        public static string Key(string side, int layer, double a, double b, double origin) =>
            (side ?? string.Empty) + layer.ToString(CultureInfo.InvariantCulture) + "/" + Number(a - origin, "0") + ">" + Number(b - origin, "0");

        /// <summary>
        /// Các dim tool muốn có từ các chuỗi <paramref name="chains"/> (toạ độ khung): mỗi cặp điểm liền nhau một dim; chân gióng <paramref name="foot"/> (1 × dimspace) về phía
        /// hình; chỗ chữ đoạn ngắn theo <see cref="AnnotationRules.DimTextPositions"/>. Khóa + chữ ký tính so với <paramref name="origin"/> (dời nguyên khối → không đổi).
        /// </summary>
        public static List<DimWanted> Wanted(IEnumerable<DimChain>? chains, Vector2 origin, double foot, double textHeight)
        {
            var result = new List<DimWanted>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (DimChain chain in chains ?? Array.Empty<DimChain>())
            {
                double along = chain.Horizontal ? origin.X : origin.Y;
                double across = chain.Horizontal ? origin.Y : origin.X;
                List<(double At, int Row)> texts = AnnotationRules.DimTextPositions(chain.Stations, textHeight);
                for (int i = 0; i + 1 < chain.Stations.Count; i++)
                {
                    double a = chain.Stations[i];
                    double b = chain.Stations[i + 1];
                    string key = Key(chain.Side, chain.Layer, a, b, along);
                    if (!seen.Add(key))
                    {
                        continue;
                    }

                    (double at, int row) = texts[i];
                    double footAt = chain.Line + (chain.Toward * foot);
                    result.Add(new DimWanted
                    {
                        Key = key,
                        Horizontal = chain.Horizontal,
                        A = a,
                        B = b,
                        Line = chain.Line,
                        Foot = footAt,
                        TextAt = at,
                        TextRow = row,
                        Sig = string.Join(";", Number(a - along, "0.#"), Number(b - along, "0.#"), Number(chain.Line - across, "0.#"), Number(footAt - across, "0.#"),
                            Number(at - along, "0.#"), row.ToString(CultureInfo.InvariantCulture)),
                    });
                }
            }

            return result;
        }

        /// <summary>
        /// Cả vùng dời NGUYÊN KHỐI: khung bao giữ cỡ, chỉ đổi chỗ → vectơ dời (toạ độ khung); không thì <see cref="Vector2.Zero"/>. Bộ chưa vẽ lần nào → Zero.
        /// </summary>
        public static Vector2 WholeMove(DimRegion region, Vector2 min, Vector2 max)
        {
            if (region is null || region.Items.Count == 0)
            {
                return Vector2.Zero;
            }

            bool sameSize = Math.Abs((max.X - min.X) - (region.MaxX - region.MinX)) <= AnnotationRules.Merge
                && Math.Abs((max.Y - min.Y) - (region.MaxY - region.MinY)) <= AnnotationRules.Merge;
            var shift = new Vector2(min.X - region.MinX, min.Y - region.MinY);
            return sameSize && shift.Length > Still ? shift : Vector2.Zero;
        }

        /// <summary>Hai góc lệch dưới mức này (radian, ~0,03°) coi là bằng nhau khi nhận biết cả cụm bị xoay.</summary>
        public const double TurnTolerance = 5e-4;

        /// <summary>
        /// Handle các dim còn trên bản vẽ mà KHÁC lúc tool vẽ (hình hoặc chỗ); <paramref name="alive"/> = số dim còn trên bản vẽ. <paramref name="moveWorld"/>: vectơ dời
        /// nguyên khối (dim dời đúng vectơ này coi như chưa đụng).
        /// </summary>
        public static HashSet<long> ChangedDims(DimRegion region, IReadOnlyDictionary<long, DimItemState>? states, Vector2 moveWorld, out int alive)
        {
            var changed = new HashSet<long>();
            alive = 0;
            if (region is null || states is null)
            {
                return changed;
            }

            foreach (DimRegionItem item in region.Items)
            {
                if (!states.TryGetValue(item.Handle, out DimItemState? state) || state is null)
                {
                    continue;
                }

                alive++;
                bool samePlace = state.Anchor.DistanceTo(item.Anchor + moveWorld) <= Still || state.Anchor.DistanceTo(item.Anchor) <= Still;
                if (!samePlace || !string.Equals(state.Shape, item.Shape, StringComparison.Ordinal))
                {
                    changed.Add(item.Handle);
                }
            }

            return changed;
        }

        /// <summary>
        /// PHẦN LỚN dim của bộ (ít nhất 2 và từ một nửa trở lên) cùng khác lúc tool vẽ — dấu hiệu cả cụm vừa bị biến đổi cùng lúc (ROTATE / MIRROR / SCALE cả hình kèm dim;
        /// người dùng có thể quét sót vài dim), không phải sửa tay từng dim.
        /// </summary>
        public static bool BulkChange(int changed, int alive) => changed >= 2 && changed * 2 >= alive;

        /// <summary>
        /// Góc xoay CHUNG của các dim <paramref name="only"/> (null = mọi dim còn trên bản vẽ) so với lúc tool vẽ (radian, [0, 2π)): dim phía Dưới / Trên vốn theo
        /// <see cref="DimRegion.Angle"/>, Trái / Phải vuông góc với nó. Không đều nhau (sửa tay, MIRROR), không dim nào biết góc, hoặc không xoay → 0.
        /// </summary>
        public static double CommonTurn(DimRegion region, IReadOnlyDictionary<long, DimItemState>? states, ICollection<long>? only = null)
        {
            if (region is null || states is null)
            {
                return 0;
            }

            double? turn = null;
            foreach (DimRegionItem item in region.Items)
            {
                if ((only != null && !only.Contains(item.Handle))
                    || !states.TryGetValue(item.Handle, out DimItemState? state) || state is null || double.IsNaN(state.Rotation) || item.Key.Length == 0)
                {
                    continue;
                }

                bool horizontal = item.Key[0] == DimSides.Bottom[0] || item.Key[0] == DimSides.Top[0];
                double d = Angles.Normalize(state.Rotation - region.Angle - (horizontal ? 0 : Math.PI / 2));
                if (turn is null)
                {
                    turn = d;
                }
                else if (AngleGap(turn.Value, d) > TurnTolerance)
                {
                    return 0;
                }
            }

            return turn is null || AngleGap(turn.Value, 0) <= TurnTolerance ? 0 : turn.Value;
        }

        /// <summary>
        /// "Nhận lại" bộ dim sau khi cả cụm bị biến đổi (mục 29): hình + chỗ hiện tại của từng dim thành hình tool vẽ (không còn bị coi là sửa tay), gốc khóa đoạn đo đi theo
        /// khung bao mới <paramref name="min"/> / <paramref name="max"/> (toạ độ khung — người gọi đã đổi <see cref="DimRegion.Angle"/> nếu cụm bị xoay). Có
        /// <paramref name="changed"/>: chỉ nhận lại các dim đó; dim còn lại (người dùng quét sót, đứng lại chỗ cũ) bị xóa chữ ký → tool vẽ lại nó ở chỗ mới.
        /// </summary>
        public static void Rebase(DimRegion region, IReadOnlyDictionary<long, DimItemState> states, Vector2 min, Vector2 max, ICollection<long>? changed = null)
        {
            if (region is null)
            {
                throw new ArgumentNullException(nameof(region));
            }

            foreach (DimRegionItem item in region.Items)
            {
                if (states is null || !states.TryGetValue(item.Handle, out DimItemState? state) || state is null)
                {
                    continue;
                }

                if (changed != null && !changed.Contains(item.Handle))
                {
                    item.Sig = string.Empty;
                    continue;
                }

                item.Shape = state.Shape;
                item.AnchorX = state.Anchor.X;
                item.AnchorY = state.Anchor.Y;
            }

            region.OriginX = min.X + (region.OriginX - region.MinX);
            region.OriginY = min.Y + (region.OriginY - region.MinY);
            region.MinX = min.X;
            region.MinY = min.Y;
            region.MaxX = max.X;
            region.MaxY = max.Y;
        }

        /// <summary>Khung bao mới cùng cỡ khung bao lúc vẽ lần gần nhất (cụm chỉ dời / xoay nguyên khối, không co giãn, không sửa riêng).</summary>
        public static bool SameSize(DimRegion region, Vector2 min, Vector2 max) =>
            region != null
            && Math.Abs((max.X - min.X) - (region.MaxX - region.MinX)) <= AnnotationRules.Merge
            && Math.Abs((max.Y - min.Y) - (region.MaxY - region.MinY)) <= AnnotationRules.Merge;

        private static double AngleGap(double a, double b) => Math.Abs(Angles.Normalize(a - b + Math.PI) - Math.PI);

        /// <summary>
        /// So bộ dim với các dim muốn có (V8-2 — "tự theo, giữ chỗ sửa tay"). <paramref name="states"/>: dim đang có trên bản vẽ theo handle (thiếu = người dùng đã xóa);
        /// <paramref name="moveWorld"/>: vectơ dời nguyên khối (toạ độ thật) — dim dời đúng vectơ này coi như chưa đụng. <paramref name="discardEdits"/> (↺ Gốc): bỏ mọi sửa tay,
        /// vẽ lại hết.
        /// </summary>
        public static DimPlan Reconcile(DimRegion region, IReadOnlyList<DimWanted> wanted, IReadOnlyDictionary<long, DimItemState> states, Vector2 moveWorld,
            bool discardEdits = false)
        {
            if (region is null)
            {
                throw new ArgumentNullException(nameof(region));
            }

            var plan = new DimPlan();
            var byKey = new Dictionary<string, DimWanted>(StringComparer.Ordinal);
            foreach (DimWanted w in wanted ?? Array.Empty<DimWanted>())
            {
                byKey[w.Key] = w;
            }

            var taken = new HashSet<string>(StringComparer.Ordinal);
            var removed = new HashSet<string>(discardEdits ? Enumerable.Empty<string>() : region.Removed.Where(byKey.ContainsKey), StringComparer.Ordinal);
            foreach (DimRegionItem item in region.Items)
            {
                bool want = byKey.TryGetValue(item.Key, out DimWanted? target);
                if (states is null || !states.TryGetValue(item.Handle, out DimItemState? state) || state is null)
                {
                    if (want && !discardEdits)
                    {
                        removed.Add(item.Key); // người dùng xóa dim này → không vẽ lại đoạn đó
                    }

                    continue;
                }

                bool duplicate = taken.Contains(item.Key);
                // Dời nguyên khối: dim đi theo (đúng chỗ) hoặc đứng yên (người dùng chỉ dời tường — dim còn nguyên như tool vẽ, phải vẽ lại ở chỗ mới); khác hai chỗ đó = sửa tay.
                bool followed = state.Anchor.DistanceTo(item.Anchor + moveWorld) <= Still;
                bool untouched = string.Equals(state.Shape, item.Shape, StringComparison.Ordinal)
                    && (followed || state.Anchor.DistanceTo(item.Anchor) <= Still);
                if (!untouched && !discardEdits)
                {
                    if (want && !duplicate)
                    {
                        taken.Add(item.Key);
                        plan.Keep.Add(item); // sửa tay, đoạn đo còn → giữ, không vẽ đè
                        plan.Hand++;
                    }
                    else
                    {
                        plan.Release.Add(item.Handle); // sửa tay, đoạn đo hết → thành dim thường của người dùng
                    }

                    continue;
                }

                if (untouched && followed && want && !duplicate && string.Equals(target!.Sig, item.Sig, StringComparison.Ordinal))
                {
                    taken.Add(item.Key);
                    plan.Keep.Add(new DimRegionItem
                    {
                        Key = item.Key,
                        Handle = item.Handle,
                        Sig = item.Sig,
                        Shape = item.Shape,
                        AnchorX = item.AnchorX + moveWorld.X,
                        AnchorY = item.AnchorY + moveWorld.Y,
                    });
                    continue;
                }

                plan.Erase.Add(item.Handle);
            }

            foreach (DimWanted w in wanted ?? Array.Empty<DimWanted>())
            {
                if (!taken.Contains(w.Key) && !removed.Contains(w.Key) && taken.Add(w.Key))
                {
                    plan.Create.Add(w);
                }
            }

            plan.Removed.AddRange(removed.OrderBy(k => k, StringComparer.Ordinal));
            return plan;
        }

        /// <summary>
        /// Vân tay HÌNH của một dim thẳng, không phụ thuộc chỗ đặt: hai gốc gióng + điểm đường dim + chỗ chữ (khi người dùng / tool đặt riêng) tính so với gốc gióng thứ nhất,
        /// góc, chữ ghi đè, layer, kiểu dim.
        /// </summary>
        public static string Shape(Vector2 x1, Vector2 x2, Vector2 line, double rotation, Vector2? text, string? textOverride, string? layer, string? style)
        {
            var numbers = new List<double> { x2.X - x1.X, x2.Y - x1.Y, line.X - x1.X, line.Y - x1.Y, Angles.ToDegrees(Angles.Normalize(rotation)) };
            if (text.HasValue)
            {
                numbers.Add(text.Value.X - x1.X);
                numbers.Add(text.Value.Y - x1.Y);
            }

            return DeployFingerprint.Of("DIM", layer ?? string.Empty, numbers, (textOverride ?? string.Empty) + "|" + (style ?? string.Empty));
        }

        /// <summary>Các bộ đang Đồng bộ có đối tượng đã quét nằm trong <paramref name="scope"/> (handle vừa sửa / xóa).</summary>
        public static List<DimRegion> Touched(DimRegionSet? set, ICollection<long>? scope)
        {
            if (set is null || scope is null || scope.Count == 0)
            {
                return new List<DimRegion>();
            }

            return set.Regions.Where(r => r.Follows && r.Members.Any(scope.Contains)).ToList();
        }

        /// <summary>
        /// Bộ nhận lượt quét mới: bộ đầu tiên có chung đối tượng với <paramref name="members"/> được GỘP thêm đối tượng mới (không tạo bộ thứ hai đè lên); các bộ khác cũng chung
        /// đối tượng → trả ở <paramref name="absorbed"/> (người gọi dọn dim của chúng, bỏ khỏi sổ). Không chung bộ nào → bộ mới (chưa thêm vào sổ).
        /// </summary>
        public static DimRegion Adopt(DimRegionSet set, IReadOnlyCollection<long> members, out List<DimRegion> absorbed)
        {
            if (set is null)
            {
                throw new ArgumentNullException(nameof(set));
            }

            var wanted = new HashSet<long>(members ?? Array.Empty<long>());
            List<DimRegion> sharing = set.Regions.Where(r => r.Members.Any(wanted.Contains)).ToList();
            absorbed = sharing.Skip(1).ToList();
            DimRegion target = sharing.FirstOrDefault() ?? new DimRegion();
            foreach (long handle in sharing.SelectMany(r => r.Members).Concat(wanted))
            {
                if (!target.Members.Contains(handle))
                {
                    target.Members.Add(handle);
                }
            }

            return target;
        }

        /// <summary>Bộ chứa dim có handle này (bấm dim → mini panel); không có → null.</summary>
        public static DimRegion? Owner(DimRegionSet? set, long dimHandle) =>
            set?.Regions.FirstOrDefault(r => r.Items.Any(i => i.Handle == dimHandle));

        /// <summary>Tóm tắt cho mini panel: "24 dim · 3 sửa tay".</summary>
        public static string Describe(int count, int hand) =>
            hand > 0 ? $"{count} dim · {hand} sửa tay" : $"{count} dim";

        private static List<double> Distinct(List<double> values)
        {
            var result = new List<double>();
            foreach (double v in values.OrderBy(v => v))
            {
                if (result.Count == 0 || v - result[result.Count - 1] > AnnotationRules.Merge)
                {
                    result.Add(v);
                }
            }

            return result;
        }

        private static Vector2 Rotate(Vector2 v, double angle)
        {
            if (Math.Abs(angle) < 1e-15)
            {
                return v;
            }

            double c = Math.Cos(angle), s = Math.Sin(angle);
            return new Vector2((v.X * c) - (v.Y * s), (v.X * s) + (v.Y * c));
        }

        private static string Number(double value, string format)
        {
            string text = Math.Round(value, 1).ToString(format, CultureInfo.InvariantCulture);
            return text == "-0" ? "0" : text;
        }
    }
}
