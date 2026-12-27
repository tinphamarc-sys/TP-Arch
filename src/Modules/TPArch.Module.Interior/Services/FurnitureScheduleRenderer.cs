using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Bảng thống kê đồ nội thất (R4b): đối tượng AutoCAD Table (ADR-0011 I7d), dữ liệu "tpa.furnitureschedule" + vân tay; cột Phòng = số phòng
    /// chứa điểm chèn đồ. Cập nhật = chỉ sửa ô có số liệu đổi, giữ mọi thứ người dùng sửa tay (<see cref="ToolTables"/>; bảng *U cũ chuyển sang Table).
    /// </summary>
    internal static class FurnitureScheduleRenderer
    {
        public static ObjectId Create(Transaction tr, Database db, ProjectSettings settings, FurnitureSchedule schedule, Point3d topLeft, out int rows)
        {
            List<FurnitureScheduleRow> data = Rows(tr, db);
            rows = data.Count;
            return ToolTables.Create(tr, db, FurnitureRules.Table(data, schedule), topLeft, RoomScheduleRenderer.Layer(tr, db, settings),
                FurnitureScheduleStorage.Serializer.Wrap(schedule), BimKinds.Schedule);
        }

        /// <summary>Dòng thống kê: mọi đồ trong không gian hiện tại + số phòng chứa điểm chèn.</summary>
        public static List<FurnitureScheduleRow> Rows(Transaction tr, Database db)
        {
            List<Room> rooms = RoomReader.All(tr, db).Select(r => r.Room).ToList();
            var items = FurnitureStore.All(tr, db).Select(f =>
            {
                var point = new Vector2(f.Position.X, f.Position.Y);
                Room? room = rooms.FirstOrDefault(r => RoomRules.Covers(r, point));
                return (f.Furniture, room is null ? string.Empty : RoomRules.ShortName(room));
            }).ToList();
            return FurnitureRules.Rows(items);
        }

        /// <summary>Vẽ lại mọi bảng thống kê đồ nội thất (bỏ qua bảng có ô sửa tay chưa quét + báo). Trả về số bảng.</summary>
        public static int UpdateAll(Transaction tr, Database db)
        {
            List<BlockReference> schedules = Schedules(tr, db);
            if (schedules.Count == 0)
            {
                return 0;
            }

            List<FurnitureScheduleRow> data = Rows(tr, db);
            int skipped = 0;
            foreach (BlockReference reference in schedules)
            {
                if (ToolTables.HasPendingEdits(tr, reference))
                {
                    skipped++;
                    continue;
                }

                ToolTables.Render(tr, db, reference, Content(tr, reference, data), BimKinds.Schedule);
            }

            ToolTables.ReportSkipped(db, skipped);
            return schedules.Count - skipped;
        }

        public static TableSpec Content(Transaction tr, BlockReference reference, IReadOnlyList<FurnitureScheduleRow> data) =>
            FurnitureRules.Table(data, FurnitureScheduleStorage.Serializer.Unwrap(EnvelopeStore.Read(tr, reference)!));

        /// <summary>Bảng nội thất (Table, hoặc block *U của bản vẽ trước I7d) trong mọi không gian — gom trước rồi mới vẽ lại.</summary>
        private static List<BlockReference> Schedules(Transaction tr, Database db)
        {
            var result = new List<BlockReference>();
            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            var blocks = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId spaceId in blocks)
            {
                var space = (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead);
                if (!space.IsLayout)
                {
                    continue;
                }

                foreach (ObjectId id in space)
                {
                    if (!id.IsErased && id.ObjectClass.IsDerivedFrom(referenceClass)
                        && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference
                        && !reference.ExtensionDictionary.IsNull
                        && FurnitureScheduleStorage.IsSchedule(EnvelopeStore.Read(tr, reference)))
                    {
                        result.Add(reference);
                    }
                }
            }

            return result;
        }
    }

    /// <summary>Nguồn bảng thống kê nội thất cho đồng bộ trong phiên + bộ áp đối tác dùng chung (đếm đồ trong bản vẽ).</summary>
    internal sealed class FurnitureTableSource : IToolTableSource
    {
        public string Kind => BimKinds.Schedule;

        public bool Handles(DataEnvelope? envelope) => FurnitureScheduleStorage.IsSchedule(envelope);

        public TableSpec? Content(Transaction tr, Database db, BlockReference table) =>
            Handles(EnvelopeStore.Read(tr, table)) ? FurnitureScheduleRenderer.Content(tr, table, FurnitureScheduleRenderer.Rows(tr, db)) : null;

        /// <summary>Mọi ô do tool tính từ bản vẽ: không có ô nào đổi được mô hình, bảng giữ chữ người dùng gõ.</summary>
        public IReadOnlyList<TableCellEdit> ApplyCells(Transaction tr, Database db, BlockReference table, IReadOnlyList<TableCellEdit> cells, ICollection<string> notes) => Array.Empty<TableCellEdit>();
    }
}
