using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Dim tạm khi ĐANG VẼ tường (góp ý 29/10, như Revit — spec docs/specs/walls/temp-dims.md mục "Khi vẽ"): đoạn tường tạm theo con trỏ có dim thông thủy
    /// tới tường song song gần nhất mỗi bên; Tab gõ số → dời đoạn đang vẽ (dời điểm đầu đoạn). Thuần — lệnh vẽ chỉ vẽ và nhận số.
    /// </summary>
    public static class WallDrawDims
    {
        /// <summary>
        /// Dim của đoạn đang vẽ (<paramref name="tentative"/> = tường tạm một đoạn thẳng): thông thủy tới tường song song gần nhất mỗi bên, gần nhất trước (Tab mở
        /// ô ở dim này). Không có dim dài — ô Dynamic Input của AutoCAD đã hiện chiều dài (góp ý 29/10: dim dài chồng lên số dim bên cạnh, khó nhìn).
        /// Tường gấp khúc / cung → trống.
        /// </summary>
        public static List<TempDim> Compute(Wall tentative, IEnumerable<Wall> others, double textHeight = TempDimRules.DefaultTextHeight)
        {
            if (tentative is null || tentative.Closed || tentative.Path.Any(v => Math.Abs(v.Bulge) > 1e-9)
                || Polyline2.RemoveDuplicates(tentative.Points, false).Count != 2)
            {
                return new List<TempDim>();
            }

            return TempDimRules.WallDims(tentative, others ?? Enumerable.Empty<Wall>(), textHeight).OrderBy(d => d.Value).ToList();
        }

        /// <summary>
        /// Điểm đầu MỚI của đoạn đang vẽ để đoạn dời song song một vector <paramref name="delta"/> (vuông góc đoạn, từ <see cref="TempDimRules.WallMoveFor"/>):
        /// đã có đoạn thẳng trước → trượt điểm dọc đoạn trước (giữ hướng đoạn trước, chỉ dài / ngắn lại); đoạn đầu, đoạn trước là cung hoặc gần song song → dời thẳng.
        /// </summary>
        public static Vector2 ShiftStart(IReadOnlyList<WallVertex> path, Vector2 delta)
        {
            if (path is null || path.Count == 0)
            {
                throw new ArgumentException("Đường vẽ trống.", nameof(path));
            }

            WallVertex last = path[path.Count - 1];
            var start = new Vector2(last.X, last.Y);
            double move = delta.Length;
            if (move < Tolerance.Length)
            {
                return start;
            }

            if (path.Count >= 2 && Math.Abs(path[path.Count - 2].Bulge) < 1e-9)
            {
                WallVertex before = path[path.Count - 2];
                Vector2 along = start - new Vector2(before.X, before.Y);
                if (along.Length > Tolerance.Length)
                {
                    Vector2 u = along.Normalized();
                    double cos = u.Dot(delta / move);
                    if (Math.Abs(cos) > 0.1)
                    {
                        return start + (u * (move / cos));
                    }
                }
            }

            return start + delta;
        }
    }
}
