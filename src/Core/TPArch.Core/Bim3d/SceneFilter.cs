using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Bim3d
{
    /// <summary>
    /// Bộ lọc của cửa sổ 3D (chặng M3): tắt hạng mục, chỉ hiện các tầng chọn, tách riêng một phòng, ẩn kiểu, ẩn / tách riêng đối tượng chọn.
    /// Thuần, lưu được trong góc nhìn (<see cref="Bim3dView"/>). Test <c>SceneFilterTests</c>.
    /// </summary>
    [DataContract]
    public sealed class SceneFilter
    {
        public SceneFilter()
        {
            SetDefaults();
        }

        [DataMember(Name = "hiddenCategories", Order = 1)]
        public List<string> HiddenCategories { get; set; } = null!;

        /// <summary>Tầng được hiện; rỗng = mọi tầng.</summary>
        [DataMember(Name = "levels", Order = 2)]
        public List<string> Levels { get; set; } = null!;

        /// <summary>Tách riêng một phòng (mã phòng); rỗng = không.</summary>
        [DataMember(Name = "roomId", Order = 3)]
        public string RoomId { get; set; } = null!;

        [DataMember(Name = "hiddenTypes", Order = 4)]
        public List<string> HiddenTypes { get; set; } = null!;

        /// <summary>Ẩn tạm theo handle.</summary>
        [DataMember(Name = "hidden", Order = 5)]
        public List<long> Hidden { get; set; } = null!;

        /// <summary>Tách riêng theo handle; rỗng = không.</summary>
        [DataMember(Name = "isolated", Order = 6)]
        public List<long> Isolated { get; set; } = null!;

        public static SceneFilter Default()
        {
            var filter = new SceneFilter();
            filter.HiddenCategories.AddRange(BimCategories.HiddenByDefault);
            return filter;
        }

        public bool IsVisible(BimElement element)
        {
            if (element is null)
            {
                return false;
            }

            if (Isolated.Count > 0)
            {
                return Isolated.Contains(element.Handle);
            }

            if (Hidden.Contains(element.Handle) || HiddenCategories.Contains(element.Category, StringComparer.Ordinal))
            {
                return false;
            }

            if (Levels.Count > 0 && !Levels.Contains(element.LevelId, StringComparer.Ordinal))
            {
                return false;
            }

            if (RoomId.Length > 0 && !element.RoomIds.Contains(RoomId, StringComparer.Ordinal))
            {
                return false;
            }

            return element.TypeCode.Length == 0 || !HiddenTypes.Contains(element.Category + ":" + element.TypeCode, StringComparer.Ordinal);
        }

        /// <summary>Khóa kiểu trong <see cref="HiddenTypes"/> (hạng mục + mã kiểu, vd. "wall:T220").</summary>
        public static string TypeKey(BimElement element) => element.Category + ":" + element.TypeCode;

        public SceneFilter Clone() => JsonCodec.Deserialize<SceneFilter>(JsonCodec.Serialize(this));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            HiddenCategories ??= new List<string>();
            Levels ??= new List<string>();
            RoomId ??= string.Empty;
            HiddenTypes ??= new List<string>();
            Hidden ??= new List<long>();
            Isolated ??= new List<long>();
        }

        private void SetDefaults()
        {
            HiddenCategories = new List<string>();
            Levels = new List<string>();
            RoomId = string.Empty;
            HiddenTypes = new List<string>();
            Hidden = new List<long>();
            Isolated = new List<long>();
        }
    }

    /// <summary>
    /// Hộp cắt 3D (như Section Box của Revit): chỉ giữ phần hình trong hộp — cắt từng tam giác theo 6 mặt phẳng. Tạo nhanh theo tầng, phòng,
    /// vùng trích đoạn. Thuần, test <c>SectionBoxTests</c>.
    /// </summary>
    [DataContract]
    public sealed class SectionBox
    {
        [DataMember(Name = "enabled", Order = 1)]
        public bool Enabled { get; set; }

        [DataMember(Name = "minX", Order = 2)]
        public double MinX { get; set; }

        [DataMember(Name = "minY", Order = 3)]
        public double MinY { get; set; }

        [DataMember(Name = "minZ", Order = 4)]
        public double MinZ { get; set; }

        [DataMember(Name = "maxX", Order = 5)]
        public double MaxX { get; set; }

        [DataMember(Name = "maxY", Order = 6)]
        public double MaxY { get; set; }

        [DataMember(Name = "maxZ", Order = 7)]
        public double MaxZ { get; set; }

        public Box3 Box => new Box3(new Point3(MinX, MinY, MinZ), new Point3(MaxX, MaxY, MaxZ));

        public static SectionBox FromBox(Box3 box) => new SectionBox
        {
            Enabled = true,
            MinX = box.Min.X,
            MinY = box.Min.Y,
            MinZ = box.Min.Z,
            MaxX = box.Max.X,
            MaxY = box.Max.Y,
            MaxZ = box.Max.Z,
        };

        /// <summary>Hộp quanh một tầng: từ cao độ tầng tới tầng trên (hoặc +3,6 m), mặt bằng theo mô hình.</summary>
        public static SectionBox ForLevel(BimScene scene, string levelId)
        {
            List<BimLevel> levels = scene.Levels.OrderBy(l => l.Elevation).ToList();
            int index = levels.FindIndex(l => l.Id == levelId);
            Box3 all = scene.Bounds();
            if (index < 0 || all.IsEmpty)
            {
                return FromBox(all);
            }

            double bottom = levels[index].Elevation - 50;
            double top = index + 1 < levels.Count ? levels[index + 1].Elevation - 1 : levels[index].Elevation + 3600;
            return FromBox(new Box3(new Point3(all.Min.X - 500, all.Min.Y - 500, bottom), new Point3(all.Max.X + 500, all.Max.Y + 500, top)));
        }

        /// <summary>Hộp quanh một phòng (tường bao + trần).</summary>
        public static SectionBox ForRoom(BimRoom room)
        {
            Box3 box = Box3.Empty;
            foreach (Vector2 p in room.Polygon)
            {
                box = box.Include(new Point3(p, room.Floor - 100)).Include(new Point3(p, room.Ceiling + 100));
            }

            return FromBox(box.Grow(400));
        }

        /// <summary>Hộp theo vùng trích đoạn (đa giác 4 góc) trong khoảng cao một tầng.</summary>
        public static SectionBox ForRegion(BimRegion region, BimScene scene)
        {
            Box3 all = scene.Bounds();
            BimLevel? level = scene.Levels.FirstOrDefault(l => l.Id == region.LevelId);
            List<BimLevel> sorted = scene.Levels.OrderBy(l => l.Elevation).ToList();
            double bottom = level?.Elevation - 50 ?? all.Min.Z;
            int index = level is null ? -1 : sorted.IndexOf(level);
            double top = index >= 0 && index + 1 < sorted.Count ? sorted[index + 1].Elevation - 1 : level != null ? level.Elevation + 3600 : all.Max.Z;
            Box3 box = Box3.Empty;
            foreach (Vector2 p in region.Corners)
            {
                box = box.Include(new Point3(p, bottom)).Include(new Point3(p, top));
            }

            return FromBox(box);
        }

        /// <summary>Phần lưới trong hộp (cắt tam giác theo 6 mặt phẳng); hộp tắt → trả nguyên lưới.</summary>
        public Mesh3 Clip(Mesh3 mesh)
        {
            if (!Enabled || mesh is null)
            {
                return mesh ?? new Mesh3();
            }

            Box3 box = Box;
            Box3 bounds = mesh.Bounds();
            if (!bounds.Intersects(box))
            {
                return new Mesh3();
            }

            if (box.Contains(bounds.Min) && box.Contains(bounds.Max))
            {
                return mesh;
            }

            var planes = new (Point3 Normal, double Offset)[]
            {
                (new Point3(1, 0, 0), box.Min.X), (new Point3(-1, 0, 0), -box.Max.X),
                (new Point3(0, 1, 0), box.Min.Y), (new Point3(0, -1, 0), -box.Max.Y),
                (new Point3(0, 0, 1), box.Min.Z), (new Point3(0, 0, -1), -box.Max.Z),
            };
            var result = new Mesh3();
            for (int i = 0; i + 2 < mesh.Indices.Count; i += 3)
            {
                var polygon = new List<Point3> { mesh.Positions[mesh.Indices[i]], mesh.Positions[mesh.Indices[i + 1]], mesh.Positions[mesh.Indices[i + 2]] };
                Point3 normal = mesh.Normals[mesh.Indices[i]];
                foreach ((Point3 n, double d) in planes)
                {
                    polygon = ClipPlane(polygon, n, d);
                    if (polygon.Count < 3)
                    {
                        break;
                    }
                }

                for (int k = 1; k + 1 < polygon.Count; k++)
                {
                    result.AddTriangle(polygon[0], polygon[k], polygon[k + 1], normal);
                }
            }

            return result;
        }

        /// <summary>Giữ phần n·p ≥ d (Sutherland–Hodgman).</summary>
        private static List<Point3> ClipPlane(List<Point3> polygon, Point3 n, double d)
        {
            var output = new List<Point3>();
            for (int i = 0; i < polygon.Count; i++)
            {
                Point3 p = polygon[i];
                Point3 q = polygon[(i + 1) % polygon.Count];
                double fp = n.Dot(p) - d;
                double fq = n.Dot(q) - d;
                if (fp >= 0)
                {
                    output.Add(p);
                }

                if ((fp >= 0) != (fq >= 0))
                {
                    output.Add(Point3.Lerp(p, q, fp / (fp - fq)));
                }
            }

            return output;
        }

        public SectionBox Clone() => (SectionBox)MemberwiseClone();
    }

    /// <summary>Camera của một góc nhìn 3D (toạ độ lưới, mm).</summary>
    [DataContract]
    public sealed class Bim3dCamera
    {
        [DataMember(Name = "targetX", Order = 1)]
        public double TargetX { get; set; }

        [DataMember(Name = "targetY", Order = 2)]
        public double TargetY { get; set; }

        [DataMember(Name = "targetZ", Order = 3)]
        public double TargetZ { get; set; }

        [DataMember(Name = "distance", Order = 4)]
        public double Distance { get; set; } = 20000;

        /// <summary>Góc phương vị (radian, quanh Z).</summary>
        [DataMember(Name = "yaw", Order = 5)]
        public double Yaw { get; set; } = -Math.PI / 4;

        /// <summary>Góc ngẩng (radian, 0 = ngang, π/2 = nhìn từ trên).</summary>
        [DataMember(Name = "pitch", Order = 6)]
        public double Pitch { get; set; } = Math.PI / 6;

        [DataMember(Name = "orthographic", Order = 7)]
        public bool Orthographic { get; set; }

        public Point3 Target => new Point3(TargetX, TargetY, TargetZ);

        /// <summary>Vị trí mắt nhìn.</summary>
        public Point3 Eye => Target + (Direction * -Distance);

        /// <summary>Hướng nhìn (đơn vị, từ mắt về đích).</summary>
        public Point3 Direction => new Point3(-Math.Cos(Pitch) * Math.Cos(Yaw), -Math.Cos(Pitch) * Math.Sin(Yaw), -Math.Sin(Pitch));

        public Bim3dCamera Clone() => (Bim3dCamera)MemberwiseClone();

        /// <summary>Camera nhìn vừa hộp từ phương (yaw, pitch) với góc mở <paramref name="fieldOfView"/> (độ).</summary>
        public static Bim3dCamera Fit(Box3 box, double yaw, double pitch, double fieldOfView = 45)
        {
            Box3 b = box.IsEmpty ? new Box3(new Point3(-5000, -5000, 0), new Point3(5000, 5000, 3000)) : box;
            double radius = Math.Max(b.Size.Length / 2, 1000);
            double distance = radius / Math.Sin(fieldOfView * Math.PI / 360) * 1.05;
            Point3 c = b.Center;
            return new Bim3dCamera { TargetX = c.X, TargetY = c.Y, TargetZ = c.Z, Distance = distance, Yaw = yaw, Pitch = pitch };
        }
    }

    /// <summary>Góc nhìn 3D có tên (chặng M3): camera + bộ lọc + hộp cắt. Lưu trong bản vẽ (NOD <c>TPA_3D_VIEWS</c>).</summary>
    [DataContract]
    public sealed class Bim3dView
    {
        [DataMember(Name = "name", Order = 1)]
        public string Name { get; set; } = string.Empty;

        [DataMember(Name = "camera", Order = 2)]
        public Bim3dCamera Camera { get; set; } = new Bim3dCamera();

        [DataMember(Name = "filter", Order = 3)]
        public SceneFilter Filter { get; set; } = SceneFilter.Default();

        [DataMember(Name = "box", Order = 4)]
        public SectionBox Box { get; set; } = new SectionBox();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Name ??= string.Empty;
            Camera ??= new Bim3dCamera();
            Filter ??= SceneFilter.Default();
            Box ??= new SectionBox();
        }
    }

    [DataContract]
    public sealed class Bim3dViewSet
    {
        [DataMember(Name = "views", Order = 1)]
        public List<Bim3dView> Views { get; set; } = new List<Bim3dView>();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Views ??= new List<Bim3dView>();
            Views.RemoveAll(v => v is null);
        }
    }

    public static class Bim3dViewStorage
    {
        public const string Key = "TPA_3D_VIEWS";

        public const string DataType = "tpa.3dviews";

        public static readonly EnvelopeSerializer<Bim3dViewSet> Serializer = new EnvelopeSerializer<Bim3dViewSet>(DataType, 1);

        public static bool IsViews(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }
}
