using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Một dim tạm chưa chốt vị trí: đo vuông góc đoạn <see cref="Axis"/> giữa hai mặt (theo pháp tuyến trái), đặt được ở các station trong <see cref="Free"/>.</summary>
    internal sealed class DimCandidate
    {
        public DimCandidate(int segment, Segment2 axis, double fromOffset, double toOffset, string target, int targetOwn, double lo, double hi,
            List<(double A, double B)> free)
        {
            Segment = segment;
            Axis = axis;
            FromOffset = fromOffset;
            ToOffset = toOffset;
            Target = target ?? string.Empty;
            TargetOwn = targetOwn;
            Lo = lo;
            Hi = hi;
            Free = free ?? new List<(double A, double B)>();
        }

        public int Segment { get; }

        public Segment2 Axis { get; }

        public double FromOffset { get; }

        public double ToOffset { get; }

        public string Target { get; }

        /// <summary>Đích là đoạn khác của chính tường chọn (≥ 0) hay tường khác (−1).</summary>
        public int TargetOwn { get; }

        /// <summary>Phần chồng theo chiều dài với tường đích.</summary>
        public double Lo { get; }

        public double Hi { get; }

        /// <summary>Phần chồng trừ chỗ có tường khác cắt ngang dải đo (đã chừa chỗ cho số).</summary>
        public List<(double A, double B)> Free { get; }

        public double Value => Math.Abs(ToOffset - FromOffset);

        public bool IsFree(double station) => Free.Any(f => station >= f.A - 1e-6 && station <= f.B + 1e-6);

        public TempDim At(double station, double labelShift = 0)
        {
            Vector2 onAxis = Axis.Start + (Axis.Direction * station);
            Vector2 normal = Axis.LeftNormal;
            Vector2 from = onAxis + (normal * FromOffset);
            Vector2 to = onAxis + (normal * ToOffset);
            return new TempDim(TempDimKind.WallSide, from, to, (to - from).Length, Target, Segment, labelShift);
        }
    }

    /// <summary>
    /// Xếp chỗ dim tạm của tường (07/11 — ảnh "dim đè tường", "dính chữ"; người dùng thêm "ưu tiên thẳng hàng"): mỗi đoạn thử theo thứ tự (1) thẳng hàng với dim
    /// cùng phương đã đặt, (2) giữa đoạn, (3) từ giữa ra hai bên — chỉ trong khoảng tự do; nhận chỗ đầu tiên mà số không chạm số / nét dim đã đặt và nét không
    /// chạm số đã đặt. Ở mỗi vị trí, số thử giữa nét trước rồi trượt dọc nét (như kéo chữ dim trong CAD) — dim cắt ngang dim khác vẫn đọc được số.
    /// Hai dim của một đoạn chung một đường; không chỗ chung → mỗi dim tự tìm; không chỗ nào sạch → giữa đoạn kẹp vào phần chồng (không mất dim).
    /// </summary>
    internal static class TempDimLayout
    {
        private const double ParallelSine = 0.0175;

        private const int MaxSteps = 400;

        public static List<TempDim> Place(List<DimCandidate> candidates, double textHeight)
        {
            var result = new TempDim[candidates.Count];
            var placed = new List<TempDim>();
            foreach (int segment in candidates.Select(c => c.Segment).Distinct().ToList())
            {
                List<int> group = Enumerable.Range(0, candidates.Count).Where(i => candidates[i].Segment == segment).ToList();
                List<DimCandidate> members = group.Select(i => candidates[i]).ToList();
                if (!TryPlace(members, placed, textHeight, out List<TempDim> together))
                {
                    together = new List<TempDim>();
                    foreach (DimCandidate member in members)
                    {
                        if (!TryPlace(new List<DimCandidate> { member }, placed.Concat(together).ToList(), textHeight, out List<TempDim> alone))
                        {
                            alone = new List<TempDim> { member.At(Clamp(member.Axis.Length / 2, member.Lo, member.Hi)) };
                        }

                        together.Add(alone[0]);
                    }
                }

                for (int j = 0; j < group.Count; j++)
                {
                    result[group[j]] = together[j];
                }

                placed.AddRange(together);
            }

            return result.ToList();
        }

        private static bool TryPlace(List<DimCandidate> members, List<TempDim> placed, double h, out List<TempDim> dims)
        {
            foreach (double station in Stations(members, placed, h))
            {
                if (!members.All(m => m.IsFree(station)))
                {
                    continue;
                }

                var trial = new List<TempDim>();
                foreach (DimCandidate member in members)
                {
                    TempDim? fit = null;
                    foreach (double shift in LabelShifts(member, h))
                    {
                        TempDim dim = member.At(station, shift);
                        if (Fits(dim, placed.Concat(trial), h))
                        {
                            fit = dim;
                            break;
                        }
                    }

                    if (fit is null)
                    {
                        break;
                    }

                    trial.Add(fit);
                }

                if (trial.Count == members.Count)
                {
                    dims = trial;
                    return true;
                }
            }

            dims = new List<TempDim>();
            return false;
        }

        /// <summary>Thứ tự thử: thẳng hàng với dim cùng phương đã đặt (gần giữa đoạn trước), rồi giữa đoạn và lan ra hai bên (gồm điểm gần giữa của từng khoảng tự do).</summary>
        private static IEnumerable<double> Stations(List<DimCandidate> members, List<TempDim> placed, double h)
        {
            Segment2 axis = members[0].Axis;
            Vector2 u = axis.Direction;
            Vector2 measure = axis.LeftNormal;
            double length = axis.Length;
            double middle = length / 2;

            var aligned = new List<double>();
            foreach (TempDim dim in placed)
            {
                Vector2 along = dim.To - dim.From;
                if (along.Length < 1e-6 || Math.Abs(along.Normalized().Cross(measure)) > ParallelSine)
                {
                    continue;
                }

                aligned.Add((dim.From - axis.Start).Dot(u)); // mọi điểm trên đường dim đó có cùng station
            }

            var near = new List<double> { middle };
            double step = Math.Max(h, 1);
            for (int k = 1; k <= MaxSteps && (middle - (k * step) >= 0 || middle + (k * step) <= length); k++)
            {
                near.Add(middle - (k * step));
                near.Add(middle + (k * step));
            }

            foreach ((double a, double b) in members.SelectMany(m => m.Free))
            {
                near.Add(Clamp(middle, a, b));
                near.Add((a + b) / 2);
            }

            var seen = new List<double>();
            foreach (double s in aligned.OrderBy(s => Math.Abs(s - middle)).Concat(near.OrderBy(s => Math.Abs(s - middle))))
            {
                if (seen.Any(x => Math.Abs(x - s) < 0.5))
                {
                    continue;
                }

                seen.Add(s);
                yield return s;
            }
        }

        /// <summary>Số giữa nét trước, rồi trượt dần hai bên (bước nửa cao chữ) nhưng vẫn nằm trong nét.</summary>
        private static IEnumerable<double> LabelShifts(DimCandidate member, double h)
        {
            yield return 0;
            double room = (member.Value / 2) - HalfText(member.At(0), h);
            double step = Math.Max(h * 0.5, 1);
            for (int k = 1; k * step <= room && k <= MaxSteps; k++)
            {
                yield return k * step;
                yield return -k * step;
            }
        }

        private static bool Fits(TempDim dim, IEnumerable<TempDim> others, double h)
        {
            Box text = TextBox(dim, h);
            Box line = LineBox(dim, h);
            foreach (TempDim other in others)
            {
                Box otherText = TextBox(other, h);
                if (text.Overlaps(otherText) || text.Overlaps(LineBox(other, h)) || line.Overlaps(otherText))
                {
                    return false;
                }
            }

            return true;
        }

        private static double HalfText(TempDim dim, double h) => Math.Max(0.5 * h, dim.Text.Length * 0.3 * h) + (0.1 * h);

        /// <summary>Khung số như đang vẽ (TempDimDisplay): chữ cao 0,85 × h dọc nét, tâm cách nét 0,9 × h; nới 0,1 × h.</summary>
        private static Box TextBox(TempDim dim, double h)
        {
            return new Box(dim.LabelPoint(h), Direction(dim), HalfText(dim, h), 0.55 * h);
        }

        private static Box LineBox(TempDim dim, double h) => new Box(dim.Mid, Direction(dim), (dim.To - dim.From).Length / 2, 0.05 * h);

        private static Vector2 Direction(TempDim dim)
        {
            Vector2 along = dim.To - dim.From;
            return along.Length < 1e-6 ? Vector2.UnitX : along.Normalized();
        }

        private static double Clamp(double value, double lo, double hi) => Math.Min(Math.Max(value, lo), hi);

        /// <summary>Hình chữ nhật xoay: tâm, trục dài <see cref="U"/>, nửa dài <see cref="A"/>, nửa rộng <see cref="B"/>.</summary>
        private readonly struct Box
        {
            public Box(Vector2 center, Vector2 u, double a, double b)
            {
                Center = center;
                U = u;
                A = a;
                B = b;
            }

            public Vector2 Center { get; }

            public Vector2 U { get; }

            public double A { get; }

            public double B { get; }

            /// <summary>Tách trục (SAT) — hai hình chữ nhật có chồng nhau.</summary>
            public bool Overlaps(Box other)
            {
                Box self = this;
                foreach (Vector2 axis in new[] { U, U.PerpendicularLeft(), other.U, other.U.PerpendicularLeft() })
                {
                    double distance = Math.Abs((other.Center - self.Center).Dot(axis));
                    if (distance > self.Radius(axis) + other.Radius(axis))
                    {
                        return false;
                    }
                }

                return true;
            }

            private double Radius(Vector2 axis) => (A * Math.Abs(U.Dot(axis))) + (B * Math.Abs(U.PerpendicularLeft().Dot(axis)));
        }
    }
}
