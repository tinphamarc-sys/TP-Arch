using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using Column = TPArch.Core.Components.Column;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Cột người dùng đã EXPLODE (AGENTS mục 29: tool thôi quản, không khôi phục) còn để lại nét biên. Tường và dầm cạnh đó đang chừa chỗ cho cột; lần vẽ lại sau mà cho nét chạy xuyên qua hình cột thì bản vẽ
    /// đổi ở chỗ người dùng không hề sửa → nhớ handle nét biên trong bản vẽ (<see cref="ColumnRemainStorage"/>), coi như vật che. Xóa nét biên thì hết chừa; dời nét biên thì lần vẽ lại sau chừa chỗ mới.
    /// </summary>
    internal static class ColumnRemains
    {
        /// <summary>Lệch dưới mức này (mm) coi như cùng một nét.</summary>
        private const double Same = 0.5;

        /// <summary>Số cạnh của đa giác thay đường tròn, ngoại tiếp (như <see cref="ColumnRenderer.WorldOutline"/>).</summary>
        private const int RoundSegments = 48;

        /// <summary>Cột <paramref name="gone"/> vừa bị phá khối: tìm nét biên rời trong cùng không gian rồi ghi sổ. Không thấy (đóng thành khối khác, REGION…) → thôi.</summary>
        public static void Keep(Transaction tr, Database db, BlockReference gone, Column column)
        {
            if (gone.BlockTableRecord.IsNull || gone.BlockTableRecord.IsErased)
            {
                return;
            }

            ComponentShapes.LocalShape shape = ComponentShapes.Read(tr, gone.BlockTableRecord);
            Matrix3d transform = gone.BlockTransform;
            Vector2 World(Vector2 p) => new Point3d(p.X, p.Y, 0).TransformBy(transform).ToVector2();
            List<Vector2> outline = shape.Outline.Select(World).ToList();
            Vector2 center = World(shape.Center);
            double radius = World(shape.Center + new Vector2(shape.Radius, 0)).DistanceTo(center);
            var found = new List<ColumnRemain>();
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(gone.OwnerId, OpenMode.ForRead))
            {
                if (id.IsErased || !(id.ObjectClass.DxfName is string type) || (type != "LWPOLYLINE" && type != "CIRCLE") || !(tr.GetObject(id, OpenMode.ForRead) is Curve curve))
                {
                    continue;
                }

                bool match = outline.Count > 0
                    ? curve is Polyline polyline && polyline.Closed && SamePoints(ComponentShapes.Points(polyline), outline)
                    : radius > 0 && curve is Circle circle && circle.Center.ToVector2().DistanceTo(center) <= Same && Math.Abs(circle.Radius - radius) <= Same;
                if (match)
                {
                    found.Add(new ColumnRemain { Handle = curve.Handle.Value, LevelId = column.LevelId });
                }
            }

            if (found.Count > 0)
            {
                ColumnRemainSet next = Stored(tr, db).With(found, h => Live(db, h) != ObjectId.Null);
                EnvelopeStore.WriteNamed(tr, db, ColumnRemainStorage.Key, ColumnRemainStorage.Serializer.Wrap(next));
            }
        }

        /// <summary>Vật che còn lại trong không gian <paramref name="spaceId"/> theo hình hiện nay của nét biên.</summary>
        public static List<(string LevelId, IReadOnlyList<Vector2> Outline)> Read(Transaction tr, Database db, ObjectId spaceId)
        {
            var result = new List<(string LevelId, IReadOnlyList<Vector2> Outline)>();
            foreach (ColumnRemain item in Stored(tr, db).Items)
            {
                ObjectId id = Live(db, item.Handle);
                if (id.IsNull || !(tr.GetObject(id, OpenMode.ForRead) is Curve curve) || curve.OwnerId != spaceId)
                {
                    continue;
                }

                if (curve is Circle circle)
                {
                    double r = circle.Radius / Math.Cos(Math.PI / RoundSegments);
                    result.Add((item.LevelId, Enumerable.Range(0, RoundSegments).Select(i => 2 * Math.PI * i / RoundSegments)
                        .Select(a => circle.Center.ToVector2() + new Vector2(r * Math.Cos(a), r * Math.Sin(a))).ToList()));
                }
                else if (curve is Polyline polyline && polyline.Closed && ComponentShapes.Points(polyline) is { Count: >= 3 } points)
                {
                    result.Add((item.LevelId, points));
                }
            }

            return result;
        }

        private static ColumnRemainSet Stored(Transaction tr, Database db)
        {
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, ColumnRemainStorage.Key);
            if (envelope is null || !string.Equals(envelope.Type, ColumnRemainStorage.DataType, StringComparison.Ordinal))
            {
                return new ColumnRemainSet();
            }

            try
            {
                return ColumnRemainStorage.Serializer.Unwrap(envelope);
            }
            catch (System.Exception)
            {
                return new ColumnRemainSet(); // hỏng / bản mới hơn: coi như không có
            }
        }

        private static ObjectId Live(Database db, long handle) => db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? id : ObjectId.Null;

        private static bool SamePoints(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b) =>
            a.Count == b.Count && a.All(p => b.Any(q => q.DistanceTo(p) <= Same));
    }
}
