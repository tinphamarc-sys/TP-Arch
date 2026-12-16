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
    /// Vẽ khung bản vẽ (giấy + khung tên: block có tên dùng chung + thuộc tính khung tên, ADR-0011 I7) và bảng danh mục (AutoCAD Table, I7d) trong
    /// MODEL, dữ liệu trên BlockReference / Table.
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

        /// <summary>Ô khung tên: tab Dự án (tên, chủ đầu tư, địa điểm + khối Khung tên — kiểu C 15/12); đơn vị thiết kế / thiết kế trống → giá trị ⚙ Tiêu chuẩn cũ (bản vẽ trước 15/12, template).</summary>
        public static TitleInfo InfoFrom(ProjectModel? project, ProjectSettings? settings = null) => new TitleInfo
        {
            Project = project?.Info.Name ?? string.Empty,
            Owner = project?.Info.Owner ?? string.Empty,
            Address = project?.Info.Address ?? string.Empty,
            Company = TitleBlockSettings.Pick(project?.Info.Company, settings?.TitleBlock.Company),
            Author = TitleBlockSettings.Pick(project?.Info.Author, settings?.TitleBlock.Author),
            Lead = project?.Info.Lead ?? string.Empty,
            Checker = project?.Info.Checker ?? string.Empty,
            Phase = project?.Info.Phase ?? string.Empty,
            Date = project?.Info.Date ?? string.Empty,
        };

        /// <summary>Khung mới, góc trái dưới tờ giấy tại <paramref name="origin"/>.</summary>
        public ObjectId CreateSheet(SheetFrame sheet, Point3d origin)
        {
            SheetDrawing drawing = SheetRules.Frame(sheet, _info);
            var reference = new BlockReference(origin, EnsureSheetBlock(sheet)) { ScaleFactors = InsertScale(sheet) };
            ObjectId id = AppendToModel(reference);
            ToolBlocks.SetAttributes(_tr, reference, SheetObjects.Values(drawing));
            EnvelopeStore.Write(_tr, reference, SheetStorage.Sheets.Wrap(sheet));
            Fingerprints.Stamp(_tr, reference, sheet.Id, BimKinds.Sheet);
            return id;
        }

        /// <summary>
        /// Vẽ lại khung (giữ chỗ đặt): block DÙNG CHUNG cỡ giấy <c>TPA_KHUNG_&lt;khổ&gt;&lt;hướng&gt;</c> (nét + nhãn ô), bản chèn Scale = tỷ lệ (23/11); giá trị ô (số hiệu, tên bản vẽ,
        /// ngày, thông tin dự án) là thuộc tính HIỆN của từng khung — đối tác bấm đúp sửa được (ADR-0011 I7). Bản COPY của AutoCAD → khung mới.
        /// </summary>
        public void UpdateSheet(BlockReference reference, SheetFrame sheet)
        {
            if (ToolBlocks.IsCopy(_tr, _db, reference, o => o is BlockReference r && SheetStorage.IsSheet(EnvelopeStore.Read(_tr, r))))
            {
                sheet.Id = Guid.NewGuid().ToString("D");
            }

            SheetDrawing drawing = SheetRules.Frame(sheet, _info);
            ObjectId blockId = EnsureSheetBlock(sheet);
            ObjectId oldId = reference.BlockTableRecord;
            Dictionary<string, Vector3d> moved = ToolBlocks.MovedAttributes(_tr, reference); // chữ khung tên người dùng đã dời → giữ (24/11), đọc TRƯỚC khi đổi block / Scale
            if (ToolBlocks.DefinitionOf(reference) != blockId) // người dùng đổi block khung thành block động → giữ (02/12)
            {
                // Độ lệch đo theo đơn vị trong block: block cỡ thật cũ (TPA_KHUNG_A3N_25) khác đơn vị block cỡ giấy → chuyển block lần đầu đặt lại chữ theo ô; đổi khổ / hướng
                // giữa hai block cỡ giấy (cùng mm giấy) thì giữ.
                string oldName = ((BlockTableRecord)_tr.GetObject(ToolBlocks.DefinitionOf(reference), OpenMode.ForRead)).Name;
                if (!SheetObjects.IsPaperBlock(oldName))
                {
                    moved.Clear();
                }

                reference.BlockTableRecord = blockId;
                ToolBlocks.PurgeUnused(_tr, oldId, SheetObjects.BlockPrefix); // block cỡ thật cũ (TPA_KHUNG_A3N_25) không còn ai dùng → xóa
            }

            reference.ScaleFactors = InsertScale(sheet, reference.ScaleFactors); // Scale = tỷ lệ, giữ dấu lật — trước SetAttributes (thuộc tính theo biến đổi bản chèn)

            ToolBlocks.SetAttributes(_tr, reference, SheetObjects.Values(drawing), moved);
            EnvelopeStore.Write(_tr, reference, SheetStorage.Sheets.Wrap(sheet));
            Fingerprints.Stamp(_tr, reference, sheet.Id, BimKinds.Sheet);
            reference.RecordGraphicsModified(true);
        }

        /// <summary>Scale bản chèn khung = tỷ lệ (đều ba trục — block khung co giãn đều); <paramref name="current"/> ≠ null → giữ dấu (khung đã MIRROR không nhảy chỗ).</summary>
        private static Scale3d InsertScale(SheetFrame sheet, Scale3d? current = null)
        {
            double s = sheet.Scale > 0 ? sheet.Scale : 1;
            if (current is Scale3d now)
            {
                return new Scale3d(now.X < 0 ? -s : s, now.Y < 0 ? -s : s, now.Z < 0 ? -s : s);
            }

            return new Scale3d(s);
        }

        /// <summary>
        /// Block khung theo khổ + hướng, vẽ CỠ GIẤY (mm); chưa có → vẽ nét + nhãn, ô giá trị thành ATTDEF hiện; co giãn ĐỀU (Properties chỉ còn Scale X — như ký hiệu hướng nhìn /
        /// bóng trục).
        /// </summary>
        private ObjectId EnsureSheetBlock(SheetFrame sheet)
        {
            string name = SheetObjects.BlockName(sheet);
            ObjectId found = TPArch.Cad.AutoCAD.Interop.ToolBlocks.Find(_tr, _db, name); // tên theo mã dự án (27/11)
            if (!found.IsNull)
            {
                Unlock(found); // block khung vẽ trước 24/11: ô khóa vị trí → mở để dời được
                return found;
            }

            ObjectId blockId = ToolBlocks.Create(_tr, _db, name, "TP-Arch: khung bản vẽ cỡ giấy, Scale = tỷ lệ (thuộc tính khung tên — dữ liệu BIM trên block reference)");
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite);
            block.BlockScaling = BlockScaling.Uniform;
            Fill(block, SheetRules.PaperFrame(sheet, _info), attributes: true);
            return blockId;
        }

        /// <summary>Bảng danh mục (AutoCAD Table trên Model, ADR-0011 I7d), góc trái trên tại <paramref name="topLeft"/>.</summary>
        public ObjectId CreateIndex(IEnumerable<SheetFrame> sheets, SheetIndex index, Point3d topLeft)
        {
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            return ToolTables.Create(_tr, _db, SheetRules.IndexTable(sheets, index.Scale), topLeft, Layer(LayerIds.Text), SheetStorage.Indexes.Wrap(index),
                BimKinds.SheetIndex, table[BlockTableRecord.ModelSpace]);
        }

        /// <summary>Đổ lại nội dung bảng danh mục (giữ chỗ đặt, tiêu đề riêng; bảng *U cũ chuyển sang Table). Trả id của Table.</summary>
        public ObjectId UpdateIndex(BlockReference reference, IEnumerable<SheetFrame> sheets, SheetIndex index) =>
            ToolTables.Render(_tr, _db, reference, SheetRules.IndexTable(sheets, index.Scale), Layer(LayerIds.Text), BimKinds.SheetIndex);

        private void Fill(BlockTableRecord block, SheetDrawing drawing, bool attributes = false)
        {
            ObjectId layer = Layer(FrameLayerId);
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

        /// <summary>Mở khóa vị trí các ô (ATTDEF) của block khung có sẵn — bản chèn tạo sau nhận cờ mới; bản chèn cũ nhận khi vẽ lại (SetAttributes chép từ ATTDEF).</summary>
        private void Unlock(ObjectId blockId)
        {
            foreach (ObjectId id in (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead))
            {
                if (_tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition definition && definition.LockPositionInBlock)
                {
                    definition.UpgradeOpen();
                    definition.LockPositionInBlock = false;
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
                LockPositionInBlock = false, // người dùng kéo grip / MOVE riêng từng ô được (24/11) — tool giữ chỗ dời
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
            EntityFactory.ReadableText(_tr, _db, attribute); // file đối tác: kiểu chữ hiện hành không có chữ Việt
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
            reference.LayerId = Layer(FrameLayerId);
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)_tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
            ObjectId id = model.AppendEntity(reference);
            _tr.AddNewlyCreatedDBObject(reference, true);
            reference.SetByLayer();
            return id;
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

        /// <summary>Khung bản vẽ / khung tên: layer "Khung tên" (bảng layer công ty, 07/11); bản vẽ cũ chưa có → layer chữ như trước.</summary>
        private string FrameLayerId => _settings.FindLayer(LayerIds.Sheet) != null ? LayerIds.Sheet : LayerIds.Text;

        private ObjectId Layer(string id)
        {
            LayerDefinition definition = _settings.GetLayer(id);
            return SymbolTables.EnsureLayer(_tr, _db, definition);
        }
    }
}
