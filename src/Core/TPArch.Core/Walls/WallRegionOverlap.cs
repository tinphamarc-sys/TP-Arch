using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Thân tường CÙNG KHÓA chồng lên nhau (chép phòng đè lên phòng cũ, vẽ vách trùng một đoạn tường đang có, nút bốn phòng chung một góc — AGENTS 29 / 37, 26/12). Phép gộp của
    /// <see cref="WallRegions"/> chỉ đúng khi các thân CHẠM CẠNH nhau; chồng lên nhau thì cạnh cùng chiều không triệt tiêu → nét chạy trong lòng tường, hatch tô kín cả phòng. Lớp này
    /// tìm các thân chồng nhau trước khi gộp: tường nằm GỌN trong thân tường khác → vùng riêng (không có gì người dùng vẽ bị mất, bấm vào xóa được), các tường còn lại của cụm
    /// → HỢP đa giác (<see cref="PolygonBoolean"/>), cạnh vẫn nhớ nguồn. Bản vẽ không có tường chồng nhau đi đúng đường cũ. Thuần — test <c>WallRegionOverlapTests</c>.
    /// </summary>
    internal sealed class WallRegionOverlap
    {
        private const double CellSize = 1000;

        /// <summary>Dò thân tường ăn vào nhau từ điểm chạm (mm): đủ xa để không nằm trên biên, đủ gần để chưa qua khỏi thân tường.</summary>
        private const double ProbeStep = 10;

        private WallRegionOverlap()
        {
        }

        /// <summary>Tường không chồng tường nào (hoặc cụm không hợp được) → gộp như cũ.</summary>
        public List<WallRegionPiece> Plain { get; } = new List<WallRegionPiece>();

        /// <summary>Vòng của các cụm tường chồng nhau, đã hợp (biên ngoài ngược chiều kim đồng hồ, lỗ cùng chiều).</summary>
        public List<SourcedLoop> Merged { get; } = new List<SourcedLoop>();

        /// <summary>Tường nằm gọn trong thân (các) tường khác, tường tắt trim giao chồng lên tường khác → mỗi tường một vùng riêng.</summary>
        public List<WallRegionPiece> Covered { get; } = new List<WallRegionPiece>();

        /// <summary>Tách các thân tường của MỘT khóa. <paramref name="loopsOf"/> = vòng đã xoay đúng chiều + nguồn cạnh của một tường.</summary>
        public static WallRegionOverlap Resolve(IReadOnlyList<WallRegionPiece> pieces, Func<WallRegionPiece, List<SourcedLoop>> loopsOf, double tol)
        {
            var result = new WallRegionOverlap();
            List<SourcedLoop>[] loops = pieces.Select(loopsOf).ToArray();
            HashSet<int>[] links = Links(loops, tol);
            if (links.All(l => l.Count == 0))
            {
                result.Plain.AddRange(pieces);
                return result;
            }

            // Tắt trim giao mà chồng tường khác: vùng riêng, không dính vào cụm nào.
            bool[] covered = pieces.Select((p, i) => p.Alone && links[i].Count > 0).ToArray();

            // Nằm gọn trong tường khác: xét từ tường SAU cùng về trước — hai tường trùng khít thì tường vẽ trước giữ vùng chung.
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                List<SourcedLoop> others = links[i].Where(j => !covered[j]).OrderBy(j => j).SelectMany(j => loops[j]).ToList();
                covered[i] |= others.Count > 0 && PolygonBoolean.TryDifference(loops[i], others, out List<SourcedRegion> rest, tol) && rest.All(r => IsSliver(r, tol));
            }

            var seen = new bool[pieces.Count];
            for (int i = 0; i < pieces.Count; i++)
            {
                if (seen[i])
                {
                    continue;
                }

                seen[i] = true;
                if (covered[i])
                {
                    result.Covered.Add(pieces[i]);
                    continue;
                }

                var cluster = new List<int> { i };
                for (int k = 0; k < cluster.Count; k++)
                {
                    foreach (int j in links[cluster[k]].Where(j => !covered[j] && !seen[j]).OrderBy(j => j))
                    {
                        seen[j] = true;
                        cluster.Add(j);
                    }
                }

                cluster.Sort();
                if (cluster.Count > 1 && PolygonBoolean.TryUnion(cluster.SelectMany(j => loops[j]), out List<SourcedRegion> union, tol))
                {
                    result.Merged.AddRange(union.SelectMany(r => new[] { r.Outer }.Concat(r.Holes)));
                }
                else
                {
                    result.Plain.AddRange(cluster.Select(j => pieces[j]));
                }
            }

            return result;
        }

        /// <summary>Vệt mỏng dưới dung sai (hai mặt gần trùng nhau) — không phải phần tường ló ra ngoài.</summary>
        private static bool IsSliver(SourcedRegion region, double tol) =>
            region.Area <= tol * new[] { region.Outer }.Concat(region.Holes).Sum(l => Polyline2.Length(l.Points, true));

        /// <summary>Tường nào chồng tường nào (chạm cạnh / chung góc không tính).</summary>
        private static HashSet<int>[] Links(List<SourcedLoop>[] loops, double tol)
        {
            var links = new HashSet<int>[loops.Length];
            var edges = new List<(Segment2 Line, int Piece)>();
            for (int p = 0; p < loops.Length; p++)
            {
                links[p] = new HashSet<int>();
                foreach (SourcedLoop loop in loops[p])
                {
                    for (int i = 0; i < loop.Points.Count; i++)
                    {
                        var line = new Segment2(loop.Points[i], loop.Points[(i + 1) % loop.Points.Count]);
                        if (line.Length > Tolerance.Length)
                        {
                            edges.Add((line, p));
                        }
                    }
                }
            }

            var cells = new Dictionary<(long, long), List<int>>();
            for (int e = 0; e < edges.Count; e++)
            {
                (double x0, double y0, double x1, double y1) = Box(edges[e].Line, tol);
                for (long x = (long)Math.Floor(x0 / CellSize); x <= (long)Math.Floor(x1 / CellSize); x++)
                {
                    for (long y = (long)Math.Floor(y0 / CellSize); y <= (long)Math.Floor(y1 / CellSize); y++)
                    {
                        if (!cells.TryGetValue((x, y), out List<int>? list))
                        {
                            cells[(x, y)] = list = new List<int>();
                        }

                        list.Add(e);
                    }
                }
            }

            foreach (List<int> cell in cells.Values)
            {
                for (int i = 0; i < cell.Count; i++)
                {
                    (Segment2 a, int pieceA) = edges[cell[i]];
                    (double ax0, double ay0, double ax1, double ay1) = Box(a, tol);
                    for (int j = i + 1; j < cell.Count; j++)
                    {
                        (Segment2 b, int pieceB) = edges[cell[j]];
                        if (pieceA == pieceB || links[pieceA].Contains(pieceB))
                        {
                            continue;
                        }

                        (double bx0, double by0, double bx1, double by1) = Box(b, tol);
                        if (ax0 > bx1 || bx0 > ax1 || ay0 > by1 || by0 > ay1)
                        {
                            continue;
                        }

                        if (SameSide(a, b, tol) || Cross(a, b, tol) || Enters(a, b, loops[pieceB], tol) || Enters(b, a, loops[pieceA], tol))
                        {
                            links[pieceA].Add(pieceB);
                            links[pieceB].Add(pieceA);
                        }
                    }
                }
            }

            return links;
        }

        private static (double X0, double Y0, double X1, double Y1) Box(Segment2 line, double grow) =>
            (Math.Min(line.Start.X, line.End.X) - grow, Math.Min(line.Start.Y, line.End.Y) - grow, Math.Max(line.Start.X, line.End.X) + grow, Math.Max(line.Start.Y, line.End.Y) + grow);

        /// <summary>Hai cạnh trùng nhau CÙNG CHIỀU một đoạn: thân luôn ở bên trái cạnh → hai thân ở cùng một phía, chồng lên nhau (tường chạm nhau thì cạnh ngược chiều).</summary>
        private static bool SameSide(Segment2 a, Segment2 b, double tol)
        {
            Vector2 along = a.Direction;
            if (along.Dot(b.Vector) <= 0)
            {
                return false;
            }

            double from = Math.Max(0, (b.Start - a.Start).Dot(along));
            double to = Math.Min(a.Length, (b.End - a.Start).Dot(along));
            if (to - from <= tol * 2)
            {
                return false;
            }

            return Off(b, a.Start + (along * from)) <= tol && Off(b, a.Start + (along * to)) <= tol;
        }

        /// <summary>Hai cạnh cắt nhau thật: bốn đầu đều ở hẳn hai phía của nhau.</summary>
        private static bool Cross(Segment2 a, Segment2 b, double tol) => Straddles(a, b, tol) && Straddles(b, a, tol);

        private static bool Straddles(Segment2 line, Segment2 other, double tol)
        {
            Vector2 left = line.LeftNormal;
            double start = (other.Start - line.Start).Dot(left);
            double end = (other.End - line.Start).Dot(left);
            return Math.Min(start, end) < -tol && Math.Max(start, end) > tol;
        }

        private static double Off(Segment2 line, Vector2 p) => Math.Abs((p - line.Start).Dot(line.LeftNormal));

        /// <summary>Cạnh <paramref name="edge"/> bắt đầu / kết thúc ngay trên cạnh <paramref name="on"/> rồi đi VÀO trong thân tường kia (đỉnh nằm đúng mặt tường nên hai cạnh không "cắt" nhau).</summary>
        private static bool Enters(Segment2 edge, Segment2 on, List<SourcedLoop> body, double tol)
        {
            foreach ((Vector2 at, Vector2 away) in new[] { (edge.Start, edge.Vector), (edge.End, -edge.Vector) })
            {
                double length = away.Length;
                if (away.Dot(on.LeftNormal) <= tol || on.DistanceTo(at) > tol)
                {
                    continue; // đi ra ngoài / dọc theo mặt tường, hoặc không chạm
                }

                Vector2 probe = at + (away * (Math.Min(length / 2, ProbeStep) / length));
                if (Inside(body, probe, tol))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Điểm ở hẳn trong thân tường (cách biên hơn dung sai).</summary>
        private static bool Inside(List<SourcedLoop> body, Vector2 p, double tol)
        {
            int rings = 0;
            foreach (SourcedLoop loop in body)
            {
                for (int i = 0; i < loop.Points.Count; i++)
                {
                    if (new Segment2(loop.Points[i], loop.Points[(i + 1) % loop.Points.Count]).DistanceTo(p) <= tol)
                    {
                        return false;
                    }
                }

                if (WallRegions.Contains(loop.Points, p))
                {
                    rings += loop.SignedArea > 0 ? 1 : -1;
                }
            }

            return rings > 0;
        }
    }
}
