using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Project
{
    /// <summary>Một đoạn cắt (song song phương đầu) của đường cắt gãy: chặng đầu / cuối đo dọc phương đầu tính từ điểm đầu đường cắt.</summary>
    public sealed class SectionLeg
    {
        public SectionLeg(Vector2 start, Vector2 end, double from, double to)
        {
            Start = start;
            End = end;
            From = from;
            To = to;
        }

        public Vector2 Start { get; }

        public Vector2 End { get; }

        public double From { get; }

        public double To { get; }

        public double Length => To - From;
    }

    /// <summary>
    /// Đường cắt GÃY kiểu bậc thang (V6-2, spec docs/specs/ui/free-drawing.md "V6"): bấm nhiều điểm; đoạn song song phương đầu = đoạn cắt (ra hình), đoạn vuông góc = chỉ đổi chỗ
    /// (không ra hình — chỗ gãy trên mặt cắt có nét chấm gạch mảnh). Thuần — test <c>SectionPathTests</c>.
    /// </summary>
    public static class SectionPaths
    {
        /// <summary>
        /// Nắn các điểm bấm: đoạn đầu giữ nguyên; mỗi đoạn sau thành SONG SONG (cùng chiều đoạn đầu) hoặc VUÔNG GÓC phương đầu — theo thành phần lớn hơn của đoạn bấm. Đoạn song
        /// song mà đi ngược chiều → giữ điểm cũ (bỏ điểm đó). Điểm trùng (&lt; 1 mm) bỏ.
        /// </summary>
        public static List<Vector2> Orthogonalize(IReadOnlyList<Vector2> picked)
        {
            var result = new List<Vector2>();
            if (picked is null || picked.Count == 0)
            {
                return result;
            }

            result.Add(picked[0]);
            Vector2? axis = null;
            for (int i = 1; i < picked.Count; i++)
            {
                Vector2 last = result[result.Count - 1];
                Vector2 delta = picked[i] - last;
                if (delta.Length < 1)
                {
                    continue;
                }

                if (axis is null)
                {
                    axis = delta.Normalized();
                    result.Add(picked[i]);
                    continue;
                }

                Vector2 u = axis.Value;
                Vector2 n = u.PerpendicularLeft();
                double along = delta.Dot(u);
                double across = delta.Dot(n);
                Vector2 next;
                if (Math.Abs(along) >= Math.Abs(across))
                {
                    if (along < 1)
                    {
                        continue; // ngược chiều: mặt cắt bậc thang chỉ đi tới
                    }

                    next = last + (u * along);
                }
                else
                {
                    next = last + (n * across);
                }

                if (next.DistanceTo(last) >= 1)
                {
                    result.Add(next);
                }
            }

            return MergeCollinear(result);
        }

        /// <summary>Gộp đỉnh thừa (hai đoạn liền cùng phương) — "đoạn song song, đoạn song song" thành một đoạn.</summary>
        private static List<Vector2> MergeCollinear(List<Vector2> points)
        {
            if (points.Count < 3)
            {
                return points;
            }

            var merged = new List<Vector2> { points[0] };
            for (int i = 1; i < points.Count - 1; i++)
            {
                Vector2 a = (points[i] - merged[merged.Count - 1]).Normalized();
                Vector2 b = (points[i + 1] - points[i]).Normalized();
                if (Math.Abs(a.Cross(b)) < 1e-6 && a.Dot(b) > 0)
                {
                    continue;
                }

                merged.Add(points[i]);
            }

            merged.Add(points[points.Count - 1]);
            return merged;
        }

        /// <summary>Phương đầu (đơn vị) của đường cắt; &lt; 2 điểm → (1, 0).</summary>
        public static Vector2 Direction(IReadOnlyList<Vector2> path) =>
            path is null || path.Count < 2 || path[0].DistanceTo(path[1]) < Tolerance.Length ? new Vector2(1, 0) : (path[1] - path[0]).Normalized();

        /// <summary>Đường cắt có gãy (≥ 3 điểm).</summary>
        public static bool IsStepped(IReadOnlyList<Vector2>? path) => path != null && path.Count >= 3;

        /// <summary>Các đoạn cắt (song song phương đầu) kèm chặng dọc phương đầu.</summary>
        public static List<SectionLeg> Legs(IReadOnlyList<Vector2> path)
        {
            var legs = new List<SectionLeg>();
            if (path is null || path.Count < 2)
            {
                return legs;
            }

            Vector2 u = Direction(path);
            for (int i = 0; i + 1 < path.Count; i++)
            {
                Vector2 delta = path[i + 1] - path[i];
                double along = delta.Dot(u);
                if (along < 1 || Math.Abs(delta.Cross(u)) > 1)
                {
                    continue; // đoạn vuông góc: chỉ đổi chỗ
                }

                double from = (path[i] - path[0]).Dot(u);
                legs.Add(new SectionLeg(path[i], path[i + 1], from, from + along));
            }

            return legs;
        }

        /// <summary>Chiều dài mặt cắt (chặng cuối − chặng đầu dọc phương đầu).</summary>
        public static double Length(IReadOnlyList<Vector2> path)
        {
            List<SectionLeg> legs = Legs(path);
            return legs.Count == 0 ? 0 : legs.Max(l => l.To) - Math.Min(0, legs.Min(l => l.From));
        }

        /// <summary>
        /// Đường thẳng tương đương (điểm đầu → điểm đầu + phương đầu × chiều dài) — vạch cos, trục bị cắt, tên dùng đường này như mặt cắt thẳng (trục vuông góc phương cắt cắt
        /// qua ở cùng chặng).
        /// </summary>
        public static (Vector2 Start, Vector2 End) Equivalent(IReadOnlyList<Vector2> path) =>
            path is null || path.Count == 0 ? (Vector2.Zero, Vector2.Zero) : (path[0], path[0] + (Direction(path) * Length(path)));

        /// <summary>Chặng các chỗ gãy (giữa hai đoạn cắt) dọc phương đầu.</summary>
        public static List<double> Jogs(IReadOnlyList<Vector2> path)
        {
            List<SectionLeg> legs = Legs(path);
            var jogs = new List<double>();
            for (int i = 1; i < legs.Count; i++)
            {
                jogs.Add(legs[i].From);
            }

            return jogs;
        }

        /// <summary>
        /// Dựng mặt cắt theo đường gãy: mỗi đoạn cắt dựng như mặt cắt thẳng (cắt / che khuất theo đoạn đó) rồi ghép theo chặng; X khung = chặng (nhìn trái) hoặc chiều dài − chặng
        /// (nhìn phải), như <see cref="SectionRules.DrawingX"/>. Đường thẳng (2 điểm) = <see cref="SectionCutter.Build"/>.
        /// </summary>
        public static SectionDrawing Build(IReadOnlyList<Vector2> path, bool lookLeft, IEnumerable<SectionSolid> solids, bool cut = true)
        {
            List<SectionLeg> legs = Legs(path);
            var drawing = new SectionDrawing();
            if (legs.Count == 0 || solids is null)
            {
                return drawing;
            }

            List<SectionSolid> all = solids.ToList();
            double total = Length(path);
            foreach (SectionLeg leg in legs)
            {
                SectionDrawing part = SectionCutter.Build(leg.Start, leg.End, lookLeft, all, cut, open: true); // tường chạy qua chỗ gãy thì liền, không có vạch đứng ở đó
                double shift = lookLeft ? leg.From : total - leg.To;
                drawing.Cuts.AddRange(part.Cuts.Select(r => new SectionRect(r.X0 + shift, r.X1 + shift, r.Y0, r.Y1, r.Kind) { SourceId = r.SourceId }));
                drawing.CutOutline.AddRange(part.CutOutline.Select(s => Shift(s, shift)));
                drawing.Beyond.AddRange(part.Beyond.Select(s => Shift(s, shift)));
            }

            return drawing;
        }

        /// <summary>X khung của chỗ gãy (nét chấm gạch mảnh trên mặt cắt).</summary>
        public static List<double> JogXs(IReadOnlyList<Vector2> path, bool lookLeft)
        {
            double total = Length(path);
            return Jogs(path).Select(s => SectionRules.DrawingX(s, total, lookLeft)).ToList();
        }

        /// <summary>Đỉnh đường cắt trong hệ của ký hiệu (gốc = điểm đầu, trục X = phương đầu) — block đường cắt vẽ cả chỗ gãy.</summary>
        public static List<Vector2> ToLocal(IReadOnlyList<Vector2> path)
        {
            if (path is null || path.Count == 0)
            {
                return new List<Vector2>();
            }

            Vector2 u = Direction(path);
            Vector2 n = u.PerpendicularLeft();
            return path.Select(p => new Vector2((p - path[0]).Dot(u), (p - path[0]).Dot(n))).ToList();
        }

        /// <summary>Ngược <see cref="ToLocal"/>: đỉnh cục bộ → toạ độ thật theo điểm đầu + góc của ký hiệu (người dùng MOVE / ROTATE ký hiệu → đường cắt đi theo).</summary>
        public static List<Vector2> ToWorld(IReadOnlyList<Vector2> local, Vector2 start, double angle)
        {
            var u = new Vector2(Math.Cos(angle), Math.Sin(angle));
            Vector2 n = u.PerpendicularLeft();
            return (local ?? Array.Empty<Vector2>()).Select(p => start + (u * p.X) + (n * p.Y)).ToList();
        }

        private static Segment2 Shift(Segment2 s, double dx) =>
            new Segment2(new Vector2(s.Start.X + dx, s.Start.Y), new Vector2(s.End.X + dx, s.End.Y));
    }
}
