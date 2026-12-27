using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Một nguồn cạnh (mặt / đầu tường) bị dời song song.</summary>
    public sealed class WallRegionShift
    {
        public WallRegionShift(string wallId, string role, double distance, Segment2 edge = default)
        {
            WallId = wallId;
            Role = role;
            Distance = distance;
            Edge = edge;
        }

        public string WallId { get; }

        /// <summary><see cref="WallRegionRoles"/>.</summary>
        public string Role { get; }

        /// <summary>Dời ra NGOÀI vùng (mm, dương = vùng to ra: tường dày lên / dài ra), âm = vào trong.</summary>
        public double Distance { get; }

        /// <summary>Cạnh lúc vẽ (đầu tường: để biết đầu nào / má cửa).</summary>
        public Segment2 Edge { get; }
    }

    /// <summary>Kết quả đọc một vòng vùng gộp đã bị sửa.</summary>
    public sealed class WallRegionEdit
    {
        public bool Unchanged { get; set; }

        /// <summary>Cả vòng dời / xoay / lật / phóng đều nguyên khối (MOVE / ROTATE / MIRROR / SCALE) — <see cref="Map"/>.</summary>
        public bool Moved { get; set; }

        public Vector2 Translation { get; set; }

        /// <summary>Góc xoay (radian, ngược chiều kim) quanh <see cref="Pivot"/> (đỉnh đầu lúc vẽ); 0 = chỉ dời.</summary>
        public double Rotation { get; set; }

        public Vector2 Pivot { get; set; }

        /// <summary>Phép dời có LẬT (MIRROR — 02/12): lật trục y quanh <see cref="Pivot"/> trước khi xoay.</summary>
        public bool Mirrored { get; set; }

        /// <summary>Phóng to / nhỏ đều mấy lần (SCALE — 25/12); 1 = giữ cỡ.</summary>
        public double Scale { get; set; } = 1;

        public List<WallRegionShift> Shifts { get; } = new List<WallRegionShift>();

        /// <summary>Không hiểu được (thêm / bớt đỉnh, cạnh xiên, một mặt dời không đều) → giữ hình đối tác, báo.</summary>
        public bool Unknown => Reason.Length > 0;

        public string Reason { get; set; } = string.Empty;

        /// <summary>Phép dời / xoay / lật / phóng của vòng (chỉ có nghĩa khi <see cref="Moved"/>).</summary>
        public Vector2 Map(Vector2 point) =>
            Pivot + Translation + (WallRegionEdits.Rotate(Mirrored ? WallRegionEdits.Flip(point - Pivot) : point - Pivot, Rotation) * Scale);
    }

    /// <summary>
    /// Hiểu lại vòng vùng gộp bị sửa bằng grip / STRETCH / MOVE / ROTATE (ADR-0021 — "dò cạnh → tường"): so đỉnh hiện tại với đỉnh lúc vẽ (cùng số đỉnh, cùng thứ tự). Cạnh
    /// dời song song → nguồn của cạnh (mặt trái / phải / đầu tường) dời một khoảng; mọi đỉnh theo cùng một phép dời / xoay → dời / xoay cả vùng; còn lại → không hiểu.
    /// Thuần — test <c>WallRegionTests</c>, <c>WallRegionApplyTests</c>.
    /// </summary>
    public static class WallRegionEdits
    {
        /// <summary>Lệch dưới mức này (mm) coi như không đổi.</summary>
        public const double Tolerance = 0.5;

        /// <summary>Cạnh lệch góc quá mức này (radian) → không còn song song.</summary>
        public const double AngleTolerance = 1e-3;

        private const double BulgeTolerance = 1e-6;

        /// <summary>
        /// Vòng như tool VẼ ra (polyline có cung: <see cref="ArcFit.Compress"/> gom dây cung thành cung) + nguồn từng cạnh; <paramref name="bulges"/> từng đỉnh.
        /// </summary>
        public static WallRegionLoop Drawn(WallRegionLoop original, out List<double> bulges)
        {
            List<BulgePoint> compressed = ArcFit.Compress(original.Points, !original.Open);
            var points = new List<Vector2>();
            var sources = new List<string>();
            bulges = new List<double>();
            int cursor = 0;
            foreach (BulgePoint vertex in compressed)
            {
                int index = cursor;
                while (index < original.Points.Count && !original.Points[index].IsEqualTo(vertex.Point))
                {
                    index++;
                }

                if (index >= original.Points.Count)
                {
                    index = cursor; // không tìm thấy (không xảy ra với Compress) — giữ nguồn liền trước
                }
                else
                {
                    cursor = index + 1;
                }

                points.Add(vertex.Point);
                sources.Add(index < original.Sources.Count ? original.Sources[index] : string.Empty);
                bulges.Add(vertex.Bulge);
            }

            return new WallRegionLoop(points, sources, original.IsHole, original.Open);
        }

        /// <summary>So polyline vòng hiện tại (đỉnh + bulge) với vòng lúc vẽ. Có cung → chỉ hiểu dời / xoay cả vòng.</summary>
        public static WallRegionEdit InterpretDrawn(WallRegionLoop original, IReadOnlyList<BulgePoint> current)
        {
            WallRegionLoop drawn = Drawn(original, out List<double> bulges);
            List<BulgePoint> now = (current ?? Array.Empty<BulgePoint>()).ToList();
            if (!original.Open && now.Count > 1 && now[0].Point.DistanceTo(now[now.Count - 1].Point) <= Tolerance)
            {
                now.RemoveAt(now.Count - 1); // polyline kín vẽ lặp đỉnh đầu
            }

            bool arcs = bulges.Any(b => Math.Abs(b) > BulgeTolerance) || now.Any(v => Math.Abs(v.Bulge) > BulgeTolerance);
            if (!arcs)
            {
                return Interpret(drawn, now.Select(v => v.Point).ToList());
            }

            var edit = new WallRegionEdit();
            if (now.Count != drawn.Points.Count)
            {
                edit.Reason = $"Số đỉnh đổi ({drawn.Points.Count} → {now.Count}).";
                return edit;
            }

            if (Enumerable.Range(0, now.Count).Any(i => Math.Abs(now[i].Bulge - bulges[i]) > 1e-4)
                && Enumerable.Range(0, now.Count).Any(i => Math.Abs(now[i].Bulge + bulges[i]) > 1e-4)) // lật (MIRROR): mọi cung đổi dấu
            {
                edit.Reason = "Vùng có đoạn cong bị sửa — chỉ hiểu dời / xoay cả vùng.";
                return edit;
            }

            bool flipped = Enumerable.Range(0, now.Count).Any(i => Math.Abs(now[i].Bulge - bulges[i]) > 1e-4);
            if (!Rigid(drawn.Points, now.Select(v => v.Point).ToList(), !original.Open, edit) || edit.Mirrored != flipped)
            {
                edit.Reason = "Vùng có đoạn cong bị sửa — chỉ hiểu dời / xoay cả vùng.";
            }

            return edit;
        }

        public static WallRegionEdit Interpret(WallRegionLoop original, IReadOnlyList<Vector2> current)
        {
            var edit = new WallRegionEdit();
            List<Vector2> now = Polyline2.RemoveDuplicates(current ?? Array.Empty<Vector2>(), !original.Open);
            List<Vector2> was = original.Points;
            if (now.Count != was.Count)
            {
                edit.Reason = $"Số đỉnh đổi ({was.Count} → {now.Count}).";
                return edit;
            }

            if (Rigid(was, now, !original.Open, edit))
            {
                return edit;
            }

            // Biên ngoài ngược chiều kim đồng hồ → ngoài là bên phải cạnh; lỗ cùng chiều → ngoài vùng (trong lỗ) cũng bên phải.
            // Mặt tường: MỌI cạnh cùng nguồn (kể cả cạnh không dời = 0) phải dời bằng nhau — mặt bị chữ T / cột chia đôi mà chỉ kéo một đoạn → không hiểu;
            // đầu tường / má cửa: từng cạnh riêng.
            int n = was.Count;
            int edges = original.EdgeCount;
            var shifts = new Dictionary<string, (string Source, Segment2 Edge, List<double> Distances)>(StringComparer.Ordinal);
            for (int i = 0; i < edges; i++)
            {
                var before = new Segment2(was[i], was[(i + 1) % n]);
                var after = new Segment2(now[i], now[(i + 1) % n]);
                double distance = 0;
                if (before.Start.DistanceTo(after.Start) > Tolerance || before.End.DistanceTo(after.End) > Tolerance)
                {
                    if (before.Vector.Length <= Tolerance || after.Vector.Length <= Tolerance)
                    {
                        edit.Reason = "Có cạnh bị kéo về một điểm.";
                        return edit;
                    }

                    double angle = Math.Abs(Math.Atan2(before.Direction.Cross(after.Direction), before.Direction.Dot(after.Direction)));
                    if (angle > AngleTolerance)
                    {
                        edit.Reason = "Có cạnh bị kéo xiên (không còn song song mặt tường cũ).";
                        return edit;
                    }

                    distance = (after.Start - before.Start).Dot(-before.LeftNormal);
                    if (Math.Abs(distance) <= Tolerance)
                    {
                        distance = 0; // cạnh chỉ dài / ngắn ra do cạnh bên cạnh dời
                    }
                }

                string source = i < original.Sources.Count ? original.Sources[i] : string.Empty;
                bool end = WallRegionRoles.Parse(source).Role == WallRegionRoles.End;
                if (end && distance == 0)
                {
                    continue;
                }

                string key = end ? source + "#" + i : source;
                if (!shifts.TryGetValue(key, out var entry))
                {
                    entry = (source, before, new List<double>());
                    shifts[key] = entry;
                }

                entry.Distances.Add(distance);
            }

            foreach (var shift in shifts.Values)
            {
                if (shift.Distances.All(d => d == 0))
                {
                    continue;
                }

                if (shift.Distances.Max() - shift.Distances.Min() > Tolerance)
                {
                    edit.Reason = "Một mặt tường bị dời không đều (đoạn dời, đoạn không).";
                    edit.Shifts.Clear();
                    return edit;
                }

                (string wallId, string role) = WallRegionRoles.Parse(shift.Source);
                edit.Shifts.Add(new WallRegionShift(wallId, role, shift.Distances.Average(), shift.Edge));
            }

            edit.Unchanged = edit.Shifts.Count == 0;
            return edit;
        }

        /// <summary>Xoay véc-tơ <paramref name="angle"/> radian ngược chiều kim.</summary>
        public static Vector2 Rotate(Vector2 v, double angle) =>
            new Vector2((v.X * Math.Cos(angle)) - (v.Y * Math.Sin(angle)), (v.X * Math.Sin(angle)) + (v.Y * Math.Cos(angle)));

        /// <summary>Lật qua trục x.</summary>
        internal static Vector2 Flip(Vector2 v) => new Vector2(v.X, -v.Y);

        /// <summary>
        /// Mọi đỉnh theo cùng một phép dời / xoay, có khi kèm lật (MIRROR) hay phóng đều (SCALE) → ghi vào <paramref name="edit"/> (Unchanged / Moved). Thử lần lượt từ phép đơn giản: hình
        /// đối xứng khớp nhiều phép thì lấy phép ít đổi nhất. Nét hở (lớp trát rời) không xét phóng: một đoạn thẳng dài ra cũng "khớp" phép phóng.
        /// </summary>
        private static bool Rigid(IReadOnlyList<Vector2> was, IReadOnlyList<Vector2> now, bool closed, WallRegionEdit edit)
        {
            int n = was.Count;
            if (n == 0 || now.Count != n)
            {
                return false;
            }

            // Góc theo cạnh dài nhất (chính xác nhất).
            int longest = Enumerable.Range(0, n).OrderByDescending(i => was[(i + 1) % n].DistanceTo(was[i])).First();
            Vector2 before = was[(longest + 1) % n] - was[longest];
            Vector2 after = now[(longest + 1) % n] - now[longest];
            bool measured = before.Length > Tolerance && after.Length > Tolerance;
            double ratio = measured && closed && n > 2 ? after.Length / before.Length : 1;
            Vector2 pivot = was[0];
            Vector2 translation = now[0] - was[0];
            foreach (double scale in Math.Abs(ratio - 1) > 1e-6 ? new[] { 1, ratio } : new[] { 1.0 })
            {
                foreach (bool mirrored in new[] { false, true })
                {
                    Vector2 edge = mirrored ? Flip(before) : before;
                    double rotation = measured ? Math.Atan2(edge.Cross(after), edge.Dot(after)) : 0;
                    if (!mirrored && Math.Abs(rotation) <= AngleTolerance)
                    {
                        rotation = 0;
                    }

                    if (Enumerable.Range(0, n).Any(i =>
                        (pivot + translation + (Rotate(mirrored ? Flip(was[i] - pivot) : was[i] - pivot, rotation) * scale)).DistanceTo(now[i]) > Tolerance))
                    {
                        continue;
                    }

                    if (!mirrored && scale == 1 && rotation == 0 && translation.Length <= Tolerance)
                    {
                        edit.Unchanged = true;
                        return true;
                    }

                    edit.Moved = true;
                    edit.Mirrored = mirrored;
                    edit.Scale = scale;
                    edit.Translation = translation;
                    edit.Rotation = rotation;
                    edit.Pivot = pivot;
                    return true;
                }
            }

            return false;
        }
    }
}
