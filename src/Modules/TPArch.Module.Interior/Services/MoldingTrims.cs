using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Core.Geometry;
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
        /// <param name="cut">
        /// Bản chép của một chỉ: các đầu nét bị chỉ gốc che, ở chỗ của bản chép (<see cref="Moved"/>). Nét chép theo dừng đúng chỗ đó cũng được nhớ → xóa bản chép thì nét ấy dài ra lại.
        /// </param>
        public static List<MoldingTrim> Apply(Transaction tr, Database db, ObjectId spaceId, MoldingCover cover, IReadOnlyList<MoldingTrim>? cut = null)
        {
            var result = new List<MoldingTrim>();
            bool Copied(Entity entity, int vertex, Vector2 at)
            {
                if (!(cut?.FirstOrDefault(c => c.Trimmed.IsEqualTo(at, Same)) is MoldingTrim from))
                {
                    return false;
                }

                result.Add(Record(entity, vertex, from.Original, at));
                return true;
            }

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
                    if (Copied(line, 0, a) || Copied(line, 1, b))
                    {
                        continue;
                    }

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
                    if (Copied(polyline, 0, V(polyline.GetPoint2dAt(0))) || Copied(polyline, last, V(polyline.GetPoint2dAt(last))))
                    {
                        continue;
                    }

                    TrimVertex(polyline, 0, 1, Math.Abs(polyline.GetBulgeAt(0)) < 1e-9, cover, result);
                    TrimVertex(polyline, last, last - 1, Math.Abs(polyline.GetBulgeAt(last - 1)) < 1e-9, cover, result);
                }
            }

            return result;
        }

        /// <summary>Các đầu nét đã cắt, ở chỗ mới sau phép <paramref name="map"/>.</summary>
        public static List<MoldingTrim> Moved(IEnumerable<MoldingTrim> trims, PlanarMap map) =>
            trims.Select(t => new MoldingTrim { Handle = t.Handle, Vertex = t.Vertex, Original = map.Apply(t.Original), Trimmed = map.Apply(t.Trimmed) }).ToList();

        /// <summary>
        /// Chỉ vừa bị sửa, bị xóa: đầu nét còn đúng chỗ đã cắt → trả lại như cũ; nét được dời, xoay, lật, phóng CÙNG chỉ (<paramref name="map"/>) → vẫn đang bị che, chỉ nhớ chỗ mới
        /// (<c>Carried</c>); người dùng đã tự sửa → giữ nguyên, đếm (<c>Kept</c>) để báo.
        /// </summary>
        public static (List<MoldingTrim> Carried, int Kept) Follow(Transaction tr, Database db, IEnumerable<MoldingTrim> trims, PlanarMap? map)
        {
            var carried = new List<MoldingTrim>();
            int kept = 0;
            foreach ((MoldingTrim trim, Vector2? now) in Standing(tr, db, trims))
            {
                if (now is Vector2 end && end.IsEqualTo(trim.Trimmed, Same))
                {
                    SetEnd(tr, db, trim, trim.Original);
                }
                else if (now is Vector2 along && map != null && along.IsEqualTo(map.Apply(trim.Trimmed), Same))
                {
                    carried.AddRange(Moved(new[] { trim }, map));
                }
                else if (!(now is Vector2 back && back.IsEqualTo(trim.Original, Same))) // còn nguyên chỗ gốc: đã trả rồi
                {
                    kept++;
                }
            }

            return (carried, kept);
        }

        /// <summary>
        /// Dải chỉ vẫn đúng chỗ, đúng cỡ (người dùng chỉ sửa riêng một nét phụ, OOPS vừa đưa dải về): che đúng những nét đang nhớ, không tìm thêm nét khác phía sau. Người dùng đã tự sửa đầu
        /// nét → giữ nguyên, đếm (<c>Kept</c>) để báo.
        /// </summary>
        public static (List<MoldingTrim> Hidden, int Kept) Renew(Transaction tr, Database db, IEnumerable<MoldingTrim> trims)
        {
            var hidden = new List<MoldingTrim>();
            int kept = 0;
            foreach ((MoldingTrim trim, Vector2? now) in Standing(tr, db, trims))
            {
                bool back = now is Vector2 end && end.IsEqualTo(trim.Original, Same); // lúc xóa dải đã trả
                if (back)
                {
                    SetEnd(tr, db, trim, trim.Trimmed);
                }

                if (back || (now is Vector2 cut && cut.IsEqualTo(trim.Trimmed, Same)))
                {
                    hidden.Add(trim);
                }
                else
                {
                    kept++;
                }
            }

            return (hidden, kept);
        }

        /// <summary>Các nét đã cắt mà còn trong bản vẽ, đầu đã cắt đang ở đâu (null = nét không còn đỉnh đó).</summary>
        private static List<(MoldingTrim Trim, Vector2? Now)> Standing(Transaction tr, Database db, IEnumerable<MoldingTrim> trims) =>
            trims.Where(t => db.TryGetObjectId(new Handle(t.Handle), out ObjectId id) && !id.IsNull && !id.IsErased)
                .Select(t => (t, End(tr.GetObject(db.GetObjectId(false, new Handle(t.Handle), 0), OpenMode.ForRead, false, true), t.Vertex))).ToList();

                /// <summary>Đầu nét đang ở đâu; nét không còn là LINE / polyline có đỉnh đó → null.</summary>
        private static Vector2? End(DBObject obj, int vertex) => obj switch
        {
            Line line when vertex <= 1 => V(vertex == 0 ? line.StartPoint : line.EndPoint),
            Polyline polyline when vertex >= 0 && vertex < polyline.NumberOfVertices => V(polyline.GetPoint2dAt(vertex)),
            _ => null,
        };

        /// <summary>Dời đầu nét tới <paramref name="at"/>, kể cả nét trên layer khóa (không mở khóa layer của người dùng).</summary>
        private static void SetEnd(Transaction tr, Database db, MoldingTrim trim, Vector2 at)
        {
            DBObject obj = tr.GetObject(db.GetObjectId(false, new Handle(trim.Handle), 0), OpenMode.ForWrite, false, true);
            if (obj is Polyline polyline)
            {
                polyline.SetPointAt(trim.Vertex, new Point2d(at.X, at.Y));
            }
            else if (obj is Line line && trim.Vertex == 0)
            {
                line.StartPoint = new Point3d(at.X, at.Y, line.StartPoint.Z);
            }
            else if (obj is Line other)
            {
                other.EndPoint = new Point3d(at.X, at.Y, other.EndPoint.Z);
            }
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

        private static Vector2 V(Point2d p) => new Vector2(p.X, p.Y);
    }
}
