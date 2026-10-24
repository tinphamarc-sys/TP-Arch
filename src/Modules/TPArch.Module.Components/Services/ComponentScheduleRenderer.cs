using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;
using TPArch.Core.Walls;
using Column = TPArch.Core.Components.Column;
using ColumnType = TPArch.Core.Components.ColumnType;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Bảng thống kê cấu kiện (R3d): BlockReference + block *U trong không gian đang vẽ, dữ liệu "tpa.componentschedule". Cập nhật = vẽ lại
    /// nội dung block (giữ chỗ người dùng đặt). Số liệu: <see cref="Collect"/> đọc cột / dầm / sàn / tường (lanh tô) của Model.
    /// </summary>
    internal static class ComponentScheduleRenderer
    {
        public static ObjectId Create(Transaction tr, Database db, ProjectSettings settings, ComponentSchedule schedule, Point3d topLeft, out int rows)
        {
            List<ComponentScheduleRow> data = Collect(tr, db).Rows(schedule.LevelId);
            rows = data.Count;
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            var block = new BlockTableRecord { Name = "*U", Origin = Point3d.Origin };
            table.Add(block);
            tr.AddNewlyCreatedDBObject(block, true);
            Fill(tr, db, settings, block, ComponentScheduleRules.Table(data, schedule));

            var reference = new BlockReference(topLeft, block.ObjectId);
            reference.SetDatabaseDefaults(db);
            reference.LayerId = Layer(tr, db, settings);
            ObjectId id = tr.AppendToCurrentSpace(db, reference);
            EnvelopeStore.Write(tr, reference, ComponentScheduleStorage.Serializer.Wrap(schedule));
            return id;
        }

        /// <summary>Vẽ lại mọi bảng thống kê cấu kiện. Không có bảng → không tính gì, trả về 0.</summary>
        public static int UpdateAll(Transaction tr, Database db, ProjectSettings settings)
        {
            List<BlockReference> schedules = Schedules(tr, db).ToList();
            if (schedules.Count == 0)
            {
                return 0;
            }

            ComponentData data = Collect(tr, db);
            foreach (BlockReference reference in schedules)
            {
                ComponentSchedule schedule = ComponentScheduleStorage.Serializer.Unwrap(EnvelopeStore.Read(tr, reference)!);
                SheetDrawing drawing = ComponentScheduleRules.Table(data.Rows(schedule.LevelId), schedule);
                var block = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForWrite);
                foreach (ObjectId child in block)
                {
                    tr.GetObject(child, OpenMode.ForWrite).Erase();
                }

                Fill(tr, db, settings, block, drawing);
                reference.UpgradeOpen();
                reference.RecordGraphicsModified(true);
            }

            return schedules.Count;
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
            foreach (ObjectId id in space)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(tr, tr.GetObject(id, OpenMode.ForRead));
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

        private static IEnumerable<BlockReference> Schedules(Transaction tr, Database db)
        {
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
                    if (id.ObjectClass.IsDerivedFrom(referenceClass)
                        && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference
                        && !reference.ExtensionDictionary.IsNull
                        && ComponentScheduleStorage.IsSchedule(EnvelopeStore.Read(tr, reference)))
                    {
                        yield return reference;
                    }
                }
            }
        }

        private static void Fill(Transaction tr, Database db, ProjectSettings settings, BlockTableRecord block, SheetDrawing drawing)
        {
            ObjectId layer = Layer(tr, db, settings);
            foreach (Segment2 line in drawing.Thin)
            {
                Add(tr, db, block, EntityFactory.CreateLine(line), layer, LineWeight.LineWeight018);
            }

            foreach (Segment2 line in drawing.Thick)
            {
                Add(tr, db, block, EntityFactory.CreateLine(line), layer, LineWeight.LineWeight050);
            }

            foreach (SheetText item in drawing.Texts.Where(t => t.Text.Length > 0))
            {
                var text = new DBText { TextString = item.Text, Height = item.Height };
                if (item.Centered)
                {
                    text.HorizontalMode = TextHorizontalMode.TextCenter;
                    text.VerticalMode = TextVerticalMode.TextVerticalMid;
                }
                else
                {
                    text.Position = item.Position.ToPoint3d();
                }

                Add(tr, db, block, text, layer, LineWeight.ByLayer);
                if (item.Centered)
                {
                    text.AlignmentPoint = item.Position.ToPoint3d();
                    text.AdjustAlignment(db);
                }
            }
        }

        private static void Add(Transaction tr, Database db, BlockTableRecord block, Entity entity, ObjectId layer, LineWeight weight)
        {
            entity.SetDatabaseDefaults(db);
            entity.LayerId = layer;
            tr.AppendTo(block, entity);
            entity.SetByLayer();
            if (weight != LineWeight.ByLayer)
            {
                entity.LineWeight = weight;
            }
        }

        private static ObjectId Layer(Transaction tr, Database db, ProjectSettings settings)
        {
            LayerDefinition definition = settings.GetLayer(LayerIds.Text);
            return SymbolTables.EnsureLayer(tr, db, definition.Layer, definition.Color);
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
