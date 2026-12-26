using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Core.Interior
{
    /// <summary>
    /// Mặt để áp đồ (spec interior/furniture-free-place.md): đoạn thẳng trên MẶT HOÀN THIỆN (lớp vữa nếu có — AGENTS mục 30), pháp tuyến hướng ra khỏi tường (vào phòng).
    /// </summary>
    public readonly struct FurnitureFace
    {
        public FurnitureFace(Segment2 line, Vector2 normal, double thickness)
        {
            Line = line;
            Normal = normal;
            Thickness = thickness;
        }

        public Segment2 Line { get; }

        public Vector2 Normal { get; }

        /// <summary>Dày khối phía sau mặt (mm): con trỏ lọt vào trong thân tường vẫn nhận mặt gần hơn.</summary>
        public double Thickness { get; }
    }

    /// <summary>Mặt áp đồ của tường / cột. Thuần — test <c>FurniturePlacementTests</c>.</summary>
    public static class FurnitureFaces
    {
        /// <summary>Hai mặt hoàn thiện của tường (có trát → mặt lớp vữa); tường vùng tự do → các cạnh đường bao thật.</summary>
        public static List<FurnitureFace> FromWall(Wall wall)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (wall.IsFree)
            {
                return FromOutline(wall.Outline!.Select(v => new Vector2(v.X, v.Y)).ToList(), Math.Max(1, wall.Thickness));
            }

            var result = new List<FurnitureFace>();
            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            if (path.Count < 2)
            {
                return result;
            }

            var layout = new WallLayout(wall, useJoins: false);
            double total = layout.LeftFinish - layout.RightFinish;
            double miter = 4 * Math.Max(total, 1);
            foreach ((double offset, double side) in new[] { (layout.LeftFinish, 1.0), (layout.RightFinish, -1.0) })
            {
                foreach (Segment2 line in Polyline2.Segments(Polyline2.Offset(path, wall.Closed, offset, miter), wall.Closed))
                {
                    if (!line.IsDegenerate)
                    {
                        result.Add(new FurnitureFace(line, line.LeftNormal * side, total));
                    }
                }
            }

            return result;
        }

        /// <summary>Cạnh của một khối kín (cột, tường vùng tự do), pháp tuyến ra ngoài.</summary>
        public static List<FurnitureFace> FromOutline(IReadOnlyList<Vector2> outline, double thickness)
        {
            var result = new List<FurnitureFace>();
            List<Vector2> points = Polyline2.RemoveDuplicates(outline ?? Array.Empty<Vector2>(), true);
            if (points.Count < 3)
            {
                return result;
            }

            double area = 0;
            for (int i = 0; i < points.Count; i++)
            {
                area += points[i].Cross(points[(i + 1) % points.Count]);
            }

            double side = area >= 0 ? -1 : 1; // ngược kim đồng hồ: bên trong nằm bên trái cạnh → ra ngoài = bên phải
            foreach (Segment2 line in Polyline2.Segments(points, true))
            {
                if (!line.IsDegenerate)
                {
                    result.Add(new FurnitureFace(line, line.LeftNormal * side, thickness));
                }
            }

            return result;
        }
    }

    /// <summary>
    /// Khung bao của món theo toạ độ khối (trước khi lật / xoay): x dọc tường, +y vào phòng. <see cref="Base"/> = đường y áp mặt tường (đồ dựng sẵn: 0 — bàn ăn chừa ghế phía tường;
    /// block thư viện / bản vẽ: mép sau thật của hình, dù điểm gốc block đặt ở đâu).
    /// </summary>
    public readonly struct FurnitureBox
    {
        public FurnitureBox(double x0, double y0, double x1, double y1, double wallLine)
        {
            X0 = Math.Min(x0, x1);
            X1 = Math.Max(x0, x1);
            Y0 = Math.Min(y0, y1);
            Y1 = Math.Max(y0, y1);
            Base = wallLine;
        }

        public double X0 { get; }

        public double Y0 { get; }

        public double X1 { get; }

        public double Y1 { get; }

        public double Base { get; }

        public double Width => X1 - X0;

        public double Depth => Y1 - Y0;

        public Vector2 Center => new Vector2((X0 + X1) / 2, (Y0 + Y1) / 2);

        /// <summary>Khung của đồ dựng sẵn (tính cả ghế của bàn ăn / bàn làm việc).</summary>
        public static FurnitureBox Of(FurnitureShape shape)
        {
            if (shape is null)
            {
                throw new ArgumentNullException(nameof(shape));
            }

            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            void Add(double x, double y)
            {
                x0 = Math.Min(x0, x);
                x1 = Math.Max(x1, x);
                y0 = Math.Min(y0, y);
                y1 = Math.Max(y1, y);
            }

            foreach ((IReadOnlyList<Vector2> points, bool _) in shape.Strokes())
            {
                foreach (Vector2 p in points)
                {
                    Add(p.X, p.Y);
                }
            }

            return x1 < x0 ? new FurnitureBox(-50, 0, 50, 100, 0) : new FurnitureBox(x0, y0, x1, y1, 0);
        }

        /// <summary>Bốn góc trên bản vẽ của món đặt theo <paramref name="pose"/>.</summary>
        public List<Vector2> Corners(FurniturePose pose) => new List<Vector2>
        {
            pose.Map(new Vector2(X0, Y0)), pose.Map(new Vector2(X1, Y0)), pose.Map(new Vector2(X1, Y1)), pose.Map(new Vector2(X0, Y1)),
        };
    }

    /// <summary>Chỗ đặt bản chèn: điểm chèn, góc xoay (radian), lật gương trái ↔ phải (tỷ lệ X = −1).</summary>
    public readonly struct FurniturePose
    {
        public FurniturePose(Vector2 position, double rotation, bool mirrored)
        {
            Position = position;
            Rotation = rotation;
            Mirrored = mirrored;
        }

        public Vector2 Position { get; }

        public double Rotation { get; }

        public bool Mirrored { get; }

        /// <summary>Điểm trong khối → trên bản vẽ.</summary>
        public Vector2 Map(Vector2 local)
        {
            double x = Mirrored ? -local.X : local.X, c = Math.Cos(Rotation), s = Math.Sin(Rotation);
            return Position + new Vector2((x * c) - (local.Y * s), (x * s) + (local.Y * c));
        }
    }

    /// <summary>Một món đã có trên bản vẽ: bốn góc khung bao, tâm, hướng ngang của món.</summary>
    public sealed class PlacedFurniture
    {
        /// <param name="bottom">Đáy món cách sàn (mm).</param>
        /// <param name="top">Đỉnh món (mm); ≤ đáy = chưa biết cao → coi như chiếm mọi độ cao.</param>
        public PlacedFurniture(IReadOnlyList<Vector2> corners, Vector2 axis, double bottom = 0, double top = 0)
        {
            Bottom = bottom;
            Top = top;
            Corners = corners ?? throw new ArgumentNullException(nameof(corners));
            Axis = axis;
            Center = corners.Count == 0 ? Vector2.Zero : corners.Aggregate(Vector2.Zero, (a, b) => a + b) / corners.Count;
        }

        public IReadOnlyList<Vector2> Corners { get; }

        public Vector2 Axis { get; }

        public Vector2 Center { get; }

        public double Bottom { get; }

        public double Top { get; }

        /// <summary>Cùng độ cao với khoảng [bottom, top] → cản nhau. Gương trên lavabo, tủ bếp trên / dưới: không cản. Chưa biết cao → cản.</summary>
        public bool Blocks(double bottom, double top) => top <= bottom || Top <= Bottom || (Bottom < top - 1 && Top > bottom + 1);
    }

    /// <summary>Lựa chọn khi rê đồ (nhớ trên máy — AGENTS mục 22).</summary>
    public sealed class FurnitureSnapOptions
    {
        /// <summary>Áp tường (tắt = Tự do: món đứng đúng con trỏ, chồng lên đồ khác được).</summary>
        public bool SnapToWall { get; set; } = true;

        /// <summary>Khoảng con trỏ → mặt tường còn áp (mm); món sâu hơn thì lấy độ sâu của món.</summary>
        public double Reach { get; set; } = 600;

        /// <summary>Bước làm tròn khoảng cách tới góc / đồ gần hơn (mm); 0 = tắt.</summary>
        public double Step { get; set; }

        /// <summary>Hút sát góc / sát đồ bên cạnh khi cách ≤ số này (mm).</summary>
        public double FlushMagnet { get; set; } = 60;

        /// <summary>Hút vào giữa khoảng trống (EQ), mm.</summary>
        public double CenterMagnet { get; set; } = 80;

        /// <summary>Hút thẳng tâm với đồ đối diện, mm.</summary>
        public double AlignMagnet { get; set; } = 60;

        /// <summary>Góc ở chỗ trống (radian; đã gồm UCS + số lần xoay).</summary>
        public double FreeRotation { get; set; }

        /// <summary>Đang áp tường: số lần xoay 90° (mặt nào của món quay lưng vào tường). Không nhớ — món mới lại quay lưng vào tường.</summary>
        public int WallTurn { get; set; }

        public bool Mirrored { get; set; }

        /// <summary>Đáy / đỉnh món đang rê (mm trên sàn); đỉnh ≤ đáy = chưa biết cao.</summary>
        public double Bottom { get; set; }

        public double Top { get; set; }

        /// <summary>Tim món cách tường bên (mm) — bồn cầu 400; 0 = không dùng.</summary>
        public double Middle { get; set; }

        /// <summary>Hút thẳng tim với đồ KHÁC độ cao trên cùng mặt tường (gương ↔ lavabo) và hút tim cách tường, mm.</summary>
        public double AxisMagnet { get; set; } = 80;
    }

    /// <summary>Kết quả rê đồ: chỗ đặt + khoảng hai bên trên mặt tường (nếu đang áp tường).</summary>
    public sealed class FurnitureSpot
    {
        public FurniturePose Pose { get; internal set; }

        public bool OnWall { get; internal set; }

        /// <summary>
        /// Khoảng trống trên mặt tường, tính theo thứ tự NHÌN THẤY: Lower = trái (tường đứng: trên), Upper = phải (dưới). Chỗ trống: Lower = Start, Upper = End (chỉ có ô rộng).
        /// Dùng lại <see cref="OpeningSpot"/> của cửa để chung luật hút và gõ số.
        /// </summary>
        public OpeningSpot Span { get; internal set; } = new OpeningSpot();

        /// <summary>Gốc station trên mặt tường.</summary>
        public Vector2 Origin { get; internal set; }

        /// <summary>Chiều station tăng (trái → phải, trên → dưới).</summary>
        public Vector2 Along { get; internal set; } = Vector2.UnitX;

        /// <summary>Hướng vào phòng.</summary>
        public Vector2 Normal { get; internal set; } = Vector2.UnitY;

        /// <summary>Khoảng từ mặt tường tới mép trước của món.</summary>
        public double Front { get; internal set; }

        /// <summary>Sát góc / sát đồ bên cạnh.</summary>
        public bool Flush { get; internal set; }

        /// <summary>Khoảng trống hẹp hơn món: vẫn đặt được (không chặn — AGENTS mục 34), số đo đổi màu cảnh báo.</summary>
        public bool Fits { get; internal set; } = true;

        /// <summary>Tâm đồ đối diện đang thẳng hàng.</summary>
        public Vector2? AlignFrom { get; internal set; }

        /// <summary>Tim món đang đúng khoảng "tim cách tường".</summary>
        public bool MiddleSnapped { get; internal set; }

        /// <summary>Món xoay ngang (số lần xoay lẻ): bề dọc tường là CHIỀU SÂU của món.</summary>
        public bool Sideways { get; internal set; }

        public Vector2 PointAt(double station, double outward) => Origin + (Along * station) + (Normal * outward);
    }

    /// <summary>
    /// Mọi thứ quanh con trỏ khi đặt đồ: mặt tường tool / cột, đồ đã có, nét CAD của tường chưa chuẩn (cặp nét song song — dùng lại <see cref="RawWallIndex"/> của Đặt cửa).
    /// Đọc một lần khi vào lệnh; đặt thêm một món thì <see cref="Add"/>.
    /// </summary>
    public sealed class FurnitureScene
    {
        private readonly List<FurnitureFace> _faces;
        private readonly List<PlacedFurniture> _items;
        private readonly Dictionary<string, List<(double Lo, double Hi)>> _rawObstacles = new Dictionary<string, List<(double, double)>>(StringComparer.Ordinal);

        public FurnitureScene(IEnumerable<FurnitureFace>? faces, IEnumerable<PlacedFurniture>? items, RawWallIndex? raw = null)
        {
            _faces = (faces ?? Enumerable.Empty<FurnitureFace>()).Where(f => !f.Line.IsDegenerate).ToList();
            _items = (items ?? Enumerable.Empty<PlacedFurniture>()).Where(i => i != null && i.Corners.Count >= 3).ToList();
            Raw = raw;
        }

        public IReadOnlyList<FurnitureFace> Faces => _faces;

        public IReadOnlyList<PlacedFurniture> Items => _items;

        public RawWallIndex? Raw { get; }

        public void Add(PlacedFurniture item) => _items.Add(item ?? throw new ArgumentNullException(nameof(item)));

        /// <summary>
        /// Tường ngang (chỉ là nét CAD) chắn dải trước mặt tường: hai nét cùng vuông góc với mặt, cách nhau như bề dày tường — nét lẻ (trục, dim, nét đồ) không tính.
        /// </summary>
        /// <param name="key">Khóa nhớ kết quả của một mặt tường; null = không nhớ (hỏi một lần theo con trỏ).</param>
        internal IReadOnlyList<(double Lo, double Hi)> RawObstacles(string? key, Vector2 origin, Vector2 along, Vector2 normal, double depth)
        {
            if (Raw is null)
            {
                return Array.Empty<(double, double)>();
            }

            string id = key + "|" + Math.Round(normal.X, 3) + "|" + Math.Round(normal.Y, 3) + "|" + Math.Round(depth);
            if (key != null && _rawObstacles.TryGetValue(id, out List<(double Lo, double Hi)>? cached))
            {
                return cached;
            }

            var crossing = new List<double>();
            foreach (RawSegment segment in Raw.Segments)
            {
                if (Math.Abs(segment.Line.Vector.Dot(along)) <= 0.02 * segment.Line.Length
                    && FurniturePlacement.StripRange(new[] { segment.Line.Start, segment.Line.End }, false, origin, along, normal, 1, depth) is (double lo, double hi))
                {
                    crossing.Add((lo + hi) / 2);
                }
            }

            crossing.Sort();
            var result = new List<(double Lo, double Hi)>();
            for (int i = 0; i < crossing.Count; i++)
            {
                for (int k = i + 1; k < crossing.Count && crossing[k] - crossing[i] <= RawWallIndex.MaxThickness; k++)
                {
                    if (crossing[k] - crossing[i] >= RawWallIndex.MinThickness)
                    {
                        result.Add((crossing[i], crossing[k]));
                        break;
                    }
                }
            }

            if (key != null)
            {
                _rawObstacles[id] = result;
            }

            return result;
        }
    }

    /// <summary>
    /// Rê đồ nội thất (spec interior/furniture-free-place.md, phần 1): áp mặt hoàn thiện, dừng sát góc / đồ bên cạnh, hút giữa, thẳng tâm đồ đối diện, bước kéo; chỗ trống thì đi theo con trỏ.
    /// Không bao giờ từ chối. Phần hút trong khoảng trống dùng chung với cửa (<see cref="OpeningPlacementSolver.SnapInGap"/>). Thuần — test <c>FurniturePlacementTests</c>.
    /// </summary>
    public static class FurniturePlacement
    {
        /// <summary>Hai mặt coi là song song khi sin góc lệch ≤ số này.</summary>
        private const double ParallelSine = 0.005;

        /// <summary>Đồ đối diện xa hơn số này (mm) không dùng để dóng thẳng tâm.</summary>
        private const double AlignRange = 8000;

        public static FurnitureSpot Solve(FurnitureScene scene, FurnitureBox box, Vector2 cursor, FurnitureSnapOptions? options)
        {
            if (scene is null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            options ??= new FurnitureSnapOptions();
            int turn = ((options.WallTurn % 4) + 4) % 4;
            if (options.SnapToWall)
            {
                Turned turned = Turn(box, turn, options.Mirrored);
                double reach = Math.Max(options.Reach, turned.Y1 - turned.Base);
                if (FindFace(scene, cursor, reach) is Surface surface)
                {
                    return OnFace(scene, surface, box, turned, turn, cursor, options);
                }
            }

            return Free(box, cursor, options);
        }

        /// <summary>Món đứng trên mặt sàn của mặt cắt / mặt đứng (<see cref="FurnitureStanding"/>): sàn đóng vai mặt tường, cùng luật hút với mặt bằng, không cần con trỏ ở gần sàn.</summary>
        internal static FurnitureSpot OnFloor(FurnitureScene scene, Segment2 floor, FurnitureBox box, Vector2 cursor, FurnitureSnapOptions options) =>
            OnFace(scene, Surface.Of(floor, Vector2.UnitY, "floor"), box, Turn(box, 0, options.Mirrored), 0, cursor, options);

        /// <summary>Đặt lại món đúng chỗ gõ số: mép trái cách biên trái <paramref name="fromLower"/>. Không vừa → null (như cửa).</summary>
        public static FurnitureSpot? AtClearance(FurnitureSpot reference, FurnitureBox box, FurnitureSnapOptions options, double fromLower)
        {
            if (reference is null)
            {
                throw new ArgumentNullException(nameof(reference));
            }

            if (!reference.OnWall)
            {
                return null;
            }

            int turn = (((options?.WallTurn ?? 0) % 4) + 4) % 4;
            Turned turned = Turn(box, turn, options?.Mirrored == true);
            OpeningSpot? span = OpeningPlacementSolver.AtClearance(reference.Span, fromLower, turned.X1 - turned.X0);
            if (span is null)
            {
                return null;
            }

            FurnitureSpot spot = Copy(reference);
            spot.Span = span;
            spot.Pose = PoseAt(spot, turned, turn, span.Center, options?.Mirrored == true);
            return spot;
        }

        /// <summary>
        /// Khoảng (theo <paramref name="along"/>) mà một nét / đa giác chiếm trong dải <paramref name="y0"/> ≤ y ≤ <paramref name="y1"/> trước mặt; không chạm dải → null.
        /// </summary>
        internal static (double Lo, double Hi)? StripRange(
            IReadOnlyList<Vector2> points, bool closed, Vector2 origin, Vector2 along, Vector2 normal, double y0, double y1)
        {
            double lo = double.MaxValue, hi = double.MinValue;
            int count = closed ? points.Count : points.Count - 1;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = points[i] - origin, b = points[(i + 1) % points.Count] - origin;
                double ax = a.Dot(along), ay = a.Dot(normal), bx = b.Dot(along), by = b.Dot(normal);
                double t0 = 0, t1 = 1, dy = by - ay;
                if (Math.Abs(dy) < Tolerance.Unit)
                {
                    if (ay < y0 || ay > y1)
                    {
                        continue;
                    }
                }
                else
                {
                    double ta = (y0 - ay) / dy, tb = (y1 - ay) / dy;
                    t0 = Math.Max(0, Math.Min(ta, tb));
                    t1 = Math.Min(1, Math.Max(ta, tb));
                    if (t0 > t1)
                    {
                        continue;
                    }
                }

                foreach (double t in new[] { t0, t1 })
                {
                    double x = ax + ((bx - ax) * t);
                    lo = Math.Min(lo, x);
                    hi = Math.Max(hi, x);
                }
            }

            return hi < lo ? ((double, double)?)null : (lo, hi);
        }

        private static FurnitureSpot Free(FurnitureBox box, Vector2 cursor, FurnitureSnapOptions options)
        {
            var pose = new FurniturePose(Vector2.Zero, options.FreeRotation, options.Mirrored);
            pose = new FurniturePose(cursor - pose.Map(box.Center), options.FreeRotation, options.Mirrored);
            var x = new Vector2(Math.Cos(options.FreeRotation), Math.Sin(options.FreeRotation));
            Vector2 along = ReadingDirection(x), normal = x.PerpendicularLeft();
            double half = box.Width / 2;
            return new FurnitureSpot
            {
                Pose = pose,
                OnWall = false,
                Origin = cursor - (along * half) - (normal * (box.Depth / 2)),
                Along = along,
                Normal = normal,
                Front = box.Depth,
                Span = new OpeningSpot { Valid = true, Lower = 0, Start = 0, Center = half, End = box.Width, Upper = box.Width },
            };
        }

        private static FurnitureSpot OnFace(
            FurnitureScene scene, Surface surface, FurnitureBox box, Turned turned, int turn, Vector2 cursor, FurnitureSnapOptions options)
        {
            double width = turned.X1 - turned.X0, front = Math.Max(turned.Y1 - turned.Base, 2);
            double station = Math.Max(surface.Lo, Math.Min(surface.Hi, (cursor - surface.Origin).Dot(surface.Along)));
            var walls = new List<(double Lo, double Hi)>();
            foreach (FurnitureFace face in scene.Faces)
            {
                if (StripRange(new[] { face.Line.Start, face.Line.End }, false, surface.Origin, surface.Along, surface.Normal, 1, front - 1) is (double lo, double hi))
                {
                    walls.Add((lo, hi));
                }
            }

            walls.AddRange(scene.RawObstacles(surface.Key, surface.Origin, surface.Along, surface.Normal, front - 1));
            var items = new List<(double Lo, double Hi)>();
            PlacedFurniture? axisItem = null; // đồ khác độ cao trên cùng đoạn tường, tim gần con trỏ nhất
            double axisGap = options.AxisMagnet;
            foreach (PlacedFurniture item in scene.Items)
            {
                if (!(StripRange(item.Corners, true, surface.Origin, surface.Along, surface.Normal, 1, front - 1) is (double lo, double hi)) || hi - lo <= 1)
                {
                    continue;
                }

                if (item.Blocks(options.Bottom, options.Top))
                {
                    items.Add((lo, hi));
                    continue;
                }

                double gap = Math.Abs(((lo + hi) / 2) - station);
                if (gap <= axisGap)
                {
                    axisGap = gap;
                    axisItem = item;
                }
            }

            // Con trỏ đang ở trên một món khác → đứng cạnh nó, phía gần con trỏ; phía đó không đủ chỗ → phía kia; vẫn không → cho chồng (tủ bếp trên nằm trên tủ dưới).
            (double Lo, double Hi)? under = items.Where(i => station > i.Lo + 1 && station < i.Hi - 1).Select(i => ((double, double)?)i).FirstOrDefault();
            (double lower, double upper) = (0, 0);
            bool? near = under is null ? (bool?)null : station >= (under.Value.Lo + under.Value.Hi) / 2;
            foreach (bool? up in under is null ? new bool?[] { null } : new[] { near, !near, null })
            {
                (lower, upper) = Gap(surface, walls, items, station, up);
                if (upper - lower >= width - Tolerance.Length)
                {
                    break;
                }
            }

            var span = new OpeningSpot { Lower = lower, Upper = upper };
            var spot = new FurnitureSpot
            {
                OnWall = true,
                Origin = surface.Origin,
                Along = surface.Along,
                Normal = surface.Normal,
                Front = front,
                Sideways = turn % 2 == 1,
                Span = span,
            };
            double center = station;
            if (upper - lower < width - Tolerance.Length)
            {
                spot.Fits = false;
            }
            else
            {
                center = Math.Min(Math.Max(center, lower + (width / 2)), upper - (width / 2));
                double toLower = center - (width / 2) - lower, toUpper = upper - (center + (width / 2)), toMiddle = Math.Abs(center - ((lower + upper) / 2));
                double axis = axisItem is null ? double.NaN : (axisItem.Center - surface.Origin).Dot(surface.Along);
                double middle = MiddleStation(walls, lower, upper, center, width, options);
                bool Room(double at) => at - (width / 2) >= lower - Tolerance.Length && at + (width / 2) <= upper + Tolerance.Length;
                if (axisItem != null && Room(axis))
                {
                    center = axis;
                    spot.AlignFrom = axisItem.Center;
                }
                else if (!double.IsNaN(middle))
                {
                    center = middle;
                    spot.MiddleSnapped = true;
                }
                else if (Math.Min(toLower, toUpper) <= Math.Min(options.FlushMagnet, toMiddle))
                {
                    center = toLower <= toUpper ? lower + (width / 2) : upper - (width / 2);
                    spot.Flush = true;
                }
                else
                {
                    var centers = new List<Vector2>();
                    var snap = new OpeningSnapOptions
                    {
                        Step = options.Step,
                        CenterMagnet = options.CenterMagnet,
                        AlignMagnet = options.AlignMagnet,
                        AlignStations = OppositeStations(scene, surface, station, front, centers),
                    };
                    center = OpeningPlacementSolver.SnapInGap(span, center, width, snap);
                    if (span.Aligned >= 0)
                    {
                        spot.AlignFrom = centers[span.Aligned];
                    }
                }
            }

            span.Valid = true;
            span.Center = center;
            span.Start = center - (width / 2);
            span.End = center + (width / 2);
            spot.Pose = PoseAt(spot, turned, turn, center, options.Mirrored);
            return spot;
        }

        /// <summary>
        /// Tim món cách TƯỜNG bên đúng <see cref="FurnitureSnapOptions.Middle"/> (bồn cầu 400), khi con trỏ gần chỗ đó. Biên là đồ khác / đầu tường hở → không tính. Không hút → NaN.
        /// </summary>
        private static double MiddleStation(List<(double Lo, double Hi)> walls, double lower, double upper, double center, double width, FurnitureSnapOptions options)
        {
            if (options.Middle <= 0)
            {
                return double.NaN;
            }

            double best = double.NaN, bestGap = options.AxisMagnet;
            void Try(bool isWall, double at)
            {
                double gap = Math.Abs(at - center);
                if (isWall && gap <= bestGap && at - (width / 2) >= lower - Tolerance.Length && at + (width / 2) <= upper + Tolerance.Length)
                {
                    best = at;
                    bestGap = gap;
                }
            }

            Try(walls.Any(w => Math.Abs(w.Hi - lower) <= 1.5), lower + options.Middle);
            Try(walls.Any(w => Math.Abs(w.Lo - upper) <= 1.5), upper - options.Middle);
            return best;
        }

        /// <summary>Khoảng trống thật trước mặt món (mm) tới tường / đồ cùng độ cao gần nhất, tối đa <paramref name="wanted"/>. Món chừa đủ → trả đúng <paramref name="wanted"/>.</summary>
        public static double FrontRoom(FurnitureScene scene, FurnitureBox box, FurniturePose pose, double wanted, double bottom = 0, double top = 0)
        {
            double? distance = FurnitureDims.Clearance(scene, box.Corners(pose), 2, bottom, top, false);
            return Math.Max(0, Math.Min(wanted, distance ?? wanted));
        }

        /// <summary>Điểm chèn + góc của món có tâm bề ngang tại station <paramref name="center"/>, lưng áp mặt tường.</summary>
        private static FurniturePose PoseAt(FurnitureSpot spot, Turned turned, int turn, double center, bool mirrored)
        {
            double wall = Math.Atan2(spot.Normal.Y, spot.Normal.X) - (Math.PI / 2);
            var x = new Vector2(spot.Normal.Y, -spot.Normal.X); // trục ngang của món khi quay lưng vào tường
            Vector2 at = spot.PointAt(center, 0) - (x * ((turned.X0 + turned.X1) / 2)) - (spot.Normal * turned.Base);
            return new FurniturePose(at, wall + (turn * Math.PI / 2), mirrored);
        }

        private static List<double> OppositeStations(FurnitureScene scene, Surface surface, double station, double front, List<Vector2> centers)
        {
            var result = new List<double>();
            foreach (PlacedFurniture item in scene.Items)
            {
                Vector2 d = item.Center - surface.Origin;
                double x = d.Dot(surface.Along), y = d.Dot(surface.Normal);
                bool square = Math.Abs(item.Axis.Cross(surface.Along)) < 0.05 || Math.Abs(item.Axis.Dot(surface.Along)) < 0.05;
                if (square && y > front && y <= AlignRange && Math.Abs(x - station) <= AlignRange)
                {
                    result.Add(x);
                    centers.Add(item.Center);
                }
            }

            return result;
        }

        /// <summary>
        /// Khoảng trống quanh <paramref name="station"/> giữa hai vật gần nhất hai bên. <paramref name="up"/>: đẩy khỏi (các) món sát nhau dưới con trỏ về phía cuối / đầu;
        /// null = không đẩy, món nằm dưới con trỏ không tính là vật cản.
        /// </summary>
        private static (double Lower, double Upper) Gap(
            Surface surface, List<(double Lo, double Hi)> walls, List<(double Lo, double Hi)> items, double station, bool? up)
        {
            double lower = surface.Lo, upper = surface.Hi, at = station;
            if (up is bool forward)
            {
                for (int guard = 0; guard <= items.Count; guard++)
                {
                    int next = items.FindIndex(i => forward ? at >= i.Lo - 1 && at < i.Hi - 1 : at <= i.Hi + 1 && at > i.Lo + 1);
                    if (next < 0)
                    {
                        break;
                    }

                    at = forward ? items[next].Hi : items[next].Lo;
                }
            }

            foreach ((double lo, double hi) in walls.Concat(items))
            {
                if (hi <= at + 1 && hi - at <= at - lo + 1)
                {
                    lower = Math.Max(lower, hi);
                }
                else if (lo >= at - 1)
                {
                    upper = Math.Min(upper, lo);
                }
            }

            return (lower, Math.Max(lower, upper));
        }

        private static Surface? FindFace(FurnitureScene scene, Vector2 cursor, double reach)
        {
            int best = -1;
            double bestDistance = double.MaxValue;
            for (int i = 0; i < scene.Faces.Count; i++)
            {
                FurnitureFace face = scene.Faces[i];
                double distance = face.Line.DistanceTo(cursor);
                double side = (cursor - face.Line.Start).Dot(face.Normal);
                if (distance > reach || distance >= bestDistance || side < -(face.Thickness / 2) - 1)
                {
                    continue; // xa quá, hoặc con trỏ ở sau lưng mặt này (phòng bên kia tường)
                }

                best = i;
                bestDistance = distance;
            }

            Surface? raw = null;
            if (scene.Raw?.Find(cursor, Math.Min(reach, best >= 0 ? bestDistance : reach)) is RawWall wall)
            {
                double offset = (cursor - wall.Start).Dot(wall.Normal), side = offset >= 0 ? 1 : -1;
                Vector2 normal = wall.Normal * side, origin = wall.PointAt(0, side * wall.Thickness / 2);
                double distance = Math.Max(0, (Math.Abs(offset) - (wall.Thickness / 2)));
                if (best < 0 || distance < bestDistance - 1)
                {
                    raw = Surface.Of(new Segment2(origin, origin + (wall.Direction * wall.Length)), normal, wall.Key);
                }
            }

            return raw ?? (best >= 0 ? Merge(scene, best) : null);
        }

        /// <summary>Mặt tường liền: gộp các mặt thẳng hàng nối nhau; góc lồi thì kéo tới đúng góc ngoài (mặt tường dừng ở tim tường kia).</summary>
        private static Surface Merge(FurnitureScene scene, int index)
        {
            FurnitureFace face = scene.Faces[index];
            Surface surface = Surface.Of(face.Line, face.Normal, "f" + index.ToString(System.Globalization.CultureInfo.InvariantCulture));
            for (bool grew = true; grew;)
            {
                grew = false;
                foreach (FurnitureFace other in scene.Faces)
                {
                    if (other.Normal.Dot(face.Normal) <= 0 || Math.Abs(other.Line.Direction.Cross(surface.Along)) > ParallelSine
                        || Math.Abs((other.Line.PointAt(0.5) - surface.Origin).Dot(surface.Normal)) > 1)
                    {
                        continue;
                    }

                    double a = (other.Line.Start - surface.Origin).Dot(surface.Along), b = (other.Line.End - surface.Origin).Dot(surface.Along);
                    double lo = Math.Min(a, b), hi = Math.Max(a, b);
                    if (lo <= surface.Hi + 1 && hi >= surface.Lo - 1 && (lo < surface.Lo - 1e-6 || hi > surface.Hi + 1e-6))
                    {
                        surface = surface.With(Math.Min(lo, surface.Lo), Math.Max(hi, surface.Hi));
                        grew = true;
                    }
                }
            }

            double newLo = surface.Lo, newHi = surface.Hi;
            foreach (FurnitureFace other in scene.Faces)
            {
                double turn = other.Line.Direction.Cross(surface.Along);
                if (Math.Abs(turn) < 0.1)
                {
                    continue;
                }

                double limit = Math.Max(other.Thickness, face.Thickness);
                var line = new Segment2(surface.Origin, surface.Origin + (surface.Along * 1000));
                if (!line.TryIntersectLines(other.Line, out Vector2 point, out _, out double t))
                {
                    continue;
                }

                double over = t < 0 ? -t * other.Line.Length : t > 1 ? (t - 1) * other.Line.Length : 0;
                double at = (point - surface.Origin).Dot(surface.Along), outward = other.Normal.Dot(surface.Along);
                if (over > limit)
                {
                    continue;
                }

                if (at > surface.Hi && at - surface.Hi <= limit && outward > 0)
                {
                    newHi = Math.Max(newHi, at);
                }
                else if (at < surface.Lo && surface.Lo - at <= limit && outward < 0)
                {
                    newLo = Math.Min(newLo, at);
                }
            }

            return surface.With(newLo, newHi);
        }

        /// <summary>Chiều đọc số: trái → phải; đứng thì trên → dưới.</summary>
        private static Vector2 ReadingDirection(Vector2 u) => u.X < -1e-6 || (Math.Abs(u.X) <= 1e-6 && u.Y > 0) ? -u : u;

        private static FurnitureSpot Copy(FurnitureSpot s) => new FurnitureSpot
        {
            Pose = s.Pose,
            OnWall = s.OnWall,
            Span = s.Span,
            Origin = s.Origin,
            Along = s.Along,
            Normal = s.Normal,
            Front = s.Front,
            Fits = true,
            Sideways = s.Sideways,
        };

        /// <summary>Khung của món sau lật + xoay 90° × số lần, theo hệ (dọc tường, vào phòng).</summary>
        private static Turned Turn(FurnitureBox box, int turn, bool mirrored)
        {
            var pose = new FurniturePose(Vector2.Zero, turn * Math.PI / 2, mirrored);
            List<Vector2> corners = box.Corners(pose);
            double y0 = corners.Min(p => p.Y);
            return new Turned(corners.Min(p => p.X), corners.Max(p => p.X), corners.Max(p => p.Y), turn == 0 ? box.Base : y0);
        }

        private readonly struct Turned
        {
            public Turned(double x0, double x1, double y1, double wallLine)
            {
                X0 = x0;
                X1 = x1;
                Y1 = y1;
                Base = wallLine;
            }

            public double X0 { get; }

            public double X1 { get; }

            public double Y1 { get; }

            public double Base { get; }
        }

        private sealed class Surface
        {
            private Surface(Vector2 origin, Vector2 along, Vector2 normal, double lo, double hi, string key)
            {
                Origin = origin;
                Along = along;
                Normal = normal;
                Lo = lo;
                Hi = hi;
                Key = key;
            }

            public Vector2 Origin { get; }

            public Vector2 Along { get; }

            public Vector2 Normal { get; }

            public double Lo { get; }

            public double Hi { get; }

            public string Key { get; }

            public static Surface Of(Segment2 line, Vector2 normal, string key)
            {
                Vector2 along = ReadingDirection(line.Direction);
                Vector2 origin = along.Dot(line.Direction) > 0 ? line.Start : line.End;
                return new Surface(origin, along, normal, 0, line.Length, key);
            }

            public Surface With(double lo, double hi) => new Surface(Origin, Along, Normal, lo, hi, Key);
        }
    }
}
