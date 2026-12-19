using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Hình mặt bằng của một hốc (toạ độ cục bộ): vùng che VỪA KHÍT hốc (chỉ cho nét trong xref / block — không lòi ra ngoài mặt tường, người dùng 18/12), nét tường cắt quanh hốc (nét
    /// CAD: hai má + đáy, hốc xuyên hai má), polyline kín nét thấy của bậu hốc.
    /// </summary>
    public sealed class NichePlan
    {
        public List<Vector2> Mask { get; } = new List<Vector2>();

        public List<List<Vector2>> Cut { get; } = new List<List<Vector2>>();

        public List<Vector2> Seen { get; } = new List<Vector2>();
    }

    /// <summary>Một hốc bị đường cắt mặt cắt đi qua (chỉ dùng lúc dựng mặt cắt).</summary>
    public sealed class NicheCutHit
    {
        public NicheCutHit(WallNicheHost host, double depth, Vector2 face, Vector2 inward)
        {
            Host = host;
            Depth = depth;
            Face = face;
            Inward = inward;
        }

        public WallNicheHost Host { get; }

        /// <summary>Sâu của hốc tại chỗ cắt (mm, vuông góc mặt tường; hốc tự do sâu khác nhau theo chỗ).</summary>
        public double Depth { get; }

        /// <summary>Điểm trên mặt tường có hốc, ngay chỗ cắt.</summary>
        public Vector2 Face { get; }

        /// <summary>Hướng vào trong tường (đơn vị).</summary>
        public Vector2 Inward { get; }
    }

    /// <summary>Luật hốc tường — thuần, test <c>NicheRulesTests</c>. Spec <c>docs/specs/walls/niche.md</c>.</summary>
    public static class NicheRules
    {
        public const double DefaultWidth = 600;
        public const double DefaultDepth = 100;
        public const double DefaultSill = 900;
        public const double DefaultHeight = 600;

        /// <summary>Kích thước nhỏ nhất (mm).</summary>
        public const double MinSize = 10;

        /// <summary>Miệng hốc cách mặt tường tối đa (mm) để coi là hốc của tường đó.</summary>
        public const double HostTolerance = 30;

        /// <summary>Sai số bắt nét mặt tường khi cắt / nối nét CAD ở miệng hốc (mm).</summary>
        public const double CadTolerance = 1;

        /// <summary>Kẹp số về khoảng hợp lệ; hốc tự do: rộng / sâu đọc lại từ hình.</summary>
        public static WallNiche Normalize(WallNiche niche)
        {
            if (niche is null)
            {
                throw new ArgumentNullException(nameof(niche));
            }

            if (niche.IsFree)
            {
                List<NichePoint> shape = niche.Shape!;
                niche.Width = Math.Max(MinSize, shape[shape.Count - 1].X - shape[0].X);
                niche.Depth = Math.Max(MinSize, shape.Max(p => p.Y));
            }
            else
            {
                niche.Shape = null;
            }

            niche.Width = Clean(niche.Width, DefaultWidth);
            niche.Depth = Clean(niche.Depth, DefaultDepth);
            niche.Height = Clean(niche.Height, DefaultHeight);
            niche.Sill = double.IsNaN(niche.Sill) || double.IsInfinity(niche.Sill) ? DefaultSill : Math.Max(0, niche.Sill);
            niche.Thickness = double.IsNaN(niche.Thickness) || niche.Thickness < 0 ? 0 : niche.Thickness;
            return niche;
        }

        /// <summary>Sửa đỉnh hốc: bậu giữ, cao = đỉnh − bậu (≥ <see cref="MinSize"/>).</summary>
        public static void SetTop(WallNiche niche, double top)
        {
            if (niche is null)
            {
                throw new ArgumentNullException(nameof(niche));
            }

            niche.Height = Math.Max(MinSize, top - niche.Sill);
        }

        /// <summary>Sâu ≥ bề dày tường → hốc xuyên (câu 3). Bề dày chưa biết (≤ 0) → không xuyên.</summary>
        public static bool Through(WallNiche niche, double thickness) =>
            niche != null && thickness > MinSize && niche.Depth >= thickness - Tolerance.Draft;

        /// <summary>Đường bao cục bộ (vòng kín, bắt đầu ở mép đầu miệng hốc): chữ nhật hoặc hình tự do; hốc xuyên (biết bề dày) → chữ nhật rộng × dày.</summary>
        public static List<Vector2> Outline(WallNiche niche)
        {
            if (niche is null)
            {
                throw new ArgumentNullException(nameof(niche));
            }

            if (Through(niche, niche.Thickness) && !niche.IsFree)
            {
                return Rect(niche.Width, niche.Thickness);
            }

            if (niche.IsFree)
            {
                return niche.Shape!.Select(p => new Vector2(p.X, Math.Max(0, p.Y))).ToList();
            }

            return Rect(niche.Width, niche.Depth);
        }

        /// <summary>Sâu lớn nhất của hốc tại vị trí <paramref name="along"/> dọc miệng (0 ngoài miệng hốc).</summary>
        public static double DepthAt(WallNiche niche, double along)
        {
            if (niche is null || along <= Tolerance.Length || along >= niche.Width - Tolerance.Length)
            {
                return 0;
            }

            if (!niche.IsFree)
            {
                return niche.Depth;
            }

            double best = 0;
            List<Vector2> loop = Outline(niche);
            for (int i = 0; i < loop.Count; i++)
            {
                Vector2 a = loop[i];
                Vector2 b = loop[(i + 1) % loop.Count];
                if ((a.X - along) * (b.X - along) > 0 || Math.Abs(b.X - a.X) < Tolerance.Length)
                {
                    if (Math.Abs(a.X - along) < Tolerance.Length)
                    {
                        best = Math.Max(best, a.Y);
                    }

                    continue;
                }

                double t = (along - a.X) / (b.X - a.X);
                best = Math.Max(best, a.Y + ((b.Y - a.Y) * t));
            }

            return best;
        }

        /// <summary>
        /// Hình mặt bằng cục bộ (câu 2 + sửa sau demo 18/12): luôn khoét — vùng che phủ lòng hốc + nét mặt tường ở miệng; nét tường cắt = hai má + đáy (hốc xuyên: chỉ hai má);
        /// polyline kín nét thấy = bậu hốc nhìn từ trên (hốc xuyên: phủ hết bề dày).
        /// </summary>
        public static NichePlan Plan(WallNiche niche)
        {
            var plan = new NichePlan();
            List<Vector2> outline = Outline(niche);
            plan.Seen.AddRange(outline);
            bool through = Through(niche, niche.Thickness) && !niche.IsFree;
            double w = niche.Width;
            plan.Mask.AddRange(outline); // vừa khít hốc (lượt 6: vùng che nới 20 mm ra ngoài mặt tường làm hốc "lòi ra")
            if (through)
            {
                double t = niche.Thickness;
                plan.Cut.Add(new List<Vector2> { new Vector2(0, 0), new Vector2(0, t) });
                plan.Cut.Add(new List<Vector2> { new Vector2(w, 0), new Vector2(w, t) });
                return plan;
            }

            plan.Cut.Add(outline.ToList());
            return plan;
        }

        /// <summary>
        /// Khung hốc từ hai điểm miệng + điểm lấy độ sâu (phím V): miệng a → b, sâu = khoảng cách <paramref name="probe"/> tới đường miệng, vào tường về phía điểm đó. Trả gốc
        /// (mép đầu, để phía trong nằm bên TRÁI hướng), hướng, rộng, sâu; hai điểm trùng → null.
        /// </summary>
        public static (Vector2 Origin, Vector2 Dir, double Width, double Depth)? Frame(Vector2 a, Vector2 b, Vector2 probe)
        {
            double width = a.DistanceTo(b);
            if (width < MinSize)
            {
                return null;
            }

            Vector2 dir = (b - a) / width;
            double side = dir.Cross(probe - a);
            double depth = Math.Max(MinSize, Math.Abs(side));
            return side >= 0 ? (a, dir, width, depth) : (b, -dir, width, depth);
        }

        /// <summary>
        /// Hốc từ chuỗi nét người dùng vẽ (phím N): hai đầu chuỗi = hai mép miệng hốc trên mặt tường, phần giữa đi vào tường. Hình quay về phía TRÁI hướng miệng (đảo chuỗi nếu
        /// cần). Chuỗi kín / hai đầu trùng / không có chiều sâu → null.
        /// </summary>
        public static (Vector2 Origin, Vector2 Dir, List<NichePoint> Shape)? FromChain(IReadOnlyList<Vector2> chain)
        {
            if (chain is null || chain.Count < 3)
            {
                return null;
            }

            List<Vector2> points = chain.ToList();
            Vector2 a = points[0];
            Vector2 b = points[points.Count - 1];
            double width = a.DistanceTo(b);
            if (width < MinSize)
            {
                return null;
            }

            Vector2 dir = (b - a) / width;
            double area = points.Skip(1).Take(points.Count - 2).Sum(p => dir.Cross(p - a));
            if (area < 0)
            {
                points.Reverse();
                a = points[0];
                dir = -dir;
            }

            Vector2 inward = dir.PerpendicularLeft();
            var shape = points.Select(p => new NichePoint(Math.Round((p - a).Dot(dir), 3), Math.Round((p - a).Dot(inward), 3))).ToList();
            shape[0] = new NichePoint(0, 0);
            shape[shape.Count - 1] = new NichePoint(Math.Round(width, 3), 0);
            if (shape.Max(p => p.Y) < MinSize)
            {
                return null;
            }

            return (a, dir, shape);
        }

        /// <summary>
        /// Nối các nét người dùng chọn (phím N — Line / Pline / Arc đã đổi ra điểm) thành MỘT chuỗi hở theo đầu mút (sai số <paramref name="tolerance"/>): nét nào cũng phải nối vào
        /// chuỗi. Rẽ nhánh / rời / khép kín → null.
        /// </summary>
        public static List<Vector2>? Chain(IReadOnlyList<IReadOnlyList<Vector2>> pieces, double tolerance = 1)
        {
            List<List<Vector2>> left = (pieces ?? Array.Empty<IReadOnlyList<Vector2>>()).Where(p => p != null && p.Count >= 2).Select(p => p.ToList()).ToList();
            if (left.Count == 0)
            {
                return null;
            }

            var chain = new List<Vector2>(left[0]);
            left.RemoveAt(0);
            while (left.Count > 0)
            {
                bool joined = false;
                for (int i = 0; i < left.Count && !joined; i++)
                {
                    List<Vector2> piece = left[i];
                    if (piece[0].DistanceTo(chain[chain.Count - 1]) <= tolerance)
                    {
                        chain.AddRange(piece.Skip(1));
                    }
                    else if (piece[piece.Count - 1].DistanceTo(chain[chain.Count - 1]) <= tolerance)
                    {
                        chain.AddRange(Enumerable.Reverse(piece).Skip(1));
                    }
                    else if (piece[piece.Count - 1].DistanceTo(chain[0]) <= tolerance)
                    {
                        chain.InsertRange(0, piece.Take(piece.Count - 1));
                    }
                    else if (piece[0].DistanceTo(chain[0]) <= tolerance)
                    {
                        chain.InsertRange(0, Enumerable.Reverse(piece).Take(piece.Count - 1));
                    }
                    else
                    {
                        continue;
                    }

                    left.RemoveAt(i);
                    joined = true;
                }

                if (!joined)
                {
                    return null;
                }
            }

            return chain.Count >= 3 && chain[0].DistanceTo(chain[chain.Count - 1]) > tolerance ? chain : null;
        }

        /// <summary>
        /// Rê hốc dọc một mặt tường dài <paramref name="faceLength"/> (jig): tâm theo con trỏ <paramref name="along"/>, kẹp trong mặt; gần giữa (≤ max(15 % rộng, 100)) → hút giữa
        /// (dim "EQ"). Trả vị trí mép đầu hốc trên mặt + có đang ở giữa không. Mặt ngắn hơn hốc → hốc nằm giữa mặt.
        /// </summary>
        public static (double Start, bool Centered) Slide(double faceLength, double along, double width, double step = 0)
        {
            double middle = faceLength / 2;
            if (faceLength <= width + Tolerance.Length)
            {
                return (middle - (width / 2), true);
            }

            double snap = Math.Max(width * 0.15, 100);
            if (Math.Abs(along - middle) <= snap)
            {
                return (middle - (width / 2), true);
            }

            double center = Math.Min(Math.Max(along, width / 2), faceLength - (width / 2));
            double start = center - (width / 2);
            if (step > Tolerance.Length)
            {
                // Số trên dim tạm khớp bước kéo, làm tròn theo nách GẦN (AGENTS mục 19 — như đặt cửa).
                double before = start;
                double after = faceLength - start - width;
                start = before <= after
                    ? Math.Round(before / step) * step
                    : faceLength - width - (Math.Round(after / step) * step);
                start = Math.Min(Math.Max(start, 0), faceLength - width);
            }

            return (start, false);
        }

        /// <summary>Khoảng hở hai bên hốc trên mặt <paramref name="face"/> (dim tạm tới hai đầu mặt): (đầu mặt → mép hốc gần đầu, mép hốc kia → cuối mặt).</summary>
        public static (double Before, double After) Clearances(Segment2 face, Vector2 origin, Vector2 dir, double width)
        {
            Vector2 along = face.Direction;
            double sa = (origin - face.Start).Dot(along);
            double sb = (origin + (dir * width) - face.Start).Dot(along);
            return (Math.Min(sa, sb), face.Length - Math.Max(sa, sb));
        }

        /// <summary>
        /// Mép đầu hốc trên mặt dài <paramref name="faceLength"/> khi người dùng gõ khoảng hở <paramref name="value"/> từ đầu mặt (<paramref name="fromStart"/>) hoặc từ cuối mặt (phím Tab trên
        /// dim tạm). Âm / không vừa → null.
        /// </summary>
        public static double? AtClearance(double faceLength, double width, double value, bool fromStart)
        {
            if (value < -Tolerance.Length || width < MinSize || value + width > faceLength + Tolerance.Length)
            {
                return null;
            }

            double start = fromStart ? value : faceLength - width - value;
            return Math.Min(Math.Max(start, 0), Math.Max(0, faceLength - width));
        }

        /// <summary>Gốc + hướng miệng hốc khi mép đầu cách đầu mặt <paramref name="start"/>, vào tường theo <paramref name="inward"/> (phía trong nằm bên TRÁI hướng — <see cref="PlacedNiche"/>).</summary>
        public static (Vector2 Origin, Vector2 Dir) Orient(Segment2 face, double start, double width, Vector2 inward)
        {
            Vector2 along = face.Direction;
            Vector2 a = face.Start + (along * start);
            Vector2 b = a + (along * width);
            return along.PerpendicularLeft().Dot(inward) > 0 ? (a, along) : (b, -along);
        }

        /// <summary>
        /// Đặt hốc trên mặt <paramref name="face"/> theo con trỏ (jig): vào tường ngược phía con trỏ (<paramref name="flip"/> = phím F), trượt dọc mặt (<see cref="Slide"/>). Trả gốc +
        /// hướng miệng sao cho phía trong nằm bên TRÁI hướng (quy ước <see cref="PlacedNiche"/>) + có đang hút giữa.
        /// </summary>
        public static (Vector2 Origin, Vector2 Dir, bool Centered) Place(Segment2 face, Vector2 cursor, double width, bool flip, double step = 0)
        {
            Vector2 inward = Inward(face, cursor, flip);
            (double start, bool centered) = Slide(face.Length, (cursor - face.Start).Dot(face.Direction), width, step);
            (Vector2 origin, Vector2 dir) = Orient(face, start, width, inward);
            return (origin, dir, centered);
        }

        /// <summary>
        /// Bề dày tường dưới miệng hốc a → b (nét CAD / nền đối tác — không có dữ liệu tường): khoảng tới nét song song gần nhất phía trong (<paramref name="inward"/>) có chồng lên
        /// miệng hốc, trong khoảng (<see cref="MinSize"/>, <paramref name="max"/>]. Không có → 0 (chưa biết: hốc không xuyên, không lật sang mặt kia được).
        /// </summary>
        public static double Opposite(Vector2 a, Vector2 b, Vector2 inward, IEnumerable<Segment2> lines, double max = 600)
        {
            double width = a.DistanceTo(b);
            if (width < MinSize || lines is null)
            {
                return 0;
            }

            Vector2 dir = (b - a) / width;
            double best = 0;
            foreach (Segment2 line in lines)
            {
                if (line.IsDegenerate || Math.Abs(dir.Cross(line.Direction)) > 0.02)
                {
                    continue;
                }

                double d = (line.Start - a).Dot(inward);
                if (d <= MinSize || d > max || (best > 0 && d >= best))
                {
                    continue;
                }

                double s0 = (line.Start - a).Dot(dir);
                double s1 = (line.End - a).Dot(dir);
                double overlap = Math.Min(width, Math.Max(s0, s1)) - Math.Max(0, Math.Min(s0, s1));
                if (overlap >= Math.Min(width, 50) - Tolerance.Length)
                {
                    best = d;
                }
            }

            return best;
        }

        /// <summary>Đường bao hốc trên bản vẽ (toạ độ thật) = đỉnh của polyline hốc: đỉnh đầu / cuối = hai mép miệng hốc, cạnh khép = miệng.</summary>
        public static List<Vector2> WorldOutline(PlacedNiche placed)
        {
            if (placed is null)
            {
                throw new ArgumentNullException(nameof(placed));
            }

            return placed.ToWorld(Outline(placed.Niche));
        }

        /// <summary>
        /// Đọc hốc từ đỉnh polyline hốc (người dùng có thể đã MOVE / ROTATE / MIRROR / kéo grip — AGENTS mục 29: tool nhận lại, không trả về): đỉnh đầu → đỉnh cuối = miệng hốc, phần giữa
        /// đi vào tường (<see cref="FromChain"/>). Bốn đỉnh vuông góc → hốc chữ nhật (rộng × sâu; hốc xuyên giữ số sâu đã nhập khi hình vẫn bằng bề dày tường); khác → hốc tự do. Thông số
        /// không thuộc hình (bậu, cao, lanh tô, mã, bề dày) lấy từ <paramref name="data"/>. Hình không thành hốc (ít hơn 3 đỉnh, miệng quá ngắn, không có chiều sâu) → null.
        /// </summary>
        public static (Vector2 Origin, Vector2 Dir, WallNiche Niche)? FromOutline(IReadOnlyList<Vector2> vertices, WallNiche data)
        {
            if (vertices is null || data is null)
            {
                return null;
            }

            var chain = new List<Vector2>();
            foreach (Vector2 p in vertices)
            {
                if (chain.Count == 0 || chain[chain.Count - 1].DistanceTo(p) > Tolerance.Length)
                {
                    chain.Add(p);
                }
            }

            if (chain.Count > 3 && chain[0].DistanceTo(chain[chain.Count - 1]) <= Tolerance.Length)
            {
                chain.RemoveAt(chain.Count - 1); // polyline vẽ khép bằng đỉnh trùng đỉnh đầu
            }

            if (!(FromChain(chain) is (Vector2 Origin, Vector2 Dir, List<NichePoint> Shape) read))
            {
                return null;
            }

            WallNiche niche = data.Clone();
            List<NichePoint> shape = read.Shape;
            if (IsRect(shape, out double width, out double depth))
            {
                bool keepThrough = !data.IsFree && data.Thickness > MinSize && Math.Abs(depth - data.Thickness) <= 0.5 && data.Depth >= data.Thickness - Tolerance.Draft;
                niche.Shape = null;
                niche.Width = width;
                niche.Depth = keepThrough ? data.Depth : depth;
            }
            else
            {
                niche.Shape = shape;
            }

            Normalize(niche);
            return (read.Origin, read.Dir, niche);
        }

        /// <summary>Hình cục bộ (0, 0) → (0, sâu) → (rộng, sâu) → (rộng, 0) (sai số 0,5 mm).</summary>
        public static bool IsRect(IReadOnlyList<NichePoint> shape, out double width, out double depth)
        {
            width = depth = 0;
            if (shape is null || shape.Count != 4)
            {
                return false;
            }

            const double tol = 0.5;
            width = shape[3].X;
            depth = shape[1].Y;
            return Math.Abs(shape[0].X) <= tol && Math.Abs(shape[0].Y) <= tol
                && Math.Abs(shape[1].X) <= tol && depth > MinSize
                && Math.Abs(shape[2].X - width) <= tol && Math.Abs(shape[2].Y - depth) <= tol
                && Math.Abs(shape[3].Y) <= tol && width > MinSize;
        }

        /// <summary>Hai vòng đỉnh trùng nhau (cùng thứ tự, sai số <paramref name="tolerance"/>) — hình hốc trên bản vẽ còn đúng như tool ghi lần trước.</summary>
        public static bool SameOutline(IReadOnlyList<Vector2>? a, IReadOnlyList<Vector2>? b, double tolerance = 0.5)
        {
            if (a is null || b is null || a.Count != b.Count)
            {
                return false;
            }

            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].DistanceTo(b[i]) > tolerance)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Chỗ cắt nét mặt tường CAD (người dùng chọn 18/12 "cắt nét mặt tường" — <see cref="NicheHosts.Cad"/>): miệng hốc trên mặt có hốc; hốc xuyên thêm đoạn đối diện trên mặt kia
        /// (cách đúng bề dày).
        /// </summary>
        public static List<Segment2> CadGaps(PlacedNiche placed)
        {
            if (placed is null)
            {
                throw new ArgumentNullException(nameof(placed));
            }

            var gaps = new List<Segment2> { new Segment2(placed.Origin, placed.End) };
            WallNiche niche = placed.Niche;
            if (!niche.IsFree && Through(niche, niche.Thickness))
            {
                Vector2 shift = placed.Inward * niche.Thickness;
                gaps.Add(new Segment2(placed.Origin + shift, placed.End + shift));
            }

            return gaps;
        }

        /// <summary>Nét tường cắt quanh hốc trên tường nét CAD (toạ độ thật): hai má + đáy (một nét liền); hốc xuyên: hai má.</summary>
        public static List<List<Vector2>> CadCuts(PlacedNiche placed)
        {
            if (placed is null)
            {
                throw new ArgumentNullException(nameof(placed));
            }

            return Plan(placed.Niche).Cut.Select(placed.ToWorld).ToList();
        }

        /// <summary>
        /// Nối lại hai mảnh nét mặt tường ở chỗ hốc cũ (dời / sửa / xóa hốc trên tường nét CAD): mảnh đầu có một đầu tại <paramref name="a"/>, mảnh sau có một đầu tại
        /// <paramref name="b"/> (đỉnh + bulge của đoạn tới đỉnh sau). Trả một chuỗi liền: mảnh đầu (đảo nếu cần để kết thúc ở a) → đoạn thẳng a → b → mảnh sau (đảo nếu cần); đỉnh a / b
        /// thẳng hàng giữa hai đoạn thẳng được bỏ. Một mảnh không chạm đúng điểm → null.
        /// </summary>
        public static List<(Vector2 Point, double Bulge)>? JoinPieces(IReadOnlyList<(Vector2 Point, double Bulge)> first, IReadOnlyList<(Vector2 Point, double Bulge)> second, Vector2 a,
            Vector2 b, double tolerance = CadTolerance)
        {
            if (first is null || second is null || first.Count < 2 || second.Count < 2)
            {
                return null;
            }

            List<(Vector2 Point, double Bulge)> head = first.ToList();
            if (head[head.Count - 1].Point.DistanceTo(a) > tolerance)
            {
                if (head[0].Point.DistanceTo(a) > tolerance)
                {
                    return null;
                }

                head = Reverse(head);
            }

            List<(Vector2 Point, double Bulge)> tail = second.ToList();
            if (tail[0].Point.DistanceTo(b) > tolerance)
            {
                if (tail[tail.Count - 1].Point.DistanceTo(b) > tolerance)
                {
                    return null;
                }

                tail = Reverse(tail);
            }

            var result = new List<(Vector2 Point, double Bulge)>(head.Take(head.Count - 1)) { (a, 0) };
            result.AddRange(tail);
            return Simplify(result);
        }

        /// <summary>Đảo chiều chuỗi đỉnh + bulge (bulge đoạn i → i + 1 đổi dấu, dời chỗ).</summary>
        public static List<(Vector2 Point, double Bulge)> Reverse(IReadOnlyList<(Vector2 Point, double Bulge)> chain)
        {
            int n = chain.Count;
            var result = new List<(Vector2 Point, double Bulge)>(n);
            for (int k = 0; k < n; k++)
            {
                double bulge = k < n - 1 ? -chain[n - k - 2].Bulge : 0;
                result.Add((chain[n - k - 1].Point, bulge));
            }

            return result;
        }

        /// <summary>Bỏ đỉnh nằm giữa hai đoạn thẳng thẳng hàng (chỗ nối lại nét mặt tường).</summary>
        private static List<(Vector2 Point, double Bulge)> Simplify(List<(Vector2 Point, double Bulge)> chain)
        {
            for (int i = chain.Count - 2; i >= 1; i--)
            {
                (Vector2 prev, double prevBulge) = chain[i - 1];
                (Vector2 here, double bulge) = chain[i];
                Vector2 next = chain[i + 1].Point;
                if (Math.Abs(prevBulge) > 1e-9 || Math.Abs(bulge) > 1e-9)
                {
                    continue;
                }

                Vector2 d1 = here - prev;
                Vector2 d2 = next - here;
                if (d1.Length < Tolerance.Length || d2.Length < Tolerance.Length
                    || (Math.Abs(d1.Normalized().Cross(d2.Normalized())) <= 1e-6 && d1.Dot(d2) > 0))
                {
                    chain.RemoveAt(i);
                }
            }

            return chain;
        }

        /// <summary>Hốc nằm trên mặt một tường TP-Arch (tường tự khoét khi vẽ lại — <see cref="NicheHosts.Wall"/>).</summary>
        public static bool OnWall(IEnumerable<Wall> walls, PlacedNiche placed) =>
            placed != null && walls != null && Best(walls.ToList(), placed, new Dictionary<Wall, WallLayout?>()) != null;

        /// <summary>Hướng vào tường của mặt <paramref name="face"/>: ngược phía con trỏ (con trỏ đứng trong phòng); <paramref name="flip"/> = phím F.</summary>
        public static Vector2 Inward(Segment2 face, Vector2 cursor, bool flip)
        {
            Vector2 normal = face.Direction.PerpendicularLeft();
            bool cursorLeft = normal.Dot(cursor - face.Start) >= 0;
            Vector2 inward = cursorLeft ? -normal : normal;
            return flip ? -inward : inward;
        }

        /// <summary>
        /// Gắn hốc vào tường (lúc dựng hình triển khai / mặt cắt): miệng hốc nằm trên mặt trái / phải một đoạn tường thẳng (cách ≤ <see cref="HostTolerance"/>, song song, hướng vào
        /// thân tường) → thêm <see cref="WallNicheHost"/> vào <see cref="Wall.Niches"/> (hình đảo theo chiều đường vẽ khi cần). Tường vùng tự do bỏ qua. Trả số hốc đã gắn.
        /// </summary>
        public static int Attach(IReadOnlyList<Wall> walls, IEnumerable<PlacedNiche> placed)
        {
            int count = 0;
            if (walls is null || placed is null)
            {
                return count;
            }

            var layouts = new Dictionary<Wall, WallLayout?>();
            foreach (PlacedNiche item in placed)
            {
                if (item?.Niche is null)
                {
                    continue;
                }

                if (Best(walls, item, layouts) is (Wall Wall, WallNicheHost Host, double _) best)
                {
                    best.Wall.Niches ??= new List<WallNicheHost>();
                    best.Wall.Niches.Add(best.Host);
                    count++;
                }
            }

            return count;
        }

        /// <summary>Tường + chỗ gắn khớp nhất của một hốc (sai lệch nhỏ nhất ≤ <see cref="HostTolerance"/>); không khớp → null.</summary>
        private static (Wall Wall, WallNicheHost Host, double Error)? Best(IReadOnlyList<Wall> walls, PlacedNiche item, Dictionary<Wall, WallLayout?> layouts)
        {
            WallNiche niche = item.Niche;
            if (niche.Width < MinSize)
            {
                return null;
            }

            Vector2 a = item.Origin;
            Vector2 b = item.End;
            Vector2 inward = item.Inward;
            (Wall Wall, WallNicheHost Host, double Error)? best = null;
            {
                foreach (Wall wall in walls)
                {
                    if (wall is null || wall.IsFree)
                    {
                        continue;
                    }

                    if (!layouts.TryGetValue(wall, out WallLayout? layout))
                    {
                        layout = TryLayout(wall);
                        layouts[wall] = layout;
                    }

                    if (layout is null)
                    {
                        continue;
                    }

                    WallPathFrame frame = layout.Frame;
                    for (int i = 0; i < frame.Segments.Count; i++)
                    {
                        Segment2 seg = frame.Segments[i];
                        Vector2 dir = frame.Direction(i);
                        Vector2 normal = frame.Normal(i);
                        if (Math.Abs(item.Dir.Cross(dir)) > 0.02)
                        {
                            continue;
                        }

                        double ta = (a - seg.Start).Dot(dir);
                        double tb = (b - seg.Start).Dot(dir);
                        if (Math.Min(ta, tb) < -HostTolerance || Math.Max(ta, tb) > seg.Length + HostTolerance)
                        {
                            continue;
                        }

                        double da = (a - seg.Start).Dot(normal);
                        double db = (b - seg.Start).Dot(normal);
                        double finished = FinishedThickness(layout);
                        double core = Math.Abs(layout.LeftFace - layout.RightFace);
                        foreach (bool left in new[] { true, false })
                        {
                            bool into = left ? inward.Dot(normal) < 0 : inward.Dot(normal) > 0;
                            if (!into)
                            {
                                continue;
                            }

                            // Mặt hoàn thiện trước; miệng hốc nằm ở mặt LÕI của mặt có trát = hốc vẽ trước 19/12 → dời miệng ra mặt hoàn thiện (Realign).
                            double finishOffset = FaceOffset(layout, left);
                            double coreOffset = left ? layout.LeftFace : layout.RightFace;
                            double coat = Math.Abs(finishOffset - coreOffset);
                            foreach (bool legacy in coat > Tolerance.Length ? new[] { false, true } : new[] { false })
                            {
                                double offset = legacy ? coreOffset : finishOffset;
                                double error = Math.Max(Math.Abs(da - offset), Math.Abs(db - offset));
                                if (error > HostTolerance || (best.HasValue && best.Value.Error <= error))
                                {
                                    continue;
                                }

                                WallNiche shifted = legacy ? ShiftMouth(niche, coat, core, finished) : niche;
                                WallNiche copy = shifted.Clone();
                                bool reversed = ta > tb;
                                if (reversed && copy.IsFree)
                                {
                                    double w = copy.Width;
                                    copy.Shape = copy.Shape!.Select(p => new NichePoint(w - p.X, p.Y)).Reverse().ToList();
                                }

                                double start = frame.SegmentStart(i);
                                var host = new WallNicheHost
                                {
                                    Niche = copy,
                                    From = start + Math.Max(0, Math.Min(ta, tb)),
                                    To = start + Math.Min(seg.Length, Math.Max(ta, tb)),
                                    Side = left ? OpeningSwing.Left : OpeningSwing.Right,
                                    Realign = legacy ? coat : 0,
                                    Realigned = legacy ? new PlacedNiche(Stamp(shifted, finished), item.Origin - (item.Inward * coat), item.Dir, item.Handle) : null,
                                };
                                host.Niche.Thickness = finished;
                                best = (wall, host, error);
                            }
                        }
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// Mặt tường hốc bám (dời so với đường vẽ): MẶT HOÀN THIỆN — mặt lớp vữa nếu mặt đó có trát, không thì mặt lõi (người dùng 19/12: "hốc tường tool tạo ra lệch với tường" —
        /// trước đây bám mặt lõi nên lùi vào đúng bề dày vữa; AGENTS mục 30: số đo tới mặt hoàn thiện).
        /// </summary>
        public static double FaceOffset(WallLayout layout, bool left) =>
            layout is null ? throw new ArgumentNullException(nameof(layout)) : left ? layout.LeftFinish : layout.RightFinish;

        /// <summary>Bề dày tường tính cả lớp vữa hai mặt — hốc sâu từ mặt hoàn thiện ≥ số này là hốc xuyên.</summary>
        public static double FinishedThickness(WallLayout layout) =>
            layout is null ? throw new ArgumentNullException(nameof(layout)) : Math.Abs(layout.LeftFinish - layout.RightFinish);

        /// <summary>Hai mặt hoàn thiện của tường (toạ độ bản vẽ, đầu tường theo chỗ nối) để rê hốc bám vào + bề dày hoàn thiện. Tường lỗi / vùng tự do → null.</summary>
        public static (List<Vector2> Left, List<Vector2> Right, double Thickness)? FinishedFaces(Wall wall)
        {
            if (wall is null || wall.IsFree || !(TryLayout(wall) is WallLayout layout))
            {
                return null;
            }

            return (layout.Polyline(layout.LeftFinish, layout.HasLeftFinish), layout.Polyline(layout.RightFinish, layout.HasRightFinish), FinishedThickness(layout));
        }

        /// <summary>
        /// Hốc có miệng ở mặt lõi (vẽ trước 19/12) → cùng hốc với miệng dời ra mặt hoàn thiện <paramref name="coat"/> mm: đáy hốc giữ nguyên chỗ (sâu + lớp vữa); hốc xuyên lõi →
        /// xuyên cả bề dày hoàn thiện; hốc tự do thêm hai má ngắn từ mặt hoàn thiện tới mặt lõi. Trả bản chép.
        /// </summary>
        public static WallNiche ShiftMouth(WallNiche niche, double coat, double coreThickness, double finishedThickness)
        {
            if (niche is null)
            {
                throw new ArgumentNullException(nameof(niche));
            }

            WallNiche copy = niche.Clone();
            if (coat <= Tolerance.Length)
            {
                return copy;
            }

            if (copy.IsFree && copy.Shape != null && copy.Shape.Count >= 2)
            {
                var shape = new List<NichePoint> { new NichePoint(copy.Shape[0].X, 0) };
                shape.AddRange(copy.Shape.Select(p => new NichePoint(p.X, p.Y + coat)));
                shape.Add(new NichePoint(copy.Shape[copy.Shape.Count - 1].X, 0));
                copy.Shape = shape;
                copy.Depth += coat;
                return copy;
            }

            copy.Depth = Through(niche, coreThickness) ? Math.Max(finishedThickness, niche.Depth + coat) : niche.Depth + coat;
            return copy;
        }

        private static WallNiche Stamp(WallNiche niche, double thickness)
        {
            WallNiche copy = niche.Clone();
            copy.Thickness = thickness;
            return copy;
        }

        /// <summary>Đường bao hốc trên tường (toạ độ bản vẽ, vòng kín); <paramref name="outward"/> &gt; 0: kéo miệng hốc ra ngoài mặt tường chừng đó (vùng trừ hatch / vữa).</summary>
        public static List<Vector2> HostOutline(WallLayout layout, WallNicheHost host, double outward = 0)
        {
            if (layout is null || host is null)
            {
                throw new ArgumentNullException(layout is null ? nameof(layout) : nameof(host));
            }

            WallNiche niche = host.Niche;
            double thickness = FinishedThickness(layout);
            bool through = Through(niche, thickness) && !niche.IsFree;
            List<Vector2> local = through ? Rect(host.To - host.From, thickness) : Outline(niche);
            if (outward > 0)
            {
                local.Insert(0, new Vector2(local[0].X, -outward));
                local.Add(new Vector2(local[local.Count - 1].X, -outward));
                if (through)
                {
                    // Hốc xuyên: kéo cả phía mặt kia ra ngoài (mất nét tường mặt kia — sửa sau demo 18/12).
                    for (int i = 0; i < local.Count; i++)
                    {
                        if (local[i].Y >= thickness - Tolerance.Length)
                        {
                            local[i] = new Vector2(local[i].X, thickness + outward);
                        }
                    }
                }
            }

            return local.Select(p => ToWorld(layout, host, p)).ToList();
        }

        /// <summary>Nét tường cắt quanh hốc trên tường (toạ độ bản vẽ): hai má + đáy; hốc xuyên: hai má.</summary>
        public static List<List<Vector2>> HostCutLines(WallLayout layout, WallNicheHost host)
        {
            WallNiche niche = host.Niche;
            double thickness = FinishedThickness(layout);
            double w = host.To - host.From;
            if (Through(niche, thickness) && !niche.IsFree)
            {
                return new List<List<Vector2>>
                {
                    new List<Vector2> { ToWorld(layout, host, new Vector2(0, 0)), ToWorld(layout, host, new Vector2(0, thickness)) },
                    new List<Vector2> { ToWorld(layout, host, new Vector2(w, 0)), ToWorld(layout, host, new Vector2(w, thickness)) },
                };
            }

            return new List<List<Vector2>> { Outline(niche).Select(p => ToWorld(layout, host, p)).ToList() };
        }

        /// <summary>Hốc xuyên trên tường đó (khoét cả mặt kia).</summary>
        public static bool HostThrough(WallLayout layout, WallNicheHost host) =>
            !host.Niche.IsFree && Through(host.Niche, FinishedThickness(layout));

        /// <summary>
        /// Hốc của tường mà đường cắt mặt cắt đi qua tại <paramref name="point"/> (điểm trên thân tường, ngay chỗ cắt): sâu tại đó, điểm trên mặt có hốc, hướng vào tường. Chỉ hốc có
        /// miệng chứa vị trí cắt.
        /// </summary>
        public static List<NicheCutHit> CutAt(Wall wall, Vector2 point)
        {
            var result = new List<NicheCutHit>();
            if (wall?.Niches is null || wall.Niches.Count == 0 || wall.IsFree || !(TryLayout(wall) is WallLayout layout))
            {
                return result;
            }

            WallPathFrame frame = layout.Frame;
            int bestSegment = -1;
            double bestDistance = double.MaxValue, bestT = 0;
            for (int i = 0; i < frame.Segments.Count; i++)
            {
                Segment2 seg = frame.Segments[i];
                double t = Math.Min(Math.Max((point - seg.Start).Dot(frame.Direction(i)), 0), seg.Length);
                double d = Math.Abs((point - seg.Start).Dot(frame.Normal(i)));
                if (d < bestDistance)
                {
                    bestDistance = d;
                    bestSegment = i;
                    bestT = t;
                }
            }

            if (bestSegment < 0)
            {
                return result;
            }

            double station = frame.SegmentStart(bestSegment) + bestT;
            double thickness = FinishedThickness(layout);
            Vector2 normal = frame.Normal(bestSegment);
            foreach (WallNicheHost host in wall.Niches)
            {
                if (station <= host.From + Tolerance.Length || station >= host.To - Tolerance.Length)
                {
                    continue;
                }

                double depth = HostThrough(layout, host) ? thickness : Math.Min(DepthAt(host.Niche, station - host.From), thickness);
                if (depth < Tolerance.Length)
                {
                    continue;
                }

                Vector2 face = frame.PointAt(bestSegment, bestT, FaceOffset(layout, host.Left));
                result.Add(new NicheCutHit(host, depth, face, host.Left ? -normal : normal));
            }

            return result;
        }

        /// <summary>Thể tích khối xây bị hốc lấy đi (mm³) — diện tích hình hốc (kẹp trong bề dày) × cao.</summary>
        public static double Volume(WallNiche niche, double thickness)
        {
            if (niche is null)
            {
                return 0;
            }

            double area = Through(niche, thickness) && !niche.IsFree
                ? niche.Width * thickness
                : Math.Abs(Polyline2.SignedArea(Outline(niche).Select(p => new Vector2(p.X, thickness > 0 ? Math.Min(p.Y, thickness) : p.Y)).ToList()));
            return area * Math.Max(0, niche.Height);
        }

        private static Vector2 ToWorld(WallLayout layout, WallNicheHost host, Vector2 local)
        {
            double offset = host.Left ? layout.LeftFinish - local.Y : layout.RightFinish + local.Y;
            return layout.PointAtStation(host.From + local.X, offset);
        }

        private static WallLayout? TryLayout(Wall wall)
        {
            try
            {
                return WallValidator.Validate(wall).Count == 0 ? new WallLayout(wall) : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static List<Vector2> Rect(double width, double depth) =>
            new List<Vector2> { new Vector2(0, 0), new Vector2(0, depth), new Vector2(width, depth), new Vector2(width, 0) };

        private static string N(double value) => Math.Round(value, 1).ToString("0.#", CultureInfo.InvariantCulture);

        private static double Clean(double value, double fallback) =>
            double.IsNaN(value) || double.IsInfinity(value) ? fallback : Math.Max(MinSize, value);
    }
}
