using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Nét kéo được trong khối của ký hiệu trên mặt bằng: các đỉnh đường cắt, khung vùng trích. Kéo chỗ gãy bằng tay nắm (<see cref="ViewGripOverrule"/>) hay sửa nét khi mở khối (BEDIT,
    /// REFEDIT) đều hiện ra ở đây; đổi thành số liệu ở Core <see cref="CutShape"/>, <see cref="CalloutShape"/>.
    /// </summary>
    internal static class FrameShapes
    {
        /// <summary>Vai trò của nét đường cắt mảnh trong khối.</summary>
        public const string PathRole = "duong";

        /// <summary>Vai trò của khung vùng trích.</summary>
        public const string BoxRole = "khung";

        /// <summary>Vòng tên vùng trích.</summary>
        public const string RingRole = "vong";

        /// <summary>Nét đậm ở đầu, ở chỗ gãy của đường cắt.</summary>
        public const string ThickRole = "dam";

        /// <summary>Mũi tên phía nhìn.</summary>
        public const string StartArrowRole = "mui/dau", EndArrowRole = "mui/cuoi";

        /// <summary>Khóa mọi nét của ký hiệu đường cắt, vùng trích.</summary>
        private static readonly HashSet<string> SymbolKeys = new HashSet<string>(new (string Role, int Count)[]
        {
            (PathRole, 1), (BoxRole, 1), (RingRole, 1), (ThickRole, 60), (StartArrowRole, 2), (EndArrowRole, 2),
            (TextRole(ViewSymbolAttributeTags.CutName), 1), (TextRole(ViewSymbolAttributeTags.CutNameEnd), 1), (TextRole(ViewSymbolAttributeTags.CalloutName), 1),
        }.SelectMany(r => Enumerable.Range(0, r.Count).Select(i => ViewParts.Key(r.Role, i))), StringComparer.Ordinal);

        /// <summary>Vai trò của chữ thuộc tính <paramref name="tag"/>.</summary>
        public static string TextRole(string tag) => "chu/" + tag;

        /// <summary>Nét rời ra từ đường cắt, vùng trích người dùng đã EXPLODE: vẫn là ký hiệu trên mặt bằng, trích đoạn không chép vào.</summary>
        public static bool IsSymbolPiece(Entity entity) => PartLooks.ReadMark(entity) is PartMark mark && SymbolKeys.Contains(mark.Key);

        /// <summary>Ký hiệu do tool vẽ, kéo được. Khối động, khối người dùng tự thay vào thì không: đúng như AutoCAD.</summary>
        public static bool IsOurs(Transaction tr, ViewFrameItem item) =>
            item.Cut != null ? ToolBlocks.Ours(tr, item.Reference, SymbolObjects.SectionCutPrefix, ViewRenderer.CutComment)
            : item.Callout != null && ToolBlocks.Ours(tr, item.Reference, SymbolObjects.CalloutPrefix, ViewRenderer.CalloutComment);

        /// <summary>Nét trong khối đã khác số liệu.</summary>
        public static bool Edited(Transaction tr, ViewFrameItem item) => IsOurs(tr, item)
            && (item.Cut != null ? CutShape.Redrawn(item.Cut, Path(tr, item.Reference.BlockTableRecord)) : CalloutShape.Redrawn(item.Callout!, Box(tr, item.Reference.BlockTableRecord)));

        /// <summary>Các đỉnh của đường cắt, theo toạ độ khối. Nét bị xóa, cắt khúc, uốn cong → null: theo số liệu.</summary>
        public static List<Vector2>? Path(Transaction tr, ObjectId blockId)
        {
            switch (Find(tr, blockId, PathRole))
            {
                case Line line:
                    return new List<Vector2> { line.StartPoint.ToVector2(), line.EndPoint.ToVector2() };
                case Polyline path when !path.Closed && !path.HasBulges && path.NumberOfVertices >= 2:
                    return Vertices(path);
                default:
                    return null;
            }
        }

        /// <summary>Khung vùng trích, theo toạ độ khối. Không còn là hình chữ nhật ngay ngắn → null: theo số liệu.</summary>
        public static (Vector2 Min, Vector2 Max)? Box(Transaction tr, ObjectId blockId)
        {
            if (!(Find(tr, blockId, BoxRole) is Polyline { Closed: true, HasBulges: false, NumberOfVertices: 4 } frame))
            {
                return null;
            }

            List<Vector2> corners = Vertices(frame);
            var min = new Vector2(corners.Min(p => p.X), corners.Min(p => p.Y));
            var max = new Vector2(corners.Max(p => p.X), corners.Max(p => p.Y));
            bool square = new[] { min, new Vector2(max.X, min.Y), max, new Vector2(min.X, max.Y) }.All(p => corners.Any(c => c.DistanceTo(p) <= CutShape.Slack));
            return square ? (min, max) : ((Vector2 Min, Vector2 Max)?)null;
        }

        /// <summary>Kéo đường cắt gãy: đặt lại các đỉnh của nét trong khối.</summary>
        public static void PullPath(Transaction tr, ObjectId blockId, IReadOnlyList<Vector2> local)
        {
            if (!(Find(tr, blockId, PathRole) is Polyline path))
            {
                return;
            }

            path = tr.ForWriting(path);
            for (int i = 0; i < local.Count; i++)
            {
                var at = new Point2d(local[i].X, local[i].Y);
                if (i < path.NumberOfVertices)
                {
                    path.SetPointAt(i, at);
                }
                else
                {
                    path.AddVertexAt(i, at, 0, 0, 0);
                }
            }

            while (path.NumberOfVertices > local.Count)
            {
                path.RemoveVertexAt(path.NumberOfVertices - 1); // chỗ gãy kéo hết: hai đoạn nhập một
            }
        }

        /// <summary>
        /// Gốc khối sắp dời theo hình vừa nhận (<paramref name="seen"/> → <paramref name="pose"/>): nét người dùng thêm hoặc đã sửa trong khối đứng yên chỗ đang thấy; nét vừa nhận thành nét
        /// của tool, vẽ lại theo số mới. Khối phải là của riêng bản chèn này.
        /// </summary>
        public static void Settle(Transaction tr, Database db, ObjectId blockId, string role, BlockPose seen, BlockPose pose)
        {
            ObjectId shapeId = Find(tr, blockId, role)?.ObjectId ?? ObjectId.Null;
            foreach (Entity entity in Contents(tr, blockId).ToList())
            {
                PartMark? mark = PartLooks.ReadMark(entity);
                string shape = PartLooks.Read(tr, entity).Shape;
                if (mark != null && shape == mark.Written.Shape)
                {
                    continue;
                }

                if (entity.ObjectId != shapeId)
                {
                    Carry(tr.ForWriting(entity), seen, pose);
                }
                else if (mark != null)
                {
                    PartLooks.WriteMark(tr, db, entity, new PartMark(mark.Key, new PartLook(shape, mark.Written.Dress, mark.Written.Text)));
                }
            }
        }

        private static void Carry(Entity entity, BlockPose seen, BlockPose pose)
        {
            if (seen.Uniform)
            {
                entity.TransformBy(Transform(pose).Inverse() * Transform(seen));
                return;
            }

            // Khối đang giãn một chiều: cung, chữ không giãn theo được → chỉ dời theo tâm.
            Extents3d? bounds = null;
            try
            {
                bounds = entity.Bounds;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // nét không có khung bao: để yên
            }

            if (bounds is Extents3d box)
            {
                var middle = new Vector2((box.MinPoint.X + box.MaxPoint.X) / 2, (box.MinPoint.Y + box.MaxPoint.Y) / 2);
                Vector2 to = pose.Local(seen.Apply(middle));
                entity.TransformBy(Matrix3d.Displacement(new Vector3d(to.X - middle.X, to.Y - middle.Y, 0)));
            }
        }

        private static Matrix3d Transform(BlockPose pose) => Matrix3d.AlignCoordinateSystem(Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
            pose.At.ToPoint3d(), new Vector3d(pose.X.X, pose.X.Y, 0), new Vector3d(pose.Y.X, pose.Y.Y, 0), Vector3d.ZAxis * pose.Size);

        private static List<Vector2> Vertices(Polyline line) => Enumerable.Range(0, line.NumberOfVertices).Select(i => line.GetPoint3dAt(i).ToVector2()).ToList();

        private static IEnumerable<Entity> Contents(Transaction tr, ObjectId blockId) =>
            ((BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead)).Cast<ObjectId>().Where(id => !id.IsErased).Select(id => tr.GetObject(id, OpenMode.ForRead)).OfType<Entity>();

        /// <summary>
        /// Nét mang vai trò này. Người dùng chép nó ra trong khối → nét còn y nguyên; bị cắt thành nhiều khúc → null. Khối của bản cũ chưa có thẻ: đường gãy là nét mảnh hở từ ba đỉnh.
        /// </summary>
        private static Entity? Find(Transaction tr, ObjectId blockId, string role)
        {
            string key = ViewParts.Key(role);
            var found = new List<(Entity Entity, PartMark Mark)>();
            Entity? old = null;
            bool marked = false;
            foreach (Entity entity in Contents(tr, blockId))
            {
                PartMark? mark = PartLooks.ReadMark(entity);
                marked |= mark != null;
                if (mark?.Key == key)
                {
                    found.Add((entity, mark));
                }
                else if (mark is null && role == PathRole && entity is Polyline { Closed: false, HasWidth: false } line && line.NumberOfVertices >= 3)
                {
                    old ??= entity;
                }
            }

            return found.Count == 1 ? found[0].Entity
                : found.Count > 1 ? found.Where(f => PartLooks.Read(tr, f.Entity).Shape == f.Mark.Written.Shape).Select(f => f.Entity).FirstOrDefault()
                : marked ? null : old;
        }
    }
}
