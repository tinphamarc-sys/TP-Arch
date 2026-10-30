using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Bim3d
{
    /// <summary>Hạng mục hiển thị / lọc trong cửa sổ 3D (chặng M3) — tên ngắn tiếng Việt cho bảng lọc.</summary>
    public static class BimCategories
    {
        public const string Wall = "wall";
        public const string Finish = "finish";
        public const string Door = "door";
        public const string Window = "window";
        public const string Opening = "opening";
        public const string Column = "column";
        public const string Beam = "beam";
        public const string Slab = "slab";
        public const string Floor = "floor";
        public const string Ceiling = "ceiling";
        public const string Furniture = "furniture";

        /// <summary>Thứ tự trong bảng lọc: kiến trúc → kết cấu → hoàn thiện → nội thất.</summary>
        public static readonly IReadOnlyList<string> All = new[]
        {
            Wall, Door, Window, Opening, Column, Beam, Slab, Finish, Floor, Ceiling, Furniture,
        };

        /// <summary>Hạng mục tắt sẵn khi mở cửa sổ 3D (trần che mất nội thất khi nhìn từ trên).</summary>
        public static readonly IReadOnlyList<string> HiddenByDefault = new[] { Ceiling };

        public static string Label(string category)
        {
            switch (category)
            {
                case Wall:
                    return "Tường";
                case Finish:
                    return "Lớp trát / hoàn thiện tường";
                case Door:
                    return "Cửa đi";
                case Window:
                    return "Cửa sổ";
                case Opening:
                    return "Lỗ mở";
                case Column:
                    return "Cột";
                case Beam:
                    return "Dầm";
                case Slab:
                    return "Sàn kết cấu";
                case Floor:
                    return "Sàn hoàn thiện";
                case Ceiling:
                    return "Trần";
                case Furniture:
                    return "Nội thất";
                default:
                    return category;
            }
        }

        /// <summary>Bộ môn (lọc va chạm sau này): kiến trúc / kết cấu / nội thất.</summary>
        public static string Discipline(string category)
        {
            switch (category)
            {
                case Column:
                case Beam:
                case Slab:
                    return "Kết cấu";
                case Floor:
                case Ceiling:
                case Furniture:
                    return "Nội thất";
                default:
                    return "Kiến trúc";
            }
        }
    }

    /// <summary>Loại đối tượng BIM (khóa của bộ sửa <c>ElementEditors</c>, chặng M4).</summary>
    public static class BimKinds3d
    {
        public const string Wall = "wall";
        public const string Opening = "opening";
        public const string Column = "column";
        public const string Beam = "beam";
        public const string Slab = "slab";
        public const string Room = "room";
        public const string Furniture = "furniture";
    }

    /// <summary>Một lựa chọn trong ô chọn của bảng thông số (vd. kiểu tường T220).</summary>
    public sealed class BimChoice
    {
        public BimChoice(string id, string label)
        {
            Id = id ?? string.Empty;
            Label = label ?? string.Empty;
        }

        public string Id { get; }

        public string Label { get; }
    }

    /// <summary>Một dòng của bảng thông số kiểu Revit (chặng M4).</summary>
    public sealed class BimProperty
    {
        public const string TextKind = "text";
        public const string NumberKind = "number";
        public const string ChoiceKind = "choice";

        public BimProperty(string group, string key, string label, string value, bool editable = false, string kind = TextKind,
            IEnumerable<BimChoice>? choices = null)
        {
            Group = group ?? string.Empty;
            Key = key ?? string.Empty;
            Label = label ?? string.Empty;
            Value = value ?? string.Empty;
            Editable = editable && !string.IsNullOrEmpty(key);
            Kind = kind ?? TextKind;
            Choices = choices?.ToList() ?? new List<BimChoice>();
        }

        public string Group { get; }

        /// <summary>Khóa gửi về bộ sửa (<see cref="BimEditKeys"/>); rỗng = chỉ xem.</summary>
        public string Key { get; }

        public string Label { get; }

        /// <summary>Giá trị hiện (số: mm, không đơn vị; lựa chọn: id).</summary>
        public string Value { get; }

        public bool Editable { get; }

        public string Kind { get; }

        public List<BimChoice> Choices { get; }
    }

    /// <summary>Khóa thông số sửa được từ 3D.</summary>
    public static class BimEditKeys
    {
        public const string Type = "type";
        public const string Height = "height";
        public const string TopElevation = "topElevation";
        public const string Name = "name";
        public const string Number = "number";
        public const string FloorFinish = "floorFinish";
        public const string WallFinish = "wallFinish";
        public const string CeilingFinish = "ceilingFinish";
        public const string CeilingHeight = "ceilingHeight";
        public const string FloorOffset = "floorOffset";
        public const string Width = "width";
        public const string Depth = "depth";
        public const string Length = "length";
    }

    /// <summary>
    /// Khung đặt của đối tượng: mô hình 3D ghép các tầng theo lưới (mỗi mặt bằng tầng là một chỗ đặt lưới riêng), nên toạ độ 3D = toạ độ LƯỚI.
    /// Dời trong 3D → đổi về toạ độ thật bằng góc của chỗ đặt (<see cref="ToWorldVector"/>).
    /// </summary>
    public sealed class BimFrame
    {
        public static readonly BimFrame Identity = new BimFrame(0, 0, 0);

        public BimFrame(double originX, double originY, double angle)
        {
            OriginX = originX;
            OriginY = originY;
            Angle = angle;
        }

        public double OriginX { get; }

        public double OriginY { get; }

        public double Angle { get; }

        public Vector2 ToLocal(Vector2 world)
        {
            Vector2 d = world - new Vector2(OriginX, OriginY);
            double c = Math.Cos(-Angle);
            double s = Math.Sin(-Angle);
            return new Vector2((d.X * c) - (d.Y * s), (d.X * s) + (d.Y * c));
        }

        public Vector2 ToWorld(Vector2 local) => new Vector2(OriginX, OriginY) + ToWorldVector(local);

        public Vector2 ToWorldVector(Vector2 local)
        {
            double c = Math.Cos(Angle);
            double s = Math.Sin(Angle);
            return new Vector2((local.X * c) - (local.Y * s), (local.X * s) + (local.Y * c));
        }
    }

    /// <summary>Một đối tượng trong mô hình 3D: hình + thông tin BIM + cách kéo dời (chặng M1 → M5).</summary>
    public sealed class BimElement
    {
        /// <summary>Handle block trong DWG — chọn trong 3D = chọn block này trong CAD (lớp trát chọn tường, sàn / trần hoàn thiện chọn phòng).</summary>
        public long Handle { get; set; }

        public string Id { get; set; } = string.Empty;

        /// <summary><see cref="BimKinds3d"/>.</summary>
        public string Kind { get; set; } = string.Empty;

        /// <summary><see cref="BimCategories"/>.</summary>
        public string Category { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string TypeId { get; set; } = string.Empty;

        public string TypeCode { get; set; } = string.Empty;

        public string LevelId { get; set; } = string.Empty;

        public string LevelName { get; set; } = string.Empty;

        public List<string> RoomIds { get; } = new List<string>();

        public string MaterialName { get; set; } = string.Empty;

        /// <summary>Màu ARGB.</summary>
        public uint Color { get; set; } = 0xFFE6E2DA;

        /// <summary>0 = đục … 1 = trong suốt.</summary>
        public double Transparency { get; set; }

        public Mesh3 Mesh { get; set; } = new Mesh3();

        public List<BimProperty> Properties { get; } = new List<BimProperty>();

        public BimFrame Frame { get; set; } = BimFrame.Identity;

        /// <summary>Điểm đặt tay nắm kéo (toạ độ 3D = toạ độ lưới).</summary>
        public Point3 Anchor { get; set; }

        /// <summary>Kéo ngang được (MOVE trong CAD).</summary>
        public bool CanMove { get; set; }

        /// <summary>Kéo chỉ dọc một phương (cửa trượt dọc tường) — phương trong toạ độ lưới; null = tự do.</summary>
        public Vector2? SlideDirection { get; set; }

        /// <summary>Khóa thông số tay nắm đứng kéo (cao tường / cột, cao độ đỉnh sàn); rỗng = không kéo đứng.</summary>
        public string HeightKey { get; set; } = string.Empty;

        /// <summary>Giá trị hiện của thông số tay nắm đứng và cao độ đáy của nó (cao độ tay nắm = đáy + giá trị, hoặc = giá trị nếu là cao độ).</summary>
        public double HeightValue { get; set; }

        public double HeightBase { get; set; }

        public Box3 Bounds { get; set; } = Box3.Empty;

        public string Label => Name.Length > 0 ? Name : BimCategories.Label(Category);
    }

    public sealed class BimLevel
    {
        public BimLevel(string id, string name, double elevation)
        {
            Id = id ?? string.Empty;
            Name = name ?? string.Empty;
            Elevation = elevation;
        }

        public string Id { get; }

        public string Name { get; }

        public double Elevation { get; }
    }

    /// <summary>Một trục lưới vẽ trong 3D (đường gấp khúc ở cao độ tầng thấp nhất) + chỗ ghi tên.</summary>
    public sealed class BimGridLine
    {
        public BimGridLine(string name, IReadOnlyList<Point3> points, IReadOnlyList<Point3> labels)
        {
            Name = name ?? string.Empty;
            Points = points?.ToList() ?? new List<Point3>();
            Labels = labels?.ToList() ?? new List<Point3>();
        }

        public string Name { get; }

        public List<Point3> Points { get; }

        public List<Point3> Labels { get; }
    }

    /// <summary>Phòng (cho lọc theo phòng + hộp cắt theo phòng).</summary>
    public sealed class BimRoom
    {
        public long Handle { get; set; }

        public string Id { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string LevelId { get; set; } = string.Empty;

        public List<Vector2> Polygon { get; } = new List<Vector2>();

        public double Floor { get; set; }

        public double Ceiling { get; set; }

        public string Label => Name;
    }

    /// <summary>Vùng trích đoạn (hộp cắt theo trích đoạn).</summary>
    public sealed class BimRegion
    {
        public string Name { get; set; } = string.Empty;

        public string LevelId { get; set; } = string.Empty;

        public List<Vector2> Corners { get; } = new List<Vector2>();
    }

    /// <summary>Mô hình 3D dựng từ dữ liệu BIM của bản vẽ (không lưu — dựng lại mỗi khi bản vẽ đổi).</summary>
    public sealed class BimScene
    {
        public List<BimElement> Elements { get; } = new List<BimElement>();

        public List<BimLevel> Levels { get; } = new List<BimLevel>();

        public List<BimGridLine> GridLines { get; } = new List<BimGridLine>();

        /// <summary>Nút lưới (hút khi kéo dời).</summary>
        public List<Vector2> GridNodes { get; } = new List<Vector2>();

        /// <summary>Đoạn trục (hút vào trục khi kéo dời).</summary>
        public List<Segment2> GridSegments { get; } = new List<Segment2>();

        public List<BimRoom> Rooms { get; } = new List<BimRoom>();

        public List<BimRegion> Regions { get; } = new List<BimRegion>();

        public List<string> Warnings { get; } = new List<string>();

        public Box3 Bounds()
        {
            Box3 box = Box3.Empty;
            foreach (BimElement element in Elements)
            {
                box = box.Union(element.Bounds);
            }

            return box;
        }

        public IEnumerable<BimElement> ByHandle(long handle) => Elements.Where(e => e.Handle == handle);
    }
}
