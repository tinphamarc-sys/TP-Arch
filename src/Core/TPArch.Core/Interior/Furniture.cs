using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Sheets;

namespace TPArch.Core.Interior
{
    /// <summary>Nguồn của một món đồ: dựng sẵn (vẽ theo tham số), file .dwg trong thư viện cá nhân, block có trong bản vẽ.</summary>
    public static class FurnitureSource
    {
        public const string Builtin = "builtin";
        public const string File = "file";
        public const string Drawing = "drawing";
    }

    /// <summary>Một món trong danh mục đồ dựng sẵn: mã loại (<see cref="Kind"/>), tên, nhóm, kích thước mặc định (mm).</summary>
    public sealed class FurnitureDefinition
    {
        public FurnitureDefinition(string kind, string name, string category, double width, double depth)
        {
            Kind = kind;
            Name = name;
            Category = category;
            Width = width;
            Depth = depth;
        }

        public string Kind { get; }

        public string Name { get; }

        public string Category { get; }

        /// <summary>Bề ngang (song song tường).</summary>
        public double Width { get; }

        /// <summary>Chiều sâu (vuông góc tường, từ tường ra).</summary>
        public double Depth { get; }
    }

    /// <summary>Hình mặt bằng của đồ dựng sẵn, toạ độ CỤC BỘ: x ∈ [−B/2, B/2], y ∈ [0, S] — cạnh y = 0 áp tường, +y quay vào phòng.</summary>
    public sealed class FurnitureShape
    {
        public List<Segment2> Lines { get; } = new List<Segment2>();

        public List<(Vector2 Center, double Radius)> Circles { get; } = new List<(Vector2 Center, double Radius)>();

        public void Rect(double x0, double y0, double x1, double y1)
        {
            var a = new Vector2(x0, y0);
            var b = new Vector2(x1, y0);
            var c = new Vector2(x1, y1);
            var d = new Vector2(x0, y1);
            Lines.Add(new Segment2(a, b));
            Lines.Add(new Segment2(b, c));
            Lines.Add(new Segment2(c, d));
            Lines.Add(new Segment2(d, a));
        }

        public void Line(double x0, double y0, double x1, double y1) => Lines.Add(new Segment2(new Vector2(x0, y0), new Vector2(x1, y1)));

        public void Circle(double x, double y, double r)
        {
            if (r > 0)
            {
                Circles.Add((new Vector2(x, y), r));
            }
        }
    }

    /// <summary>
    /// Một món đồ đã đặt (R4b) — BlockReference: điểm chèn = GIỮA CẠNH SÁT TƯỜNG, mặt trước hướng +Y cục bộ, xoay theo tường. Dữ liệu
    /// "tpa.furniture" để biết đồ gì (thống kê, đổi kích thước). Spec docs/specs/interior/furniture.md.
    /// </summary>
    [DataContract]
    public sealed class Furniture
    {
        public Furniture()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        [DataMember(Name = "source", Order = 2)]
        public string Source { get; set; } = null!;

        /// <summary>Mã loại (đồ dựng sẵn), tên file (thư viện) hoặc tên block (bản vẽ).</summary>
        [DataMember(Name = "key", Order = 3)]
        public string Key { get; set; } = null!;

        [DataMember(Name = "name", Order = 4)]
        public string Name { get; set; } = null!;

        [DataMember(Name = "category", Order = 5)]
        public string Category { get; set; } = null!;

        [DataMember(Name = "width", Order = 6)]
        public double Width { get; set; }

        [DataMember(Name = "depth", Order = 7)]
        public double Depth { get; set; }

        /// <summary>Cao (mm) cho mô hình 3D / khai triển (chặng M6, tpa.furniture v2); 0 = theo loại (<see cref="FurnitureRules.DefaultHeight"/>).</summary>
        [DataMember(Name = "height", Order = 8, EmitDefaultValue = false)]
        public double Height { get; set; }

        /// <summary>Cao dùng thật: đã nhập, không thì theo loại đồ.</summary>
        public double EffectiveHeight => Height > 0 ? Height : FurnitureRules.DefaultHeight(Key, Category);

