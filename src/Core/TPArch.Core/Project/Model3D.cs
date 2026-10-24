using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Project
{
    /// <summary>Một khối lăng trụ đứng: đa giác mặt bằng × cao độ đáy → đỉnh (mm). Dựng 3D = kéo (extrude), không Boolean.</summary>
    public sealed class Prism
    {
        public Prism(string kind, IReadOnlyList<Vector2> footprint, double bottom, double top)
        {
            Kind = kind ?? string.Empty;
            Footprint = footprint?.ToList() ?? new List<Vector2>();
            Bottom = Math.Min(bottom, top);
            Top = Math.Max(bottom, top);
        }

        public string Kind { get; }

        public List<Vector2> Footprint { get; }

        public double Bottom { get; }

        public double Top { get; }

        public double Height => Top - Bottom;

        public double Area => Math.Abs(Polyline2.SignedArea(Footprint));

        public double Volume => Area * Height;
    }

    /// <summary>Mô hình 3D trên Model (R5c, spec docs/specs/project/model-3d.md): block chứa khối đặc của mọi tầng, gốc = giao trục đầu.</summary>
    [DataContract]
    public sealed class Model3dView
    {
        public Model3dView()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Loại cấu kiện dựng (<see cref="SolidKinds"/>); rỗng = tất cả.</summary>
        [DataMember(Name = "kinds", Order = 2)]
        public List<string> Kinds { get; set; } = null!;

        public bool Includes(string kind) => Kinds.Count == 0 || Kinds.Contains(kind, StringComparer.Ordinal);

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= Guid.NewGuid().ToString("D");
            Kinds ??= new List<string>();
            Kinds.RemoveAll(k => k is null);
        }

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("D");
            Kinds = new List<string>();
        }
    }

    /// <summary>Quy tắc dựng 3D (thuần, test <c>Model3DTests</c>).</summary>
    public static class Model3dRules
    {
        /// <summary>
        /// Khối lăng trụ của một khối đứng. Tường có lỗ mở: cắt đường bao thành các khúc dọc tim tại mép lỗ mở (cắt đa giác bằng nửa mặt
        /// phẳng); khúc chứa lỗ mở giữ phần dưới bậu + phần trên đầu cửa. Cột / dầm / sàn: một khối.
        /// </summary>
        public static List<Prism> Prisms(SectionSolid solid)
        {
            var result = new List<Prism>();
            if (solid is null || solid.Footprint.Count < 3 || solid.Top - solid.Bottom < SectionCutter.Tol)
            {
                return result;
            }

            List<SolidOpening> openings = solid.Openings.Where(o => o.A.DistanceTo(o.B) >= SectionCutter.Tol && o.Top > o.Bottom).ToList();
            if (openings.Count == 0)
            {
                result.Add(new Prism(solid.Kind, solid.Footprint, solid.Bottom, solid.Top));
                return result;
            }

            Vector2 origin = openings[0].A;
            Vector2 u = (openings[0].B - openings[0].A).Normalized();
            double Along(Vector2 p) => (p - origin).Dot(u);

            var cuts = new SortedSet<double>();
            foreach (SolidOpening opening in openings)
            {
                cuts.Add(Along(opening.A));
                cuts.Add(Along(opening.B));
            }

            double lo = solid.Footprint.Min(Along);
            double hi = solid.Footprint.Max(Along);
            var stations = new List<double> { lo };
            stations.AddRange(cuts.Where(c => c > lo + SectionCutter.Tol && c < hi - SectionCutter.Tol));
            stations.Add(hi);

            for (int i = 0; i + 1 < stations.Count; i++)
            {
                double a = stations[i];
                double b = stations[i + 1];
                if (b - a < SectionCutter.Tol)
                {
                    continue;
                }

                List<Vector2> piece = ClipBand(solid.Footprint, origin, u, a, b);
                if (piece.Count < 3)
                {
                    continue;
                }

                double mid = (a + b) / 2;
                IEnumerable<(double Lo, double Hi)> holes = openings
                    .Where(o => Math.Min(Along(o.A), Along(o.B)) < mid && Math.Max(Along(o.A), Along(o.B)) > mid)
                    .Select(o => (o.Bottom, o.Top));
                foreach ((double z0, double z1) in SectionCutter.Subtract(solid.Bottom, solid.Top, holes))
                {
                    result.Add(new Prism(solid.Kind, piece, z0, z1));
                }
            }

            return result;
        }

        /// <summary>Phần đa giác có a ≤ (p − origin)·u ≤ b (Sutherland–Hodgman, hai nửa mặt phẳng).</summary>
        public static List<Vector2> ClipBand(IReadOnlyList<Vector2> polygon, Vector2 origin, Vector2 u, double a, double b)
        {
            List<Vector2> clipped = ClipHalf(polygon, p => (p - origin).Dot(u) - a);
            return ClipHalf(clipped, p => b - (p - origin).Dot(u));
        }

        /// <summary>Tổng thể tích (m³) theo loại.</summary>
        public static Dictionary<string, double> VolumeByKind(IEnumerable<Prism> prisms) =>
            prisms.GroupBy(p => p.Kind).ToDictionary(g => g.Key, g => g.Sum(p => p.Volume) / 1e9);

        /// <summary>Giữ phần có f(p) ≥ 0.</summary>
        private static List<Vector2> ClipHalf(IReadOnlyList<Vector2> polygon, Func<Vector2, double> f)
        {
            var result = new List<Vector2>();
            int n = polygon.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = polygon[i];
                Vector2 q = polygon[(i + 1) % n];
                double fp = f(p);
                double fq = f(q);
                if (fp >= 0)
                {
                    result.Add(p);
                }

                if ((fp >= 0) != (fq >= 0))
                {
                    double t = fp / (fp - fq);
                    result.Add(p + ((q - p) * t));
                }
            }

            return Polyline2.RemoveDuplicates(result, true);
        }
    }

    public static class Model3dStorage
    {
        public const string DataType = "tpa.model3d";

        public static readonly EnvelopeSerializer<Model3dView> Serializer = new EnvelopeSerializer<Model3dView>(DataType, 1);

        public static bool IsModel(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }
}
