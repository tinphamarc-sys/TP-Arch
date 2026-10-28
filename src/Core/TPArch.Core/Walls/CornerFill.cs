using System;
using System.Collections.Generic;
using System.Linq;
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

        /// <summary>
        /// Xây rỗng (người dùng gửi ảnh 28/10): chỉ một vỏ dày <see cref="Shell"/> chạy theo mép bo là đặc (hatch); phần trong giữa vỏ và hai mặt tường để
        /// trống, hai mặt tường vẫn vẽ tới vỏ.
        /// </summary>
        [DataMember(Name = "hollow", Order = 5, EmitDefaultValue = false)]
        public bool Hollow { get; set; }

        /// <summary>Bề dày vỏ khi xây rỗng (mm, đo vuông góc mép bo); 0 = bằng bề dày lõi của tường.</summary>
        [DataMember(Name = "shell", Order = 6, EmitDefaultValue = false)]
        public double Shell { get; set; }

        /// <summary>Bề dày vỏ thực dùng: <see cref="Shell"/> hoặc bề dày lõi <paramref name="wallThickness"/>; 0 nếu không xây rỗng.</summary>
        public double ShellFor(double wallThickness) => !Hollow ? 0 : Shell > Tolerance.Length ? Shell : wallThickness;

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
            Hollow = false;
            Shell = 0;
        }
    }

    /// <summary>Hình một góc lấp: điểm góc, hai điểm tiếp xúc và mép (cung chia đoạn hoặc đoạn vát) từ điểm trên tường này tới điểm trên tường kia.</summary>
    public sealed class CornerFillShape
    {
        public CornerFillShape(Vector2 corner, double distance, IReadOnlyList<Vector2> edge)
            : this(corner, distance, edge, null, 0)
        {
        }

        public CornerFillShape(Vector2 corner, double distance, IReadOnlyList<Vector2> edge, IReadOnlyList<Vector2>? innerEdge, double innerDistance)
        {
            Corner = corner;
            Distance = distance;
            Edge = edge;
            InnerEdge = innerEdge;
            InnerDistance = innerEdge is null ? 0 : innerDistance;
        }

        /// <summary>Góc trong (giao hai mặt).</summary>
        public Vector2 Corner { get; }

        /// <summary>Khoảng từ góc tới hai điểm tiếp xúc (dọc mỗi mặt).</summary>
        public double Distance { get; }

        /// <summary>Mép lấp: điểm đầu nằm trên mặt tường này, điểm cuối trên mặt tường kia.</summary>
        public IReadOnlyList<Vector2> Edge { get; }

        /// <summary>Xây rỗng: mép trong của vỏ (điểm đầu trên mặt tường này, điểm cuối trên mặt tường kia); null = đặc.</summary>
        public IReadOnlyList<Vector2>? InnerEdge { get; }

        /// <summary>Xây rỗng: khoảng từ góc tới chỗ mép trong của vỏ chạm hai mặt (mặt tường vẽ từ góc tới đây); 0 = đặc.</summary>
        public double InnerDistance { get; }

        public bool Hollow => InnerEdge != null;

        /// <summary>Vùng hatch (vòng kín): đặc = góc → mép; rỗng = vỏ (mép → mép trong ngược lại).</summary>
        public List<Vector2> Region()
        {
            var loop = new List<Vector2>();
            if (InnerEdge is null)
            {
                loop.Add(Corner);
                loop.AddRange(Edge);
                return loop;
            }

            loop.AddRange(Edge);
            loop.AddRange(InnerEdge.Reverse());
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
        /// <remarks>
        /// <paramref name="shell"/> &gt; 0 = xây rỗng: vỏ dày <paramref name="shell"/> theo mép (bo: cung đồng tâm bán kính R + vỏ; vát: đoạn song song lùi vào góc), cắt
        /// hai mặt ở <see cref="CornerFillShape.InnerDistance"/>. Vỏ dày hết góc → đặc.
        /// </remarks>
        public static CornerFillShape? Compute(Vector2 corner, Vector2 along, Vector2 other, double radius, bool chamfer, double shell = 0)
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

            double half = angle / 2;
            if (chamfer)
            {
                var edge2 = new[] { corner + (a * radius), corner + (b * radius) };
                double h = radius * Math.Cos(half);   // khoảng từ góc tới đoạn vát
                if (shell > Tolerance.Length && h - shell > Tolerance.Length * 10)
                {
                    double k = radius * (h - shell) / h;
                    return new CornerFillShape(corner, radius, edge2, new[] { corner + (a * k), corner + (b * k) }, k);
                }

                return new CornerFillShape(corner, radius, edge2);
            }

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
            if (shell > Tolerance.Length)
            {
                double outer = radius + shell;
                double inner = distance - Math.Sqrt((outer * outer) - (radius * radius));
                if (inner > Tolerance.Length * 10)
                {
                    Vector2 p1 = corner + (a * inner);
                    Vector2 p2 = corner + (b * inner);
                    double s1 = Math.Atan2(p1.Y - center.Y, p1.X - center.X);
                    double s2 = Math.Atan2(p2.Y - center.Y, p2.X - center.X);
                    double sw = s2 - s1;
                    while (sw > Math.PI)
                    {
                        sw -= 2 * Math.PI;
                    }

                    while (sw < -Math.PI)
                    {
                        sw += 2 * Math.PI;
                    }

                    var innerEdge = new List<Vector2> { p1 };
                    for (int i = 1; i < ArcSegments; i++)
                    {
                        double t = s1 + (sw * i / ArcSegments);
                        innerEdge.Add(new Vector2(center.X + (outer * Math.Cos(t)), center.Y + (outer * Math.Sin(t))));
                    }

                    innerEdge.Add(p2);
                    return new CornerFillShape(corner, distance, edge, innerEdge, inner);
                }
            }

            return new CornerFillShape(corner, distance, edge);
        }
    }
}
