using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using TPArch.Core.Geometry;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD.Placement
{
    /// <summary>
    /// Dáng chung của hình tạm khi rê (AGENTS.md mục 17; người dùng 20/12: "hình tạm màu cam phải có nét đứt"): nét đứt cam <see cref="TransientPreview.TentativeColor"/>, nền cam nhạt.
    /// </summary>
    public static class TentativePreview
    {
        private const byte FillAlpha = 38;

        /// <summary>Vẽ nền nhạt + nét đứt trong khung jig.</summary>
        public static void Draw(WorldDraw draw, IEnumerable<Segment2> dashes, IReadOnlyList<Vector2>? fill)
        {
            draw.SubEntityTraits.Color = TransientPreview.TentativeColor;
            Fill(draw, fill);
            foreach (Segment2 s in dashes)
            {
                draw.Geometry.WorldLine(s.Start.ToPoint3d(), s.End.ToPoint3d());
            }
        }

        /// <summary>Tô nhạt một vùng bằng màu đang đặt.</summary>
        public static void Fill(WorldDraw draw, IReadOnlyList<Vector2>? fill)
        {
            if (fill is null || fill.Count < 3)
            {
                return;
            }

            try
            {
                draw.SubEntityTraits.FillType = FillType.FillAlways;
                draw.SubEntityTraits.Transparency = new Transparency(FillAlpha);
                var points = new Point3dCollection();
                foreach (Vector2 p in fill)
                {
                    points.Add(p.ToPoint3d());
                }

                draw.Geometry.Polygon(points);
            }
            catch (System.Exception)
            {
                // Card đồ họa không tô được: chỉ còn nét đứt.
            }
            finally
            {
                draw.SubEntityTraits.FillType = FillType.FillNever;
                draw.SubEntityTraits.Transparency = new Transparency((byte)255);
            }
        }

        /// <summary>Hình đứng yên (<see cref="TransientPreview"/>) — lúc ô gõ số / lời nhắc khác đang mở.</summary>
        public static void Freeze(TransientPreview preview, IEnumerable<Segment2> dashes)
        {
            preview.Clear();
            foreach (Segment2 s in dashes)
            {
                preview.Add(EntityFactory.CreateLine(s), TransientPreview.TentativeColor);
            }
        }

        /// <summary>Một điểm ảnh màn hình = bao nhiêu mm ở khung nhìn hiện tại (VIEWSIZE / chiều cao khung nhìn tính bằng điểm ảnh).</summary>
        public static double PixelSize()
        {
            try
            {
                double view = Convert.ToDouble(AcApp.GetSystemVariable("VIEWSIZE"), CultureInfo.InvariantCulture);
                var screen = (Point2d)AcApp.GetSystemVariable("SCREENSIZE");
                return screen.Y > 1 && view > 0 ? view / screen.Y : 1;
            }
            catch (System.Exception)
            {
                return 1;
            }
        }

        /// <summary>Cỡ nét đứt theo vùng đang xem (khoảng 1/150 chiều cao màn hình).</summary>
        public static double DashSize(Editor ed)
        {
            try
            {
                using (ViewTableRecord view = ed.GetCurrentView())
                {
                    return Math.Max(view.Height / 150.0, 1);
                }
            }
            catch (System.Exception)
            {
                return 40;
            }
        }
    }
}
