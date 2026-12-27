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
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Bản vẽ theo kịch bản (R5a, spec docs/specs/project/scenarios.md): chép mặt bằng một tầng (đối tượng thuộc hạng mục kịch bản
    /// chọn, giao vùng lưới) vào block ẩn danh lồng — xoay về góc 0, gốc = giao trục đầu — cắt theo vùng; thêm lớp vẽ thêm (hatch lát
    /// sàn / trần + ghi chú phòng) và tên bản vẽ. ⟳ = chép lại (bám mặt bằng tầng nếu người dùng dời lưới).
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        public ObjectId CreateScenario(ScenarioView view, ViewTemplate? template, Point3d position)
        {
            BlockTableRecord block = NewBlock();
            var reference = new BlockReference(position, block.ObjectId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            FillScenario(block, view, template, id);
            EnvelopeStore.Write(_tr, reference, ScenarioStorage.Views.Wrap(view));
            return id;
        }

        /// <summary>Chép lại từ mặt bằng tầng. Giữ vị trí / góc người dùng đặt; bản COPY dùng chung block → tách block riêng.</summary>
        public void UpdateScenario(BlockReference reference, ScenarioView view, ViewTemplate? template)
        {
            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForWrite);
            int users = block.GetBlockReferenceIds(true, false).Cast<ObjectId>().Count(i => !i.IsErased);
            if (users > 1)
            {
                block = NewBlock();
                reference.BlockTableRecord = block.ObjectId;
            }
            else
            {
                ClearDetail(block);
            }

            FillScenario(block, view, template, reference.ObjectId);
            reference.ScaleFactors = new Scale3d(1);
            EnvelopeStore.Write(_tr, reference, ScenarioStorage.Views.Wrap(view));
            reference.RecordGraphicsModified(true);
        }

        private void FillScenario(BlockTableRecord block, ScenarioView view, ViewTemplate? template, ObjectId self)
        {
            if (!string.IsNullOrEmpty(view.PlanScanId))
            {
                FillScenarioFromScan(block, view, template, self); // V6: nguồn = mặt bằng đã quét
                return;
            }

            PlacedGrid? source = ScenarioSource(view, out long gridHandle);
            double levelScale = source != null && source.Scale > 0 ? source.Scale : LevelScales.Of(_project, _base, view.LevelId);
            double scale = ScenarioRules.ScaleOf(view, levelScale);
            using (AtScale(scale)) // tên bản vẽ + vùng chép theo tỷ lệ kịch bản (B6c3)
            {
                FillScenarioAtScale(block, view, template, self, source, gridHandle, scale, ScenarioRules.AnnotationRatio(view, levelScale));
            }
        }

        private void FillScenarioAtScale(BlockTableRecord block, ScenarioView view, ViewTemplate? template, ObjectId self, PlacedGrid? source, long gridHandle,
            double scale, double ratio)
        {
            string levelName = _project.Levels.FirstOrDefault(l => l.Id == view.LevelId)?.Name ?? string.Empty;
            string title = ScenarioRules.Title(view, template, levelName);
            bool own = Math.Abs(ratio - 1) > 1e-9; // kịch bản tỷ lệ riêng khác tầng → chú thích trong bản chép phóng / thu
            double radius = own ? GridRenderer.BubbleRadius(_settings) : GridRenderer.BubbleRadius(_base, source); // vùng chép ôm bóng trục (tỷ lệ của hình — B6c)
            GridSystem grid = source?.System ?? _project.Grid;

            if (levelName.Length == 0)
            {
                Warnings.Add($"\"{title}\": tầng đã xóa — chỉ vẽ tên (xóa bản vẽ này hoặc tạo lại).");
            }
            else if (source is null)
            {
                Warnings.Add($"\"{title}\": tầng \"{levelName}\" chưa có mặt bằng tầng (nút Mặt bằng tầng) — chỉ vẽ tên.");
            }
            else if (template is null)
            {
                Warnings.Add($"\"{title}\": kịch bản đã xóa — chỉ vẽ tên.");
            }
            else
            {
                var origin = source.Origin;
                double angle = source.Angle;
                (Vector2 min, Vector2 max) = ScenarioRules.SourceRegion(source.System, radius, ScenarioMargin);
                List<Vector2> corners = new[] { min, new Vector2(max.X, min.Y), max, new Vector2(min.X, max.Y) }
                    .Select(p => ToWorld(p, origin, angle)).ToList();

                BlockTableRecord content = NewBlock();
                if (template.Overlay == ViewOverlays.Floor || template.Overlay == ViewOverlays.Ceiling)
                {
                    AddRoomOverlay(content, view, template.Overlay, origin, angle, min, max);
                }

                var redraw = own ? new ScenarioRedraw() : null;
                ObjectIdCollection ids = CollectScenarioSources(template, origin, angle, min, max, self, gridHandle, redraw);
                if (ids.Count > 0)
                {
                    using (var mapping = new IdMapping())
                    {
                        _db.DeepCloneObjects(ids, content.ObjectId, mapping, false);
                        if (own)
                        {
                            ScaleCopiedAnnotations(mapping, ratio);
                        }
                    }
                }

                if (redraw != null)
                {
                    AddScenarioRedraw(content, redraw, source, scale, ratio);
                }

                var nested = new BlockReference(Point3d.Origin, content.ObjectId);
                nested.SetDatabaseDefaults(_db);
                nested.LayerId = _db.LayerZero;
                nested.TransformBy(Matrix3d.Rotation(-angle, Vector3d.ZAxis, Point3d.Origin)
                    * Matrix3d.Displacement(Point3d.Origin - origin.ToPoint3d()));
                _tr.AppendTo(block, nested);
                Clip(nested, corners);
            }

            PlanTitleLayout layout = ViewRules.PlanTitleLayout(grid, radius, TextHeight, title, ViewRules.ScaleText(scale));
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

        /// <summary>
        /// Bản vẽ theo kịch bản từ MẶT BẰNG ĐÃ QUÉT (V6-6): vùng chép = khung quét, gốc bản chép = điểm gốc mặt bằng (khung đứng yên khi ⟳); không cần lưới / khung mặt bằng
        /// tầng. Chú thích chép nguyên (tỷ lệ riêng → phóng / thu chữ, dim như kịch bản tỷ lệ riêng).
        /// </summary>
        private void FillScenarioFromScan(BlockTableRecord block, ScenarioView view, ViewTemplate? template, ObjectId self)
        {
            PlanScan? scan = FindPlanScans(new[] { view.PlanScanId }).FirstOrDefault();
            double levelScale = LevelScales.Of(_project, _base, view.LevelId);
            double scale = ScenarioRules.ScaleOf(view, levelScale);
            double ratio = ScenarioRules.AnnotationRatio(view, levelScale);
            using (AtScale(scale))
            {
                string levelName = scan != null ? PlanScans.NameOf(scan, _project.Levels) : string.Empty;
                string title = ScenarioRules.Title(view, template, levelName);
                Vector2 min = Vector2.Zero;
                Vector2 max = Vector2.Zero;
                if (scan is null)
                {
                    Warnings.Add($"\"{title}\": mặt bằng đã quét không còn — chỉ vẽ tên (quét lại rồi tạo lại bản vẽ).");
                }
                else if (template is null)
                {
                    Warnings.Add($"\"{title}\": kịch bản đã xóa — chỉ vẽ tên.");
                }

                if (scan != null)
                {
                    Vector2 origin = scan.Origin;
                    min = scan.Min - origin;
                    max = scan.Max - origin;
                    if (template != null)
                    {
                        List<Vector2> corners = new[] { scan.Min, new Vector2(scan.Max.X, scan.Min.Y), scan.Max, new Vector2(scan.Min.X, scan.Max.Y) }.ToList();
                        BlockTableRecord content = NewBlock();
                        if (template.Overlay == ViewOverlays.Floor || template.Overlay == ViewOverlays.Ceiling)
                        {
                            AddRoomOverlay(content, view, template.Overlay, origin, 0, min, max);
                        }

                        ObjectIdCollection ids = CollectScenarioSources(template, origin, 0, min, max, self, 0, null);
                        if (ids.Count > 0)
                        {
                            using (var mapping = new IdMapping())
                            {
                                _db.DeepCloneObjects(ids, content.ObjectId, mapping, false);
                                if (Math.Abs(ratio - 1) > 1e-9)
                                {
                                    ScaleCopiedAnnotations(mapping, ratio);
                                }
                            }
                        }

                        var nested = new BlockReference(Point3d.Origin, content.ObjectId);
                        nested.SetDatabaseDefaults(_db);
                        nested.LayerId = _db.LayerZero;
                        nested.TransformBy(Matrix3d.Displacement(Point3d.Origin - origin.ToPoint3d()));
                        _tr.AppendTo(block, nested);
                        Clip(nested, corners);
                    }
                }

                PlanTitleLayout layout = ViewRules.PlanTitleLayout(min, max, TextHeight, title, ViewRules.ScaleText(scale));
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
        }

        /// <summary>Nới vùng chép ra ngoài bóng tên trục (đơn vị bản vẽ).</summary>
        internal double ScenarioMargin => TextHeight * 2;

        /// <summary>
        /// Lưới của mặt bằng tầng nguồn (vị trí / góc thật): theo handle khung mặt bằng, mất thì tìm khung mặt bằng cùng tầng
        /// (ghi lại handle vào <paramref name="view"/>); null = tầng chưa có mặt bằng. <paramref name="gridHandle"/>: block lưới của mặt bằng
        /// đó (0 = không có — lưới dựng lại từ khung công trình).
        /// </summary>
        private PlacedGrid? ScenarioSource(ScenarioView view, out long gridHandle)
        {
            gridHandle = 0;
            PlanView? plan = null;
            if (view.PlanHandle != 0 && _db.TryGetObjectId(new Handle(view.PlanHandle), out ObjectId planId) && !planId.IsErased)
            {
                PlanView? byHandle = ViewReader.TryReadPlan(_tr, _tr.GetObject(planId, OpenMode.ForRead));
                if (byHandle != null && byHandle.LevelId == view.LevelId)
                {
                    plan = byHandle;
                }
            }

            if (plan is null)
            {
                foreach ((ObjectId id, PlanView candidate) in ViewReader.All(_tr, _db).Plans)
                {
                    if (candidate.LevelId == view.LevelId)
                    {
                        plan = candidate;
                        view.PlanHandle = id.Handle.Value;
                        break;
                    }
                }
            }

            if (plan is null)
            {
                return null;
            }

            if (plan.GridHandle != 0 && _db.TryGetObjectId(new Handle(plan.GridHandle), out ObjectId gridId) && !gridId.IsErased
                && GridReader.TryRead(_tr, _tr.GetObject(gridId, OpenMode.ForRead)) is PlacedGrid placed)
            {
                gridHandle = plan.GridHandle;
                return placed;
            }

            return new PlacedGrid(_project.Grid.Clone(), plan.OriginX, plan.OriginY, plan.Angle);
        }

        /// <summary>Đối tượng Model (cấp ngoài cùng) thuộc hạng mục kịch bản chọn, khung bao giao vùng chép.</summary>
        /// <param name="gridHandle">Block lưới của mặt bằng nguồn (0 = không có): bộ dim / tag tự động chọn theo lưới, không theo khung bao.</param>
        /// <param name="redraw">
        /// Kịch bản tỷ lệ riêng (B6c3; null = chép nguyên): hệ trục + bộ dim tự động KHÔNG chép mà ghi vào đây để vẽ lại theo tỷ lệ kịch bản; block nhóm TUONG ghi vào đây để
        /// chép nội dung (hatch trong block theo tỷ lệ kịch bản — không sửa định nghĩa dùng chung).
        /// </param>
        private ObjectIdCollection CollectScenarioSources(ViewTemplate template, Vector2 origin, double angle, Vector2 min, Vector2 max, ObjectId self, long gridHandle,
            ScenarioRedraw? redraw)
        {
            var ids = new ObjectIdCollection();
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)_tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (id == self || !(_tr.GetObject(id, OpenMode.ForRead) is Entity entity) || !entity.Visible || DeployRepresentation.IsRepresentation(entity))
                {
                    continue; // nét rời của bộ triển khai phòng (TK6) không chép vào bản vẽ kịch bản
                }

                DataEnvelope? envelope = entity.ExtensionDictionary.IsNull ? null : EnvelopeStore.Read(_tr, entity);
                string? category = ViewCategories.ForDataType(envelope?.Type)
                    ?? (entity is BlockReference grouped ? GroupBlockGroups.ViewCategory(GroupBlockSpaces.Read(_tr, grouped.BlockTableRecord)?.Group) : null); // block nhóm (ADR-0022)
                if (category is null)
                {
                    // Tường nét rời (ADR-0021): lỗ / hatch / nét trát của vùng gộp không mang dữ liệu riêng — nhận qua thẻ XData.
                    category = TPArch.Cad.AutoCAD.Walls.WallEntities.RegionTag(entity) != null ? ViewCategories.Walls
                        : TPArch.Cad.AutoCAD.Grids.GridAxisCarrier.IsLeader(entity) ? ViewCategories.Grid // đường gãy của nét trục Polyline (27/11)
                        : EntityCategory(entity);
                }

                if (category.Length == 0 || !template.Includes(category))
                {
                    continue;
                }

                if (redraw != null && category == ViewCategories.Grid)
                {
                    redraw.Grid = true; // lưới rời / block nhóm TRUC: vẽ lại một lần theo tỷ lệ kịch bản
                    continue;
                }

                if (redraw != null && entity is BlockReference group && GroupBlockSpaces.Read(_tr, group.BlockTableRecord)?.Group == GroupBlockGroups.Walls)
                {
                    if (Overlaps(entity, origin, angle, min, max))
                    {
                        redraw.Groups.Add(id);
                    }

                    continue;
                }

                // Bộ dim / tag tự động của ĐÚNG mặt bằng nguồn: lấy theo lưới — khung bao của bộ vừa vẽ lại trong cùng lượt ⟳ có thể chưa có
                // (người dùng 24/10: dời bản vẽ kịch bản rồi ⟳ → mất dim). Bộ của mặt bằng khác: bỏ.
                if (gridHandle != 0 && (AnnotationStorage.IsDimSet(envelope) || AnnotationStorage.IsTagSet(envelope) || AnnotationStorage.IsTagItem(envelope)))
                {
                    if (SetGrid(envelope!) == gridHandle)
                    {
                        if (redraw != null && AnnotationStorage.IsDimSet(envelope))
                        {
                            redraw.DimSets.Add(AnnotationStorage.DimSets.Unwrap(envelope!)); // vẽ lại theo tỷ lệ kịch bản
                        }
                        else
                        {
                            ids.Add(id);
                        }
                    }

                    continue;
                }

                if (Overlaps(entity, origin, angle, min, max))
                {
                    ids.Add(id);
                }
            }

            return ids;
        }

        /// <summary>Khung bao đối tượng giao vùng chép (toạ độ lưới nguồn).</summary>
        private static bool Overlaps(Entity entity, Vector2 origin, double angle, Vector2 min, Vector2 max)
        {
            Extents3d? bounds;
            try
            {
                bounds = entity.Bounds;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return false;
            }

            if (!bounds.HasValue)
            {
                return false;
            }

            Extents3d e = bounds.Value;
            Vector2[] local =
            {
                ToLocal(new Vector2(e.MinPoint.X, e.MinPoint.Y), origin, angle),
                ToLocal(new Vector2(e.MaxPoint.X, e.MinPoint.Y), origin, angle),
                ToLocal(new Vector2(e.MaxPoint.X, e.MaxPoint.Y), origin, angle),
                ToLocal(new Vector2(e.MinPoint.X, e.MaxPoint.Y), origin, angle),
            };
            return !(local.Max(p => p.X) < min.X || local.Min(p => p.X) > max.X || local.Max(p => p.Y) < min.Y || local.Min(p => p.Y) > max.Y);
        }

        /// <summary>Phần bản chép kịch bản phải VẼ LẠI theo tỷ lệ kịch bản (B6c3) thay vì chép nguyên.</summary>
        private sealed class ScenarioRedraw
        {
            /// <summary>Kịch bản có hạng mục Hệ trục.</summary>
            public bool Grid { get; set; }

            /// <summary>Bộ dim tự động của mặt bằng nguồn.</summary>
            public List<AnnotationSet> DimSets { get; } = new List<AnnotationSet>();

            /// <summary>Bản chèn block nhóm TUONG (ADR-0022) — chép NỘI DUNG để hatch theo tỷ lệ kịch bản.</summary>
            public List<ObjectId> Groups { get; } = new List<ObjectId>();
        }

        /// <summary>
        /// Kịch bản tỷ lệ riêng (B6c3): hệ trục (chỉ hình) + bộ dim tự động vẽ lại theo tỷ lệ kịch bản; block nhóm tường chép nội dung vào block con (biến đổi như bản chèn)
        /// rồi phóng / thu hatch. Toạ độ thật như bản chép.
        /// </summary>
        private void AddScenarioRedraw(BlockTableRecord content, ScenarioRedraw redraw, PlacedGrid source, double scale, double ratio)
        {
            foreach (ObjectId groupId in redraw.Groups)
            {
                var group = (BlockReference)_tr.GetObject(groupId, OpenMode.ForRead);
                var definition = (BlockTableRecord)_tr.GetObject(group.BlockTableRecord, OpenMode.ForRead);
                var inner = new ObjectIdCollection();
                foreach (ObjectId id in definition)
                {
                    if (!id.IsErased && _tr.GetObject(id, OpenMode.ForRead) is Entity entity && entity.Visible && !DeployRepresentation.IsRepresentation(entity))
                    {
                        inner.Add(id);
                    }
                }

                if (inner.Count == 0)
                {
                    continue;
                }

                BlockTableRecord copy = NewBlock();
                using (var mapping = new IdMapping())
                {
                    _db.DeepCloneObjects(inner, copy.ObjectId, mapping, false);
                    ScaleCopiedAnnotations(mapping, ratio);
                }

                var nested = new BlockReference(Point3d.Origin, copy.ObjectId);
                nested.SetDatabaseDefaults(_db);
                nested.SetPropertiesFrom(group); // layer / màu / nét như bản chèn nhóm (nét ByBlock, đóng băng layer nhóm)
                nested.TransformBy(group.BlockTransform);
                _tr.AppendTo(content, nested);
            }

            PlacedGrid scaled = source.Clone();
            scaled.Scale = scale;
            var needs = new GridOverhangNeeds();
            foreach (AnnotationSet set in redraw.DimSets)
            {
                needs.Raise(AddPlainDims(content, set, scaled));
            }

            if (redraw.Grid)
            {
                if (redraw.DimSets.Count > 0 && needs.Apply(scaled.System) is GridSystem fitted)
                {
                    scaled = scaled.With(fitted); // đoạn thò trục theo dim ở tỷ lệ kịch bản (dim không chồng bóng trục)
                }

                var grids = new GridRenderer(_tr, _db, _base);
                grids.DrawPlain(content, scaled);
                Warnings.AddRange(grids.Warnings);
            }
        }

        /// <summary>
        /// Chú thích CHÉP trong bản chép kịch bản phóng / thu theo <paramref name="ratio"/> (B6c3): hatch (trừ SOLID) theo mật độ, chữ / dim / ghi chú tại chỗ, tag phòng /
        /// tag / ký hiệu cos phóng quanh điểm chèn, nét đứt theo tỷ lệ. Hình (tường, cửa, đồ…) giữ kích thước thật.
        /// </summary>
        private void ScaleCopiedAnnotations(IdMapping mapping, double ratio)
        {
            foreach (IdPair pair in mapping)
            {
                if (!pair.IsCloned || !pair.IsPrimary || pair.Value.IsErased || !(_tr.GetObject(pair.Value, OpenMode.ForRead) is Entity copy))
                {
                    continue;
                }

                if (copy is BlockReference && !ScalesAtPoint(copy))
                {
                    continue; // tường / cửa / cột / đồ…: hình thật, không phóng
                }

                if (copy is Hatch skipped && (skipped.IsGradient || (skipped.PatternType == HatchPatternType.PreDefined
                    && string.Equals(skipped.PatternName, "SOLID", StringComparison.OrdinalIgnoreCase))))
                {
                    continue; // tô đặc / chuyển màu: không có mật độ
                }

                copy.UpgradeOpen();
                try
                {
                    switch (copy)
                    {
                        case Hatch hatch:
                            ScaleHatch(hatch, ratio);
                            break;
                        case Dimension dimension:
                            dimension.Dimscale = (dimension.Dimscale > 0 ? dimension.Dimscale : 1) * ratio;
                            dimension.RecomputeDimensionBlock(true);
                            break;
                        case DBText text:
                            copy.TransformBy(Matrix3d.Scaling(ratio, text.Justify == AttachmentPoint.BaseLeft ? text.Position : text.AlignmentPoint));
                            break;
                        case MText text:
                            copy.TransformBy(Matrix3d.Scaling(ratio, text.Location));
                            break;
                        case MLeader mleader:
                            mleader.Scale *= ratio;
                            break;
                        case Leader leader:
                            leader.Dimscale = (leader.Dimscale > 0 ? leader.Dimscale : 1) * ratio; // cỡ mũi tên / chấm = Dimasz × Dimscale
                            break;
                        case BlockReference reference:
                            copy.TransformBy(Matrix3d.Scaling(ratio, reference.Position));
                            break;
                        case Curve curve:
                            curve.LinetypeScale *= ratio;
                            break;
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // đối tượng lạ không đổi được — giữ như bản chép
                }
            }
        }

        /// <summary>Hatch theo mật độ phóng / thu; mẫu không dựng lại được (quá dày…) → trả về như bản chép.</summary>
        private static void ScaleHatch(Hatch hatch, double ratio)
        {
            double scale = hatch.PatternScale;
            double space = hatch.PatternSpace;
            try
            {
                if (hatch.PatternType == HatchPatternType.UserDefined)
                {
                    hatch.PatternSpace = space * ratio; // _USER: khoảng nét, không theo PatternScale
                }
                else
                {
                    hatch.PatternScale = scale * ratio;
                }

                hatch.SetHatchPattern(hatch.PatternType, hatch.PatternName);
                hatch.EvaluateHatch(true);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                hatch.PatternScale = scale;
                hatch.PatternSpace = space;
                hatch.SetHatchPattern(hatch.PatternType, hatch.PatternName);
                hatch.EvaluateHatch(true);
            }
        }

        /// <summary>Ký hiệu đặt tại một điểm (tag phòng, tag tường / cửa, ký hiệu cos): cả block phóng / thu quanh điểm chèn. Bản chép mang dữ liệu như bản gốc.</summary>
        private bool ScalesAtPoint(Entity copy)
        {
            if (copy.ExtensionDictionary.IsNull)
            {
                return false;
            }

            string? type = EnvelopeStore.Read(_tr, copy)?.Type;
            return type == RoomStorage.DataType || type == ViewStorage.LevelMarkType || type == AnnotationStorage.TagItemType;
        }

        private static long SetGrid(DataEnvelope envelope)
        {
            try
            {
                if (AnnotationStorage.IsTagItem(envelope))
                {
                    return AnnotationStorage.TagItems.Unwrap(envelope).GridHandle; // tag đặt riêng ngoài Model (ADR-0010)
                }

                return (AnnotationStorage.IsDimSet(envelope) ? AnnotationStorage.DimSets : AnnotationStorage.TagSets).Unwrap(envelope).GridHandle;
            }
            catch (System.Exception)
            {
                return 0; // hỏng / bản mới hơn: không chép
            }
        }

        private static string EntityCategory(Entity entity)
        {
            if (entity is Dimension)
            {
                return ViewCategories.Dims;
            }

            if (entity is DBText || entity is MText || entity is Leader || entity is MLeader || entity is Table)
            {
                return ViewCategories.Annotations;
            }

            return ViewCategories.Other;
        }

        /// <summary>
        /// Lớp vẽ thêm theo phòng của tầng (toạ độ thật, vẽ vào block nội dung TRƯỚC nét chép để nằm dưới): hatch theo vật liệu
        /// sàn / trần + ghi chú (tên phòng, vật liệu, cos) tại điểm tag phòng, chữ nằm ngang trên bản vẽ.
        /// </summary>
        private void AddRoomOverlay(BlockTableRecord content, ScenarioView view, string overlay, Vector2 origin, double angle, Vector2 min, Vector2 max)
        {
            LayerDefinition roomLayer = _settings.FindLayer(LayerIds.Room) ?? LayerIds.RoomFallback;
            ObjectId hatchLayer = SymbolTables.EnsureLayer(_tr, _db, roomLayer);
            ObjectId textLayer = Layer(LayerIds.Text);
            bool floor = overlay == ViewOverlays.Floor;
            foreach (Room room in ReadRooms())
            {
                Vector2 label = ToLocal(room.Label, origin, angle);
                if (room.LevelId != view.LevelId || room.Boundary.Count < 3
                    || label.X < min.X || label.X > max.X || label.Y < min.Y || label.Y > max.Y)
                {
                    continue;
                }

                FinishPattern? pattern = floor ? ScenarioRules.FloorPattern(room.FloorFinish) : ScenarioRules.CeilingPattern(room.CeilingFinish);
                if (pattern != null)
                {
                    AddPatternHatch(content, room.Points, pattern, angle, hatchLayer, room.Name);
                }

                IReadOnlyList<string> lines = floor ? ScenarioRules.FloorLabel(room) : ScenarioRules.CeilingLabel(room);
                double step = TextHeight * 1.6;
                var up = new Vector2(-Math.Sin(angle), Math.Cos(angle));
                for (int i = 0; i < lines.Count; i++)
                {
                    double offset = (((lines.Count - 1) / 2.0) - i) * step;
                    var text = new DBText
                    {
                        TextString = lines[i],
                        Height = i == 0 ? TextHeight * 1.2 : TextHeight,
                        Rotation = angle,
                        HorizontalMode = TextHorizontalMode.TextCenter,
                        VerticalMode = TextVerticalMode.TextVerticalMid,
                    };
                    Add(content, text, textLayer);
                    text.AlignmentPoint = (room.Label + (up * offset)).ToPoint3d();
                    text.AdjustAlignment(_db);
                }
            }
        }

        /// <summary>Hatch "_USER": lưới ô (nét đôi) hoặc nét song song, góc theo lưới, gốc tại đỉnh đầu của phòng.</summary>
        private void AddPatternHatch(BlockTableRecord block, IReadOnlyList<Vector2> loop, FinishPattern pattern, double angle, ObjectId layer, string roomName)
        {
            var hatch = new Hatch();
            hatch.SetDatabaseDefaults(_db);
            hatch.LayerId = layer;
            block.AppendEntity(hatch);
            _tr.AddNewlyCreatedDBObject(hatch, true);
            hatch.SetByLayer();
            try
            {
                // Đặt góc / khoảng TRƯỚC khi hatch có mẫu → eInvalidInput (pitfalls 25/11, thử 24/12: lát sàn không có ô gạch nào) → gọi SetHatchPattern hai lần.
                hatch.SetHatchPattern(HatchPatternType.UserDefined, "_USER");
                hatch.PatternSpace = pattern.Spacing;
                hatch.PatternDouble = pattern.Kind == FinishPattern.GridKind;
                hatch.PatternAngle = angle;
                hatch.SetHatchPattern(HatchPatternType.UserDefined, "_USER");
                hatch.Associative = false;
                hatch.Origin = loop[0].ToPoint2d();
                var vertices = new Point2dCollection();
                var bulges = new DoubleCollection();
                foreach (Vector2 p in loop)
                {
                    vertices.Add(p.ToPoint2d());
                    bulges.Add(0);
                }

                vertices.Add(loop[0].ToPoint2d());
                bulges.Add(0);
                hatch.AppendLoop(HatchLoopTypes.External | HatchLoopTypes.Polyline, vertices, bulges);
                hatch.EvaluateHatch(true);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Hatch lát sàn / trần phòng " + roomName + ".", ex);
                hatch.Erase();
                Warnings.Add($"Không hatch được phòng \"{roomName}\" (biên lỗi hoặc ô quá nhỏ so với phòng).");
            }
        }

        private IEnumerable<Room> ReadRooms()
        {
            if (_model is null)
            {
                return ScanRooms();
            }

            _model.Rooms ??= ScanRooms();
            return _model.Rooms.Select(r => r.Clone()); // bản sao: người gọi được sửa phòng (len / phào đọc lại) mà không làm bẩn bộ nhớ của bộ sau
        }

        private List<Room> ScanRooms()
        {
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)_tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            var rooms = new List<Room>();
            foreach (ObjectId id in model)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                var reference = (BlockReference)_tr.GetObject(id, OpenMode.ForRead);
                if (reference.ExtensionDictionary.IsNull)
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(_tr, reference);
                if (RoomStorage.IsRoom(envelope))
                {
                    try
                    {
                        // Tag dời / dán (Ctrl+V từ bản vẽ khác — 09/12) mà module Nội thất chưa ghi lại → phòng theo chỗ tag như module Nội thất đọc; không thì bộ triển khai vẽ theo
                        // toạ độ bản vẽ cũ.
                        rooms.Add(RoomPose.Apply(_tr, reference, RoomStorage.Serializer.Unwrap(envelope!)));
                    }
                    catch (System.Exception)
                    {
                        // Dữ liệu phòng hỏng: bỏ qua phòng đó.
                    }
                }
            }

            return rooms;
        }

        private static Vector2 ToLocal(Vector2 p, Vector2 origin, double angle)
        {
            Vector2 d = p - origin;
            double c = Math.Cos(-angle);
            double s = Math.Sin(-angle);
            return new Vector2((d.X * c) - (d.Y * s), (d.X * s) + (d.Y * c));
        }

        private static Vector2 ToWorld(Vector2 p, Vector2 origin, double angle)
        {
            double c = Math.Cos(angle);
            double s = Math.Sin(angle);
            return origin + new Vector2((p.X * c) - (p.Y * s), (p.X * s) + (p.Y * c));
        }
    }
}
