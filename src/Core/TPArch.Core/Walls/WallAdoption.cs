using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Một block cửa chưa có dữ liệu BIM (đối tác chèn thêm / dán từ file khác — ADR-0011 I8b) đã đọc ra: tâm ô cửa, hướng bản lề → mép kia,
    /// hướng phía cửa mở, rộng / cao / cao độ (nếu đọc được), thông số mẫu để tạo lỗ mở.
    /// </summary>
    public sealed class AdoptedDoor
    {
        public AdoptedDoor(Vector2 center, Vector2 xAxis, Vector2 yAxis, OpeningTemplate template)
        {
            Center = center;
            XAxis = xAxis;
            YAxis = yAxis;
            Template = template ?? throw new ArgumentNullException(nameof(template));
        }

        /// <summary>Giữa ô cửa (trên tim tường hoặc trên mặt tường — chiếu lên tường khi đặt).</summary>
        public Vector2 Center { get; }

        /// <summary>Hướng từ mép phía bản lề sang mép kia.</summary>
        public Vector2 XAxis { get; }

        /// <summary>Hướng ra phía cửa mở.</summary>
        public Vector2 YAxis { get; }

        public OpeningTemplate Template { get; }

        /// <summary>Kiểu cửa (từ MA_KIEU / chữ tên ánh xạ); null = theo mẫu.</summary>
        public DoorType? Type { get; set; }

        public double? Width { get; set; }

        public double? Height { get; set; }

        public double? Sill { get; set; }

        public List<string> Notes { get; } = new List<string>();
    }

    /// <summary>
    /// Nhận nuôi block cửa (ADR-0011 I8b, spec interop "Ghi chú I8b"): block cửa của tool <c>TPA_CUA_…</c> (thuộc tính MA_KIEU / RONG / CAO / CAO_DO,
    /// đặt tại neo) hoặc block của model thư viện / kiểu cửa (block thường hay block động — quy ước gốc = mép bản lề trên mặt tường phía mở) →
    /// lỗ mở trên tường gần nhất. Thuần — test <c>WallAdoptionTests</c>.
    /// </summary>
    public static class DoorAdoption
    {
        /// <summary>Sai số (mm) khi tìm tường chứa tâm cửa (ngoài nửa bề dày tường).</summary>
        public const double WallTolerance = 50;

        /// <summary>
        /// Đọc block chưa có dữ liệu thành cửa nhận nuôi. Block không phải cửa (không phải <c>TPA_CUA_…</c>, không là block của model / kiểu cửa) →
        /// null. <paramref name="fallback"/> = thông số cửa đang chọn (block <c>TPA_CUA_…</c> không có kiểu).
        /// </summary>
        public static AdoptedDoor? Read(BimFingerprint block, IReadOnlyList<DoorType>? types, IReadOnlyList<DoorModel>? models, OpeningTemplate fallback)
        {
            if (block is null)
            {
                throw new ArgumentNullException(nameof(block));
            }

            List<DoorType> typeList = (types ?? Array.Empty<DoorType>()).ToList();
            double sx = block.ScaleX < 0 ? -1 : 1;
            double sy = block.ScaleY < 0 ? -1 : 1;
            Vector2 x = new Vector2(Math.Cos(block.Rotation), Math.Sin(block.Rotation)) * sx;
            Vector2 y = new Vector2(-Math.Sin(block.Rotation), Math.Cos(block.Rotation)) * sy;
            var origin = new Vector2(block.X, block.Y);

            if (block.Block.StartsWith(OpeningObjects.BlockPrefix, StringComparison.OrdinalIgnoreCase))
            {
                // Block cửa của tool (dán từ file khác): đặt tại neo; hình đã gồm bản lề / hướng mở → coi như bản lề đầu, mở trái theo block.
                DoorType? type = Code(typeList, Attribute(block, OpeningAttributeTags.TypeCode));
                var door = new AdoptedDoor(origin, x, y, type != null ? DoorTypeRules.ToTemplate(type) : (fallback ?? new OpeningTemplate()).Clone())
                {
                    Type = type,
                    Width = Number(block, OpeningAttributeTags.Width),
                    Height = Number(block, OpeningAttributeTags.Height),
                    Sill = Number(block, OpeningAttributeTags.Sill),
                };
                door.Notes.Add("Block cửa của tool dán từ file khác — bản lề / hướng mở lấy theo hướng block, kiểm tra lại.");
                return door;
            }

            DoorModel? model = (models ?? Array.Empty<DoorModel>())
                .FirstOrDefault(m => m.Style.HasBlock && SameName(m.Style.BlockName, block.Block));
            DoorType? owner = model is null ? typeList.FirstOrDefault(t => t.Style != null && t.Style.HasBlock && SameName(t.Style.BlockName, block.Block)) : null;
            if (model is null && owner is null)
            {
                return null;
            }

            OpeningTemplate template = model != null ? model.ToTemplate() : DoorTypeRules.ToTemplate(owner!);
            OpeningStyle style = template.Style ?? new OpeningStyle();
            DoorBlockMap map = style.Dynamic ?? new DoorBlockMap();

            // Rộng: tham số động (block động) hoặc bề rộng gốc × tỷ lệ (block thường co giãn đều).
            double width = style.IsDynamic && map.WidthParam.Length > 0 && DynamicNumber(block, map.WidthParam) is double w && w > 0
                ? w
                : style.BlockBaseWidth * Math.Abs(block.ScaleX);

            // Tham số lật của block động đang bật → hình đã lật bên trong block.
            if (style.IsDynamic && Flipped(DynamicText(block, map.HingeParam)))
            {
                origin += x * width;
                x = x * -1;
            }

            if (style.IsDynamic && Flipped(DynamicText(block, map.SwingParam)))
            {
                y = y * -1;
            }

            var adopted = new AdoptedDoor(origin + (x * (width / 2)), x, y, template)
            {
                Type = owner,
                Width = width > 0 ? width : (double?)null,
            };

            if (style.IsDynamic)
            {
                if (map.NameAttribute.Length > 0 && Code(typeList, Attribute(block, map.NameAttribute)) is DoorType named)
                {
                    adopted.Type = named;
                }

                if (map.SizeAttribute.Length > 0 && AttributeValues.TryParseSize(Attribute(block, map.SizeAttribute), out double _, out double height))
                {
                    adopted.Height = height;
                }
            }

            return adopted;
        }

        /// <summary>Tường chứa tâm cửa (gần nhất, trong nửa bề dày + <see cref="WallTolerance"/>); null nếu không có.</summary>
        public static int? FindWall(IReadOnlyList<Wall> walls, Vector2 center)
        {
            int? best = null;
            double bestDistance = double.MaxValue;
            for (int i = 0; i < (walls?.Count ?? 0); i++)
            {
                Wall wall = walls![i];
                List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
                if (path.Count < 2)
                {
                    continue;
                }

                var frame = new WallPathFrame(path, wall.Closed);
                double station = frame.Project(center, out _);
                if (!frame.Locate(station, out int segment, out double t))
                {
                    continue;
                }

                double distance = center.DistanceTo(frame.PointAt(segment, t, wall.CenterOffset));
                if (distance <= (wall.Thickness / 2) + WallTolerance && distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }

            return best;
        }

        /// <summary>
        /// Thêm lỗ mở cho cửa nhận nuôi vào <paramref name="wall"/>: bản lề / hướng mở theo hướng block so với chiều vẽ tường, kiểu / rộng / cao / cao
        /// độ đọc được đè lên mẫu; kiểm tra vừa chỗ như bản COPY (<see cref="OpeningSync.AddCopy"/>). Thành công → lỗ mở mới là phần tử cuối.
        /// </summary>
        public static OpeningSyncResult Add(Wall wall, AdoptedDoor door)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (door is null)
            {
                throw new ArgumentNullException(nameof(door));
            }

            var frame = new WallPathFrame(Polyline2.RemoveDuplicates(wall.Points, wall.Closed), wall.Closed);
            double station = frame.Project(door.Center, out _);
            frame.Locate(station, out int segment, out _);
            string hinge = door.XAxis.Dot(frame.Direction(segment)) >= 0 ? OpeningHinge.Start : OpeningHinge.End;
            string swing = door.YAxis.Dot(frame.Normal(segment)) >= 0 ? OpeningSwing.Left : OpeningSwing.Right;

            WallOpening opening = door.Template.CreateOpening(station, hinge, swing);
            if (door.Type != null)
            {
                DoorTypeRules.ApplyTo(door.Type, opening, station);
            }

            if (door.Width is double width && width > 0)
            {
                opening.Width = width;
            }

            if (door.Height is double height && height > 0)
            {
                opening.Height = height;
            }

            if (door.Sill is double sill && sill >= 0)
            {
                opening.SillHeight = sill;
            }

            OpeningSyncResult result = OpeningSync.AddCopy(wall, opening, door.Center);
            result.Notes.AddRange(door.Notes);
            return result;
        }

        private static DoorType? Code(List<DoorType> types, string? code) =>
            string.IsNullOrWhiteSpace(code) ? null : types.FirstOrDefault(t => string.Equals(t.Code?.Trim(), code!.Trim(), StringComparison.OrdinalIgnoreCase));

        private static string? Attribute(BimFingerprint block, string tag) =>
            block.Attributes.FirstOrDefault(a => DynamicDoors.Is(a.Key, tag)).Value;

        private static double? Number(BimFingerprint block, string tag) =>
            AttributeValues.TryParseNumber(Attribute(block, tag), out double value) ? value : (double?)null;

        private static string? DynamicText(BimFingerprint block, string name) =>
            string.IsNullOrEmpty(name) ? null : block.Dynamic.FirstOrDefault(d => DynamicDoors.Is(d.Key, name)).Value;

        private static double? DynamicNumber(BimFingerprint block, string name) =>
            AttributeValues.TryParseNumber(DynamicText(block, name), out double value) ? value : (double?)null;

        private static bool Flipped(string? value)
        {
            string text = (value ?? string.Empty).Trim();
            return text.Length > 0 && text != "0" && !text.Equals("Not Flipped", StringComparison.OrdinalIgnoreCase)
                && !text.Equals("False", StringComparison.OrdinalIgnoreCase);
        }

        private static bool SameName(string? a, string? b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Nhận nuôi nét CAD thường trên layer tường (ADR-0011 I8b): line / polyline thẳng → tường theo kiểu tường đang chọn (nét = đường vẽ).</summary>
    public static class WallLineAdoption
    {
        /// <summary>Tường mới từ đường chở trong vân tay (<see cref="CurvePath"/>); đường hỏng → <see cref="ArgumentException"/>.</summary>
        public static Wall Create(BimFingerprint line, WallTemplate template, Settings.ProjectSettings settings)
        {
            if (!CurvePath.TryRead(line, out List<Vector2> points, out bool closed))
            {
                throw new ArgumentException("Nét không đọc được đường (cần line / polyline thẳng ít nhất 2 điểm).");
            }

            return (template ?? throw new ArgumentNullException(nameof(template))).CreateWall(points, closed, settings);
        }
    }
}
