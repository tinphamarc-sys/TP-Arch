using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Bim3d;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mặt cắt (P2c-5) / mặt đứng (R5b): đường cắt / đường nhìn trên mặt bằng + khung đứng (vạch cos tầng, trục, dim, tên). Cập nhật
    /// đọc lại đường cắt (người dùng MOVE / ROTATE / kéo dài bằng SCALE) và tầng / lưới hiện tại. R5b: tường / cột / dầm / sàn của MỌI
    /// tầng (đường cắt quy về toạ độ lưới, áp lên mặt bằng từng tầng) — phần bị cắt tô đặc + nét đậm, phần phía sau nét mảnh đã che
    /// khuất (Core <see cref="SectionCutter"/>, spec docs/specs/project/sections.md).
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        // ---------- Đường cắt trên mặt bằng ----------

        private const string CutComment = "TP-Arch: đường cắt (thuộc tính TEN_MAT_CAT / TEN_MAT_CAT_2 — dữ liệu BIM trên block reference)";
        private const string SectionComment = "TP-Arch: khung mặt cắt / mặt đứng (thuộc tính TEN_BAN_VE / TY_LE — dữ liệu BIM trên block reference)";

        /// <summary>Đường cắt: gốc = điểm đầu, góc = phương đầu → cuối. Block <c>TPA_DUONG_CAT_…</c>, ký hiệu hai đầu là thuộc tính (ADR-0011 I7b).</summary>
        public ObjectId CreateCut(SectionCut cut, Vector2 start, double angle) => CreateCut(cut, start, angle, new Scale3d(1), ObjectId.Null);

        /// <param name="signs">Dấu tỷ lệ (MIRROR) giữ lại khi đổi kiểu ký hiệu.</param>
        /// <param name="ownerId">Không gian chứa (null = không gian hiện tại).</param>
        private ObjectId CreateCut(SectionCut cut, Vector2 start, double angle, Scale3d signs, ObjectId ownerId)
        {
            if (CustomCutBlock() is ObjectId customId)
            {
                return CreateCustomCut(cut, start, angle, customId, signs, ownerId); // I8d: block động ký hiệu mặt cắt của công ty
            }

            ObjectId blockId = ToolBlocks.Create(_tr, _db, SymbolObjects.BlockName(SymbolObjects.SectionCutPrefix, cut.SectionId), CutComment);
            Dictionary<string, string> values = FillCut((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), cut);
            var reference = new BlockReference(start.ToPoint3d(), blockId) { Rotation = angle, ScaleFactors = signs };
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            ObjectId id = AppendCut(reference, ownerId);
            reference.SetByLayer();
            ToolBlocks.SetAttributes(_tr, reference, values);
            EnvelopeStore.Write(_tr, reference, SectionStorage.Cuts.Wrap(cut));
            Fingerprints.Stamp(_tr, reference, SymbolObjects.CutBimId(cut.SectionId), BimKinds.SectionCut);
            return id;
        }

        /// <summary>
        /// Vẽ lại đường cắt tại chỗ (giữ vị trí / góc / lật người dùng đặt), ghi dữ liệu + vân tay mới. Đổi kiểu ký hiệu (tool ↔ block công ty, block công
        /// ty khác) → chèn reference MỚI cùng tư thế rồi xóa cái cũ (gán block khác lên block động giữ dữ liệu biểu diễn cũ). Trả id đường cắt sau cùng.
        /// </summary>
        public ObjectId UpdateCut(BlockReference reference, SectionCut cut)
        {
            ObjectId? customId = CustomCutBlock();
            bool inPlace = customId is ObjectId wanted
                ? reference.IsDynamicBlock && reference.DynamicBlockTableRecord == wanted
                : IsToolCutBlock(reference);
            if (!inPlace)
            {
                return ReplaceCut(reference, cut);
            }

            if (customId is ObjectId company)
            {
                UpdateCustomCut(reference, cut, company);
                return reference.ObjectId;
            }

            ObjectId blockId = ToolBlocks.Prepare(_tr, _db, reference, SymbolObjects.BlockName(SymbolObjects.SectionCutPrefix, cut.SectionId),
                SymbolObjects.SectionCutPrefix, CutComment, ignoreNestedCopies: true);
            Dictionary<string, string> values = FillCut((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), cut);
            ToolBlocks.SetAttributes(_tr, reference, values);
            EnvelopeStore.Write(_tr, reference, SectionStorage.Cuts.Wrap(cut));
            Fingerprints.Stamp(_tr, reference, SymbolObjects.CutBimId(cut.SectionId), BimKinds.SectionCut);
            reference.RecordGraphicsModified(true);
            return reference.ObjectId;
        }

        /// <summary>Đường cắt đang dùng block của tool (<c>TPA_DUONG_CAT_…</c> hoặc block ẩn danh của bản vẽ cũ — không phải block động).</summary>
        private bool IsToolCutBlock(BlockReference reference)
        {
            if (reference.IsDynamicBlock)
            {
                return false;
            }

            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            return block.IsAnonymous || block.Name.StartsWith(SymbolObjects.SectionCutPrefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Đổi kiểu ký hiệu: chiều dài thật + phía nhìn (khung block) → reference mới cùng vị trí / góc / dấu tỷ lệ / layer / không gian.</summary>
        private ObjectId ReplaceCut(BlockReference reference, SectionCut cut)
        {
            double scaleX = Math.Abs(reference.ScaleFactors.X);
            ReadCustomCut(reference, cut); // block công ty đang ánh xạ → dài / lật theo tham số (đường cắt tool: giữ dữ liệu)
            cut.Length *= scaleX;
            var start = new Vector2(reference.Position.X, reference.Position.Y);
            double angle = reference.Rotation;
            var signs = new Scale3d(reference.ScaleFactors.X < 0 ? -1 : 1, reference.ScaleFactors.Y < 0 ? -1 : 1, 1);
            ObjectId owner = reference.OwnerId;
            ObjectId layer = reference.LayerId;
            ObjectId oldBlock = reference.IsDynamicBlock ? ObjectId.Null : reference.BlockTableRecord;
            reference.Erase();
            ObjectId id = CreateCut(cut, start, angle, signs, owner);
            ((BlockReference)_tr.GetObject(id, OpenMode.ForWrite, false, true)).LayerId = layer;
            ToolBlocks.PurgeUnused(_tr, oldBlock, SymbolObjects.SectionCutPrefix);
            return id;
        }

        private ObjectId AppendCut(BlockReference reference, ObjectId ownerId) =>
            ownerId.IsNull
                ? _tr.AppendToCurrentSpace(_db, reference)
                : _tr.AppendTo((BlockTableRecord)_tr.GetObject(ownerId, OpenMode.ForWrite), reference);

        /// <summary>Nét mảnh suốt chiều dài + 2 đoạn đậm ở đầu + mũi tên chỉ phía nhìn + ký hiệu (thuộc tính) ở hai đầu.</summary>
        private Dictionary<string, string> FillCut(BlockTableRecord block, SectionCut cut)
        {
            ObjectId layer = Layer(LayerIds.Text);
            double t = TextHeight;
            double length = cut.Length;
            double side = cut.LookLeft ? 1 : -1;
            Add(block, EntityFactory.CreateLine(new Segment2(Vector2.Zero, new Vector2(length, 0))), layer);

            // Mặt đứng: chỉ đường nhìn mảnh + mũi tên (không có nét cắt đậm).
            var ends = SectionKinds.IsElevation(cut.Kind) ? Array.Empty<(Vector2, Vector2)>() : new[]
            {
                (Vector2.Zero, new Vector2(Math.Min(t * 3, length / 3), 0)),
                (new Vector2(length - Math.Min(t * 3, length / 3), 0), new Vector2(length, 0)),
            };
            foreach ((Vector2 a, Vector2 b) in ends)
            {
                var thick = EntityFactory.CreatePolyline(new[] { a, b }, false);
                thick.ConstantWidth = t * 0.5;
                Add(block, thick, layer);
            }

            foreach ((double x, string tag) in new[] { (0.0, ViewSymbolAttributeTags.CutName), (length, ViewSymbolAttributeTags.CutNameEnd) })
            {
                var tip = new Vector2(x, side * t * 3);
                Add(block, EntityFactory.CreateLine(new Segment2(new Vector2(x, 0), tip)), layer);
                var head1 = tip - new Vector2(t * 0.35, side * t * 0.9);
                var head2 = tip + new Vector2(t * 0.35, -side * t * 0.9);
                Add(block, new Solid(tip.ToPoint3d(), head1.ToPoint3d(), head2.ToPoint3d(), head2.ToPoint3d()), layer);
                AddAttribute(block, tag, tag == ViewSymbolAttributeTags.CutName ? "Ký hiệu mặt cắt (đầu)" : "Ký hiệu mặt cắt (cuối)", new Vector2(x, side * t * 4.6), t * 1.5, layer,
                    centered: true);
            }

            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [ViewSymbolAttributeTags.CutName] = cut.Name ?? string.Empty,
                [ViewSymbolAttributeTags.CutNameEnd] = cut.Name ?? string.Empty,
            };
        }

        // ---------- Khung mặt cắt ----------

        public ObjectId CreateSection(SectionView view, Point3d position)
        {
            ObjectId blockId = ToolBlocks.Create(_tr, _db, SymbolObjects.BlockName(SymbolObjects.SectionPrefix, view.Id), SectionComment);
            Dictionary<string, string> values = FillSection((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), view);
            var reference = new BlockReference(position, blockId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            ToolBlocks.SetAttributes(_tr, reference, values);
            EnvelopeStore.Write(_tr, reference, SectionStorage.Sections.Wrap(view));
            Fingerprints.Stamp(_tr, reference, view.Id, BimKinds.Section);
            return id;
        }

        public void UpdateSection(BlockReference reference, SectionView view)
        {
            if (FindCut(view) is BlockReference cutRef)
            {
                SectionCut cut = SectionStorage.Cuts.Unwrap(EnvelopeStore.Read(_tr, cutRef)!);
                view.CutHandle = cutRef.Handle.Value; // MIRROR xóa gốc / cắt + dán → handle mới
                (double length, bool lookLeft) = CutGeometry(cutRef, cut); // block công ty (I8d): theo tham số dài / lật
                var start = new Vector2(cutRef.Position.X, cutRef.Position.Y);
                Vector3d dir = Vector3d.XAxis.TransformBy(cutRef.BlockTransform).GetNormal();
                view.StartX = start.X;
                view.StartY = start.Y;
                view.EndX = start.X + (dir.X * length);
                view.EndY = start.Y + (dir.Y * length);
                view.LookLeft = lookLeft;
                view.Name = !string.IsNullOrEmpty(cut.Name) ? cut.Name : view.Name;
            }

            ObjectId blockId = ToolBlocks.Prepare(_tr, _db, reference, SymbolObjects.BlockName(SymbolObjects.SectionPrefix, view.Id),
                SymbolObjects.SectionPrefix, SectionComment, ignoreNestedCopies: true);
            Dictionary<string, string> values = FillSection((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), view);
            reference.Rotation = 0;
            reference.ScaleFactors = new Scale3d(1);
            ToolBlocks.SetAttributes(_tr, reference, values);
            EnvelopeStore.Write(_tr, reference, SectionStorage.Sections.Wrap(view));
            Fingerprints.Stamp(_tr, reference, view.Id, BimKinds.Section);
            reference.RecordGraphicsModified(true);
        }

        /// <summary>Tên tự đặt đang vẽ dưới khung (mặt đứng: theo trục bị cắt) — để nhận ra "gõ lại đúng tên tự đặt".</summary>
        public string SectionAutoTitle(SectionView view)
        {
            Vector2 middle = (view.Start + view.End) * 0.5;
            PlacedGrid? placed = PlacedGridAt(middle) ?? PlacedGridAt(view.Start) ?? PlacedGridAt(view.End)
                ?? (view.IsElevation ? NearestGrid(middle) : null);
            IReadOnlyList<AxisCrossing>? crossings = placed is null
                ? null
                : SectionRules.AxisCrossings(placed, view.Start, view.End, extendAxes: view.IsElevation);
            return SectionRules.AutomaticTitle(view, crossings);
        }

        /// <summary>Đường cắt của khung: theo handle đã lưu, không còn → tìm lại theo mã mặt cắt.</summary>
        private BlockReference? FindCut(SectionView view)
        {
            if (view.CutHandle != 0 && _db.TryGetObjectId(new Handle(view.CutHandle), out ObjectId cutId) && !cutId.IsErased
                && _tr.GetObject(cutId, OpenMode.ForRead) is BlockReference cutRef && SectionStorage.IsCut(EnvelopeStore.Read(_tr, cutRef)))
            {
                return cutRef;
            }

            ObjectId found = ViewReader.All(_tr, _db).Cuts.Where(c => c.Cut.SectionId == view.Id).Select(c => c.Id).FirstOrDefault();
            return found.IsNull ? null : (BlockReference)_tr.GetObject(found, OpenMode.ForRead);
        }

        /// <summary>Vẽ nội dung khung; tên bản vẽ / tỷ lệ là thuộc tính HIỆN TEN_BAN_VE / TY_LE (đối tác bấm đúp sửa được) — trả về giá trị.</summary>
        private Dictionary<string, string> FillSection(BlockTableRecord block, SectionView view)
        {
            Vector2 middle = (view.Start + view.End) * 0.5;
            PlacedGrid? placed = PlacedGridAt(middle) ?? PlacedGridAt(view.Start) ?? PlacedGridAt(view.End)
                ?? (view.IsElevation ? NearestGrid(middle) : null);
            IReadOnlyList<AxisCrossing> crossings = placed is null
                ? new List<AxisCrossing>()
                : SectionRules.AxisCrossings(placed, view.Start, view.End, extendAxes: view.IsElevation);
            if (placed is null)
            {
                Warnings.Add($"{SectionRules.Title(view)}: đường cắt không đi qua lưới trục nào — không vẽ trục / dim trục.");
            }

            if (view.ShowSolids)
            {
                DrawSolids(block, view, placed);
            }

            double scale = view.Scale > 0 ? view.Scale : _settings.DrawingScale;
            SectionLayout layout = SectionRules.Layout(view, crossings, _project.Levels, TextHeight,
                GridRenderer.BubbleRadius(_settings), ViewRules.ScaleText(scale));
            ObjectId text = Layer(LayerIds.Text);
            ObjectId axisLayer = Layer(LayerIds.WallAxis);
            ObjectId dimLayer = Layer(LayerIds.Dim);

            foreach (SectionLevelLine level in layout.Levels)
            {
                Line line = EntityFactory.CreateLine(level.Line);
                Add(block, line, level.IsZero ? text : axisLayer);
                AddMarkSymbol(block, level.MarkAt, level.Cos, level.Name, text);
                AddText(block, level.Name, level.NameAt, TextHeight, text, centered: false);
            }

            foreach (Segment2 axis in layout.Axes)
            {
                Add(block, EntityFactory.CreateLine(axis), axisLayer);
            }

            foreach ((Vector2 bubble, string name) in layout.Bubbles)
            {
                Add(block, new Circle(bubble.ToPoint3d(), Vector3d.ZAxis, layout.BubbleRadius), text);
                AddText(block, name, bubble, TextHeight, text, centered: true);
            }

            foreach (DimLine dim in layout.Dims)
            {
                AddDim(block, dim, dimLayer);
            }

            return AddTitle(block, layout.Title, text);
        }

        // ---------- Cấu kiện bị cắt / nhìn thấy (R5b) ----------

        /// <summary>
        /// Gom khối tường / cột / dầm / sàn của mọi mặt bằng tầng (mỗi cấu kiện thuộc lưới có khung bao chứa tâm của nó), quy về toạ độ
        /// lưới; đường cắt cũng quy về toạ độ lưới nguồn → một đường cắt trên mặt bằng tầng 1 cắt qua mọi tầng. Không có lưới → toạ độ thật.
        /// </summary>
        private void DrawSolids(BlockTableRecord block, SectionView view, PlacedGrid? source)
        {
            Vector2 start = view.Start;
            Vector2 end = view.End;
            List<SectionSolid> solids;
            int skipped;
            if (source != null)
            {
                start = ToLocal(start, source.Origin, source.Angle);
                end = ToLocal(end, source.Origin, source.Angle);
                solids = LocalSolids(useGrids: true, out skipped);
            }
            else
            {
                solids = LocalSolids(useGrids: false, out skipped);
            }

            if (skipped > 0)
            {
                Warnings.Add($"{SectionRules.Title(view)}: {skipped} cấu kiện nằm ngoài mọi lưới trục — không đưa vào mặt cắt.");
            }

            SectionDrawing drawing = SectionCutter.Build(start, end, view.LookLeft, solids, cut: !view.IsElevation);
            ObjectId edge = Layer(LayerIds.WallEdge);
            ObjectId fill = Layer(LayerIds.WallHatch);
            foreach (Segment2 line in drawing.Beyond)
            {
                AddWeighted(block, EntityFactory.CreateLine(line), edge, LineWeight.LineWeight018);
            }

            // Mặt đứng: ký hiệu mở cửa đi / cửa sổ nhìn thấy (chặng M8).
            foreach (SectionFace face in drawing.Faces.Where(f => f.Rect.Kind == SolidKinds.Door || f.Rect.Kind == SolidKinds.Window))
            {
                foreach (Segment2 line in InteriorElevationRules.SwingLines(face.Rect))
                {
                    AddWeighted(block, EntityFactory.CreateLine(line), edge, LineWeight.LineWeight013);
                }
            }

            // Vùng cắt: hatch theo vật liệu (chặng M7) — tường theo vật liệu tường, bê tông theo thư viện hoàn thiện, lớp trát / cánh cửa chỉ viền.
            double scale = view.Scale > 0 ? view.Scale : (_settings.DrawingScale > 0 ? _settings.DrawingScale : 50);
            List<MaterialDefinition> finishes = MaterialLibrary.Finishes(_settings);
            foreach (SectionRect rect in drawing.Cuts)
            {
                (string pattern, double hatchScale) = CutHatch(rect, finishes, scale);
                if (pattern.Length == 0)
                {
                    continue;
                }

                try
                {
                    _tr.AppendHatch(block, new[] { rect.Corners }, pattern, hatchScale, fill);
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    try
                    {
                        _tr.AppendHatch(block, new[] { rect.Corners }, "SOLID", 1, fill); // mẫu không có trong AutoCAD → tô đặc như trước
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        // Vùng quá nhỏ: bỏ tô, vẫn có viền.
                    }
                }
            }

            foreach (Segment2 line in drawing.CutOutline)
            {
                AddWeighted(block, EntityFactory.CreateLine(line), edge, LineWeight.LineWeight050);
            }

            // Mặt đứng: đường mặt đất đậm dưới chân công trình.
            if (view.IsElevation && drawing.Beyond.Count > 0)
            {
                double ground = drawing.Beyond.Min(l => Math.Min(l.Start.Y, l.End.Y));
                double x0 = drawing.Beyond.Min(l => Math.Min(l.Start.X, l.End.X)) - (TextHeight * 4);
                double x1 = drawing.Beyond.Max(l => Math.Max(l.Start.X, l.End.X)) + (TextHeight * 4);
                AddWeighted(block, EntityFactory.CreateLine(new Segment2(new Vector2(x0, ground), new Vector2(x1, ground))), edge,
                    LineWeight.LineWeight070);
            }
        }

        /// <summary>Mẫu hatch vùng cắt theo vật liệu (rỗng = không tô): tường → vật liệu tường, bê tông → thư viện hoàn thiện (tỉ lệ ở 1:50 nhân theo tỷ lệ).</summary>
        private (string Pattern, double Scale) CutHatch(SectionRect rect, List<MaterialDefinition> finishes, double drawingScale)
        {
            switch (rect.Kind)
            {
                case SolidKinds.Finish:
                case SolidKinds.Door:
                case SolidKinds.Window:
                case SolidKinds.Furniture:
                    return (string.Empty, 1);
                case SolidKinds.Wall:
                {
                    MaterialDefinition? wall = _settings.FindMaterial(rect.Material);
                    return wall != null && wall.HasHatch ? (wall.Hatch, wall.HatchScale > 0 ? wall.HatchScale : 1) : ("SOLID", 1);
                }

                default:
                {
                    MaterialDefinition? material = MaterialLibrary.Find(finishes, rect.Material.Length > 0 ? rect.Material : MaterialLibrary.ConcreteId);
                    return material != null && material.HasHatch
                        ? (material.Hatch, (material.HatchScale > 0 ? material.HatchScale : 1) * drawingScale / 50)
                        : ("SOLID", 1);
                }
            }
        }

        /// <summary>Khối đứng của mọi tường / cột / dầm / sàn cấp ngoài cùng trong Model (mỗi cấu kiện một nhóm, toạ độ thật).</summary>
        private IEnumerable<List<SectionSolid>> ReadSolids()
        {
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)_tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            var result = new List<List<SectionSolid>>();
            foreach (ObjectId id in model)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                var reference = (BlockReference)_tr.GetObject(id, OpenMode.ForRead);
                if (reference.ExtensionDictionary.IsNull || !reference.Visible)
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(_tr, reference);
                if (envelope is null)
                {
                    continue;
                }

                try
                {
                    if (TPArch.Core.Walls.WallStorage.IsWall(envelope))
                    {
                        // Lõi + lớp trát + cánh cửa / kính (chặng M7): mặt cắt thấy trát, cửa bị cắt; mặt đứng thấy cửa.
                        TPArch.Core.Walls.Wall wall = TPArch.Core.Walls.WallStorage.Serializer.Unwrap(envelope);
                        result.Add(SectionSolids.FromWall(wall).Concat(SectionSolids.FromWallFinishes(wall)).Concat(SectionSolids.FromOpenings(wall)).ToList());
                    }
                    else if (TPArch.Core.Components.ColumnStorage.IsColumn(envelope))
                    {
                        result.Add(new List<SectionSolid> { SectionSolids.FromColumn(TPArch.Core.Components.ColumnStorage.Serializer.Unwrap(envelope)) });
                    }
                    else if (TPArch.Core.Components.BeamStorage.IsBeam(envelope))
                    {
                        result.Add(new List<SectionSolid> { SectionSolids.FromBeam(TPArch.Core.Components.BeamStorage.Serializer.Unwrap(envelope)) });
                    }
                    else if (TPArch.Core.Components.SlabStorage.IsSlab(envelope))
                    {
                        result.Add(new List<SectionSolid> { SectionSolids.FromSlab(TPArch.Core.Components.SlabStorage.Serializer.Unwrap(envelope)) });
                    }
                }
                catch (System.Exception)
                {
                    // Dữ liệu hỏng / bản mới hơn: bỏ qua cấu kiện đó.
                }
            }

            return result;
        }

        /// <summary>Lưới có tâm khung bao gần điểm nhất (mặt đứng đặt ngoài lưới).</summary>
        private PlacedGrid? NearestGrid(Vector2 point)
        {
            double radius = GridRenderer.BubbleRadius(_settings);
            PlacedGrid? best = null;
            double bestDistance = double.MaxValue;
            foreach (var entry in AllGrids())
            {
                PlacedGrid grid = entry.Grid;
                (Vector2 min, Vector2 max) = ViewRules.GridBounds(grid.System, radius);
                double distance = ToWorld((min + max) / 2, grid.Origin, grid.Angle).DistanceTo(point);
                if (distance < bestDistance)
                {
                    best = grid;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private void AddWeighted(BlockTableRecord block, Entity entity, ObjectId layer, LineWeight weight)
        {
            Add(block, entity, layer);
            entity.LineWeight = weight;
        }
    }
}
