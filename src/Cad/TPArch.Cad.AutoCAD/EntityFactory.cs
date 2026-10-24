using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Tạo entity AutoCAD từ hình học của Core (danh sách điểm mm, WCS, Z = 0).
    /// Entity trả về CHƯA được thêm vào bản vẽ — người gọi append vào BlockTableRecord rồi AddNewlyCreatedDBObject.
    /// </summary>
    public static class EntityFactory
    {
        public static Polyline CreatePolyline(IReadOnlyList<Vector2> points, bool closed)
        {
            var polyline = new Polyline(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                polyline.AddVertexAt(i, points[i].ToPoint2d(), 0, 0, 0);
            }

            polyline.Closed = closed;
            return polyline;
        }

        public static Line CreateLine(Segment2 segment) =>
            new Line(segment.Start.ToPoint3d(), segment.End.ToPoint3d());

        /// <summary>Thêm entity vào một BlockTableRecord bất kỳ (không chỉ không gian hiện tại).</summary>
        public static ObjectId AppendTo(this Transaction tr, BlockTableRecord owner, Entity entity)
        {
            ObjectId id = owner.AppendEntity(entity);
            tr.AddNewlyCreatedDBObject(entity, true);
            return id;
        }

        /// <summary>
        /// Thêm hatch KHÔNG liên kết (associative = false) vào <paramref name="owner"/>, biên là các vòng điểm.
        /// Thứ tự gọi theo đúng yêu cầu của AutoCAD: append → PatternScale → SetHatchPattern → AppendLoop → EvaluateHatch.
        /// </summary>
        public static Hatch AppendHatch(
            this Transaction tr,
            BlockTableRecord owner,
            IReadOnlyList<IReadOnlyList<Vector2>> loops,
            string pattern,
            double scale,
            ObjectId layerId)
        {
            var hatch = new Hatch();
            hatch.SetDatabaseDefaults(owner.Database);
            hatch.LayerId = layerId;
            owner.AppendEntity(hatch);
            tr.AddNewlyCreatedDBObject(hatch, true);
            hatch.SetByLayer();

            try
            {
                FillHatch(hatch, loops, pattern, scale);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Mẫu hatch không có / biên lỗi: xóa hatch dở dang để không để lại đối tượng rỗng, rồi báo người gọi.
                hatch.Erase();
                throw;
            }

            return hatch;
        }

        /// <summary>
        /// Đặt màu / linetype / lineweight theo layer (ByLayer) — mọi nét TP-Arch vẽ đều theo layer.
        /// Gọi SAU khi entity đã nằm trong bản vẽ (đặt linetype theo tên cần database).
        /// </summary>
        public static void SetByLayer(this Entity entity)
        {
            entity.ColorIndex = 256;
            entity.Linetype = "ByLayer";
            entity.LineWeight = LineWeight.ByLayer;
        }

        private static void FillHatch(Hatch hatch, IReadOnlyList<IReadOnlyList<Vector2>> loops, string pattern, double scale)
        {
            hatch.PatternScale = scale > 0 ? scale : 1;
            hatch.SetHatchPattern(HatchPatternType.PreDefined, pattern);
            hatch.Associative = false;

            for (int i = 0; i < loops.Count; i++)
            {
                IReadOnlyList<Vector2> loop = loops[i];
                var vertices = new Point2dCollection();
                var bulges = new DoubleCollection();
                foreach (Vector2 p in loop)
                {
                    vertices.Add(p.ToPoint2d());
                    bulges.Add(0);
                }

                // Khép vòng: điểm cuối = điểm đầu.
                vertices.Add(loop[0].ToPoint2d());
                bulges.Add(0);

                HatchLoopTypes type = i == 0 ? HatchLoopTypes.External | HatchLoopTypes.Polyline : HatchLoopTypes.Polyline;
                hatch.AppendLoop(type, vertices, bulges);
            }

            hatch.EvaluateHatch(true);
        }
    }
}
