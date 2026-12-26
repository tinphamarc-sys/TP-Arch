using System;
using System.Collections.Generic;

namespace TPArch.Core.Geometry
{
    /// <summary>
    /// Phép dời + xoay + lật + phóng đều trên mặt phẳng — đúng những gì MOVE, ROTATE, MIRROR, SCALE của AutoCAD làm với một cụm nét. <see cref="Fit"/> dò phép đó từ các
    /// cặp điểm trước → sau (AGENTS mục 29: đọc ra người dùng vừa làm gì thay vì trả về). Thuần — test <c>PlanarMapTests</c>.
    /// </summary>
    public sealed class PlanarMap
    {
        private readonly Vector2 _from;
        private readonly Vector2 _to;
        private readonly double _cos;
        private readonly double _sin;

        /// <param name="from">Điểm gốc trước.</param>
        /// <param name="to">Điểm gốc sau.</param>
        /// <param name="turn">Góc xoay (radian); có lật: lật qua phương X trước rồi xoay góc này.</param>
        public PlanarMap(Vector2 from, Vector2 to, double turn, double factor = 1, bool mirrored = false)
        {
            if (!(factor > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(factor));
            }

            _from = from;
            _to = to;
            Turn = turn;
            Factor = factor;
            Mirrored = mirrored;
            _cos = Math.Cos(turn) * factor;
            _sin = Math.Sin(turn) * factor;
        }

        public double Turn { get; }

        public double Factor { get; }

        public bool Mirrored { get; }

        /// <summary>Giữ nguyên cỡ, không lật (MOVE, ROTATE).</summary>
        public bool IsRigid(double tolerance = 1e-6) => !Mirrored && Math.Abs(Factor - 1) <= tolerance;

        public Vector2 Apply(Vector2 point)
        {
            double x = point.X - _from.X, y = Mirrored ? _from.Y - point.Y : point.Y - _from.Y;
            return new Vector2(_to.X + (x * _cos) - (y * _sin), _to.Y + (x * _sin) + (y * _cos));
        }

        /// <summary>Phương (góc, radian) sau phép biến đổi.</summary>
        public double Angle(double angle) => (Mirrored ? -angle : angle) + Turn;

        /// <summary>
        /// Phép chung đưa mọi điểm trước về điểm sau (sai số <paramref name="tolerance"/> mm, nới theo tỷ lệ phóng); không có → null. Các điểm thẳng hàng thì không phân biệt
        /// được lật với xoay → ưu tiên không lật.
        /// </summary>
        public static PlanarMap? Fit(IReadOnlyList<(Vector2 From, Vector2 To)> pairs, double tolerance)
        {
            List<PlanarMap> all = Candidates(pairs, tolerance);
            return all.Count > 0 ? all[0] : null;
        }

        /// <summary>
        /// Mọi phép khớp (0–2): các điểm thẳng hàng vừa khớp phép không lật vừa khớp phép lật — người gọi thử tiếp với các nét khác của cụm. Phép không lật đứng trước.
        /// </summary>
        public static List<PlanarMap> Candidates(IReadOnlyList<(Vector2 From, Vector2 To)> pairs, double tolerance)
        {
            var result = new List<PlanarMap>();
            if (pairs is null || pairs.Count < 2)
            {
                return result;
            }

            (Vector2 p0, Vector2 q0) = pairs[0];
            (Vector2 p1, Vector2 q1) = pairs[0];
            foreach ((Vector2 p, Vector2 q) in pairs) // cặp xa nhất: góc và tỷ lệ đo được chính xác nhất
            {
                if (p.DistanceTo(p0) > p1.DistanceTo(p0))
                {
                    (p1, q1) = (p, q);
                }
            }

            double before = p1.DistanceTo(p0), after = q1.DistanceTo(q0);
            if (before <= tolerance || after <= tolerance)
            {
                return result;
            }

            double factor = Math.Abs(after - before) <= tolerance ? 1 : after / before; // cùng độ dài trong sai số → coi là không phóng
            double a = (p1 - p0).Angle, b = (q1 - q0).Angle;
            foreach (PlanarMap map in new[] { new PlanarMap(p0, q0, b - a, factor), new PlanarMap(p0, q0, b + a, factor, true) })
            {
                if (map.Matches(pairs, tolerance))
                {
                    result.Add(map);
                }
            }

            return result;
        }

        /// <summary>Phép này đưa mọi điểm trước về đúng điểm sau.</summary>
        public bool Matches(IEnumerable<(Vector2 From, Vector2 To)> pairs, double tolerance)
        {
            double slack = tolerance * Math.Max(1, Factor);
            foreach ((Vector2 p, Vector2 q) in pairs)
            {
                if (Apply(p).DistanceTo(q) > slack)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Không dời, không xoay, không lật, không phóng (đo trong tầm <paramref name="reach"/> mm quanh gốc).</summary>
        public bool IsIdentity(double tolerance, double reach = 1000) =>
            !Mirrored && Apply(_from).DistanceTo(_from) <= tolerance && Apply(_from + new Vector2(reach, 0)).DistanceTo(_from + new Vector2(reach, 0)) <= tolerance;
    }
}
