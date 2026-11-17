using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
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
            string levelName = _project.Levels.FirstOrDefault(l => l.Id == view.LevelId)?.Name ?? string.Empty;
            string title = ScenarioRules.Title(view, template, levelName);
            PlacedGrid? source = ScenarioSource(view, out long gridHandle);
            double radius = GridRenderer.BubbleRadius(_base, source); // vùng chép ôm bóng trục của mặt bằng nguồn (tỷ lệ tầng — B6c)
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

                ObjectIdCollection ids = CollectScenarioSources(template, origin, angle, min, max, self, gridHandle);
                if (ids.Count > 0)
                {
                    using (var mapping = new IdMapping())
                    {
                        _db.DeepCloneObjects(ids, content.ObjectId, mapping, false);
                    }
                }

                var nested = new BlockReference(Point3d.Origin, content.ObjectId);
                nested.SetDatabaseDefaults(_db);
                nested.LayerId = _db.LayerZero;
                nested.TransformBy(Matrix3d.Rotation(-angle, Vector3d.ZAxis, Point3d.Origin)
                    * Matrix3d.Displacement(Point3d.Origin - origin.ToPoint3d()));
                _tr.AppendTo(block, nested);
                Clip(nested, corners);
            }

            double scale = view.Scale > 0 ? view.Scale : _settings.DrawingScale;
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
        private ObjectIdCollection CollectScenarioSources(ViewTemplate template, Vector2 origin, double angle, Vector2 min, Vector2 max, ObjectId self, long gridHandle)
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
                    category = TPArch.Cad.AutoCAD.Walls.WallEntities.RegionTag(entity) != null ? ViewCategories.Walls : EntityCategory(entity);
                }

                if (category.Length == 0 || !template.Includes(category))
                {
                    continue;
                }

                // Bộ dim / tag tự động của ĐÚNG mặt bằng nguồn: lấy theo lưới — khung bao của bộ vừa vẽ lại trong cùng lượt ⟳ có thể chưa có
                // (người dùng 24/10: dời bản vẽ kịch bản rồi ⟳ → mất dim). Bộ của mặt bằng khác: bỏ.
                if (gridHandle != 0 && (AnnotationStorage.IsDimSet(envelope) || AnnotationStorage.IsTagSet(envelope) || AnnotationStorage.IsTagItem(envelope)))
                {
                    if (SetGrid(envelope!) == gridHandle)
                    {
                        ids.Add(id);
                    }

                    continue;
                }

                Extents3d? bounds;
                try
                {
                    bounds = entity.Bounds;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    continue;
                }

                if (!bounds.HasValue)
                {
                    continue;
                }

                Extents3d e = bounds.Value;
                Vector2[] local =
                {
                    ToLocal(new Vector2(e.MinPoint.X, e.MinPoint.Y), origin, angle),
                    ToLocal(new Vector2(e.MaxPoint.X, e.MinPoint.Y), origin, angle),
                    ToLocal(new Vector2(e.MaxPoint.X, e.MaxPoint.Y), origin, angle),
                    ToLocal(new Vector2(e.MinPoint.X, e.MaxPoint.Y), origin, angle),
                };
                if (local.Max(p => p.X) < min.X || local.Min(p => p.X) > max.X || local.Max(p => p.Y) < min.Y || local.Min(p => p.Y) > max.Y)
                {
                    continue;
                }

                ids.Add(id);
            }

            return ids;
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
                hatch.PatternAngle = angle;
                hatch.PatternSpace = pattern.Spacing;
                hatch.PatternDouble = pattern.Kind == FinishPattern.GridKind;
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
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                hatch.Erase();
                Warnings.Add($"Không hatch được phòng \"{roomName}\" (biên lỗi hoặc ô quá nhỏ so với phòng).");
            }
        }

        private IEnumerable<Room> ReadRooms()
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
                        rooms.Add(RoomStorage.Serializer.Unwrap(envelope!));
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
