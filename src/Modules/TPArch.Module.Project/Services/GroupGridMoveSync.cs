using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Block nhóm Hệ trục (ADR-0022) bị dời / xoay bằng lệnh AutoCAD (MOVE, ROTATE, grip điểm chèn) — người dùng 26/11: "hệ lưới cột vẽ ra ở bất cứ trường hợp nào
    /// đều move tự do được, tool tự lưu thông tin để BIM". Nội dung định nghĩa giữ TOẠ ĐỘ THẬT nên chỗ đặt lưới đổi theo bản chèn gốc: mọi neo lưới trong block vẽ lại ở
    /// chỗ mới, gốc block = nút 1-A mới, bản chèn gốc về đúng gốc (không biến đổi). CHỈ lưới dời — tường / cột / dầm đứng yên (người dùng chốt 26/11). Co giãn / lật
    /// không nhận (chỉ giữ dời + xoay). Block đang mở sửa (B3) → bỏ qua (nội dung đang ở Model, đồng bộ trục rời lo).
    /// </summary>
    internal static class GroupGridMoveSync
    {
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long>? scope) => Moved(tr, db, scope).Count > 0;

        /// <summary>Áp mọi block Hệ trục đã dời; trả true nếu có (người gọi vẽ lại khung nhìn / bộ triển khai).</summary>
        public static bool Sync(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, ICollection<long>? scope, List<string> messages)
        {
            List<(ObjectId Block, GroupBlockData Data, ObjectId Source)> moved = Moved(tr, db, scope);
            if (moved.Count == 0)
            {
                return false;
            }

            var renderer = new GridRenderer(tr, db, settings);
            foreach ((ObjectId blockId, GroupBlockData data, ObjectId sourceId) in moved)
            {
                var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForWrite);
                var source = (BlockReference)tr.GetObject(sourceId, OpenMode.ForWrite, false, true); // cả khi bản chèn ở layer khóa
                Func<Vector2, Vector2> map = Map(source, record.Origin);
                if (Tilted(source))
                {
                    messages.Add("block hệ trục không co giãn / lật được — chỉ giữ dời / xoay");
                }

                Vector2? origin = null;
                foreach (ObjectId id in record.Cast<ObjectId>().ToList())
                {
                    if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference anchor) || !(GridReader.TryRead(tr, anchor) is PlacedGrid placed))
                    {
                        continue;
                    }

                    PlacedGrid now = placed.Transform(map).Follow(project.Grid);
                    renderer.Update((BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true), now); // trục + bóng vẽ lại TRONG định nghĩa (không gian của neo)
                    origin ??= now.FirstNode();
                }

                Vector2 at = origin ?? map(new Vector2(record.Origin.X, record.Origin.Y));
                record.Origin = at.ToPoint3d();
                data.OriginX = at.X;
                data.OriginY = at.Y;
                GroupBlockSpaces.Write(tr, blockId, data);
                source.Normal = Vector3d.ZAxis;
                source.Position = at.ToPoint3d();
                source.Rotation = 0;
                source.ScaleFactors = new Scale3d(1);
                GroupBlockSpaces.RefreshReferences(tr, blockId);
                messages.Add($"dời block {record.Name} → lưới trục ở chỗ mới (tường / cột giữ nguyên)");
            }

            messages.AddRange(renderer.Warnings);
            return true;
        }

        /// <summary>Block Hệ trục (không đang sửa) có bản chèn gốc lệch tư thế gốc (vị trí ≠ gốc block / có xoay / co giãn), trong phạm vi sửa.</summary>
        private static List<(ObjectId Block, GroupBlockData Data, ObjectId Source)> Moved(Transaction tr, Database db, ICollection<long>? scope)
        {
            var result = new List<(ObjectId, GroupBlockData, ObjectId)>();
            foreach ((ObjectId blockId, GroupBlockData data) in GroupBlockSpaces.Definitions(tr, db))
            {
                if (!string.Equals(data.Group, GroupBlockGroups.Grid, StringComparison.Ordinal) || data.Editing)
                {
                    continue;
                }

                var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                ObjectId source = GroupBlockSpaces.SourceReference(tr, db, record, data);
                if (source.IsNull || (scope != null && !scope.Contains(source.Handle.Value)))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(source, OpenMode.ForRead);
                if (!reference.BlockTransform.IsEqualTo(Matrix3d.Identity, new Autodesk.AutoCAD.Geometry.Tolerance(1e-9, 1e-6)))
                {
                    result.Add((blockId, data, source));
                }
            }

            return result;
        }

        /// <summary>Toạ độ thật trong định nghĩa → toạ độ thật mới: chỉ dời + xoay của bản chèn (bỏ co giãn / lật).</summary>
        private static Func<Vector2, Vector2> Map(BlockReference source, Point3d origin)
        {
            double angle = source.Rotation;
            var at = new Vector2(source.Position.X, source.Position.Y);
            var from = new Vector2(origin.X, origin.Y);
            return p =>
            {
                Vector2 d = p - from;
                return at + new Vector2((d.X * Math.Cos(angle)) - (d.Y * Math.Sin(angle)), (d.X * Math.Sin(angle)) + (d.Y * Math.Cos(angle)));
            };
        }

        private static bool Tilted(BlockReference source) =>
            Math.Abs(source.ScaleFactors.X - 1) > 1e-9 || Math.Abs(source.ScaleFactors.Y - 1) > 1e-9 || !source.Normal.IsParallelTo(Vector3d.ZAxis)
            || source.Normal.Z < 0;
    }
}
