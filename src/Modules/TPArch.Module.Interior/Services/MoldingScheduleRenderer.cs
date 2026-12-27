using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interior;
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
    /// Bảng thống kê chỉ trần (CT4, spec interior/ceiling-molding.md) / bảng len (spec skirting.md câu 6): AutoCAD Table như bảng đồ nội thất (ADR-0011 I7d), dữ liệu "tpa.moldingschedule" + vân tay. Dài theo mặt
    /// tường, cột Phòng = số phòng gắn (chế độ Phòng, theo tag hiện tại) hoặc phòng mà chỉ nằm theo. Vẽ / sửa / xóa chỉ → bảng tự cập nhật.
    /// </summary>
    internal static class MoldingScheduleRenderer
    {
        public static ObjectId Create(Transaction tr, Database db, ProjectSettings settings, MoldingSchedule schedule, Point3d topLeft, out int rows)
        {
            List<MoldingScheduleRow> data = Rows(tr, db, schedule.Place);
            rows = data.Count;
            return ToolTables.Create(tr, db, MoldingScheduleRules.Table(data, schedule), topLeft, RoomScheduleRenderer.Layer(tr, db, settings),
                MoldingScheduleStorage.Serializer.Wrap(schedule), BimKinds.Schedule);
        }

        /// <summary>Dòng thống kê: mọi chỉ mặt bằng ở Model của chỗ <paramref name="place"/> (bảng chỉ trần / bảng len — spec skirting.md câu 6).</summary>
        public static List<MoldingScheduleRow> Rows(Transaction tr, Database db, string? place)
        {
            List<(CeilingMolding Molding, List<Vector2> Edge, bool Closed)> moldings = MoldingEntities.AllPlan(tr, db);
            if (moldings.Count == 0)
            {
                return new List<MoldingScheduleRow>();
            }

            List<Room>? rooms = null;
            var items = new List<(CeilingMolding, double, string)>();
            foreach ((CeilingMolding molding, List<Vector2> edge, bool closed) in moldings)
            {
                if (molding.IsFloor != MoldingPlaces.IsFloor(place))
                {
                    continue;
                }

                rooms ??= RoomReader.All(tr, db).Select(r => r.Room).ToList(); // đọc phòng một lần
                Room? owner = MoldingRooms.OwnerOf(molding, edge, closed, rooms);
                items.Add((molding, MoldingScheduleRules.PieceLength(molding, edge, closed), owner is null ? molding.RoomName ?? string.Empty : RoomRules.ShortName(owner)));
            }

            return MoldingScheduleRules.Rows(items, place);
        }

        /// <summary>Vẽ lại mọi bảng chỉ trần (bỏ qua bảng có ô sửa tay chưa quét + báo). Không có bảng → không đọc chỉ nào.</summary>
        /// <param name="except">Bảng nơi gọi tự vẽ lại sau.</param>
        public static int UpdateAll(Transaction tr, Database db, ObjectId except = default)
        {
            List<BlockReference> schedules = Schedules(tr, db).Where(s => s.ObjectId != except).ToList();
            if (schedules.Count == 0)
            {
                return 0;
            }

            var data = new Dictionary<string, List<MoldingScheduleRow>>(); // đọc chỉ một lần cho mỗi chỗ (trần / sàn)
            int skipped = 0;
            foreach (BlockReference reference in schedules)
            {
                if (ToolTables.HasPendingEdits(tr, reference))
                {
                    skipped++;
                    continue;
                }

                string place = MoldingPlaces.Normalize(Schedule(tr, reference).Place);
                if (!data.TryGetValue(place, out List<MoldingScheduleRow>? rows))
                {
                    rows = Rows(tr, db, place);
                    data[place] = rows;
                }

                ToolTables.Render(tr, db, reference, Content(tr, reference, rows), BimKinds.Schedule);
            }

            ToolTables.ReportSkipped(db, skipped);
            return schedules.Count - skipped;
        }

        public static TableSpec Content(Transaction tr, BlockReference reference, IReadOnlyList<MoldingScheduleRow> data) => MoldingScheduleRules.Table(data, Schedule(tr, reference));

        public static MoldingSchedule Schedule(Transaction tr, BlockReference reference) => MoldingScheduleStorage.Serializer.Unwrap(EnvelopeStore.Read(tr, reference)!);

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
                        && MoldingScheduleStorage.IsSchedule(EnvelopeStore.Read(tr, reference)))
                    {
                        result.Add(reference);
                    }
                }
            }

            return result;
        }
    }

    /// <summary>Nguồn bảng chỉ trần, len cho đồng bộ trong phiên + bộ áp đối tác: gõ MÃ NCC, ĐƠN GIÁ → mọi chỉ của dòng đó; ô khác tool tính từ bản vẽ, bảng giữ chữ người dùng gõ.</summary>
    internal sealed class MoldingTableSource : IToolTableSource
    {
        public string Kind => BimKinds.Schedule;

        public bool Handles(DataEnvelope? envelope) => MoldingScheduleStorage.IsSchedule(envelope);

        public TableSpec? Content(Transaction tr, Database db, BlockReference table) => Handles(EnvelopeStore.Read(tr, table))
            ? MoldingScheduleRenderer.Content(tr, table, MoldingScheduleRenderer.Rows(tr, db, MoldingScheduleRenderer.Schedule(tr, table).Place))
            : null;

        public IReadOnlyList<TableCellEdit> ApplyCells(Transaction tr, Database db, BlockReference table, IReadOnlyList<TableCellEdit> cells, ICollection<string> notes)
        {
            List<IGrouping<int, TableCellEdit>> edited = cells.Where(MoldingScheduleRules.CanTake).GroupBy(c => c.Row).ToList();
            if (edited.Count == 0)
            {
                return Array.Empty<TableCellEdit>();
            }

            bool floor = MoldingScheduleRenderer.Schedule(tr, table).IsFloor;
            List<(ObjectId Id, CeilingMolding Molding)> moldings = MoldingEntities.Carriers(tr, db).Where(m => m.Molding.IsPlan && m.Molding.IsFloor == floor).ToList();
            var taken = new List<TableCellEdit>();
            foreach ((IGrouping<int, TableCellEdit> row, List<(ObjectId Id, CeilingMolding Molding)> own) in edited.Select(r => (r, moldings.Where(m => MoldingScheduleRules.IsOn(m.Molding, r.First())).ToList())).ToList())
            {
                foreach ((ObjectId id, CeilingMolding molding) in own)
                {
                    foreach (TableCellEdit cell in row)
                    {
                        MoldingScheduleRules.Put(molding, cell);
                    }

                    MoldingWriter.WriteData(tr, tr.ForWriting((Polyline)tr.GetObject(id, OpenMode.ForRead)), molding);
                }

                taken.AddRange(own.Count > 0 ? row : Enumerable.Empty<TableCellEdit>());
            }

            if (taken.Count > 0)
            {
                MoldingScheduleRenderer.UpdateAll(tr, db, table.ObjectId);
            }

            return taken;
        }
    }
}
