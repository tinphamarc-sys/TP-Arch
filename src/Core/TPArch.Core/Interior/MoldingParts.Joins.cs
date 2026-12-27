using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Interior
{
    /// <summary>Một dải chỉ mà lệnh nối vừa đụng tới: số liệu và mép lúc trước lệnh, các nét của nó sau lệnh.</summary>
    public sealed class MoldingPiece
    {
        /// <param name="lines">Mép và nét phụ của dải, hình SAU lệnh nối (nét bị nuốt thì không có hình).</param>
        /// <param name="gone">Vai người dùng đã bỏ từ trước.</param>
        public MoldingPiece(CeilingMolding molding, IReadOnlyList<BulgePoint> edge, bool closed, IEnumerable<MoldingPartNow>? lines = null, IEnumerable<string>? gone = null)
        {
            Molding = molding ?? throw new ArgumentNullException(nameof(molding));
            Edge = edge ?? throw new ArgumentNullException(nameof(edge));
            Closed = closed;
            Lines = lines?.Where(l => l.Shape != null).ToList() ?? new List<MoldingPartNow>();
            Gone = gone?.ToList() ?? new List<string>();
        }

        public CeilingMolding Molding { get; }

        public IReadOnlyList<BulgePoint> Edge { get; }

        public bool Closed { get; }

        public IReadOnlyList<MoldingPartNow> Lines { get; }

        public IReadOnlyList<string> Gone { get; }
    }

    /// <summary>Các dải nối đầu nhau thành một dải.</summary>
    public sealed class MoldingChain
    {
        internal MoldingChain(IReadOnlyList<int> members, IReadOnlyList<BulgePoint> edge, bool closed, MoldingEndCut ends)
        {
            Members = members;
            Edge = edge;
            Closed = closed;
            Ends = ends;
        }

        /// <summary>Chỗ của các dải trong danh sách đưa vào; dải đầu tiên giữ số liệu cho cả chuỗi.</summary>
        public IReadOnlyList<int> Members { get; }

        /// <summary>Mép của cả chuỗi, cùng chiều vẽ với dải đầu tiên.</summary>
        public IReadOnlyList<BulgePoint> Edge { get; }

        public bool Closed { get; }

        public MoldingEndCut Ends { get; }
    }

    /// <summary>
    /// JOIN, PEDIT trên CẢ dải chỉ. Bấm một nét là được cả dải, nên chọn hai dải rồi gõ JOIN thì AutoCAD nối luôn mép với nét đầu chỉ, nét lưng (chúng chạm đầu nhau) thành một nét
    /// lẫn lộn, mép biến mất. Hình vẫn còn đủ: đưa mép về đường cũ, dải nào có mặt tường nối đầu nhau thì thành một dải, nét phụ xếp lại theo nó.
    /// </summary>
    public static partial class MoldingEditRules
    {
        /// <summary>Hai đầu tường cách nhau tới chừng này (mm) = nối nhau.</summary>
        private const double JoinGap = 0.5;

        /// <summary>Phần của một nét phải còn thấy sau lệnh nối thì mới coi là nét ấy còn.</summary>
        private const double Seen = 0.98;

        public static bool IsJoin(string? command) => command != null && command.TrimStart('_', '.', '-', '\'').ToUpperInvariant() is "JOIN" or "PEDIT";

        /// <summary>
        /// Những dải (chỗ trong danh sách) mà sau lệnh nối vẫn còn thấy đủ hình: mỗi nét của dải còn nằm trong một nét của chính các dải này, và không nét nào của dải bị nối thêm đoạn lạ.
        /// Nối dải chỉ với nét riêng của người dùng thì không rõ họ muốn gì: không có ở đây, hình để nguyên như AutoCAD vừa nối.
        /// </summary>
        public static List<int> Complete(IReadOnlyList<MoldingPiece> pieces)
        {
            List<int> left = Enumerable.Range(0, pieces.Count).ToList();
            List<List<(IReadOnlyList<BulgePoint> Path, bool Closed)>> places = pieces.Select(p =>
                PartsOf(p.Molding, p.Edge, p.Closed).Where(x => !p.Gone.Contains(x.Role)).Select(x => (x.Shape, x.Closed)).Prepend((p.Edge, p.Closed)).ToList()).ToList();
            while (true)
            {
                List<MoldingPartNow> lines = left.SelectMany(i => pieces[i].Lines).ToList();
                List<Segment2> known = left.SelectMany(i => places[i]).SelectMany(p => Pieces(p.Path, p.Closed)).ToList();
                int broken = left.RemoveAll(i => places[i].Any(p => !lines.Any(l => Share(l.Shape!, l.Closed, p.Path, p.Closed) >= Seen))
                    || pieces[i].Lines.Any(l => Outside(Pieces(l.Shape!, l.Closed), known) > JoinGap));
                if (broken == 0)
                {
                    return left;
                }
            }
        }

        /// <summary>
        /// Gộp các dải trên mặt bằng có mặt tường nối đầu nhau, cùng biên dạng, tường cùng phía. Hai dải vẽ riêng, đầu vát: mép cách nhau hai bề rộng mà mặt tường vẫn chạm → vẫn gộp. Dải khép
        /// kín, dải trên mặt cắt, dải khác cỡ đứng riêng, mép như cũ.
        /// </summary>
        public static List<MoldingChain> Chain(IReadOnlyList<MoldingPiece> pieces)
        {
            var alone = new List<MoldingChain>();
            var strands = new List<Strand>();
            for (int i = 0; i < pieces.Count; i++)
            {
                MoldingPiece piece = pieces[i];
                CeilingMolding molding = piece.Molding;
                List<Vector2> edge = piece.Closed || !molding.IsPlan || molding.IsFloor ? new List<Vector2>() : MoldingRules.Dense(piece.Edge, false);
                if (edge.Count < 2)
                {
                    alone.Add(new MoldingChain(new[] { i }, piece.Edge, piece.Closed, molding.Ends));
                    continue;
                }

                // Mọi dải đi cùng một chiều: tường bên trái. Đầu dải này chạm cuối dải kia thì chắc chắn tường cùng phía.
                MoldingEndCut ends = molding.Ends;
                if (!molding.WallLeft)
                {
                    edge.Reverse();
                    ends = new MoldingEndCut(ends.End, ends.Start);
                }

                strands.Add(new Strand(i, molding, MoldingRules.WallPath(edge, false, true, molding.Width, ends), ends));
            }

            for (Strand? next = strands.FirstOrDefault(s => s.FindNext(strands) != null); next != null; next = strands.FirstOrDefault(s => s.FindNext(strands) != null))
            {
                Strand after = next.FindNext(strands)!;
                next.Append(after);
                strands.Remove(after);
            }

            return alone.Concat(strands.Select(s => s.Count == 1
                ? new MoldingChain(s.Members, pieces[s.Members[0]].Edge, false, pieces[s.Members[0]].Molding.Ends)
                : s.ToChain(pieces[s.Members[0]].Molding))).OrderBy(c => c.Members[0]).ToList();
        }

        /// <summary>
        /// Nét phụ cho dải <paramref name="molding"/> có mép vừa nối lại <paramref name="edge"/>. Nét nào đã nằm đúng chỗ thì giữ; chỗ còn thiếu thì nắn nét nằm một phần trên đó; nét còn lại
        /// (nét lẫn lộn AutoCAD vừa nối) thì bỏ. Nét người dùng đã bỏ từ trước (<paramref name="gone"/>, vai theo dải <paramref name="was"/>) vẫn bỏ.
        /// </summary>
        public static MoldingEdit Relay(CeilingMolding molding, IReadOnlyList<BulgePoint> edge, bool closed, MoldingPiece was, IEnumerable<string>? gone, IEnumerable<MoldingPartNow> parts)
        {
            var edit = new MoldingEdit();
            List<MoldingPart> places = PartsOf(molding, edge, closed), before = PartsOf(was.Molding, was.Edge, was.Closed);
            foreach (string role in gone ?? Array.Empty<string>())
            {
                // Góc, đầu chỉ: nhận theo chỗ, số thứ tự có thể đã đổi, đầu cũ có thể nay nằm giữa dải.
                bool corner = MoldingRoles.IsCorner(role), end = IsEnd(role);
                MoldingPart? old = before.FirstOrDefault(p => p.Role == role);
                string? now = !corner && !end ? role : old is null ? null
                    : places.FirstOrDefault(p => (corner ? MoldingRoles.IsCorner(p.Role) : IsEnd(p.Role)) && p.Shape[0].Point.DistanceTo(old.Shape[0].Point) <= Tolerance)?.Role;
                if (now != null)
                {
                    edit.Gone.Add(now);
                }
            }

            List<MoldingPartNow> left = parts.Where(p => p.Shape != null).ToList();
            foreach (Func<MoldingPart, MoldingPartNow, bool> fits in new Func<MoldingPart, MoldingPartNow, bool>[] { Same, Overlaps })
            {
                foreach (MoldingPart place in places.Where(p => !edit.Gone.Contains(p.Role) && !edit.Kept.ContainsKey(p.Role)))
                {
                    if (left.FirstOrDefault(p => fits(place, p)) is MoldingPartNow part)
                    {
                        edit.Kept[place.Role] = part.Key;
                        left.Remove(part);
                    }
                }
            }

            edit.Extra.AddRange(left.Select(p => p.Key));
            return edit;
        }

        private static bool IsEnd(string role) => role == MoldingRoles.Start || role == MoldingRoles.End;

        /// <summary>Một chuỗi dải đang nối dần, tường bên trái chiều đi.</summary>
        private sealed class Strand
        {
            private readonly CeilingMolding _molding;
            private readonly List<Vector2> _wall;
            private readonly double _start;
            private double _end;

            public Strand(int piece, CeilingMolding molding, List<Vector2> wall, MoldingEndCut ends)
            {
                Members.Add(piece);
                _molding = molding;
                _wall = wall;
                _start = ends.Start;
                _end = ends.End;
            }

            public List<int> Members { get; } = new List<int>();

            public int Count => Members.Count;

            /// <summary>Dải khác cùng biên dạng bắt đầu đúng chỗ dải này kết thúc.</summary>
            public Strand? FindNext(List<Strand> all) =>
                all.FirstOrDefault(o => !ReferenceEquals(o, this) && SameProfile(_molding, o._molding) && _wall[_wall.Count - 1].DistanceTo(o._wall[0]) <= JoinGap);

            public void Append(Strand next)
            {
                Vector2 before = (_wall[_wall.Count - 1] - _wall[_wall.Count - 2]).Normalized(), after = (next._wall[1] - next._wall[0]).Normalized();
                if (Math.Abs(before.Cross(after)) < 1e-4 && before.Dot(after) > 0)
                {
                    _wall.RemoveAt(_wall.Count - 1); // nối thẳng: không để lại đỉnh thừa giữa cạnh
                }

                _wall.AddRange(next._wall.Skip(1));
                _end = next._end;
                Members.AddRange(next.Members);
                Members.Sort();
            }

            /// <param name="first">Dải giữ số liệu: mép ghi theo chiều của nó.</param>
            public MoldingChain ToChain(CeilingMolding first)
            {
                bool closed = _wall.Count > 3 && _wall[0].DistanceTo(_wall[_wall.Count - 1]) <= JoinGap;
                List<Vector2> wall = closed ? _wall.Take(_wall.Count - 1).ToList() : _wall;
                var ends = new MoldingEndCut(_start, _end);
                List<Vector2> edge = MoldingRules.EdgeFromWall(wall, closed, true, first.Width, ends);
                if (!first.WallLeft)
                {
                    edge.Reverse();
                    ends = new MoldingEndCut(ends.End, ends.Start);
                }

                return new MoldingChain(Members, MoldingRules.Drawn(edge, closed), closed, closed ? first.Ends : ends);
            }

            private static bool SameProfile(CeilingMolding a, CeilingMolding b) => Math.Abs(a.Width - b.Width) <= 0.01 && Math.Abs(a.Height - b.Height) <= 0.01 && SameRibs(a, b);
        }
    }
}
