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
    /// tường, cột Phòng = phòng gắn (chế độ Phòng) hoặc phòng chứa giữa mép chỉ. Vẽ / sửa / xóa chỉ → bảng tự cập nhật.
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

                string room = molding.RoomName ?? string.Empty;
                if (room.Length == 0 && edge.Count >= 2)
                {
                    rooms ??= RoomReader.All(tr, db).Select(r => r.Room).ToList(); // chỉ tự do: phòng chứa giữa đoạn mép dài nhất (đọc phòng một lần)
                    Segment2 longest = Polyline2.Segments(edge, closed).OrderByDescending(s => s.Length).First();
                    Vector2 mid = longest.PointAt(0.5);
                    Room? owner = rooms.FirstOrDefault(r => RoomRules.Covers(r, mid));
                    room = owner is null ? string.Empty : (owner.Number.Length > 0 ? owner.Number : owner.Name);
                }

                items.Add((molding, MoldingScheduleRules.PieceLength(molding, edge, closed), room));
            }

            return MoldingScheduleRules.Rows(items, place);
        }

        /// <summary>Vẽ lại mọi bảng chỉ trần (bỏ qua bảng có ô sửa tay chưa quét + báo). Không có bảng → không đọc chỉ nào.</summary>
        public static int UpdateAll(Transaction tr, Database db, ProjectSettings settings)
        {
            List<BlockReference> schedules = Schedules(tr, db);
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

                Redraw(tr, db, settings, reference, rows);
            }

            ToolTables.ReportSkipped(db, skipped);
            return schedules.Count - skipped;
        }

        public static void Redraw(Transaction tr, Database db, ProjectSettings settings, BlockReference reference, IReadOnlyList<MoldingScheduleRow> data)
        {
            ToolTables.Render(tr, db, reference, MoldingScheduleRules.Table(data, Schedule(tr, reference)), RoomScheduleRenderer.Layer(tr, db, settings), BimKinds.Schedule);
        }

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

    /// <summary>Nguồn bảng chỉ trần cho đồng bộ trong phiên + bộ áp đối tác — mọi ô do tool tính (dài theo chỉ, đơn giá ở mini panel chỉ) → ghi chú.</summary>
    internal sealed class MoldingTableSource : IToolTableSource
    {
        public string Kind => BimKinds.Schedule;

        public bool Handles(DataEnvelope? envelope) => MoldingScheduleStorage.IsSchedule(envelope);

        public void Redraw(Transaction tr, Database db, BlockReference table)
        {
            if (Handles(EnvelopeStore.Read(tr, table)))
            {
                MoldingScheduleRenderer.Redraw(tr, db, InteriorRuntime.CurrentSettings(), table, MoldingScheduleRenderer.Rows(tr, db, MoldingScheduleRenderer.Schedule(tr, table).Place));
            }
        }

        public int ApplyCells(Transaction tr, Database db, BlockReference table, IReadOnlyList<TableCellEdit> cells, ICollection<string> notes)
        {
            foreach (TableCellEdit cell in cells)
            {
                notes.Add(TableObjects.ComputedNote(cell));
            }

            return 0;
        }
    }
}
