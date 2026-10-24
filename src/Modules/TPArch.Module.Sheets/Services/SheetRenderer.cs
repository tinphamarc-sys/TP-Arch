using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;

namespace TPArch.Module.Sheets.Services
{
    /// <summary>
    /// Vẽ khung bản vẽ (giấy + khung tên) và bảng danh mục: BlockReference + block ẩn danh *U trong MODEL, dữ liệu trên BlockReference.
    /// Cập nhật = vẽ lại nội dung block, giữ vị trí người dùng đặt. Gọi trong transaction của lệnh.
    /// </summary>
    internal sealed class SheetRenderer
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private readonly TitleInfo _info;

        public SheetRenderer(Transaction tr, Database db, ProjectSettings settings, TitleInfo info)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _info = info ?? new TitleInfo();
        }

        public static TitleInfo InfoFrom(ProjectModel? project) => project is null
            ? new TitleInfo()
            : new TitleInfo
            {
                Project = project.Info.Name,
                Owner = project.Info.Owner,
                Address = project.Info.Address,
                Company = project.Info.Company,
                Author = project.Info.Author,
            };

        /// <summary>Khung mới, góc trái dưới tờ giấy tại <paramref name="origin"/>.</summary>
        public ObjectId CreateSheet(SheetFrame sheet, Point3d origin)
        {
            BlockTableRecord block = NewBlock();
            Fill(block, SheetRules.Frame(sheet, _info));
            var reference = new BlockReference(origin, block.ObjectId);
            ObjectId id = AppendToModel(reference);
            EnvelopeStore.Write(_tr, reference, SheetStorage.Sheets.Wrap(sheet));
            return id;
        }

        public void UpdateSheet(BlockReference reference, SheetFrame sheet)
        {
            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForWrite);
            Clear(block);
            Fill(block, SheetRules.Frame(sheet, _info));
            EnvelopeStore.Write(_tr, reference, SheetStorage.Sheets.Wrap(sheet));
            reference.RecordGraphicsModified(true);
        }

        /// <summary>Bảng danh mục, góc trái trên tại <paramref name="topLeft"/>.</summary>
        public ObjectId CreateIndex(IEnumerable<SheetFrame> sheets, SheetIndex index, Point3d topLeft)
        {
            BlockTableRecord block = NewBlock();
            Fill(block, SheetRules.IndexTable(sheets, index.Scale));
            var reference = new BlockReference(topLeft, block.ObjectId);
            ObjectId id = AppendToModel(reference);
            EnvelopeStore.Write(_tr, reference, SheetStorage.Indexes.Wrap(index));
            return id;
        }

        public void UpdateIndex(BlockReference reference, IEnumerable<SheetFrame> sheets, SheetIndex index)
        {
            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForWrite);
            Clear(block);
            Fill(block, SheetRules.IndexTable(sheets, index.Scale));
            reference.RecordGraphicsModified(true);
        }

        private void Fill(BlockTableRecord block, SheetDrawing drawing)
        {
            ObjectId layer = Layer(LayerIds.Text);
            foreach (Segment2 line in drawing.Thin)
            {
                Add(block, EntityFactory.CreateLine(line), layer, LineWeight.LineWeight018);
            }

            foreach (Segment2 line in drawing.Thick)
            {
                Add(block, EntityFactory.CreateLine(line), layer, LineWeight.LineWeight050);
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

                Add(block, text, layer, LineWeight.ByLayer);
                if (item.Centered)
                {
                    text.AlignmentPoint = item.Position.ToPoint3d();
                    text.AdjustAlignment(_db);
                }
            }
        }

        private ObjectId AppendToModel(BlockReference reference)
        {
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)_tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
            ObjectId id = model.AppendEntity(reference);
            _tr.AddNewlyCreatedDBObject(reference, true);
            reference.SetByLayer();
            return id;
        }

        private BlockTableRecord NewBlock()
        {
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForWrite);
            var block = new BlockTableRecord { Name = "*U", Origin = Point3d.Origin };
            table.Add(block);
            _tr.AddNewlyCreatedDBObject(block, true);
            return block;
        }

        private void Clear(BlockTableRecord block)
        {
            foreach (ObjectId id in block)
            {
                _tr.GetObject(id, OpenMode.ForWrite).Erase();
            }
        }

        private void Add(BlockTableRecord block, Entity entity, ObjectId layer, LineWeight weight)
        {
            entity.SetDatabaseDefaults(_db);
            entity.LayerId = layer;
            _tr.AppendTo(block, entity);
            entity.SetByLayer();
            if (weight != LineWeight.ByLayer)
            {
                entity.LineWeight = weight;
            }
        }

        private ObjectId Layer(string id)
        {
            LayerDefinition definition = _settings.GetLayer(id);
            return SymbolTables.EnsureLayer(_tr, _db, definition.Layer, definition.Color);
        }
    }
}
