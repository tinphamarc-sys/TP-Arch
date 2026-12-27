using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Sheets;
using TPArch.Core.Walls;

namespace TPArch.Core.Interior
{
    /// <summary>Một đỉnh biên phòng (toạ độ bản vẽ).</summary>
    [DataContract]
    public sealed class RoomVertex
    {
        public RoomVertex()
        {
        }

        public RoomVertex(double x, double y)
        {
            X = x;
            Y = y;
        }

        [DataMember(Name = "x", Order = 1)]
        public double X { get; set; }

        [DataMember(Name = "y", Order = 2)]
        public double Y { get; set; }
    }

    /// <summary>
    /// Một phòng (R4a, kiểu Revit Room): biên = vùng kín theo MẶT TRONG tường quanh điểm đặt tag (<see cref="LabelX"/>, <see cref="LabelY"/>),
    /// tính lại khi tường đổi. Tên, số, hoàn thiện sàn / tường / trần, cos sàn, cao trần là của phòng. Spec docs/specs/interior/rooms.md.
    /// </summary>
    [DataContract]
    public sealed class Room
    {
        public Room()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Số phòng, vd. "P1".</summary>
        [DataMember(Name = "number", Order = 2)]
        public string Number { get; set; } = null!;

        /// <summary>Tên, vd. "Phòng ngủ".</summary>
        [DataMember(Name = "name", Order = 3)]
        public string Name { get; set; } = null!;

        [DataMember(Name = "boundary", Order = 4)]
        public List<RoomVertex> Boundary { get; set; } = null!;

        /// <summary>Điểm đặt tag = điểm "hạt giống" để tìm lại biên khi tường đổi.</summary>
        [DataMember(Name = "labelX", Order = 5)]
        public double LabelX { get; set; }

        [DataMember(Name = "labelY", Order = 6)]
        public double LabelY { get; set; }

        [DataMember(Name = "levelId", Order = 7)]
        public string LevelId { get; set; } = null!;

        /// <summary>Cos sàn tầng (mm, chưa gồm hạ cos).</summary>
        [DataMember(Name = "levelElevation", Order = 8)]
        public double LevelElevation { get; set; }

        /// <summary>Hạ / nâng cos sàn hoàn thiện so với cos tầng (mm, vd. −20 cho WC).</summary>
        [DataMember(Name = "floorOffset", Order = 9)]
        public double FloorOffset { get; set; }

        /// <summary>Cao thông thủy tới trần (mm).</summary>
        [DataMember(Name = "ceilingHeight", Order = 10)]
        public double CeilingHeight { get; set; }

        [DataMember(Name = "floorFinish", Order = 11)]
        public string FloorFinish { get; set; } = null!;

        [DataMember(Name = "wallFinish", Order = 12)]
        public string WallFinish { get; set; } = null!;

        [DataMember(Name = "ceilingFinish", Order = 13)]
        public string CeilingFinish { get; set; } = null!;

        /// <summary>
        /// Biên cố định (phòng tạo từ polyline thông thủy — Triển khai phòng TK1, 02/11): <c>TPA_ROOM_UPDATE</c> KHÔNG tìm lại biên theo tường (chỉ cập nhật cos).
        /// Thêm trường có mặc định → không tăng phiên bản dữ liệu (data-schema).
        /// </summary>
        [DataMember(Name = "fixedBoundary", Order = 14)]
        public bool FixedBoundary { get; set; }

        /// <summary>Dày lớp hoàn thiện sàn (mm, trên mặt sàn kết cấu; sàn hoàn thiện = <see cref="FloorElevation"/>).</summary>
        [DataMember(Name = "floorFinishThickness", Order = 15)]
        public double FloorFinishThickness { get; set; }

        /// <summary>Dày trần (mm, từ cao trần lên; 0 = không vẽ chiều dày).</summary>
        [DataMember(Name = "ceilingThickness", Order = 16)]
        public double CeilingThickness { get; set; }

        /// <summary>
        /// Lớp sàn từ mặt hoàn thiện đi xuống (Triển khai phòng TK7). Rỗng = một lớp dày <see cref="FloorFinishThickness"/>. Có lớp → <see cref="FloorFinishThickness"/> = tổng
        /// (<see cref="RoomRules.SyncLayers"/>).
        /// </summary>
        [DataMember(Name = "floorLayers", Order = 17, EmitDefaultValue = false)]
        public List<Settings.ConstructionLayer> FloorLayers { get; set; } = null!;

        /// <summary>Lớp trần từ mặt dưới trần đi lên; có lớp → <see cref="CeilingThickness"/> = tổng.</summary>
        [DataMember(Name = "ceilingLayers", Order = 18, EmitDefaultValue = false)]
        public List<Settings.ConstructionLayer> CeilingLayers { get; set; } = null!;

        /// <summary>Dày sàn kết cấu dưới phòng (mm) khi mô hình chưa có sàn; 0 = mặc định ⚙ Tiêu chuẩn.</summary>
        [DataMember(Name = "slabThickness", Order = 19, EmitDefaultValue = false)]
        public double SlabThickness { get; set; }

        /// <summary>Cao len chân tường (mm); 0 = không có.</summary>
        [DataMember(Name = "skirtingHeight", Order = 20, EmitDefaultValue = false)]
        public double SkirtingHeight { get; set; }

        /// <summary>Cao phào trần (mm); 0 = không có.</summary>
        [DataMember(Name = "corniceHeight", Order = 21, EmitDefaultValue = false)]
        public double CorniceHeight { get; set; }

        /// <summary>Ẩn dòng tên trên tag (nút mắt mini panel phòng — mọi hình; thuộc tính vẫn có, chỉ ẩn).</summary>
        [DataMember(Name = "tagHideName", Order = 22, EmitDefaultValue = false)]
        public bool TagHideName { get; set; }

