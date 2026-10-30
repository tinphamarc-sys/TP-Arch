using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Bim3d;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Khai triển nội thất (chặng M8): MỘT mặt tường của MỘT phòng nhìn từ trong phòng — khung đặt trên Model, ⟳ vẽ lại theo phòng / tường / cửa / đồ
    /// nội thất / hoàn thiện. Dữ liệu trên block khung <c>TPA_KHAI_TRIEN_…</c> (<c>tpa.interiorelev</c>).
    /// </summary>
    [DataContract]
    public sealed class InteriorElevation
    {
        public InteriorElevation()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        [DataMember(Name = "roomId", Order = 2)]
        public string RoomId { get; set; } = null!;

        /// <summary>Handle block phòng (tìm nhanh; mất thì tìm theo <see cref="RoomId"/>).</summary>
        [DataMember(Name = "roomHandle", Order = 3)]
        public long RoomHandle { get; set; }

        /// <summary>Cạnh biên phòng (thứ tự sau khi đưa biên về ngược chiều kim đồng hồ).</summary>
        [DataMember(Name = "edge", Order = 4)]
        public int Edge { get; set; }

        /// <summary>Tên mặt (A, B, C…).</summary>
        [DataMember(Name = "name", Order = 5)]
        public string Name { get; set; } = null!;

        [DataMember(Name = "scale", Order = 6)]
        public double Scale { get; set; }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= Guid.NewGuid().ToString("D");
            RoomId ??= string.Empty;
            Name ??= string.Empty;
        }

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("D");
            RoomId = string.Empty;
            Name = string.Empty;
            Scale = 0;
        }
    }

    /// <summary>Một ô có hoàn thiện bề mặt trên khai triển (đã cắt theo khung).</summary>
    public sealed class InteriorSurface
    {
        public InteriorSurface(SectionRect rect, IEnumerable<SectionRect> holes, SurfacePattern? pattern, string label)
        {
            Rect = rect;
            Holes = holes.ToList();
            Pattern = pattern;
            Label = label ?? string.Empty;
        }

        public SectionRect Rect { get; }

        public List<SectionRect> Holes { get; }

        public SurfacePattern? Pattern { get; }

        public string Label { get; }
    }

    /// <summary>Bố cục một khai triển, toạ độ khung: x = 0 … rộng mặt tường (trái → phải nhìn từ trong phòng), y = 0 (sàn hoàn thiện) … cao trần.</summary>
    public sealed class InteriorLayout
    {
        public double Width { get; set; }

        public double Height { get; set; }

        /// <summary>Nét thấy (tường, cửa, đồ) đã cắt theo khung.</summary>
        public List<Segment2> Lines { get; } = new List<Segment2>();

        /// <summary>Ô hoàn thiện tường (hatch bề mặt).</summary>
        public List<InteriorSurface> Surfaces { get; } = new List<InteriorSurface>();

        /// <summary>Ô cửa đi / cửa sổ (ký hiệu mở cửa).</summary>
        public List<SectionRect> Openings { get; } = new List<SectionRect>();

        /// <summary>Đồ nội thất (ô + tên).</summary>
        public List<(SectionRect Rect, string Name)> Furniture { get; } = new List<(SectionRect Rect, string Name)>();

        /// <summary>Ghi chú vật liệu (TƯỜNG / SÀN / TRẦN).</summary>
        public List<string> Notes { get; } = new List<string>();

        public string Title { get; set; } = string.Empty;
    }

    /// <summary>Quy tắc khai triển nội thất (thuần, test <c>InteriorElevationTests</c>).</summary>
    public static class InteriorElevationRules
    {
        /// <summary>Đường nhìn lùi vào trong phòng (mm) — lớp trát + tường của mặt đó nằm ngay sau.</summary>
        public const double Inset = 60;

        /// <summary>Độ sâu nhìn cho tường / cửa / lớp trát (mm, tính từ đường nhìn).</summary>
        public const double WallDepth = 700;

        /// <summary>Đồ nội thất trong khoảng này tính từ mặt tường thì vẽ (đồ kê sát tường).</summary>
        public const double FurnitureDepth = 1500;

        /// <summary>Cạnh ngắn hơn bỏ qua (mm).</summary>
        public const double MinEdge = 300;

        /// <summary>Biên phòng ngược chiều kim đồng hồ (lòng phòng bên trái mỗi cạnh).</summary>
        public static List<Vector2> Ring(Room room)
        {
            List<Vector2> ring = Polyline2.RemoveDuplicates(room?.Points ?? Array.Empty<Vector2>(), true);
            if (ring.Count >= 3 && Polyline2.SignedArea(ring) < 0)
            {
                ring.Reverse();
            }

            return ring;
        }

        /// <summary>Các cạnh đủ dài của biên phòng (chỉ số cạnh, đầu, cuối).</summary>
        public static List<(int Edge, Vector2 A, Vector2 B)> Faces(Room room)
        {
            List<Vector2> ring = Ring(room);
            var result = new List<(int, Vector2, Vector2)>();
            for (int i = 0; ring.Count >= 3 && i < ring.Count; i++)
            {
                Vector2 a = ring[i];
                Vector2 b = ring[(i + 1) % ring.Count];
                if (a.DistanceTo(b) >= MinEdge)
                {
                    result.Add((i, a, b));
                }
            }

            return result;
        }

        /// <summary>Tên mặt theo thứ tự: A, B, C…, Z, AA…</summary>
        public static string FaceName(int order)
        {
            string name = string.Empty;
            int n = order;
            do
            {
                name = (char)('A' + (n % 26)) + name;
                n = (n / 26) - 1;
            }
            while (n >= 0);

            return name;
        }

        public static string Title(Room room, string face) =>
            "KHAI TRIỂN " + ((room.Number.Length > 0 ? room.Number + " " : string.Empty) + room.Name).Trim().ToUpperInvariant() + " — MẶT " + face;

        /// <summary>
        /// Bố cục mặt <paramref name="edge"/> của phòng: nhìn từ trong phòng ra mặt tường, hình chiếu (không cắt) các khối trong
        /// <see cref="WallDepth"/> (đồ nội thất trong <see cref="FurnitureDepth"/>), cắt theo khung sàn → trần; hoàn thiện tường theo chữ của phòng.
        /// </summary>
        public static InteriorLayout Build(Room room, int edge, string face, IEnumerable<SectionSolid> solids, IEnumerable<MaterialDefinition>? finishes)
        {
            var layout = new InteriorLayout { Title = Title(room, face) };
            List<Vector2> ring = Ring(room);
            if (ring.Count < 3 || edge < 0 || edge >= ring.Count)
            {
                return layout;
            }

            Vector2 a = ring[edge];
            Vector2 b = ring[(edge + 1) % ring.Count];
            double length = a.DistanceTo(b);
            if (length < 1)
            {
                return layout;
            }

            Vector2 u = (b - a) / length;
            Vector2 inward = u.PerpendicularLeft();
            Vector2 start = a + (inward * Inset);
            Vector2 end = b + (inward * Inset);
            double floor = room.FloorElevation;
            double height = room.CeilingHeight > 0 ? room.CeilingHeight : 3000;
            layout.Width = length;
            layout.Height = height;

            // Nhìn ra mặt tường = phía PHẢI của đường a → b (lòng phòng bên trái) → lookLeft = false.
            Vector2 outward = -inward;
            double DepthOf(Vector2 p) => (p - start).Dot(outward);
            List<SectionSolid> picked = (solids ?? Enumerable.Empty<SectionSolid>())
                .Where(s => s.Footprint.Count >= 3)
                .Where(s =>
                {
                    double min = s.Footprint.Min(DepthOf);
                    double max = s.Footprint.Max(DepthOf);
                    return max > 0 && min <= (s.Kind == SolidKinds.Furniture ? FurnitureDepth : WallDepth);
                })
                .ToList();
            SectionDrawing drawing = SectionCutter.Build(start, end, lookLeft: false, picked, cut: false);

            // Khung toạ độ: x giữ (0 … dài), y = cao độ − sàn; cắt theo khung.
            var frame = new SectionRect(0, length, 0, height);
            foreach (Segment2 line in drawing.Beyond)
            {
                Segment2? clipped = Clip(new Segment2(new Vector2(line.Start.X, line.Start.Y - floor), new Vector2(line.End.X, line.End.Y - floor)), frame);
                if (clipped != null)
                {
                    layout.Lines.Add(clipped.Value);
                }
            }

            List<MaterialDefinition> materials = (finishes ?? Enumerable.Empty<MaterialDefinition>()).ToList();
            MaterialDefinition? wallFinish = MaterialLibrary.ForFinish(materials, room.WallFinish);
            SurfacePattern? pattern = MaterialLibrary.Surface(wallFinish, room.WallFinish);
            bool surfaceDone = false;
            foreach (SectionFace f in drawing.Faces.OrderBy(f => f.Depth))
            {
                SectionRect? rect = Intersect(Shift(f.Rect, floor), frame);
                if (rect is null)
                {
                    continue;
                }

                switch (f.Rect.Kind)
                {
                    case SolidKinds.Door:
                    case SolidKinds.Window:
                        layout.Openings.Add(new SectionRect(rect.X0, rect.X1, rect.Y0, rect.Y1, f.Rect.Kind, f.Rect.Material));
                        break;
                    case SolidKinds.Furniture:
                        layout.Furniture.Add((rect, f.Label));
                        break;
                    case SolidKinds.Finish:
                    case SolidKinds.Wall:
                        // Mặt tường gần nhất (lớp trát nếu có, không thì lõi) nhận hoàn thiện của phòng.
                        if (f.Depth <= WallDepth && (!surfaceDone || f.Rect.Kind == SolidKinds.Finish))
                        {
                            List<SectionRect> holes = f.Holes.Select(h => Intersect(Shift(h, floor), frame)).Where(h => h != null).Select(h => h!).ToList();
                            layout.Surfaces.Add(new InteriorSurface(rect, holes, pattern, room.WallFinish));
                            surfaceDone = true;
                        }

                        break;
                }
            }

            // Ô hoàn thiện chồng nhau (lõi + lớp trát cùng mặt) → giữ ô gần nhất cho mỗi khoảng x.
            Dedupe(layout.Surfaces);

            if (room.WallFinish.Trim().Length > 0)
            {
                layout.Notes.Add("TƯỜNG: " + room.WallFinish.Trim());
            }

            if (room.CeilingFinish.Trim().Length > 0)
            {
                layout.Notes.Add("TRẦN: " + room.CeilingFinish.Trim() + " — cao " + Math.Round(height).ToString(CultureInfo.InvariantCulture));
            }

            if (room.FloorFinish.Trim().Length > 0)
            {
                layout.Notes.Add("SÀN: " + room.FloorFinish.Trim());
            }

            return layout;
        }

        /// <summary>Nét hoa văn bề mặt trong ô (lưới / sọc), bỏ phần trong lỗ cửa.</summary>
        public static List<Segment2> PatternLines(InteriorSurface surface)
        {
            var result = new List<Segment2>();
            SurfacePattern? pattern = surface.Pattern;
            SectionRect r = surface.Rect;
            if (pattern is null || pattern.Kind == SurfacePattern.HatchKind || pattern.SizeX < 20)
            {
                return result;
            }

            var raw = new List<Segment2>();
            for (double x = r.X0 + pattern.SizeX; x < r.X1 - 1; x += pattern.SizeX)
            {
                raw.Add(new Segment2(new Vector2(x, r.Y0), new Vector2(x, r.Y1)));
            }

            if (pattern.Kind == SurfacePattern.GridKind && pattern.SizeY >= 20)
            {
                for (double y = r.Y0 + pattern.SizeY; y < r.Y1 - 1; y += pattern.SizeY)
                {
                    raw.Add(new Segment2(new Vector2(r.X0, y), new Vector2(r.X1, y)));
                }
            }

            foreach (Segment2 line in raw)
            {
                result.AddRange(SectionCutter.Visible(line, surface.Holes));
            }

            return result;
        }

        /// <summary>Ký hiệu mở cửa trên khai triển / mặt đứng: hai nét từ hai góc phía tay nắm về giữa cạnh phía bản lề.</summary>
        public static List<Segment2> SwingLines(SectionRect opening, bool hingeLeft = true)
        {
            double xh = hingeLeft ? opening.X0 : opening.X1;
            double xf = hingeLeft ? opening.X1 : opening.X0;
            var mid = new Vector2(xh, (opening.Y0 + opening.Y1) / 2);
            return new List<Segment2>
            {
                new Segment2(new Vector2(xf, opening.Y1), mid),
                new Segment2(new Vector2(xf, opening.Y0), mid),
            };
        }

        private static void Dedupe(List<InteriorSurface> surfaces)
        {
            for (int i = surfaces.Count - 1; i >= 0; i--)
            {
                SectionRect r = surfaces[i].Rect;
                bool covered = surfaces.Take(i).Any(o => o.Rect.X0 <= r.X0 + 1 && o.Rect.X1 >= r.X1 - 1 && o.Rect.Y0 <= r.Y0 + 1 && o.Rect.Y1 >= r.Y1 - 1);
                if (covered)
                {
                    surfaces.RemoveAt(i);
                }
            }
        }

        private static SectionRect Shift(SectionRect r, double floor) => new SectionRect(r.X0, r.X1, r.Y0 - floor, r.Y1 - floor, r.Kind, r.Material);

        private static SectionRect? Intersect(SectionRect r, SectionRect frame)
        {
            double x0 = Math.Max(r.X0, frame.X0);
            double x1 = Math.Min(r.X1, frame.X1);
            double y0 = Math.Max(r.Y0, frame.Y0);
            double y1 = Math.Min(r.Y1, frame.Y1);
            return x1 - x0 < 1 || y1 - y0 < 1 ? null : new SectionRect(x0, x1, y0, y1, r.Kind, r.Material);
        }

        /// <summary>Cắt đoạn thẳng theo hình chữ nhật (Liang–Barsky).</summary>
        public static Segment2? Clip(Segment2 line, SectionRect box)
        {
            double t0 = 0;
            double t1 = 1;
            Vector2 d = line.End - line.Start;
            double[] p = { -d.X, d.X, -d.Y, d.Y };
            double[] q = { line.Start.X - box.X0, box.X1 - line.Start.X, line.Start.Y - box.Y0, box.Y1 - line.Start.Y };
            for (int i = 0; i < 4; i++)
            {
                if (Math.Abs(p[i]) < 1e-12)
                {
                    if (q[i] < -1e-9)
                    {
                        return null;
                    }

                    continue;
                }

                double t = q[i] / p[i];
                if (p[i] < 0)
                {
                    t0 = Math.Max(t0, t);
                }
                else
                {
                    t1 = Math.Min(t1, t);
                }

                if (t0 > t1)
                {
                    return null;
                }
            }

            var clipped = new Segment2(line.Start + (d * t0), line.Start + (d * t1));
            return clipped.Length < 0.5 ? null : clipped;
        }
    }

    public static class InteriorElevationStorage
    {
        public const string DataType = "tpa.interiorelev";

        public static readonly EnvelopeSerializer<InteriorElevation> Serializer = new EnvelopeSerializer<InteriorElevation>(DataType, 1);

        public static bool IsElevation(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }
}
