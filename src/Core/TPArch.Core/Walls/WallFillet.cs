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

        public string Error { get; internal set; } = string.Empty;

        public List<string> Notes { get; } = new List<string>();

        public bool Ok => Error.Length == 0 && (Merged != null || (First != null && Second != null));

        internal static WallFilletResult Fail(string error) => new WallFilletResult { Error = error };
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
                return WallFilletResult.Fail("Bấm hai cạnh KỀ nhau của tường (hoặc hai tường khác nhau).");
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
