using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;

namespace TPArch.Module.Components.Services
{
    /// <summary>Block cột / dầm / sàn có TÊN + thuộc tính ẩn (ADR-0011 I5) — phần chung nằm ở <see cref="ToolBlocks"/> (lớp Cad).</summary>
    internal static class ComponentBlocks
    {
        public static int CountLiveReferences(BlockTableRecord block) => ToolBlocks.CountLiveReferences(block);

        public static ObjectId Create(Transaction tr, Database db, string name, string comment) => ToolBlocks.Create(tr, db, name, comment);

        public static void PurgeUnused(Transaction tr, ObjectId blockId, string prefix) => ToolBlocks.PurgeUnused(tr, blockId, prefix);

        public static void PurgeOrphans(Transaction tr, Database db, params string[] prefixes) => ToolBlocks.PurgeOrphans(tr, db, prefixes);

        public static void AddAttributeDefinitions(Transaction tr, Database db, ObjectId blockId, IEnumerable<(string Tag, string Prompt)> tags, Point3d at) =>
            ToolBlocks.AddAttributeDefinitions(tr, db, blockId, tags, at);

        public static void SetAttributes(Transaction tr, BlockReference reference, IReadOnlyDictionary<string, string> values) =>
            ToolBlocks.SetAttributes(tr, reference, values);

        public static bool IsCopy(Transaction tr, Database db, BlockReference reference, Func<DBObject, bool> sameKind) =>
            ToolBlocks.IsCopy(tr, db, reference, sameKind);

        /// <summary>
        /// Bản chèn đã mang đúng dữ liệu, thuộc tính, layer (⚙ Tiêu chuẩn hoặc layer người dùng tự chọn) và vân tay → vẽ lại không ghi gì (AGENTS mục 33: chỉ vẽ lại thứ thay đổi; ⟳ không thành một bước
        /// Ctrl+Z rỗng làm đứt chuỗi hoàn tác).
        /// </summary>
        public static bool UpToDate(Transaction tr, BlockReference reference, DataEnvelope wanted, IReadOnlyDictionary<string, string> values, ObjectId layer) =>
            EnvelopeStore.Read(tr, reference) is DataEnvelope stored
            && string.Equals(stored.Payload, wanted.Payload, StringComparison.Ordinal)
            && Fingerprints.OnLayer(tr, reference, layer)
            && ToolBlocks.HasTexts(tr, reference, values)
            && Fingerprints.Read(tr, reference) is BimFingerprint print && print.Handle == reference.Handle.Value
            && ComponentEditSync.Relevant(print, Fingerprints.Capture(tr, reference, print.BimId, print.Kind)).Count == 0;

        /// <summary>Ghi dữ liệu, thuộc tính, layer, vân tay lên bản chèn. Chữ thuộc tính đổi ngay tại chỗ: màu, cỡ, chỗ người dùng đã chỉnh còn nguyên.</summary>
        public static void Write(Transaction tr, BlockReference reference, DataEnvelope data, IReadOnlyDictionary<string, string> values, string id, string kind, ObjectId layer)
        {
            reference = tr.ForWriting(reference);
            ToolBlocks.SetTexts(tr, reference, values);
            EnvelopeStore.Write(tr, reference, data);
            Fingerprints.StampOnLayer(tr, reference, id, kind, layer);
        }

        /// <summary>Bản chèn bị lật (MIRROR) hoặc phóng (SCALE).</summary>
        public static bool Distorted(BlockReference reference) =>
            !reference.Normal.IsEqualTo(Vector3d.ZAxis) || Math.Abs(reference.ScaleFactors.X - 1) > 1e-9 || Math.Abs(reference.ScaleFactors.Y - 1) > 1e-9;

        /// <summary>
        /// Đặt bản chèn (đang mở ghi) về tỷ lệ 1, không lật, tại <paramref name="at"/>, góc <paramref name="rotation"/>; các nét <paramref name="keep"/> trong khối đổi theo để hình trên bản vẽ không nhúc nhích.
        /// Thuộc tính người dùng đã dời giữ độ lệch.
        /// </summary>
        public static void Straighten(Transaction tr, BlockReference reference, Point3d at, double rotation, IEnumerable<Entity> keep)
        {
            Dictionary<string, Vector3d> moved = ToolBlocks.MovedAttributes(tr, reference);
            Matrix3d old = reference.BlockTransform;
            reference.Normal = Vector3d.ZAxis;
            reference.ScaleFactors = new Scale3d(1);
            reference.Rotation = rotation;
            reference.Position = at;
            Matrix3d change = reference.BlockTransform.Inverse() * old;
            foreach (Entity entity in keep)
            {
                try
                {
                    tr.ForWriting(entity).TransformBy(change);
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Hình không co giãn lệch được (cung, khối…): để nguyên.
                }
            }

            ToolBlocks.SetAttributes(tr, reference, new Dictionary<string, string>(), moved); // dựng lại thuộc tính theo thế mới, chữ giữ nguyên
        }

        /// <summary>Dời / xoay bản chèn (cả thuộc tính, nét người dùng thêm trong khối) từ thế đang thấy sang thế mới; trùng rồi → không đụng tới. Trả true nếu đã dời.</summary>
        public static bool Carry(Transaction tr, BlockReference reference, Vector2 from, double fromAngle, Vector2 to, double toAngle)
        {
            double turn = Math.IEEERemainder(toAngle - fromAngle, 2 * Math.PI);
            if (from.DistanceTo(to) <= 1e-6 && Math.Abs(turn) <= 1e-9)
            {
                return false;
            }

            reference = tr.ForWriting(reference);
            reference.TransformBy(Matrix3d.Displacement(new Vector3d(to.X - from.X, to.Y - from.Y, 0)));
            reference.TransformBy(Matrix3d.Rotation(turn, Vector3d.ZAxis, new Point3d(to.X, to.Y, reference.Position.Z)));
            return true;
        }

        /// <summary>
        /// Có sửa chưa đồng bộ (dời / xoay / lật / thuộc tính khác vân tay) — vd. file đối tác mở thẳng chưa quét. Lệnh vẽ lại hàng loạt không
        /// được ghi đè im lặng những sửa này (ADR-0011 nguyên tắc 4).
        /// </summary>
        public static bool HasPendingEdits(Transaction tr, BlockReference reference) => ToolBlocks.HasPendingEdits(tr, reference);
    }
}
