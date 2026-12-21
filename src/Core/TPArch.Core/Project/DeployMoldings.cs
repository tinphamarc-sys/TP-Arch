using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;

namespace TPArch.Core.Project
{
    /// <summary>Một chỉ trần gắn phòng (chế độ Phòng) đưa vào bộ triển khai: dữ liệu chỉ + đỉnh MÉP chỉ trên mặt bằng (toạ độ như phòng của bộ).</summary>
    public sealed class DeployMolding
    {
        public DeployMolding(CeilingMolding molding, IReadOnlyList<Vector2> edge, bool closed)
        {
            Molding = molding ?? throw new ArgumentNullException(nameof(molding));
            Edge = (edge ?? Array.Empty<Vector2>()).ToList();
            Closed = closed;
        }

        public CeilingMolding Molding { get; }

        public List<Vector2> Edge { get; }

        public bool Closed { get; }

        public string Id => Molding.Id ?? string.Empty;

        /// <summary>Đường mặt tường (chỗ chỉ áp) suy từ mép; len: polyline mang dữ liệu CHÍNH LÀ đường mặt tường (spec skirting.md câu 3).</summary>
        public List<Vector2> WallPath() => Molding.IsFloor ? Edge.ToList() : MoldingRules.WallPath(Edge, Closed, Molding.WallLeft, Molding.Width, Molding.SquareEnds);

        /// <summary>Dời toàn bộ đỉnh (vd. toạ độ thật → toạ độ lưới của bộ).</summary>
        public DeployMolding Map(Func<Vector2, Vector2> map) => new DeployMolding(Molding, Edge.Select(map).ToList(), Closed);
    }

    /// <summary>Chỗ đường cắt mặt cắt phòng cắt qua một chỉ: trạm (theo hướng cắt), chỉ nằm về phía +u hay −u của mặt tường, hệ số giãn bề rộng (tường xiên).</summary>
    public readonly struct MoldingCut
    {
        public MoldingCut(double station, bool towardPlusU, double stretch, CeilingMolding molding)
        {
            Station = station;
            TowardPlusU = towardPlusU;
            Stretch = stretch;
            Molding = molding;
        }

        public double Station { get; }

        public bool TowardPlusU { get; }

        public double Stretch { get; }

        public CeilingMolding Molding { get; }
    }

    /// <summary>
    /// Chỉ trần trên bộ triển khai phòng (spec interior/ceiling-molding.md, CT3 — chỉ "Phòng" THAY Phào dải chiều cao, người dùng chốt 20/12): mặt bằng = mép + gân như mô hình;
    /// mặt cắt / mặt đứng = biên dạng cắt ở chỗ đường cắt qua chỉ + nét thấy ngang (mỗi bậc biên dạng) trên mặt tường nhìn thấy — kể cả tường xiên / gấp khúc và mép trần giật cấp
    /// (mỗi chỉ theo cos riêng của nó).
    /// </summary>
    public static class DeployMoldingRules
    {
        /// <summary>Loại nguồn của nét chỉ trên bộ (thẻ TK6).</summary>
        public const string SourceKind = "molding";

        /// <summary>Tường xiên quá → bề rộng cắt giãn tối đa chừng này lần.</summary>
        private const double MaxStretch = 3;

        /// <summary>Mặt tường được tính là "nhìn thấy" khi pháp tuyến phía chỉ hướng về người nhìn ít nhất chừng này (cos góc).</summary>
        private const double FacingMin = 0.2;

        /// <summary>Hướng từ mặt tường vào phía chỉ của đoạn a → b (phía tường bên trái đường → chỉ bên phải).</summary>
        public static Vector2 Inward(Vector2 a, Vector2 b, bool wallLeft)
        {
            Vector2 left = (b - a).Normalized().PerpendicularLeft();
            return wallLeft ? -left : left;
        }

