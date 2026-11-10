using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Vẽ lại tường chạm vùng cột vừa đặt / dời / sửa / xóa (tường dừng ở mặt cột — người dùng chốt 07/11). Module Cấu kiện gọi qua
    /// <see cref="WallCutters.Refresh"/> trong CÙNG transaction của lệnh cột → một bước UNDO. Dữ liệu tường không đổi, chỉ vẽ lại.
    /// Đăng ký ở <c>WallsModule</c>.
    /// </summary>
    internal sealed class WallColumnRefresher : IWallRefresher
    {
        /// <summary>Nới khung bao đường vẽ (mm) cho trát / vữa bọc ngoài bề dày tường.</summary>
        private const double FinishMargin = 200;

        public int Refresh(Transaction tr, Database db, ObjectId spaceId, IReadOnlyList<IReadOnlyList<Vector2>> areas, ICollection<string> warnings)
        {
            List<(double X0, double Y0, double X1, double Y1)> boxes = areas.Where(a => a != null && a.Count > 0).Select(Box).ToList();
            if (boxes.Count == 0)
            {
                return 0;
            }

            var space = (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            Autodesk.AutoCAD.Runtime.RXClass curveClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve));
            var hits = new List<WallItem>();
            var ignored = new List<string>();
            foreach (ObjectId id in space)
            {
                if (!(id.ObjectClass.IsDerivedFrom(referenceClass) || id.ObjectClass.IsDerivedFrom(curveClass)) || !(WallSelection.TryRead(tr, id, ignored) is WallItem item))
                {
                    continue;
                }

                IReadOnlyList<Vector2> points = item.Wall.Points;
                if (points.Count == 0)
                {
                    continue;
                }

                double margin = item.Wall.Thickness + Math.Abs(item.Wall.AxisOffset) + FinishMargin;
                (double x0, double y0, double x1, double y1) = Box(points);
                if (boxes.Any(b => b.X0 <= x1 + margin && x0 - margin <= b.X1 && b.Y0 <= y1 + margin && y0 - margin <= b.Y1))
                {
                    hits.Add(item);
                }
            }

            if (hits.Count == 0)
            {
                return 0;
            }

            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            var renderer = new WallRenderer(tr, db, settings);
            foreach (WallItem item in hits)
            {
                renderer.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Wall);
            }

            renderer.FlushRegions(); // vùng gộp polyline + hatch (ADR-0021)

            foreach (string warning in renderer.Warnings)
            {
                warnings?.Add(warning);
            }

            return hits.Count;
        }

        private static (double X0, double Y0, double X1, double Y1) Box(IReadOnlyList<Vector2> points) =>
            (points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y));
    }
}
