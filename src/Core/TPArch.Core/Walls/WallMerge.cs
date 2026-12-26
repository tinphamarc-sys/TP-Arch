using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Kết quả gộp / bo góc tường: tường mới (null khi lỗi), lỗi, lưu ý.</summary>
    public sealed class WallEditResult
    {
        public Wall? Wall { get; internal set; }

        public string Error { get; internal set; } = string.Empty;

        public List<string> Notes { get; } = new List<string>();

        public bool Ok => Wall != null && Error.Length == 0;

        internal static WallEditResult Fail(string error) => new WallEditResult { Error = error };
    }

    /// <summary>Kết quả nối nhiều tường (<see cref="WallMerge.MergeAll"/>).</summary>
    public sealed class JoinAllResult
    {
        /// <summary>Tường sau khi nối (mã của tường gốc).</summary>
        public Wall? Wall { get; internal set; }

        /// <summary>Mã các tường đã nối vào tường gốc.</summary>
        public List<string> Joined { get; } = new List<string>();

        /// <summary>Số tường không nối được (không chạm đầu / khác kiểu).</summary>
        public int Skipped { get; internal set; }

        public List<string> Notes { get; } = new List<string>();

        public string Error { get; internal set; } = string.Empty;

        public bool Ok => Wall != null && Error.Length == 0;
    }

    /// <summary>
    /// Gộp hai tường nối đầu nhau thành MỘT tường (spec walls/wall-split.md mục "Gộp", ngược với <see cref="WallSplit"/>): cùng kiểu / dày / tầng, hai đầu
    /// chạm nhau (≤ <see cref="EndTolerance"/>). Đi ngược chiều nhau → đảo tường thứ hai (giữ đúng phía thân tường, trát, hướng mở cửa). Đỉnh nối thẳng hàng
    /// (hai đoạn thẳng cùng phương) bỏ đi → một đoạn thẳng. Hai đầu còn lại chạm nhau → tường kín. Cửa giữ vị trí thật. Tường gộp giữ mã của tường thứ nhất.
    /// Thuần — test <c>WallMergeTests</c>.
    /// </summary>
    public static class WallMerge
    {
        /// <summary>Hai đầu tường coi là chạm nhau (mm).</summary>
        public const double EndTolerance = 5;

        public static WallEditResult Merge(Wall first, Wall second)
        {
            if (first is null || second is null)
            {
                throw new ArgumentNullException(first is null ? nameof(first) : nameof(second));
            }

            if (first.Closed || second.Closed)
            {
                return WallEditResult.Fail("Tường kín không gộp được — tách ra trước (✂ Tách tường).");
            }

            if (first.IsFree || second.IsFree)
            {
                return WallEditResult.Fail(WallFree.NotEditable);
            }

            if (first.Id == second.Id)
            {
                return WallEditResult.Fail("Hai lần chọn cùng một tường.");
            }

            if (!string.Equals(first.TypeId ?? string.Empty, second.TypeId ?? string.Empty, StringComparison.Ordinal)
                || Math.Abs(first.Thickness - second.Thickness) > Tolerance.Length)
            {
                return WallEditResult.Fail("Hai tường khác kiểu / khác bề dày — đổi cho cùng kiểu rồi gộp.");
            }

            if (!string.Equals(first.LevelId ?? string.Empty, second.LevelId ?? string.Empty, StringComparison.Ordinal))
            {
                return WallEditResult.Fail("Hai tường thuộc hai tầng khác nhau.");
            }

            Wall a = WallStorage.Clone(first);
            Wall b = WallStorage.Clone(second);
            a.Path = WallPath.Clean(a.Path, false);
            b.Path = WallPath.Clean(b.Path, false);
            if (a.Path.Count < 2 || b.Path.Count < 2)
            {
                return WallEditResult.Fail("Tường không có đường vẽ.");
            }

            // Ghép cuối a → đầu b: đảo a / b cho khớp.
            if (Near(Start(a), End(b)) && !Near(End(a), Start(b)))
            {
                (a, b) = (b, a);
            }
            else if (Near(End(a), End(b)))
            {
                Reverse(b);
            }
            else if (Near(Start(a), Start(b)))
            {
                Reverse(a);
            }
            else if (!Near(End(a), Start(b)))
            {
                return WallEditResult.Fail("Hai tường không nối đầu nhau (đầu tường phải chạm nhau).");
            }

            if (Math.Abs(a.LeftFaceOffset - b.LeftFaceOffset) > Tolerance.Length)
            {
                return WallEditResult.Fail("Hai tường đặt thân khác phía đường vẽ (mép trái / tim / phải, lệch tim) — chỉnh cho giống rồi gộp.");
            }

            var result = new WallEditResult();
            if (Math.Abs(a.Height - b.Height) > Tolerance.Length || a.HeightMode != b.HeightMode)
            {
                result.Notes.Add("Hai tường cao khác nhau — tường gộp lấy cao của tường thứ nhất.");
            }

            // Tâm cửa (toạ độ thật) trước khi gộp.
            var centers = new List<(WallOpening Opening, Vector2? Point)>();
            foreach (Wall w in new[] { a, b })
            {
                WallPathFrame frame = WallGripRules.FrameOf(w);
                centers.AddRange(w.Openings.Select(o => (o, WallGripRules.PointAtStation(frame, o.Station))));
            }

            Wall merged = WallStorage.Clone(first);
            merged.Justification = a.Justification;
            merged.AxisOffset = a.AxisOffset;
            merged.Finishes = a.Finishes;
            var path = a.Path.Select(v => new WallVertex(v.X, v.Y, v.Bulge)).ToList();
            path[path.Count - 1].Bulge = b.Path[0].Bulge;
            path.AddRange(b.Path.Skip(1).Select(v => new WallVertex(v.X, v.Y, v.Bulge)));
            merged.Closed = path.Count > 3 && Near(new Vector2(path[0].X, path[0].Y), new Vector2(path[path.Count - 1].X, path[path.Count - 1].Y));
            if (merged.Closed)
            {
                path.RemoveAt(path.Count - 1);
            }

            merged.Path = WallPath.Clean(RemoveStraightJoints(path, merged.Closed), merged.Closed);
            merged.Joins = new WallJoins();
            merged.Openings = new List<WallOpening>();
            merged.NoStartCoat = !merged.Closed && a.NoStartCoat;
            merged.NoEndCoat = !merged.Closed && b.NoEndCoat;
            merged.CornerFills = null;
            if (!merged.Closed)
            {
                foreach (CornerFill fill in (a.CornerFills ?? new List<CornerFill>()).Where(f => f.AtStart)
                    .Concat((b.CornerFills ?? new List<CornerFill>()).Where(f => !f.AtStart)))
                {
                    merged.SetFill(fill.AtStart, fill.Left, fill.Clone());
                }
            }

            merged.Shared = null;
            if (!merged.Closed)
            {
                merged.SetShared(true, a.SharedAt(true)?.Clone());
                merged.SetShared(false, b.SharedAt(false)?.Clone());
            }

            if (first.Host != null || second.Host != null)
            {
                merged.Host = null;
                result.Notes.Add("Tường gắn lưới — tường gộp bỏ gắn (không đi theo khi sửa lưới).");
            }

            WallPathFrame after = WallGripRules.FrameOf(merged);
            foreach ((WallOpening opening, Vector2? point) in centers)
            {
                if (point.HasValue)
                {
                    opening.Station = after.Project(point.Value, out _);
                    merged.Openings.Add(opening);
                }
            }

            result.Wall = merged;
            return result;
        }

        /// <summary>
        /// Nối NHIỀU tường như lệnh JOIN của AutoCAD (gõ tắt J1, 28/10): tường đầu tiên là gốc (giữ mã), lần lượt nối mọi tường chạm đầu vào chuỗi đang có
        /// (không cần đúng thứ tự chọn). <see cref="JoinAllResult.Joined"/> = mã các tường đã nối vào (xóa block của chúng); tường không nối được giữ nguyên.
        /// </summary>
        public static JoinAllResult MergeAll(IReadOnlyList<Wall> walls)
        {
            if (walls is null || walls.Count < 2)
            {
                return new JoinAllResult { Error = "Chọn ít nhất hai tường." };
            }

            Wall merged = walls[0];
            var rest = walls.Skip(1).Where(w => w != null && w.Id != merged.Id).ToList();
            var result = new JoinAllResult();
            string lastError = string.Empty;
            bool progress = true;
            while (progress && rest.Count > 0)
            {
                progress = false;
                foreach (Wall next in rest.ToList())
                {
                    WallEditResult step = Merge(merged, next);
                    if (!step.Ok)
                    {
                        lastError = step.Error;
                        continue;
                    }

                    merged = step.Wall!;
                    result.Joined.Add(next.Id);
                    result.Notes.AddRange(step.Notes);
                    rest.Remove(next);
                    progress = true;
                }
            }

            if (result.Joined.Count == 0)
            {
                result.Error = lastError.Length > 0 ? lastError : "Không có tường nào nối đầu với tường gốc.";
                return result;
            }

            result.Wall = merged;
            result.Skipped = rest.Count;
            return result;
        }

        /// <summary>
        /// Đảo chiều tường mà GIỮ hình (thân tường cùng phía thật): đảo đường vẽ + mép trái ↔ phải, lệch tim đổi dấu, trát trái ↔ phải, hướng mở cửa
        /// trái ↔ phải (<see cref="WallTransform.ReversePath"/> đã đổi bản lề đầu ↔ cuối và station).
        /// </summary>
        public static void Reverse(Wall wall)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            WallTransform.ReversePath(wall);
            wall.Justification = wall.Justification == WallJustification.Left ? WallJustification.Right
                : wall.Justification == WallJustification.Right ? WallJustification.Left : WallJustification.Center;
            wall.AxisOffset = -wall.AxisOffset;
            WallFinish left = wall.Finishes.Left;
            wall.Finishes.Left = wall.Finishes.Right;
            wall.Finishes.Right = left;
            foreach (WallOpening opening in wall.Openings)
            {
                opening.Swing = opening.Swing == OpeningSwing.Left ? OpeningSwing.Right : OpeningSwing.Left;
            }

            foreach (CornerFill fill in wall.CornerFills ?? new List<CornerFill>())
            {
                fill.Side = fill.Left ? CornerFill.RightSide : CornerFill.LeftSide;
            }
        }

        /// <summary>Bỏ đỉnh giữa hai đoạn THẲNG cùng phương (nối thẳng hàng).</summary>
        internal static List<WallVertex> RemoveStraightJoints(List<WallVertex> path, bool closed)
        {
            var result = new List<WallVertex>(path);
            for (int i = result.Count - 1; i >= 0; i--)
            {
                if (result.Count < 3 || (!closed && (i == 0 || i == result.Count - 1)))
                {
                    continue;
                }

                WallVertex prev = result[(i - 1 + result.Count) % result.Count], v = result[i], next = result[(i + 1) % result.Count];
                if (Math.Abs(prev.Bulge) > WallPath.StraightBulge || Math.Abs(v.Bulge) > WallPath.StraightBulge)
                {
                    continue;
                }

                Vector2 u = new Vector2(v.X - prev.X, v.Y - prev.Y);
                Vector2 w = new Vector2(next.X - v.X, next.Y - v.Y);
                if (u.Length > Tolerance.Length && w.Length > Tolerance.Length && Math.Abs(u.Cross(w)) / (u.Length * w.Length) < 1e-6 && u.Dot(w) > 0)
                {
                    result.RemoveAt(i);
                }
            }

            return result;
        }

        private static Vector2 Start(Wall wall) => new Vector2(wall.Path[0].X, wall.Path[0].Y);

        private static Vector2 End(Wall wall) => new Vector2(wall.Path[wall.Path.Count - 1].X, wall.Path[wall.Path.Count - 1].Y);

        private static bool Near(Vector2 p, Vector2 q) => p.DistanceTo(q) <= EndTolerance;
    }
}
