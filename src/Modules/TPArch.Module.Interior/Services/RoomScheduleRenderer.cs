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
    /// Bảng thống kê phòng (R4a): đối tượng AutoCAD Table (ADR-0011 I7d), dữ liệu "tpa.roomschedule" + vân tay. Cập nhật = chỉ sửa ô có số liệu đổi, giữ mọi thứ
    /// người dùng sửa tay (<see cref="ToolTables"/>; bảng *U cũ chuyển sang Table).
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
        public static int UpdateAll(Transaction tr, Database db, ObjectId except = default)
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

                ToolTables.Render(tr, db, reference, Content(tr, reference, all), BimKinds.Schedule);
            }

            ToolTables.ReportSkipped(db, skipped);
            return schedules.Count - skipped;
        }

        public static TableSpec Content(Transaction tr, BlockReference reference, IReadOnlyList<Room> all)
        {
            RoomSchedule schedule = RoomScheduleStorage.Serializer.Unwrap(EnvelopeStore.Read(tr, reference)!);
            return RoomScheduleRules.Table(RoomScheduleRules.Ordered(all, schedule.LevelId), schedule);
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
    /// Nguồn bảng thống kê phòng cho đồng bộ trong phiên + bộ áp đối tác dùng chung (<see cref="ToolTables"/>): sửa ô SỐ / TÊN PHÒNG / SÀN /
    /// TƯỜNG / TRẦN → đổi phòng đó (như sửa thuộc tính ở tag phòng); ô số liệu (diện tích, chu vi, cos): bảng giữ chữ người dùng gõ.
    /// </summary>
    internal sealed class RoomTableSource : IToolTableSource
    {
        /// <summary>Khóa cột bảng phòng → thuộc tính tag phòng (I6) sửa được.</summary>
        private static readonly Dictionary<string, string> Editable = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [TableObjects.ColumnKey("SỐ", 1)] = RoomAttributeTags.Number,
            [TableObjects.ColumnKey("TÊN PHÒNG", 2)] = RoomAttributeTags.Name,
            [TableObjects.ColumnKey("SÀN", 5)] = RoomAttributeTags.FloorFinish,
            [TableObjects.ColumnKey("TƯỜNG", 6)] = RoomAttributeTags.WallFinish,
            [TableObjects.ColumnKey("TRẦN", 7)] = RoomAttributeTags.CeilingFinish,
        };

        private static readonly string NumberColumn = TableObjects.ColumnKey("SỐ", 1);

        private static readonly string NameColumn = TableObjects.ColumnKey("TÊN PHÒNG", 2);

        public string Kind => BimKinds.Schedule;

        public bool Handles(DataEnvelope? envelope) => RoomScheduleStorage.IsSchedule(envelope);

        public TableSpec? Content(Transaction tr, Database db, BlockReference table) =>
            Handles(EnvelopeStore.Read(tr, table)) ? RoomScheduleRenderer.Content(tr, table, RoomReader.All(tr, db).Select(r => r.Room).ToList()) : null;

        public IReadOnlyList<TableCellEdit> ApplyCells(Transaction tr, Database db, BlockReference table, IReadOnlyList<TableCellEdit> cells, ICollection<string> notes)
        {
            var taken = new List<TableCellEdit>();
            List<TableCellEdit> editable = cells.Where(c => Editable.ContainsKey(c.ColumnKey)).ToList();
            if (editable.Count == 0)
            {
                return taken;
            }

            RoomSchedule schedule = RoomScheduleStorage.Serializer.Unwrap(EnvelopeStore.Read(tr, table)!);
            List<RoomItem> rooms = RoomReader.All(tr, db)
                .Where(r => string.IsNullOrEmpty(schedule.LevelId) || string.Equals(r.Room.LevelId, schedule.LevelId, StringComparison.Ordinal))
                .ToList();
            RoomRenderer? renderer = null;
            foreach (IGrouping<int, TableCellEdit> row in editable.GroupBy(c => c.Row))
            {
                if (!(Find(rooms, row.First()) is RoomItem item))
                {
                    notes.Add($"không xác định được phòng \"{row.First().Value(NumberColumn)} {row.First().Value(NameColumn)}\" ở dòng {row.Key} — sửa ở tag phòng");
                    continue;
                }

                bool changed = false;
                foreach (TableCellEdit cell in row) // từng ô một: tên để trống không làm hỏng ô vật liệu gõ cùng lúc
                {
                    InteriorSyncResult edited = InteriorSync.ApplyRoom(item.Room, new[]
                    {
                        new FieldChange { Field = ChangeFields.AttributePrefix + Editable[cell.ColumnKey], Label = cell.ColumnKey, Before = cell.Before, After = cell.After },
                    });
                    foreach (string error in edited.Errors)
                    {
                        notes.Add($"phòng {item.Room.Number} vẫn tên \"{item.Room.Name}\" ({error.TrimEnd('.')})");
                    }

                    if (edited.Ok)
                    {
                        taken.Add(cell);
                        changed |= edited.Changed;
                    }
                }

                if (changed)
                {
                    renderer ??= new RoomRenderer(tr, db, InteriorRuntime.CurrentSettings());
                    renderer.Update((BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Room);
                }
            }

            if (renderer != null)
            {
                // Bảng phòng khác (bảng này nơi gọi vẽ lại sau) + bảng nội thất, chỉ (cột Phòng) theo phòng vừa đổi.
                RoomScheduleRenderer.UpdateAll(tr, db, table.ObjectId);
                FurnitureScheduleRenderer.UpdateAll(tr, db);
                if (MoldingEntities.Any(tr, db))
                {
                    MoldingScheduleRenderer.UpdateAll(tr, db);
                }
            }

            return taken;
        }

        /// <summary>Phòng của dòng: theo khóa dòng; sửa đọc từ file đối tác không có khóa → theo số + tên, rồi số.</summary>
        private static RoomItem? Find(IReadOnlyList<RoomItem> rooms, TableCellEdit cell)
        {
            if (cell.RowKey.Length > 0)
            {
                return rooms.FirstOrDefault(r => RoomScheduleRules.RowKey(r.Room) == cell.RowKey);
            }

            string number = cell.Value(NumberColumn);
            string name = cell.Value(NameColumn);
            List<RoomItem> matches = rooms.Where(r => r.Room.Number == number && r.Room.Name == name).ToList();
            if (matches.Count != 1)
            {
                matches = rooms.Where(r => number.Length > 0 && r.Room.Number == number).ToList();
            }

            return matches.Count == 1 ? matches[0] : null;
        }
    }
}
