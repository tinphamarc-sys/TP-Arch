using System;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;

namespace TPArch.Module.Partner.Services
{
    /// <summary>Zoom tới một đối tượng (khung bao × 4, tối thiểu 3 m) — dùng khi bấm dòng trong bảng thay đổi.</summary>
    internal static class ZoomHelper
    {
        public static bool ZoomTo(Editor ed, Database db, long handle)
        {
            if (handle == 0 || !db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
            {
                return false;
            }

            Extents3d? box = null;
            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                if (tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                {
                    try
                    {
                        box = entity.GeometricExtents;
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        box = null;
                    }
                }

                tr.Commit();
            }

            if (!box.HasValue)
            {
                return false;
            }

            Point3d min = box.Value.MinPoint;
            Point3d max = box.Value.MaxPoint;
            double size = Math.Max(Math.Max(max.X - min.X, max.Y - min.Y) * 4, 3000);
            using (ViewTableRecord view = ed.GetCurrentView())
            {
                double ratio = view.Height > 0 ? view.Width / view.Height : 1.6;
                view.ViewDirection = Vector3d.ZAxis;
                view.Target = Point3d.Origin;
                view.ViewTwist = 0;
                view.CenterPoint = new Point2d((min.X + max.X) / 2, (min.Y + max.Y) / 2);
                view.Height = size;
                view.Width = size * ratio;
                ed.SetCurrentView(view);
            }

            return true;
        }
    }
}