        /// <summary>Nét chỉ trên mặt bằng: mép (hở / kín) + gân / đầu chỉ / vát góc — cùng hình chỉ trong mô hình.</summary>
        public static List<MoldingLine> PlanLines(DeployMolding item)
        {
            var result = new List<MoldingLine>();
            if (item is null || item.Edge.Count < 2 || item.Molding.IsFloor)
            {
                return result; // len nằm TRÙNG nét mặt tường (spec skirting.md câu 3) — mặt bằng triển khai không vẽ thêm nét trùng (AGENTS mục 30)
            }

            CeilingMolding m = item.Molding;
            result.Add(new MoldingLine(item.Edge, item.Closed, false));
            List<double> ribs = MoldingRules.Ribs(MoldingRules.Scaled(m), m.Width, m.OutlineOnly);
            result.AddRange(MoldingRules.PlanLines(item.Edge, item.Closed, m.WallLeft, m.Width, ribs, m.SquareEnds));
            return result;
        }

        /// <summary>
        /// Độ hạ (mm, tính từ trần xuống) của các nét thấy ngang khi nhìn thẳng vào chỉ: mỗi bậc NẰM NGANG của biên dạng (cạnh song song trần) + đáy chỉ; không kể mặt trần (0 —
        /// đã có nét trần). Tăng dần. Chỉ viền → chỉ đáy.
        /// </summary>
        public static List<double> SeenDrops(CeilingMolding molding)
        {
            if (molding is null)
            {
                return new List<double>();
            }

            List<Vector2> swapped = MoldingRules.Scaled(molding).Select(p => new Vector2(p.Y, p.X)).ToList();
            return MoldingRules.Ribs(swapped, molding.Height, molding.OutlineOnly);
        }

        /// <summary>
        /// Khoảng trạm (theo <paramref name="u"/> từ <paramref name="linePoint"/>) của chỉ trên mặt tường NHÌN THẤY: đoạn đường tường ở phía trước đường cắt (theo <paramref name="n"/>),
        /// mặt chỉ quay về người nhìn. Phần đoạn sau đường cắt bị cắt bỏ. Đoạn xiên vẫn tính (chiếu lên đường cắt).
        /// </summary>
        public static List<(double S0, double S1, CeilingMolding Molding)> SeenSpans(IEnumerable<DeployMolding> items, Vector2 linePoint, Vector2 u, Vector2 n)
        {
            var result = new List<(double, double, CeilingMolding)>();
            foreach (DeployMolding item in items ?? Enumerable.Empty<DeployMolding>())
            {
                List<Vector2> wall = item.WallPath();
                int count = item.Closed ? wall.Count : wall.Count - 1;
                for (int i = 0; i < count; i++)
                {
                    Vector2 a = wall[i], b = wall[(i + 1) % wall.Count];
                    if ((b - a).Length < Tolerance.Length || Inward(a, b, item.Molding.WallLeft).Dot(n) > -FacingMin)
                    {
                        continue;
                    }

                    double da = (a - linePoint).Dot(n), db = (b - linePoint).Dot(n);
                    if (da <= 0 && db <= 0)
                    {
                        continue;
                    }

                    if (da < 0 || db < 0)
                    {
                        // Một đầu sau đường cắt → chỉ phần phía trước.
                        Vector2 cross = a + ((b - a) * (da / (da - db)));
                        if (da < 0)
                        {
                            a = cross;
                        }
                        else
                        {
                            b = cross;
                        }
                    }

                    double s0 = (a - linePoint).Dot(u), s1 = (b - linePoint).Dot(u);
                    if (Math.Abs(s1 - s0) > 1)
                    {
                        result.Add((Math.Min(s0, s1), Math.Max(s0, s1), item.Molding));
                    }
                }
            }

            return MergeSpans(result);
        }

        /// <summary>Khoảng liền / chồng nhau của cùng một chỉ gộp một (tường cong = nhiều đoạn dây cung ngắn → một nét thấy liền, không trăm nét vụn).</summary>
        private static List<(double S0, double S1, CeilingMolding Molding)> MergeSpans(List<(double S0, double S1, CeilingMolding Molding)> spans)
        {
            var result = new List<(double S0, double S1, CeilingMolding Molding)>();
            foreach (var group in spans.GroupBy(s => s.Molding))
            {
                foreach ((double s0, double s1, CeilingMolding molding) in group.OrderBy(s => s.S0))
                {
                    int last = result.Count - 1;
                    if (last >= 0 && ReferenceEquals(result[last].Molding, molding) && s0 <= result[last].S1 + Tolerance.Length)
                    {
                        result[last] = (result[last].S0, Math.Max(result[last].S1, s1), molding);
                    }
                    else
                    {
                        result.Add((s0, s1, molding));
                    }
                }
            }

            return result;
        }

