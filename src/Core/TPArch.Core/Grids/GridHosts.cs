using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Cột gắn vào NÚT lưới (spec grid-v2 quyết định 7, G2b): nút = cặp mã trục (không theo toạ độ); độ lệch tâm theo phương HAI trục của nút
    /// (<see cref="Du"/> theo trục <c>Node[0]</c>, <see cref="Dv"/> theo trục <c>Node[1]</c>) + góc lệch so với góc cột tại nút. Lưu từ G2b, đi theo
    /// lưới ở G6. Trống (null) = cột đặt tự do / chưa gắn.
    /// </summary>
    [DataContract]
    public sealed class GridNodeHost
    {
        /// <summary>[mã trục U, mã trục V] — U = trục cột xoay theo (cạnh B của cột dọc theo U).</summary>
        [DataMember(Name = "node", Order = 1)]
        public List<string> Node { get; set; } = new List<string>();

        /// <summary>Độ lệch tâm theo phương trục U (mm).</summary>
        [DataMember(Name = "du", Order = 2, EmitDefaultValue = false)]
        public double Du { get; set; }

        /// <summary>Độ lệch tâm theo phương trục V (mm).</summary>
        [DataMember(Name = "dv", Order = 3, EmitDefaultValue = false)]
        public double Dv { get; set; }

        /// <summary>Góc cột − góc tại nút (radian; vd. xoay thêm 90° bằng phím X).</summary>
        [DataMember(Name = "turn", Order = 4, EmitDefaultValue = false)]
        public double Turn { get; set; }

        public bool IsValid => Node != null && Node.Count == 2 && Node.All(id => !string.IsNullOrEmpty(id)) && Node[0] != Node[1];

        public GridNodeRef Ref => new GridNodeRef(Node[0], Node[1]);

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Node ??= new List<string>();
    }

    /// <summary>
    /// Dầm / tường gắn vào một trục thẳng, từ nút tới nút (spec grid-v2 quyết định 7, G2b): mã trục + hai nút (cặp mã trục) + độ lệch (mm, dương =
    /// bên trái chiều vẽ — như lệch tim dầm / tường). Trống = chưa gắn.
    /// </summary>
    [DataContract]
    public sealed class GridSpanHost
    {
        [DataMember(Name = "axis", Order = 1)]
        public string Axis { get; set; } = string.Empty;

        [DataMember(Name = "from", Order = 2)]
        public List<string> From { get; set; } = new List<string>();

        [DataMember(Name = "to", Order = 3)]
        public List<string> To { get; set; } = new List<string>();

        [DataMember(Name = "offset", Order = 4, EmitDefaultValue = false)]
        public double Offset { get; set; }

        public bool IsValid => !string.IsNullOrEmpty(Axis) && From != null && From.Count == 2 && To != null && To.Count == 2;

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Axis ??= string.Empty;
            From ??= new List<string>();
            To ??= new List<string>();
        }
    }

    /// <summary>Tính / dùng chỗ gắn cấu kiện vào lưới (thuần, test <c>GridHostsTests</c>).</summary>
    public static class GridHosts
    {
        /// <summary>
        /// Chỗ gắn của cột tâm <paramref name="center"/>, góc <paramref name="rotation"/> tại nút <paramref name="point"/> (hai trục U, V có phương
        /// <paramref name="dirU"/>, <paramref name="dirV"/> — không cần vuông góc), góc cột tại nút <paramref name="nodeAngle"/>. Hai phương song song
        /// → null.
        /// </summary>
        public static GridNodeHost? ForNode(string axisU, string axisV, Vector2 point, Vector2 dirU, Vector2 dirV, double nodeAngle, Vector2 center,
            double rotation)
        {
            if (string.IsNullOrEmpty(axisU) || string.IsNullOrEmpty(axisV) || axisU == axisV)
            {
                return null;
            }

            double det = dirU.Cross(dirV);
            if (Math.Abs(det) < Tolerance.Unit)
            {
                return null;
            }

            Vector2 d = center - point;
            double du = d.Cross(dirV) / det;
            double dv = dirU.Cross(d) / det;
            return new GridNodeHost
            {
                Node = new List<string> { axisU, axisV },
                Du = Clean(du),
                Dv = Clean(dv),
                Turn = Clean(Angles.Normalize(rotation - nodeAngle)),
            };
        }

        /// <summary>Tâm cột suy ra từ chỗ gắn (nút + độ lệch theo phương MỚI của hai trục) — G6 dùng để dời cột / kiểm cột có bị dời tay không.</summary>
        public static Vector2 Center(GridNodeHost host, Vector2 point, Vector2 dirU, Vector2 dirV) =>
            point + (dirU * host.Du) + (dirV * host.Dv);

        /// <summary>Chỗ gắn của nhịp (dầm / tường dọc trục <paramref name="span"/> với độ lệch <paramref name="offset"/>).</summary>
        public static GridSpanHost ForSpan(LaidOutSpan span, double offset) => new GridSpanHost
        {
            Axis = span.AxisId,
            From = new List<string> { span.From.A, span.From.B },
            To = new List<string> { span.To.A, span.To.B },
            Offset = offset,
        };

        /// <summary>
        /// Nhịp trùng đoạn <paramref name="a"/> → <paramref name="b"/> (hai đầu cách nút ≤ <paramref name="tolerance"/>, chiều nào cũng được); không có → null.
        /// Ngược chiều trục → đổi from / to để from = đầu <paramref name="a"/>.
        /// </summary>
        /// <param name="mid">Điểm giữa của đoạn cong (G5) — có thì so cả nhịp cung (điểm giữa phải nằm trên cung); null = chỉ nhịp thẳng.</param>
        public static GridSpanHost? Match(IEnumerable<LaidOutSpan> spans, Vector2 a, Vector2 b, double offset, double tolerance, Vector2? mid = null)
        {
            foreach (LaidOutSpan span in spans ?? Enumerable.Empty<LaidOutSpan>())
            {
                if (span.Curve.IsArc != mid.HasValue || (mid.HasValue && span.Curve.DistanceTo(mid.Value) > tolerance))
                {
                    continue;
                }

                if (span.Curve.Start.DistanceTo(a) <= tolerance && span.Curve.End.DistanceTo(b) <= tolerance)
                {
                    return ForSpan(span, offset);
                }

                if (span.Curve.Start.DistanceTo(b) <= tolerance && span.Curve.End.DistanceTo(a) <= tolerance)
                {
                    GridSpanHost host = ForSpan(span, offset);
                    (host.From, host.To) = (host.To, host.From);
                    return host;
                }
            }

            return null;
        }

        private static double Clean(double value) => Math.Abs(value) < 1e-9 ? 0 : value;
    }
}
