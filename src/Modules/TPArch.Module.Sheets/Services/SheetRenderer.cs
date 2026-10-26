using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;

namespace TPArch.Module.Sheets.Services
{
    /// <summary>
    /// Vẽ khung bản vẽ (giấy + khung tên: block có tên dùng chung + thuộc tính khung tên, ADR-0011 I7) và bảng danh mục (block ẩn danh *U) trong
    /// MODEL, dữ liệu trên BlockReference.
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
            SheetDrawing drawing = SheetRules.Frame(sheet, _info);
            var reference = new BlockReference(origin, EnsureSheetBlock(sheet, drawing));
            ObjectId id = AppendToModel(reference);
            ToolBlocks.SetAttributes(_tr, reference, SheetObjects.Values(drawing));
            EnvelopeStore.Write(_tr, reference, SheetStorage.Sheets.Wrap(sheet));
            Fingerprints.Stamp(_tr, reference, sheet.Id, BimKinds.Sheet);
            return id;
        }

        /// <summary>
        /// Vẽ lại khung (giữ chỗ đặt): block DÙNG CHUNG <c>TPA_KHUNG_&lt;khổ&gt;&lt;hướng&gt;_&lt;tỷ lệ&gt;</c> (nét + nhãn ô); giá trị ô (số hiệu, tên bản vẽ,
        /// ngày, thông tin dự án) là thuộc tính HIỆN của từng khung — đối tác bấm đúp sửa được (ADR-0011 I7). Bản COPY của AutoCAD → khung mới.
        /// </summary>
        public void UpdateSheet(BlockReference reference, SheetFrame sheet)
        {
            if (ToolBlocks.IsCopy(_tr, _db, reference, o => o is BlockReference r && SheetStorage.IsSheet(EnvelopeStore.Read(_tr, r))))
            {
                sheet.Id = Guid.NewGuid().ToString("D");
            }

            SheetDrawing drawing = SheetRules.Frame(sheet, _info);
            ObjectId blockId = EnsureSheetBlock(sheet, drawing);
            ObjectId oldId = reference.BlockTableRecord;
            if (oldId != blockId)
            {
                reference.BlockTableRecord = blockId;
                ToolBlocks.PurgeUnused(_tr, oldId, SheetObjects.BlockPrefix);
            }

            ToolBlocks.SetAttributes(_tr, reference, SheetObjects.Values(drawing));
            EnvelopeStore.Write(_tr, reference, SheetStorage.Sheets.Wrap(sheet));
            Fingerprints.Stamp(_tr, reference, sheet.Id, BimKinds.Sheet);
            reference.RecordGraphicsModified(true);
        }

        /// <summary>Block khung theo khổ + hướng + tỷ lệ; chưa có → vẽ nét + nhãn, ô giá trị thành ATTDEF hiện.</summary>
        private ObjectId EnsureSheetBlock(SheetFrame sheet, SheetDrawing drawing)
        {
            string name = SheetObjects.BlockName(sheet);
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            if (table.Has(name) && !table[name].IsErased)
            {
                return table[name];
            }

            ObjectId blockId = ToolBlocks.Create(_tr, _db, name, "TP-Arch: khung bản vẽ (thuộc tính khung tên — dữ liệu BIM trên block reference)");
            Fill((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), drawing, attributes: true);
            return blockId;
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

        private void Fill(BlockTableRecord block, SheetDrawing drawing, bool attributes = false)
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

            if (attributes)
            {
                foreach (SheetText item in drawing.Texts.Where(t => t.Key.Length > 0))
                {
                    AddAttribute(block, item, layer);
                }
            }

            foreach (SheetText item in drawing.Texts.Where(t => t.Text.Length > 0 && !(attributes && t.Key.Length > 0)))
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

        /// <summary>Ô giá trị khung tên → thuộc tính HIỆN (chân trái hoặc căn giữa như chữ cũ).</summary>
        private void AddAttribute(BlockTableRecord block, SheetText item, ObjectId layer)
        {
            var attribute = new AttributeDefinition
            {
                Tag = item.Key,
                Prompt = SheetAttributeTags.Prompt(item.Key),
                TextString = string.Empty,
                Height = item.Height,
                LockPositionInBlock = true,
            };
            attribute.SetDatabaseDefaults(_db);
            attribute.LayerId = layer;
            if (item.Centered)
            {
                attribute.HorizontalMode = TextHorizontalMode.TextCenter;
                attribute.VerticalMode = TextVerticalMode.TextVerticalMid;
                attribute.AlignmentPoint = item.Position.ToPoint3d();
            }

            attribute.Position = item.Position.ToPoint3d();
            block.AppendEntity(attribute);
            _tr.AddNewlyCreatedDBObject(attribute, true);
            if (item.Centered)
            {
                attribute.AdjustAlignment(_db);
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
