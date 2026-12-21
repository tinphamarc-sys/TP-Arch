using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Project;
using Polyline = Autodesk.AutoCAD.DatabaseServices.Polyline;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// ⌖ Nét trần bấm trên MẶT CẮT triển khai phòng (người dùng 21/12): nét dưới điểm bấm (kể cả trong block mặt cắt) mang thẻ nguồn trần của phòng → mã phòng + cao mặt dưới tấm
    /// trần được bấm so với sàn hoàn thiện (nét sàn hoàn thiện cùng hình, y = 0 của hình). Chỉ đọc.
    /// </summary>
    internal sealed class MoldingCeilingPick
    {
        private static readonly RXClass CurveClass = RXObject.GetClass(typeof(Curve));

        private MoldingCeilingPick(string roomId, double? height)
        {
            RoomId = roomId;
            Height = height;
        }

        /// <summary>Mã phòng của nét trần.</summary>
        public string RoomId { get; }

        /// <summary>Cao mặt dưới trần chỗ bấm so với sàn hoàn thiện (mm); không tìm được nét sàn → null (dùng cao trần phòng).</summary>
        public double? Height { get; }

        /// <summary>
        /// ⌖ Nét sàn (len — spec skirting.md câu 7): nét SÀN mặt cắt triển khai dưới điểm bấm → mã phòng (cos len = mặt sàn hoàn thiện của phòng, không đo trên hình). Không phải → null.
        /// </summary>
        public static MoldingCeilingPick? FloorAt(Editor ed, Database db, Point3d ucsPoint)
        {
            if (!(Picked(ed, ucsPoint) is PromptNestedEntityResult hit))
            {
                return null;
            }

            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                MoldingCeilingPick? result = null;
                if (tr.GetObject(hit.ObjectId, OpenMode.ForRead) is Curve picked && DeployTags.Read(picked) is DeployTag tag
                    && string.Equals(tag.SourceKind, DeployParts.Floor, StringComparison.Ordinal) && tag.SourceId.Length > 0)
                {
                    result = new MoldingCeilingPick(tag.SourceId, null);
                }

                tr.Commit();
                return result;
            }
        }

        private static PromptNestedEntityResult? Picked(Editor ed, Point3d ucsPoint)
        {
            try
            {
                var options = new PromptNestedEntityOptions(string.Empty) { NonInteractivePickPoint = ucsPoint, UseNonInteractivePickPoint = true };
                PromptNestedEntityResult hit = ed.GetNestedEntity(options);
                return hit.Status == PromptStatus.OK && !hit.ObjectId.IsNull ? hit : null;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null;
            }
        }

        /// <summary>Nét trần mặt cắt dưới <paramref name="ucsPoint"/> (điểm người dùng vừa bấm, toạ độ UCS); không phải → null.</summary>
        public static MoldingCeilingPick? At(Editor ed, Database db, Point3d ucsPoint)
        {
            PromptNestedEntityResult hit;
            try
            {
                var options = new PromptNestedEntityOptions(string.Empty) { NonInteractivePickPoint = ucsPoint, UseNonInteractivePickPoint = true };
                hit = ed.GetNestedEntity(options);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null;
            }

            if (hit.Status != PromptStatus.OK || hit.ObjectId.IsNull)
            {
                return null;
            }

            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                MoldingCeilingPick? result = null;
                if (tr.GetObject(hit.ObjectId, OpenMode.ForRead) is Curve picked && DeployTags.Read(picked) is DeployTag tag
                    && string.Equals(tag.SourceKind, DeployParts.Ceiling, StringComparison.Ordinal) && tag.SourceId.Length > 0)
                {
                    // Điểm bấm về toạ độ của không gian chứa nét (block mặt cắt lồng nhau → ngược phép biến đổi của các block chứa).
                    Point3d world = ucsPoint.TransformBy(ed.CurrentUserCoordinateSystem);
                    Point3d local = world.TransformBy(hit.Transform.Inverse());
                    double? board = BoardBottom(picked, local.X);
                    double? floor = board.HasValue ? FloorTop(tr, picked.OwnerId, tag) : null;
                    result = new MoldingCeilingPick(tag.SourceId, board.HasValue && floor.HasValue ? board.Value - floor.Value : (double?)null);
                }

                tr.Commit();
                return result;
            }
        }

        /// <summary>Mặt dưới tấm trần tại hoành độ <paramref name="x"/>: cạnh ngang thấp nhất của nét có khoảng x chứa điểm bấm.</summary>
        private static double? BoardBottom(Curve curve, double x)
        {
            double? best = null;
            foreach ((Point3d a, Point3d b) in Edges(curve))
            {
                if (Math.Abs(a.Y - b.Y) > 1 || x < Math.Min(a.X, b.X) - 1 || x > Math.Max(a.X, b.X) + 1)
                {
                    continue;
                }

                double y = (a.Y + b.Y) / 2;
                best = best.HasValue ? Math.Min(best.Value, y) : y;
            }

            return best;
        }

        /// <summary>Mặt sàn hoàn thiện của cùng hình: cao nhất trong các nét nguồn sàn của phòng (nét cắt y = 0 của hình).</summary>
        private static double? FloorTop(Transaction tr, ObjectId spaceId, DeployTag ceiling)
        {
            if (spaceId.IsNull || !(tr.GetObject(spaceId, OpenMode.ForRead) is BlockTableRecord space))
            {
                return null;
            }

            double? top = null;
            foreach (ObjectId id in space)
            {
                if (id.IsErased || !id.ObjectClass.IsDerivedFrom(CurveClass) || !(tr.GetObject(id, OpenMode.ForRead) is Curve curve)
                    || !(DeployTags.Read(curve) is DeployTag tag) || !string.Equals(tag.SourceKind, DeployParts.Floor, StringComparison.Ordinal)
                    || !string.Equals(tag.SourceId, ceiling.SourceId, StringComparison.Ordinal) || !string.Equals(tag.DeployId, ceiling.DeployId, StringComparison.Ordinal)
                    || !string.Equals(tag.View, ceiling.View, StringComparison.Ordinal))
                {
                    continue;
                }

                foreach ((Point3d a, Point3d b) in Edges(curve))
                {
                    double y = Math.Max(a.Y, b.Y);
                    top = top.HasValue ? Math.Max(top.Value, y) : y;
                }
            }

            return top;
        }

        private static IEnumerable<(Point3d A, Point3d B)> Edges(Curve curve)
        {
            switch (curve)
            {
                case Line line:
                    yield return (line.StartPoint, line.EndPoint);
                    break;
                case Polyline polyline:
                    int n = polyline.NumberOfVertices;
                    int count = polyline.Closed ? n : n - 1;
                    for (int i = 0; i < count; i++)
                    {
                        yield return (polyline.GetPoint3dAt(i), polyline.GetPoint3dAt((i + 1) % n));
                    }

                    break;
            }
        }
    }
}
