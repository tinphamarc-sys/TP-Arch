using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Ký hiệu của bộ triển khai trên MẶT BẰNG GỐC (workflow v2 chặng V3, người dùng chốt 08/11 — spec room-deploy mục "Workflow v2"): nét đứt bao phòng ÔM THEO HÌNH PHÒNG
    /// (cách mặt ngoài tường <see cref="Offset"/>, bo góc <see cref="Radius"/>; độc lập thông thủy — chỉ để trình bày), ký hiệu hướng nhìn chung (vòng + mũi tên A/B/C/D) cạnh
    /// tag phòng, ký hiệu trích đoạn (trên = số thứ tự bộ, dưới = số hiệu khung bản vẽ) + leader gãy tới nét đứt. Tag phòng = tag của tab Nội thất (không vẽ thêm).
    /// Người dùng dời ký hiệu (MOVE / grip) hoặc sửa chữ thuộc tính → ⟳ giữ (<see cref="DeployMarkupRules.AdoptElevation"/> / <see cref="DeployMarkupRules.AdoptCallout"/>).
    /// </summary>
    [DataContract]
    public sealed class DeployMarkup
    {
        public const double DefaultOffset = 300;

        public const double DefaultRadius = 300;

        public DeployMarkup()
        {
            SetDefaults();
        }

        /// <summary>Vẽ ký hiệu lên mặt bằng gốc.</summary>
        [DataMember(Name = "enabled", Order = 1)]
        public bool Enabled { get; set; }

        /// <summary>Nét đứt cách MẶT NGOÀI tường quanh phòng (mm thật).</summary>
        [DataMember(Name = "offset", Order = 2)]
        public double Offset { get; set; }

        /// <summary>Bán kính bo góc nét đứt (mm thật); 0 = góc nhọn.</summary>
        [DataMember(Name = "radius", Order = 3)]
        public double Radius { get; set; }

        /// <summary>Số thứ tự trích đoạn trong bản vẽ (01, 02…); 0 = chưa đánh.</summary>
        [DataMember(Name = "number", Order = 4)]
        public int Number { get; set; }

        /// <summary>Số chi tiết người dùng sửa tay (EATTEDIT); rỗng = tự (<see cref="Number"/>).</summary>
        [DataMember(Name = "detailText", Order = 5)]
        public string DetailText { get; set; } = null!;

        /// <summary>Số bản vẽ người dùng sửa tay; rỗng = tự (số hiệu khung bản vẽ chứa mặt bằng triển khai).</summary>
        [DataMember(Name = "sheetText", Order = 6)]
        public string SheetText { get; set; } = null!;

        /// <summary>Người dùng đã dời ký hiệu hướng nhìn → giữ chỗ <see cref="ElevX"/>, <see cref="ElevY"/>.</summary>
        [DataMember(Name = "elevPinned", Order = 7)]
        public bool ElevPinned { get; set; }

        /// <summary>Chỗ ký hiệu hướng nhìn lần vẽ trước (toạ độ thật).</summary>
        [DataMember(Name = "elevX", Order = 8)]
        public double ElevX { get; set; }

        [DataMember(Name = "elevY", Order = 9)]
        public double ElevY { get; set; }

        [DataMember(Name = "calloutPinned", Order = 10)]
        public bool CalloutPinned { get; set; }

        /// <summary>Tâm ký hiệu trích đoạn lần vẽ trước (toạ độ thật).</summary>
        [DataMember(Name = "calloutX", Order = 11)]
        public double CalloutX { get; set; }

        [DataMember(Name = "calloutY", Order = 12)]
        public double CalloutY { get; set; }

        /// <summary>Chữ đã ghi lần vẽ trước (biết người dùng sửa thuộc tính chưa).</summary>
        [DataMember(Name = "lastDetail", Order = 13)]
        public string LastDetail { get; set; } = null!;

        [DataMember(Name = "lastSheet", Order = 14)]
        public string LastSheet { get; set; } = null!;

        /// <summary>Đã vẽ ít nhất một lần (chỗ lần trước có nghĩa).</summary>
        [DataMember(Name = "drawn", Order = 15)]
        public bool Drawn { get; set; }

        public Vector2 Elev => new Vector2(ElevX, ElevY);

        public Vector2 Callout => new Vector2(CalloutX, CalloutY);

        public DeployMarkup Clone() => (DeployMarkup)MemberwiseClone();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            DetailText = (DetailText ?? string.Empty).Trim();
            SheetText = (SheetText ?? string.Empty).Trim();
            LastDetail ??= string.Empty;
            LastSheet ??= string.Empty;
            Offset = Math.Max(0, Offset);
            Radius = Math.Max(0, Radius);
        }

        private void SetDefaults()
        {
            Enabled = true;
            Offset = DefaultOffset;
            Radius = DefaultRadius;
            Number = 0;
            DetailText = string.Empty;
            SheetText = string.Empty;
            LastDetail = string.Empty;
            LastSheet = string.Empty;
        }
    }

    /// <summary>Đầu vào dựng ký hiệu mặt bằng gốc — mọi toạ độ là toạ độ THẬT của bản vẽ.</summary>
    public sealed class DeployMarkupInput
    {
        /// <summary>Biên thông thủy phòng (đa giác, chiều bất kỳ).</summary>
        public List<Vector2> Room { get; set; } = new List<Vector2>();

        /// <summary>Bề dày tường lớn nhất sát phòng (mặt ngoài tường cách thông thủy).</summary>
        public double WallMargin { get; set; }

        /// <summary>Điểm tag phòng (tab Nội thất) + số dòng / chữ dài nhất để ước khung tag.</summary>
        public Vector2 TagAt { get; set; }

        public IReadOnlyList<string> TagLines { get; set; } = Array.Empty<string>();

        /// <summary>Mặt cắt đang bật: tên + hướng nhìn (radian, toạ độ thật).</summary>
        public List<(string Name, double Look)> Elevations { get; } = new List<(string Name, double Look)>();

        /// <summary>Cao chữ trên mặt bằng gốc (chữ giấy × tỷ lệ bản vẽ).</summary>
        public double TextHeight { get; set; } = 125;

        /// <summary>Vật cản (đồ nội thất, ký hiệu khác) — ký hiệu hướng nhìn / trích đoạn né.</summary>
        public List<IReadOnlyList<Vector2>> Obstacles { get; } = new List<IReadOnlyList<Vector2>>();

        /// <summary>Số bản vẽ tự (số hiệu khung bản vẽ); rỗng = chưa đặt khung → "—".</summary>
        public string AutoSheet { get; set; } = string.Empty;
    }

    /// <summary>Kết quả: một "hình" kiểu <see cref="RoomViewDrawing.MarkupKind"/> (toạ độ thật) + chữ đã ghi.</summary>
    public sealed class DeployMarkupDrawing
    {
        public RoomViewDrawing View { get; } = new RoomViewDrawing { Kind = RoomViewDrawing.MarkupKind, Key = DeployMarkupRules.ViewKey };

        public Vector2 Elev { get; set; }

        public bool HasElev { get; set; }

        public Vector2 Callout { get; set; }

        public string Detail { get; set; } = string.Empty;

        public string Sheet { get; set; } = string.Empty;
    }

    /// <summary>Quy tắc ký hiệu mặt bằng gốc (thuần — test <c>RoomDeployMarkupTests</c>).</summary>
    public static class DeployMarkupRules
    {
        public const string ViewKey = "markup";

        /// <summary>Nguồn của ký hiệu (thẻ TPA_REPR) — bộ vẽ tìm lại để đọc chỗ / chữ người dùng sửa.</summary>
        public const string SourceKind = "markup";

        public const string ElevId = "elev";

        public const string CalloutId = "callout";

        public const string BoxId = "box";

        public const string DetailTag = "SO_CT";

        public const string SheetTag = "SO_BV";

        public const string NoSheet = "—";

        /// <summary>Lệch chỗ dưới mức này (mm) coi như chưa dời.</summary>
        public const double MoveTolerance = 0.5;

        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>"Vẽ lại cả nét sửa tay": bỏ chỗ / chữ người dùng đã sửa, ký hiệu về chỗ tự đặt.</summary>
        public static void ResetEdits(DeployMarkup markup)
        {
            markup.ElevPinned = false;
            markup.CalloutPinned = false;
            markup.DetailText = string.Empty;
            markup.SheetText = string.Empty;
        }

        /// <summary>Số thứ tự kế tiếp (lớn nhất đang dùng + 1).</summary>
        public static int NextNumber(IEnumerable<int> used) => (used ?? Enumerable.Empty<int>()).DefaultIfEmpty(0).Max() + 1;

        /// <summary>Số chi tiết hiện: sửa tay → giữ; không → "01", "02"….</summary>
        public static string DetailOf(DeployMarkup markup) =>
            markup.DetailText.Length > 0 ? markup.DetailText : Math.Max(1, markup.Number).ToString("00", Invariant);

        /// <summary>Số bản vẽ hiện: sửa tay → giữ; không → số hiệu khung; chưa có khung → "—".</summary>
        public static string SheetOf(DeployMarkup markup, string? autoSheet) =>
            markup.SheetText.Length > 0 ? markup.SheetText : string.IsNullOrWhiteSpace(autoSheet) ? NoSheet : autoSheet!.Trim();

        /// <summary>Ký hiệu hướng nhìn đang nằm ở <paramref name="at"/>: khác chỗ lần vẽ trước → người dùng đã dời → giữ chỗ mới. true = có đổi.</summary>
        public static bool AdoptElevation(DeployMarkup markup, Vector2 at)
        {
            if (!markup.Drawn || at.DistanceTo(markup.Elev) <= MoveTolerance)
            {
                return false;
            }

            markup.ElevPinned = true;
            markup.ElevX = at.X;
            markup.ElevY = at.Y;
            return true;
        }

        /// <summary>Mặt cắt có trên ký hiệu hướng nhìn (đang bật, có tên) — đúng thứ tự thuộc tính HUONG1, HUONG2….</summary>
        public static List<RoomDeployElevation> Shown(IEnumerable<RoomDeployElevation>? elevations) =>
            (elevations ?? Enumerable.Empty<RoomDeployElevation>()).Where(e => e != null && e.Enabled && !string.IsNullOrEmpty(e.Name)).ToList();

        /// <summary>
        /// Chữ trên ký hiệu hướng nhìn người dùng sửa (EATTEDIT, theo thứ tự HUONG1…; null = không đọc được) → ĐỔI TÊN mặt cắt tương ứng (hai chiều, không ghi đè im lặng).
        /// Bỏ qua chữ trống hoặc trùng tên mặt cắt khác. true = có đổi.
        /// </summary>
        public static bool AdoptElevationNames(IEnumerable<RoomDeployElevation>? elevations, IReadOnlyList<string?> names)
        {
            List<RoomDeployElevation> shown = Shown(elevations);
            List<RoomDeployElevation> all = (elevations ?? Enumerable.Empty<RoomDeployElevation>()).Where(e => e != null).ToList();
            bool changed = false;
            for (int i = 0; i < shown.Count && i < (names?.Count ?? 0); i++)
            {
                string name = (names![i] ?? string.Empty).Trim();
                RoomDeployElevation target = shown[i];
                if (name.Length == 0 || string.Equals(name, target.Name, StringComparison.Ordinal)
                    || all.Any(e => !ReferenceEquals(e, target) && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                target.Name = name;
                changed = true;
            }

            return changed;
        }

        /// <summary>
        /// Ký hiệu trích đoạn ở <paramref name="at"/> với chữ <paramref name="detail"/> / <paramref name="sheet"/> (null = không đọc được): dời → giữ chỗ; chữ khác lần vẽ trước →
        /// thành chữ sửa tay (⟳ không đè). true = có đổi.
        /// </summary>
        public static bool AdoptCallout(DeployMarkup markup, Vector2 at, string? detail, string? sheet)
        {
            if (!markup.Drawn)
            {
                return false;
            }

            bool changed = false;
            if (at.DistanceTo(markup.Callout) > MoveTolerance)
            {
                markup.CalloutPinned = true;
                markup.CalloutX = at.X;
                markup.CalloutY = at.Y;
                changed = true;
            }

            if (detail != null && !string.Equals(detail.Trim(), markup.LastDetail, StringComparison.Ordinal))
            {
                markup.DetailText = detail.Trim();
                changed = true;
            }

            if (sheet != null && !string.Equals(sheet.Trim(), markup.LastSheet, StringComparison.Ordinal))
            {
                markup.SheetText = sheet.Trim();
                changed = true;
            }

            return changed;
        }

        /// <summary>Dựng nét đứt + ký hiệu hướng nhìn + trích đoạn + leader. Ghi lại chỗ / chữ đã vẽ vào <paramref name="markup"/>.</summary>
        public static DeployMarkupDrawing Build(DeployMarkupInput input, DeployMarkup markup)
        {
            if (input is null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (markup is null)
            {
                throw new ArgumentNullException(nameof(markup));
            }

            var result = new DeployMarkupDrawing();
            List<Vector2> room = CounterClockwise(input.Room);
            if (room.Count < 3)
            {
                return result;
            }

            double t = input.TextHeight > 0 ? input.TextHeight : 125;
            RoomViewDrawing view = result.View;

            // 1. Nét đứt ôm theo hình phòng, ngoài mặt tường, bo góc.
            double distance = Math.Max(0, input.WallMargin) + markup.Offset;
            List<Vector2> outline = distance > Tolerance.Length ? Polyline2.Offset(room, true, -distance, distance * 4) : room;
            DeployPolyline box = Rounded(outline, markup.Radius);
            box.Kind = DeployStroke.Frame;
            box.Source = new DeploySource(SourceKind, BoxId);
            view.Polylines.Add(box);

            // 2. Ký hiệu hướng nhìn cạnh tag (né tag + vật cản), chỗ người dùng đã dời thì giữ.
            var obstacles = new List<IReadOnlyList<Vector2>>(input.Obstacles);
            obstacles.Add(TagBox(input, t));
            if (input.Elevations.Count > 0)
            {
                DeploySymbol elevation = ElevationSymbol(Vector2.Zero, input.Elevations, t);
                (Vector2 min, Vector2 max) = elevation.LocalBounds();
                double size = Math.Max(max.X - min.X, max.Y - min.Y);
                Vector2 at = markup.ElevPinned
                    ? markup.Elev
                    : LabelPlacement.Find(room, size, size, obstacles, input.TagAt - new Vector2(0, (TagHeight(input, t) / 2) + (size / 2) + (t * 0.5)));
                elevation = ElevationSymbol(at, input.Elevations, t);
                view.Symbols.Add(elevation);
                obstacles.Add(Square(at, size));
                result.Elev = at;
                result.HasElev = true;
                markup.ElevX = at.X;
                markup.ElevY = at.Y;
            }

            // 3. Ký hiệu trích đoạn ngoài góc nét đứt + leader gãy một lần.
            double rc = t * 2.0;
            Vector2 callout = markup.CalloutPinned ? markup.Callout : CalloutPlace(outline, rc, obstacles);
            result.Detail = DetailOf(markup);
            result.Sheet = SheetOf(markup, input.AutoSheet);
            view.Symbols.Add(CalloutSymbol(callout, result.Detail, result.Sheet, rc, t));
            foreach (Segment2 segment in Leader(callout, rc, outline))
            {
                view.Lines.Add(new DeployLine(segment, DeployStroke.Thin, new DeploySource(SourceKind, CalloutId)));
            }

            result.Callout = callout;
            markup.CalloutX = callout.X;
            markup.CalloutY = callout.Y;
            markup.LastDetail = result.Detail;
            markup.LastSheet = result.Sheet;
            markup.Drawn = true;
            return result;
        }

        /// <summary>
        /// Bo góc mọi đỉnh của đa giác kín bằng cung bán kính <paramref name="radius"/> (cạnh ngắn → bán kính tự nhỏ lại, không vượt nửa cạnh). Góc lồi và góc lõm đều bo
        /// (bulge âm ở góc lõm). Bán kính 0 → giữ góc nhọn.
        /// </summary>
        public static DeployPolyline Rounded(IReadOnlyList<Vector2> polygon, double radius)
        {
            var result = new DeployPolyline { Closed = true };
            int n = polygon?.Count ?? 0;
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = polygon![(i - 1 + n) % n];
                Vector2 cur = polygon[i];
                Vector2 next = polygon[(i + 1) % n];
                Vector2 toPrev = prev - cur;
                Vector2 toNext = next - cur;
                double lenPrev = toPrev.Length;
                double lenNext = toNext.Length;
                double turn = (cur - prev).Cross(next - cur);
                if (radius <= Tolerance.Length || lenPrev <= Tolerance.Length || lenNext <= Tolerance.Length || Math.Abs(turn) <= Tolerance.Length * Math.Max(lenPrev, lenNext))
                {
                    result.Points.Add(cur);
                    result.Bulges.Add(0);
                    continue;
                }

                Vector2 d1 = toPrev / lenPrev;
                Vector2 d2 = toNext / lenNext;
                double inner = Math.Acos(Math.Max(-1, Math.Min(1, d1.Dot(d2)))); // góc giữa hai cạnh tại đỉnh
                double tangent = radius / Math.Tan(inner / 2);
                tangent = Math.Min(tangent, Math.Min(lenPrev, lenNext) / 2);
                if (tangent <= Tolerance.Length)
                {
                    result.Points.Add(cur);
                    result.Bulges.Add(0);
                    continue;
                }

                double sweep = Math.PI - inner;
                double bulge = Math.Tan(sweep / 4) * Math.Sign(turn);
                result.Points.Add(cur + (d1 * tangent));
                result.Bulges.Add(bulge);
                result.Points.Add(cur + (d2 * tangent));
                result.Bulges.Add(0);
            }

            return result;
        }

        /// <summary>Vòng tròn + mỗi mặt cắt một mũi tam giác (viền) theo hướng nhìn, chữ tên mặt cắt trong mũi (thuộc tính HUONG1…).</summary>
        public static DeploySymbol ElevationSymbol(Vector2 at, IReadOnlyList<(string Name, double Look)> elevations, double t)
        {
            var symbol = new DeploySymbol(DeploySymbolKinds.Elevation, at) { Source = new DeploySource(SourceKind, ElevId) };
            double r = t * 1.2;
            symbol.Circles.Add((Vector2.Zero, r));
            int index = 1;
            foreach ((string name, double look) in elevations)
            {
                var dir = new Vector2(Math.Cos(look), Math.Sin(look));
                Vector2 side = dir.PerpendicularLeft();
                Vector2 tip = dir * (r * 2.6);
                Vector2 left = (dir * (r * 0.9)) + (side * (r * 1.0));
                Vector2 right = (dir * (r * 0.9)) - (side * (r * 1.0));
                symbol.Lines.Add(new Segment2(left, tip));
                symbol.Lines.Add(new Segment2(tip, right));
                symbol.Lines.Add(new Segment2(right, left));
                string i = index.ToString(Invariant);
                symbol.Attributes.Add(new DeployAttribute("HUONG" + i, "Tên mặt cắt " + i, name ?? string.Empty, dir * (r * 1.5), t * 0.75));
                index++;
            }

            return symbol;
        }

        /// <summary>Vòng tròn chia đôi: trên = số chi tiết (SO_CT), dưới = số bản vẽ (SO_BV).</summary>
        public static DeploySymbol CalloutSymbol(Vector2 at, string detail, string sheet, double radius, double t)
        {
            var symbol = new DeploySymbol(DeploySymbolKinds.Callout, at) { Source = new DeploySource(SourceKind, CalloutId) };
            symbol.Circles.Add((Vector2.Zero, radius));
            symbol.Lines.Add(new Segment2(new Vector2(-radius, 0), new Vector2(radius, 0)));
            symbol.Attributes.Add(new DeployAttribute(DetailTag, "Số chi tiết", detail, new Vector2(0, radius * 0.45), t * 0.85));
            symbol.Attributes.Add(new DeployAttribute(SheetTag, "Số bản vẽ", sheet, new Vector2(0, -radius * 0.45), t * 0.65));
            return symbol;
        }

        /// <summary>
        /// Chỗ ký hiệu trích đoạn: ngoài góc khung bao nét đứt theo phương chính của phòng — thử trên-phải, trên-trái, dưới-phải, dưới-trái; chỗ đầu tiên không chạm vật cản.
        /// </summary>
        public static Vector2 CalloutPlace(IReadOnlyList<Vector2> outline, double radius, IReadOnlyList<IReadOnlyList<Vector2>> obstacles)
        {
            double angle = RoomGeometry.Analyze(outline.ToList()).AxisAngle;
            var u = new Vector2(Math.Cos(angle), Math.Sin(angle));
            Vector2 v = u.PerpendicularLeft();
            Vector2 o = outline[0];
            double a0 = outline.Min(p => (p - o).Dot(u));
            double a1 = outline.Max(p => (p - o).Dot(u));
            double b0 = outline.Min(p => (p - o).Dot(v));
            double b1 = outline.Max(p => (p - o).Dot(v));
            var candidates = new List<Vector2>();
            foreach ((double a, double b, double sa, double sb) in new[] { (a1, b1, 1.0, 1.0), (a0, b1, -1.0, 1.0), (a1, b0, 1.0, -1.0), (a0, b0, -1.0, -1.0) })
            {
                candidates.Add(o + (u * (a + (sa * radius * 2.5))) + (v * (b + (sb * radius * 1.5))));
            }

            foreach (Vector2 c in candidates)
            {
                IReadOnlyList<Vector2> square = Square(c, radius * 2.4);
                if (!(obstacles ?? Array.Empty<IReadOnlyList<Vector2>>()).Any(ob => Overlaps(square, ob)))
                {
                    return c;
                }
            }

            return candidates[0];
        }

        /// <summary>Leader gãy một lần: đoạn ngang (theo phía nét đứt) từ mép vòng tròn, rồi xiên tới điểm gần nhất trên nét đứt.</summary>
        public static List<Segment2> Leader(Vector2 callout, double radius, IReadOnlyList<Vector2> outline)
        {
            var result = new List<Segment2>();
            if (outline is null || outline.Count < 2)
            {
                return result;
            }

            Vector2 target = Nearest(outline, callout);
            double side = target.X >= callout.X ? 1 : -1;
            Vector2 start = callout + new Vector2(side * radius, 0);
            Vector2 elbow = start + new Vector2(side * radius, 0);
            Vector2 end = Nearest(outline, elbow);
            result.Add(new Segment2(start, elbow));
            if (end.DistanceTo(elbow) > Tolerance.Length)
            {
                result.Add(new Segment2(elbow, end));
            }

            return result;
        }

        /// <summary>Điểm gần nhất trên đa giác kín.</summary>
        public static Vector2 Nearest(IReadOnlyList<Vector2> polygon, Vector2 point)
        {
            Vector2 best = polygon[0];
            double bestDistance = double.MaxValue;
            foreach (Segment2 segment in Polyline2.Segments(polygon, true))
            {
                double length = segment.Vector.Length;
                if (length <= Tolerance.Length)
                {
                    continue;
                }

                double p = Math.Max(0, Math.Min(1, segment.ProjectParameter(point)));
                Vector2 q = segment.PointAt(p);
                double d = q.DistanceTo(point);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = q;
                }
            }

            return best;
        }

        private static List<Vector2> CounterClockwise(IReadOnlyList<Vector2>? points)
        {
            List<Vector2> list = (points ?? Array.Empty<Vector2>()).ToList();
            if (list.Count > 3 && list[0].DistanceTo(list[list.Count - 1]) <= Tolerance.Length)
            {
                list.RemoveAt(list.Count - 1);
            }

            if (list.Count >= 3 && Polyline2.SignedArea(list) < 0)
            {
                list.Reverse();
            }

            return list;
        }

        private static double TagHeight(DeployMarkupInput input, double t) => Math.Max(1, input.TagLines.Count) * t * 1.6;

        /// <summary>Khung ước của tag phòng (căn giữa tại điểm tag).</summary>
        private static IReadOnlyList<Vector2> TagBox(DeployMarkupInput input, double t)
        {
            double width = input.TagLines.Count == 0 ? t * 6 : input.TagLines.Max(l => ViewRules.EstimateWidth(l, t));
            double height = TagHeight(input, t);
            Vector2 c = input.TagAt;
            return new[]
            {
                c + new Vector2(-width / 2, -height / 2), c + new Vector2(width / 2, -height / 2),
                c + new Vector2(width / 2, height / 2), c + new Vector2(-width / 2, height / 2),
            };
        }

        private static IReadOnlyList<Vector2> Square(Vector2 c, double size) => new[]
        {
            c + new Vector2(-size / 2, -size / 2), c + new Vector2(size / 2, -size / 2), c + new Vector2(size / 2, size / 2), c + new Vector2(-size / 2, size / 2),
        };

        private static bool Overlaps(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b) =>
            b != null && b.Count > 0 && a.Min(p => p.X) < b.Max(p => p.X) && b.Min(p => p.X) < a.Max(p => p.X)
            && a.Min(p => p.Y) < b.Max(p => p.Y) && b.Min(p => p.Y) < a.Max(p => p.Y);
    }
}
