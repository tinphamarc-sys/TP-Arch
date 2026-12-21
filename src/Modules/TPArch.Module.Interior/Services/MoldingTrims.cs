using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Core.Interior;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Chỉ nhiều điểm che nét thấy cạnh tường phía sau (người dùng 21/12 "phào phải che được nét thấy của cạnh tường"; "tool phải tự nhớ, khi người dùng chọn vào phào để xóa, thì
    /// tường thấy phải tự trở lại"): nét CAD THƯỜNG (Line / polyline hở, không phải nét tool) có đầu nằm sau chỉ → dời đầu đó xuống đáy chỉ và NHỚ toạ độ gốc trong dấu của chỉ
    /// (<see cref="MoldingMark.Trims"/>). Xóa / sửa chỉ → trả lại, chỉ khi đầu nét còn đúng chỗ đã cắt (người dùng tự sửa → giữ, đếm để báo). Hình học: Core
    /// <see cref="MoldingRunRules.TrimEnd"/>. Gọi trong lệnh (transaction ghi) — cùng một bước Ctrl+Z với việc sửa chỉ.
    /// </summary>
    internal static class MoldingTrims
    {
        private const double Same = 0.01;

        private static readonly RXClass LineClass = RXObject.GetClass(typeof(Line));

        private static readonly RXClass PolylineClass = RXObject.GetClass(typeof(Polyline));

        /// <summary>Cắt các nét thấy nằm sau chỉ trong cùng không gian; trả bản ghi để nhớ.</summary>
        public static List<MoldingTrim> Apply(Transaction tr, Database db, ObjectId spaceId, MoldingCover cover)
        {
            var result = new List<MoldingTrim>();
            if (spaceId.IsNull)
            {
                return result;
            }

            var space = (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead);
            var lockedLayers = new Dictionary<ObjectId, bool>();
            foreach (ObjectId id in space)
            {
                if (id.IsErased || !(id.ObjectClass.IsDerivedFrom(LineClass) || id.ObjectClass.IsDerivedFrom(PolylineClass)))
                {
                    continue;
                }

                var entity = (Entity)tr.GetObject(id, OpenMode.ForRead);
                if (!entity.Visible || Locked(tr, entity.LayerId, lockedLayers) || LayerLinetypeScales.HasToolData(entity))
                {
                    continue; // nét tool (bộ triển khai, chỉ, tường…) tự vẽ lại theo dữ liệu — không đụng
                }

                if (entity is Line line)
                {
                    Vector2 a = V(line.StartPoint), b = V(line.EndPoint);
                    if (MoldingRunRules.TrimEnd(cover, a, b) is Vector2 na)
                    {
                        line.UpgradeOpen();
                        line.StartPoint = new Point3d(na.X, na.Y, line.StartPoint.Z);
                        result.Add(Record(line, 0, a, na));
                    }
                    else if (MoldingRunRules.TrimEnd(cover, b, a) is Vector2 nb)
                    {
                        line.UpgradeOpen();
                        line.EndPoint = new Point3d(nb.X, nb.Y, line.EndPoint.Z);
                        result.Add(Record(line, 1, b, nb));
                    }
                }
                else if (entity is Polyline polyline && !polyline.Closed && polyline.NumberOfVertices >= 2)
                {
                    int last = polyline.NumberOfVertices - 1;
                    TrimVertex(polyline, 0, 1, Math.Abs(polyline.GetBulgeAt(0)) < 1e-9, cover, result);
                    TrimVertex(polyline, last, last - 1, Math.Abs(polyline.GetBulgeAt(last - 1)) < 1e-9, cover, result);
                }
            }

            return result;
        }

        /// <summary>Trả lại các đầu nét đã cắt; trả số nét người dùng đã tự sửa (giữ nguyên).</summary>
        public static int Restore(Transaction tr, Database db, IEnumerable<MoldingTrim> trims)
        {
            int kept = 0;
            foreach (MoldingTrim trim in trims ?? Array.Empty<MoldingTrim>())
            {
                if (!db.TryGetObjectId(new Handle(trim.Handle), out ObjectId id) || id.IsNull || id.IsErased)
                {
                    continue; // người dùng đã xóa nét
                }

                DBObject obj = tr.GetObject(id, OpenMode.ForRead, false, true);
                if (obj is Line line && trim.Vertex <= 1)
                {
                    Point3d now = trim.Vertex == 0 ? line.StartPoint : line.EndPoint;
                    if (!V(now).IsEqualTo(trim.Trimmed, Same))
                    {
                        kept++;
                        continue;
                    }

                    tr.GetObject(id, OpenMode.ForWrite, false, true); // layer khóa vẫn trả được (không mở khóa layer của người dùng)
                    var back = new Point3d(trim.Original.X, trim.Original.Y, now.Z);
                    if (trim.Vertex == 0)
                    {
                        line.StartPoint = back;
                    }
                    else
                    {
                        line.EndPoint = back;
                    }
                }
                else if (obj is Polyline polyline && trim.Vertex >= 0 && trim.Vertex < polyline.NumberOfVertices)
                {
                    Point2d now = polyline.GetPoint2dAt(trim.Vertex);
                    if (!new Vector2(now.X, now.Y).IsEqualTo(trim.Trimmed, Same))
                    {
                        kept++;
                        continue;
                    }

                    tr.GetObject(id, OpenMode.ForWrite, false, true);
                    polyline.SetPointAt(trim.Vertex, new Point2d(trim.Original.X, trim.Original.Y));
                }
                else
                {
                    kept++;
                }
            }

            return kept;
        }

        private static void TrimVertex(Polyline polyline, int vertex, int neighbor, bool straight, MoldingCover cover, List<MoldingTrim> result)
        {
            if (!straight)
            {
                return;
            }

            Point2d p = polyline.GetPoint2dAt(vertex), q = polyline.GetPoint2dAt(neighbor);
            var end = new Vector2(p.X, p.Y);
            if (MoldingRunRules.TrimEnd(cover, end, new Vector2(q.X, q.Y)) is Vector2 cut)
            {
                if (!polyline.IsWriteEnabled)
                {
                    polyline.UpgradeOpen();
                }

                polyline.SetPointAt(vertex, new Point2d(cut.X, cut.Y));
                result.Add(Record(polyline, vertex, end, cut));
            }
        }

        private static MoldingTrim Record(Entity entity, int vertex, Vector2 original, Vector2 trimmed) =>
            new MoldingTrim { Handle = entity.Handle.Value, Vertex = vertex, Original = original, Trimmed = trimmed };

        private static bool Locked(Transaction tr, ObjectId layerId, Dictionary<ObjectId, bool> cache)
        {
            if (!cache.TryGetValue(layerId, out bool locked))
            {
                locked = tr.GetObject(layerId, OpenMode.ForRead) is LayerTableRecord layer && (layer.IsLocked || layer.IsFrozen || layer.IsOff);
                cache[layerId] = locked;
            }

            return locked;
        }

        private static Vector2 V(Point3d p) => new Vector2(p.X, p.Y);
    }
}
