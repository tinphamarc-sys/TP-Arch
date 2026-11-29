using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Selection
{
    /// <summary>
    /// Sáng nổi đối tượng đang sửa bằng mini panel (người dùng 28/11). YÊU CẦU TỐI THƯỢNG (28/11 lượt 3): "nét hight nên xử lí hiển thị nhẹ nhất, không gây giật lag … chỉ cần
    /// sáng viền bao để nhẹ, hoặc ưu tiên các đối tượng nào cần làm sáng thôi" + "nét demo đổi thành nét đứt mảnh" → nét ĐỨT MẢNH theo điểm ảnh (cùng cách chia nét
    /// <see cref="Dashes"/> của nét đứt sáng nền đối tác), chỉ đường bao / nét chính, có trần số đối tượng và số nét.
    /// </summary>
    public static class GlowRules
    {
        /// <summary>Độ dài nét / khe của nét đứt sáng (điểm ảnh màn hình).</summary>
        public const double DashPixels = 8;

        public const double GapPixels = 5;

        /// <summary>Chọn nhiều hơn số này → không sáng (AutoCAD đã tô vùng chọn; nét sáng chỉ cho việc sửa một vài đối tượng).</summary>
        public const int MaxEntities = 30;

        /// <summary>Tổng số nét đứt tối đa một lần — giữ việc vẽ lại dưới vài mili giây.</summary>
        public const int MaxDashes = 1500;

        /// <summary>Mỗi đường bao tối đa bao nhiêu nét đứt (đường dài khi phóng to → nét dài ra, không đẻ thêm hình).</summary>
        public const int MaxDashesPerOutline = 120;

        /// <summary>Kích thước theo đơn vị bản vẽ của <paramref name="pixels"/> điểm ảnh: chiều cao khung nhìn (VIEWSIZE) / chiều cao khung nhìn tính bằng điểm ảnh; số không hợp lệ → 0.</summary>
        public static double Width(double viewHeight, double screenHeightPixels, double pixels = 1) =>
            viewHeight > 0 && screenHeightPixels > 0 && pixels > 0 ? viewHeight / screenHeightPixels * pixels : 0;

        /// <summary>Có sáng vùng chọn <paramref name="count"/> đối tượng không.</summary>
        public static bool Allowed(int count) => count > 0 && count <= MaxEntities;

        /// <summary>
        /// Nét đứt mảnh dọc đường bao <paramref name="points"/> (<paramref name="pixel"/> = một điểm ảnh theo đơn vị bản vẽ): nét <see cref="DashPixels"/>, khe
        /// <see cref="GapPixels"/>; đường dài thì nới nét cho tối đa <see cref="MaxDashesPerOutline"/> nét.
        /// </summary>
        public static List<Segment2> Dash(IReadOnlyList<Vector2> points, bool closed, double pixel)
        {
            if (points is null || points.Count < 2 || !(pixel > 0))
            {
                return new List<Segment2>();
            }

            double length = Polyline2.Segments(points, closed).Sum(s => s.Length);
            double dash = DashPixels * pixel;
            double gap = GapPixels * pixel;
            double period = dash + gap;
            if (length / period > MaxDashesPerOutline)
            {
                double k = length / period / MaxDashesPerOutline;
                dash *= k;
                gap *= k;
            }

            return Dashes.Split(points, closed, dash, gap);
        }
    }
}
