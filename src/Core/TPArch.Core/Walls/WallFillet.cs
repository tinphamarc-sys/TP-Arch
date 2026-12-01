using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Kết quả bo / vát hai tường kiểu FILLET: một tường gộp (<see cref="Merged"/>) hoặc hai tường đã kéo / cắt tới góc (bán kính 0).</summary>
    public sealed class WallFilletResult
    {
        /// <summary>Tường gộp đã bo / vát (thay tường thứ nhất; tường thứ hai bị xóa). Null khi bán kính 0 với hai tường riêng.</summary>
        public Wall? Merged { get; internal set; }

        /// <summary>Bán kính 0: tường thứ nhất / thứ hai đã kéo / cắt tới góc (vẫn là hai tường, tự trim thành góc L).</summary>
        public Wall? First { get; internal set; }

        public Wall? Second { get; internal set; }

        /// <summary>Bo đặc (<see cref="WallFillet.Fill"/>): tường thân phụ đã ghi / bỏ bo góc đặc — hai tường vẫn riêng.</summary>
        public Wall? Filled { get; internal set; }

        public string Error { get; internal set; } = string.Empty;

        public List<string> Notes { get; } = new List<string>();

        public bool Ok => Error.Length == 0 && (Merged != null || Filled != null || (First != null && Second != null));

        internal static WallFilletResult Fail(string error) => new WallFilletResult { Error = error };
    }

    /// <summary>Góc trong để bo đặc: tường thân phụ, đầu, mặt.</summary>
    public sealed class FillCorner
    {
        public FillCorner(Wall stem, bool atStart, bool left)
        {
            Stem = stem;
            AtStart = atStart;
            Left = left;
        }

        public Wall Stem { get; }

        public bool AtStart { get; }

        public bool Left { get; }
    }

    /// <summary>
    /// Bo / vát HAI tường như lệnh FILLET / CHAMFER của AutoCAD (người dùng yêu cầu 28/10: "bấm F1, rê chuột vào tường, nét tim nổi lên, bấm lần lượt 2 tường rồi
    /// nhập bán kính"): đoạn đầu / cuối được bấm của mỗi tường kéo dài hoặc cắt tới giao của hai đường vẽ (giữ phần chứa chỗ bấm), rồi gộp và bo / vát góc
    /// (<see cref="WallCorner"/>, kích thước đo ở mặt trong). Bán kính / khoảng vát 0 = chỉ kéo / cắt cho hai tường gặp nhau (góc L tự trim). Bấm hai cạnh kề của CÙNG một
    /// tường = bo góc đó. Thuần — test <c>WallFilletTests</c>.
    /// </summary>
    public static class WallFillet
    {
        /// <summary>Đoạn của đường vẽ (đã làm sạch) gần <paramref name="point"/> nhất và khoảng cách từ điểm tới TIM thân tường của đoạn đó.</summary>
        public static (int Segment, double Distance) SegmentNear(Wall wall, Vector2 point)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            List<WallVertex> path = WallPath.Clean(wall.Path, wall.Closed);
            int count = wall.Closed ? path.Count : path.Count - 1;
            int best = -1;
            double bestDistance = double.MaxValue;
            for (int k = 0; k < count; k++)
            {
                Segment2 axis = Chord(path, k).Offset(wall.CenterOffset);
                if (axis.IsDegenerate)
                {
                    continue;
                }

                double d = axis.DistanceTo(point);
                if (d < bestDistance)
                {
                    best = k;
                    bestDistance = d;
                }
            }

            return (best, bestDistance);
        }

        /// <summary>Tim thân tường của đoạn <paramref name="segment"/> (để tô nổi khi rê chuột).</summary>
        public static Segment2 Axis(Wall wall, int segment)
        {
            List<WallVertex> path = WallPath.Clean(wall.Path, wall.Closed);
            return Chord(path, segment).Offset(wall.CenterOffset);
        }

        /// <summary>
        /// Bo (<paramref name="chamfer"/> = false, <paramref name="size"/> = bán kính mặt trong, 0 = góc vuông) hoặc vát (khoảng vát mặt trong) hai tường được bấm ở
        /// <paramref name="pickA"/> / <paramref name="pickB"/>.
        /// </summary>
        public static WallFilletResult Apply(Wall a, Vector2 pickA, Wall b, Vector2 pickB, double size, bool chamfer)
        {
            if (a is null)
            {
                throw new ArgumentNullException(nameof(a));
            }

            if (b is null)
            {
                throw new ArgumentNullException(nameof(b));
            }

            if (a.IsFree || b.IsFree)
            {
                return WallFilletResult.Fail(WallFree.NotEditable);
            }

            if (size < 0)
            {
                return WallFilletResult.Fail(chamfer ? "Khoảng vát không được âm." : "Bán kính không được âm.");
            }

            if (ReferenceEquals(a, b) || (a.Id.Length > 0 && a.Id == b.Id))
            {
                return SameWall(a, pickA, pickB, size, chamfer);
            }

            if (a.Closed || b.Closed)
            {
                return WallFilletResult.Fail("Tường kín: bấm hai cạnh kề của chính tường đó để bo góc.");
            }

            (int ka, _) = SegmentNear(a, pickA);
            (int kb, _) = SegmentNear(b, pickB);
            List<WallVertex> pa = WallPath.Clean(a.Path, false);
            List<WallVertex> pb = WallPath.Clean(b.Path, false);
            if (ka < 0 || kb < 0)
            {
                return WallFilletResult.Fail("Không đọc được đường vẽ tường.");
            }

            Segment2 la = Chord(pa, ka);
            Segment2 lb = Chord(pb, kb);
            if (Math.Abs(pa[ka].Bulge) > 1e-9 || Math.Abs(pb[kb].Bulge) > 1e-9)
            {
                return WallFilletResult.Fail("Đoạn được bấm là đoạn cong — bấm đoạn thẳng ở đầu tường.");
            }

            if (!(Intersect(la, lb) is Vector2 corner))
            {
                return WallFilletResult.Fail("Hai tường song song — không gặp nhau.");
            }

            Wall? ea = MoveEnd(a, pa, ka, pickA, corner, out string errorA);
            if (ea is null)
            {
                return WallFilletResult.Fail(errorA);
            }

            Wall? eb = MoveEnd(b, pb, kb, pickB, corner, out string errorB);
            if (eb is null)
            {
                return WallFilletResult.Fail(errorB);
            }

            if (size <= Tolerance.Length)
            {
                return new WallFilletResult { First = ea, Second = eb }; // như FILLET R0 / CHAMFER 0 của AutoCAD: chỉ kéo / cắt cho gặp nhau
            }

            WallEditResult merged = WallMerge.Merge(ea, eb);
            if (!merged.Ok)
            {
                return WallFilletResult.Fail((merged.Error.Length > 0 ? merged.Error : "Không gộp được hai tường.")
                    + " Bán kính 0 vẫn nối được hai tường khác kiểu thành góc.");
            }

            int vertex = WallCorner.NearestCorner(merged.Wall!, corner, out double distance);
            if (vertex < 0 || distance > WallMerge.EndTolerance)
            {
                return WallFilletResult.Fail("Hai tường thẳng hàng — không có góc để bo.");
            }

            WallEditResult shaped = chamfer ? WallCorner.Chamfer(merged.Wall!, vertex, size) : WallCorner.Fillet(merged.Wall!, vertex, size);
            if (!shaped.Ok)
            {
                return WallFilletResult.Fail(shaped.Error);
            }

            var result = new WallFilletResult { Merged = shaped.Wall };
            result.Notes.AddRange(merged.Notes);
            result.Notes.AddRange(shaped.Notes);
            return result;
        }

        /// <summary>Hai cạnh kề của cùng một tường → bo / vát đỉnh chung.</summary>
        private static WallFilletResult SameWall(Wall wall, Vector2 pickA, Vector2 pickB, double size, bool chamfer)
        {
            (int ka, _) = SegmentNear(wall, pickA);
            (int kb, _) = SegmentNear(wall, pickB);
            int n = WallPath.Clean(wall.Path, wall.Closed).Count;
            int vertex = -1;
            if (Math.Abs(ka - kb) == 1)
            {
                vertex = Math.Max(ka, kb);
            }
            else if (wall.Closed && ka != kb && ((ka == 0 && kb == n - 1) || (kb == 0 && ka == n - 1)))
            {
                vertex = 0;
            }

            if (vertex < 0)
            {
                // Hai cạnh cách nhau MỘT đoạn (cung bo / đoạn vát cũ) → bỏ đoạn đó cho thành góc nhọn rồi bo / vát lại — như FILLET / CHAMFER của AutoCAD.
                Wall? sharp = Sharpen(wall, ka, kb, out vertex, out string why);
                if (sharp is null)
                {
                    return WallFilletResult.Fail(why);
                }

                if (size <= Tolerance.Length)
                {
                    return new WallFilletResult { Merged = sharp };
                }

                WallEditResult redone = chamfer ? WallCorner.Chamfer(sharp, vertex, size) : WallCorner.Fillet(sharp, vertex, size);
                if (!redone.Ok)
                {
                    return WallFilletResult.Fail(redone.Error);
                }

                var replaced = new WallFilletResult { Merged = redone.Wall };
                replaced.Notes.AddRange(redone.Notes);
                return replaced;
            }

            if (size <= Tolerance.Length)
            {
                return WallFilletResult.Fail(chamfer
                    ? "Hai cạnh này đã gặp nhau ở góc — bấm D đặt khoảng vát lớn hơn 0."
                    : "Hai cạnh này đã gặp nhau ở góc — bấm R đặt bán kính lớn hơn 0.");
            }

            WallEditResult shaped = chamfer ? WallCorner.Chamfer(wall, vertex, size) : WallCorner.Fillet(wall, vertex, size);
            if (!shaped.Ok)
            {
                return WallFilletResult.Fail(shaped.Error);
            }

            var result = new WallFilletResult { Merged = shaped.Wall };
            result.Notes.AddRange(shaped.Notes);
            return result;
        }

        /// <summary>
        /// Kéo / cắt đầu tường trên đoạn <paramref name="k"/> tới <paramref name="corner"/>, giữ phần chứa chỗ bấm (như FILLET). Chỉ đoạn đầu / cuối; cửa giữ vị trí
        /// thật. Null + lỗi nếu không làm được.
        /// </summary>
        private static Wall? MoveEnd(Wall wall, List<WallVertex> path, int k, Vector2 pick, Vector2 corner, out string error)
        {
            error = string.Empty;
            Segment2 s = Chord(path, k);
            Vector2 u = s.Direction;
            double tPick = (pick - s.Start).Dot(u);
            double tCorner = (corner - s.Start).Dot(u);
            // Một đoạn: góc ở phía nào của chỗ bấm thì đầu đó đi tới góc. Nhiều đoạn: đoạn cuối → đầu cuối, đoạn đầu → đầu đầu (góc phải nằm đúng phía).
            int last = path.Count - 2;
            bool moveEnd;
            if (path.Count == 2)
            {
                moveEnd = tCorner > tPick;
            }
            else if (k == last)
            {
                if (tCorner < tPick)
                {
                    error = "Góc nằm phía bên kia chỗ bấm trên đoạn cuối — bấm đoạn khác.";
                    return null;
                }

                moveEnd = true;
            }
            else if (k == 0)
            {
                if (tCorner > tPick)
                {
                    error = "Góc nằm phía bên kia chỗ bấm trên đoạn đầu — bấm đoạn khác.";
                    return null;
                }

                moveEnd = false;
            }
            else
            {
                error = "Bấm đoạn ở ĐẦU hoặc CUỐI tường (đoạn sẽ kéo / cắt tới góc).";
                return null;
            }

            WallPathFrame before = WallGripRules.FrameOf(wall);
            List<(WallOpening Opening, Vector2? Point)> centers = wall.Openings.Select(o => (o, WallGripRules.PointAtStation(before, o.Station))).ToList();

            Wall result = WallStorage.Clone(wall);
            var newPath = path.Select(v => new WallVertex(v.X, v.Y, v.Bulge)).ToList();
            int index = moveEnd ? newPath.Count - 1 : 0;
            newPath[index] = new WallVertex(corner.X, corner.Y, newPath[index].Bulge);
            int other = moveEnd ? index - 1 : 1;
            if (new Vector2(newPath[other].X, newPath[other].Y).DistanceTo(corner) <= Tolerance.Length * 10)
            {
                error = "Tường bị cắt hết — bấm phía còn giữ lại của tường.";
                return null;
            }

            result.Path = newPath;
            result.Joins = new WallJoins();
            WallPathFrame after = WallGripRules.FrameOf(result);
            for (int i = 0; i < result.Openings.Count; i++)
            {
                if (centers[i].Point is Vector2 p)
                {
                    result.Openings[i].Station = after.Project(p, out _);
                }
            }

            IReadOnlyList<string> errors = WallValidator.Validate(result);
            if (errors.Count > 0)
            {
                error = $"Tường {wall.Name}: {errors[0]}";
                return null;
            }

            return result;
        }

        /// <summary>
        /// Bo ĐẶC (tùy chọn của lệnh bo / vát, người dùng chốt 28/10): hai tường nối chữ T / L giữ RIÊNG, góc trong giữa chúng lấp đặc (<see cref="CornerFill"/>)
        /// với bán kính / khoảng vát <paramref name="size"/>; 0 = bỏ bo đặc ở góc đó. Góc chọn theo chỗ bấm: thân phụ + mặt phía chỗ bấm trên tường kia. Giữ
        /// xây rỗng / bề dày vỏ đã đặt ở góc đó. Hai tường chưa nối → lỗi (lệnh nối trước bằng bán kính 0).
        /// </summary>
        public static WallFilletResult Fill(Wall a, Vector2 pickA, Wall b, Vector2 pickB, double size, bool chamfer)
        {
            if (a.IsFree || b.IsFree)
            {
                return WallFilletResult.Fail(WallFree.NotEditable);
            }

            if (!(LocateFill(a, pickA, b, pickB) is FillCorner at))
            {
                return WallFilletResult.Fail("Hai tường chưa nối chữ T / L với nhau.");
            }

            Wall stem = WallStorage.Clone(at.Stem);
            CornerFill? old = stem.FillAt(at.AtStart, at.Left);
            if (size <= Tolerance.Length)
            {
                stem.SetFill(at.AtStart, at.Left, null);
                return new WallFilletResult { Filled = stem };
            }

            var fill = new CornerFill(at.AtStart, at.Left, size, chamfer) { Hollow = old?.Hollow ?? false, Shell = old?.Shell ?? 0 };
            stem.SetFill(at.AtStart, at.Left, fill);
            if (new WallLayout(stem).FillShape(at.AtStart, at.Left, finish: false) is null)
            {
                return WallFilletResult.Fail("Góc này không bo đặc được (góc quá nhọn / quá bẹt).");
            }

            return new WallFilletResult { Filled = stem };
        }

        /// <summary>Góc trong để bo đặc giữa hai tường đã nối: tường nào có đầu nối kiểu thân phụ vào tường kia, mặt nào (phía chỗ bấm trên tường kia).</summary>
        public static FillCorner? LocateFill(Wall a, Vector2 pickA, Wall b, Vector2 pickB)
        {
            if (a is null || b is null || a.Id == b.Id)
            {
                return null;
            }

            foreach ((Wall w, Wall o, Vector2 pickO) in new[] { (a, b, pickB), (b, a, pickA) })
            {
                if (w.Closed || w.Joins is null)
                {
                    continue;
                }

                foreach (bool atStart in new[] { true, false })
                {
                    EndJoin? join = atStart ? w.Joins.Start : w.Joins.End;
                    if (join is null || join.Kind != EndJoinKind.Stem || join.OtherId != o.Id)
                    {
                        continue;
                    }

                    WallPathFrame frame = WallGripRules.FrameOf(w);
                    int segment = atStart ? 0 : frame.Segments.Count - 1;
                    List<WallVertex> path = WallPath.Clean(w.Path, false);
                    WallVertex end = atStart ? path[0] : path[path.Count - 1];
                    double side = frame.Normal(segment).Dot(pickO - new Vector2(end.X, end.Y));
                    return new FillCorner(w, atStart, side >= 0);
                }
            }

            return null;
        }

        /// <summary>
        /// Hai cạnh <paramref name="ka"/> / <paramref name="kb"/> cách nhau đúng một đoạn: cung (bo cũ) hoặc đoạn thẳng vát đối xứng (vát cũ). Bỏ đoạn đó, kéo hai
        /// cạnh tới giao → góc nhọn ở <paramref name="vertex"/>. Cửa giữ vị trí thật.
        /// </summary>
        private static Wall? Sharpen(Wall wall, int ka, int kb, out int vertex, out string error)
        {
            vertex = -1;
            error = "Bấm hai cạnh KỀ nhau của tường (hoặc hai cạnh hai bên một góc đã bo / vát).";
            List<WallVertex> path = WallPath.Clean(wall.Path, wall.Closed);
            int n = path.Count;
            int count = wall.Closed ? n : n - 1;
            int first;
            if (!wall.Closed && Math.Abs(ka - kb) == 2)
            {
                first = Math.Min(ka, kb);
            }
            else if (wall.Closed && n >= 4 && (ka + 2) % n == kb)
            {
                first = ka;
            }
            else if (wall.Closed && n >= 4 && (kb + 2) % n == ka)
            {
                first = kb;
            }
            else
            {
                return null;
            }

            int middle = (first + 1) % count;
            int last = (first + 2) % count;
            if (Math.Abs(path[first].Bulge) > 1e-9 || Math.Abs(path[last].Bulge) > 1e-9)
            {
                return null;
            }

            Segment2 s1 = Chord(path, first);
            Segment2 sm = Chord(path, middle);
            Segment2 s2 = Chord(path, last);
            if (Math.Abs(path[middle].Bulge) <= 1e-9)
            {
                double turn1 = s1.Direction.Cross(sm.Direction);
                double turn2 = sm.Direction.Cross(s2.Direction);
                double angle1 = Math.Atan2(turn1, s1.Direction.Dot(sm.Direction));
                double angle2 = Math.Atan2(turn2, sm.Direction.Dot(s2.Direction));
                if (Math.Sign(turn1) != Math.Sign(turn2) || Math.Abs(angle1 - angle2) > Math.PI / 180)
                {
                    return null; // đoạn giữa không phải đoạn vát → cạnh thật của tường, không bỏ
                }
            }

            if (!(Intersect(s1, s2) is Vector2 corner)
                || (corner - s1.Start).Dot(s1.Direction) < s1.Length - Tolerance.Length
                || (s2.End - corner).Dot(s2.Direction) < s2.Length - Tolerance.Length)
            {
                error = "Hai cạnh không gặp nhau phía góc đã bo / vát.";
                return null;
            }

            WallPathFrame before = WallGripRules.FrameOf(wall);
            List<Vector2?> centers = wall.Openings.Select(o => WallGripRules.PointAtStation(before, o.Station)).ToList();
            int drop1 = (first + 1) % n;
            int drop2 = (first + 2) % n;
            var newPath = new List<WallVertex>();
            for (int j = 0; j < n; j++)
            {
                if (j == drop1)
                {
                    vertex = newPath.Count;
                    newPath.Add(new WallVertex(corner.X, corner.Y));
                }
                else if (j != drop2)
                {
                    newPath.Add(new WallVertex(path[j].X, path[j].Y, path[j].Bulge));
                }
            }

            if (drop2 == 0)
            {
                vertex = newPath.Count - 1;
            }

            Wall result = WallStorage.Clone(wall);
            result.Path = newPath;
            result.Joins = new WallJoins();
            WallPathFrame after = WallGripRules.FrameOf(result);
            for (int i = 0; i < result.Openings.Count; i++)
            {
                if (centers[i] is Vector2 p)
                {
                    result.Openings[i].Station = after.Project(p, out _);
                }
            }

            IReadOnlyList<string> errors = WallValidator.Validate(result);
            if (errors.Count > 0)
            {
                error = errors[0];
                return null;
            }

            return result;
        }

        private static Segment2 Chord(List<WallVertex> path, int k)
        {
            WallVertex a = path[k];
            WallVertex b = path[(k + 1) % path.Count];
            return new Segment2(new Vector2(a.X, a.Y), new Vector2(b.X, b.Y));
        }

        private static Vector2? Intersect(Segment2 a, Segment2 b)
        {
            Vector2 u = a.Direction;
            Vector2 v = b.Direction;
            double denominator = u.Cross(v);
            if (Math.Abs(denominator) < 1e-9)
            {
                return null;
            }

            double t = (b.Start - a.Start).Cross(v) / denominator;
            return a.Start + (u * t);
        }
    }
}