        /// <summary>Chỗ đường cắt (qua <paramref name="linePoint"/>, hướng <paramref name="u"/>) cắt ngang đường tường của chỉ.</summary>
        public static List<MoldingCut> Cuts(IEnumerable<DeployMolding> items, Vector2 linePoint, Vector2 u, Vector2 n)
        {
            var result = new List<MoldingCut>();
            foreach (DeployMolding item in items ?? Enumerable.Empty<DeployMolding>())
            {
                List<Vector2> wall = item.WallPath();
                int count = item.Closed ? wall.Count : wall.Count - 1;
                for (int i = 0; i < count; i++)
                {
                    Vector2 a = wall[i], b = wall[(i + 1) % wall.Count];
                    double da = (a - linePoint).Dot(n), db = (b - linePoint).Dot(n);
                    if ((b - a).Length < Tolerance.Length || (da > 0) == (db > 0) || Math.Abs(da - db) < 1e-9)
                    {
                        continue;
                    }

                    Vector2 p = a + ((b - a) * (da / (da - db)));
                    Vector2 inward = Inward(a, b, item.Molding.WallLeft);
                    double along = inward.Dot(u);
                    if (Math.Abs(along) < 1 / MaxStretch)
                    {
                        continue; // tường gần song song đường cắt: không cắt ngang chỉ
                    }

                    result.Add(new MoldingCut((p - linePoint).Dot(u), along > 0, Math.Min(MaxStretch, 1 / Math.Abs(along)), item.Molding));
                }
            }

            return result;
        }

        /// <summary>
        /// Chỉ che nét thấy phía sau (người dùng 21/12 "phào phải che được nét thấy của cạnh tường"): nét thấy (không phải của chỉ, không phải nét cắt) có một đầu nằm trong dải chỉ
        /// từ đáy chỉ lên trần và đi xuống dưới đáy chỉ → đầu đó dừng ở đáy chỉ (<see cref="MoldingRunRules.TrimEnd"/>). Trả số nét đã cắt.
        /// </summary>
        public static int HideBehind(IList<DeployLine> lines, MoldingCover cover)
        {
            int count = 0;
            if (lines is null)
            {
                return count;
            }

            for (int i = 0; i < lines.Count; i++)
            {
                DeployLine line = lines[i];
                if (line.Kind == DeployStroke.Cut || line.Kind == DeployStroke.Axis || line.Kind == DeployStroke.Frame
                    || string.Equals(line.Source.Kind, SourceKind, StringComparison.Ordinal))
                {
                    continue;
                }

                Vector2 a = line.Line.Start, b = line.Line.End;
                if (MoldingRunRules.TrimEnd(cover, a, b) is Vector2 na)
                {
                    lines[i] = line.With(new Segment2(na, b));
                    count++;
                }
                else if (MoldingRunRules.TrimEnd(cover, b, a) is Vector2 nb)
                {
                    lines[i] = line.With(new Segment2(a, nb));
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Biên dạng cắt trên hình mặt cắt: góc trần (len: sàn) – tường tại (<paramref name="x"/>, <paramref name="ceilingY"/>), chạy theo <paramref name="towardPlusX"/>, xuống dưới (len: lên); bề rộng
        /// nhân <paramref name="stretch"/> (tường xiên).
        /// </summary>
        public static List<Vector2> CutOutline(CeilingMolding molding, double x, double ceilingY, bool towardPlusX, double stretch)
        {
            double k = stretch > 0 ? stretch : 1;
            return MoldingRules.Scaled(molding).Select(p => new Vector2(x + ((towardPlusX ? 1 : -1) * p.X * k), ceilingY + (molding.Away * p.Y))).ToList();
        }
    }
}
