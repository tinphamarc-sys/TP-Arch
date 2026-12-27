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

    /// <summary>
    /// Hình một mặt của đồ dựng sẵn. Mặt bằng: toạ độ CỤC BỘ x ∈ [−B/2, B/2], y ∈ [0, S] — cạnh y = 0 áp tường, +y quay vào phòng. Mặt đứng / mặt bên: xem <see cref="FurnitureView"/>.
    /// Khung kín = polyline kín (AGENTS mục 30), bầu dục = <see cref="FurnitureCurve"/>.
    /// </summary>
    public sealed class FurnitureShape
    {
        /// <summary>Nét thẳng lẻ.</summary>
        public List<Segment2> Lines { get; } = new List<Segment2>();

        public List<(IReadOnlyList<Vector2> Points, bool Closed)> Paths { get; } = new List<(IReadOnlyList<Vector2> Points, bool Closed)>();

        public List<(Vector2 Center, double Radius)> Circles { get; } = new List<(Vector2 Center, double Radius)>();

        /// <summary>Bầu dục / cung bầu dục.</summary>
        public List<FurnitureCurve> Curves { get; } = new List<FurnitureCurve>();

        public void Rect(double x0, double y0, double x1, double y1) => Path(true, (x0, y0), (x1, y0), (x1, y1), (x0, y1));

        public void Path(bool closed, params (double X, double Y)[] points) => Paths.Add((points.Select(p => new Vector2(p.X, p.Y)).ToList(), closed));

        public void Line(double x0, double y0, double x1, double y1) => Lines.Add(new Segment2(new Vector2(x0, y0), new Vector2(x1, y1)));

        public void Circle(double x, double y, double r)
        {
            if (r > 0)
            {
                Circles.Add((new Vector2(x, y), r));
            }
        }

        public void Ellipse(double x, double y, double rx, double ry) => Arc(x, y, rx, ry, 0, 360);

        /// <summary>Bản lật trái ↔ phải (qua trục x = 0).</summary>
        public FurnitureShape Mirrored()
        {
            Vector2 Map(Vector2 p) => new Vector2(-p.X, p.Y);
            var result = new FurnitureShape();
            result.Lines.AddRange(Lines.Select(s => new Segment2(Map(s.Start), Map(s.End))));
            result.Paths.AddRange(Paths.Select(p => ((IReadOnlyList<Vector2>)p.Points.Select(Map).ToList(), p.Closed)));
            result.Circles.AddRange(Circles.Select(c => (Map(c.Center), c.Radius)));
            result.Curves.AddRange(Curves.Select(c => new FurnitureCurve(Map(c.Center), c.RadiusX, c.RadiusY, c.IsFull ? c.Start : Math.PI - c.End, c.IsFull ? c.End : Math.PI - c.Start)));
            return result;
        }

        /// <summary>Cung bầu dục ngược chiều kim đồng hồ, góc theo ĐỘ (tham số bầu dục).</summary>
        public void Arc(double x, double y, double rx, double ry, double fromDegrees, double toDegrees)
        {
            if (rx > 0 && ry > 0)
            {
                Curves.Add(new FurnitureCurve(new Vector2(x, y), rx, ry, fromDegrees * Math.PI / 180, toDegrees * Math.PI / 180));
            }
        }

        /// <summary>Mọi nét thành chuỗi điểm (hình tạm, ô xem trước, khung bao).</summary>
        public IEnumerable<(IReadOnlyList<Vector2> Points, bool Closed)> Strokes()
        {
            foreach ((IReadOnlyList<Vector2> Points, bool Closed) path in Paths)
            {
                yield return path;
            }

            foreach (Segment2 line in Lines)
            {
                yield return (new[] { line.Start, line.End }, false);
            }

            foreach ((Vector2 center, double radius) in Circles)
            {
                yield return (new FurnitureCurve(center, radius, radius, 0, 2 * Math.PI).Points(), true);
            }

            foreach (FurnitureCurve curve in Curves)
            {
                yield return (curve.Points(), curve.IsFull);
            }
        }
    }

    /// <summary>Bầu dục trục song song x / y (tâm, hai bán kính, góc đầu → cuối theo radian).</summary>
    public readonly struct FurnitureCurve
    {
        public FurnitureCurve(Vector2 center, double radiusX, double radiusY, double start, double end)
        {
            Center = center;
            RadiusX = radiusX;
            RadiusY = radiusY;
            Start = start;
            End = end;
        }

        public Vector2 Center { get; }

        public double RadiusX { get; }

        public double RadiusY { get; }

        public double Start { get; }

        public double End { get; }

        public bool IsFull => End - Start >= (2 * Math.PI) - 1e-9;

        /// <summary>Điểm trên nét, mỗi 15° một điểm (kín: không lặp điểm đầu).</summary>
        public List<Vector2> Points()
        {
            int n = Math.Max(2, (int)Math.Ceiling(((End - Start) / (Math.PI / 12)) - 1e-9));
            var result = new List<Vector2>();
            for (int i = 0; i < (IsFull ? n : n + 1); i++)
            {
                double t = Start + ((End - Start) * i / n);
                result.Add(Center + new Vector2(RadiusX * Math.Cos(t), RadiusY * Math.Sin(t)));
            }

            return result;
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

        /// <summary>Mã đồ (G1, BC1…) — v2. Rỗng = chưa có mã (block thư viện / bản vẽ đặt trước v2).</summary>
        [DataMember(Name = "code", Order = 8)]
        public string Code { get; set; } = null!;

        /// <summary>Cao của món (mm); 0 = chưa biết.</summary>
        [DataMember(Name = "height", Order = 9)]
        public double Height { get; set; }

        /// <summary>Đáy món cách sàn (mm).</summary>
        [DataMember(Name = "elevation", Order = 10)]
        public double Elevation { get; set; }

        /// <summary>Vùng trống nên chừa phía trước (mm).</summary>
        [DataMember(Name = "clear", Order = 11)]
        public double Clear { get; set; }

        /// <summary>Tim món cách tường bên (mm, 0 = không dùng).</summary>
        [DataMember(Name = "middle", Order = 12)]
        public double Middle { get; set; }

        /// <summary>Mặt đang vẽ. Mặt bằng = món thật (đếm vào bảng); mặt đứng, mặt bên = hình của món trên mặt đứng / mặt cắt, lưu riêng (<see cref="FurnitureFaceStorage"/>) nên không bị đếm.</summary>
        [DataMember(Name = "view", Order = 13, EmitDefaultValue = false)]
        public FurnitureView View { get; set; }

        /// <summary>Bản sao độc lập, mã đối tượng mới.</summary>
        public Furniture Copy()
        {
            var copy = (Furniture)MemberwiseClone();
            copy.Id = Guid.NewGuid().ToString("D");
            return copy;
        }

        /// <summary>Mặt bằng: rộng × sâu. Hình trên mặt cắt / mặt đứng: bề ngang × cao đang thấy.</summary>
        public string SizeText => View == FurnitureView.Plan ? FurnitureRules.Mm(Width) + "×" + FurnitureRules.Mm(Depth)
            : FurnitureRules.Mm(View == FurnitureView.Side && Depth > 0 ? Depth : Width) + "×" + FurnitureRules.Mm(Height);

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
            Code ??= string.Empty;
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            Source = FurnitureSource.Builtin;
            Key = string.Empty;
            Name = string.Empty;
            Category = string.Empty;
            Code = string.Empty;
        }
    }

    public static partial class FurnitureRules
    {
        /// <summary>Tên block định nghĩa cho đồ dựng sẵn theo loại + kích thước (dùng chung giữa các bản đặt cùng cỡ).</summary>
        public static string BlockName(string kind, double width, double depth) =>
            "TPA_NT_" + (kind ?? string.Empty).ToUpperInvariant() + "_" + Mm(width) + "x" + Mm(depth);

        /// <summary>Hình mặt bằng của đồ dựng sẵn (toạ độ cục bộ, cạnh y = 0 áp tường).</summary>
        public static FurnitureShape Shape(string kind, double width, double depth)
        {
            double w = Math.Max(width, 1);
            double d = Math.Max(depth, 1);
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
                    double sinkX = -h + (w * 0.3), bowl = Math.Min(400, w / 6), gap = bowl * 0.05, y0 = Math.Min(100, d / 6), y1 = d - Math.Min(120, d / 5);
                    s.Rect(sinkX - bowl, y0, sinkX - gap, y1);
                    s.Rect(sinkX + gap, y0, sinkX + bowl, y1);
                    double hobX = h - (w * 0.25), ring = Math.Min(150, w / 16);
                    s.Circle(hobX - ring, d * 0.35, ring * 0.6);
                    s.Circle(hobX + ring, d * 0.35, ring * 0.6);
                    s.Circle(hobX - ring, d * 0.7, ring * 0.45);
                    s.Circle(hobX + ring, d * 0.7, ring * 0.45);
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
                    FurnitureFigures.Toilet(s, h, d, Math.Min(200, d * 0.3));
                    break;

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
                    FurnitureFigures.Plan(s, kind, w, d);
                    break;
            }

            return s;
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
            return new TableSpec(title, Heads, Widths, body, schedule.Scale, new[] { 1, 2, 5 }, totals, rows.Select(r => r.Key).ToList(),
                gone => Table(rows.Where(r => !gone.Contains(r.Key)).ToList(), schedule));
        }

        internal static string Mm(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    public sealed class FurnitureScheduleRow
    {
        /// <summary>Khóa dòng trên bảng (<see cref="TableKeys"/>): nhóm + tên + cỡ; đổi cỡ vẫn là dòng của món ấy.</summary>
        public string Key => TableKeys.Row("item:" + Category + "|" + Name, Size);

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

        public static readonly EnvelopeSerializer<Furniture> Serializer = new EnvelopeSerializer<Furniture>(DataType, 2).AddMigration(1, FromV1);

        /// <summary>v1 → v2 (23/12): mã đồ, cao, cách sàn, vùng trống, tim tường. Đồ dựng sẵn lấy theo danh mục; block giữ trống. Tên, cỡ, hình không đổi.</summary>
        private static string FromV1(string json)
        {
            Furniture item = JsonCodec.Deserialize<Furniture>(json);
            FurnitureRules.FillFromCatalog(item);
            return JsonCodec.Serialize(item);
        }

        public static bool IsFurniture(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }

    /// <summary>
    /// Đồ vẽ thẳng trên mặt cắt / mặt đứng (spec ui/draw-any-view.md mục 11): cùng dữ liệu <see cref="Furniture"/> nhưng KHÁC loại — bảng thống kê, phòng, triển khai, tường mặt bằng… không đọc tới.
    /// </summary>
    public static class FurnitureFaceStorage
    {
        public const string DataType = "tpa.furnitureface";

        public static readonly EnvelopeSerializer<Furniture> Serializer = new EnvelopeSerializer<Furniture>(DataType, 1);

        public static bool IsFace(DataEnvelope? envelope) =>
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
