using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Chữ người dùng tự gõ lên đường cắt, vùng trích, tên và tỷ lệ dưới khung mà không phải chữ tool ghi: để trống, hai đầu khác nhau (A – A'), "TL 1:50 (A3)"… Tool giữ đúng chữ đó và vẫn
    /// cập nhật hình (AGENTS mục 29: không nhận được → giữ nguyên chữ). Khóa = tag thuộc tính. Thuần — test <c>ViewFrameTests</c>.
    /// </summary>
    public static class ViewTexts
    {
        /// <summary>Chữ người dùng gõ riêng ở ô này; không có → null (trống cũng là một chữ).</summary>
        public static string? Own(IReadOnlyDictionary<string, string>? own, string tag) =>
            own != null && own.TryGetValue(tag, out string? text) ? text ?? string.Empty : null;

        /// <summary>Chữ sẽ vẽ: chữ người dùng gõ riêng đè lên chữ của tool.</summary>
        public static Dictionary<string, string> Apply(Dictionary<string, string> values, IReadOnlyDictionary<string, string>? own)
        {
            foreach (KeyValuePair<string, string> text in own ?? new Dictionary<string, string>())
            {
                if (values.ContainsKey(text.Key))
                {
                    values[text.Key] = text.Value ?? string.Empty;
                }
            }

            return values;
        }
    }

    /// <summary>Đường cắt / vùng trích hoặc khung hình vừa được COPY (còn mang mã của bản gốc).</summary>
    public sealed class ViewCopy
    {
        public ViewCopy(long handle, string? id, string? link = null)
        {
            Handle = handle;
            Id = id ?? string.Empty;
            Link = string.IsNullOrEmpty(link) ? Id : link!;
        }

        public long Handle { get; }

        /// <summary>Mã của bản gốc.</summary>
        public string Id { get; }

        /// <summary>Khung: mã đường cắt / vùng trích mà bản gốc đang bám.</summary>
        public string Link { get; }
    }

    /// <summary>Chép đường cắt, vùng trích, khung hình (AGENTS mục 37): bản chép là đối tượng sống, không phải hình chết. Thuần — test <c>ViewFrameTests</c>.</summary>
    public static class ViewCopies
    {
        /// <summary>
        /// Chép cả đường cắt lẫn khung của nó trong một lệnh → hai bản chép thành một cặp mới. Chép nhiều lần (COPY bấm nhiều điểm): lần thứ k của khung đi với lần thứ k của đường cắt — AutoCAD chép
        /// trọn từng lần nên handle tăng theo lần. Trả handle khung → handle đường cắt; khung chép một mình không có trong kết quả (nó bám đường cắt gốc, là hình thứ hai của cùng chỗ cắt).
        /// </summary>
        public static Dictionary<long, long> Pair(IEnumerable<ViewCopy> symbols, IEnumerable<ViewCopy> frames)
        {
            Dictionary<string, List<ViewCopy>> bySymbol = (symbols ?? Enumerable.Empty<ViewCopy>()).GroupBy(s => s.Id, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.OrderBy(s => s.Handle).ToList(), StringComparer.Ordinal);
            var pairs = new Dictionary<long, long>();
            foreach (IGrouping<string, ViewCopy> frame in (frames ?? Enumerable.Empty<ViewCopy>()).GroupBy(f => f.Id, StringComparer.Ordinal))
            {
                List<ViewCopy> copies = frame.OrderBy(f => f.Handle).ToList();
                if (!bySymbol.TryGetValue(copies[0].Link, out List<ViewCopy>? made))
                {
                    continue;
                }

                for (int i = 0; i < Math.Min(copies.Count, made.Count); i++)
                {
                    pairs[copies[i].Handle] = made[i].Handle;
                }
            }

            return pairs;
        }
    }

    /// <summary>Khung hình và ký hiệu của nó (đường cắt, vùng trích) bị lật hoặc phóng cùng một lệnh, như MIRROR cả bản vẽ. Thuần — test <c>ViewFrameTests</c>.</summary>
    public static class FrameFollow
    {
        /// <summary>
        /// Hình bên trong vẽ lại theo ký hiệu thì đã lật, đã to theo rồi: khung không lật, không to thêm lần nữa, nếu không hình thành ngược và to gấp hai lần. Khung bị lật hay phóng MỘT
        /// MÌNH là ý người dùng: để yên.
        /// </summary>
        /// <param name="middle">Tâm hình trong khối; lật lại quanh đây thì hình vẫn đứng đúng chỗ đang thấy.</param>
        /// <returns>Tư thế đúng của khung; null = để yên.</returns>
        public static BlockPose? Settle(BlockPose symbolBefore, BlockPose symbolAfter, BlockPose frameBefore, BlockPose frameAfter, Vector2 middle)
        {
            BlockPose pose = frameAfter;
            double symbol = Ratio(symbolBefore, symbolAfter), frame = Ratio(frameBefore, frameAfter);
            if (Math.Abs(symbol - 1) > 1e-6 && Math.Abs(symbol - frame) <= 1e-4 * symbol)
            {
                pose = new BlockPose(pose.At, pose.X * (1 / symbol), pose.Y * (1 / symbol));
            }

            if (symbolBefore.Mirrored != symbolAfter.Mirrored && frameBefore.Mirrored != frameAfter.Mirrored)
            {
                pose = Flip(pose, middle);
            }

            return pose.Near(frameAfter) ? (BlockPose?)null : pose;
        }

        /// <summary>Lật quanh tâm hình, theo chiều cho ra hình đứng thẳng (không lộn đầu).</summary>
        public static BlockPose Flip(BlockPose pose, Vector2 middle)
        {
            bool across = !Upright(pose.X);
            Vector2 x = across ? pose.X * -1 : pose.X, y = across ? pose.Y : pose.Y * -1;
            return new BlockPose(pose.Apply(middle) - (x * middle.X) - (y * middle.Y), x, y);
        }

        /// <summary>Góc của hình chép từ vùng trích. Vùng bị lật vẫn là hình chữ nhật đó: lấy chiều đọc được, hình chép không ngược, không lộn đầu.</summary>
        public static double Angle(BlockPose boundary) => Angles.Normalize((boundary.Mirrored && !Upright(boundary.X) ? boundary.X * -1 : boundary.X).Angle);

        private static bool Upright(Vector2 x) => Math.Abs(x.X) > 1e-6 * x.Length ? x.X > 0 : x.Y > 0;

        private static double Ratio(BlockPose before, BlockPose after) => before.Size > 0 ? after.Size / before.Size : 1;
    }

    /// <summary>Đường cắt mà một khung mặt cắt đang vẽ theo: hai đầu, phía nhìn, các chỗ gãy.</summary>
    public readonly struct CutLine
    {
        private readonly IReadOnlyList<double>? _path;

        public CutLine(Vector2 start, Vector2 end, bool lookLeft, IReadOnlyList<double>? path = null)
        {
            Start = start;
            End = end;
            LookLeft = lookLeft;
            _path = path;
        }

        public Vector2 Start { get; }

        public Vector2 End { get; }

        public bool LookLeft { get; }

        /// <summary>Đỉnh x0, y0, x1, y1… của đường gãy; rỗng = thẳng.</summary>
        public IReadOnlyList<double> Path => _path ?? Array.Empty<double>();

        public bool Near(CutLine other)
        {
            IReadOnlyList<double> path = other.Path;
            return LookLeft == other.LookLeft && Start.DistanceTo(other.Start) <= FrameSlide.Still && End.DistanceTo(other.End) <= FrameSlide.Still
                && Path.Count == path.Count && !Path.Where((v, i) => Math.Abs(v - path[i]) > FrameSlide.Still).Any();
        }
    }

    /// <summary>
    /// Kéo dài đường cắt ở phía đầu, dời nó dọc chính nó, kéo một cạnh vùng trích: nhà không đi đâu cả nên nhà trong hình cũng đứng yên trên giấy, khung dài ra về phía vừa kéo. Dim, ghi chú
    /// người dùng vẽ đè lên hình không bị lệch (AGENTS mục 29). Thuần — test <c>ViewFrameTests</c>.
    /// </summary>
    public static class FrameSlide
    {
        /// <summary>Lệch chừng này (mm) coi như đứng yên.</summary>
        public const double Still = 0.01;

        /// <summary>Nét của nhà đi bao nhiêu trong khối mặt cắt (X = từ trái sang phải theo phía nhìn). Đường cắt đổi hướng, đổi phía nhìn → không: hình đã là hình khác.</summary>
        public static Vector2 Section(CutLine before, CutLine after)
        {
            Vector2 was = before.End - before.Start, now = after.End - after.Start;
            if (before.LookLeft != after.LookLeft || was.Length < CutShape.MinLength || now.Length < CutShape.MinLength)
            {
                return Vector2.Zero;
            }

            Vector2 u = now.Normalized();
            if (was.Dot(u) <= 0 || Math.Abs(was.Normalized().Cross(u)) > 1e-6)
            {
                return Vector2.Zero;
            }

            double along = (after.Start - before.Start).Dot(u), slide = after.LookLeft ? -along : along + now.Length - was.Length;
            return Math.Abs(slide) <= Still ? Vector2.Zero : new Vector2(slide, 0);
        }

        /// <summary>Hai lần vẽ cùng một vùng trích.</summary>
        public static bool Same((Vector2 Center, double Angle, double Width, double Height) a, (Vector2 Center, double Angle, double Width, double Height) b) =>
            a.Center.DistanceTo(b.Center) <= Still && Math.Abs(a.Width - b.Width) <= Still && Math.Abs(a.Height - b.Height) <= Still && Math.Abs(Angles.Near(b.Angle, a.Angle) - a.Angle) <= 1e-6;

        /// <summary>Như <see cref="Section"/> cho vùng trích: mỗi chiều còn ít nhất một cạnh đứng yên mới là kéo cạnh, kéo góc. Dời cả vùng, phóng quanh chỗ khác → không: khung đứng đó, hình bên trong đổi.</summary>
        public static Vector2 Detail((Vector2 Center, double Angle, double Width, double Height) before, (Vector2 Center, double Angle, double Width, double Height) after, double magnification)
        {
            if (Math.Abs(Angles.Near(after.Angle, before.Angle) - before.Angle) > 1e-6)
            {
                return Vector2.Zero;
            }

            Vector2 u = Angles.Direction(after.Angle), moved = after.Center - before.Center;
            double x = moved.Dot(u), y = moved.Dot(u.PerpendicularLeft());
            bool OneEdgeStays(double shift, double grow) => Math.Min(Math.Abs(shift - grow), Math.Abs(shift + grow)) <= CutShape.Slack;
            return Math.Max(Math.Abs(x), Math.Abs(y)) > Still && OneEdgeStays(x, (after.Width - before.Width) / 2) && OneEdgeStays(y, (after.Height - before.Height) / 2)
                ? new Vector2(-x * magnification, -y * magnification) : Vector2.Zero;
        }
    }

    /// <summary>Kéo đường cắt trên mặt bằng bằng tay nắm / STRETCH: mặt cắt đi theo đúng đường mới (AGENTS mục 32 "tay cầm của hình"). Thuần — test <c>ViewFrameTests</c>.</summary>
    public static class CutShape
    {
        /// <summary>Đoạn cắt ngắn nhất còn nhận (mm); kéo ngắn hơn hoặc quay ngược → không nhận.</summary>
        public const double MinLength = 10;

        /// <summary>Lệch chừng này (mm) vẫn là một chỗ.</summary>
        public const double Slack = 0.5;

        /// <summary>
        /// Các đỉnh mới khi các đỉnh <paramref name="moved"/> đi <paramref name="offset"/>. Đường thẳng: đầu nào kéo thì đi tự do. Đường gãy: đoạn nào vẫn song song / vuông góc như cũ — đỉnh kéo đi
        /// thì đỉnh bên cạnh trượt theo cho vừa (như kéo góc nhà). Không nhận được → null.
        /// </summary>
        public static List<Vector2>? Pull(IReadOnlyList<Vector2> path, ICollection<int> moved, Vector2 offset)
        {
            if (path is null || path.Count < 2 || moved is null)
            {
                return null;
            }

            if (moved.Count >= path.Count)
            {
                return path.Select(p => p + offset).ToList();
            }

            if (path.Count == 2)
            {
                List<Vector2> line = path.Select((p, i) => moved.Contains(i) ? p + offset : p).ToList();
                return line[0].DistanceTo(line[1]) < MinLength ? null : line;
            }

            Vector2 u = SectionPaths.Direction(path);
            Vector2 n = u.PerpendicularLeft();
            var along = new double[path.Count];
            var across = new double[path.Count];
            foreach (int i in moved.Where(i => i >= 0 && i < path.Count))
            {
                along[i] = offset.Dot(u);
                across[i] = offset.Dot(n);
            }

            // Đoạn dọc phương đầu: hai đỉnh cùng dời ngang; đoạn vuông góc: hai đỉnh cùng dời dọc.
            for (int i = 0; i + 1 < path.Count; i++)
            {
                double[] shared = IsLeg(path, i, u) ? across : along;
                int from = moved.Contains(i) ? i : moved.Contains(i + 1) ? i + 1 : -1;
                if (from >= 0)
                {
                    shared[i] = shared[i + 1] = shared[from];
                }
            }

            List<Vector2> pulled = path.Select((p, i) => p + (u * along[i]) + (n * across[i])).ToList();
            for (int i = 0; i + 1 < pulled.Count; i++)
            {
                if (IsLeg(path, i, u) && (pulled[i + 1] - pulled[i]).Dot(u) < MinLength)
                {
                    return null;
                }
            }

            return SectionPaths.Orthogonalize(pulled); // chỗ gãy kéo hết → hai đoạn nhập một
        }

        /// <summary>Kéo giữa một đoạn (đỉnh <paramref name="index"/> → đỉnh sau): đoạn đó chỉ dời ngang với chính nó, hai đoạn bên dài ra / ngắn lại.</summary>
        public static List<Vector2>? PullSegment(IReadOnlyList<Vector2> path, int index, Vector2 offset)
        {
            if (path is null || index < 0 || index + 1 >= path.Count)
            {
                return null;
            }

            Vector2 across = (path[index + 1] - path[index]).Normalized().PerpendicularLeft();
            return Pull(path, new[] { index, index + 1 }, across * offset.Dot(across));
        }

        /// <summary>Tư thế của ký hiệu theo các đỉnh mới: gốc ở đỉnh đầu, trục X dọc đoạn đầu; cỡ chữ và lật / không lật giữ như <paramref name="before"/>.</summary>
        public static BlockPose Pose(IReadOnlyList<Vector2> path, BlockPose before)
        {
            Vector2 u = SectionPaths.Direction(path);
            Vector2 side = before.Mirrored ? u.PerpendicularLeft() * -1 : u.PerpendicularLeft();
            return new BlockPose(path[0], u * before.Y.Length, side * before.Y.Length);
        }

        /// <summary>Các đỉnh theo toạ độ khối; đường thẳng cũng có hai đỉnh.</summary>
        public static List<Vector2> Local(SectionCut cut) =>
            cut.LocalPath.Count >= 3 ? cut.LocalPath : new List<Vector2> { Vector2.Zero, new Vector2(cut.Length, 0) };

        /// <summary>Nét đường cắt trong khối khác số liệu: người dùng vừa kéo chỗ gãy, hoặc sửa nét khi mở khối.</summary>
        /// <param name="drawn">Đỉnh đọc từ nét trong khối; null = không đọc được, theo số liệu.</param>
        public static bool Redrawn(SectionCut cut, IReadOnlyList<Vector2>? drawn)
        {
            List<Vector2> path = Local(cut);
            return drawn != null && drawn.Count >= 2 && (drawn.Count != path.Count || drawn.Where((p, i) => p.DistanceTo(path[i]) > Slack).Any());
        }

        /// <summary>
        /// Nhận hình đang thấy của ký hiệu: kéo đầu (bản chèn giãn một chiều), kéo chỗ gãy, sửa nét trong khối → dài, các đỉnh ghi vào <paramref name="cut"/>. Phóng đều (SCALE) không
        /// thuộc loại này: chữ to theo, ký hiệu giữ nguyên độ phóng.
        /// </summary>
        /// <returns>Tư thế mới của ký hiệu, hai chiều một cỡ; null = không có gì phải nhận.</returns>
        public static BlockPose? Take(SectionCut cut, BlockPose seen, IReadOnlyList<Vector2>? drawn)
        {
            bool redrawn = Redrawn(cut, drawn);
            if (!redrawn && seen.Uniform)
            {
                return null;
            }

            List<Vector2> path = SectionPaths.Orthogonalize((redrawn ? drawn! : Local(cut)).Select(seen.Apply).ToList());
            if (path.Count < 2)
            {
                return null;
            }

            BlockPose pose = Pose(path, seen);
            List<Vector2> local = path.Select(pose.Local).ToList();
            bool stepped = SectionPaths.IsStepped(local);
            (Vector2 start, Vector2 end) = stepped ? SectionPaths.Equivalent(local) : (local[0], local[1]);
            cut.Path = stepped ? local.SelectMany(p => new[] { p.X, p.Y }).ToList() : new List<double>();
            cut.Length = start.DistanceTo(end);
            return pose;
        }

        private static bool IsLeg(IReadOnlyList<Vector2> path, int index, Vector2 u)
        {
            Vector2 delta = path[index + 1] - path[index];
            return Math.Abs(delta.Dot(u)) >= Math.Abs(delta.Cross(u));
        }
    }

    /// <summary>Kéo góc, cạnh khung vùng trích: trích đoạn lấy đúng vùng mới. Thuần — test <c>ViewFrameTests</c>.</summary>
    public static class CalloutShape
    {
        /// <summary>Khung theo toạ độ khối (gốc ở tâm).</summary>
        public static (Vector2 Min, Vector2 Max) Local(CalloutBoundary callout)
        {
            var half = new Vector2(callout.Width / 2, callout.Height / 2);
            return (half * -1, half);
        }

        /// <summary>Khung trong khối khác số liệu: người dùng đã kéo nét khung khi mở khối.</summary>
        public static bool Redrawn(CalloutBoundary callout, (Vector2 Min, Vector2 Max)? drawn)
        {
            (Vector2 min, Vector2 max) = Local(callout);
            return drawn is { } now && (now.Min.DistanceTo(min) > CutShape.Slack || now.Max.DistanceTo(max) > CutShape.Slack);
        }

        /// <summary>Nhận hình đang thấy: rộng, cao mới ghi vào <paramref name="callout"/>. Trả tư thế mới của khung (gốc ở tâm mới, hai chiều một cỡ); null = không có gì phải nhận.</summary>
        /// <param name="before">Tư thế lúc tool ghi lần cuối: cỡ vòng tên giữ như vậy; null = bản vẽ cũ.</param>
        /// <param name="pulled">Vừa kéo bằng tay nắm hay STRETCH: kéo góc làm hai chiều giãn bằng nhau vẫn là kéo, không phải phóng cả ký hiệu.</param>
        public static BlockPose? Take(CalloutBoundary callout, BlockPose seen, BlockPose? before, bool pulled, (Vector2 Min, Vector2 Max)? drawn)
        {
            double size = seen.Uniform && !pulled ? seen.Size : before?.Size ?? Math.Min(seen.X.Length, seen.Y.Length);
            bool redrawn = Redrawn(callout, drawn);
            if (!redrawn && seen.Uniform && Math.Abs(seen.Size - size) <= 1e-6 * size)
            {
                return null;
            }

            (Vector2 min, Vector2 max) = redrawn ? drawn!.Value : Local(callout);
            double width = (max.X - min.X) * seen.X.Length / size, height = (max.Y - min.Y) * seen.Y.Length / size;
            if (width < CutShape.MinLength || height < CutShape.MinLength)
            {
                return null;
            }

            callout.Width = width;
            callout.Height = height;
            return new BlockPose(seen.Apply((min + max) * 0.5), seen.X.Normalized() * size, seen.Y.Normalized() * size);
        }
    }
}
