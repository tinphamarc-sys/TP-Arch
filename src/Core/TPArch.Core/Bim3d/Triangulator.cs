using System;
using System.Collections.Generic;
using TPArch.Core.Geometry;

namespace TPArch.Core.Bim3d
{
    /// <summary>
    /// Tam giác hóa đa giác đơn (không tự cắt) bằng cắt tai — cho mặt đáy / đỉnh khối lăng trụ (sàn, tường gấp khúc, phòng). Trả chỉ số đỉnh,
    /// mỗi tam giác ngược chiều kim đồng hồ (nhìn từ +Z). Đa giác hỏng (tự cắt) → quạt từ đỉnh đầu, không ném lỗi.
    /// </summary>
    public static class Triangulator
    {
        public static List<int> Triangulate(IReadOnlyList<Vector2> polygon)
        {
            var result = new List<int>();
            int n = polygon?.Count ?? 0;
            if (n < 3)
            {
                return result;
            }

            bool ccw = Polyline2.SignedArea(polygon!) >= 0;
            var indices = new List<int>(n);
            for (int i = 0; i < n; i++)
            {
                indices.Add(ccw ? i : n - 1 - i);
            }

            int guard = 0;
            while (indices.Count > 3 && guard++ < n * n)
            {
                bool clipped = false;
                for (int i = 0; i < indices.Count; i++)
                {
                    int ia = indices[(i + indices.Count - 1) % indices.Count];
                    int ib = indices[i];
                    int ic = indices[(i + 1) % indices.Count];
                    Vector2 a = polygon![ia];
                    Vector2 b = polygon[ib];
                    Vector2 c = polygon[ic];
                    double cross = (b - a).Cross(c - b);
                    if (cross <= 1e-9)
                    {
                        if (Math.Abs(cross) <= 1e-9 && (b - a).Dot(c - b) >= 0)
                        {
                            indices.RemoveAt(i); // đỉnh thẳng hàng: bỏ
                            clipped = true;
                            break;
                        }

                        continue; // đỉnh lõm
                    }

                    bool inside = false;
                    foreach (int j in indices)
                    {
                        if (j == ia || j == ib || j == ic)
                        {
                            continue;
                        }

                        if (InTriangle(polygon[j], a, b, c))
                        {
                            inside = true;
                            break;
                        }
                    }

                    if (inside)
                    {
                        continue;
                    }

                    result.Add(ia);
                    result.Add(ib);
                    result.Add(ic);
                    indices.RemoveAt(i);
                    clipped = true;
                    break;
                }

                if (!clipped)
                {
                    break;
                }
            }

            if (indices.Count == 3)
            {
                Vector2 a = polygon![indices[0]];
                Vector2 b = polygon[indices[1]];
                Vector2 c = polygon[indices[2]];
                if (Math.Abs((b - a).Cross(c - b)) > 1e-9)
                {
                    result.Add(indices[0]);
                    result.Add(indices[1]);
                    result.Add(indices[2]);
                }
            }
            else if (indices.Count > 3)
            {
                // Không cắt tai được (đa giác tự cắt): quạt phần còn lại.
                for (int i = 1; i + 1 < indices.Count; i++)
                {
                    result.Add(indices[0]);
                    result.Add(indices[i]);
                    result.Add(indices[i + 1]);
                }
            }

            return result;
        }

        private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            double d1 = (b - a).Cross(p - a);
            double d2 = (c - b).Cross(p - b);
            double d3 = (a - c).Cross(p - c);
            return d1 >= -1e-9 && d2 >= -1e-9 && d3 >= -1e-9;
        }
    }
}
