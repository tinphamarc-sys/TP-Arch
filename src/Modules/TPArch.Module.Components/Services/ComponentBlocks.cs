using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD.Interop;

namespace TPArch.Module.Components.Services
{
    /// <summary>Block cột / dầm / sàn có TÊN + thuộc tính ẩn (ADR-0011 I5) — phần chung nằm ở <see cref="ToolBlocks"/> (lớp Cad).</summary>
    internal static class ComponentBlocks
    {
        public static int CountLiveReferences(BlockTableRecord block) => ToolBlocks.CountLiveReferences(block);

        public static ObjectId Create(Transaction tr, Database db, string name, string comment) => ToolBlocks.Create(tr, db, name, comment);

        public static ObjectId Prepare(Transaction tr, Database db, BlockReference reference, string name, string prefix, string comment) =>
            ToolBlocks.Prepare(tr, db, reference, name, prefix, comment);

        public static void PurgeUnused(Transaction tr, ObjectId blockId, string prefix) => ToolBlocks.PurgeUnused(tr, blockId, prefix);

        public static void PurgeOrphans(Transaction tr, Database db, params string[] prefixes) => ToolBlocks.PurgeOrphans(tr, db, prefixes);

        public static void AddAttributeDefinitions(Transaction tr, Database db, ObjectId blockId, IEnumerable<(string Tag, string Prompt)> tags, Point3d at) =>
            ToolBlocks.AddAttributeDefinitions(tr, db, blockId, tags, at);

        public static void SetAttributes(Transaction tr, BlockReference reference, IReadOnlyDictionary<string, string> values) =>
            ToolBlocks.SetAttributes(tr, reference, values);

        public static bool IsCopy(Transaction tr, Database db, BlockReference reference, Func<DBObject, bool> sameKind) =>
            ToolBlocks.IsCopy(tr, db, reference, sameKind);

        /// <summary>
        /// Có sửa chưa đồng bộ (dời / xoay / lật / thuộc tính khác vân tay) — vd. file đối tác mở thẳng chưa quét. Lệnh vẽ lại hàng loạt không
        /// được ghi đè im lặng những sửa này (ADR-0011 nguyên tắc 4).
        /// </summary>
        public static bool HasPendingEdits(Transaction tr, BlockReference reference) => ToolBlocks.HasPendingEdits(tr, reference);
    }
}