        /// <summary>Ẩn dòng diện tích trên tag.</summary>
        [DataMember(Name = "tagHideArea", Order = 23, EmitDefaultValue = false)]
        public bool TagHideArea { get; set; }

        /// <summary>Ẩn ký hiệu cos mặt bằng dưới tag (nút mắt; người dùng xóa ký hiệu cos trên mặt bằng gốc = ẩn — tool không tự vẽ lại).</summary>
        [DataMember(Name = "tagHideLevel", Order = 24, EmitDefaultValue = false)]
        public bool TagHideLevel { get; set; }

        /// <summary>Phòng KHÔNG có trần (mini panel Trần "Không trần" — spec deploy-components C1c): mặt cắt không vẽ trần / ty treo; lớp trần giữ để bật lại. Trường có mặc định.</summary>
        [DataMember(Name = "noCeiling", Order = 26, EmitDefaultValue = false)]
        public bool NoCeiling { get; set; }

        /// <summary>
        /// Đoạn có len chân tường (toạ độ như <see cref="Boundary"/>, trên cạnh phòng); null = chạy đủ quanh phòng (cắt ở cửa đi). Đọc lại từ polyline len người dùng sửa trên mặt
        /// bằng phòng (spec deploy-components "Len / phào tùy chỉnh", <see cref="Project.FinishRuns"/>). Trường có mặc định.
        /// </summary>
        [DataMember(Name = "skirtingRuns", Order = 27, EmitDefaultValue = false)]
        public List<Project.RoomRun>? SkirtingRuns { get; set; }

        /// <summary>Đoạn có phào (như <see cref="SkirtingRuns"/>).</summary>
        [DataMember(Name = "corniceRuns", Order = 28, EmitDefaultValue = false)]
        public List<Project.RoomRun>? CorniceRuns { get; set; }

        /// <summary>Vùng trần giật cấp (spec deploy-components "Trần nâng cao", 29/11); null / rỗng = trần phẳng.</summary>
        [DataMember(Name = "ceilingZones", Order = 29, EmitDefaultValue = false)]
        public List<Project.CeilingZone>? CeilingZones { get; set; }

        /// <summary>Đoạn khe rèm trên cạnh phòng (như <see cref="SkirtingRuns"/>, nhưng null / rỗng = KHÔNG có khe).</summary>
        [DataMember(Name = "curtainRuns", Order = 30, EmitDefaultValue = false)]
        public List<Project.RoomRun>? CurtainRuns { get; set; }

        /// <summary>Khe rèm vẽ tay: khung KÍN quanh vùng khe (đỉnh đầu không lặp ở cuối) — spec "Vẽ nét trần bằng PLINE" câu 4; <see cref="CurtainRuns"/> = khe theo cạnh tường.</summary>
        [DataMember(Name = "curtainSlots", Order = 38, EmitDefaultValue = false)]
        public List<Project.CeilingLine>? CurtainSlots { get; set; }

        /// <summary>Khe LED: nét người dùng vẽ (hình kín = phần hở, nét hở = mép gờ).</summary>
        [DataMember(Name = "ledLines", Order = 31, EmitDefaultValue = false)]
        public List<Project.CeilingLine>? LedLines { get; set; }

        /// <summary>Rộng / cao gờ hắt LED, rộng / sâu khe rèm, máng khe LED (mm); 0 = mặc định (<see cref="Project.CeilingRules"/>).</summary>
        [DataMember(Name = "coveWidth", Order = 32, EmitDefaultValue = false)]
        public double CoveWidth { get; set; }

        [DataMember(Name = "coveLip", Order = 33, EmitDefaultValue = false)]
        public double CoveLip { get; set; }

        [DataMember(Name = "curtainWidth", Order = 34, EmitDefaultValue = false)]
        public double CurtainWidth { get; set; }

        [DataMember(Name = "curtainDepth", Order = 35, EmitDefaultValue = false)]
        public double CurtainDepth { get; set; }

        // Tên trường mới 30/11: khe LED đổi nghĩa (máng hắt, không còn khe 50 × 50) → số cũ bỏ qua.
        [DataMember(Name = "ledCoveWidth", Order = 36, EmitDefaultValue = false)]
        public double LedWidth { get; set; }

        [DataMember(Name = "ledCoveDepth", Order = 37, EmitDefaultValue = false)]
        public double LedDepth { get; set; }

        /// <summary>Handle (hex) của ký hiệu cos mặt bằng gốc của phòng; rỗng = chưa có.</summary>
        [DataMember(Name = "levelMarkHandle", Order = 25, EmitDefaultValue = false)]
        public string LevelMarkHandle { get; set; } = string.Empty;

        /// <summary>Layer tool đặt cho tag lần gần nhất (null = bản vẽ trước 26/12). Tag đang ở layer khác = người dùng đã đổi → giữ (AGENTS mục 29).</summary>
        [DataMember(Name = "tagLayer", Order = 39, EmitDefaultValue = false)]
        public string? TagLayer { get; set; }

        /// <summary>
        /// Có cạnh là nét của người dùng: tường tool ở đó đã EXPLODE / đóng block, nét còn nguyên chỗ (<see cref="RoomRegions.Follow"/>) → phòng giữ biên, không báo hở. Vẽ lại tường đủ kín → tự hết.
        /// </summary>
        [DataMember(Name = "cadSides", Order = 40, EmitDefaultValue = false)]
        public bool CadSides { get; set; }

        public IReadOnlyList<Vector2> Points => Boundary.Select(v => new Vector2(v.X, v.Y)).ToList();

        public Vector2 Label
        {
            get => new Vector2(LabelX, LabelY);
            set
            {
                LabelX = value.X;
                LabelY = value.Y;
            }
        }

