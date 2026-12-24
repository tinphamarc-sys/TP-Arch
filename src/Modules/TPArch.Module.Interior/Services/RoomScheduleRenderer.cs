using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interior;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Bảng thống kê phòng (R4a): đối tượng AutoCAD Table (ADR-0011 I7d), dữ liệu "tpa.roomschedule" + vân tay. Cập nhật = đổ lại nội dung bảng
    /// (giữ chỗ đặt, tiêu đề riêng; bảng *U cũ chuyển sang Table).
    /// </summary>
    internal static class RoomScheduleRenderer
    {
        public static ObjectId Create(Transaction tr, Database db, ProjectSettings settings, RoomSchedule schedule, Point3d topLeft, out int rows)
        {
            List<Room> rooms = RoomScheduleRules.Ordered(RoomReader.All(tr, db).Select(r => r.Room), schedule.LevelId);
            rows = rooms.Count;
            return ToolTables.Create(tr, db, RoomScheduleRules.Table(rooms, schedule), topLeft, Layer(tr, db, settings),
                RoomScheduleStorage.Serializer.Wrap(schedule), BimKinds.Schedule);
        }

        /// <summary>Vẽ lại mọi bảng thống kê phòng (bỏ qua bảng có ô sửa tay chưa quét + báo). Trả về số bảng.</summary>
        /// <param name="except">Bảng không vẽ lại (bảng đang được đồng bộ — nó tự vẽ lại sau).</param>
        public static int UpdateAll(Transaction tr, Database db, ProjectSettings settings, ObjectId except = default)
        {
            List<BlockReference> schedules = Schedules(tr, db).Where(s => s.ObjectId != except).ToList();
            if (schedules.Count == 0)
            {
                return 0;
            }

            List<Room> all = RoomReader.All(tr, db).Select(r => r.Room).ToList();
            int skipped = 0;
            foreach (BlockReference reference in schedules)
            {
                if (ToolTables.HasPendingEdits(tr, reference))
                {
                    skipped++;
                    continue;
                }

                Redraw(tr, db, settings, reference, all);
            }

            ToolTables.ReportSkipped(db, skipped);
            return schedules.Count - skipped;
        }

        /// <summary>Vẽ lại một bảng (đồng bộ / bộ áp — <see cref="RoomTableSource"/>).</summary>
        public static void Redraw(Transaction tr, Database db, ProjectSettings settings, BlockReference reference, IReadOnlyList<Room> all)
        {
            RoomSchedule schedule = RoomScheduleStorage.Serializer.Unwrap(EnvelopeStore.Read(tr, reference)!);
            ToolTables.Render(tr, db, reference, RoomScheduleRules.Table(RoomScheduleRules.Ordered(all, schedule.LevelId), schedule),
                Layer(tr, db, settings), BimKinds.Schedule);
        }

        /// <summary>Bảng phòng (Table, hoặc block *U của bản vẽ trước I7d) trong mọi không gian — gom trước rồi mới vẽ lại.</summary>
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
                        && RoomScheduleStorage.IsSchedule(EnvelopeStore.Read(tr, reference)))
                    {
                        result.Add(reference);
                    }
                }
            }

            return result;
        }

        internal static ObjectId Layer(Transaction tr, Database db, ProjectSettings settings)
        {
            LayerDefinition definition = settings.GetLayer(LayerIds.Text);
            return SymbolTables.EnsureLayer(tr, db, definition);
        }
    }

    /// <summary>
    /// Nguồn bảng thống kê phòng cho đồng bộ trong phiên + bộ áp đối tác dùng chung (<see cref="ToolTables"/>): sửa ô TÊN PHÒNG / SÀN / TƯỜNG /
    /// TRẦN → đổi phòng đó (như sửa thuộc tính ở tag phòng); ô số liệu (diện tích, chu vi, cos, số) → ghi chú.
    /// </summary>
    internal sealed class RoomTableSource : IToolTableSource
    {
        /// <summary>Khóa cột bảng phòng → thuộc tính tag phòng (I6) sửa được.</summary>
        private static readonly Dictionary<string, string> Editable = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [TableObjects.ColumnKey("TÊN PHÒNG", 2)] = RoomAttributeTags.Name,
            [TableObjects.ColumnKey("SÀN", 5)] = RoomAttributeTags.FloorFinish,
            [TableObjects.ColumnKey("TƯỜNG", 6)] = RoomAttributeTags.WallFinish,
            [TableObjects.ColumnKey("TRẦN", 7)] = RoomAttributeTags.CeilingFinish,
        };

        private static readonly string NumberColumn = TableObjects.ColumnKey("SỐ", 1);

        private static readonly string NameColumn = TableObjects.ColumnKey("TÊN PHÒNG", 2);

        public string Kind => BimKinds.Schedule;

        public bool Handles(DataEnvelope? envelope) => RoomScheduleStorage.IsSchedule(envelope);

        public void Redraw(Transaction tr, Database db, BlockReference table)
        {
            if (Handles(EnvelopeStore.Read(tr, table)))
            {
                RoomScheduleRenderer.Redraw(tr, db, InteriorRuntime.CurrentSettings(), table, RoomReader.All(tr, db).Select(r => r.Room).ToList());
            }
        }

        public int ApplyCells(Transaction tr, Database db, BlockReference table, IReadOnlyList<TableCellEdit> cells, ICollection<string> notes)
        {
            int applied = 0;
            RoomSchedule schedule = RoomScheduleStorage.Serializer.Unwrap(EnvelopeStore.Read(tr, table)!);
            List<RoomItem> rooms = RoomReader.All(tr, db)
                .Where(r => string.IsNullOrEmpty(schedule.LevelId) || string.Equals(r.Room.LevelId, schedule.LevelId, StringComparison.Ordinal))
                .ToList();
            var renderer = new RoomRenderer(tr, db, InteriorRuntime.CurrentSettings());
            foreach (IGrouping<int, TableCellEdit> row in cells.GroupBy(c => c.Row))
            {
                List<TableCellEdit> editable = row.Where(c => Editable.ContainsKey(c.ColumnKey)).ToList();
                foreach (TableCellEdit cell in row.Where(c => !Editable.ContainsKey(c.ColumnKey)))
                {
                    notes.Add(TableObjects.ComputedNote(cell));
                }

                if (editable.Count == 0)
                {
                    continue;
                }

                TableCellEdit first = editable[0];
                string number = first.Value(NumberColumn);
                string name = first.Value(NameColumn);
                List<RoomItem> matches = rooms.Where(r => r.Room.Number == number && r.Room.Name == name).ToList();
                if (matches.Count != 1)
                {
                    matches = rooms.Where(r => number.Length > 0 && r.Room.Number == number).ToList();
                }

                if (matches.Count != 1)
                {
                    foreach (TableCellEdit cell in editable)
                    {
                        notes.Add($"ô {cell.ColumnKey} dòng {cell.Row}: không xác định được phòng \"{number} {name}\" — sửa ở tag phòng");
                    }

                    continue;
                }

                RoomItem item = matches[0];
                var fields = editable.Select(c => new FieldChange
                {
                    Field = ChangeFields.AttributePrefix + Editable[c.ColumnKey],
                    Label = c.ColumnKey,
                    Before = c.Before,
                    After = c.After,
                }).ToList();
                InteriorSyncResult edited = InteriorSync.ApplyRoom(item.Room, fields);
                if (!edited.Ok)
                {
                    throw new ArgumentException($"Phòng {number}: " + string.Join(" ", edited.Errors));
                }

                foreach (string note in edited.Notes)
                {
                    notes.Add(note);
                }

                if (edited.Changed)
                {
                    renderer.Update((BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Room);
                    applied += editable.Count;
                }
            }

            if (applied > 0)
            {
                // Bảng phòng khác (bảng này vẽ lại ngay sau) + bảng nội thất (cột Phòng) theo phòng vừa đổi.
                ProjectSettings settings = InteriorRuntime.CurrentSettings();
                RoomScheduleRenderer.UpdateAll(tr, db, settings, table.ObjectId);
                FurnitureScheduleRenderer.UpdateAll(tr, db, settings);
                if (MoldingEntities.Any(tr, db))
                {
                    MoldingScheduleRenderer.UpdateAll(tr, db, settings);
                }
            }

            return applied;
        }
    }
}
