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

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Bảng thống kê của module Tường — tường (R2d) và cửa (R6a): BlockReference + block ẩn danh *U trong không gian đang vẽ, dữ liệu
    /// "tpa.wallschedule" / "tpa.doorschedule". Cập nhật = vẽ lại nội dung block (giữ chỗ người dùng đặt). Gọi trong transaction của lệnh.
    /// </summary>
    internal static class WallScheduleRenderer
    {
        public static ObjectId Create(Transaction tr, Database db, ProjectSettings settings, WallSchedule schedule, SheetDrawing drawing, Point3d topLeft) =>
            CreateTable(tr, db, settings, WallScheduleStorage.Serializer.Wrap(schedule), drawing, topLeft);

        public static ObjectId CreateDoors(Transaction tr, Database db, ProjectSettings settings, DoorSchedule schedule, SheetDrawing drawing, Point3d topLeft) =>
            CreateTable(tr, db, settings, DoorScheduleStorage.Serializer.Wrap(schedule), drawing, topLeft);

        /// <summary>
        /// Vẽ lại MỌI bảng thống kê tường + cửa theo tường hiện có. Khối xây trừ lanh tô theo thiết lập lanh tô của bản vẽ (NOD
        /// TPA_LINTELS, thiếu = mặc định như module Cấu kiện). Trả về số bảng.
        /// </summary>
        public static int UpdateAll(Transaction tr, Database db, ProjectSettings settings, IReadOnlyList<Wall> walls, IReadOnlyList<WallType> types,
            IReadOnlyList<DoorType>? doorTypes = null)
        {
            LintelSettings lintels = ReadLintelSettings(tr, db);
            Func<string, string> categories = DoorScheduleRules.CategoryNames(settings);
            return ForEachTable(tr, db, (reference, envelope) =>
            {
                if (WallScheduleStorage.IsSchedule(envelope))
                {
                    WallSchedule schedule = WallScheduleStorage.Serializer.Unwrap(envelope);
                    return WallScheduleRules.Table(WallScheduleRules.Rows(walls, types, schedule.LevelId, lintels), schedule);
                }

                if (DoorScheduleStorage.IsSchedule(envelope))
                {
                    DoorSchedule schedule = DoorScheduleStorage.Serializer.Unwrap(envelope);
                    return DoorScheduleRules.Table(DoorScheduleRules.Rows(walls, doorTypes, categories, schedule.LevelId), schedule);
                }

                return null;
            }, settings);
        }

        /// <summary>Có bảng thống kê tường / cửa nào trong bản vẽ không (để bỏ qua việc tính khi không cần).</summary>
        public static bool Any(Transaction tr, Database db) => ForEachTable(tr, db, null, null) > 0;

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

        private static ObjectId CreateTable(Transaction tr, Database db, ProjectSettings settings, DataEnvelope data, SheetDrawing drawing, Point3d topLeft)
        {
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            var block = new BlockTableRecord { Name = "*U", Origin = Point3d.Origin };
            table.Add(block);
            tr.AddNewlyCreatedDBObject(block, true);
            Fill(tr, db, settings, block, drawing);

            var reference = new BlockReference(topLeft, block.ObjectId);
            reference.SetDatabaseDefaults(db);
            reference.LayerId = Layer(tr, db, settings);
            ObjectId id = tr.AppendToCurrentSpace(db, reference);
            EnvelopeStore.Write(tr, reference, data);
            return id;
        }

        /// <summary>
        /// Duyệt bảng tường / cửa trong mọi không gian. <paramref name="redraw"/> null = chỉ đếm; trả hình mới → vẽ lại (null = bỏ qua).
        /// </summary>
        private static int ForEachTable(Transaction tr, Database db, Func<BlockReference, DataEnvelope, SheetDrawing?>? redraw, ProjectSettings? settings)
        {
            int count = 0;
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
                    if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                    {
                        continue;
                    }

                    var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                    if (reference.ExtensionDictionary.IsNull)
                    {
                        continue;
                    }

                    DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
                    if (!WallScheduleStorage.IsSchedule(envelope) && !DoorScheduleStorage.IsSchedule(envelope))
                    {
                        continue;
                    }

                    if (redraw is null || settings is null)
                    {
                        count++;
                        continue;
                    }

                    SheetDrawing? drawing = redraw(reference, envelope!);
                    if (drawing is null)
                    {
                        continue;
                    }

                    var block = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForWrite);
                    foreach (ObjectId child in block)
                    {
                        tr.GetObject(child, OpenMode.ForWrite).Erase();
                    }

                    Fill(tr, db, settings, block, drawing);
                    reference.UpgradeOpen();
                    reference.RecordGraphicsModified(true);
                    count++;
                }
            }

            return count;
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
}
