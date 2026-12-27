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
    /// Vẽ khung nhìn: tên bản vẽ, ký hiệu cos, mặt cắt, trích đoạn, chú thích, bộ triển khai (mỗi loại một file partial). Gọi trong transaction của lệnh.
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

        /// <summary>Tỷ lệ trong Cài đặt: hình không có tỷ lệ riêng vẽ theo số này.</summary>
        public double DefaultScale => LevelScales.Default(_base);

        public List<string> Warnings { get; } = new List<string>();

        /// <summary>Cao chữ riêng trong lúc vẽ một khung có tỷ lệ riêng (bộ triển khai phòng — TK2); null = theo tỷ lệ bản vẽ.</summary>
        private double? _textHeightOverride;

        private double TextHeight => _textHeightOverride ?? SettingsRules.TextHeight(_settings);

        /// <summary>Tên bản vẽ dưới khung (mặt bằng / mặt cắt / trích đoạn): nét gạch chân đôi + thuộc tính TEN_BAN_VE / TY_LE (căn giữa).</summary>
        private Dictionary<string, string> AddTitle(BlockTableRecord block, PlanTitleLayout layout, ObjectId text)
        {
            AddAttribute(block, SymbolAttributeTags.Title, "Tên bản vẽ", layout.TitleCenter, layout.TitleHeight, text, centered: true);
            using (As("gach"))
            {
                Add(block, EntityFactory.CreateLine(layout.Underline), text);
                Add(block, EntityFactory.CreateLine(layout.SecondLine), text);
            }

            AddAttribute(block, SymbolAttributeTags.Scale, "Tỷ lệ (vd. TL 1:100)", layout.ScaleCenter, layout.ScaleHeight, text, centered: true);
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [SymbolAttributeTags.Title] = layout.Title,
                [SymbolAttributeTags.Scale] = layout.ScaleText,
            };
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
            attribute.SetByLayer(); // không lấy màu người dùng đang để ở CECOLOR
            if (centered)
            {
                attribute.AdjustAlignment(_db);
            }

            _parts?.Add((attribute, FrameShapes.TextRole(tag)));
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
            _parts?.Add((entity, _role));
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
            _parts?.Add((bubble, _role));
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

            // Gốc của mặt bằng = gốc lưới của nó: tên bản vẽ người dùng dời đi đâu cũng được. Mặt bằng không còn lưới → theo tên như trước.
            PlanView view = ViewStorage.PlanViews.Unwrap(envelope!);
            PlacedGrid? grid = view.GridHandle != 0 && reference.Database.TryGetObjectId(new Handle(view.GridHandle), out ObjectId gridId) && !gridId.IsErased
                ? GridReader.TryRead(tr, tr.GetObject(gridId, OpenMode.ForRead)) : null;
            view.OriginX = grid?.OriginX ?? reference.Position.X;
            view.OriginY = grid?.OriginY ?? reference.Position.Y;
            view.Angle = grid?.Angle ?? reference.Rotation;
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

        /// <summary>
        /// Bản chèn trong Model có thể là đường cắt, khung mặt cắt, vùng trích, trích đoạn: khối tool vẽ (kể cả người dùng đã đổi tên hoặc biến thành khối động), khối ký hiệu của công ty,
        /// khối ẩn danh của bản vẽ cũ. Đi theo bảng khối, không quét cả bản vẽ (người dùng 16/12); người gọi đọc dữ liệu để biết chắc.
        /// </summary>
        public static List<ObjectId> FrameIds(Transaction tr, Database db, SectionCutBlockMap company)
        {
            ObjectId companyId = company.Enabled ? ToolBlocks.Find(tr, db, company.BlockName) : ObjectId.Null;
            return Inserts(tr, db, record => record.ObjectId == companyId
                || (record.IsAnonymous ? record.Name.StartsWith("*U", StringComparison.OrdinalIgnoreCase) : ViewRenderer.IsFrameBlock(record))).Select(r => r.ObjectId).ToList();
        }

        /// <summary>Tên bản vẽ của các khung mặt bằng tầng cũ (<c>tpa.planview</c>).</summary>
        public static List<PlanView> PlanTitles(Transaction tr, Database db) =>
            Inserts(tr, db, ViewRenderer.IsPlanTitle).Select(r => TryReadPlan(tr, r)).Where(v => v != null).Select(v => v!).ToList();

        /// <summary>Bản chèn trong Model, có dữ liệu, của các khối <paramref name="which"/> nhận: đi từ bảng khối nên không phải mở từng nét của bản vẽ (người dùng 16/12: quét cả bản vẽ thì lag).</summary>
        private static IEnumerable<BlockReference> Inserts(Transaction tr, Database db, Func<BlockTableRecord, bool> which)
        {
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            ObjectId modelId = table[BlockTableRecord.ModelSpace];
            foreach (ObjectId recordId in table)
            {
                if (recordId.IsErased || !(tr.GetObject(recordId, OpenMode.ForRead) is BlockTableRecord record) || record.IsLayout || record.IsFromExternalReference || record.IsDependent
                    || !which(record))
                {
                    continue;
                }

                foreach (ObjectId id in record.GetBlockReferenceIds(true, false))
                {
                    if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference && reference.OwnerId == modelId && !reference.ExtensionDictionary.IsNull)
                    {
                        yield return reference;
                    }
                }
            }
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
        /// Khung hình vẽ lại riêng được không (đổi tỷ lệ khung tên, đổi mẫu ký hiệu cos): bản COPY chưa có mã riêng, hoặc có chữ sửa chưa quét → không. Trả bản chèn mở để ghi, hoặc null.
        /// </summary>
        internal static BlockReference? WritableFrame(Transaction tr, Database db, ObjectId id, string kind)
        {
            var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
            return ToolBlocks.IsCopy(tr, db, reference, o => ViewFrameSync.KindOf(tr, o) == kind) || HasPendingText(tr, reference) ? null : reference;
        }

        /// <summary>Tham số động (block công ty — I8d) đối tác kéo mà chưa quét: ⟳ đặt lại tham số theo dữ liệu sẽ ghi đè.</summary>
        public static bool HasPendingDynamic(Transaction tr, BlockReference reference) =>
            Fingerprints.Read(tr, reference) is BimFingerprint stamped && stamped.Handle == reference.Handle.Value
            && ToolBlocks.DynamicChanges(stamped, Fingerprints.Capture(tr, reference, stamped.BimId, stamped.Kind)).Count > 0;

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
                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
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

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (ToolBlocks.HasPendingEdits(tr, reference))
                {
                    pending++;
                    continue;
                }

                renderer.UpdateMark(reference, mark);
            }

            // Đường cắt, vùng trích và hình của chúng. Lưới, tường vừa kéo cùng lượt mà tường chưa đọc xong (số cũ) → để lượt cuối vẽ (ViewFrameSync). Chữ đối tác sửa chưa quét → giữ nguyên.
            ViewFollowBook book = ViewFrameSync.Notes(db);
            ViewFrameSet? frames = null;
            if (EditSync.IsBehind(db))
            {
                book.All = set.Cuts.Count + set.Sections.Count + set.Callouts.Count + set.Details.Count > 0;
            }
            else
            {
                frames = new ViewFrameSet(tr, db, renderer, set.Cuts.Select(c => c.Id).Concat(set.Sections.Select(s => s.Id)).Concat(set.Callouts.Select(c => c.Id))
                    .Concat(set.Details.Select(d => d.Id)), warnings);
                frames.Settle(book.Handles, all: true);
                frames.DrawSections(progress.Step);
                pending += frames.Held;
            }

            // Dim + tag tự động (R6b): theo tường hiện tại, bám lưới.
            foreach ((ObjectId id, AnnotationSet annotation) in renderer.OwnSets(set.DimSets))
            {
                progress.Step();
                renderer.UpdateAnnotation((BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true), annotation, dims: true);
            }

            renderer.SyncFollowingDimRegions(); // V8a: bộ dim quét chọn đang Đồng bộ theo lại tường / cửa (chỉ ghi khi có dim đổi; dim sửa tay giữ)

            // Vừa kéo cả trục, tường và tag thì lệnh của trục chạy trước lệnh của tường: tường còn là số cũ, tag trông như bị dời riêng → để lượt ⟳ sau.
            foreach ((ObjectId id, AnnotationSet annotation) in EditSync.IsBehind(db) ? new List<(ObjectId Id, AnnotationSet Set)>() : renderer.OwnSets(set.TagSets))
            {
                progress.Step();
                renderer.UpdateAnnotation((BlockReference)tr.GetObject(id, OpenMode.ForRead), annotation, dims: false);
            }

            // Trích đoạn sau cùng: nét chép lại từ mặt bằng (đã cập nhật ở trên).
            frames?.DrawDetails(progress.Step);

            if (pending > 0)
            {
                warnings.Add($"{pending} ký hiệu / tên bản vẽ / khung có sửa chưa quét (file đối tác?) — giữ nguyên; tab Đối tác › Quét file đang mở rồi áp.");
            }

            if (copies > 0)
            {
                warnings.Add($"{copies} bản COPY tên bản vẽ chưa đồng bộ, giữ nguyên, không vẽ lại.");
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
