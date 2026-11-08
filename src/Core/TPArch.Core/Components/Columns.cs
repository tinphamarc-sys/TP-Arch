using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Core.Components
{
    /// <summary>Tiết diện cột (chuỗi lưu trong JSON).</summary>
    public static class ColumnShape
    {
        /// <summary>Chữ nhật B × H (B theo trục X cục bộ của cột, H theo trục Y).</summary>
        public const string Rectangle = "rect";

        /// <summary>Tròn đường kính D (= B).</summary>
        public const string Round = "round";

        public static readonly IReadOnlyList<string> All = new[] { Rectangle, Round };

        /// <summary>Giá trị lạ / trống → chữ nhật.</summary>
        public static string Normalize(string? shape) => string.Equals(shape, Round, StringComparison.Ordinal) ? Round : Rectangle;
    }

    /// <summary>
    /// Kiểu cột có tên (R3a, ADR-0007 — kiểu Revit): mã (C220x300), mô tả, tiết diện, hatch, mác bê tông.
    /// Cột mang <see cref="Column.TypeId"/>; sửa kiểu → mọi cột cùng kiểu đổi theo. Vị trí, góc xoay, tầng, cao là của TỪNG cột.
    /// Spec docs/specs/components/columns.md.
    /// </summary>
    [DataContract]
    public sealed class ColumnType
    {
        public ColumnType()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Mã ngắn hiện trên tag / thống kê, vd. "C220x300".</summary>
        [DataMember(Name = "code", Order = 2)]
        public string Code { get; set; } = null!;

        [DataMember(Name = "description", Order = 3)]
        public string Description { get; set; } = null!;

        [DataMember(Name = "shape", Order = 4)]
        public string Shape { get; set; } = null!;

        /// <summary>Cạnh B (mm) theo trục X của cột; cột tròn = đường kính.</summary>
        [DataMember(Name = "width", Order = 5)]
        public double Width { get; set; }

        /// <summary>Cạnh H (mm) theo trục Y của cột; cột tròn bỏ qua.</summary>
        [DataMember(Name = "depth", Order = 6)]
        public double Depth { get; set; }

        [DataMember(Name = "hatch", Order = 7)]
        public bool Hatch { get; set; }

        /// <summary>Mẫu hatch cũ (trước 07/11) — chỉ giữ để đọc dữ liệu cũ, KHÔNG dùng: hatch lấy theo <see cref="MaterialId"/>.</summary>
        [DataMember(Name = "hatchPattern", Order = 8)]
        public string HatchPattern { get; set; } = null!;

        /// <summary>Mác bê tông, vd. "B20" — cho thống kê khối lượng.</summary>
        [DataMember(Name = "concrete", Order = 9)]
        public string Concrete { get; set; } = null!;

        /// <summary>
        /// Vật liệu ⚙ Tiêu chuẩn (id) — hatch + mật độ mặt cắt cột lấy theo vật liệu này (người dùng chốt 07/11). Thiếu (dữ liệu cũ) → bê tông cốt thép.
        /// </summary>
        [DataMember(Name = "materialId", Order = 10)]
        public string MaterialId { get; set; } = null!;

        /// <summary>"220×300" hoặc "D300".</summary>
        public string SizeText => ColumnRules.SizeText(Shape, Width, Depth);

        /// <summary>"C220x300 · Cột 220×300".</summary>
        public string Label => Description.Length == 0 ? Code : Code + " · " + Description;

        public ColumnType Clone() => JsonCodec.Deserialize<ColumnType>(JsonCodec.Serialize(this));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Code ??= string.Empty;
            Description ??= string.Empty;
            Shape = ColumnShape.Normalize(Shape);
            HatchPattern ??= "SOLID";
            Concrete ??= string.Empty;
            MaterialId = string.IsNullOrWhiteSpace(MaterialId) ? ConstructionMaterials.Concrete : MaterialId.Trim();
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            Code = "C220";
            Description = string.Empty;
            Shape = ColumnShape.Rectangle;
            Width = 220;
            Depth = 220;
            Hatch = true;
            HatchPattern = "SOLID";
            Concrete = "B20";
            MaterialId = ConstructionMaterials.Concrete;
        }
    }

    /// <summary>Bộ kiểu cột của một bản vẽ (NOD <see cref="ColumnTypeStorage.Key"/>).</summary>
    [DataContract]
    public sealed class ColumnTypeSet
    {
        public ColumnTypeSet()
        {
            Types = new List<ColumnType>();
        }

        [DataMember(Name = "types", Order = 1)]
        public List<ColumnType> Types { get; set; }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => Types = new List<ColumnType>();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Types ??= new List<ColumnType>();
            Types.RemoveAll(t => t is null);
        }
    }

    /// <summary>
    /// Một cột trên mặt bằng (BlockReference đặt TẠI TÂM cột, xoay theo <see cref="Rotation"/>; MOVE / ROTATE / COPY của AutoCAD
    /// dùng được, khi đọc lấy lại tâm + góc từ BlockReference). Tiết diện chép từ kiểu để cột vẫn vẽ được khi kiểu bị xóa.
    /// </summary>
    [DataContract]
    public sealed class Column
    {
        public Column()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Tên vị trí, vd. "1-A" (giao trục) — rỗng nếu đặt tự do.</summary>
        [DataMember(Name = "mark", Order = 2)]
        public string Mark { get; set; } = null!;

        [DataMember(Name = "typeId", Order = 3)]
        public string TypeId { get; set; } = null!;

        [DataMember(Name = "x", Order = 4)]
        public double X { get; set; }

        [DataMember(Name = "y", Order = 5)]
        public double Y { get; set; }

        /// <summary>Góc xoay (radian, ngược chiều kim đồng hồ).</summary>
        [DataMember(Name = "rotation", Order = 6)]
        public double Rotation { get; set; }

        [DataMember(Name = "shape", Order = 7)]
        public string Shape { get; set; } = null!;

        [DataMember(Name = "width", Order = 8)]
        public double Width { get; set; }

        [DataMember(Name = "depth", Order = 9)]
        public double Depth { get; set; }

        [DataMember(Name = "hatch", Order = 10)]
        public bool Hatch { get; set; }

        [DataMember(Name = "hatchPattern", Order = 11)]
        public string HatchPattern { get; set; } = null!;

        [DataMember(Name = "concrete", Order = 12)]
        public string Concrete { get; set; } = null!;

        /// <summary>Tầng (khung công trình, ADR-0006) — chân cột = cos tầng.</summary>
        [DataMember(Name = "levelId", Order = 13)]
        public string LevelId { get; set; } = null!;

        /// <summary>Cao độ chân cột (mm).</summary>
        [DataMember(Name = "baseElevation", Order = 14)]
        public double BaseElevation { get; set; }

        /// <summary>Chiều cao cột (mm).</summary>
        [DataMember(Name = "height", Order = 15)]
        public double Height { get; set; }

        /// <summary>true = cao theo tầng (cos tầng → cos sàn tầng trên), cập nhật khi khung công trình đổi.</summary>
        [DataMember(Name = "heightByLevel", Order = 16)]
        public bool HeightByLevel { get; set; }

        /// <summary>
        /// Gắn lưới (G2b, spec grid-v2 quyết định 7): nút (cặp mã trục) + độ lệch tâm theo phương hai trục + góc lệch; null = đặt tự do. Lưu khi đặt
        /// cột hút giao trục / cột tại mọi giao trục; đi theo lưới ở G6. Thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "host", Order = 17, EmitDefaultValue = false)]
        public GridNodeHost? Host { get; set; }

        /// <summary>Vật liệu (id ⚙ Tiêu chuẩn) chép từ kiểu — hatch + mật độ mặt cắt. Thiếu (dữ liệu cũ) → bê tông cốt thép. Thêm trường có mặc định.</summary>
        [DataMember(Name = "materialId", Order = 18)]
        public string MaterialId { get; set; } = null!;

        public Vector2 Center
        {
            get => new Vector2(X, Y);
            set
            {
                X = value.X;
                Y = value.Y;
            }
        }

        public string SizeText => ColumnRules.SizeText(Shape, Width, Depth);

        public Column Clone() => JsonCodec.Deserialize<Column>(JsonCodec.Serialize(this));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Mark ??= string.Empty;
            TypeId ??= string.Empty;
            Shape = ColumnShape.Normalize(Shape);
            HatchPattern ??= "SOLID";
            Concrete ??= string.Empty;
            LevelId ??= string.Empty;
            MaterialId = string.IsNullOrWhiteSpace(MaterialId) ? ConstructionMaterials.Concrete : MaterialId.Trim();
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            Mark = string.Empty;
            TypeId = string.Empty;
            Shape = ColumnShape.Rectangle;
            Width = 220;
            Depth = 220;
            Hatch = true;
            HatchPattern = "SOLID";
            Concrete = "B20";
            MaterialId = ConstructionMaterials.Concrete;
            LevelId = string.Empty;
            Height = 3300;
            HeightByLevel = true;
        }
    }

    /// <summary>
    /// Một giao điểm lưới trục: toạ độ + tên "1-A" + góc lưới (cột đặt tại đây xoay theo lưới) + (G2b) hai trục U / V của nút và phương của chúng tại
    /// nút — U = trục cột xoay theo — để lưu chỗ gắn (<see cref="ColumnRules.Attach"/>).
    /// </summary>
    public readonly struct GridNode
    {
        public GridNode(Vector2 point, string name, double angle)
            : this(point, name, angle, null, null, default, default)
        {
        }

        public GridNode(Vector2 point, string name, double angle, string? axisU, string? axisV, Vector2 directionU, Vector2 directionV)
        {
            Point = point;
            Name = name ?? string.Empty;
            Angle = angle;
            AxisU = axisU;
            AxisV = axisV;
            DirectionU = directionU;
            DirectionV = directionV;
        }

        public Vector2 Point { get; }

        public string Name { get; }

        public double Angle { get; }

        /// <summary>Mã trục U (cột xoay theo); null = điểm hút không phải nút lưới (vd. tâm cột).</summary>
        public string? AxisU { get; }

        public string? AxisV { get; }

        public Vector2 DirectionU { get; }

        public Vector2 DirectionV { get; }

        public bool IsGridNode => AxisU != null && AxisV != null;
    }

    public static class ColumnRules
    {
        /// <summary>Id cố định của bộ kiểu mặc định — bản vẽ chưa lưu kiểu vẫn gắn cột vào đúng kiểu sau khi lưu.</summary>
        public const string DefaultIdPrefix = "ct-default-";

        /// <summary>Hai cột coi là trùng chỗ khi tâm cách nhau không quá (mm).</summary>
        public const double SamePlace = 1;

        /// <summary>
        /// Bộ kiểu mặc định — tiết diện thông dụng nhà ở Việt Nam, bước 50 mm (người dùng chốt 07/11): C200, C200x300, C250, C300, C300x400, D300 (tròn).
        /// </summary>
        public static List<ColumnType> Defaults() => new List<ColumnType>
        {
            Make(ColumnShape.Rectangle, 200, 200, "Cột 200×200"),
            Make(ColumnShape.Rectangle, 200, 300, "Cột 200×300"),
            Make(ColumnShape.Rectangle, 250, 250, "Cột 250×250"),
            Make(ColumnShape.Rectangle, 300, 300, "Cột 300×300"),
            Make(ColumnShape.Rectangle, 300, 400, "Cột 300×400"),
            Make(ColumnShape.Round, 300, 300, "Cột tròn D300"),
        };

        public static ColumnType? Find(IEnumerable<ColumnType>? types, string? id) =>
            string.IsNullOrEmpty(id) ? null : types?.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.Ordinal));

        public static string SizeText(string shape, double width, double depth) =>
            shape == ColumnShape.Round
                ? "D" + Mm(width)
                : Mm(width) + "×" + Mm(depth);

        /// <summary>Mã gốc theo tiết diện: "C220" (vuông), "C220x300", "D300" (tròn).</summary>
        public static string BaseCode(string shape, double width, double depth)
        {
            if (shape == ColumnShape.Round)
            {
                return "D" + Mm(width);
            }

            return Math.Abs(width - depth) <= Tolerance.Length ? "C" + Mm(width) : "C" + Mm(width) + "x" + Mm(depth);
        }

        /// <summary>Mã mới chưa trùng: mã gốc theo tiết diện, rồi "-2", "-3"…</summary>
        public static string NextCode(IEnumerable<ColumnType> types, string shape, double width, double depth)
        {
            var used = new HashSet<string>((types ?? Enumerable.Empty<ColumnType>()).Select(t => t.Code), StringComparer.OrdinalIgnoreCase);
            string baseCode = BaseCode(shape, width, depth);
            if (!used.Contains(baseCode))
            {
                return baseCode;
            }

            for (int i = 2; ; i++)
            {
                string code = baseCode + "-" + i.ToString(CultureInfo.InvariantCulture);
                if (!used.Contains(code))
                {
                    return code;
                }
            }
        }

        /// <summary>Kiểu mới (Id mới) chép từ <paramref name="source"/> với mã chưa trùng.</summary>
        public static ColumnType Duplicate(IEnumerable<ColumnType> types, ColumnType source)
        {
            ColumnType copy = (source ?? throw new ArgumentNullException(nameof(source))).Clone();
            copy.Id = Guid.NewGuid().ToString("D");
            copy.Code = NextCode(types, copy.Shape, copy.Width, copy.Depth);
            return copy;
        }

        /// <summary>Lỗi của bộ kiểu (rỗng = hợp lệ): thiếu kiểu, mã trống / trùng, cạnh ≤ 0.</summary>
        public static IReadOnlyList<string> Validate(IEnumerable<ColumnType> types)
        {
            var errors = new List<string>();
            List<ColumnType> list = (types ?? Enumerable.Empty<ColumnType>()).ToList();
            if (list.Count == 0)
            {
                errors.Add("Cần ít nhất một kiểu cột.");
            }

            foreach (ColumnType type in list)
            {
                string name = type.Code.Trim().Length == 0 ? "(chưa có mã)" : type.Code.Trim();
                if (type.Code.Trim().Length == 0)
                {
                    errors.Add("Có kiểu cột chưa có mã (vd. C220).");
                }

                if (!(type.Width > 0) || (type.Shape == ColumnShape.Rectangle && !(type.Depth > 0)))
                {
                    errors.Add($"Kiểu {name}: kích thước tiết diện phải > 0.");
                }
            }

            foreach (IGrouping<string, ColumnType> duplicate in list.Where(t => t.Code.Trim().Length > 0)
                .GroupBy(t => t.Code.Trim(), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            {
                errors.Add($"Mã \"{duplicate.Key}\" bị trùng.");
            }

            return errors.Distinct().ToList();
        }

        /// <summary>Kiểu → cột (tiết diện, hatch, bê tông). Giữ vị trí, góc, tầng, cao. Trả về true nếu cột thay đổi.</summary>
        public static bool ApplyTo(ColumnType type, Column column)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            if (column is null)
            {
                throw new ArgumentNullException(nameof(column));
            }

            string before = JsonCodec.Serialize(column);
            column.TypeId = type.Id;
            column.Shape = type.Shape;
            column.Width = type.Width;
            column.Depth = type.Shape == ColumnShape.Round ? type.Width : type.Depth;
            column.Hatch = type.Hatch;
            column.HatchPattern = type.HatchPattern;
            column.Concrete = type.Concrete;
            column.MaterialId = type.MaterialId;
            return !string.Equals(before, JsonCodec.Serialize(column), StringComparison.Ordinal);
        }

        /// <summary>Cột mới từ kiểu tại điểm <paramref name="center"/>, góc <paramref name="rotation"/> (radian).</summary>
        public static Column Create(ColumnType type, Vector2 center, double rotation, string mark)
        {
            var column = new Column
            {
                Id = Guid.NewGuid().ToString("D"),
                Mark = mark ?? string.Empty,
                Rotation = NormalizeAngle(rotation),
            };
            column.Center = center;
            ApplyTo(type, column);
            return column;
        }

        /// <summary>Cao theo tầng: chân = cos tầng, cao = cos sàn trên − cos tầng (≥ 1 mm).</summary>
        public static void ApplyLevel(Column column, string levelId, double baseElevation, double upperSlabElevation)
        {
            if (column is null)
            {
                throw new ArgumentNullException(nameof(column));
            }

            column.LevelId = levelId ?? string.Empty;
            column.BaseElevation = baseElevation;
            if (column.HeightByLevel)
            {
                column.Height = Math.Max(1, upperSlabElevation - baseElevation);
            }
        }

        /// <summary>Góc về khoảng [0, 2π).</summary>
        public static double NormalizeAngle(double angle)
        {
            double twoPi = 2 * Math.PI;
            double a = angle % twoPi;
            if (a < 0)
            {
                a += twoPi;
            }

            return Math.Abs(a - twoPi) < 1e-9 ? 0 : a;
        }

        /// <summary>Góc (độ, 0–359,9) để hiện trên bảng.</summary>
        public static double Degrees(double radians) => Math.Round(NormalizeAngle(radians) * 180 / Math.PI, 1) % 360;

        /// <summary>Bốn góc tiết diện chữ nhật trong toạ độ CỤC BỘ của cột (tâm = gốc, chưa xoay), ngược chiều kim đồng hồ.</summary>
        public static List<Vector2> LocalCorners(Column column)
        {
            double hx = column.Width / 2;
            double hy = (column.Shape == ColumnShape.Round ? column.Width : column.Depth) / 2;
            return new List<Vector2>
            {
                new Vector2(-hx, -hy), new Vector2(hx, -hy), new Vector2(hx, hy), new Vector2(-hx, hy),
            };
        }

        /// <summary>Bốn góc tiết diện chữ nhật trong toạ độ bản vẽ (đã xoay + dời tới tâm).</summary>
        public static List<Vector2> Corners(Column column) =>
            LocalCorners(column).Select(p => Rotate(p, column.Rotation) + column.Center).ToList();

        /// <summary>Diện tích tiết diện (mm²).</summary>
        public static double Area(Column column) =>
            column.Shape == ColumnShape.Round
                ? Math.PI * column.Width * column.Width / 4
                : column.Width * column.Depth;

        /// <summary>Chu vi tiết diện (mm).</summary>
        public static double Perimeter(Column column) =>
            column.Shape == ColumnShape.Round
                ? Math.PI * column.Width
                : 2 * (column.Width + column.Depth);

        /// <summary>Thể tích bê tông (m³) = tiết diện × cao.</summary>
        public static double ConcreteVolume(Column column) => Area(column) * Math.Max(0, column.Height) / 1e9;

        /// <summary>Ván khuôn (m²) = chu vi × cao.</summary>
        public static double FormworkArea(Column column) => Perimeter(column) * Math.Max(0, column.Height) / 1e6;

        /// <summary>
        /// Mọi giao điểm của lưới (trục dọc × trục ngang), tên "1-A" = tên trục dọc + "-" + tên trục ngang; đã xoay theo lưới.
        /// Lưới chỉ có một phương → không có giao điểm.
        /// </summary>
        public static List<GridNode> GridNodes(AxisGrid grid) =>
            GridNodes(PlacedGrid.FromAxisGrid(grid ?? throw new ArgumentNullException(nameof(grid))));

        /// <summary>
        /// Như trên, lưới v2 đã đặt (G1b — từ nút <see cref="LaidOutNode"/>): tên "dọc-ngang" khi nút là giao trục dọc × trục ngang (như v1),
        /// không thì tên nút của lưới. Góc cột (G2b — cột xoay theo trục tại nút) = phương của trục U tại nút; U chọn theo thứ tự: trục ngang (v1, như
        /// trước) → trục cung (lưới quạt: cạnh B theo cung, cạnh H hướng tâm) → trục của nhóm song song xếp trái (vai "ngang" của khối xiên / cánh)
        /// → trục không thuộc nhóm quạt → trục đầu. Thứ tự như v1: theo trục dọc, rồi trục ngang.
        /// </summary>
        public static List<GridNode> GridNodes(PlacedGrid placed)
        {
            if (placed is null)
            {
                throw new ArgumentNullException(nameof(placed));
            }

            GridLayoutResult layout = placed.Layout();
            GridSystem world = placed.World();
            Dictionary<string, (string Family, int Index)> slots = GridObjects.Slots(placed.System);
            var order = placed.System.Axes.Select((a, i) => (a.Id, i)).ToDictionary(x => x.Id, x => x.i, StringComparer.Ordinal);
            var nodes = new List<(int First, int Second, GridNode Node)>();
            foreach (LaidOutNode node in layout.Nodes)
            {
                string? vertical = node.AxisIds.FirstOrDefault(id => slots.TryGetValue(id, out var s) && s.Family == GridObjects.VerticalFamily);
                string? horizontal = node.AxisIds.FirstOrDefault(id => slots.TryGetValue(id, out var s) && s.Family == GridObjects.HorizontalFamily);
                string axisU = horizontal ?? AcrossAxis(world, layout, node);
                string axisV = node.AxisIds.FirstOrDefault(id => id == vertical && id != axisU) ?? node.AxisIds.First(id => id != axisU);
                Vector2 dirU = TangentAt(layout, axisU, node.Point, node.DirectionA);
                Vector2 dirV = TangentAt(layout, axisV, node.Point, node.DirectionB);
                double angle = dirU.Angle;
                LaidOutAxis? across = horizontal is null ? null : layout.Axis(horizontal);
                string name = vertical != null && horizontal != null
                    ? ((layout.Axis(vertical)?.Name ?? string.Empty).Trim() + "-" + (across?.Name ?? string.Empty).Trim()).Trim('-')
                    : node.Name;
                int first = vertical != null && order.TryGetValue(vertical, out int vi) ? vi : node.AxisIds.Select(id => order.TryGetValue(id, out int o) ? o : int.MaxValue).Min();
                int second = horizontal != null && order.TryGetValue(horizontal, out int hi) ? hi : node.AxisIds.Select(id => order.TryGetValue(id, out int o) ? o : int.MaxValue).Max();
                nodes.Add((first, second, new GridNode(node.Point, name, angle, axisU, axisV, dirU, dirV)));
            }

            return nodes.OrderBy(n => n.First).ThenBy(n => n.Second).Select(n => n.Node).ToList();
        }

        /// <summary>
        /// Gắn cột vào nút (G2b): lưu nút + độ lệch tâm (tâm cột − nút, theo phương hai trục) + góc lệch. Điểm hút không phải nút lưới / null → bỏ gắn.
        /// </summary>
        public static void Attach(Column column, GridNode? node)
        {
            if (column is null)
            {
                throw new ArgumentNullException(nameof(column));
            }

            column.Host = node is GridNode n && n.IsGridNode
                ? GridHosts.ForNode(n.AxisU!, n.AxisV!, n.Point, n.DirectionU, n.DirectionV, n.Angle, column.Center, column.Rotation)
                : null;
        }

        /// <summary>Trục U của nút không có trục "ngang" v1 (xem <see cref="GridNodes(PlacedGrid)"/>).</summary>
        private static string AcrossAxis(GridSystem world, GridLayoutResult layout, LaidOutNode node)
        {
            GridGroup? GroupOf(string id) => world.FindGroup(world.FindAxis(id)?.Group);
            return node.AxisIds.FirstOrDefault(id => layout.Axis(id)?.Curve.IsArc == true)
                ?? node.AxisIds.FirstOrDefault(id => GroupOf(id) is GridGroup g && g.Kind == GridGroupKind.Parallel && !g.StacksRight)
                ?? node.AxisIds.FirstOrDefault(id => GroupOf(id)?.Kind != GridGroupKind.Radial)
                ?? node.Ref.A;
        }

        private static Vector2 TangentAt(GridLayoutResult layout, string axisId, Vector2 point, Vector2 fallback)
        {
            LaidOutAxis? axis = layout.Axis(axisId);
            return axis is null ? fallback : axis.Curve.TangentAt(axis.Curve.ClosestParameter(point));
        }

        /// <summary>Giao điểm gần <paramref name="point"/> nhất trong bán kính <paramref name="radius"/>; không có → null.</summary>
        public static GridNode? Nearest(IEnumerable<GridNode> nodes, Vector2 point, double radius)
        {
            GridNode? best = null;
            double bestDistance = double.MaxValue;
            foreach (GridNode node in nodes ?? Enumerable.Empty<GridNode>())
            {
                double d = node.Point.DistanceTo(point);
                if (d <= radius && d < bestDistance)
                {
                    best = node;
                    bestDistance = d;
                }
            }

            return best;
        }

        /// <summary>Giao điểm nằm trong khung chữ nhật (hai góc bất kỳ, theo trục X / Y bản vẽ), bỏ điểm trùng nhau.</summary>
        public static List<GridNode> InWindow(IEnumerable<GridNode> nodes, Vector2 corner1, Vector2 corner2)
        {
            double minX = Math.Min(corner1.X, corner2.X) - Tolerance.Length;
            double maxX = Math.Max(corner1.X, corner2.X) + Tolerance.Length;
            double minY = Math.Min(corner1.Y, corner2.Y) - Tolerance.Length;
            double maxY = Math.Max(corner1.Y, corner2.Y) + Tolerance.Length;
            var result = new List<GridNode>();
            foreach (GridNode node in nodes ?? Enumerable.Empty<GridNode>())
            {
                Vector2 p = node.Point;
                if (p.X >= minX && p.X <= maxX && p.Y >= minY && p.Y <= maxY && result.All(r => r.Point.DistanceTo(p) > SamePlace))
                {
                    result.Add(node);
                }
            }

            return result;
        }

        /// <summary>Đã có cột tại điểm này chưa (tâm cách ≤ <see cref="SamePlace"/>).</summary>
        public static bool Occupied(IEnumerable<Vector2> centers, Vector2 point) =>
            (centers ?? Enumerable.Empty<Vector2>()).Any(c => c.DistanceTo(point) <= SamePlace);

        /// <summary>Kiểu khớp tiết diện của một cột chưa có kiểu; không có → null.</summary>
        public static ColumnType? Match(IEnumerable<ColumnType> types, Column column) =>
            types?.FirstOrDefault(t => t.Shape == column.Shape
                && Math.Abs(t.Width - column.Width) <= Tolerance.Length
                && (t.Shape == ColumnShape.Round || Math.Abs(t.Depth - column.Depth) <= Tolerance.Length));

        public static Vector2 Rotate(Vector2 v, double angle)
        {
            if (Math.Abs(angle) < 1e-12)
            {
                return v;
            }

            double c = Math.Cos(angle);
            double s = Math.Sin(angle);
            return new Vector2((v.X * c) - (v.Y * s), (v.X * s) + (v.Y * c));
        }

        private static ColumnType Make(string shape, double width, double depth, string description) => new ColumnType
        {
            Id = DefaultIdPrefix + BaseCode(shape, width, depth).ToLowerInvariant(),
            Code = BaseCode(shape, width, depth),
            Description = description,
            Shape = shape,
            Width = width,
            Depth = depth,
            Hatch = true,
            HatchPattern = "SOLID",
            Concrete = "B20",
            MaterialId = ConstructionMaterials.Concrete,
        };

        private static string Mm(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    /// <summary>Lưu cột / bộ kiểu cột (rule data-schema: khai báo một chỗ).</summary>
    public static class ColumnStorage
    {
        public const string DataType = "tpa.column";

        public static readonly EnvelopeSerializer<Column> Serializer = new EnvelopeSerializer<Column>(DataType, 1);

        public static bool IsColumn(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }

    public static class ColumnTypeStorage
    {
        public const string DataType = "tpa.columntypes";

        public const string Key = "TPA_COLUMNTYPES";

        public static readonly EnvelopeSerializer<ColumnTypeSet> Serializer = new EnvelopeSerializer<ColumnTypeSet>(DataType, 1);
    }
}
