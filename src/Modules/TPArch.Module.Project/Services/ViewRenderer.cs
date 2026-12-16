using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Vẽ khung mặt bằng (tên + tỷ lệ dưới lưới) và ký hiệu cos (P2c-3). Mỗi đối tượng = BlockReference + block ẩn danh *U,
    /// dữ liệu (tpa.planview / tpa.levelmark) nằm trên BlockReference. Cập nhật = vẽ lại NỘI DUNG block, giữ vị trí / góc / tỷ lệ
    /// người dùng đã đặt (khung mặt bằng thì bám theo block lưới đi kèm). Gọi trong transaction của lệnh.
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _base;
        private readonly ProjectModel _project;

        /// <summary>Cài đặt đang dùng — tỷ lệ bản vẽ = tỷ lệ của hình đang vẽ (<see cref="AtScale"/>: tầng / lưới có tỷ lệ riêng — B6c), ngoài đó = Cài đặt.</summary>
        private ProjectSettings _settings;

        public ViewRenderer(Transaction tr, Database db, ProjectSettings settings, ProjectModel project)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _base = settings ?? throw new ArgumentNullException(nameof(settings));
            _settings = _base;
            _project = project ?? throw new ArgumentNullException(nameof(project));
        }

        /// <summary>Vẽ ở tỷ lệ <paramref name="scale"/> (cao chữ, bóng trục, kiểu dim…) tới khi Dispose; ≤ 0 / bằng Cài đặt → như cũ.</summary>
        private IDisposable AtScale(double scale)
        {
            var restore = new ScaleRestore(this, _settings);
            _settings = LevelScales.With(_base, scale);
            return restore;
        }

        /// <summary>Tỷ lệ chú thích tại điểm (lệnh dùng — vd. tỷ lệ khung lúc tạo trích đoạn).</summary>
        public double ScaleAtPoint(Vector2 point) => ScaleAt(point);

        /// <summary>Tỷ lệ chú thích tại điểm: lưới mặt bằng chứa điểm (tỷ lệ tầng), không có → Cài đặt.</summary>
        private double ScaleAt(Vector2 point) => GridAt(point)?.Grid.ScaleOr(LevelScales.Default(_base)) ?? LevelScales.Default(_base);

        private sealed class ScaleRestore : IDisposable
        {
            private readonly ViewRenderer _owner;
            private readonly ProjectSettings _saved;

            public ScaleRestore(ViewRenderer owner, ProjectSettings saved)
            {
                _owner = owner;
                _saved = saved;
            }

            public void Dispose() => _owner._settings = _saved;
        }

        public List<string> Warnings { get; } = new List<string>();

        /// <summary>Cao chữ riêng trong lúc vẽ một khung có tỷ lệ riêng (bộ triển khai phòng — TK2); null = theo tỷ lệ bản vẽ.</summary>
        private double? _textHeightOverride;

        private double TextHeight => _textHeightOverride ?? SettingsRules.TextHeight(_settings);

        // ---------- Khung mặt bằng ----------

        private const string PlanComment = "TP-Arch: tên bản vẽ (thuộc tính TEN_BAN_VE / TY_LE — dữ liệu BIM trên block reference)";
        private const string MarkComment = "TP-Arch: ký hiệu cos (thuộc tính COS / TEN_TANG — dữ liệu BIM trên block reference)";

        public ObjectId CreatePlanView(PlanView view)
        {
            ObjectId blockId = ToolBlocks.Create(_tr, _db, SymbolObjects.BlockName(SymbolObjects.PlanTitlePrefix, view.Id), PlanComment);
            Dictionary<string, string> values = FillPlan((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), view);
            var reference = new BlockReference(new Point3d(view.OriginX, view.OriginY, 0), blockId) { Rotation = view.Angle };
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            ToolBlocks.SetAttributes(_tr, reference, values);
            EnvelopeStore.Write(_tr, reference, ViewStorage.PlanViews.Wrap(view));
            Fingerprints.Stamp(_tr, reference, view.Id, BimKinds.PlanTitle);
            return id;
        }

        /// <summary>
        /// Vẽ lại khung: bám block lưới (nếu còn), tên / tỷ lệ theo khung công trình hiện tại. Block có tên <c>TPA_TEN_BV_…</c> (ADR-0011 I7):
        /// tên + tỷ lệ là thuộc tính HIỆN — đối tác bấm đúp sửa được.
        /// </summary>
        public void UpdatePlanView(BlockReference reference, PlanView view)
        {
            if (view.GridHandle != 0 && _db.TryGetObjectId(new Handle(view.GridHandle), out ObjectId gridId) && !gridId.IsErased
                && GridReader.TryRead(_tr, _tr.GetObject(gridId, OpenMode.ForRead)) is PlacedGrid placed)
            {
                view.OriginX = placed.OriginX;
                view.OriginY = placed.OriginY;
                view.Angle = placed.Angle;
            }

            ObjectId blockId = ToolBlocks.Prepare(_tr, _db, reference, SymbolObjects.BlockName(SymbolObjects.PlanTitlePrefix, view.Id),
                SymbolObjects.PlanTitlePrefix, PlanComment, ignoreNestedCopies: true);
            Dictionary<string, string> values = FillPlan((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), view);
            reference.Position = new Point3d(view.OriginX, view.OriginY, 0);
            reference.Rotation = view.Angle;
            reference.ScaleFactors = new Scale3d(1);
            ToolBlocks.SetAttributes(_tr, reference, values);
            EnvelopeStore.Write(_tr, reference, ViewStorage.PlanViews.Wrap(view));
            Fingerprints.Stamp(_tr, reference, view.Id, BimKinds.PlanTitle);
            reference.RecordGraphicsModified(true);
        }

        /// <summary>Nét gạch chân + thuộc tính TEN_BAN_VE / TY_LE (căn giữa); trả về giá trị thuộc tính.</summary>
        private Dictionary<string, string> FillPlan(BlockTableRecord block, PlanView view)
        {
            // B6c: tên + "TL" theo tỷ lệ của tầng; tầng chưa đặt riêng → tỷ lệ ghi riêng trên khung (bản vẽ cũ) → Cài đặt. Bóng trục theo lưới thật (lưới có sửa chưa quét
            // được giữ nguyên tỷ lệ cũ — tên không lệch bóng).
            double scale = LevelScales.Plan(_project, _base, view.LevelId, view.Scale);
            if (LevelScales.Own(_project, view.LevelId) > 0)
            {
                view.Scale = scale; // sửa chữ TY_LE sau đó so với số này (SymbolEditSync)
            }

            PlacedGrid? grid = view.GridHandle != 0 ? GridByHandle(view.GridHandle) : null;
            using (AtScale(scale))
            {
                PlanTitleLayout layout = ViewRules.PlanTitleLayout(
                    _project.Grid, grid is null ? GridRenderer.BubbleRadius(_settings) : GridRenderer.BubbleRadius(_base, grid), TextHeight, ViewRules.PlanTitle(_project, view),
                    ViewRules.ScaleText(scale),
                    BottomDimReserve(view.GridHandle)); // dim tự động lòi khỏi bóng trục phía dưới → tên bản vẽ xuống dưới dim
                return AddTitle(block, layout, Layer(LayerIds.Text));
            }
        }

        /// <summary>Tên bản vẽ dưới khung (mặt bằng / mặt cắt / trích đoạn): nét gạch chân đôi + thuộc tính TEN_BAN_VE / TY_LE (căn giữa).</summary>
        private Dictionary<string, string> AddTitle(BlockTableRecord block, PlanTitleLayout layout, ObjectId text)
        {
            AddAttribute(block, SymbolAttributeTags.Title, "Tên bản vẽ", layout.TitleCenter, layout.TitleHeight, text, centered: true);
            Add(block, EntityFactory.CreateLine(layout.Underline), text);
            Add(block, EntityFactory.CreateLine(new Segment2(
                layout.Underline.Start - new Vector2(0, layout.TitleHeight * 0.12), layout.Underline.End - new Vector2(0, layout.TitleHeight * 0.12))), text);
            AddAttribute(block, SymbolAttributeTags.Scale, "Tỷ lệ (vd. TL 1:100)", layout.ScaleCenter, layout.ScaleHeight, text, centered: true);
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [SymbolAttributeTags.Title] = layout.Title,
                [SymbolAttributeTags.Scale] = layout.ScaleText,
            };
        }

        // ---------- Ký hiệu cos ----------

        public ObjectId CreateMark(LevelMark mark, Point3d position, double rotation)
        {
            if (string.IsNullOrEmpty(mark.Id))
            {
                mark.Id = Guid.NewGuid().ToString("D");
            }

            (ObjectId blockId, double scale, Dictionary<string, string> values) = MarkAtScale(null, mark, new Vector2(position.X, position.Y));
            var reference = new BlockReference(position, blockId) { Rotation = rotation, ScaleFactors = new Scale3d(scale) };
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            ToolBlocks.SetAttributes(_tr, reference, values);
            EnvelopeStore.Write(_tr, reference, ViewStorage.LevelMarks.Wrap(mark));
            Fingerprints.Stamp(_tr, reference, mark.Id, BimKinds.LevelMark);
            return id;
        }

        /// <summary>
        /// Vẽ lại ký hiệu cos (giữ vị trí / góc người dùng đặt). Ký hiệu tự vẽ của công trình → block reference CHÍNH LÀ block đó (ở cấp ngoài
        /// cùng, thuộc tính COS / TEN… điền chữ); mẫu tool → block <c>TPA_COS_…</c> có thuộc tính COS (hiện) / TEN_TANG (ẩn). ADR-0011 I7.
        /// </summary>
        public void UpdateMark(BlockReference reference, LevelMark mark)
        {
            if (string.IsNullOrEmpty(mark.Id) || ToolBlocks.IsCopy(_tr, _db, reference, o => ViewReader.TryReadMark(_tr, o) != null))
            {
                mark.Id = Guid.NewGuid().ToString("D");
            }

            ObjectId oldId = reference.BlockTableRecord;
            (ObjectId blockId, double scale, Dictionary<string, string> values) = MarkAtScale(reference, mark, new Vector2(reference.Position.X, reference.Position.Y));

            // Block động (ký hiệu cos của công ty, I8c): reference trỏ tới block ẩn danh theo trạng thái tham số — so với định nghĩa gốc, gán lại
            // sẽ đưa mọi tham số (vị trí chữ, lật…) về mặc định.
            ObjectId current = reference.IsDynamicBlock ? reference.DynamicBlockTableRecord : reference.BlockTableRecord;
            if (current != blockId)
            {
                reference.BlockTableRecord = blockId;
            }

            reference.ScaleFactors = new Scale3d(scale);
            if (oldId != blockId)
            {
                ToolBlocks.PurgeUnused(_tr, oldId, SymbolObjects.LevelMarkPrefix);
            }

            ToolBlocks.SetAttributes(_tr, reference, values);
            EnvelopeStore.Write(_tr, reference, ViewStorage.LevelMarks.Wrap(mark));
            Fingerprints.Stamp(_tr, reference, mark.Id, BimKinds.LevelMark);
            reference.RecordGraphicsModified(true);
        }

        /// <summary>
        /// Block cho ký hiệu (tự vẽ của công trình hoặc mẫu tool <c>TPA_COS_…</c>) + tỷ lệ chèn + giá trị thuộc tính. <paramref name="reference"/>
        /// null = tạo mới; khác null = vẽ lại (block mẫu tool riêng của nó được xóa nội dung / đổi tên tại chỗ).
        /// </summary>
        /// <summary>Ký hiệu cos theo tỷ lệ của mặt bằng chứa nó (B6c — tỷ lệ tầng).</summary>
        private (ObjectId Block, double Scale, Dictionary<string, string> Values) MarkAtScale(BlockReference? reference, LevelMark mark, Vector2 at)
        {
            using (AtScale(ScaleAt(at)))
            {
                return MarkTarget(reference, mark);
            }
        }

        private (ObjectId Block, double Scale, Dictionary<string, string> Values) MarkTarget(BlockReference? reference, LevelMark mark)
        {
            string? cos = ViewRules.MarkText(_project, mark);
            if (cos is null)
            {
                Warnings.Add("Có ký hiệu cos của tầng đã xóa — ghi \"?\" (xóa hoặc đặt lại ký hiệu đó).");
                cos = "?";
            }

            string levelName = _project.Levels.FirstOrDefault(l => l.Id == mark.LevelId)?.Name ?? string.Empty;
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [SymbolAttributeTags.Level] = cos,
                [SymbolAttributeTags.LevelName] = levelName,
            };

            if (CustomMarkBlock() is ObjectId customId)
            {
                var symbol = (BlockTableRecord)_tr.GetObject(customId, OpenMode.ForRead);
                foreach (ObjectId id in symbol)
                {
                    if (_tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition definition && !definition.Constant)
                    {
                        string tag = definition.Tag.ToUpperInvariant();
                        if (tag.Contains("COS"))
                        {
                            values[definition.Tag] = cos;
                        }
                        else if (tag.Contains("TEN") || tag.Contains("TANG") || tag.Contains("NAME"))
                        {
                            values[definition.Tag] = levelName;
                        }
                    }
                }

                return (customId, LevelMarkSymbol.InsertScale(_project.LevelMarkerScale, _settings.DrawingScale), values);
            }

            string name = SymbolObjects.BlockName(SymbolObjects.LevelMarkPrefix, mark.Id);
            ObjectId blockId = reference is null
                ? ToolBlocks.Create(_tr, _db, name, MarkComment)
                : ToolBlocks.Prepare(_tr, _db, reference, name, SymbolObjects.LevelMarkPrefix, MarkComment, ignoreNestedCopies: true);
            FillMark((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), cos);
            return (blockId, 1, values);
        }

        /// <summary>Block ký hiệu cos tự vẽ của công trình — chỉ dùng khi có thuộc tính chứa "COS" (để chữ cos sửa được); không → mẫu tool.</summary>
        private ObjectId? CustomMarkBlock()
        {
            if (string.IsNullOrEmpty(_project.LevelMarkerBlock))
            {
                return null;
            }

            ObjectId symbolId = TPArch.Cad.AutoCAD.Interop.ToolBlocks.Find(_tr, _db, _project.LevelMarkerBlock); // tên theo mã dự án (27/11)
            if (symbolId.IsNull)
            {
                Warnings.Add($"Không thấy block ký hiệu cos \"{_project.LevelMarkerBlock}\" — dùng mẫu của tool.");
                return null;
            }

            var symbol = (BlockTableRecord)_tr.GetObject(symbolId, OpenMode.ForRead);
            foreach (ObjectId id in symbol)
            {
                if (_tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition definition && !definition.Constant
                    && definition.Tag.ToUpperInvariant().Contains("COS"))
                {
                    return symbolId;
                }
            }

            Warnings.Add($"Block ký hiệu cos \"{_project.LevelMarkerBlock}\" chưa có thuộc tính COS — dùng mẫu của tool (thêm thuộc tính COS vào block để dùng).");
            return null;
        }

        /// <summary>Mẫu cos của tool: ▽ + nét + thuộc tính COS (hiện) / TEN_TANG (ẩn).</summary>
        private void FillMark(BlockTableRecord block, string cos)
        {
            ObjectId layer = Layer(LayerIds.Text);
            LevelMarkShape shape = ViewRules.DefaultMark(cos, TextHeight);
            Vector2 a = shape.Triangle[0];
            Vector2 b = shape.Triangle[1];
            Vector2 c = shape.Triangle[2];
            Add(block, new Solid(a.ToPoint3d(), b.ToPoint3d(), c.ToPoint3d(), c.ToPoint3d()), layer);
            foreach (Segment2 line in shape.Lines)
            {
                Add(block, EntityFactory.CreateLine(line), layer);
            }

            AddAttribute(block, SymbolAttributeTags.Level, "Cos (vd. +3.600)", shape.TextPosition, shape.TextHeight, layer, centered: false);
            ToolBlocks.AddAttributeDefinitions(_tr, _db, block.ObjectId, new[] { (SymbolAttributeTags.LevelName, "Tên tầng") }, Point3d.Origin);
        }

        /// <summary>Thuộc tính HIỆN (ATTDEF) trên layer chữ, căn giữa hoặc chân trái.</summary>
        private void AddAttribute(BlockTableRecord block, string tag, string prompt, Vector2 at, double height, ObjectId layer, bool centered)
        {
            var attribute = new AttributeDefinition { Tag = tag, Prompt = prompt, TextString = string.Empty, Height = height, LockPositionInBlock = false }; // dời riêng được (24/11)
            attribute.SetDatabaseDefaults(_db);
            attribute.LayerId = layer;
            if (centered)
            {
                attribute.HorizontalMode = TextHorizontalMode.TextCenter;
                attribute.VerticalMode = TextVerticalMode.TextVerticalMid;
                attribute.AlignmentPoint = at.ToPoint3d();
            }

            attribute.Position = at.ToPoint3d();
            EntityFactory.ReadableText(_tr, _db, attribute); // file đối tác: kiểu chữ hiện hành không có chữ Việt
            block.AppendEntity(attribute);
            _tr.AddNewlyCreatedDBObject(attribute, true);
            if (centered)
            {
                attribute.AdjustAlignment(_db);
            }
        }

        /// <summary>
        /// Ký hiệu cos trong khung mặt cắt / mặt đứng công trình, mũi tại <paramref name="at"/>: block tự vẽ của công trình (nếu đặt) hoặc CÙNG block mẫu dùng chung với trục cos
        /// tab Trục &amp; Cos và mặt cắt triển khai phòng (<see cref="LevelMarkTemplates"/>, thuộc tính COS + TEN, mm giấy × tỷ lệ hình — AGENTS mục 31, người dùng 07/12). Trả true
        /// khi tên tầng đã nằm trong ký hiệu (ô TEN dưới vạch); false → bên gọi tự đặt chữ tên.
        /// </summary>
        private bool AddMarkSymbol(BlockTableRecord block, Vector2 at, string cos, string levelName, ObjectId layer, string template)
        {
            if (!string.IsNullOrEmpty(_project.LevelMarkerBlock) && TryAddCustomMark(block, at, cos, levelName, layer))
            {
                return false;
            }

            double scale = _settings.DrawingScale > 0 ? _settings.DrawingScale : 100;
            DeploySymbol symbol = LevelMarkTemplates.Build(template, Vector2.Zero, cos, levelName, showName: true, left: false, scale);
            ObjectId blockId = TPArch.Cad.AutoCAD.Interop.SymbolBlocks.Ensure(_tr, _db, symbol, DeployLayer(DeployLayers.Text));
            var nested = new BlockReference(at.ToPoint3d(), blockId) { ScaleFactors = new Scale3d(scale) };
            Add(block, nested, DeployLayer(DeployLayers.Symbol));
            ToolBlocks.SetAttributes(_tr, nested, symbol.Attributes.ToDictionary(a => a.Tag, a => a.Value, StringComparer.OrdinalIgnoreCase));
            return true;
        }

        /// <summary>Ký hiệu tự vẽ: chèn block thư viện; thuộc tính COS / TEN (nếu có) điền chữ, không có thì đặt chữ cos phía trên.</summary>
        private bool TryAddCustomMark(BlockTableRecord block, Vector2 at, string cos, string levelName, ObjectId layer)
        {
            ObjectId symbolId = TPArch.Cad.AutoCAD.Interop.ToolBlocks.Find(_tr, _db, _project.LevelMarkerBlock); // tên theo mã dự án (27/11)
            if (symbolId.IsNull)
            {
                Warnings.Add($"Không thấy block ký hiệu cos \"{_project.LevelMarkerBlock}\" — dùng mẫu của tool.");
                return false;
            }

            double s = LevelMarkSymbol.InsertScale(_project.LevelMarkerScale, _settings.DrawingScale);
            var nested = new BlockReference(at.ToPoint3d(), symbolId) { ScaleFactors = new Scale3d(s) };
            Add(block, nested, layer);

            bool hasCos = false;
            var symbol = (BlockTableRecord)_tr.GetObject(symbolId, OpenMode.ForRead);
            foreach (ObjectId id in symbol)
            {
                if (!(_tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition definition) || definition.Constant)
                {
                    continue;
                }

                var attribute = new AttributeReference();
                attribute.SetAttributeFromBlock(definition, nested.BlockTransform);
                string tag = definition.Tag.ToUpperInvariant();
                if (tag.Contains("COS"))
                {
                    attribute.TextString = cos;
                    hasCos = true;
                }
                else if (tag.Contains("TEN") || tag.Contains("TANG") || tag.Contains("NAME"))
                {
                    attribute.TextString = levelName;
                }

                nested.AttributeCollection.AppendAttribute(attribute);
                _tr.AddNewlyCreatedDBObject(attribute, true);
            }

            if (!hasCos)
            {
                AddText(block, cos, at + new Vector2(0, TextHeight * 1.6), TextHeight, layer, centered: false);
            }

            return true;
        }

        // ---------- Chung ----------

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
                _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
            }
        }

        private void AddText(BlockTableRecord block, string value, Vector2 at, double height, ObjectId layer, bool centered)
        {
            var text = new DBText { TextString = value, Height = height };
            if (centered)
            {
                text.HorizontalMode = TextHorizontalMode.TextCenter;
                text.VerticalMode = TextVerticalMode.TextVerticalMid;
            }
            else
            {
                text.Position = at.ToPoint3d();
            }

            Add(block, text, layer);
            if (centered)
            {
                text.AlignmentPoint = at.ToPoint3d();
                text.AdjustAlignment(_db);
            }
        }

        private void Add(BlockTableRecord block, Entity entity, ObjectId layer)
        {
            entity.SetDatabaseDefaults(_db);
            entity.LayerId = layer;
            _tr.AppendTo(block, entity);
            entity.SetByLayer();
            _capture?.Add(entity);
        }

        private ObjectId Layer(string id)
        {
            LayerDefinition definition = _settings.GetLayer(id);
            return SymbolTables.EnsureLayer(_tr, _db, definition);
        }

        /// <summary>Bóng trục trong khung nhìn (mặt cắt, trích đoạn): cùng block bóng với lưới trên mặt bằng (ADR-0020), Scale = tỷ lệ bản vẽ.</summary>
        private void AddGridBubble(BlockTableRecord block, Vector2 center, string name)
        {
            ObjectId bubbleBlock = GridBubbleBlocks.Ensure(_tr, _db, _settings);
            double scale = GridRenderer.BubbleScale(_settings); // cùng nguồn với khoảng đầu trục → tâm bóng (GridRenderer.BubbleRadius) của bố trí khung
            BlockReference bubble = GridBubbleBlocks.Insert(_tr, _db, block, bubbleBlock, center, scale, 0, name ?? string.Empty, Layer(LayerIds.WallTag));
            _capture?.Add(bubble);
        }
    }

    /// <summary>Đọc khung mặt bằng / ký hiệu cos trong Model.</summary>
    internal static class ViewReader
    {
        public static PlanView? TryReadPlan(Transaction tr, DBObject obj)
        {
            if (!(obj is BlockReference reference))
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            if (!ViewStorage.IsPlanView(envelope))
            {
                return null;
            }

            PlanView view = ViewStorage.PlanViews.Unwrap(envelope!);
            view.OriginX = reference.Position.X;
            view.OriginY = reference.Position.Y;
            view.Angle = reference.Rotation;
            return view;
        }

        public static LevelMark? TryReadMark(Transaction tr, DBObject obj)
        {
            if (!(obj is BlockReference reference))
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            return ViewStorage.IsLevelMark(envelope) ? ViewStorage.LevelMarks.Unwrap(envelope!) : null;
        }

        /// <summary>Mọi khung mặt bằng, ký hiệu cos, trích đoạn, khung vùng trích trong Model.</summary>
        public static ViewSet All(Transaction tr, Database db)
        {
            var set = new ViewSet();
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in model)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
                if (envelope is null)
                {
                    continue;
                }

                if (ViewStorage.IsPlanView(envelope) && TryReadPlan(tr, reference) is PlanView view)
                {
                    set.Plans.Add((id, view));
                }
                else if (ViewStorage.IsLevelMark(envelope))
                {
                    set.Marks.Add((id, ViewStorage.LevelMarks.Unwrap(envelope)));
                }
                else if (DetailStorage.IsDetail(envelope))
                {
                    set.Details.Add((id, DetailStorage.Details.Unwrap(envelope)));
                }
                else if (DetailStorage.IsCallout(envelope))
                {
                    set.Callouts.Add((id, DetailStorage.Callouts.Unwrap(envelope)));
                }
                else if (SectionStorage.IsSection(envelope))
                {
                    set.Sections.Add((id, SectionStorage.Sections.Unwrap(envelope)));
                }
                else if (SectionStorage.IsCut(envelope))
                {
                    set.Cuts.Add((id, SectionStorage.Cuts.Unwrap(envelope)));
                }
                else if (ScenarioStorage.IsView(envelope))
                {
                    set.Scenarios.Add((id, ScenarioStorage.Views.Unwrap(envelope)));
                }
                else if (Model3dStorage.IsModel(envelope))
                {
                    set.Models.Add((id, Model3dStorage.Serializer.Unwrap(envelope)));
                }
                else if (AnnotationStorage.IsDimSet(envelope))
                {
                    set.DimSets.Add((id, AnnotationStorage.DimSets.Unwrap(envelope)));
                }
                else if (AnnotationStorage.IsTagSet(envelope))
                {
                    set.TagSets.Add((id, AnnotationStorage.TagSets.Unwrap(envelope)));
                }
                else if (RoomDeployStorage.IsDeploy(envelope))
                {
                    set.RoomDeploys.Add((id, RoomDeployStorage.Serializer.Unwrap(envelope)));
                }
            }

            // Neo chép (COPY cả tên mặt bằng) mang cùng mã bộ: chỉ neo gốc (handle nhỏ nhất) là bộ — không thì lần vẽ lại của neo chép lấy mất nét của hình gốc (02/12).
            foreach (IGrouping<string, (ObjectId Id, RoomDeploy Deploy)> same in set.RoomDeploys.GroupBy(d => d.Deploy.Id, StringComparer.Ordinal).Where(g => g.Count() > 1).ToList())
            {
                foreach ((ObjectId Id, RoomDeploy Deploy) copied in same.OrderBy(d => d.Id.Handle.Value).Skip(1).ToList())
                {
                    set.RoomDeploys.Remove(copied);
                    set.CopiedAnchors.Add(copied);
                }
            }

            return set;
        }

        /// <summary>
        /// Các bộ triển khai phòng trong Model — CÙNG kết quả với <c>All(tr, db).RoomDeploys</c> (neo chép trùng mã bỏ ra, giữ neo gốc handle nhỏ nhất) nhưng KHÔNG quét cả bản vẽ:
        /// chỉ đi qua bản chèn của định nghĩa block neo (tên <see cref="RoomDeployStorage.BlockPrefix"/> theo mã dự án bất kỳ, hoặc chú thích neo — đối tác đổi tên block vẫn nhận).
        /// Người dùng 16/12 (nhật ký 14 ngày): quét cả bản vẽ sau MỖI lệnh / mỗi lần bấm mất tới 1–2,8 giây trên bản vẽ thật.
        /// </summary>
        public static List<(ObjectId Id, RoomDeploy Deploy)> RoomDeploys(Transaction tr, Database db) => RoomDeploySet(tr, db).Deploys;

        /// <summary><see cref="RoomDeploys"/> kèm neo chép chưa thành bộ riêng.</summary>
        public static (List<(ObjectId Id, RoomDeploy Deploy)> Deploys, List<(ObjectId Id, RoomDeploy Deploy)> Copied) RoomDeploySet(Transaction tr, Database db)
        {
            var deploys = new List<(ObjectId Id, RoomDeploy Deploy)>();
            var copied = new List<(ObjectId Id, RoomDeploy Deploy)>();
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            ObjectId modelId = table[BlockTableRecord.ModelSpace];
            foreach (ObjectId recordId in table)
            {
                if (recordId.IsErased || !(tr.GetObject(recordId, OpenMode.ForRead) is BlockTableRecord record) || record.IsLayout || record.IsFromExternalReference
                    || record.IsDependent || !(ToolBlocks.Is(record.Name, RoomDeployStorage.BlockPrefix) || string.Equals(record.Comments, RoomDeployAnchorComment, StringComparison.Ordinal)))
                {
                    continue;
                }

                foreach (ObjectId id in record.GetBlockReferenceIds(true, false))
                {
                    if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference) || reference.OwnerId != modelId || reference.ExtensionDictionary.IsNull)
                    {
                        continue;
                    }

                    DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
                    if (RoomDeployStorage.IsDeploy(envelope))
                    {
                        deploys.Add((id, RoomDeployStorage.Serializer.Unwrap(envelope!)));
                    }
                }
            }

            deploys.Sort((a, b) => a.Id.Handle.Value.CompareTo(b.Id.Handle.Value)); // = thứ tự Model của All (đối tượng mới thêm cuối danh sách)
            foreach (IGrouping<string, (ObjectId Id, RoomDeploy Deploy)> same in deploys.GroupBy(d => d.Deploy.Id, StringComparer.Ordinal).Where(g => g.Count() > 1).ToList())
            {
                foreach ((ObjectId Id, RoomDeploy Deploy) extra in same.Skip(1).ToList())
                {
                    deploys.Remove(extra);
                    copied.Add(extra);
                }
            }

            return (deploys, copied);
        }

        /// <summary>Chú thích định nghĩa block neo bộ triển khai (= <c>ViewRenderer.DeployComment</c>).</summary>
        internal const string RoomDeployAnchorComment = "TP-Arch: neo bộ triển khai phòng — dời neo rồi ⟳ là cả bộ dời theo; các nét của bộ là đối tượng rời có thẻ TPA_REPR";

        /// <summary>Đối tượng khung của TP-Arch (lưới, khung tên, trích đoạn, khung vùng trích) — không chép vào trích đoạn.</summary>
        public static bool IsFrameObject(DataEnvelope? envelope) =>
            envelope != null && (ViewStorage.IsPlanView(envelope) || DetailStorage.IsDetail(envelope)
                || DetailStorage.IsCallout(envelope) || SectionStorage.IsSection(envelope) || SectionStorage.IsCut(envelope)
                || ScenarioStorage.IsView(envelope) || RoomDeployStorage.IsDeploy(envelope) || TPArch.Core.Grids.GridStorage.IsGrid(envelope)
                || ViewCategories.ForDataType(envelope.Type) == string.Empty);

        /// <summary>Tầng của khung mặt bằng chứa điểm <paramref name="point"/> (toàn cục); null nếu điểm nằm ngoài mọi khung.</summary>
        public static string? LevelAt(Transaction tr, Database db, ProjectModel project, ProjectSettings settings, Vector2 point)
        {
            foreach (var entry in All(tr, db).Plans)
            {
                PlanView view = entry.View;
                double radius = GridBubble.Reach(LevelScales.Plan(project, settings, view.LevelId, view.Scale)); // khung bao theo tỷ lệ tầng (B6c)
                if (ViewRules.Contains(project.Grid, radius, new Vector2(view.OriginX, view.OriginY), view.Angle, point))
                {
                    return view.LevelId;
                }
            }

            return null;
        }
    }

    /// <summary>Kết quả quét Model.</summary>
    internal sealed class ViewSet
    {
        public List<(ObjectId Id, PlanView View)> Plans { get; } = new List<(ObjectId Id, PlanView View)>();

        public List<(ObjectId Id, LevelMark Mark)> Marks { get; } = new List<(ObjectId Id, LevelMark Mark)>();

        public List<(ObjectId Id, DetailView View)> Details { get; } = new List<(ObjectId Id, DetailView View)>();

        public List<(ObjectId Id, CalloutBoundary Callout)> Callouts { get; } = new List<(ObjectId Id, CalloutBoundary Callout)>();

        public List<(ObjectId Id, SectionView View)> Sections { get; } = new List<(ObjectId Id, SectionView View)>();

        public List<(ObjectId Id, SectionCut Cut)> Cuts { get; } = new List<(ObjectId Id, SectionCut Cut)>();

        public List<(ObjectId Id, ScenarioView View)> Scenarios { get; } = new List<(ObjectId Id, ScenarioView View)>();

        public List<(ObjectId Id, Model3dView View)> Models { get; } = new List<(ObjectId Id, Model3dView View)>();

        public List<(ObjectId Id, AnnotationSet Set)> DimSets { get; } = new List<(ObjectId Id, AnnotationSet Set)>();

        public List<(ObjectId Id, AnnotationSet Set)> TagSets { get; } = new List<(ObjectId Id, AnnotationSet Set)>();

        public List<(ObjectId Id, RoomDeploy Deploy)> RoomDeploys { get; } = new List<(ObjectId Id, RoomDeploy Deploy)>();

        /// <summary>Neo chép chưa thành bộ riêng (trùng mã với bộ trong <see cref="RoomDeploys"/>).</summary>
        public List<(ObjectId Id, RoomDeploy Deploy)> CopiedAnchors { get; } = new List<(ObjectId Id, RoomDeploy Deploy)>();
    }

    /// <summary>Cập nhật mọi khung mặt bằng + ký hiệu cos theo khung công trình (sau Lưu tầng / lưới / ký hiệu, nút Cập nhật).</summary>
    internal static class ViewUpdater
    {
        /// <summary>Nạp block ký hiệu cos tự vẽ vào bản vẽ nếu cần. Gọi NGOÀI transaction.</summary>
        public static void Prepare(Database db, ProjectModel project, ICollection<string> warnings)
        {
            if (!string.IsNullOrEmpty(project.LevelMarkerBlock))
            {
                SymbolBlocks.Ensure(db, project.LevelMarkerBlock, ProjectRuntime.MarkLibrary.BlockFile(project.LevelMarkerBlock), warnings);
            }

            // Mẫu ký hiệu mặt bằng gốc tự vẽ (V4): bản vẽ chưa có block → chép từ thư viện trên máy (thiếu file → ký hiệu mẫu của tool + báo).
            List<string> markupBlocks = db.Run(tr => ViewReader.RoomDeploys(tr, db)
                .SelectMany(d => new[] { d.Deploy.Markup.ElevSymbol, d.Deploy.Markup.CalloutSymbol, d.Deploy.Markup.DrawingElevOwn ? d.Deploy.Markup.DrawingElevSymbol : string.Empty })
                .Where(b => !string.IsNullOrEmpty(b)).Distinct(StringComparer.OrdinalIgnoreCase).ToList());
            foreach (string block in markupBlocks)
            {
                SymbolBlocks.Ensure(db, block, ProjectRuntime.DeploySymbols.BlockFile(block), warnings);
            }
        }

        /// <summary>Tên bản vẽ / ký hiệu có chữ (thuộc tính) đối tác sửa mà chưa quét — vẽ lại sẽ ghi đè (ADR-0011 nguyên tắc 4).</summary>
        public static bool HasPendingText(Transaction tr, BlockReference reference) =>
            Fingerprints.Read(tr, reference) is BimFingerprint stamped && stamped.Handle == reference.Handle.Value
            && ToolBlocks.RelevantChanges(stamped, Fingerprints.Capture(tr, reference, stamped.BimId, stamped.Kind))
                .Any(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Khung khung nhìn (I7b) vẽ lại được không: bản COPY chưa đồng bộ → không (trùng mã); chữ sửa chưa quét → không; khung mặt cắt / trích
        /// đoạn bị xoay / lật / co giãn chưa quét → không (⟳ dựng thẳng lại sẽ ghi đè im lặng). Trả block reference mở để ghi, hoặc null.
        /// </summary>
        /// <summary>Như <see cref="Writable(Transaction, Database, ObjectId, string, ref int, ref int)"/> cho MỘT khung (bảng nhỏ khung tên — B6c3).</summary>
        internal static BlockReference? WritableFrame(Transaction tr, Database db, ObjectId id, string kind)
        {
            int pending = 0;
            int copies = 0;
            return Writable(tr, db, id, kind, ref pending, ref copies);
        }

        private static BlockReference? Writable(Transaction tr, Database db, ObjectId id, string kind, ref int pending, ref int copies)
        {
            var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
            if (ToolBlocks.IsCopy(tr, db, reference, o => ViewFrameSync.KindOf(tr, o) == kind))
            {
                copies++;
                return null;
            }

            if (HasPendingText(tr, reference) || ((kind == BimKinds.Section || kind == BimKinds.Detail) && HasPendingTilt(tr, reference))
                || (kind == BimKinds.SectionCut && HasPendingDynamic(tr, reference)))
            {
                pending++;
                return null;
            }

            return reference;
        }

        /// <summary>Tham số động (block công ty — I8d) đối tác kéo mà chưa quét: ⟳ đặt lại tham số theo dữ liệu sẽ ghi đè.</summary>
        public static bool HasPendingDynamic(Transaction tr, BlockReference reference) =>
            Fingerprints.Read(tr, reference) is BimFingerprint stamped && stamped.Handle == reference.Handle.Value
            && ToolBlocks.DynamicChanges(stamped, Fingerprints.Capture(tr, reference, stamped.BimId, stamped.Kind)).Count > 0;

        /// <summary>Khung bị xoay / lật / co giãn khác lúc tool ghi (khung mặt cắt / trích đoạn luôn thẳng, tỷ lệ 1).</summary>
        public static bool HasPendingTilt(Transaction tr, BlockReference reference) =>
            Fingerprints.Read(tr, reference) is BimFingerprint stamped && stamped.Handle == reference.Handle.Value
            && ChangeScanner.Diff(stamped, Fingerprints.Capture(tr, reference, stamped.BimId, stamped.Kind))
                .Any(f => f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror || f.Field == ChangeFields.Scale);

        public static (int Plans, int Marks) UpdateAll(Transaction tr, Database db, ProjectModel project, ProjectSettings settings, ICollection<string> warnings)
        {
            ToolBlocks.RenameAll(tr, db); // không cảnh báo (chạy cả trong đồng bộ tự gửi — không in lặp); block tool mang mã dự án (27/11): bản vẽ cũ TPA_… / mã cũ → đổi hết trước khi vẽ lại
            ViewSet set = ViewReader.All(tr, db);
            var renderer = new ViewRenderer(tr, db, settings, project);
            GridSync.RemoveStacked(tr, db, project, settings, set, renderer, warnings); // lưới chồng đúng chỗ nhau (ảnh 23/11) → gộp còn một, trước mọi thứ bám lưới
            GridSync.FollowLevelScales(tr, db, project, set, settings, warnings); // B6c: lưới theo tỷ lệ tầng trước — tên bản vẽ / dim / tag đọc tỷ lệ từ lưới
            int total = set.Plans.Count + set.Marks.Count + set.Cuts.Count + set.Sections.Count + set.DimSets.Count + set.TagSets.Count
                + set.Callouts.Count + set.Details.Count + set.Scenarios.Count + set.RoomDeploys.Count + set.Models.Count;
            using var progress = new TPArch.Cad.AutoCAD.Feedback.CadProgress("TP-Arch: cập nhật khung nhìn", total);
            int pending = 0;
            int copies = 0;
            foreach ((ObjectId id, PlanView view) in set.Plans)
            {
                progress.Step();
                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                if (ToolBlocks.IsCopy(tr, db, reference, o => ViewReader.TryReadPlan(tr, o) != null))
                {
                    copies++; // bản COPY chưa đồng bộ — vẽ lại sẽ thành hai khung cùng mã (SymbolEditSync bỏ bản sao)
                    continue;
                }

                if (HasPendingText(tr, reference))
                {
                    pending++; // đối tác sửa tên / tỷ lệ chưa quét → không ghi đè (ADR-0011 nguyên tắc 4)
                    continue;
                }

                renderer.UpdatePlanView(reference, view);
            }

            LevelAxes.FollowAll(tr, db, project, settings); // trục cos (V4): bản cũ → ký hiệu dùng chung; Đồng bộ: Bảng cao độ đổi → nét + ký hiệu dời đúng phần chênh, chữ cos / tên đổi — trước vòng ký hiệu cos
            foreach ((ObjectId id, LevelMark mark) in set.Marks)
            {
                progress.Step();
                if (id.IsErased)
                {
                    continue; // ký hiệu cos của trục cos bản cũ — FollowAll vừa thay bằng ký hiệu dùng chung
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                if (ToolBlocks.HasPendingEdits(tr, reference))
                {
                    pending++;
                    continue;
                }

                renderer.UpdateMark(reference, mark);
            }

            // Đường cắt / khung mặt cắt / khung vùng trích / trích đoạn có sửa chưa quét, hoặc bản COPY chưa đồng bộ → giữ nguyên (I7b).
            foreach ((ObjectId id, SectionCut cut) in set.Cuts)
            {
                progress.Step();
                if (Writable(tr, db, id, BimKinds.SectionCut, ref pending, ref copies) is BlockReference reference)
                {
                    renderer.UpdateCut(reference, cut);
                }
            }

            foreach ((ObjectId id, SectionView view) in set.Sections)
            {
                progress.Step();
                if (Writable(tr, db, id, BimKinds.Section, ref pending, ref copies) is BlockReference reference)
                {
                    renderer.UpdateSection(reference, view);
                }
            }

            // Dim + tag tự động (R6b): theo tường hiện tại, bám lưới.
            foreach ((ObjectId id, AnnotationSet annotation) in set.DimSets)
            {
                progress.Step();
                renderer.UpdateAnnotation((BlockReference)tr.GetObject(id, OpenMode.ForWrite), annotation, dims: true);
            }

            renderer.SyncFollowingDimRegions(); // V8a: bộ dim quét chọn đang Đồng bộ theo lại tường / cửa (chỉ ghi khi có dim đổi; dim sửa tay giữ)

            foreach ((ObjectId id, AnnotationSet annotation) in set.TagSets)
            {
                progress.Step();
                renderer.UpdateAnnotation((BlockReference)tr.GetObject(id, OpenMode.ForWrite), annotation, dims: false);
            }

            // Trích đoạn sau cùng: nét chép lại từ mặt bằng (đã cập nhật ở trên).
            foreach ((ObjectId id, CalloutBoundary callout) in set.Callouts)
            {
                progress.Step();
                if (Writable(tr, db, id, BimKinds.Callout, ref pending, ref copies) is BlockReference reference)
                {
                    renderer.UpdateCallout(reference, callout);
                }
            }

            foreach ((ObjectId id, DetailView view) in set.Details)
            {
                progress.Step();
                if (Writable(tr, db, id, BimKinds.Detail, ref pending, ref copies) is BlockReference reference)
                {
                    renderer.UpdateDetail(reference, view);
                }
            }

            if (pending > 0)
            {
                warnings.Add($"{pending} ký hiệu / tên bản vẽ / khung có sửa chưa quét (file đối tác?) — giữ nguyên; tab Đối tác › Quét file đang mở rồi áp.");
            }

            if (copies > 0)
            {
                warnings.Add($"{copies} bản COPY tên bản vẽ / đường cắt / khung mặt cắt / trích đoạn chưa đồng bộ — giữ nguyên, không vẽ lại (xóa bản sao; mặt cắt / trích đoạn mới tạo bằng tool).");
            }

            // Bản vẽ theo kịch bản (R5a): chép lại từ mặt bằng tầng theo bộ kịch bản hiện tại.
            if (set.Scenarios.Count > 0)
            {
                List<ViewTemplate> templates = ViewTemplateStore.Read(tr, db, out _);
                foreach ((ObjectId id, ScenarioView view) in set.Scenarios)
                {
                    progress.Step();
                    renderer.UpdateScenario((BlockReference)tr.GetObject(id, OpenMode.ForWrite), view, ScenarioRules.Find(templates, view.TemplateId));
                }
            }

            // Bộ triển khai phòng (TK2): chép lại mặt bằng (đã cập nhật ở trên) + cắt lại mặt đứng từ mô hình hiện tại.
            renderer.CacheModel(); // mọi bộ dùng chung một lần đọc mô hình (16/12, B2)
            foreach ((ObjectId id, RoomDeploy deploy) in set.RoomDeploys)
            {
                progress.Step();
                renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(id, OpenMode.ForWrite), deploy);
            }
            renderer.EndCacheModel();

            // Mô hình 3D (R5c): dựng lại từ mô hình hiện tại.
            foreach ((ObjectId id, Model3dView view) in set.Models)
            {
                progress.Step();
                renderer.UpdateModel3d((BlockReference)tr.GetObject(id, OpenMode.ForWrite), view);
            }

            // Sau cùng (kể cả bản chép trong khung nhìn đã vẽ lại): block ký hiệu / khung không còn ai dùng → dọn.
            ToolBlocks.PurgeOrphans(tr, db, SymbolObjects.LevelMarkPrefix, SymbolObjects.PlanTitlePrefix, SymbolObjects.SectionCutPrefix,
                SymbolObjects.SectionPrefix, SymbolObjects.CalloutPrefix, SymbolObjects.DetailPrefix, GridObjects.BlockPrefix, GridAxisObjects.BlockPrefix, RoomDeployStorage.BlockPrefix);
            GroupBlockSpaces.RefreshAll(tr, db); // block nhóm có nội dung vừa vẽ lại (ADR-0022)
            ViewRenderer.PurgeUnusedSections(tr, db); // block mặt cắt phòng không còn bản chèn (B5)
            SectionMatchNotice.Show(renderer.SectionMismatches, warnings);
            DimStyles.PurgeLegacy(tr, db); // dim đã chuyển sang kiểu mẫu M-Dim_1.<tỷ lệ> (11/11) → kiểu cũ TPA_DIM_ / TPA_TK_DIM_ hết dùng thì xóa
            foreach (string warning in renderer.Warnings.Distinct())
            {
                warnings.Add(warning);
            }

            return (set.Plans.Count + set.Details.Count + set.Sections.Count + set.Scenarios.Count + set.Models.Count + set.RoomDeploys.Count, set.Marks.Count);
        }
    }
}
