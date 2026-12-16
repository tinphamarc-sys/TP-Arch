using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Project
{
    /// <summary>Một dim có sẵn trên bản vẽ: hướng đo <see cref="U"/>, hai điểm đo <see cref="A"/> / <see cref="B"/>, một điểm trên đường dim <see cref="Line"/>.</summary>
    public readonly struct DimSpan
    {
        public DimSpan(Vector2 a, Vector2 b, Vector2 u, Vector2 line)
        {
            A = a;
            B = b;
            U = u;
            Line = line;
        }

        public Vector2 A { get; }

        public Vector2 B { get; }

        public Vector2 U { get; }

        public Vector2 Line { get; }
    }

    /// <summary>
    /// Dim người dùng tự tách / gộp (spec deploy-precision P5-C, người dùng 16/12: "khi người dùng gộp dim thủ công, ý là không muốn dim đối tượng đó nữa, thì tool cũng ngầm nhớ không
    /// cần dim lại khi bấm cập nhật"): dim tool sắp vẽ mà CÙNG HÀNG (cùng hướng, đường dim lệch ≤ 4 mm) chồng lên dim của người dùng → không vẽ — người dùng đã dim đoạn đó theo ý
    /// mình, vẽ thêm chỉ thành dim trùng / chữ đè (thử hành lang T3 16/12: dim tool 2700 trên hàng người dùng tách 300 · 1200 · 450 · 450). Thuần, test <c>DeployDimCoverTests</c>.
    /// </summary>
    public static class DeployDimCover
    {
        /// <summary>
        /// Các dim của <paramref name="others"/> cùng hàng chồng lên đoạn đo [<paramref name="a"/>, <paramref name="b"/>] (đường dim qua <paramref name="line"/>) hơn
        /// <paramref name="tolerance"/>; null = không chồng (chạm đầu mút không tính).
        /// </summary>
        public static List<int>? Overlap(Vector2 a, Vector2 b, Vector2 line, IReadOnlyList<DimSpan> others, double tolerance = Tolerance.Draft)
        {
            double length = a.DistanceTo(b);
            if (others is null || others.Count == 0 || length <= tolerance)
            {
                return null;
            }

            Vector2 u = (b - a) / length;
            Vector2 n = u.PerpendicularLeft();
            double lo = a.Dot(u), hi = b.Dot(u), row = line.Dot(n);
            var hits = new List<int>();
            for (int i = 0; i < others.Count; i++)
            {
                DimSpan other = others[i];
                if (Math.Abs(other.U.Cross(u)) > 1e-3 || Math.Abs(other.Line.Dot(n) - row) > tolerance)
                {
                    continue;
                }

                double p = other.A.Dot(u), q = other.B.Dot(u);
                if (Math.Min(Math.Max(p, q), hi) - Math.Max(Math.Min(p, q), lo) > tolerance)
                {
                    hits.Add(i);
                }
            }

            return hits.Count > 0 ? hits : null;
        }
    }
}
