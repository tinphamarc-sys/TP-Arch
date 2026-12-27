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

        internal const string CutComment = "TP-Arch: đường cắt (thuộc tính TEN_MAT_CAT / TEN_MAT_CAT_2 — dữ liệu BIM trên block reference)";
        internal const string SectionComment = "TP-Arch: khung mặt cắt / mặt đứng (thuộc tính TEN_BAN_VE / TY_LE — dữ liệu BIM trên block reference)";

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
            var reference = new BlockReference(start.ToPoint3d(), blockId) { Rotation = angle, ScaleFactors = signs };
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            ObjectId id = AppendCut(reference, ownerId);
            reference.SetByLayer();
            DrawCut(reference, cut);
            EnvelopeStore.Write(_tr, reference, SectionStorage.Cuts.Wrap(cut));
            Fingerprints.Stamp(_tr, reference, SymbolObjects.CutBimId(cut.SectionId), BimKinds.SectionCut);
            return id;
        }

        /// <summary>
        /// Vẽ lại đường cắt tại chỗ (chỗ, góc, cỡ, lật, màu, nét sửa trong khối là của người dùng: giữ), ghi dữ liệu + vân tay mới. Đổi kiểu ký hiệu trong cài đặt (tool ↔ block công ty,
        /// block công ty khác) → chèn reference MỚI cùng tư thế rồi xóa cái cũ (gán block khác lên block động giữ dữ liệu biểu diễn cũ). Block người dùng tự thay vào → chỉ thay chữ.
        /// Trả id đường cắt sau cùng.
        /// </summary>
        public ObjectId UpdateCut(BlockReference reference, SectionCut cut)
        {
            BimFingerprint? stamp = Fingerprints.Read(_tr, reference);
            ObjectId? customId = cut.LocalPath.Count >= 3 ? null : CustomCutBlock(); // đường gãy: luôn ký hiệu tool
            string symbol = customId is null ? string.Empty : CutBlockMap.BlockName;
            bool drawn = customId is ObjectId wanted
                ? reference.IsDynamicBlock && reference.DynamicBlockTableRecord == wanted
                : ToolBlocks.Ours(_tr, reference, SymbolObjects.SectionCutPrefix, CutComment);
            if (!drawn && (cut.Symbol is null || !(cut.Symbol.Length == 0 ? symbol.Length == 0 : ToolBlockNames.Same(cut.Symbol, symbol))))
            {
                return ReplaceCut(reference, cut);
            }

            if (drawn && customId is ObjectId company)
            {
                UpdateCustomCut(_tr.ForWriting(reference), cut, company);
                return reference.ObjectId;
            }

            if (drawn)
            {
                DrawCut(reference, cut);
            }
            else
            {
                ToolBlocks.SetTexts(_tr, reference, CutTexts(cut));
            }

            Save(reference, SectionStorage.Cuts.Wrap(cut), stamp, SymbolObjects.CutBimId(cut.SectionId), BimKinds.SectionCut);
            return reference.ObjectId;
        }

        /// <summary>Ký hiệu của tool, cỡ chữ và mũi tên theo tỷ lệ mặt bằng đang đứng (như vùng trích).</summary>
        private void DrawCut(BlockReference reference, SectionCut cut)
        {
            cut.Symbol = string.Empty;
            using (AtScale(ScaleAt(reference.Position.ToVector2())))
            {
                Redraw(reference, SymbolObjects.BlockName(SymbolObjects.SectionCutPrefix, cut.SectionId), SymbolObjects.SectionCutPrefix, CutComment, block => FillCut(block, cut),
                    follow: true);
            }
        }

        private static Dictionary<string, string> CutTexts(SectionCut cut) => new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [ViewSymbolAttributeTags.CutName] = cut.StartText,
            [ViewSymbolAttributeTags.CutNameEnd] = cut.EndText,
        };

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
            _tr.ForWriting(reference).Erase();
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
            ObjectId layer = _db.LayerZero; // màu theo bản chèn
            double t = TextHeight;
            double length = cut.Length;
            double side = cut.LookLeft ? 1 : -1;
            List<Vector2> local = cut.LocalPath;
            if (local.Count >= 3)
            {
                return FillSteppedCut(block, cut, local, layer, t, side); // V6-2: đường cắt gãy
            }

            using (As(FrameShapes.PathRole))
            {
                Add(block, EntityFactory.CreateLine(new Segment2(Vector2.Zero, new Vector2(length, 0))), layer);
            }

            // Mặt đứng: chỉ đường nhìn mảnh + mũi tên (không có nét cắt đậm).
            var ends = SectionKinds.IsElevation(cut.Kind) ? Array.Empty<(Vector2, Vector2)>() : new[]
            {
                (Vector2.Zero, new Vector2(Math.Min(t * 3, length / 3), 0)),
                (new Vector2(length - Math.Min(t * 3, length / 3), 0), new Vector2(length, 0)),
            };
            foreach ((Vector2 a, Vector2 b) in ends)
            {
                AddThick(block, a, b, t, layer);
            }

            AddCutEnd(block, Vector2.Zero, side, t, layer, ViewSymbolAttributeTags.CutName);
            AddCutEnd(block, new Vector2(length, 0), side, t, layer, ViewSymbolAttributeTags.CutNameEnd);
            return CutTexts(cut);
        }

        private void AddThick(BlockTableRecord block, Vector2 a, Vector2 b, double t, ObjectId layer)
        {
            using (As(FrameShapes.ThickRole))
            {
                var thick = EntityFactory.CreatePolyline(new[] { a, b }, false);
                thick.ConstantWidth = t * 0.5;
                Add(block, thick, layer);
            }
        }

        /// <summary>Một đầu đường cắt: mũi tên chỉ phía nhìn + chữ ký hiệu.</summary>
        private void AddCutEnd(BlockTableRecord block, Vector2 at, double side, double t, ObjectId layer, string tag)
        {
            bool first = tag == ViewSymbolAttributeTags.CutName;
            using (As(first ? FrameShapes.StartArrowRole : FrameShapes.EndArrowRole))
            {
                var tip = new Vector2(at.X, at.Y + (side * t * 3));
                Add(block, EntityFactory.CreateLine(new Segment2(at, tip)), layer);
                Vector2 head1 = tip - new Vector2(t * 0.35, side * t * 0.9), head2 = tip + new Vector2(t * 0.35, -side * t * 0.9);
                Add(block, new Solid(tip.ToPoint3d(), head1.ToPoint3d(), head2.ToPoint3d(), head2.ToPoint3d()), layer);
            }

            AddAttribute(block, tag, first ? "Ký hiệu mặt cắt (đầu)" : "Ký hiệu mặt cắt (cuối)", new Vector2(at.X, at.Y + (side * t * 4.6)), t * 1.5, layer, centered: true);
        }

        /// <summary>
        /// Đường cắt GÃY (V6-2): nét mảnh theo các đỉnh, đoạn đậm ở hai đầu và hai bên mỗi chỗ gãy (cách vẽ mặt cắt gãy chuẩn), mũi tên + ký hiệu ở hai đầu.
        /// Đỉnh cục bộ (gốc = điểm đầu, X = phương đầu) — MOVE / ROTATE / SCALE / MIRROR ký hiệu → đường cắt đi theo (<see cref="UpdateSection"/>).
        /// </summary>
        private Dictionary<string, string> FillSteppedCut(BlockTableRecord block, SectionCut cut, List<Vector2> local, ObjectId layer, double t, double side)
        {
            using (As(FrameShapes.PathRole))
            {
                Add(block, EntityFactory.CreatePolyline(local, false), layer);
            }

            if (!SectionKinds.IsElevation(cut.Kind))
            {
                for (int i = 0; i + 1 < local.Count; i++)
                {
                    Vector2 a = local[i];
                    Vector2 b = local[i + 1];
                    double mark = Math.Min(t * 3, a.DistanceTo(b) / 3);
                    Vector2 dir = (b - a).Normalized();
                    AddThick(block, a, a + (dir * mark), t, layer);
                    AddThick(block, b - (dir * mark), b, t, layer);
                }
            }

            AddCutEnd(block, local[0], side, t, layer, ViewSymbolAttributeTags.CutName);
            AddCutEnd(block, local[local.Count - 1], side, t, layer, ViewSymbolAttributeTags.CutNameEnd);
            return CutTexts(cut);
        }

        // ---------- Khung mặt cắt ----------

        public ObjectId CreateSection(SectionView view, Point3d position)
        {
            ObjectId blockId = ToolBlocks.Create(_tr, _db, SymbolObjects.BlockName(SymbolObjects.SectionPrefix, view.Id), SectionComment);
            var reference = new BlockReference(position, blockId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            DrawSection(reference, view);
            EnvelopeStore.Write(_tr, reference, SectionStorage.Sections.Wrap(view));
            Fingerprints.Stamp(_tr, reference, view.Id, BimKinds.Section);
            return id;
        }

        private bool DrawSection(BlockReference reference, SectionView view, FrameChange change = default) => Redraw(reference, SymbolObjects.BlockName(SymbolObjects.SectionPrefix, view.Id),
            SymbolObjects.SectionPrefix, SectionComment, block => ViewTexts.Apply(FillSection(block, view), view.Texts), change: change);

        /// <summary>
        /// Vẽ lại hình theo đường cắt đang đứng ở đâu. Chỗ đặt, góc, cỡ, lật của khung là của người dùng: giữ; khối họ tự thay hoặc biến thành khối động → chỉ thay chữ.
        /// Đường cắt dài ra ở phía nào thì khung dài ra ở phía đó, tường trong hình đứng yên trên giấy (<see cref="FrameSlide"/>).
        /// </summary>
        /// <param name="hold">False = người dùng vừa dời chính khung này: nó đứng đúng chỗ họ đặt.</param>
        public void UpdateSection(BlockReference reference, SectionView view, bool hold = true)
        {
            BimFingerprint? stamp = Fingerprints.Read(_tr, reference);
            CutLine drawn = view.Line;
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

                view.TakeName(cut);
            }

            if (ToolBlocks.Ours(_tr, reference, SymbolObjects.SectionPrefix, SectionComment))
            {
                var change = new FrameChange(FrameSlide.Section(drawn, view.Line), sure: false, hold, drawn.Near(view.Line), view.ShowSolids ? string.Empty : null);
                if (!DrawSection(reference, view, change))
                {
                    Warnings.Add($"{SectionRules.Title(view)}: đường cắt không gặp tường, sàn nào nên giữ hình cũ. Kéo đường cắt về mặt bằng là vẽ lại.");
                    view.Line = drawn; // số liệu = hình đang thấy
                }
            }
            else
            {
                ToolBlocks.SetTexts(_tr, reference, ViewTexts.Apply(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    [SymbolAttributeTags.Title] = string.IsNullOrWhiteSpace(view.Title) ? SectionAutoTitle(view) : view.Title.Trim(),
                    [SymbolAttributeTags.Scale] = ViewRules.ScaleText(SectionRules.ScaleOf(view, LevelScales.Default(_base))),
                }, view.Texts));
            }

            Save(reference, SectionStorage.Sections.Wrap(view), stamp, view.Id, BimKinds.Section);
        }

        /// <summary>Mặt bằng đã quét đi theo đường cắt vừa dời hay chép (<see cref="PlanScanStore.Follow"/>).</summary>
        internal void FollowPlans(IEnumerable<(SectionView View, Func<Vector2, Vector2> Map)> sections, IReadOnlyCollection<(Vector2 At, bool Touched)> parts)
        {
            if (PlanScanStore.Follow(_tr, _db, _project, _base, sections, parts))
            {
                _planScans = null; // đọc lại khung mới
            }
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
                && _tr.GetObject(cutId, OpenMode.ForRead) is BlockReference cutRef && EnvelopeStore.Read(_tr, cutRef) is DataEnvelope data && SectionStorage.IsCut(data)
                && SectionStorage.Cuts.Unwrap(data).SectionId == view.CutKey)
            {
                return cutRef;
            }

            ObjectId found = ViewReader.All(_tr, _db).Cuts.Where(c => c.Cut.SectionId == view.CutKey).Select(c => c.Id).FirstOrDefault();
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
            if (placed is null && AllGrids().Any())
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

            foreach (SectionLevelLine level in layout.Levels.Where(_ => !view.HideLevels))
            {
                using (As("cos/" + level.Name))
                {
                    Add(block, EntityFactory.CreateLine(level.Line), axisLayer); // mọi vạch cos (kể cả ±0.000) một layer trục — như trục cos tab Trục & Cos / mặt cắt triển khai (07/12)
                }

                bool named;
                using (As("kh-cos/" + level.Name))
                {
                    named = AddMarkSymbol(block, level.MarkAt, level.Cos, level.Name, text, levelTemplate);
                }

                if (!named)
                {
                    using (As("ten-cos/" + level.Name))
                    {
                        AddText(block, level.Name, level.NameAt, TextHeight, text, centered: false); // block ký hiệu riêng của công trình không có ô tên → chữ tên rời như cũ
                    }
                }
            }

            for (int i = 0; i < layout.Axes.Count && !view.HideAxes; i++)
            {
                using (As(AxisRole + (i < layout.Bubbles.Count ? layout.Bubbles[i].Name : i.ToString(System.Globalization.CultureInfo.InvariantCulture))))
                {
                    Add(block, EntityFactory.CreateLine(layout.Axes[i]), axisLayer);
                }
            }

            foreach ((Vector2 bubble, string name) in layout.Bubbles.Where(_ => !view.HideAxes))
            {
                using (As(BubbleRole + name))
                {
                    AddGridBubble(block, bubble, name); // ADR-0020: cùng ký hiệu bóng với lưới mặt bằng
                }
            }

            foreach (DimLine dim in layout.Dims.Where(_ => !view.HideDims))
            {
                using (As("dim/" + dim.Between))
                {
                    AddDim(block, dim, dimLayer);
                }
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

            SectionDrawing drawing = SectionCutter.Build(start, end, view.LookLeft, solids, cut: !view.IsElevation, open: true);
            DrawSectionDrawing(block, view, drawing);
        }

        /// <summary>Vẽ kết quả dựng: nét phía sau → tô cắt → viền cắt (+ mặt đất của mặt đứng).</summary>
        private void DrawSectionDrawing(BlockTableRecord block, SectionView view, SectionDrawing drawing)
        {
            ObjectId edge = Layer(LayerIds.WallEdge);
            ObjectId fill = Layer(LayerIds.WallHatch);
            Segment2? ground = view.IsElevation ? SectionCutter.Ground(drawing, TextHeight * 4) : null; // mặt đứng: đường mặt đất đậm dưới chân công trình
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

            if (ground is Segment2 floor)
            {
                using (As("dat"))
                {
                    AddWeighted(block, EntityFactory.CreateLine(floor), edge, LineWeight.LineWeight070);
                }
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
                PlanScan cutPlan = PlanScans.CutPlan(plans, path)!;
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
                : SectionCutter.Build(path[0], path[path.Count - 1], view.LookLeft, solids, cut, open: true);
            DrawSectionDrawing(block, view, drawing);
            if (SectionPaths.IsStepped(path) && (drawing.Cuts.Count > 0 || drawing.Beyond.Count > 0))
            {
                double y0 = drawing.Cuts.Select(r => r.Y0).Concat(drawing.Beyond.Select(l => Math.Min(l.Start.Y, l.End.Y))).DefaultIfEmpty(0).Min();
                double y1 = drawing.Cuts.Select(r => r.Y1).Concat(drawing.Beyond.Select(l => Math.Max(l.Start.Y, l.End.Y))).DefaultIfEmpty(0).Max();
                ObjectId axisLayer = Layer(LayerIds.WallAxis); // nét chấm gạch mảnh ở chỗ gãy
                using (As("gay"))
                {
                    foreach (double x in SectionPaths.JogXs(path, view.LookLeft))
                    {
                        Add(block, EntityFactory.CreateLine(new Segment2(new Vector2(x, y0 - TextHeight), new Vector2(x, y1 + TextHeight))), axisLayer);
                    }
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

        /// <summary>Mặt bằng đã quét cho mặt cắt vẽ lại từ đường cắt của nó (<see cref="PlanScans.PlansFor"/>).</summary>
        internal List<string> PlansFor(SectionView view, IEnumerable<IReadOnlyCollection<string>> used) =>
            PlanScans.PlansFor(_planScans ??= PlanScanStore.All(_tr, _db, _project, _base), view.PathPoints, view.IsElevation, used);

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
                if (reference.ExtensionDictionary.IsNull || (reference is BlockReference && !reference.Visible))
                {
                    continue; // nét tim của tường luôn ẩn (01/12) — vẫn là tường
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
                    result.AddRange(xref.Walls.Select(w => (SectionSolids.FromWallWithNiches(w), "xref")));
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
