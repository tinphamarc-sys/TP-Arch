using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Components;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Bảng thống kê của module Tường — tường (R2d) và cửa (R6a): đối tượng AutoCAD Table trong không gian đang vẽ (ADR-0011 I7d — đối tác bấm
    /// đúp sửa ô được), dữ liệu "tpa.wallschedule" / "tpa.doorschedule" + vân tay. Cập nhật = đổ lại nội dung bảng (giữ chỗ người dùng đặt,
    /// tiêu đề riêng); bảng vẽ trước I7d (block *U) chuyển sang Table ở lần cập nhật đầu. Gọi trong transaction của lệnh.
    /// </summary>
    internal static class WallScheduleRenderer
    {
        public static ObjectId Create(Transaction tr, Database db, ProjectSettings settings, WallSchedule schedule, TableSpec spec, Point3d topLeft) =>
            ToolTables.Create(tr, db, spec, topLeft, Layer(tr, db, settings), WallScheduleStorage.Serializer.Wrap(schedule), BimKinds.Schedule);

        public static ObjectId CreateDoors(Transaction tr, Database db, ProjectSettings settings, DoorSchedule schedule, TableSpec spec, Point3d topLeft) =>
            ToolTables.Create(tr, db, spec, topLeft, Layer(tr, db, settings), DoorScheduleStorage.Serializer.Wrap(schedule), BimKinds.Schedule);

        /// <summary>
        /// Vẽ lại MỌI bảng thống kê tường + cửa theo tường hiện có (bỏ qua bảng có ô sửa tay chưa quét + báo). Khối xây trừ lanh tô theo thiết
        /// lập lanh tô của bản vẽ (NOD TPA_LINTELS, thiếu = mặc định như module Cấu kiện). Trả về số bảng.
        /// </summary>
        public static int UpdateAll(Transaction tr, Database db, ProjectSettings settings, IReadOnlyList<Wall> walls, IReadOnlyList<WallType> types,
            IReadOnlyList<DoorType>? doorTypes = null)
        {
            List<(BlockReference Reference, DataEnvelope Envelope)> tables = Tables(tr, db);
            int skipped = 0;
            List<Wall>? freeDoors = null; // cửa tự do đọc MỘT lần cho mọi bảng (mục 33)
            foreach ((BlockReference reference, DataEnvelope envelope) in tables)
            {
                if (ToolTables.HasPendingEdits(tr, reference))
                {
                    skipped++;
                    continue;
                }

                if (freeDoors is null && DoorScheduleStorage.IsSchedule(envelope))
                {
                    freeDoors = FreeDoorWalls(tr, db);
                }

                Redraw(tr, db, settings, reference, envelope, walls, types, doorTypes, freeDoors);
            }

            ToolTables.ReportSkipped(db, skipped);
            return tables.Count - skipped;
        }

        /// <summary>Tường mang ảo của mọi cửa tự do (10/12) — chỉ cho bảng thống kê CỬA (bảng tường không đếm tường ảo). Cửa tự do không thuộc tầng: bảng lọc theo tầng bỏ qua nó.</summary>
        public static List<Wall> FreeDoorWalls(Transaction tr, Database db) =>
            FreeDoorEntities.All(tr, db).Where(d => FreeDoors.IsPlan(d.Door)).Select(d => FreeDoors.Carrier(d.Door)).ToList(); // mặt đứng / mặt cắt kéo ra chỉ là hình (14/12)

        /// <summary>Tường + tường mang ảo của cửa tự do (bảng thống kê cửa).</summary>
        public static IEnumerable<Wall> WithFreeDoors(Transaction tr, Database db, IEnumerable<Wall> walls) => walls.Concat(FreeDoorWalls(tr, db));

        /// <summary>Có bảng thống kê tường / cửa nào trong bản vẽ không (để bỏ qua việc tính khi không cần).</summary>
        public static bool Any(Transaction tr, Database db) => Tables(tr, db).Count > 0;

        public static bool IsSchedule(DataEnvelope? envelope) => WallScheduleStorage.IsSchedule(envelope) || DoorScheduleStorage.IsSchedule(envelope);

        /// <summary>Vẽ lại một bảng (đồng bộ / bộ áp — <see cref="WallTableSource"/>).</summary>
        public static void Redraw(Transaction tr, Database db, ProjectSettings settings, BlockReference reference, DataEnvelope envelope,
            IReadOnlyList<Wall> walls, IReadOnlyList<WallType> types, IReadOnlyList<DoorType>? doorTypes, IReadOnlyList<Wall>? freeDoors = null)
        {
            TableSpec spec;
            if (WallScheduleStorage.IsSchedule(envelope))
            {
                WallSchedule schedule = WallScheduleStorage.Serializer.Unwrap(envelope);
                spec = WallScheduleRules.Table(WallScheduleRules.Rows(walls, types, schedule.LevelId, ReadLintelSettings(tr, db)), schedule);
            }
            else if (DoorScheduleStorage.IsSchedule(envelope))
            {
                DoorSchedule schedule = DoorScheduleStorage.Serializer.Unwrap(envelope);
                spec = DoorScheduleRules.Table(DoorScheduleRules.Rows(walls.Concat(freeDoors ?? FreeDoorWalls(tr, db)), doorTypes, DoorScheduleRules.CategoryNames(settings), schedule.LevelId), schedule);
            }
            else
            {
                return;
            }

            ToolTables.Render(tr, db, reference, spec, Layer(tr, db, settings), BimKinds.Schedule);
        }

        /// <summary>Thiết lập lanh tô của bản vẽ (cùng mặc định với module Cấu kiện).</summary>
        public static LintelSettings ReadLintelSettings(Transaction tr, Database db)
        {
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, LintelStorage.Key);
            if (envelope != null && string.Equals(envelope.Type, LintelStorage.DataType, StringComparison.Ordinal))
            {
                try
                {
                    return LintelStorage.Serializer.Unwrap(envelope);
                }
                catch (System.Exception)
                {
                    // Hỏng / bản mới hơn: mặc định.
                }
            }

            return new LintelSettings();
        }

        /// <summary>Bảng tường / cửa (Table, hoặc block *U của bản vẽ trước I7d) trong mọi không gian — gom trước rồi mới vẽ lại.</summary>
        private static List<(BlockReference, DataEnvelope)> Tables(Transaction tr, Database db)
        {
            var result = new List<(BlockReference, DataEnvelope)>();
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
                    if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference) || reference.ExtensionDictionary.IsNull)
                    {
                        continue;
                    }

                    DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
                    if (IsSchedule(envelope))
                    {
                        result.Add((reference, envelope!));
                    }
                }
            }

            return result;
        }

        private static ObjectId Layer(Transaction tr, Database db, ProjectSettings settings)
        {
            LayerDefinition definition = settings.GetLayer(LayerIds.Text);
            return SymbolTables.EnsureLayer(tr, db, definition);
        }
    }

    /// <summary>Nguồn bảng thống kê tường / cửa cho đồng bộ trong phiên + bộ áp đối tác dùng chung (<see cref="ToolTables"/>).</summary>
    internal sealed class WallTableSource : IToolTableSource
    {
        public string Kind => BimKinds.Schedule;

        public bool Handles(DataEnvelope? envelope) => WallScheduleRenderer.IsSchedule(envelope);

        public void Redraw(Transaction tr, Database db, BlockReference table)
        {
            DataEnvelope? envelope = EnvelopeStore.Read(tr, table);
            if (!Handles(envelope))
            {
                return;
            }

            var warnings = new List<string>();
            List<Wall> walls = WallSelection.All(tr, db, warnings).Select(i => i.Wall).ToList();
            IReadOnlyList<WallType> types = WallsRuntime.Types?.Types ?? (IReadOnlyList<WallType>)Array.Empty<WallType>();
            WallScheduleRenderer.Redraw(tr, db, WallsRuntime.Settings.GetCurrent(), table, envelope!, walls, types, WallsRuntime.DoorTypes?.Types);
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
