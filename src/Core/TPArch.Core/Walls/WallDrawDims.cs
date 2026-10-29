using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Dim tạm khi ĐANG VẼ tường (góp ý 29/10, như Revit — spec docs/specs/walls/temp-dims.md mục "Khi vẽ"): đoạn tường tạm theo con trỏ có dim thông thủy
    /// tới tường song song gần nhất mỗi bên + dim chiều dài; Tab gõ số → dời đoạn đang vẽ (dời điểm đầu đoạn) hoặc chốt chiều dài. Thuần — lệnh vẽ chỉ vẽ và nhận số.
    /// </summary>
    public static class WallDrawDims
    {
        /// <summary>
        /// Dim của đoạn đang vẽ (<paramref name="tentative"/> = tường tạm một đoạn thẳng): dim tới tường bên cạnh (gần nhất trước — Tab mở ô ở dim này), rồi dim
        /// chiều dài theo đường vẽ, đặt ngoài mặt tường phía KHÔNG có dim bên cạnh gần nhất, cách mặt <paramref name="gap"/>. Tường gấp khúc / cung → trống.
        /// </summary>
        public static List<TempDim> Compute(Wall tentative, IEnumerable<Wall> others, double gap)
        {
            var result = new List<TempDim>();
            if (tentative is null || tentative.Closed)
            {
                return result;
            }

            IReadOnlyList<Vector2> points = Polyline2.RemoveDuplicates(tentative.Points, false);
            if (points.Count != 2 || tentative.Path.Any(v => Math.Abs(v.Bulge) > 1e-9))
            {
                return result;
            }

            var line = new Segment2(points[0], points[1]);
            if (line.IsDegenerate)
            {
                return result;
            }

            result.AddRange(TempDimRules.WallDims(tentative, others ?? Enumerable.Empty<Wall>()).OrderBy(d => d.Value));

            Vector2 normal = line.LeftNormal;
            bool nearestOnLeft = result.Count > 0 && (result[0].To - result[0].From).Dot(normal) > 0;
            double leftFace = tentative.LeftFaceOffset;
            double rightFace = leftFace - tentative.Thickness;
            double offset = nearestOnLeft ? Math.Min(rightFace, 0) - gap : Math.Max(leftFace, 0) + gap;
            result.Add(new TempDim(TempDimKind.WallLength, line.Start + (normal * offset), line.End + (normal * offset), line.Length, "dài"));
            return result;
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

        /// <summary>Điểm cuối đoạn theo chiều dài gõ, hướng từ <paramref name="start"/> tới con trỏ; null nếu con trỏ trùng điểm đầu hoặc dài ≤ 0.</summary>
        public static Vector2? EndAtLength(Vector2 start, Vector2 cursor, double length)
        {
            Vector2 toward = cursor - start;
            if (toward.Length < Tolerance.Length || length <= 0)
            {
                return null;
            }

            return start + (toward.Normalized() * length);
        }
    }
}
