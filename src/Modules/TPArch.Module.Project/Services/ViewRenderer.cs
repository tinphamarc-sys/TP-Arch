using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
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
        private readonly ProjectSettings _settings;
        private readonly ProjectModel _project;

        public ViewRenderer(Transaction tr, Database db, ProjectSettings settings, ProjectModel project)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _project = project ?? throw new ArgumentNullException(nameof(project));
        }

        public List<string> Warnings { get; } = new List<string>();

        private double TextHeight => SettingsRules.TextHeight(_settings);

        // ---------- Khung mặt bằng ----------

        public ObjectId CreatePlanView(PlanView view)
        {
            BlockTableRecord block = NewBlock();
            FillPlan(block, view);
            var reference = new BlockReference(new Point3d(view.OriginX, view.OriginY, 0), block.ObjectId) { Rotation = view.Angle };
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            EnvelopeStore.Write(_tr, reference, ViewStorage.PlanViews.Wrap(view));
            return id;
        }

        /// <summary>Vẽ lại khung: bám block lưới (nếu còn), tên / tỷ lệ theo khung công trình hiện tại.</summary>
        public void UpdatePlanView(BlockReference reference, PlanView view)
        {
            if (view.GridHandle != 0 && _db.TryGetObjectId(new Handle(view.GridHandle), out ObjectId gridId) && !gridId.IsErased
                && GridReader.TryRead(_tr, _tr.GetObject(gridId, OpenMode.ForRead)) is AxisGrid placed)
            {
                view.OriginX = placed.OriginX;
                view.OriginY = placed.OriginY;
                view.Angle = placed.Angle;
            }

            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForWrite);
            Clear(block);
            FillPlan(block, view);
            reference.Position = new Point3d(view.OriginX, view.OriginY, 0);
            reference.Rotation = view.Angle;
            reference.ScaleFactors = new Scale3d(1);
            EnvelopeStore.Write(_tr, reference, ViewStorage.PlanViews.Wrap(view));
            reference.RecordGraphicsModified(true);
        }

        private void FillPlan(BlockTableRecord block, PlanView view)
        {
            double scale = view.Scale > 0 ? view.Scale : _settings.DrawingScale;
            PlanTitleLayout layout = ViewRules.PlanTitleLayout(
                _project.Grid, GridRenderer.BubbleRadius(_settings), TextHeight, ViewRules.PlanTitle(_project, view), ViewRules.ScaleText(scale),
                BottomDimReserve(view.GridHandle)); // dim tự động lòi khỏi bóng trục phía dưới → tên bản vẽ xuống dưới dim
            ObjectId text = Layer(LayerIds.Text);
            AddText(block, layout.Title, layout.TitleCenter, layout.TitleHeight, text, centered: true);
            Add(block, EntityFactory.CreateLine(layout.Underline), text);
            Add(block, EntityFactory.CreateLine(new Segment2(
                layout.Underline.Start - new Vector2(0, layout.TitleHeight * 0.12), layout.Underline.End - new Vector2(0, layout.TitleHeight * 0.12))), text);
            if (layout.ScaleText.Length > 0)
            {
                AddText(block, layout.ScaleText, layout.ScaleCenter, layout.ScaleHeight, text, centered: true);
            }
        }

        // ---------- Ký hiệu cos ----------

        public ObjectId CreateMark(LevelMark mark, Point3d position, double rotation)
        {
            BlockTableRecord block = NewBlock();
            FillMark(block, mark);
            var reference = new BlockReference(position, block.ObjectId) { Rotation = rotation };
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            EnvelopeStore.Write(_tr, reference, ViewStorage.LevelMarks.Wrap(mark));
            return id;
        }

        public void UpdateMark(BlockReference reference, LevelMark mark)
        {
            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForWrite);
            Clear(block);
            FillMark(block, mark);
            reference.RecordGraphicsModified(true);
        }

        private void FillMark(BlockTableRecord block, LevelMark mark)
        {
            string? cos = ViewRules.MarkText(_project, mark);
            if (cos is null)
            {
                Warnings.Add("Có ký hiệu cos của tầng đã xóa — ghi \"?\" (xóa hoặc đặt lại ký hiệu đó).");
                cos = "?";
            }

            string levelName = _project.Levels.FirstOrDefault(l => l.Id == mark.LevelId)?.Name ?? string.Empty;
            AddMarkSymbol(block, Vector2.Zero, cos, levelName, Layer(LayerIds.Text));
        }

        /// <summary>Ký hiệu cos (mẫu tool hoặc block tự vẽ của công trình) với mũi tại <paramref name="at"/> (toạ độ block).</summary>
        private void AddMarkSymbol(BlockTableRecord block, Vector2 at, string cos, string levelName, ObjectId layer)
        {
            if (!string.IsNullOrEmpty(_project.LevelMarkerBlock) && TryAddCustomMark(block, at, cos, levelName, layer))
            {
                return;
            }

            LevelMarkShape shape = ViewRules.DefaultMark(cos, TextHeight);
            Vector2 a = shape.Triangle[0] + at;
            Vector2 b = shape.Triangle[1] + at;
            Vector2 c = shape.Triangle[2] + at;
            Add(block, new Solid(a.ToPoint3d(), b.ToPoint3d(), c.ToPoint3d(), c.ToPoint3d()), layer);
            foreach (Segment2 line in shape.Lines)
            {
                Add(block, EntityFactory.CreateLine(new Segment2(line.Start + at, line.End + at)), layer);
            }

            AddText(block, shape.Text, shape.TextPosition + at, shape.TextHeight, layer, centered: false);
        }

        /// <summary>Ký hiệu tự vẽ: chèn block thư viện; thuộc tính COS / TEN (nếu có) điền chữ, không có thì đặt chữ cos phía trên.</summary>
        private bool TryAddCustomMark(BlockTableRecord block, Vector2 at, string cos, string levelName, ObjectId layer)
        {
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            if (!table.Has(_project.LevelMarkerBlock))
            {
                Warnings.Add($"Không thấy block ký hiệu cos \"{_project.LevelMarkerBlock}\" — dùng mẫu của tool.");
                return false;
            }

            ObjectId symbolId = table[_project.LevelMarkerBlock];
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
                _tr.GetObject(id, OpenMode.ForWrite).Erase();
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
        }

        private ObjectId Layer(string id)
        {
            LayerDefinition definition = _settings.GetLayer(id);
            return SymbolTables.EnsureLayer(_tr, _db, definition.Layer, definition.Color);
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
            }

            return set;
        }

        /// <summary>Đối tượng khung của TP-Arch (lưới, khung tên, trích đoạn, khung vùng trích) — không chép vào trích đoạn.</summary>
        public static bool IsFrameObject(DataEnvelope? envelope) =>
            envelope != null && (ViewStorage.IsPlanView(envelope) || DetailStorage.IsDetail(envelope)
                || DetailStorage.IsCallout(envelope) || SectionStorage.IsSection(envelope) || SectionStorage.IsCut(envelope)
                || ScenarioStorage.IsView(envelope) || TPArch.Core.Grids.GridStorage.IsGrid(envelope)
                || ViewCategories.ForDataType(envelope.Type) == string.Empty);

        /// <summary>Tầng của khung mặt bằng chứa điểm <paramref name="point"/> (toàn cục); null nếu điểm nằm ngoài mọi khung.</summary>
        public static string? LevelAt(Transaction tr, Database db, ProjectModel project, ProjectSettings settings, Vector2 point)
        {
            double radius = GridRenderer.BubbleRadius(settings);
            foreach (var entry in All(tr, db).Plans)
            {
                PlanView view = entry.View;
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
    }

    /// <summary>Cập nhật mọi khung mặt bằng + ký hiệu cos theo khung công trình (sau Lưu tầng / lưới / ký hiệu, nút Cập nhật).</summary>
    internal static class ViewUpdater
    {
        /// <summary>Nạp block ký hiệu cos tự vẽ + block ký hiệu tag công ty (tags-v2 T3) vào bản vẽ nếu cần. Gọi NGOÀI transaction.</summary>
        public static void Prepare(Database db, ProjectModel project, ICollection<string> warnings)
        {
            if (!string.IsNullOrEmpty(project.LevelMarkerBlock))
            {
                SymbolBlocks.Ensure(db, project.LevelMarkerBlock, ProjectRuntime.MarkLibrary.BlockFile(project.LevelMarkerBlock), warnings);
            }

            TagSymbolSettings? tags = ProjectRuntime.Settings?.GetCurrent()?.TagSymbols;
            foreach (string kind in TagKinds.All)
            {
                TagSymbol? symbol = tags?.For(kind);
                if (symbol != null && symbol.UsesBlock)
                {
                    SymbolBlocks.Ensure(db, symbol.Block, ProjectRuntime.MarkLibrary.BlockFile(symbol.Block), warnings);
                }
            }
        }

        public static (int Plans, int Marks) UpdateAll(Transaction tr, Database db, ProjectModel project, ProjectSettings settings, ICollection<string> warnings)
        {
            var renderer = new ViewRenderer(tr, db, settings, project);
            ViewSet set = ViewReader.All(tr, db);
            foreach ((ObjectId id, PlanView view) in set.Plans)
            {
                renderer.UpdatePlanView((BlockReference)tr.GetObject(id, OpenMode.ForWrite), view);
            }

            foreach ((ObjectId id, LevelMark mark) in set.Marks)
            {
                renderer.UpdateMark((BlockReference)tr.GetObject(id, OpenMode.ForWrite), mark);
            }

            foreach ((ObjectId id, SectionCut cut) in set.Cuts)
            {
                renderer.UpdateCut((BlockReference)tr.GetObject(id, OpenMode.ForWrite), cut);
            }

            foreach ((ObjectId id, SectionView view) in set.Sections)
            {
                renderer.UpdateSection((BlockReference)tr.GetObject(id, OpenMode.ForWrite), view);
            }

            // Dim + tag tự động (R6b): theo tường hiện tại, bám lưới.
            foreach ((ObjectId id, AnnotationSet annotation) in set.DimSets)
            {
                renderer.UpdateAnnotation((BlockReference)tr.GetObject(id, OpenMode.ForWrite), annotation, dims: true);
            }

            foreach ((ObjectId id, AnnotationSet annotation) in set.TagSets)
            {
                renderer.UpdateAnnotation((BlockReference)tr.GetObject(id, OpenMode.ForWrite), annotation, dims: false);
            }

            // Trích đoạn sau cùng: nét chép lại từ mặt bằng (đã cập nhật ở trên).
            foreach ((ObjectId id, CalloutBoundary callout) in set.Callouts)
            {
                renderer.UpdateCallout((BlockReference)tr.GetObject(id, OpenMode.ForWrite), callout);
            }

            foreach ((ObjectId id, DetailView view) in set.Details)
            {
                renderer.UpdateDetail((BlockReference)tr.GetObject(id, OpenMode.ForWrite), view);
            }

            // Bản vẽ theo kịch bản (R5a): chép lại từ mặt bằng tầng theo bộ kịch bản hiện tại.
            if (set.Scenarios.Count > 0)
            {
                List<ViewTemplate> templates = ViewTemplateStore.Read(tr, db, out _);
                foreach ((ObjectId id, ScenarioView view) in set.Scenarios)
                {
                    renderer.UpdateScenario((BlockReference)tr.GetObject(id, OpenMode.ForWrite), view, ScenarioRules.Find(templates, view.TemplateId));
                }
            }

            // Mô hình 3D (R5c): dựng lại từ mô hình hiện tại.
            foreach ((ObjectId id, Model3dView view) in set.Models)
            {
                renderer.UpdateModel3d((BlockReference)tr.GetObject(id, OpenMode.ForWrite), view);
            }

            foreach (string warning in renderer.Warnings.Distinct())
            {
                warnings.Add(warning);
            }

            return (set.Plans.Count + set.Details.Count + set.Sections.Count + set.Scenarios.Count + set.Models.Count, set.Marks.Count);
        }
    }
}