        public string SizeText => FurnitureRules.Mm(Width) + "×" + FurnitureRules.Mm(Depth);

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Source ??= FurnitureSource.Builtin;
            Key ??= string.Empty;
            Name ??= string.Empty;
            Category ??= string.Empty;
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            Source = FurnitureSource.Builtin;
            Key = string.Empty;
            Name = string.Empty;
            Category = string.Empty;
        }
    }

    public static class FurnitureRules
    {
        /// <summary>Danh mục đồ dựng sẵn.</summary>
        public static readonly IReadOnlyList<FurnitureDefinition> Catalog = new[]
        {
            new FurnitureDefinition("bed2", "Giường đôi", "Phòng ngủ", 1600, 2000),
            new FurnitureDefinition("bed1", "Giường đơn", "Phòng ngủ", 1200, 2000),
            new FurnitureDefinition("wardrobe", "Tủ áo", "Phòng ngủ", 1800, 600),
            new FurnitureDefinition("nightstand", "Tab đầu giường", "Phòng ngủ", 450, 400),
            new FurnitureDefinition("sofa3", "Sofa 3 chỗ", "Phòng khách", 2100, 900),
            new FurnitureDefinition("coffee", "Bàn trà", "Phòng khách", 1000, 600),
            new FurnitureDefinition("tv", "Kệ TV", "Phòng khách", 1800, 400),
            new FurnitureDefinition("dining6", "Bàn ăn 6 ghế", "Bếp + ăn", 1600, 900),
            new FurnitureDefinition("kitchen", "Tủ bếp (chậu + bếp)", "Bếp + ăn", 2400, 600),
            new FurnitureDefinition("fridge", "Tủ lạnh", "Bếp + ăn", 700, 700),
            new FurnitureDefinition("desk", "Bàn làm việc + ghế", "Làm việc", 1200, 600),
            new FurnitureDefinition("toilet", "Bồn cầu", "Vệ sinh", 400, 700),
            new FurnitureDefinition("basin", "Lavabo", "Vệ sinh", 500, 450),
            new FurnitureDefinition("tub", "Bồn tắm", "Vệ sinh", 1700, 750),
            new FurnitureDefinition("shower", "Khu tắm đứng", "Vệ sinh", 900, 900),
            new FurnitureDefinition("washer", "Máy giặt", "Vệ sinh", 600, 600),
            new FurnitureDefinition("plant", "Cây xanh", "Trang trí", 600, 600),
        };

        /// <summary>Cao mặc định theo loại đồ dựng sẵn / danh mục (mm) — cho 3D và khai triển nội thất.</summary>
        public static double DefaultHeight(string? kind, string? category)
        {
            switch (kind)
            {
                case "bed2":
                case "bed1":
                    return 500;
                case "wardrobe":
                    return 2200;
                case "nightstand":
                    return 500;
                case "sofa3":
                    return 800;
                case "coffee":
                    return 450;
                case "tv":
                    return 500;
                case "dining6":
                case "desk":
                    return 750;
                case "kitchen":
                    return 850;
                case "fridge":
                    return 1800;
                case "toilet":
                    return 750;
                case "basin":
                    return 850;
                case "tub":
                    return 550;
                case "shower":
                    return 2000;
                case "washer":
                    return 850;
                case "plant":
                    return 1200;
            }

            string text = (category ?? string.Empty).ToLowerInvariant();
            return text.Contains("vệ sinh") ? 800 : text.Contains("bếp") ? 850 : 750;
        }

        public static FurnitureDefinition? Find(string? kind) =>
            Catalog.FirstOrDefault(d => string.Equals(d.Kind, kind, StringComparison.Ordinal));

        /// <summary>Tên block định nghĩa cho đồ dựng sẵn theo loại + kích thước (dùng chung giữa các bản đặt cùng cỡ).</summary>
        public static string BlockName(string kind, double width, double depth) =>
            "TPA_NT_" + (kind ?? string.Empty).ToUpperInvariant() + "_" + Mm(width) + "x" + Mm(depth);

        /// <summary>Hình mặt bằng của đồ dựng sẵn (toạ độ cục bộ, cạnh y = 0 áp tường).</summary>
        public static FurnitureShape Shape(string kind, double width, double depth)
        {
            double w = Math.Max(width, 100);
            double d = Math.Max(depth, 100);
            double h = w / 2;
            var s = new FurnitureShape();
            switch (kind)
            {
                case "bed2":
                case "bed1":
                {
                    s.Rect(-h, 0, h, d);
                    int pillows = kind == "bed2" ? 2 : 1;
                    double pw = (w - 150) / pillows - 50;
                    for (int i = 0; i < pillows; i++)
                    {
                        double x0 = -h + 75 + (i * (pw + 100));
                        s.Rect(x0, 80, x0 + pw, 80 + Math.Min(400, d * 0.2));
                    }

                    double fold = d * 0.35;
                    s.Line(-h, fold, h, fold);
                    s.Line(h - Math.Min(500, w * 0.3), fold, h, fold + Math.Min(500, w * 0.3));
                    break;
                }

                case "wardrobe":
                    s.Rect(-h, 0, h, d);
                    s.Line(-h, d / 2, h, d / 2); // thanh treo
                    for (int i = 1; i < Math.Max(2, (int)Math.Round(w / 600)); i++)
                    {
                        double x = -h + (i * w / Math.Max(2, Math.Round(w / 600)));
                        s.Line(x, d - 30, x, d);
                    }

                    s.Line(-h, d - 30, h, d - 30);
                    break;

                case "nightstand":
                case "tv":
                    s.Rect(-h, 0, h, d);
                    s.Rect(-h + 30, 30, h - 30, d - 30);
                    break;

                case "sofa3":
                {
                    double back = Math.Min(200, d * 0.25);
                    double arm = Math.Min(200, w * 0.1);
                    s.Rect(-h, 0, h, d);
                    s.Line(-h + arm, back, h - arm, back);
                    s.Line(-h + arm, back, -h + arm, d);
                    s.Line(h - arm, back, h - arm, d);
                    double seat = (w - (2 * arm)) / 3;
                    for (int i = 1; i < 3; i++)
                    {
                        s.Line(-h + arm + (i * seat), back, -h + arm + (i * seat), d - 50);
                    }

                    break;
                }

                case "coffee":
                    s.Rect(-h, 0, h, d);
                    break;

                case "dining6":
                {
                    // Bàn đặt cách tường 600 (chừa ghế phía tường).
                    double gap = 600;
                    s.Rect(-h, gap, h, gap + d);
                    double cw = 450;
                    for (int i = 0; i < 3; i++)
                    {
                        double cx = -h + (w / 6) + (i * w / 3);
                        s.Rect(cx - (cw / 2), gap - 400, cx + (cw / 2), gap - 50);
                        s.Rect(cx - (cw / 2), gap + d + 50, cx + (cw / 2), gap + d + 400);
                    }

                    break;
                }

                case "kitchen":
                {
                    s.Rect(-h, 0, h, d);
                    double sinkX = -h + (w * 0.3);
                    s.Rect(sinkX - 400, 100, sinkX - 20, d - 120);
                    s.Rect(sinkX + 20, 100, sinkX + 400, d - 120);
                    double hobX = h - (w * 0.25);
                    s.Circle(hobX - 150, d * 0.35, 90);
                    s.Circle(hobX + 150, d * 0.35, 90);
                    s.Circle(hobX - 150, d * 0.7, 70);
                    s.Circle(hobX + 150, d * 0.7, 70);
                    break;
                }

                case "fridge":
                    s.Rect(-h, 0, h, d);
                    s.Line(-h, d - 50, h, d - 50);
                    s.Line(-h, 0, h, d - 50);
                    break;

                case "desk":
                    s.Rect(-h, 0, h, d);
                    s.Rect(-225, d + 100, 225, d + 550); // ghế
                    break;

                case "toilet":
                {
                    double tank = Math.Min(200, d * 0.3);
                    s.Rect(-h, 0, h, tank);
                    double r = Math.Min(w / 2, (d - tank) / 2) - 10;
                    s.Circle(0, tank + ((d - tank) / 2), r);
                    break;
                }

                case "basin":
                    s.Rect(-h, 0, h, d);
                    s.Circle(0, d * 0.55, Math.Min(w, d) * 0.35);
                    s.Circle(0, 60, 20);
                    break;

                case "tub":
                    s.Rect(-h, 0, h, d);
                    s.Rect(-h + 80, 80, h - 80, d - 80);
                    s.Circle(-h + 250, d / 2, 30);
                    break;

                case "shower":
                    s.Rect(-h, 0, h, d);
                    s.Line(-h, 0, h, d);
                    s.Line(h, 0, -h, d);
                    s.Circle(0, d / 2, 50);
                    break;

                case "washer":
                    s.Rect(-h, 0, h, d);
                    s.Circle(0, d / 2, Math.Min(w, d) * 0.35);
                    break;

                case "plant":
                {
                    double r = Math.Min(w, d) / 2;
                    s.Circle(0, d / 2, r);
                    s.Circle(0, d / 2, r * 0.6);
                    s.Circle(0, d / 2, r * 0.25);
                    break;
                }

                default:
                    s.Rect(-h, 0, h, d);
                    s.Line(-h, 0, h, d);
                    break;
            }

            return s;
        }

        /// <summary>
        /// Áp tường: đoạn mặt tường gần con trỏ nhất trong <paramref name="snapDistance"/> → điểm chèn = hình chiếu con trỏ lên mặt, góc sao cho
        /// +Y cục bộ quay về phía con trỏ (vào phòng). Không có mặt tường gần → null.
        /// </summary>
        public static (Vector2 Point, double Rotation)? SnapToWall(IReadOnlyList<Segment2> faces, Vector2 cursor, double snapDistance)
        {
            Segment2? best = null;
            double bestDistance = double.MaxValue;
            foreach (Segment2 face in faces ?? Array.Empty<Segment2>())
            {
                if (face.Length < 1)
                {
                    continue;
                }

                double distance = face.DistanceTo(cursor);
                if (distance <= snapDistance && distance < bestDistance)
                {
                    best = face;
                    bestDistance = distance;
                }
            }

            if (best is null)
            {
                return null;
            }

            Segment2 f = best.Value;
            double t = Math.Max(0, Math.Min(1, f.ProjectParameter(cursor)));
            Vector2 point = f.PointAt(t);
            Vector2 normal = f.LeftNormal;
            if ((cursor - point).Dot(normal) < 0)
            {
                normal = -normal;
            }

            return (point, Math.Atan2(normal.Y, normal.X) - (Math.PI / 2));
        }

        /// <summary>Bảng thống kê đồ: gộp theo tên + kích thước; cột Phòng = các phòng chứa đồ (theo số phòng).</summary>
        public static List<FurnitureScheduleRow> Rows(IEnumerable<(Furniture Item, string Room)> items)
        {
            var rows = new Dictionary<string, FurnitureScheduleRow>(StringComparer.Ordinal);
            foreach ((Furniture item, string room) in items ?? Enumerable.Empty<(Furniture, string)>())
            {
                string key = item.Category + "|" + item.Name + "|" + item.SizeText;
                if (!rows.TryGetValue(key, out FurnitureScheduleRow? row))
                {
                    row = new FurnitureScheduleRow { Category = item.Category, Name = item.Name, Size = item.SizeText };
                    rows[key] = row;
                }

                row.Count++;
                if (room.Length > 0 && !row.Rooms.Contains(room))
                {
                    row.Rooms.Add(room);
                }
            }

            return rows.Values.OrderBy(r => r.Category, StringComparer.Ordinal).ThenBy(r => r.Name, StringComparer.Ordinal).ToList();
        }

        public static readonly IReadOnlyList<string> Heads = new[] { "STT", "NHÓM", "TÊN", "KÍCH THƯỚC", "SL", "PHÒNG" };

        public static readonly IReadOnlyList<double> Widths = new[] { 10.0, 26, 40, 24, 10, 40 };

        public static TableSpec Table(IReadOnlyList<FurnitureScheduleRow> rows, FurnitureSchedule schedule)
        {
            string title = "THỐNG KÊ ĐỒ NỘI THẤT" + (string.IsNullOrEmpty(schedule.LevelName) ? string.Empty : " — " + schedule.LevelName.ToUpperInvariant());
            var body = rows.Select((r, i) => (IReadOnlyList<string>)new[]
            {
                (i + 1).ToString(CultureInfo.InvariantCulture), r.Category, r.Name, r.Size, r.Count.ToString(CultureInfo.InvariantCulture),
                string.Join(", ", r.Rooms),
            }).ToList();
            string[] totals = { string.Empty, string.Empty, "TỔNG", string.Empty, rows.Sum(r => r.Count).ToString(CultureInfo.InvariantCulture), string.Empty };
            return new TableSpec(title, Heads, Widths, body, schedule.Scale, new[] { 1, 2, 5 }, totals);
        }

        internal static string Mm(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    public sealed class FurnitureScheduleRow
    {
        public string Category { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string Size { get; set; } = string.Empty;

        public int Count { get; set; }

        public List<string> Rooms { get; } = new List<string>();
    }

    /// <summary>Bảng thống kê đồ nội thất (R4b) — BlockReference mang "tpa.furnitureschedule".</summary>
    [DataContract]
    public sealed class FurnitureSchedule
    {
        public FurnitureSchedule()
        {
            SetDefaults();
        }

        [DataMember(Name = "scale", Order = 1)]
        public double Scale { get; set; }

        [DataMember(Name = "levelName", Order = 2)]
        public string LevelName { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => LevelName ??= string.Empty;

        private void SetDefaults()
        {
            Scale = 100;
            LevelName = string.Empty;
        }
    }

    public static class FurnitureStorage
    {
        public const string DataType = "tpa.furniture";

        public const int CurrentVersion = 2;

        /// <summary>v2 (chặng M6): thêm <c>height</c> (0 = theo loại) — v1 đọc nguyên, cao theo loại.</summary>
        public static readonly EnvelopeSerializer<Furniture> Serializer =
            new EnvelopeSerializer<Furniture>(DataType, CurrentVersion).AddMigration(1, json => json);

        public static bool IsFurniture(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }

    public static class FurnitureScheduleStorage
    {
        public const string DataType = "tpa.furnitureschedule";

        public static readonly EnvelopeSerializer<FurnitureSchedule> Serializer = new EnvelopeSerializer<FurnitureSchedule>(DataType, 1);

        public static bool IsSchedule(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }
}
