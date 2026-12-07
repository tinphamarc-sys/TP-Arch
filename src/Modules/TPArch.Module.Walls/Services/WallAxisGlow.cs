using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Selection;
using TPArch.Core.Walls;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Tim tường đang chọn = nét ĐỨT MẢNH màu cam (hình tạm, không vào bản vẽ / UNDO). Người dùng chốt 01/12: "xóa nét tim tường ra khỏi tool, tim tường chỉ hiện nét mảnh cam
    /// đứt khi chọn tường" — nét tim thật nằm trên layer tắt sẵn (<see cref="TPArch.Core.Settings.LayerIds.WallCenter"/>). Nhẹ nhất (mục 32 + "nét sáng nhẹ nhất"): chỉ tim, nét
    /// đứt theo điểm ảnh (<see cref="GlowRules.Dash"/>), tối đa <see cref="GlowRules.MaxEntities"/> tường, không đọc bản vẽ.
    /// </summary>
    internal static class WallAxisGlow
    {
        private static readonly TransientPreview Preview = new TransientPreview();

        public static void Show(IEnumerable<Wall> walls)
        {
            Clear();
            double pixel = Pixel();
            if (!(pixel > 0))
            {
                return;
            }

            int dashes = 0;
            foreach (Wall wall in (walls ?? Enumerable.Empty<Wall>()).Take(GlowRules.MaxEntities))
            {
                IReadOnlyList<Vector2> axis;
                try
                {
                    axis = WallGeometry.Compute(wall).Axis;
                }
                catch (ArgumentException)
                {
                    continue; // dữ liệu tường hỏng: không sáng
                }

                foreach (Segment2 dash in GlowRules.Dash(axis, wall.Closed, pixel))
                {
                    if (++dashes > GlowRules.MaxDashes)
                    {
                        return;
                    }

                    Preview.Add(new Line(new Point3d(dash.Start.X, dash.Start.Y, 0), new Point3d(dash.End.X, dash.End.Y, 0)), TransientPreview.TentativeColor);
                }
            }
        }

        public static void Clear()
        {
            try
            {
                Preview.Clear();
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng / đổi bản vẽ: bỏ qua.
            }
        }

        /// <summary>Một điểm ảnh màn hình theo đơn vị bản vẽ (VIEWSIZE / chiều cao khung nhìn điểm ảnh); không đọc được → 0.</summary>
        internal static double Pixel()
        {
            try
            {
                double viewHeight = Convert.ToDouble(AcApp.GetSystemVariable("VIEWSIZE"), System.Globalization.CultureInfo.InvariantCulture);
                object screen = AcApp.GetSystemVariable("SCREENSIZE");
                return GlowRules.Width(viewHeight, screen is Point2d size ? size.Y : 0, 1);
            }
            catch (System.Exception)
            {
                return 0;
            }
        }
    }
}
