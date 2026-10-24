using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Bảng thống kê đồ nội thất (R4b): BlockReference + block *U, dữ liệu "tpa.furnitureschedule"; cột Phòng = số phòng chứa điểm chèn đồ.
    /// </summary>
    internal static class FurnitureScheduleRenderer
    {
        public static ObjectId Create(Transaction tr, Database db, ProjectSettings settings, FurnitureSchedule schedule, Point3d topLeft, out int rows)
        {
            List<FurnitureScheduleRow> data = Rows(tr, db);
            rows = data.Count;
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            var block = new BlockTableRecord { Name = "*U", Origin = Point3d.Origin };
            table.Add(block);
            tr.AddNewlyCreatedDBObject(block, true);
            Fill(tr, db, settings, block, FurnitureRules.Table(data, schedule));

            var reference = new BlockReference(topLeft, block.ObjectId);
            reference.SetDatabaseDefaults(db);
            reference.LayerId = Layer(tr, db, settings);
            ObjectId id = tr.AppendToCurrentSpace(db, reference);
            EnvelopeStore.Write(tr, reference, FurnitureScheduleStorage.Serializer.Wrap(schedule));
            return id;
        }

        /// <summary>Dòng thống kê: mọi đồ trong không gian hiện tại + số phòng chứa điểm chèn.</summary>
        public static List<FurnitureScheduleRow> Rows(Transaction tr, Database db)
        {
            List<Room> rooms = RoomReader.All(tr, db).Select(r => r.Room).ToList();
            var items = FurnitureStore.All(tr, db).Select(f =>
            {
                var point = new Vector2(f.Position.X, f.Position.Y);
                Room? room = rooms.FirstOrDefault(r => RoomRules.Covers(r, point));
                return (f.Furniture, room is null ? string.Empty : (room.Number.Length > 0 ? room.Number : room.Name));
            }).ToList();
            return FurnitureRules.Rows(items);
        }

        /// <summary>Vẽ lại mọi bảng thống kê đồ nội thất. Trả về số bảng.</summary>
        public static int UpdateAll(Transaction tr, Database db, ProjectSettings settings)
        {
            List<BlockReference> schedules = Schedules(tr, db).ToList();
            if (schedules.Count == 0)
            {
                return 0;
            }

            List<FurnitureScheduleRow> data = Rows(tr, db);
            foreach (BlockReference reference in schedules)
            {
                FurnitureSchedule schedule = FurnitureScheduleStorage.Serializer.Unwrap(EnvelopeStore.Read(tr, reference)!);
                SheetDrawing drawing = FurnitureRules.Table(data, schedule);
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
                        && FurnitureScheduleStorage.IsSchedule(EnvelopeStore.Read(tr, reference)))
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
}
