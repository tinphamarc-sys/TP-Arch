using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Bo góc đặc (người dùng yêu cầu 28/10, ảnh: góc trong chỗ hai tường gặp nhau lấp đặc, mép là cung bo) — đặt ở MỘT đầu của tường đang là thân phụ
    /// (chữ T / tường phụ của góc L) và MỘT mặt của nó. Góc trong giữa mặt đó và mặt tường kia được lấp bằng thân tường: mép lõi + nét trát chạy theo cung
    /// bán kính <see cref="Radius"/> (đo ở mặt lõi; <see cref="Chamfer"/> = vát thẳng), hatch phủ phần lấp, tường kia hở mép đoạn bị lấp. Spec wall-joins.md.
    /// </summary>
    [DataContract]
    public sealed class CornerFill
    {
        public const string StartEnd = "start";
        public const string EndEnd = "end";
        public const string LeftSide = "left";
        public const string RightSide = "right";

        public CornerFill()
        {
            SetDefaults();
        }

        public CornerFill(bool atStart, bool left, double radius, bool chamfer)
        {
            End = atStart ? StartEnd : EndEnd;
            Side = left ? LeftSide : RightSide;
            Radius = radius;
            Chamfer = chamfer;
        }

        /// <summary>Đầu tường: "start" / "end".</summary>
        [DataMember(Name = "end", Order = 1)]
        public string End { get; set; } = null!;

        /// <summary>Mặt của chính tường này (theo chiều vẽ): "left" / "right".</summary>
        [DataMember(Name = "side", Order = 2)]
        public string Side { get; set; } = null!;

        /// <summary>Bán kính bo (vát: khoảng vát) đo ở mặt lõi, mm.</summary>
        [DataMember(Name = "radius", Order = 3)]
        public double Radius { get; set; }

        [DataMember(Name = "chamfer", Order = 4, EmitDefaultValue = false)]
        public bool Chamfer { get; set; }

        public bool AtStart => End != EndEnd;

        public bool Left => Side != RightSide;

        /// <summary>+1 mặt trái, −1 mặt phải (dấu pháp tuyến trái của đoạn).</summary>
        public double SideSign => Left ? 1 : -1;

        public CornerFill Clone() => (CornerFill)MemberwiseClone();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        private void SetDefaults()
        {
            End = StartEnd;
            Side = LeftSide;
            Radius = 300;
            Chamfer = false;
        }
    }

    /// <summary>Hình một góc lấp: điểm góc, hai điểm tiếp xúc và mép (cung chia đoạn hoặc đoạn vát) từ điểm trên tường này tới điểm trên tường kia.</summary>
    public sealed class CornerFillShape
    {
        public CornerFillShape(Vector2 corner, double distance, IReadOnlyList<Vector2> edge)
        {
            Corner = corner;
            Distance = distance;
            Edge = edge;
        }

        /// <summary>Góc trong (giao hai mặt).</summary>
        public Vector2 Corner { get; }

        /// <summary>Khoảng từ góc tới hai điểm tiếp xúc (dọc mỗi mặt).</summary>
        public double Distance { get; }

        /// <summary>Mép lấp: điểm đầu nằm trên mặt tường này, điểm cuối trên mặt tường kia.</summary>
        public IReadOnlyList<Vector2> Edge { get; }

        /// <summary>Vùng lấp (vòng kín: góc → mép) — để hatch.</summary>
        public List<Vector2> Region()
        {
            var loop = new List<Vector2> { Corner };
            loop.AddRange(Edge);
            return loop;
        }
    }

    /// <summary>Tính hình góc lấp (thuần).</summary>
    public static class CornerFillGeometry
    {
        /// <summary>Số đoạn chia một cung bo (đủ mịn ở mọi tỷ lệ bản vẽ thường dùng).</summary>
        public const int ArcSegments = 24;

        /// <summary>
        /// Góc tại <paramref name="corner"/> giữa hai mặt đi theo hướng <paramref name="along"/> (dọc mặt tường này, rời chỗ nối) và
        /// <paramref name="other"/> (dọc mặt tường kia, rời tường này). Bo: cung tiếp xúc hai mặt bán kính <paramref name="radius"/>; vát: đoạn nối hai điểm
        /// cách góc <paramref name="radius"/>. Null nếu góc quá nhọn / quá bẹt hoặc bán kính ≤ 0.
        /// </summary>
        public static CornerFillShape? Compute(Vector2 corner, Vector2 along, Vector2 other, double radius, bool chamfer)
        {
            if (!(radius > Tolerance.Length) || along.Length < 1e-9 || other.Length < 1e-9)
            {
                return null;
            }

            Vector2 a = along.Normalized();
            Vector2 b = other.Normalized();
            double cos = Math.Max(-1, Math.Min(1, a.Dot(b)));
            double angle = Math.Acos(cos);
            if (angle < 5 * Math.PI / 180 || angle > 175 * Math.PI / 180)
            {
                return null;
            }

            if (chamfer)
            {
                return new CornerFillShape(corner, radius, new[] { corner + (a * radius), corner + (b * radius) });
            }

            double half = angle / 2;
            double distance = radius / Math.Tan(half);
            Vector2 t1 = corner + (a * distance);
            Vector2 t2 = corner + (b * distance);
            Vector2 center = corner + ((a + b).Normalized() * (radius / Math.Sin(half)));
            double start = Math.Atan2(t1.Y - center.Y, t1.X - center.X);
            double end = Math.Atan2(t2.Y - center.Y, t2.X - center.X);
            double sweep = end - start;
            while (sweep > Math.PI)
            {
                sweep -= 2 * Math.PI;
            }

            while (sweep < -Math.PI)
            {
                sweep += 2 * Math.PI;
            }

            var edge = new List<Vector2> { t1 };
            for (int i = 1; i < ArcSegments; i++)
            {
                double t = start + (sweep * i / ArcSegments);
                edge.Add(new Vector2(center.X + (radius * Math.Cos(t)), center.Y + (radius * Math.Sin(t))));
            }

            edge.Add(t2);
            return new CornerFillShape(corner, distance, edge);
        }
    }
}
