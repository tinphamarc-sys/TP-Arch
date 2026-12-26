using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Core.Grids
{
    /// <summary>Kết quả cho một cấu kiện khi lưới đổi (G6).</summary>
    public enum GridFollowAction
    {
        /// <summary>Không gắn lưới / lưới đổi không chạm tới nó.</summary>
        None,

        /// <summary>Dời theo lưới (giữ độ lệch).</summary>
        Move,

        /// <summary>Mất chỗ gắn (trục bị xóa / hai trục không còn cắt nhau / đã bị dời tay khỏi nút) → giữ nguyên chỗ, bỏ gắn.</summary>
        Detach,
    }

    /// <summary>
    /// Lưới trước + sau khi sửa của MỘT bản vẽ: mỗi block lưới (gốc + góc riêng) một cặp (spec grid-v2 "G6 — đi theo lưới"). Tính sẵn nút / nhịp để dùng cho
    /// nhiều cấu kiện.
    /// </summary>
    public sealed class GridFollowContext
    {
        /// <summary>
        /// Mỗi block lưới đang có trong bản vẽ (lưới CŨ của block đó + gốc / góc) → cùng gốc / góc với lưới chung MỚI <paramref name="after"/>; lưới RIÊNG không theo lưới chung → đứng yên.
        /// </summary>
        public GridFollowContext(IEnumerable<PlacedGrid> before, GridSystem after)
        {
            if (after is null)
            {
                throw new ArgumentNullException(nameof(after));
            }

            foreach (PlacedGrid old in before ?? Enumerable.Empty<PlacedGrid>())
            {
                Placements.Add(new Pair(old.Clone(), old.Follow(after)));
            }
        }

        internal List<Pair> Placements { get; } = new List<Pair>();

        public int Count => Placements.Count;

        internal sealed class Pair
        {
            private List<GridNode>? _beforeNodes;
            private List<GridNode>? _afterNodes;
            private GridLayoutResult? _beforeLayout;
            private GridLayoutResult? _afterLayout;

            public Pair(PlacedGrid before, PlacedGrid after)
            {
                Before = before;
                After = after;
            }

            public PlacedGrid Before { get; }

            public PlacedGrid After { get; }

            public List<GridNode> BeforeNodes => _beforeNodes ??= ColumnRules.GridNodes(Before);

            public List<GridNode> AfterNodes => _afterNodes ??= ColumnRules.GridNodes(After);

            public GridLayoutResult BeforeLayout => _beforeLayout ??= Before.Layout();

            public GridLayoutResult AfterLayout => _afterLayout ??= After.Layout();
        }
    }

    /// <summary>
    /// Cấu kiện đi theo lưới (G6, spec grid-v2): chỉ cấu kiện ĐÃ GẮN (<c>host</c>) mới dời; dời giữ nguyên độ lệch (du / dv / offset) theo phương MỚI của trục.
    /// Trước khi dời phải KIỂM: vị trí hiện tại khớp vị trí suy ra từ <c>host</c> trên lưới CŨ (≤ <see cref="SamePlace"/> mm) — không khớp (đã dời / COPY bằng
    /// lệnh AutoCAD) → gắn lại nếu còn sát nút / nhịp, không thì bỏ gắn. Đã nằm đúng chỗ của lưới MỚI (người dùng dời / kéo cấu kiện CÙNG LÚC với trục) → đứng yên, không dời
    /// lần hai (25/12). Mất trục / nút → giữ chỗ, bỏ gắn. Hàm sửa trực tiếp cấu kiện truyền vào (module chạy trên bản sao để đếm trước).
    /// </summary>
    public static class GridFollow
    {
        /// <summary>Sai số "đúng chỗ suy ra từ host" (mm).</summary>
        public const double SamePlace = 1;

        /// <summary>Dòng báo số cấu kiện: "12 cột, 8 dầm, 6 tường (2 bỏ gắn)"; không có gì → rỗng.</summary>
        public static string Summary(IEnumerable<(string Label, int Move, int Detach)> counts)
        {
            var list = (counts ?? Enumerable.Empty<(string, int, int)>()).ToList();
            string text = string.Join(", ", list.Where(c => c.Move > 0).Select(c => c.Move + " " + c.Label));
            int detached = list.Sum(c => c.Detach);
            if (detached > 0)
            {
                text += (text.Length > 0 ? " " : string.Empty) + "(" + detached + " bỏ gắn)";
            }

            return text;
        }

        /// <summary>Cột: dời tâm theo nút (giữ du / dv), xoay thêm đúng góc trục U đã xoay.</summary>
        public static GridFollowAction Column(Column column, GridFollowContext context, out string reason)
        {
            reason = string.Empty;
            if (column?.Host is null || !column.Host.IsValid || context is null)
            {
                return GridFollowAction.None;
            }

            GridNodeHost host = column.Host;
            GridFollowContext.Pair? pair = null;
            GridNode? oldNode = null;
            foreach (GridFollowContext.Pair candidate in context.Placements)
            {
                if (Find(candidate.BeforeNodes, host) is GridNode node && Expected(host, node).DistanceTo(column.Center) <= SamePlace)
                {
                    pair = candidate;
                    oldNode = node;
                    break;
                }
            }

            if (pair is null || oldNode is null)
            {
                foreach (GridFollowContext.Pair candidate in context.Placements)
                {
                    if (Find(candidate.AfterNodes, host) is GridNode there && Expected(host, there).DistanceTo(column.Center) <= SamePlace)
                    {
                        return GridFollowAction.None; // người dùng dời cột cùng trục: đã ở chỗ mới
                    }
                }

                // Đã bị dời tay: gắn lại vào nút cũ gần nhất (tâm cột vẫn sát nút) nếu có — rồi mới đi theo.
                double radius = Math.Max(600, 1.5 * Math.Max(column.Width, column.Depth));
                foreach (GridFollowContext.Pair candidate in context.Placements)
                {
                    if (ColumnRules.Nearest(candidate.BeforeNodes.Where(n => n.IsGridNode), column.Center, radius) is GridNode near)
                    {
                        ColumnRules.Attach(column, near);
                        host = column.Host!;
                        pair = candidate;
                        oldNode = near;
                        break;
                    }
                }

                if (pair is null || oldNode is null)
                {
                    column.Host = null;
                    reason = "đã bị dời khỏi nút lưới";
                    return GridFollowAction.Detach;
                }
            }

            if (!(Find(pair.AfterNodes, host) is GridNode newNode))
            {
                column.Host = null;
                reason = "nút " + oldNode.Value.Name + " không còn (trục bị xóa / không còn cắt nhau)";
                return GridFollowAction.Detach;
            }

            Vector2 center = Expected(host, newNode);
            double turn = Direction(newNode, host.Node[0]).Angle - Direction(oldNode.Value, host.Node[0]).Angle;
            bool moved = center.DistanceTo(column.Center) > Tolerance.Length || Math.Abs(Math.Sin(turn)) > 1e-9 || Math.Cos(turn) < 0;
            column.Center = center;
            column.Rotation = ColumnRules.NormalizeAngle(column.Rotation + turn);
            return moved ? GridFollowAction.Move : GridFollowAction.None;
        }

        /// <summary>Dầm: hai đầu theo hai nút (giữ lệch tim), dầm trên trục cung → cung giữa hai nút mới; tên "B/1-2" đổi theo tên trục.</summary>
        public static GridFollowAction Beam(Beam beam, GridFollowContext context, out string reason)
        {
            reason = string.Empty;
            if (beam?.Host is null || !beam.Host.IsValid || context is null)
            {
                return GridFollowAction.None;
            }

            GridSpanHost host = beam.Host;
            foreach (GridFollowContext.Pair pair in context.Placements)
            {
                if (!Ends(pair.BeforeLayout, host, out Vector2 a, out Vector2 b) || a.DistanceTo(beam.Start) > SamePlace || b.DistanceTo(beam.End) > SamePlace)
                {
                    continue;
                }

                if (!Ends(pair.AfterLayout, host, out Vector2 na, out Vector2 nb) || na.DistanceTo(nb) < Tolerance.Length)
                {
                    beam.Host = null;
                    reason = "trục / nút gắn không còn";
                    return GridFollowAction.Detach;
                }

                string oldMark = Mark(pair.BeforeLayout, host);
                double bulge = Bulge(pair.AfterLayout, host.Axis, na, nb);
                bool moved = na.DistanceTo(beam.Start) > Tolerance.Length || nb.DistanceTo(beam.End) > Tolerance.Length || Math.Abs(bulge - beam.Bulge) > 1e-9;
                Vector2 d = nb - na;
                beam.Start = na;
                beam.Angle = ColumnRules.NormalizeAngle(d.Angle);
                beam.Length = d.Length;
                beam.Bulge = bulge;
                if (oldMark.Length > 0 && beam.Mark == oldMark)
                {
                    string mark = Mark(pair.AfterLayout, host);
                    moved |= mark != beam.Mark;
                    beam.Mark = mark;
                }

                return moved ? GridFollowAction.Move : GridFollowAction.None;
            }

            if (context.Placements.Any(p => Ends(p.AfterLayout, host, out Vector2 na, out Vector2 nb) && SameEnds(na, nb, beam.Start, beam.End)))
            {
                return GridFollowAction.None; // người dùng dời dầm cùng trục: đã ở chỗ mới
            }

            // Không khớp lưới cũ (dời / COPY bằng lệnh AutoCAD): gắn lại nếu hai đầu vẫn trùng một nhịp, không thì bỏ gắn.
            foreach (GridFollowContext.Pair pair in context.Placements)
            {
                Vector2? mid = beam.IsCurved ? ArcFit.MidPoint(beam.Start, beam.End, beam.Bulge) : (Vector2?)null;
                if (GridHosts.Match(pair.BeforeLayout.Spans, beam.Start, beam.End, beam.Offset, SamePlace, mid) is GridSpanHost again)
                {
                    beam.Host = again;
                    return Beam(beam, context, out reason);
                }
            }

            beam.Host = null;
            reason = "đã bị dời khỏi nhịp lưới";
            return GridFollowAction.Detach;
        }

        /// <summary>
        /// Tường (đoạn thẳng / cung một đoạn từ Áp tường lên lưới): hai đầu theo hai nút (giữ lệch tim), cung theo trục mới. Cửa giữ khoảng cách tới đầu
        /// tường GẦN hơn.
        /// </summary>
        public static GridFollowAction Wall(Wall wall, GridFollowContext context, out string reason)
        {
            reason = string.Empty;
            if (wall?.Host is null || !wall.Host.IsValid || context is null || wall.Closed || wall.Path.Count != 2)
            {
                return GridFollowAction.None;
            }

            GridSpanHost host = wall.Host;
            var start = new Vector2(wall.Path[0].X, wall.Path[0].Y);
            var end = new Vector2(wall.Path[1].X, wall.Path[1].Y);
            foreach (GridFollowContext.Pair pair in context.Placements)
            {
                if (!Ends(pair.BeforeLayout, host, out Vector2 a, out Vector2 b) || a.DistanceTo(start) > SamePlace || b.DistanceTo(end) > SamePlace)
                {
                    continue;
                }

                if (!Ends(pair.AfterLayout, host, out Vector2 na, out Vector2 nb) || na.DistanceTo(nb) < Tolerance.Length)
                {
                    wall.Host = null;
                    reason = "trục / nút gắn không còn";
                    return GridFollowAction.Detach;
                }

                double bulge = Bulge(pair.AfterLayout, host.Axis, na, nb);
                bool moved = na.DistanceTo(start) > Tolerance.Length || nb.DistanceTo(end) > Tolerance.Length || Math.Abs(bulge - wall.Path[0].Bulge) > 1e-9;
                if (!moved)
                {
                    return GridFollowAction.None;
                }

                double before = PathLength(wall);
                wall.Path[0] = new WallVertex(na.X, na.Y, bulge);
                wall.Path[1] = new WallVertex(nb.X, nb.Y);
                KeepOpenings(wall, before, PathLength(wall));
                return GridFollowAction.Move;
            }

            if (context.Placements.Any(p => Ends(p.AfterLayout, host, out Vector2 na, out Vector2 nb) && SameEnds(na, nb, start, end)))
            {
                return GridFollowAction.None; // người dùng dời / kéo tường cùng trục: đã ở chỗ mới
            }

            // Không khớp lưới cũ: gắn lại nếu vẫn trùng một nhịp, không thì bỏ gắn.
            foreach (GridFollowContext.Pair pair in context.Placements)
            {
                Vector2? mid = Math.Abs(wall.Path[0].Bulge) > WallPath.StraightBulge ? ArcFit.MidPoint(start, end, wall.Path[0].Bulge) : (Vector2?)null;
                if (GridHosts.Match(pair.BeforeLayout.Spans, start, end, wall.AxisOffset, SamePlace, mid) is GridSpanHost again)
                {
                    wall.Host = again;
                    return Wall(wall, context, out reason);
                }
            }

            wall.Host = null;
            reason = "đã bị dời khỏi nhịp lưới";
            return GridFollowAction.Detach;
        }

        private static bool SameEnds(Vector2 a, Vector2 b, Vector2 start, Vector2 end) =>
            (a.DistanceTo(start) <= SamePlace && b.DistanceTo(end) <= SamePlace) || (a.DistanceTo(end) <= SamePlace && b.DistanceTo(start) <= SamePlace);

        private static double PathLength(Wall wall) => Polyline2.Length(Polyline2.RemoveDuplicates(wall.Points, false), false);

        /// <summary>Cửa ở nửa đầu giữ khoảng cách tới đầu tường, ở nửa sau giữ khoảng cách tới cuối tường (theo đường vẽ — station).</summary>
        private static void KeepOpenings(Wall wall, double oldLength, double newLength)
        {
            foreach (WallOpening opening in wall.Openings)
            {
                if (opening.Station > oldLength / 2)
                {
                    opening.Station = newLength - (oldLength - opening.Station);
                }
            }
        }

        private static GridNode? Find(IEnumerable<GridNode> nodes, GridNodeHost host)
        {
            foreach (GridNode node in nodes)
            {
                if (node.IsGridNode && host.Node.Contains(node.AxisU!) && host.Node.Contains(node.AxisV!))
                {
                    return node;
                }
            }

            return null;
        }

        /// <summary>Phương của trục <paramref name="axisId"/> tại nút.</summary>
        private static Vector2 Direction(GridNode node, string axisId) => node.AxisU == axisId ? node.DirectionU : node.DirectionV;

        private static Vector2 Expected(GridNodeHost host, GridNode node) =>
            GridHosts.Center(host, node.Point, Direction(node, host.Node[0]), Direction(node, host.Node[1]));

        private static bool Ends(GridLayoutResult layout, GridSpanHost host, out Vector2 start, out Vector2 end)
        {
            start = end = Vector2.Zero;
            if (layout.Axis(host.Axis) is null)
            {
                return false;
            }

            LaidOutNode? a = layout.Node(new GridNodeRef(host.From[0], host.From[1]));
            LaidOutNode? b = layout.Node(new GridNodeRef(host.To[0], host.To[1]));
            if (a is null || b is null || !a.AxisIds.Contains(host.Axis) || !b.AxisIds.Contains(host.Axis))
            {
                return false;
            }

            start = a.Point;
            end = b.Point;
            return true;
        }

        /// <summary>Bulge của đoạn trục <paramref name="axisId"/> từ <paramref name="a"/> tới <paramref name="b"/> (trục thẳng → 0).</summary>
        private static double Bulge(GridLayoutResult layout, string axisId, Vector2 a, Vector2 b)
        {
            LaidOutAxis? axis = layout.Axis(axisId);
            if (axis is null || !axis.Curve.IsArc)
            {
                return 0;
            }

            double sweep = axis.Curve.Sweep * (axis.Curve.ClosestParameter(b) - axis.Curve.ClosestParameter(a));
            return Math.Abs(sweep) < 1e-9 ? 0 : Math.Tan(sweep / 4);
        }

        /// <summary>Tên "trục/nút đầu-nút cuối" như <see cref="BeamRules.GridSpans(PlacedGrid)"/>.</summary>
        private static string Mark(GridLayoutResult layout, GridSpanHost host)
        {
            string Name(string id) => (layout.Axis(id)?.Name ?? string.Empty).Trim();
            string Other(List<string> node) => Name(node[0] == host.Axis ? node[1] : node[0]);
            string axis = Name(host.Axis);
            return axis.Length == 0 ? string.Empty : $"{axis}/{Other(host.From)}-{Other(host.To)}";
        }
    }
}
