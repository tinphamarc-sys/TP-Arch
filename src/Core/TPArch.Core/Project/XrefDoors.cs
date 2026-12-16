using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>Loại của một mẫu block cửa đối tác khi chuẩn hóa xref (câu 6): cửa đi / cửa sổ / ô trống / không phải cửa.</summary>
    public static class XrefDoorKind
    {
        public const string Door = "door";
        public const string Window = "window";
        public const string Hole = "hole";

        /// <summary>Block không phải cửa (bấm nhầm) — bỏ qua, nhớ để lần sau không hỏi.</summary>
        public const string Skip = "skip";

        public static string Normalize(string? kind) => kind == Window || kind == Hole || kind == Skip ? kind! : Door;

        /// <summary>Tiền tố mã: cửa đi D, cửa sổ S, ô trống L.</summary>
        public static string Prefix(string? kind) => kind == Window ? "S" : kind == Hole ? "L" : "D";

        /// <summary>Số mặc định: cửa đi cao 2200 bậu 0; cửa sổ cao 1400 bậu 900; ô trống cao 2200 bậu 0.</summary>
        public static (double Height, double Sill) Defaults(string? kind) => kind == Window ? (1400, 900) : (2200, 0);

        /// <summary>Đoán theo tên block / layer (như nền đối tác — <see cref="PartnerOpeningType.Guess"/>).</summary>
        public static string Guess(string? block, string? layer) => PartnerOpeningType.Guess(block, layer) == PartnerOpeningType.Window ? Window : Door;
    }

    /// <summary>Một bề rộng của mẫu block cửa và kiểu cửa tool của nó (mã D1, D2… — câu 6: cùng mẫu cùng cỡ = cùng mã).</summary>
    [DataContract]
    public sealed class XrefDoorSize
    {
        [DataMember(Name = "width", Order = 1)]
        public double Width { get; set; }

        /// <summary>Id kiểu cửa trong bộ kiểu cửa của file tổng (NOD <c>TPA_DOORTYPES</c>).</summary>
        [DataMember(Name = "typeId", Order = 2)]
        public string TypeId { get; set; } = string.Empty;
    }

    /// <summary>
    /// Mẫu block cửa đối tác → loại / cao / bậu (hỏi MỘT lần) + kiểu cửa tool theo từng bề rộng. Nhớ ở FILE TỔNG, dùng chung mọi tầng (câu 6, 11): xref tầng khác có cùng block
    /// cùng bề rộng → cùng kiểu (cùng mã); mã không bao giờ trùng giữa hai kiểu khác nhau.
    /// </summary>
    [DataContract]
    public sealed class XrefDoorMap
    {
        public XrefDoorMap()
        {
            SetDefaults();
        }

        /// <summary>Tên block (block động → tên block gốc).</summary>
        [DataMember(Name = "block", Order = 1)]
        public string Block { get; set; } = null!;

        /// <summary><see cref="XrefDoorKind"/>.</summary>
        [DataMember(Name = "kind", Order = 2)]
        public string Kind { get; set; } = null!;

        [DataMember(Name = "height", Order = 3)]
        public double Height { get; set; }

        [DataMember(Name = "sill", Order = 4)]
        public double Sill { get; set; }

        [DataMember(Name = "sizes", Order = 5)]
        public List<XrefDoorSize> Sizes { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Block ??= string.Empty;
            Kind = XrefDoorKind.Normalize(Kind);
            Sizes ??= new List<XrefDoorSize>();
            Sizes.RemoveAll(s => s is null);
        }

        private void SetDefaults()
        {
            Block = string.Empty;
            Kind = XrefDoorKind.Door;
            Height = 2200;
            Sill = 0;
            Sizes = new List<XrefDoorSize>();
        }
    }

    /// <summary>Chỗ một bản chèn cửa đối tác nằm trên tường tool: tường (chỉ số trong danh sách đưa vào), ô cửa (station tâm, rộng), bản lề / hướng mở, khung đặt mẫu mặt bằng.</summary>
    public sealed class XrefDoorPlacement
    {
        public XrefDoorPlacement(int wall, double station, double width, string hinge, string swing, DoorPlanFrame frame)
        {
            Wall = wall;
            Station = station;
            Width = width;
            Hinge = hinge;
            Swing = swing;
            Frame = frame;
        }

        public int Wall { get; }

        public double Station { get; }

        public double Width { get; }

        /// <summary><see cref="OpeningHinge"/>.</summary>
        public string Hinge { get; }

        /// <summary><see cref="OpeningSwing"/>.</summary>
        public string Swing { get; }

        public DoorPlanFrame Frame { get; }

        public double Start => Station - (Width / 2);

        public double End => Station + (Width / 2);
    }

    /// <summary>
    /// Cửa từ block đối tác khi chuẩn hóa xref (chặng X3, spec <c>docs/specs/project/xref-normalize.md</c> câu 6) — thuần, test <c>XrefDoorsTests</c>:
    /// tìm tường tool chứa block (phần nét nằm TRONG bề dày tường) → ô cửa = khoảng nét trong tường chiếu lên tường (giữ số lẻ, tròn 10 khi lệch ≤ 2 — <see cref="DoorSamples.RoundWidth"/>),
    /// bản lề / phía mở theo cung cánh lớn nhất (<see cref="DoorSamples.PlanFrame"/>); kiểu cửa theo mẫu block + bề rộng (mã chung dự án).
    /// </summary>
    public static class XrefDoors
    {
        /// <summary>Nét nằm trong bề dày tường nới thêm (mm) — khuôn cửa đối tác thường bằng / nhỉnh hơn tường vài mm.</summary>
        public const double BandSlack = 15;

        /// <summary>Ô cửa hẹp hơn (mm) → không phải cửa.</summary>
        public const double MinWidth = 200;

        private const double Tol = 1;

        /// <summary>
        /// Ô cửa của một bản chèn cửa (nét đã đưa về toạ độ bản vẽ): tường có NHIỀU điểm nét nằm trong bề dày nhất (≥ 2 điểm, ô ≥ <see cref="MinWidth"/>) thắng; ô cửa vượt quá đầu tường
        /// → kẹp vào tường. Không nằm trên tường nào → null (giữ block, báo).
        /// </summary>
        public static XrefDoorPlacement? Locate(IReadOnlyList<Wall> walls, IReadOnlyList<DoorSampleShape> shapes)
        {
            List<Vector2> points = Points(shapes);
            if (walls is null || points.Count == 0)
            {
                return null;
            }

            XrefDoorPlacement? best = null;
            int bestCount = 1;
            for (int w = 0; w < walls.Count; w++)
            {
                Wall wall = walls[w];
                List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
                if (path.Count < 2 || wall.Thickness <= 0 || wall.IsFree)
                {
                    continue; // tường vùng tự do: chưa đặt cửa (ghi plan)
                }

                var frame = new WallPathFrame(path, wall.Closed);
                double left = wall.LeftFaceOffset;
                double right = left - wall.Thickness;
                double lo = double.MaxValue, hi = double.MinValue;
                int count = 0;
                foreach (Vector2 p in points)
                {
                    double station = frame.Project(p, out double side);
                    if (side > left + BandSlack || side < right - BandSlack || !frame.Locate(station, out int segment, out double t))
                    {
                        continue;
                    }

                    Vector2 foot = frame.PointAt(segment, t, 0);
                    if (Math.Abs((p - foot).Dot(frame.Direction(segment))) > Tol)
                    {
                        continue; // ngoài đầu tường
                    }

                    count++;
                    lo = Math.Min(lo, station);
                    hi = Math.Max(hi, station);
                }

                lo = Math.Max(0, lo);
                hi = Math.Min(frame.Total, hi);
                if (count <= bestCount || hi - lo < MinWidth)
                {
                    continue;
                }

                XrefDoorPlacement? placement = Place(w, frame, left, right, lo, hi, shapes);
                if (placement != null)
                {
                    best = placement;
                    bestCount = count;
                }
            }

            return best;
        }

        /// <summary>
        /// Hình cửa nằm NGANG qua tường chứ không dọc theo nó (người dùng 10/12, ảnh cửa lùa ở khe: thanh ray chạm mặt tường bên cạnh → bị đặt nhầm thành ô trên tường đó): bề sâu
        /// hình theo phương vuông góc tường không được quá 1,3 × bề rộng ô + bề dày + 100 (cửa cánh mở: sâu ≈ rộng + dày; cửa sổ bục: sâu &lt; rộng). Quá → cửa tự do.
        /// </summary>
        public static bool AlongWall(XrefDoorPlacement place, IReadOnlyList<DoorSampleShape> shapes)
        {
            if (place is null)
            {
                throw new ArgumentNullException(nameof(place));
            }

            List<Vector2> points = Points(shapes);
            if (points.Count == 0)
            {
                return false;
            }

            Vector2 y = place.Frame.Y;
            double depth = points.Max(p => p.Dot(y)) - points.Min(p => p.Dot(y));
            return depth <= (place.Width * 1.3) + place.Frame.Thickness + 100;
        }

        /// <summary>
        /// Khung đặt mẫu của cửa TỰ DO (không nằm trong tường — người dùng 10/12): cửa ở KHE giữa hai tường thẳng hàng → khung như khi nối khe (<see cref="BridgeGap"/>, chỉ để lấy
        /// hướng / bề rộng / bề dày — KHÔNG đổi tường nào); còn lại → đoán theo hình (<see cref="FreeDoors.Guess"/>). null = không đủ nét.
        /// </summary>
        public static DoorPlanFrame? FreeFrame(IReadOnlyList<Wall> walls, IReadOnlyList<DoorSampleShape> shapes)
        {
            if (walls != null && BridgeGap(walls, shapes) is (int _, int _, Wall bridged) && Locate(new[] { bridged }, shapes) is XrefDoorPlacement place
                && AlongWall(place, shapes))
            {
                return place.Frame;
            }

            return FreeDoors.Guess(shapes);
        }

        /// <summary>Ô cửa [lo, hi] trên tường → khung đặt mẫu (khe hai mặt tường + cung cánh) → bản lề / phía mở theo chiều vẽ của tường.</summary>
        private static XrefDoorPlacement? Place(int wall, WallPathFrame frame, double left, double right, double lo, double hi, IReadOnlyList<DoorSampleShape> shapes)
        {
            if (!frame.Locate(lo, out int s0, out double t0) || !frame.Locate(hi, out int s1, out double t1))
            {
                return null;
            }

            var gaps = new List<Segment2>
            {
                new Segment2(frame.PointAt(s0, t0, left), frame.PointAt(s1, t1, left)),
                new Segment2(frame.PointAt(s0, t0, right), frame.PointAt(s1, t1, right)),
            };
            if (!(DoorSamples.PlanFrame(gaps, shapes) is DoorPlanFrame plan))
            {
                return null;
            }

            // Mép ô cách đầu tường ≤ 4 mm (bắt điểm lệch) → khít đầu tường (16/12, spec deploy-precision mục 3).
            bool atStart = lo <= Tolerance.Draft, atEnd = frame.Total - hi <= Tolerance.Draft;
            lo = atStart ? 0 : lo;
            hi = atEnd ? frame.Total : hi;
            double width = DoorSamples.RoundWidth(hi - lo);
            // Bề rộng làm tròn có thể nhô quá đầu tường vài phần mm (cửa sổ sát đầu tường kéo tới — thử AutoCAD 02/12, lượt 5) → dịch ô vào trong tường; mép khít đầu tường giữ khít.
            double center = atStart && !atEnd ? width / 2
                : atEnd && !atStart ? frame.Total - (width / 2)
                : Math.Min(Math.Max((lo + hi) / 2, width / 2), frame.Total - (width / 2));
            int segment = s0;
            bool hingeAtStart = plan.X.Dot(frame.Direction(segment)) >= 0;
            bool toLeft = plan.Y.Dot(frame.Normal(segment)) >= 0;
            var placed = new DoorPlanFrame(plan.Origin, plan.X, plan.Y, width, Math.Abs(left - right));
            return new XrefDoorPlacement(wall, center, width, hingeAtStart ? OpeningHinge.Start : OpeningHinge.End, toLeft ? OpeningSwing.Left : OpeningSwing.Right, placed);
        }

        /// <summary>Điểm của nét (cung chia dây) — để đo phần nằm trong tường.</summary>
        private static List<Vector2> Points(IEnumerable<DoorSampleShape>? shapes)
        {
            var result = new List<Vector2>();
            foreach (DoorSampleShape shape in (shapes ?? Enumerable.Empty<DoorSampleShape>()).Where(s => !s.IsHatch))
            {
                foreach (List<BulgePoint> loop in shape.Points())
                {
                    result.AddRange(DoorSamples.Flatten(loop, shape.Closed, 5));
                }
            }

            return result;
        }

        /// <summary>
        /// Block cửa nằm trong KHE giữa hai tường thẳng hàng (bước Tường không nối qua khe — vd. điểm chèn block cách xa hình cửa): hai tường thẳng song song, khe 200–3500 chứa ≥ 2
        /// điểm nét cửa trong bề dày tường thứ nhất. Cùng kiểu / dày / tầng, cùng tim (lệch ≤ 2 mm) → kéo đầu tường thứ nhất tới tường kia rồi gộp (<see cref="WallMerge.Merge"/> —
        /// giữ cửa đã có); khác bề dày / tim nhưng hai dải chồng nhau (tường 200 dưới cửa sổ, hai vách 100 trên — thử file thật 01/12) → chỉ kéo tường thứ nhất tới đầu tường kia,
        /// <c>Removed</c> = −1. Trả chỉ số tường giữ (mang tường mới) + tường bị gộp (xóa); không có → null. Tường vùng tự do không nối.
        /// </summary>
        public static (int Kept, int Removed, Wall Merged)? BridgeGap(IReadOnlyList<Wall> walls, IReadOnlyList<DoorSampleShape> shapes)
        {
            List<Vector2> points = Points(shapes);
            if (walls is null || points.Count == 0)
            {
                return null;
            }

            for (int i = 0; i < walls.Count; i++)
            {
                if (!(Straight(walls[i]) is (Vector2 p0, Vector2 p1)))
                {
                    continue;
                }

                Wall a = walls[i];
                Vector2 u = (p1 - p0).Normalized();
                Vector2 n = u.PerpendicularLeft();
                double center = p0.Dot(n) + a.CenterOffset;
                double aHi = Math.Max(p0.Dot(u), p1.Dot(u));
                // Mọi tường bên kia khe hợp lệ → lấy tường GẦN NHẤT (khe ngắn nhất), cùng khe thì ưu tiên tường cùng tim (gộp). Trước lấy tường đầu tiên duyệt tới → kéo tường
                // dưới qua cả đoạn tường gãy khúc tới tường trên lệch tim 100 (thử file thật 02/12: hai nét tim chồng nhau, vùng thủng).
                (int J, double Gap, bool Same)? best = null;
                for (int j = 0; j < walls.Count; j++)
                {
                    if (j == i || !(Straight(walls[j]) is (Vector2 q0, Vector2 q1)))
                    {
                        continue;
                    }

                    Wall b = walls[j];
                    Vector2 ub = (q1 - q0).Normalized();
                    Vector2 nb = ub.PerpendicularLeft();
                    double cross = Math.Abs(u.Cross(ub));
                    if (cross > MaxKink)
                    {
                        continue;
                    }

                    // Cùng tim + cùng bề dày → gộp hai tường; khác (tường 200 dưới cửa, hai vách 100 trên cửa — thử file thật 01/12) nhưng hai dải tường chồng nhau → chỉ kéo
                    // tường chứa cửa tới đầu tường kia. Tường xiên đối tác vẽ gãy nhẹ từng đoạn (lệch ≤ ~1° — ảnh 02/12, lượt 5) → so tim ở ĐẦU tường kia giáp khe.
                    Vector2 near = q0.Dot(u) <= q1.Dot(u) ? q0 : q1;
                    double bCenter = (near + (nb * b.CenterOffset)).Dot(n);
                    bool same = cross <= 0.003 && Math.Abs(a.Thickness - b.Thickness) <= 0.5 && Math.Abs((q0 + (nb * b.CenterOffset)).Dot(n) - center) <= 2
                        && Math.Abs((q1 + (nb * b.CenterOffset)).Dot(n) - center) <= 2;
                    if (!same && Math.Abs(bCenter - center) >= ((a.Thickness + b.Thickness) / 2) - BandSlack)
                    {
                        continue;
                    }

                    double gapTo = near.Dot(u);
                    if (gapTo - aHi < MinWidth || gapTo - aHi > WallTrace.MaxOpening || !Clear(walls, i, j, u, n, center, aHi, gapTo, a.Thickness))
                    {
                        continue; // khe phải TRỐNG: trước kéo tường xiên qua cả mấy đoạn tường lệch hướng tới tường thẳng hàng cách 3,4 m (thử file 02/12, lượt 5)
                    }

                    double half = (a.Thickness / 2) + BandSlack;
                    int inside = points.Count(p => Math.Abs(p.Dot(n) - center) <= half && p.Dot(u) >= aHi - BandSlack && p.Dot(u) <= gapTo + BandSlack);
                    if (inside < 2)
                    {
                        continue;
                    }

                    double gap = gapTo - aHi;
                    if (best is null || gap < best.Value.Gap - Tol || (Math.Abs(gap - best.Value.Gap) <= Tol && same && !best.Value.Same))
                    {
                        best = (j, gap, same);
                    }
                }

                int k = p1.Dot(u) >= p0.Dot(u) ? 1 : 0;
                if (!(best is (int bj, double bGap, bool bSame)))
                {
                    // Không có tường thẳng bên kia mà cửa nằm nối dài tường này, đầu kia cửa CHẠM một tường khác (vùng tự do — đoạn tường xiên vẽ côn, ảnh 02/12, lượt 5) → kéo tường tới hết cửa.
                    double half0 = (a.Thickness / 2) + BandSlack;
                    List<double> beyond = points.Where(p => Math.Abs(p.Dot(n) - center) <= half0 && p.Dot(u) >= aHi - BandSlack && p.Dot(u) <= aHi + WallTrace.MaxOpening)
                        .Select(p => p.Dot(u)).ToList();
                    double far = beyond.Count >= 2 ? beyond.Max() : aHi;
                    if (far - aHi < MinWidth / 2 || !Clear(walls, i, -1, u, n, center, aHi, far, a.Thickness) || Clear(walls, i, -1, u, n, center, far - 12, far + 32, a.Thickness))
                    {
                        continue;
                    }

                    Wall longer = WallStorage.Clone(a);
                    Vector2 to = (k == 1 ? p1 : p0) + (u * (far - aHi));
                    longer.Path[k] = new WallVertex(to.X, to.Y, longer.Path[k].Bulge);
                    longer.Joins = new WallJoins();
                    return (i, -1, longer);
                }

                Wall extended = WallStorage.Clone(a);
                Vector2 moved = (k == 1 ? p1 : p0) + (u * bGap);
                extended.Path[k] = new WallVertex(moved.X, moved.Y, extended.Path[k].Bulge);
                if (bSame && WallMerge.Merge(extended, walls[bj]).Wall is Wall merged)
                {
                    return (i, bj, merged);
                }

                extended.Joins = new WallJoins();
                return (i, -1, extended); // khác bề dày / tim (hoặc không gộp được) → chỉ kéo tường chứa cửa tới đầu tường kia
            }

            return null;
        }

        /// <summary>
        /// Hai tường thẳng nối qua khe lệch hướng tối đa (sin góc, ~1,1°) — lệch thì chỉ kéo thẳng tường chứa cửa tới đầu tường kia (không gộp thành tường gãy khúc: ô cửa chạm đỉnh gãy
        /// bị chặn "vượt qua nách tường" — thử AutoCAD 02/12, lượt 5).
        /// </summary>
        private const double MaxKink = 0.02;

        /// <summary>
        /// Khe dọc tường (khung <paramref name="u"/> / <paramref name="n"/>, tim <paramref name="center"/>, từ <paramref name="from"/> tới <paramref name="to"/>, rộng bề dày) không có
        /// đường vẽ / đường bao của tường nào khác (trừ <paramref name="self"/> và <paramref name="other"/>) — điểm thử mỗi 50 mm.
        /// </summary>
        private static bool Clear(IReadOnlyList<Wall> walls, int self, int other, Vector2 u, Vector2 n, double center, double from, double to, double thickness)
        {
            double half = thickness / 2;
            for (int k = 0; k < walls.Count; k++)
            {
                Wall w = walls[k];
                if (k == self || k == other || w?.Path is null || w.Path.Count < 2)
                {
                    continue;
                }

                List<Vector2> loop = w.IsFree ? w.Outline!.Select(v => new Vector2(v.X, v.Y)).ToList() : w.Points.ToList();
                bool closed = w.IsFree || w.Closed;
                int count = closed ? loop.Count : loop.Count - 1;
                for (int s = 0; s < count; s++)
                {
                    Vector2 p = loop[s], q = loop[(s + 1) % loop.Count];
                    int steps = Math.Max(1, (int)Math.Ceiling(p.DistanceTo(q) / 50));
                    for (int t = 0; t <= steps; t++)
                    {
                        Vector2 x = p + ((q - p) * ((double)t / steps));
                        double along = x.Dot(u);
                        if (along > from + 2 && along < to - 2 && Math.Abs(x.Dot(n) - center) < half - 2)
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Ô cửa nằm gọn trong MỘT đoạn tường, giữa hai nách (luật <see cref="WallValidator"/> — ô vượt nách làm hỏng cả lệnh Cửa, thử AutoCAD 02/12 lượt 5) → đặt được; không → giữ
        /// block, báo.
        /// </summary>
        public static bool FitsSegment(Wall wall, XrefDoorPlacement place)
        {
            if (wall?.Path is null || place is null)
            {
                return false;
            }

            var frame = new WallPathFrame(Polyline2.RemoveDuplicates(wall.Points, wall.Closed), wall.Closed);
            IReadOnlyList<(double Lo, double Hi)> limits = WallGeometry.SegmentLimits(wall);
            return frame.Locate(place.Station, out int segment, out double center) && segment < limits.Count
                && center - (place.Width / 2) >= limits[segment].Lo - Tolerance.Length && center + (place.Width / 2) <= limits[segment].Hi + Tolerance.Length;
        }

        /// <summary>Mẫu mặt bằng của kiểu và của cửa đang dò cùng bề sâu trong tường (±5 mm); thiếu một bên → coi như cùng.</summary>
        private static bool SamePlanDepth(DoorType type, DoorSample? plan)
        {
            DoorSample? own = type.Style?.Sample(DoorViewKind.Plan);
            return plan is null || own is null || Math.Abs(own.Depth - plan.Depth) <= 5;
        }

        /// <summary>Tường hở hai đỉnh, không cung → hai đầu; khác → null.</summary>
        private static (Vector2 Start, Vector2 End)? Straight(Wall? wall)
        {
            if (wall is null || wall.Closed || wall.IsFree || wall.Path is null || wall.Path.Count != 2 || Math.Abs(wall.Path[0].Bulge) > 1e-9 || wall.Thickness <= 0)
            {
                return null;
            }

            var start = new Vector2(wall.Path[0].X, wall.Path[0].Y);
            var end = new Vector2(wall.Path[1].X, wall.Path[1].Y);
            return start.DistanceTo(end) > Tol ? (start, end) : ((Vector2, Vector2)?)null;
        }

        /// <summary>
        /// Nét rời của đối tác (khung / kính cửa sổ vẽ bằng line, polyline trên layer cửa — ngoài block) nằm trọn trong ô cửa vừa đặt (dọc: ô cửa nới <paramref name="slack"/>;
        /// ngang: bề dày tường nới <paramref name="slack"/>) → đã thành cửa tool, xóa (thử file thật 01/12: còn nét khung cửa sổ đè lên cửa tool).
        /// </summary>
        public static bool InsideOpening(Wall wall, XrefDoorPlacement place, IEnumerable<Vector2> points, double slack = 20)
        {
            List<Vector2> list = (points ?? Enumerable.Empty<Vector2>()).ToList();
            if (wall is null || place is null || list.Count == 0)
            {
                return false;
            }

            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            if (path.Count < 2)
            {
                return false;
            }

            var frame = new WallPathFrame(path, wall.Closed);
            double left = wall.LeftFaceOffset, right = left - wall.Thickness;
            return list.All(p =>
            {
                double station = frame.Project(p, out double side);
                return station >= place.Start - slack && station <= place.End + slack && side <= left + slack && side >= right - slack;
            });
        }

        /// <summary>
        /// Nét rời nằm ĐÚNG trên một mặt tường (mọi điểm cách mặt trái hoặc mặt phải ≤ <paramref name="tolerance"/>, cùng một mặt) — nét mặt tường / bệ đối tác kẻ qua ô cửa
        /// (cửa sổ 100 đặt ở nửa ngoài tường 200: nét mặt trong chạy qua ô — ảnh thử 02/12 "chuẩn cửa sổ xong thiếu nét"). Không phải khung cửa: giữ lại thành NÉT THẤY.
        /// </summary>
        public static bool OnFace(Wall wall, IEnumerable<Vector2> points, double tolerance = 2)
        {
            List<Vector2> list = (points ?? Enumerable.Empty<Vector2>()).ToList();
            if (wall is null || list.Count < 2)
            {
                return false;
            }

            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            if (path.Count < 2)
            {
                return false;
            }

            var frame = new WallPathFrame(path, wall.Closed);
            double left = wall.LeftFaceOffset, right = left - wall.Thickness;
            var sides = list.Select(p => { frame.Project(p, out double side); return side; }).ToList();
            return sides.All(s => Math.Abs(s - left) <= tolerance) || sides.All(s => Math.Abs(s - right) <= tolerance);
        }

        /// <summary>Gốc lưới 1 mm (<see cref="UnitGrid"/>) theo mặt các tường thẳng trục đã chuẩn hóa (tường ngang → Y, tường đứng → X; trọng số = dài tường).</summary>
        public static (double X, double Y) GridOrigin(IEnumerable<Wall> walls)
        {
            var xs = new List<(double, double)>();
            var ys = new List<(double, double)>();
            foreach (Wall wall in walls ?? Enumerable.Empty<Wall>())
            {
                if (!(Straight(wall) is (Vector2 p0, Vector2 p1)))
                {
                    continue;
                }

                Vector2 u = (p1 - p0).Normalized();
                Vector2 n = u.PerpendicularLeft();
                double length = p0.DistanceTo(p1);
                double left = wall.LeftFaceOffset, right = left - wall.Thickness;
                if (Math.Abs(u.Y) <= 1e-9)
                {
                    ys.Add((p0.Y + (n.Y * left), length));
                    ys.Add((p0.Y + (n.Y * right), length));
                }
                else if (Math.Abs(u.X) <= 1e-9)
                {
                    xs.Add((p0.X + (n.X * left), length));
                    xs.Add((p0.X + (n.X * right), length));
                }
            }

            return (UnitGrid.Origin(xs), UnitGrid.Origin(ys));
        }

        /// <summary>
        /// Ô cửa trên tường thẳng trục X / Y → dời (≤ 0,5 mm) cho hai mép ô nằm đúng lưới 1 mm của các nét đã chuẩn hóa (<see cref="UnitGrid"/>, gốc
        /// <paramref name="originX"/> / <paramref name="originY"/>) — dim tạm tới mép cửa ra số nguyên (người dùng 02/12: "move cửa về thành 382"). Tường xiên / cong: giữ.
        /// </summary>
        public static XrefDoorPlacement RoundToGrid(Wall wall, XrefDoorPlacement place, double originX, double originY)
        {
            if (wall is null || place is null || !(Straight(wall) is (Vector2 p0, Vector2 p1)))
            {
                return place!;
            }

            Vector2 u = (p1 - p0).Normalized();
            double coordinate, origin, sign;
            if (Math.Abs(u.Y) <= 1e-9)
            {
                coordinate = p0.X + (u.X * place.Start);
                origin = originX;
                sign = Math.Sign(u.X);
            }
            else if (Math.Abs(u.X) <= 1e-9)
            {
                coordinate = p0.Y + (u.Y * place.Start);
                origin = originY;
                sign = Math.Sign(u.Y);
            }
            else
            {
                return place;
            }

            double shift = (UnitGrid.Round(coordinate, origin) - coordinate) * sign;
            double width = Math.Round(place.Width, MidpointRounding.AwayFromZero);
            return new XrefDoorPlacement(place.Wall, place.Start + shift + (width / 2), width, place.Hinge, place.Swing, place.Frame);
        }

        /// <summary>Hai ô cửa trên cùng tường chồng nhau (chạy lại lệnh: cửa đã đặt → bỏ qua bản chèn đó).</summary>
        public static bool Overlaps(Wall wall, double start, double end) =>
            (wall?.Openings ?? new List<WallOpening>()).Any(o => o.Start < end - Tol && o.End > start + Tol);

        /// <summary>Kiểu ký hiệu theo loại + số cung cánh của mẫu mặt bằng: cửa đi 1 cung = 1 cánh, ≥ 2 = 2 cánh, không cung = cửa trượt; cửa sổ / ô trống theo loại.</summary>
        public static string SymbolFor(string kind, DoorSample? plan)
        {
            if (kind == XrefDoorKind.Window)
            {
                return DoorSymbol.Window;
            }

            if (kind == XrefDoorKind.Hole)
            {
                return DoorSymbol.Hole;
            }

            int arcs = 0;
            foreach (DoorSampleShape shape in (plan?.Shapes ?? new List<DoorSampleShape>()).Where(s => !s.IsHatch))
            {
                foreach (List<BulgePoint> loop in shape.Points())
                {
                    int n = loop.Count;
                    for (int i = 0; i < n; i++)
                    {
                        if ((i + 1 < n || shape.Closed) && DoorSamples.ArcOf(loop[i].Point, loop[(i + 1) % n].Point, loop[i].Bulge) is Curve2 arc
                            && arc.Sweep < Math.PI * 1.01 && arc.Radius > 200)
                        {
                            arcs++;
                        }
                    }
                }
            }

            return arcs >= 2 ? DoorSymbol.Door2 : arcs == 1 ? DoorSymbol.Door1 : DoorSymbol.Sliding;
        }

        /// <summary>Mã kế tiếp cùng tiền tố (<see cref="XrefDoorKind.Prefix"/>) = số LỚN NHẤT đang dùng trong bộ kiểu + 1 — không bao giờ trùng mã kiểu khác.</summary>
        public static string NextCode(IEnumerable<DoorType>? types, string kind)
        {
            string prefix = XrefDoorKind.Prefix(kind);
            int max = 0;
            foreach (DoorType type in types ?? Enumerable.Empty<DoorType>())
            {
                string code = type?.Code ?? string.Empty;
                if (code.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(code.Substring(prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
                {
                    max = Math.Max(max, n);
                }
            }

            return prefix + (max + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Mục của mẫu block (không phân biệt hoa thường); null = chưa hỏi.</summary>
        public static XrefDoorMap? Find(IEnumerable<XrefDoorMap>? maps, string? block) =>
            maps?.FirstOrDefault(m => string.Equals(m.Block, block, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Kiểu cửa tool cho ô rộng <paramref name="width"/> của mẫu <paramref name="map"/>: đã có (cùng mẫu, cùng bề rộng, kiểu còn trong bộ) → dùng lại; chưa → tạo kiểu mới
        /// (mã kế tiếp theo loại, cao / bậu của mẫu, mẫu mặt bằng = hình block) thêm vào <paramref name="types"/> và nhớ vào <paramref name="map"/>.
        /// </summary>
        public static DoorType TypeFor(XrefDoorMap map, List<DoorType> types, double width, DoorSample? plan, ProjectSettings? project, out bool created) =>
            TypeFor(map, types, width, plan, project, null, out created);

        /// <summary>Như trên; <paramref name="placement"/> = vị trí mẫu trong tường đo từ block gốc (<see cref="DoorSamples.FromPlanFrame(IEnumerable{DoorSampleShape}, DoorPlanFrame, out string)"/>).</summary>
        public static DoorType TypeFor(XrefDoorMap map, List<DoorType> types, double width, DoorSample? plan, ProjectSettings? project, string? placement, out bool created)
        {
            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            if (types is null)
            {
                throw new ArgumentNullException(nameof(types));
            }

            created = false;
            double w = DoorSamples.RoundWidth(width);
            // Cùng block + cùng rộng mà hình mặt bằng khác bề sâu (khuôn sát mặt kia của tường 200 / khuôn đầy tường 100 — thử AutoCAD 02/12, lượt 5: dùng chung một kiểu →
            // mẫu của cửa đầu làm cửa kia lệch ra ngoài tường) → kiểu riêng; mỗi kiểu một dòng cỡ trong sổ mẫu.
            XrefDoorSize? size = null;
            foreach (XrefDoorSize s in map.Sizes.Where(s => Math.Abs(s.Width - w) < 0.5))
            {
                if (!(DoorTypeRules.Find(types, s.TypeId) is DoorType known))
                {
                    size ??= s; // kiểu cũ đã bị xóa khỏi bộ → dùng lại dòng này cho kiểu mới
                    continue;
                }

                if (SamePlanDepth(known, plan))
                {
                    return known;
                }
            }

            DoorType type = CreateType(map.Block, map.Kind, map.Height, map.Sill, NextCode(types, XrefDoorKind.Normalize(map.Kind)), types, w, plan, project, placement);
            if (size is null)
            {
                map.Sizes.Add(new XrefDoorSize { Width = w, TypeId = type.Id });
            }
            else
            {
                size.TypeId = type.Id; // kiểu cũ đã bị xóa khỏi bộ → kiểu mới, mã mới
            }

            created = true;
            return type;
        }

        /// <summary>
        /// Tạo kiểu cửa tool mới từ hình cửa đối tác và thêm vào <paramref name="types"/>: ký hiệu theo loại + số cung cánh, mẫu mặt bằng = <paramref name="plan"/> (ô trống
        /// không có mẫu), mô tả "<paramref name="sample"/> &lt;rộng&gt;". Dùng chung cho sổ mẫu (<see cref="TypeFor(XrefDoorMap, List{DoorType}, double, DoorSample, ProjectSettings, string, out bool)"/>)
        /// và nhóm cửa (<see cref="XrefDoorGroups.Resolve"/>).
        /// </summary>
        public static DoorType CreateType(string? sample, string? kind, double height, double sill, string code, List<DoorType> types, double width, DoorSample? plan,
            ProjectSettings? project, string? placement)
        {
            if (types is null)
            {
                throw new ArgumentNullException(nameof(types));
            }

            double w = DoorSamples.RoundWidth(width);
            string normalized = XrefDoorKind.Normalize(kind);
            string symbol = SymbolFor(normalized, plan);
            var style = new OpeningStyle();
            if (plan != null && normalized != XrefDoorKind.Hole)
            {
                plan.ForWidth = w;
                plan.ForHeight = height;
                style.SetSample(DoorViewKind.Plan, plan);
                if (placement != null)
                {
                    style.DepthPlacement = DoorDepthPlacement.Normalize(placement);
                }
            }

            var type = new DoorType
            {
                Id = Guid.NewGuid().ToString("D"),
                Code = code,
                Description = (sample ?? string.Empty) + " " + w.ToString("0.#", CultureInfo.InvariantCulture),
                DoorTypeId = DoorTypeRules.CategoryFor(project, symbol),
                Symbol = symbol,
                Width = w,
                Height = height,
                SillHeight = sill,
                Style = style.Normalize(),
            };
            types.Add(type);
            return type;
        }
    }
}
