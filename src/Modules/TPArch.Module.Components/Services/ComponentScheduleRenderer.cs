using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Components;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;
using TPArch.Core.Walls;
using Column = TPArch.Core.Components.Column;
using ColumnType = TPArch.Core.Components.ColumnType;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Bảng thống kê cấu kiện (R3d): đối tượng AutoCAD Table trong không gian đang vẽ (ADR-0011 I7d), dữ liệu "tpa.componentschedule" + vân tay.
    /// Cập nhật = đổ lại nội dung bảng (giữ chỗ người dùng đặt, tiêu đề riêng; bảng *U cũ chuyển sang Table). Số liệu: <see cref="Collect"/> đọc
    /// cột / dầm / sàn / tường (lanh tô) của Model.
    /// </summary>
    internal static class ComponentScheduleRenderer
    {
        public static ObjectId Create(Transaction tr, Database db, ProjectSettings settings, ComponentSchedule schedule, Point3d topLeft, out int rows)
        {
            List<ComponentScheduleRow> data = Collect(tr, db).Rows(schedule.LevelId);
            rows = data.Count;
            return ToolTables.Create(tr, db, ComponentScheduleRules.Table(data, schedule), topLeft, Layer(tr, db, settings),
                ComponentScheduleStorage.Serializer.Wrap(schedule), BimKinds.Schedule);
        }

        /// <summary>Vẽ lại mọi bảng thống kê cấu kiện (bỏ qua bảng có ô sửa tay chưa quét + báo). Không có bảng → không tính gì, trả về 0.</summary>
        public static int UpdateAll(Transaction tr, Database db, ProjectSettings settings)
        {
            List<BlockReference> schedules = Schedules(tr, db);
            if (schedules.Count == 0)
            {
                return 0;
            }

            ComponentData data = Collect(tr, db);
            int skipped = 0;
            foreach (BlockReference reference in schedules)
            {
                if (ToolTables.HasPendingEdits(tr, reference))
                {
                    skipped++;
                    continue;
                }

                Redraw(tr, db, settings, reference, data);
            }

            ToolTables.ReportSkipped(db, skipped);
            return schedules.Count - skipped;
        }

        /// <summary>Vẽ lại một bảng (đồng bộ / bộ áp — <see cref="ComponentTableSource"/>).</summary>
        public static void Redraw(Transaction tr, Database db, ProjectSettings settings, BlockReference reference, ComponentData data)
        {
            ComponentSchedule schedule = ComponentScheduleStorage.Serializer.Unwrap(EnvelopeStore.Read(tr, reference)!);
            ToolTables.Render(tr, db, reference, ComponentScheduleRules.Table(data.Rows(schedule.LevelId), schedule), Layer(tr, db, settings),
                BimKinds.Schedule);
        }

        public static bool Any(Transaction tr, Database db) => Schedules(tr, db).Any();

        /// <summary>Số liệu cấu kiện của Model: cột, dầm (đã trừ cột / dầm chính / sàn), sàn, lanh tô theo thiết lập + kiểu.</summary>
        public static ComponentData Collect(Transaction tr, Database db)
        {
            List<Column> columns = ColumnReader.All(tr, db).Select(c => c.Column).ToList();
            List<Beam> beams = BeamReader.All(tr, db).Select(b => b.Beam).ToList();
            List<Slab> slabs = SlabReader.All(tr, db).Select(s => s.Slab).ToList();
            LintelSettings lintelSettings = ReadLintelSettings(tr, db);
            var lintels = new List<Lintel>();
            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            RXClass curveClass = RXObject.GetClass(typeof(Curve)); // tường nét rời: nét tim mang dữ liệu (ADR-0021)
            foreach (ObjectId id in space)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass) && !id.ObjectClass.IsDerivedFrom(curveClass))
                {
                    continue;
                }

                DBObject candidate = tr.GetObject(id, OpenMode.ForRead);
                if (candidate.ExtensionDictionary.IsNull)
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(tr, candidate);
                if (!WallStorage.IsWall(envelope))
                {
                    continue;
                }

                try
                {
                    lintels.AddRange(LintelRules.ForWall(WallStorage.Serializer.Unwrap(envelope!), lintelSettings));
                }
                catch (System.Exception)
                {
                    // Tường hỏng dữ liệu: bỏ qua.
                }
            }

            return new ComponentData
            {
                Columns = columns,
                ColumnTypes = ColumnTypeStore.Read(tr, db, out _),
                Beams = ComponentScheduleRules.Beams(beams, columns, slabs),
                BeamTypes = BeamTypeStore.Read(tr, db, out _),
                Slabs = slabs,
                SlabTypes = SlabTypeStore.Read(tr, db, out _),
                Lintels = lintels,
            };
        }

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

        public static void WriteLintelSettings(Transaction tr, Database db, LintelSettings settings) =>
            EnvelopeStore.WriteNamed(tr, db, LintelStorage.Key, LintelStorage.Serializer.Wrap(settings));

        /// <summary>Bảng cấu kiện (Table, hoặc block *U của bản vẽ trước I7d) trong mọi không gian — gom trước rồi mới vẽ lại.</summary>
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
                        && ComponentScheduleStorage.IsSchedule(EnvelopeStore.Read(tr, reference)))
                    {
                        result.Add(reference);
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

    /// <summary>Nguồn bảng thống kê cấu kiện cho đồng bộ trong phiên + bộ áp đối tác dùng chung (<see cref="ToolTables"/>).</summary>
    internal sealed class ComponentTableSource : IToolTableSource
    {
        public string Kind => BimKinds.Schedule;

        public bool Handles(DataEnvelope? envelope) => ComponentScheduleStorage.IsSchedule(envelope);

        public void Redraw(Transaction tr, Database db, BlockReference table)
        {
            if (Handles(EnvelopeStore.Read(tr, table)))
            {
                ComponentScheduleRenderer.Redraw(tr, db, ComponentsRuntime.CurrentSettings(), table, ComponentScheduleRenderer.Collect(tr, db));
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

    /// <summary>Số liệu đã thu thập cho bảng thống kê cấu kiện.</summary>
    internal sealed class ComponentData
    {
        public List<Column> Columns { get; set; } = new List<Column>();

        public List<ColumnType> ColumnTypes { get; set; } = new List<ColumnType>();

        public List<BeamMeasure> Beams { get; set; } = new List<BeamMeasure>();

        public List<BeamType> BeamTypes { get; set; } = new List<BeamType>();

        public List<Slab> Slabs { get; set; } = new List<Slab>();

        public List<SlabType> SlabTypes { get; set; } = new List<SlabType>();

        public List<Lintel> Lintels { get; set; } = new List<Lintel>();

        public List<ComponentScheduleRow> Rows(string? levelId) =>
            ComponentScheduleRules.Rows(Columns, ColumnTypes, Beams, BeamTypes, Slabs, SlabTypes, Lintels, levelId);
    }
}
