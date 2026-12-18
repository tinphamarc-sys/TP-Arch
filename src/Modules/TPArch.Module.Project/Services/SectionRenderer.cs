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
            if (cut.LocalPath.Count < 3 && CustomCutBlock() is ObjectId customId) // đường gãy (V6): luôn ký hiệu tool — block động công ty không vẽ chỗ gãy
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
            ObjectId? customId = cut.LocalPath.Count >= 3 ? null : CustomCutBlock(); // đường gãy: luôn ký hiệu tool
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
            return block.IsAnonymous || TPArch.Cad.AutoCAD.Interop.ToolBlocks.Is(block.Name, SymbolObjects.SectionCutPrefix);
        }

        /// <summary>Đổi kiểu ký hiệu: chiều dài thật + phía nhìn (khung block) → reference mới cùng vị trí / góc / dấu tỷ lệ / layer / không gian.</summary>
        private ObjectId ReplaceCut(BlockReference reference, SectionCut cut)
        {
            double scaleX = Math.Abs(reference.ScaleFactors.X);
            ReadCustomCut(reference, cut); // block công ty đang ánh xạ → dài / lật theo tham số (đường cắt tool: giữ dữ liệu)
            cut.Length *= scaleX;
            if (cut.LocalPath.Count >= 3)
            {
                cut.Path = cut.Path.Select(v => v * scaleX).ToList(); // SCALE người dùng đã làm vào đỉnh đường gãy (khối mới tỷ lệ 1)
            }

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
            List<Vector2> local = cut.LocalPath;
            if (local.Count >= 3)
            {
                return FillSteppedCut(block, cut, local, layer, t, side); // V6-2: đường cắt gãy
            }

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

        /// <summary>
        /// Đường cắt GÃY (V6-2): nét mảnh theo các đỉnh, đoạn đậm ở hai đầu và hai bên mỗi chỗ gãy (cách vẽ mặt cắt gãy chuẩn), mũi tên + ký hiệu ở hai đầu.
        /// Đỉnh cục bộ (gốc = điểm đầu, X = phương đầu) — MOVE / ROTATE / SCALE / MIRROR ký hiệu → đường cắt đi theo (<see cref="UpdateSection"/>).
        /// </summary>
        private Dictionary<string, string> FillSteppedCut(BlockTableRecord block, SectionCut cut, List<Vector2> local, ObjectId layer, double t, double side)
        {
            Add(block, EntityFactory.CreatePolyline(local, false), layer);
            if (!SectionKinds.IsElevation(cut.Kind))
            {
                for (int i = 0; i + 1 < local.Count; i++)
                {
                    Vector2 a = local[i];
                    Vector2 b = local[i + 1];
                    double mark = Math.Min(t * 3, a.DistanceTo(b) / 3);
                    Vector2 dir = (b - a).Normalized();
                    foreach ((Vector2 p, Vector2 q) in new[] { (a, a + (dir * mark)), (b - (dir * mark), b) })
                    {
                        var thick = EntityFactory.CreatePolyline(new[] { p, q }, false);
                        thick.ConstantWidth = t * 0.5;
                        Add(block, thick, layer);
                    }
                }
            }

            foreach ((Vector2 at, string tag) in new[] { (local[0], ViewSymbolAttributeTags.CutName), (local[local.Count - 1], ViewSymbolAttributeTags.CutNameEnd) })
            {
                var tip = new Vector2(at.X, at.Y + (side * t * 3));
                Add(block, EntityFactory.CreateLine(new Segment2(at, tip)), layer);
                var head1 = tip - new Vector2(t * 0.35, side * t * 0.9);
                var head2 = tip + new Vector2(t * 0.35, -side * t * 0.9);
                Add(block, new Solid(tip.ToPoint3d(), head1.ToPoint3d(), head2.ToPoint3d(), head2.ToPoint3d()), layer);
                AddAttribute(block, tag, tag == ViewSymbolAttributeTags.CutName ? "Ký hiệu mặt cắt (đầu)" : "Ký hiệu mặt cắt (cuối)",
                    new Vector2(at.X, at.Y + (side * t * 4.6)), t * 1.5, layer, centered: true);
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
                List<Vector2> local = cut.LocalPath;
                if (local.Count >= 3)
                {
                    // Đường gãy: đỉnh cục bộ qua đúng biến đổi của ký hiệu (dời / xoay / phóng / lật).
                    Matrix3d transform = cutRef.BlockTransform;
                    view.SetPath(local.Select(p =>
                    {
                        Point3d w = new Point3d(p.X, p.Y, 0).TransformBy(transform);
                        return new Vector2(w.X, w.Y);
                    }).ToList());
                }
                else if (view.Path.Count > 0)
                {
                    view.Path = new List<double>();
                }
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

        /// <summary>
        /// Vẽ nội dung khung; tên bản vẽ / tỷ lệ là thuộc tính HIỆN TEN_BAN_VE / TY_LE (đối tác bấm đúp sửa được) — trả về giá trị. B6c3b: chữ, dim, bóng trục, ký hiệu cos
        /// vẽ theo tỷ lệ của mặt cắt (<see cref="SectionRules.ScaleOf"/>: riêng → Cài đặt); cấu kiện giữ kích thước thật.
        /// </summary>
        private Dictionary<string, string> FillSection(BlockTableRecord block, SectionView view)
        {
            using (AtScale(SectionRules.ScaleOf(view, LevelScales.Default(_base))))
            {
                return FillSectionAtScale(block, view);
            }
        }

        private Dictionary<string, string> FillSectionAtScale(BlockTableRecord block, SectionView view)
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

            double scale = _settings.DrawingScale; // = tỷ lệ mặt cắt (AtScale)
            SectionLayout layout = SectionRules.Layout(view, crossings, SectionLevels(view), TextHeight, // chưa có tầng → vạch cos theo ⚙ (ADR-0025); mặt bằng quét → tầng của chúng (V6)
                GridRenderer.BubbleRadius(_settings), ViewRules.ScaleText(scale));
            ObjectId text = Layer(LayerIds.Text);
            ObjectId axisLayer = Layer(LayerIds.WallAxis);
            ObjectId dimLayer = Layer(LayerIds.Dim);
            string levelTemplate = LevelAxes.ReadLook(_tr, _db).Template; // MỘT mẫu ký hiệu cos mặt cắt cho cả bản vẽ (trục cos, mặt cắt phòng, mặt cắt công trình — 07/12)

            foreach (SectionLevelLine level in layout.Levels)
            {
                Line line = EntityFactory.CreateLine(level.Line);
                Add(block, line, axisLayer); // mọi vạch cos (kể cả ±0.000) một layer trục — như trục cos tab Trục & Cos / mặt cắt triển khai (07/12)
                if (!AddMarkSymbol(block, level.MarkAt, level.Cos, level.Name, text, levelTemplate))
                {
                    AddText(block, level.Name, level.NameAt, TextHeight, text, centered: false); // block ký hiệu riêng của công trình không có ô tên → chữ tên rời như cũ
                }
            }

            foreach (Segment2 axis in layout.Axes)
            {
                Add(block, EntityFactory.CreateLine(axis), axisLayer);
            }

            foreach ((Vector2 bubble, string name) in layout.Bubbles)
            {
                AddGridBubble(block, bubble, name); // ADR-0020: cùng ký hiệu bóng với lưới mặt bằng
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
            if (view.PlanIds.Count > 0 || SectionPaths.IsStepped(view.PathPoints))
            {
                DrawPlanSolids(block, view); // V6: mặt bằng đã quét (gốc chung) / đường cắt gãy
                return;
            }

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
            DrawSectionDrawing(block, view, drawing);
        }

        /// <summary>Vẽ kết quả dựng: nét phía sau → tô cắt → viền cắt (+ mặt đất của mặt đứng).</summary>
        private void DrawSectionDrawing(BlockTableRecord block, SectionView view, SectionDrawing drawing)
        {
            ObjectId edge = Layer(LayerIds.WallEdge);
            ObjectId fill = Layer(LayerIds.WallHatch);
            foreach (Segment2 line in drawing.Beyond)
            {
                AddWeighted(block, EntityFactory.CreateLine(line), edge, LineWeight.LineWeight018);
            }

            foreach (SectionRect rect in drawing.Cuts)
            {
                try
                {
                    _tr.AppendHatch(block, new[] { rect.Corners }, "SOLID", 1, fill);
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Vùng quá nhỏ: bỏ tô, vẫn có viền.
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

        /// <summary>
        /// V6: cấu kiện theo MẶT BẰNG ĐÃ QUÉT — mỗi mặt bằng chọn lấy cấu kiện có tâm trong khung (tool, xref đã chuẩn hóa, nét đối tác theo layer đã pick), dời theo gốc về mặt bằng
        /// chứa đường cắt; cấu kiện tự do (không tầng) đứng ở cos mặt bằng. Đường cắt gãy dựng từng đoạn (<see cref="SectionPaths.Build"/>) + nét chấm gạch mảnh ở chỗ gãy.
        /// </summary>
        private void DrawPlanSolids(BlockTableRecord block, SectionView view)
        {
            List<Vector2> path = view.PathPoints;
            List<PlanScan> plans = FindPlanScans(view.PlanIds);
            var solids = new List<SectionSolid>();
            List<(List<SectionSolid> Solids, string LevelId)> groups = _solidGroups ??= ReadSolidGroups();
            if (plans.Count == 0)
            {
                if (view.PlanIds.Count > 0)
                {
                    Warnings.Add($"{SectionRules.Title(view)}: mặt bằng đã quét không còn — dùng mọi cấu kiện theo toạ độ thật.");
                }

                solids.AddRange(groups.SelectMany(g => g.Solids));
            }
            else
            {
                List<BuildingLevel> levels = _project.Levels;
                PlanScan cutPlan = PlanScans.CutPlan(plans, path[0])!;
                List<PlanScan> ordered = plans.OrderBy(p => PlanScans.CosOf(p, levels)).ToList();
                (PartnerBaseSettings partner, PartnerBaseReader? raw) = _partnerRaw ??= ReadPartnerRaw();
                for (int i = 0; i < ordered.Count; i++)
                {
                    PlanScan plan = ordered[i];
                    Vector2 shift = cutPlan.Origin - plan.Origin;
                    double cos = PlanScans.CosOf(plan, levels);
                    double top = i + 1 < ordered.Count ? PlanScans.CosOf(ordered[i + 1], levels) : cos + PlanHeight(plan, cos);
                    foreach ((List<SectionSolid> group, string levelId) in groups)
                    {
                        if (group.Count == 0 || !PlanScans.Contains(plan, group[0].Centroid))
                        {
                            continue;
                        }

                        double dz = string.IsNullOrEmpty(levelId) ? cos : 0; // cấu kiện tự do: chân ở 0 → cos mặt bằng
                        solids.AddRange(group.Select(s => s.Map(p => p + shift).Raise(dz)));
                    }

                    if (raw != null)
                    {
                        List<(PartnerOpening, double, double)> openings = raw.Outline.Blocks.Concat(raw.Outline.Openings).Distinct()
                            .Select(o => RawOpening(partner, o)).ToList();
                        solids.AddRange(RawPlanSolids.Build(raw.Outline.Walls, raw.Outline.Columns, openings, plan.Min, plan.Max, cos, top)
                            .Select(s => s.Map(p => p + shift)));
                    }
                }
            }

            bool cut = !view.IsElevation;
            SectionDrawing drawing = SectionPaths.IsStepped(path)
                ? SectionPaths.Build(path, view.LookLeft, solids, cut)
                : SectionCutter.Build(path[0], path[path.Count - 1], view.LookLeft, solids, cut);
            DrawSectionDrawing(block, view, drawing);
            if (SectionPaths.IsStepped(path) && (drawing.Cuts.Count > 0 || drawing.Beyond.Count > 0))
            {
                double y0 = drawing.Cuts.Select(r => r.Y0).Concat(drawing.Beyond.Select(l => Math.Min(l.Start.Y, l.End.Y))).DefaultIfEmpty(0).Min();
                double y1 = drawing.Cuts.Select(r => r.Y1).Concat(drawing.Beyond.Select(l => Math.Max(l.Start.Y, l.End.Y))).DefaultIfEmpty(0).Max();
                ObjectId axisLayer = Layer(LayerIds.WallAxis); // nét chấm gạch mảnh ở chỗ gãy
                foreach (double x in SectionPaths.JogXs(path, view.LookLeft))
                {
                    Add(block, EntityFactory.CreateLine(new Segment2(new Vector2(x, y0 - TextHeight), new Vector2(x, y1 + TextHeight))), axisLayer);
                }
            }
        }

        /// <summary>Cấu kiện đọc một lần cho cả lượt vẽ (⟳ vẽ lại nhiều mặt cắt theo mặt bằng quét — AGENTS mục 33).</summary>
        private List<(List<SectionSolid> Solids, string LevelId)>? _solidGroups;

        /// <summary>Nét đối tác theo layer đã pick, đọc một lần cho cả lượt vẽ.</summary>
        private (PartnerBaseSettings Settings, PartnerBaseReader? Raw)? _partnerRaw;

        /// <summary>Mặt bằng đã quét của bản vẽ, đọc một lần cho cả lượt vẽ.</summary>
        private List<PlanScan>? _planScans;

        private (PartnerBaseSettings, PartnerBaseReader?) ReadPartnerRaw()
        {
            PartnerBaseSettings partner = PartnerBaseStore.Read(_tr, _db);
            return (partner, partner.HasLayers ? PartnerBaseReader.Scan(_tr, _db, partner) : null);
        }

        /// <summary>Mặt bằng đã quét theo mã (giữ thứ tự mã; mã mất bỏ qua) — đọc bản vẽ một lần mỗi lượt vẽ.</summary>
        internal List<PlanScan> FindPlanScans(IEnumerable<string> ids)
        {
            _planScans ??= PlanScanStore.All(_tr, _db, _project, _base);
            return (ids ?? Enumerable.Empty<string>()).Select(id => _planScans.FirstOrDefault(s => s.Id == id)).Where(s => s != null).Select(s => s!).ToList();
        }

        /// <summary>Cao tầng của mặt bằng cao nhất (không có mặt bằng trên): theo Bảng cao độ, không có → 3300.</summary>
        private double PlanHeight(PlanScan plan, double cos)
        {
            BuildingLevel? above = ProjectRules.Sorted(ProjectRules.EffectiveLevels(_project.Levels, _base.Levels)).FirstOrDefault(l => l.Elevation > cos + 1);
            return above != null ? above.Elevation - cos : 3300;
        }

        /// <summary>Ô cửa đối tác → bậu / cao theo mẫu block đã hỏi (chưa hỏi = cửa đi 2200; mẫu "bỏ qua" = không mở).</summary>
        private static (PartnerOpening, double, double) RawOpening(PartnerBaseSettings partner, PartnerOpening opening)
        {
            PartnerOpeningType? type = partner.OpeningTypes.FirstOrDefault(t => string.Equals(t.Block, opening.Block, StringComparison.OrdinalIgnoreCase));
            if (type?.Kind == PartnerOpeningType.Skip)
            {
                return (opening, 0, 0);
            }

            return (opening, type?.Kind == PartnerOpeningType.Window ? type.Sill : 0, type?.Height ?? 2200);
        }

        /// <summary>Vạch cos của mặt cắt: mặt bằng đã quét → tầng / cos của chúng; không → Bảng cao độ (chưa có tầng → ⚙).</summary>
        private IReadOnlyList<BuildingLevel> SectionLevels(SectionView view)
        {
            if (view.PlanIds.Count > 0)
            {
                List<PlanScan> plans = FindPlanScans(view.PlanIds);
                if (plans.Count > 0)
                {
                    return plans.Select(p => new BuildingLevel(PlanScans.NameOf(p, _project.Levels), PlanScans.CosOf(p, _project.Levels))
                    {
                        Id = p.LevelId.Length > 0 ? p.LevelId : p.Id,
                    }).GroupBy(l => Math.Round(l.Elevation)).Select(g => g.First()).ToList();
                }
            }

            return ProjectRules.EffectiveLevels(_project.Levels, _base.Levels);
        }

        /// <summary>Khối đứng của mọi tường / cột / dầm / sàn cấp ngoài cùng trong Model (mỗi cấu kiện một nhóm, toạ độ thật).</summary>
        private IEnumerable<List<SectionSolid>> ReadSolids() =>
            (_model is null ? ReadSolidGroups() : _solidGroups ??= ReadSolidGroups()).Select(g => g.Solids); // đang nhớ mô hình (B2): đọc cấu kiện một lần cho mọi bộ

        /// <summary>Như <see cref="ReadSolids"/>, kèm tầng của cấu kiện (rỗng = tự do — V1).</summary>
        private List<(List<SectionSolid> Solids, string LevelId)> ReadSolidGroups()
        {
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            Autodesk.AutoCAD.Runtime.RXClass curveClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve)); // tường nét rời: nét tim (ADR-0021)
            var result = new List<(List<SectionSolid> Solids, string LevelId)>();
            var walls = new List<(int Index, TPArch.Core.Walls.Wall Wall)>(); // hốc tường gắn sau khi đọc hết tường (18/12)
            foreach (ObjectId id in GroupBlockSpaces.ModelEntities(_tr, _db)) // + block nhóm (ADR-0022)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass) && !id.ObjectClass.IsDerivedFrom(curveClass))
                {
                    continue;
                }

                var reference = (Entity)_tr.GetObject(id, OpenMode.ForRead);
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
                        TPArch.Core.Walls.Wall wall = TPArch.Core.Walls.WallStorage.Serializer.Unwrap(envelope);
                        walls.Add((result.Count, wall));
                        result.Add((new List<SectionSolid>(), wall.LevelId ?? string.Empty));
                    }
                    else if (TPArch.Core.Components.ColumnStorage.IsColumn(envelope))
                    {
                        TPArch.Core.Components.Column column = TPArch.Core.Components.ColumnStorage.Serializer.Unwrap(envelope);
                        result.Add((new List<SectionSolid> { SectionSolids.FromColumn(column) }, column.LevelId ?? string.Empty));
                    }
                    else if (TPArch.Core.Components.BeamStorage.IsBeam(envelope))
                    {
                        TPArch.Core.Components.Beam beam = TPArch.Core.Components.BeamStorage.Serializer.Unwrap(envelope);
                        result.Add((new List<SectionSolid> { SectionSolids.FromBeam(beam) }, beam.LevelId ?? string.Empty));
                    }
                    else if (TPArch.Core.Components.SlabStorage.IsSlab(envelope))
                    {
                        TPArch.Core.Components.Slab slab = TPArch.Core.Components.SlabStorage.Serializer.Unwrap(envelope);
                        result.Add((new List<SectionSolid> { SectionSolids.FromSlab(slab) }, slab.LevelId ?? string.Empty));
                    }
                }
                catch (System.Exception)
                {
                    // Dữ liệu hỏng / bản mới hơn: bỏ qua cấu kiện đó.
                }
            }

            // Hốc tường (spec walls/niche.md, 18/12): mặt cắt công trình khoét thân tường + nét thấy mặt bên hốc; mặt đứng thấy khung hốc phía có hốc.
            if (walls.Count > 0)
            {
                List<TPArch.Core.Walls.PlacedNiche> niches = TPArch.Cad.AutoCAD.Walls.NicheEntities.AllPlaced(_tr, _db);
                if (niches.Count > 0)
                {
                    foreach ((int _, TPArch.Core.Walls.Wall wall) in walls)
                    {
                        wall.Niches = null;
                    }

                    TPArch.Core.Walls.NicheRules.Attach(walls.Select(w => w.Wall).ToList(), niches);
                }

                foreach ((int index, TPArch.Core.Walls.Wall wall) in walls)
                {
                    result[index] = (SectionSolids.FromWallWithNiches(wall), result[index].LevelId);
                }
            }

            // X5: cấu kiện trong xref đã chuẩn hóa (toạ độ file tổng) — mặt cắt / mặt đứng / bộ triển khai trên file tổng thấy tường, cửa, cột, dầm, sàn của xref.
            foreach (XrefModel xref in XrefModels.Read(_tr, _db))
            {
                if (xref.Niches.Count > 0)
                {
                    // Hốc trong xref (18/12): gắn vào BẢN CHÉP tường của xref (tường xref đọc chung, không gắn thẳng) → mặt cắt khoét + nét thấy mặt bên hốc, mặt đứng khung hốc.
                    List<TPArch.Core.Walls.Wall> copies = xref.Walls.Select(w => JsonCodec.Deserialize<TPArch.Core.Walls.Wall>(JsonCodec.Serialize(w))).ToList();
                    copies.ForEach(w => w.Niches = null);
                    TPArch.Core.Walls.NicheRules.Attach(copies, xref.Niches);
                    result.AddRange(copies.Select(w => (SectionSolids.FromWallWithNiches(w), "xref")));
                }
                else
                {
                    result.AddRange(xref.Walls.Select(w => (SectionSolids.FromWall(w), "xref")));
                }

                result.AddRange(xref.Solids.Select(s => (s, "xref")));
            }

            return result;
        }

        /// <summary>Lưới có tâm khung bao gần điểm nhất (mặt đứng đặt ngoài lưới).</summary>
        private PlacedGrid? NearestGrid(Vector2 point)
        {
            PlacedGrid? best = null;
            double bestDistance = double.MaxValue;
            foreach (var entry in AllGrids())
            {
                PlacedGrid grid = entry.Grid;
                (Vector2 min, Vector2 max) = ViewRules.GridBounds(grid.System, GridRenderer.BubbleRadius(_base, grid)); // theo tỷ lệ của lưới (B6c1): vẽ và tên tự đặt chọn cùng lưới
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