        /// <summary>Cos sàn hoàn thiện (mm).</summary>
        public double FloorElevation => LevelElevation + FloorOffset;

        /// <summary>Cos mặt sàn kết cấu dưới lớp hoàn thiện (mm).</summary>
        public double StructuralFloorElevation => FloorElevation - FloorFinishThickness;

        /// <summary>Cos trần hoàn thiện (mm).</summary>
        public double CeilingElevation => FloorElevation + CeilingHeight;

        public Room Clone() => JsonCodec.Deserialize<Room>(JsonCodec.Serialize(this));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Number ??= string.Empty;
            Name ??= string.Empty;
            Boundary ??= new List<RoomVertex>();
            Boundary.RemoveAll(v => v is null);
            LevelId ??= string.Empty;
            FloorFinish ??= string.Empty;
            WallFinish ??= string.Empty;
            CeilingFinish ??= string.Empty;
            FloorLayers = (FloorLayers ?? new List<Settings.ConstructionLayer>()).Where(l => l != null && l.Thickness > 0).ToList();
            CeilingLayers = (CeilingLayers ?? new List<Settings.ConstructionLayer>()).Where(l => l != null && l.Thickness > 0).ToList();
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            Number = string.Empty;
            Name = "Phòng";
            Boundary = new List<RoomVertex>();
            LevelId = string.Empty;
            CeilingHeight = 3000;
            FloorFinishThickness = 50;
            FloorFinish = string.Empty;
            WallFinish = string.Empty;
            CeilingFinish = string.Empty;
            FloorLayers = new List<Settings.ConstructionLayer>();
            CeilingLayers = new List<Settings.ConstructionLayer>();
        }
    }

    public static class RoomRules
    {
        /// <summary>Tên phòng gợi ý.</summary>
        public static readonly IReadOnlyList<string> Names = new[]
        {
            "Phòng khách", "Phòng ngủ", "Phòng ngủ master", "Bếp", "Phòng ăn", "Bếp + ăn", "WC", "Phòng tắm", "Hành lang", "Sảnh",
            "Cầu thang", "Ban công", "Lô gia", "Kho", "Giặt phơi", "Phòng làm việc", "Phòng thờ", "Gara", "Sân",
        };

        public static readonly IReadOnlyList<string> FloorFinishes = new[]
        {
            "Gạch 600×600", "Gạch 800×800", "Gạch chống trơn 300×300", "Sàn gỗ", "Đá granite", "Láng vữa XM", "Sơn epoxy",
        };

        public static readonly IReadOnlyList<string> WallFinishes = new[]
        {
            "Sơn nước", "Ốp gạch cao 2,7 m", "Ốp gỗ", "Giấy dán tường", "Sơn ngoại thất", "Trát vữa",
        };

        public static readonly IReadOnlyList<string> CeilingFinishes = new[]
        {
            "Trần thạch cao", "Trần thạch cao chống ẩm", "Sơn trần", "Trần nhôm", "Trần gỗ", "Không trần",
        };

        /// <summary>
        /// Nét biên phòng = HAI MẶT lõi của mọi tường (đã gồm khép kín / gấp khúc). Đoạn trong thân tường thành vùng mỏng, không ai bấm vào.
        /// Tường vùng tự do (<see cref="Wall.IsFree"/> — tường xref bám nét gốc: xiên, bậc) = ĐƯỜNG BAO THẬT của nó, không phải trục ± nửa bề dày trung bình (04/12, ảnh thử ABC
        /// mặt cắt B: biên phòng thành nét xiên lệch vào phòng tới 140 mm so với mặt tường → sàn / trần / dim mặt cắt dừng hụt, hở khe với tường cắt).
        /// </summary>
        public static List<Segment2> FaceLines(Wall wall)
        {
            var result = new List<Segment2>();
            if (wall.IsFree)
            {
                List<Vector2> outline = Polyline2.RemoveDuplicates(wall.Outline!.Select(v => new Vector2(v.X, v.Y)).ToList(), true);
                return outline.Count >= 3 ? Polyline2.Segments(outline, true).ToList() : result;
            }

            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            if (path.Count < 2)
            {
                return result;
            }

            double maxMiter = 4 * Math.Max(wall.Thickness, 1);
            double left = wall.LeftFaceOffset;
            foreach (double offset in new[] { left, left - wall.Thickness })
            {
                result.AddRange(Polyline2.Segments(Polyline2.Offset(path, wall.Closed, offset, maxMiter), wall.Closed));
            }

            return result;
        }

        /// <summary>
        /// Biên phòng quanh <paramref name="seed"/> từ nét mặt tường (kéo dài = bề dày lớn nhất; khe nhỏ giữa hai tường thẳng hàng tự khép — <see cref="CloseGaps"/>); không
        /// có vùng kín → null.
        /// </summary>
        public static List<Vector2>? FindBoundary(IReadOnlyList<Segment2> faceLines, double extend, Vector2 seed) =>
            RegionFinder.Find(CloseGaps(faceLines ?? throw new ArgumentNullException(nameof(faceLines))), seed, RegionFinder.DefaultGap, extend);

        /// <summary>Khe tự khép tối đa (mm) giữa hai mặt tường thẳng hàng — chỗ cột đối tác (tường chuẩn hóa từ xref dừng ở mặt cột, X5).</summary>
        public const double MaxClosedGap = 1200;

        /// <summary>Hai đầu mặt tường coi là thẳng hàng khi lệch ngang tối đa (mm) — tường đối tác lệch vài độ lẻ.</summary>
        private const double GapOffset = 10;

        /// <summary>
        /// Khép khe giữa hai mặt tường THẲNG HÀNG quay đầu vào nhau, cách nhau ≤ <see cref="MaxClosedGap"/>, đoạn nối không cắt ngang mặt tường nào khác (X5, 02/12:
        /// tường chuẩn hóa từ mặt bằng đối tác dừng ở mặt cột còn là nét đối tác → khe bằng bề rộng cột, phòng không kín; như "khe tự khép" của nền đối tác): các mặt nối
        /// nhau GỘP thành một đoạn liền (đoạn thẳng hàng chồng nhau không tạo đỉnh chung trong <see cref="RegionFinder"/>). Cửa của tool nằm trong tường (mặt tường liền
        /// qua cửa) nên không bị ảnh hưởng.
        /// </summary>
        public static List<Segment2> CloseGaps(IReadOnlyList<Segment2> faceLines)
        {
            if (faceLines is null)
            {
                throw new ArgumentNullException(nameof(faceLines));
            }

            List<Segment2> lines = faceLines.Where(l => l.Length > Tolerance.Length).ToList();
            int[] group = Enumerable.Range(0, lines.Count).ToArray();
            int Root(int k)
            {
                while (group[k] != k)
                {
                    group[k] = group[group[k]];
                    k = group[k];
                }

                return k;
            }

            for (int i = 0; i < lines.Count; i++)
            {
                for (int end = 0; end < 2; end++)
                {
                    Vector2 tip = end == 0 ? lines[i].Start : lines[i].End;
                    Vector2 ahead = end == 0 ? -lines[i].Direction : lines[i].Direction; // hướng ra khỏi nét
                    int best = -1;
                    int bestEnd = 0;
                    double bestDistance = double.MaxValue;
                    for (int j = 0; j < lines.Count; j++)
                    {
                        if (j == i || Math.Abs(lines[j].Direction.Cross(ahead)) > 0.02)
                        {
                            continue; // không song song (≤ ~1°)
                        }

                        for (int otherEnd = 0; otherEnd < 2; otherEnd++)
                        {
                            Vector2 other = otherEnd == 0 ? lines[j].Start : lines[j].End;
                            Vector2 otherAhead = otherEnd == 0 ? -lines[j].Direction : lines[j].Direction;
                            Vector2 d = other - tip;
                            double along = d.Dot(ahead);
                            if (otherAhead.Dot(ahead) > -0.99 || along <= RegionFinder.DefaultGap || along > MaxClosedGap || Math.Abs(d.Cross(ahead)) > GapOffset
                                || along >= bestDistance)
                            {
                                continue; // phải quay đầu vào nhau, ở phía trước, thẳng hàng
                            }

                            best = j;
                            bestEnd = otherEnd;
                            bestDistance = along;
                        }
                    }

                    if (best < 0 || Root(i) == Root(best))
                    {
                        continue;
                    }

                    var bridge = new Segment2(tip, bestEnd == 0 ? lines[best].Start : lines[best].End);
                    if (!lines.Any(l => Crosses(bridge, l)))
                    {
                        group[Root(best)] = Root(i);
                    }
                }
            }

            // Mỗi nhóm nối nhau → một đoạn từ đầu xa nhất tới đầu xa nhất (trên đường của nét dài nhất nhóm).
            var result = new List<Segment2>();
            foreach (IGrouping<int, int> members in Enumerable.Range(0, lines.Count).GroupBy(Root))
            {
                if (members.Count() == 1)
                {
                    result.Add(lines[members.First()]);
                    continue;
                }

                Segment2 main = members.Select(k => lines[k]).OrderByDescending(l => l.Length).First();
                Vector2 u = main.Direction;
                IEnumerable<double> stations = members.SelectMany(k => new[] { lines[k].Start, lines[k].End }).Select(p => (p - main.Start).Dot(u)).ToList();
                result.Add(new Segment2(main.Start + (u * stations.Min()), main.Start + (u * stations.Max())));
            }

            return result;
        }

        /// <summary>Hai đoạn cắt nhau ở phần TRONG của cả hai (chạm đầu mút không tính).</summary>
        private static bool Crosses(Segment2 a, Segment2 b)
        {
            if (!a.TryIntersectLines(b, out Vector2 _, out double ta, out double tb))
            {
                return false;
            }

            double ea = RegionFinder.DefaultGap / Math.Max(a.Length, Tolerance.Length);
            double eb = RegionFinder.DefaultGap / Math.Max(b.Length, Tolerance.Length);
            return ta > ea && ta < 1 - ea && tb > eb && tb < 1 - eb;
        }

        public static Room Create(IReadOnlyList<Vector2> boundary, Vector2 seed, string number, string name)
        {
            var room = new Room
            {
                Id = Guid.NewGuid().ToString("D"),
                Number = number ?? string.Empty,
                Name = string.IsNullOrWhiteSpace(name) ? "Phòng" : name.Trim(),
            };
            SetBoundary(room, boundary);
            room.Label = seed;
            return room;
        }

        /// <summary>Đặt biên (tự xếp ngược chiều kim đồng hồ, bỏ đỉnh thẳng hàng).</summary>
        public static void SetBoundary(Room room, IReadOnlyList<Vector2> boundary)
        {
            List<Vector2> points = RegionFinder.Simplify(boundary ?? throw new ArgumentNullException(nameof(boundary)));
            if (points.Count < 3 || Math.Abs(Polyline2.SignedArea(points)) < 1)
            {
                throw new ArgumentException("Biên phòng phải là vùng kín có diện tích.");
            }

            if (Polyline2.SignedArea(points) < 0)
            {
                points.Reverse();
            }

            room.Boundary = points.Select(p => new RoomVertex(p.X, p.Y)).ToList();
        }

        /// <summary>
        /// Phòng theo tư thế tag (<paramref name="map"/> = tư thế tag lúc đọc so với lúc ghi): điểm tag + biên; <paramref name="features"/> = cả nét len / phào / rèm, vùng trần,
        /// khe rèm, đèn LED — khi CẢ PHÒNG được chép / dán (tag mang vân tay của đối tượng khác — 09/12: dán phòng sang bản vẽ khác, các nét này đi theo phòng). Chỉ dời tag
        /// trong phòng thì nét giữ chỗ cũ (biên tìm lại theo tường).
        /// </summary>
        public static void MapPose(Room room, Func<Vector2, Vector2> map, bool features)
        {
            if (room is null)
            {
                throw new ArgumentNullException(nameof(room));
            }

            room.Label = map(room.Label);
            List<Vector2> points = room.Points.Select(map).ToList();
            if (points.Count >= 3)
            {
                SetBoundary(room, points);
            }

            if (!features)
            {
                return;
            }

            room.SkirtingRuns = room.SkirtingRuns?.Select(r => r.Map(map)).ToList();
            room.CorniceRuns = room.CorniceRuns?.Select(r => r.Map(map)).ToList();
            room.CurtainRuns = room.CurtainRuns?.Select(r => r.Map(map)).ToList();
            room.CeilingZones = room.CeilingZones?.Select(z => z.Map(map)).ToList();
            room.CurtainSlots = room.CurtainSlots?.Select(s => s.Map(map)).ToList();
            room.LedLines = room.LedLines?.Select(l => l.Map(map)).ToList();
        }

        /// <summary>
        /// Dời tag TRONG phòng (người dùng 13/12: "tên phòng phải được di chuyển tự do, không giật lag"): chỉ điểm tag đổi — biên, nét len / phào / trần giữ nguyên, không tìm lại
        /// biên theo tường. Điểm mới nằm ngoài biên (dời sang phòng khác) hoặc phòng chưa có biên → false, không đổi gì (tìm lại biên như cũ). Chữ ĐANG để bên ngoài phòng sẵn (phòng nhỏ) thì dời
        /// đâu cũng chỉ là dời chữ.
        /// </summary>
        public static bool MoveTagInside(Room room, Vector2 to)
        {
            if (room is null || room.Boundary is null || room.Boundary.Count < 3 || (!Covers(room, to) && Covers(room, room.Label)))
            {
                return false;
            }

            room.Label = to;
            return true;
        }

        /// <summary>
        /// Điểm dò lại biên của phòng: điểm tag; tag người dùng kéo RA NGOÀI phòng (phòng nhỏ, chữ để bên cạnh) → một điểm trong biên đang có, phòng vẫn cập nhật được.
        /// </summary>
        public static Vector2 Seed(Room room) =>
            room.Boundary.Count < 3 || Covers(room, room.Label) ? room.Label : RoomGeometry.LabelPoint(room.Points);

        /// <summary>Hai đa giác kín là một hình (đỉnh đầu, chiều đi khác nhau vẫn là một) — biên không đổi thì không vẽ lại (AGENTS mục 33).</summary>
        public static bool SameBoundary(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b, double tolerance = 0.01)
        {
            List<Vector2> p = Outline(a), q = Outline(b);
            return p.Count >= 3 && p.Count == q.Count
                && Enumerable.Range(0, q.Count).Any(shift => Enumerable.Range(0, p.Count).All(i => p[i].DistanceTo(q[(i + shift) % q.Count]) <= tolerance));
        }

        /// <summary>Đỉnh thật, ngược chiều kim đồng hồ (như <see cref="SetBoundary"/> ghi).</summary>
        private static List<Vector2> Outline(IReadOnlyList<Vector2> polygon)
        {
            List<Vector2> points = RegionFinder.Simplify(polygon);
            if (points.Count >= 3 && Polyline2.SignedArea(points) < 0)
            {
                points.Reverse();
            }

            return points;
        }

        /// <summary>Có lớp sàn / trần → dày hoàn thiện sàn / dày trần = tổng các lớp.</summary>
        public static void SyncLayers(Room room)
        {
            if (room is null)
            {
                return;
            }

            if (room.FloorLayers.Count > 0)
            {
                room.FloorFinishThickness = room.FloorLayers.Sum(l => Math.Max(0, l.Thickness));
            }

            if (room.CeilingLayers.Count > 0)
            {
                room.CeilingThickness = room.CeilingLayers.Sum(l => Math.Max(0, l.Thickness));
            }
        }

        /// <summary>
        /// Phòng chưa có cấu tạo → chép mặc định ⚙ Tiêu chuẩn vào phòng (thành dữ liệu thật, sửa được — người dùng chốt 02/11). Trả true nếu có chép.
        /// </summary>
        public static bool FillConstruction(Room room, Settings.ConstructionSettings defaults)
        {
            if (room is null || defaults is null)
            {
                return false;
            }

            bool changed = false;
            if (room.FloorLayers.Count == 0 && defaults.FloorLayers.Count > 0)
            {
                room.FloorLayers = defaults.FloorLayers.Select(l => l.Clone()).ToList();
                changed = true;
            }

            if (room.CeilingLayers.Count == 0 && defaults.CeilingLayers.Count > 0)
            {
                room.CeilingLayers = defaults.CeilingLayers.Select(l => l.Clone()).ToList();
                changed = true;
            }

            if (!(room.SlabThickness > 0) && defaults.SlabThickness > 0)
            {
                room.SlabThickness = defaults.SlabThickness;
                changed = true;
            }

            if (changed && room.SkirtingHeight <= 0 && defaults.SkirtingHeight > 0)
            {
                room.SkirtingHeight = defaults.SkirtingHeight;
            }

            SyncLayers(room);
            return changed;
        }

        /// <summary>Cao trần mặc định: cao tầng − 400 (chừa dầm / trần), tối thiểu 2200.</summary>
        public static double DefaultCeiling(double levelHeight) => Math.Max(2200, Math.Round((levelHeight - 400) / 50) * 50);

        /// <summary>Diện tích sàn thông thủy (m²).</summary>
        public static double Area(Room room) => ArcFit.Area(room.Points) / 1e6; // biên theo tường cong: công thức cung thật (G5b)

        /// <summary>Chu vi (m).</summary>
        public static double Perimeter(Room room) => ArcFit.Perimeter(room.Points) / 1000;

        /// <summary>Diện tích hoàn thiện tường (m²) = chu vi × cao trần (chưa trừ cửa).</summary>
        public static double WallArea(Room room) => Perimeter(room) * room.CeilingHeight / 1000;

        /// <summary>Diện tích hoàn thiện tường (m²) đã trừ phần cửa trên biên phòng dưới cao trần (R6a).</summary>
        public static double WallArea(Room room, IEnumerable<Wall> walls) => Math.Max(0, WallArea(room) - OpeningArea(room, walls));

        /// <summary>
        /// Diện tích cửa (m²) mở ra phòng: cửa có tâm (trên tim tường) cách biên phòng ≤ nửa bề dày tường + 30 mm; phần tính = B × (phần
        /// chiều cao nằm dưới cao trần). Tường khác tầng với phòng (khi cả hai có tầng) bị bỏ qua.
        /// </summary>
        public static double OpeningArea(Room room, IEnumerable<Wall> walls)
        {
            List<Segment2> edges = Polyline2.Segments(room.Points, true);
            if (edges.Count == 0)
            {
                return 0;
            }

            double total = 0;
            foreach (Wall wall in walls ?? Enumerable.Empty<Wall>())
            {
                if (wall.Openings is null || wall.Openings.Count == 0
                    || (!string.IsNullOrEmpty(room.LevelId) && !string.IsNullOrEmpty(wall.LevelId) && wall.LevelId != room.LevelId))
                {
                    continue;
                }

                List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
                if (path.Count < 2)
                {
                    continue;
                }

                var frame = new WallPathFrame(path, wall.Closed);
                foreach (WallOpening opening in wall.Openings)
                {
                    if (opening.Width <= 0 || !frame.Locate(opening.Station, out int segment, out double t))
                    {
                        continue;
                    }

                    Vector2 center = frame.PointAt(segment, t, wall.CenterOffset);
                    if (edges.Min(e => e.DistanceTo(center)) > (wall.Thickness / 2) + 30)
                    {
                        continue;
                    }

                    double visible = Math.Min(opening.SillHeight + opening.Height, room.CeilingHeight) - Math.Max(0, opening.SillHeight);
                    if (visible > 0)
                    {
                        total += opening.Width * visible;
                    }
                }
            }

            return total / 1e6;
        }

        /// <summary>Thể tích (m³).</summary>
        public static double Volume(Room room) => Area(room) * room.CeilingHeight / 1000;

        /// <summary>Phòng trong cột Phòng của bảng thống kê: số phòng; chưa có số → tên.</summary>
        public static string ShortName(Room room) => string.IsNullOrWhiteSpace(room?.Number) ? room?.Name ?? string.Empty : room!.Number;

        /// <summary>Số phòng kế tiếp: "P" + số lớn nhất + 1.</summary>
        public static string NextNumber(IEnumerable<string> numbers)
        {
            int max = 0;
            foreach (string number in numbers ?? Enumerable.Empty<string>())
            {
                if (number != null && number.Length > 1 && (number[0] == 'P' || number[0] == 'p')
                    && int.TryParse(number.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > max)
                {
                    max = n;
                }
            }

            return "P" + (max + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Chữ tag: "PHÒNG NGỦ", "12.50 m²", "+0.000" — 2 dòng đầu hiện trên tag (v2, 25/11); cos hiện bằng ký hiệu cos mặt bằng riêng.</summary>
        public static IReadOnlyList<string> TagLines(Room room)
        {
            string cos = (room.FloorElevation >= 0 ? "+" : "−") + (Math.Abs(room.FloorElevation) / 1000).ToString("0.000", CultureInfo.InvariantCulture);
            string area = Area(room).ToString("0.00", CultureInfo.InvariantCulture) + " m²";
            return new[]
            {
                room.Name.ToUpperInvariant(),
                area,
                cos,
            };
        }

        public static bool Covers(Room room, Vector2 point) => RegionFinder.Contains(room.Points, point);
    }

    /// <summary>Bảng thống kê phòng (R4a) — BlockReference mang "tpa.roomschedule".</summary>
    [DataContract]
    public sealed class RoomSchedule
    {
        public RoomSchedule()
        {
            SetDefaults();
        }

        [DataMember(Name = "scale", Order = 1)]
        public double Scale { get; set; }

        [DataMember(Name = "levelId", Order = 2)]
        public string LevelId { get; set; } = null!;

        [DataMember(Name = "levelName", Order = 3)]
        public string LevelName { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            LevelId ??= string.Empty;
            LevelName ??= string.Empty;
        }

        private void SetDefaults()
        {
            Scale = 100;
            LevelId = string.Empty;
            LevelName = string.Empty;
        }
    }

    public static class RoomScheduleRules
    {
        public static readonly IReadOnlyList<string> Heads = new[] { "STT", "SỐ", "TÊN PHÒNG", "DT (m²)", "CHU VI (m)", "SÀN", "TƯỜNG", "TRẦN", "COS" };

        public static readonly IReadOnlyList<double> Widths = new[] { 10.0, 12, 34, 16, 20, 30, 30, 30, 16 };

        /// <summary>Phòng theo số (P1, P2…, rồi theo tên); <paramref name="levelId"/> rỗng = mọi tầng.</summary>
        public static List<Room> Ordered(IEnumerable<Room> rooms, string? levelId) =>
            (rooms ?? Enumerable.Empty<Room>())
                .Where(r => string.IsNullOrEmpty(levelId) || string.Equals(r.LevelId, levelId, StringComparison.Ordinal))
                .OrderBy(r => NumberKey(r.Number)).ThenBy(r => r.Number, StringComparer.Ordinal).ThenBy(r => r.Name, StringComparer.Ordinal)
                .ToList();

        public static TableSpec Table(IReadOnlyList<Room> rooms, RoomSchedule schedule)
        {
            string title = "THỐNG KÊ PHÒNG" + (string.IsNullOrEmpty(schedule.LevelName) ? string.Empty : " — " + schedule.LevelName.ToUpperInvariant());
            var body = rooms.Select((r, i) => (IReadOnlyList<string>)new[]
            {
                (i + 1).ToString(CultureInfo.InvariantCulture), r.Number, r.Name, N2(RoomRules.Area(r)), N2(RoomRules.Perimeter(r)),
                r.FloorFinish, r.WallFinish, r.CeilingFinish, RoomRules.TagLines(r)[2],
            }).ToList();
            string[] totals =
            {
                string.Empty, string.Empty, "TỔNG (" + rooms.Count.ToString(CultureInfo.InvariantCulture) + " phòng)",
                N2(rooms.Sum(r => RoomRules.Area(r))), N2(rooms.Sum(r => RoomRules.Perimeter(r))), string.Empty, string.Empty, string.Empty, string.Empty,
            };
            return new TableSpec(title, Heads, Widths, body, schedule.Scale, new[] { 2, 5, 6, 7 }, totals, rooms.Select(RowKey).ToList(),
                gone => Table(rooms.Where(r => !gone.Contains(RowKey(r))).ToList(), schedule));
        }

        /// <summary>Khóa dòng của phòng trên bảng: đổi tên, đổi số vẫn là dòng ấy.</summary>
        public static string RowKey(Room room) => "room:" + room.Id;

        private static int NumberKey(string number)
        {
            if (number != null && number.Length > 1 && int.TryParse(number.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
            {
                return n;
            }

            return int.MaxValue;
        }

        private static string N2(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    }

    public static class RoomStorage
    {
        public const string DataType = "tpa.room";

        public static readonly EnvelopeSerializer<Room> Serializer = new EnvelopeSerializer<Room>(DataType, 1);

        public static bool IsRoom(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }

    /// <summary>
    /// Dữ liệu trên ký hiệu cos mặt bằng gốc của phòng (R2, spec room-deploy câu 23): phòng chủ + điểm tag lúc vẽ — dời tag thì cos đi theo, GIỮ độ lệch người dùng đã dời
    /// (AGENTS.md mục 29, như <c>SheetRules.PlaceKeepingUserOffset</c>).
    /// </summary>
    [DataContract]
    public sealed class RoomLevelMark
    {
        [DataMember(Name = "roomId", Order = 1)]
        public string RoomId { get; set; } = string.Empty;

        [DataMember(Name = "labelX", Order = 2)]
        public double LabelX { get; set; }

        [DataMember(Name = "labelY", Order = 3)]
        public double LabelY { get; set; }

        /// <summary>Chỗ tool đặt cos lần ghi trước (so với chỗ hiện tại → người dùng đã dời riêng cos chưa).</summary>
        [DataMember(Name = "markX", Order = 4)]
        public double MarkX { get; set; }

        [DataMember(Name = "markY", Order = 5)]
        public double MarkY { get; set; }

        /// <summary>Người dùng đã đặt cos ở chỗ riêng (dời riêng cos) → giữ độ lệch so với tag; false = tool tự căn giữa dưới tag (đổi tỷ lệ / chữ → căn lại).</summary>
        [DataMember(Name = "userPlaced", Order = 6, EmitDefaultValue = false)]
        public bool UserPlaced { get; set; }

        /// <summary>Chữ cos tool ghi lần trước — chữ trên bản vẽ khác = người dùng / đối tác sửa (EATTEDIT) → giữ.</summary>
        [DataMember(Name = "cos", Order = 7, EmitDefaultValue = false)]
        public string Cos { get; set; } = string.Empty;

        // Tư thế đầy đủ của tag và của cos lần ghi trước (26/12: xoay, lật, phóng tag / cos giữ nguyên, cos đi theo). Tỷ lệ = 0: bản vẽ trước đó, chỉ biết chỗ.
        [DataMember(Name = "tagTurn", Order = 8, EmitDefaultValue = false)]
        public double TagTurn { get; set; }

        [DataMember(Name = "tagScaleX", Order = 9, EmitDefaultValue = false)]
        public double TagScaleX { get; set; }

        [DataMember(Name = "tagScaleY", Order = 10, EmitDefaultValue = false)]
        public double TagScaleY { get; set; }

        [DataMember(Name = "turn", Order = 11, EmitDefaultValue = false)]
        public double Turn { get; set; }

        [DataMember(Name = "scaleX", Order = 12, EmitDefaultValue = false)]
        public double ScaleX { get; set; }

        [DataMember(Name = "scaleY", Order = 13, EmitDefaultValue = false)]
        public double ScaleY { get; set; }

        /// <summary>Tỷ lệ bản vẽ (vd. 100) lần ghi trước — tầng đổi tỷ lệ thì cos phóng theo đúng phần đổi, phần người dùng tự phóng vẫn còn.</summary>
        [DataMember(Name = "scale", Order = 14, EmitDefaultValue = false)]
        public double Scale { get; set; }

        /// <summary>Ghi tư thế tag + cos vừa vẽ xong.</summary>
        public void Remember(BlockPose tag, BlockPose mark, double scale)
        {
            (LabelX, LabelY, TagTurn, TagScaleX, TagScaleY) = (tag.At.X, tag.At.Y, tag.Turn, tag.ScaleX, tag.ScaleY);
            (MarkX, MarkY, Turn, ScaleX, ScaleY) = (mark.At.X, mark.At.Y, mark.Turn, mark.ScaleX, mark.ScaleY);
            Scale = scale;
        }
    }

    /// <summary>Cos mặt bằng gốc đi theo tag phòng (thuần — test <c>InteriorObjectsTests</c>).</summary>
    public static class RoomLevelMarkRules
    {
        /// <summary>
        /// Cos đi theo tag khi vẽ lại phòng. Trả phép áp lên ký hiệu đang có (không đổi → phép đồng nhất) + cos đang ở chỗ RIÊNG của người dùng hay không.
        /// <list type="bullet">
        /// <item>Tag đi MỘT MÌNH (dời, xoay, lật, phóng) → cos đi theo: tự căn dưới tag, hoặc giữ độ lệch người dùng đã đặt. Lật tag: chữ vẫn đọc xuôi nên cos chỉ xoay theo chiều đọc.</item>
        /// <item>Cả hai cùng được chọn → đã đi cùng nhau rồi, không làm hai lần.</item>
        /// <item>Cos bị sửa riêng → giữ đúng chỗ, góc, cỡ người dùng để (AGENTS mục 29).</item>
        /// </list>
        /// </summary>
        /// <param name="now">Cos trên bản vẽ.</param>
        /// <param name="tag">Tag trên bản vẽ (đã ở chỗ mới).</param>
        /// <param name="home">Chỗ căn giữa dưới tag, so với điểm tag, khi tag đứng thẳng cỡ 1.</param>
        /// <param name="rescale">Tầng đổi tỷ lệ bản vẽ: mới ÷ cũ.</param>
        /// <param name="touched">Cos nằm trong các thứ người dùng vừa sửa.</param>
        public static (PlanarMap Move, bool UserPlaced) Follow(BlockPose now, RoomLevelMark last, BlockPose tag, Vector2 home, double rescale = 1, bool touched = true)
        {
            if (last is null)
            {
                throw new ArgumentNullException(nameof(last));
            }

            Vector2 label = new Vector2(last.LabelX, last.LabelY), place = new Vector2(last.MarkX, last.MarkY);
            BlockPose was = last.TagScaleX == 0 ? new BlockPose(label) : new BlockPose(label, last.TagTurn, last.TagScaleX, last.TagScaleY); // trước 26/12 tool luôn dựng tag thẳng, cỡ 1
            double grown = tag.Size > 0 && was.Size > 0 ? tag.Size / was.Size : 1;
            BlockPose Drawn(double scale) => last.ScaleX == 0 ? new BlockPose(place, 0, scale, scale) : new BlockPose(place, last.Turn, last.ScaleX, last.ScaleY);
            bool same = now.Near(Drawn(now.Size));
            bool together = touched && !same && now.Near(Drawn(now.Size / grown).Carried(was, tag));
            bool placed = last.UserPlaced || (!same && !together);
            bool follows = same || !touched;
            double turn = 0, size = 1;
            if (follows)
            {
                turn = tag.Mirrored == was.Mirrored ? tag.X.Angle - was.X.Angle : Readable(tag.X.Angle) - Readable(was.X.Angle);
                size = grown;
            }

            Vector2 at = now.At;
            if (!placed)
            {
                Vector2 across = Turned(now.X, turn).Normalized(), up = Turned(now.Y, turn).Normalized();
                at = tag.At + (((across * home.X) + (up * home.Y)) * tag.Size);
            }
            else if (follows)
            {
                at = tag.At + (Turned(now.At - was.At, turn) * size);
            }

            return (new PlanarMap(now.At, at, turn, size * (rescale > 0 ? rescale : 1)), placed);
        }

        /// <summary>Góc chữ đọc xuôi của một phương: đưa về (−90°, 90°].</summary>
        private static double Readable(double angle)
        {
            double a = Angles.Near(angle, 0); // [−180°, 180°)
            const double Edge = (Math.PI / 2) + 1e-9;
            return a > Edge ? a - Math.PI : a <= -Edge + 2e-9 ? a + Math.PI : a;
        }

        private static Vector2 Turned(Vector2 v, double angle)
        {
            Vector2 d = Angles.Direction(angle);
            return new Vector2((v.X * d.X) - (v.Y * d.Y), (v.X * d.Y) + (v.Y * d.X));
        }

        /// <summary>Chữ cos: chữ trên bản vẽ khác chữ tool ghi lần trước (người dùng sửa) → giữ; còn lại → cos tự tính.</summary>
        public static string CosText(string? current, RoomLevelMark? data, string auto)
        {
            if (data != null && !string.IsNullOrEmpty(current) && !string.Equals(current, data.Cos, StringComparison.Ordinal) && data.Cos.Length > 0)
            {
                return current!;
            }

            return auto ?? string.Empty;
        }
    }

    public static class RoomLevelMarkStorage
    {
        public const string DataType = "tpa.roomcos";

        public static readonly EnvelopeSerializer<RoomLevelMark> Serializer = new EnvelopeSerializer<RoomLevelMark>(DataType, 1);

        public static bool IsMark(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);

        /// <summary>Dữ liệu cos của phòng; không phải / hỏng → null.</summary>
        public static RoomLevelMark? TryRead(DataEnvelope? envelope)
        {
            if (!IsMark(envelope))
            {
                return null;
            }

            try
            {
                return Serializer.Unwrap(envelope!);
            }
            catch (System.Exception ex) when (ex is System.IO.InvalidDataException || ex is System.Runtime.Serialization.SerializationException || ex is FormatException)
            {
                return null;
            }
        }
    }

    public static class RoomScheduleStorage
    {
        public const string DataType = "tpa.roomschedule";

        public static readonly EnvelopeSerializer<RoomSchedule> Serializer = new EnvelopeSerializer<RoomSchedule>(DataType, 1);

        public static bool IsSchedule(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }
}
