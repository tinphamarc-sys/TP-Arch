using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.DatabaseServices.Filters;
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
    /// Trích đoạn (P2c-4): khung vùng trích trên mặt bằng + khung trích đoạn phóng to. Nội dung trích = bản chép (DeepClone) mọi
    /// nét giao vùng, gói trong block ẩn danh lồng bên trong khung, phóng k lần và cắt (XCLIP) theo vùng; lưới trục cắt theo vùng,
    /// dim trục số thật, tên + tỷ lệ vẽ riêng. Cập nhật = chép lại từ mặt bằng (bám khung vùng nếu người dùng dời).
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        // ---------- Khung vùng trích trên mặt bằng ----------

        internal const string CalloutComment = "TP-Arch: khung vùng trích (thuộc tính TEN_TRICH_DOAN — dữ liệu BIM trên block reference)";
        internal const string DetailComment = "TP-Arch: khung trích đoạn (thuộc tính TEN_BAN_VE / TY_LE — dữ liệu BIM trên block reference)";

        /// <summary>Khung vùng trích: block <c>TPA_VUNG_TD_…</c>, ký hiệu trong vòng tròn là thuộc tính (ADR-0011 I7b).</summary>
        public ObjectId CreateCallout(CalloutBoundary callout, Vector2 center, double angle)
        {
            ObjectId blockId = ToolBlocks.Create(_tr, _db, SymbolObjects.BlockName(SymbolObjects.CalloutPrefix, callout.DetailId), CalloutComment);
            var reference = new BlockReference(center.ToPoint3d(), blockId) { Rotation = angle };
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            DrawCallout(reference, callout);
            EnvelopeStore.Write(_tr, reference, DetailStorage.Callouts.Wrap(callout));
            Fingerprints.Stamp(_tr, reference, SymbolObjects.CalloutBimId(callout.DetailId), BimKinds.Callout);
            return id;
        }

        /// <summary>
        /// Vẽ lại khung vùng trích tại chỗ (chỗ, góc, cỡ, màu, nét sửa trong khối là của người dùng: giữ), ghi dữ liệu + vân tay mới. Khối người dùng tự thay vào → chỉ thay chữ.
        /// </summary>
        public void UpdateCallout(BlockReference reference, CalloutBoundary callout)
        {
            BimFingerprint? stamp = Fingerprints.Read(_tr, reference);
            if (ToolBlocks.Ours(_tr, reference, SymbolObjects.CalloutPrefix, CalloutComment))
            {
                DrawCallout(reference, callout);
            }
            else
            {
                ToolBlocks.SetTexts(_tr, reference, CalloutTexts(callout));
            }

            Save(reference, DetailStorage.Callouts.Wrap(callout), stamp, SymbolObjects.CalloutBimId(callout.DetailId), BimKinds.Callout);
        }

        /// <summary>Khung vùng trích nằm trên mặt bằng → vòng tên theo tỷ lệ của mặt bằng chứa nó (tỷ lệ tầng — B6c).</summary>
        private void DrawCallout(BlockReference reference, CalloutBoundary callout)
        {
            using (AtScale(ScaleAt(reference.Position.ToVector2())))
            {
                Redraw(reference, SymbolObjects.BlockName(SymbolObjects.CalloutPrefix, callout.DetailId), SymbolObjects.CalloutPrefix, CalloutComment,
                    block => FillCalloutAtScale(block, callout), follow: true);
            }
        }

        private static Dictionary<string, string> CalloutTexts(CalloutBoundary callout) => ViewTexts.Apply(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [ViewSymbolAttributeTags.CalloutName] = callout.Name ?? string.Empty,
        }, callout.Texts);

        private Dictionary<string, string> FillCalloutAtScale(BlockTableRecord block, CalloutBoundary callout)
        {
            ObjectId layer = _db.LayerZero; // màu theo bản chèn
            double w = callout.Width / 2;
            double h = callout.Height / 2;
            var rect = EntityFactory.CreatePolyline(
                new[] { new Vector2(-w, -h), new Vector2(w, -h), new Vector2(w, h), new Vector2(-w, h) }, true);
            using (As(FrameShapes.BoxRole))
            {
                Add(block, rect, layer);
            }

            double r = TextHeight * 1.2; // vòng tên trích đoạn (cỡ cũ — bóng trục đổi riêng, ADR-0020)
            Vector2 label = DetailRules.LabelCenter(callout.Width, callout.Height, r);
            using (As(FrameShapes.RingRole))
            {
                Add(block, new Circle(label.ToPoint3d(), Vector3d.ZAxis, r), layer);
            }

            AddAttribute(block, ViewSymbolAttributeTags.CalloutName, "Ký hiệu trích đoạn", label, TextHeight, layer, centered: true);
            return CalloutTexts(callout);
        }

        // ---------- Khung trích đoạn ----------

        /// <summary>Tầng và tỷ lệ của trích đoạn mới, không hỏi (V6).</summary>
        internal void Fill(DetailView view, IEnumerable<DetailView> others)
        {
            view.LevelId = ViewReader.LevelAt(_tr, _db, _project, _base, view.Center) ?? _project.CurrentLevel?.Id ?? string.Empty;
            view.PlanScale = ScaleAt(view.Center);
            view.DetailScale = DetailRules.NewScale(others, view.PlanScale);
        }

        public ObjectId CreateDetail(DetailView view, Point3d position)
        {
            ObjectId blockId = ToolBlocks.Create(_tr, _db, SymbolObjects.BlockName(SymbolObjects.DetailPrefix, view.Id), DetailComment);
            var reference = new BlockReference(position, blockId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            DrawDetail(reference, view);
            EnvelopeStore.Write(_tr, reference, DetailStorage.Details.Wrap(view));
            Fingerprints.Stamp(_tr, reference, view.Id, BimKinds.Detail);
            return id;
        }

        private bool DrawDetail(BlockReference reference, DetailView view, FrameChange change = default) => Redraw(reference, SymbolObjects.BlockName(SymbolObjects.DetailPrefix, view.Id),
            SymbolObjects.DetailPrefix, DetailComment, block => ViewTexts.Apply(FillDetail(block, view, reference.ObjectId), view.Texts), change: change);

        /// <summary>
        /// Bám vùng trích (nếu còn) rồi vẽ lại: nét chép, lưới, dim, tên. Chỗ đặt, góc, cỡ, lật của khung là của người dùng: giữ; khối họ tự thay → chỉ thay chữ.
        /// Kéo một cạnh vùng trích thì khung dài ra ở phía đó, hình đang có đứng yên trên giấy.
        /// </summary>
        /// <param name="hold">False = người dùng vừa dời chính khung này: nó đứng đúng chỗ họ đặt.</param>
        public void UpdateDetail(BlockReference reference, DetailView view, bool hold = true)
        {
            BimFingerprint? stamp = Fingerprints.Read(_tr, reference);
            (Vector2 Center, double Angle, double Width, double Height) drawn = view.Region;
            if (FindBoundary(view) is BlockReference boundary)
            {
                CalloutBoundary callout = DetailStorage.Callouts.Unwrap(EnvelopeStore.Read(_tr, boundary)!);
                view.BoundaryHandle = boundary.Handle.Value; // MIRROR xóa gốc / cắt + dán → handle mới
                view.CenterX = boundary.Position.X;
                view.CenterY = boundary.Position.Y;
                view.Angle = FrameFollow.Angle(boundary.ToPose());
                view.Width = callout.Width * Math.Abs(boundary.ScaleFactors.X);
                view.Height = callout.Height * Math.Abs(boundary.ScaleFactors.Y);
                view.Name = !string.IsNullOrEmpty(callout.Name) ? callout.Name : view.Name;
            }

            if (ToolBlocks.Ours(_tr, reference, SymbolObjects.DetailPrefix, DetailComment))
            {
                Vector2 slide = hold ? FrameSlide.Detail(drawn, view.Region, view.Magnification) : Vector2.Zero;
                if (!DrawDetail(reference, view, new FrameChange(slide, sure: true, hold, FrameSlide.Same(drawn, view.Region), CopiedRole)))
                {
                    Warnings.Add($"{DetailRules.Title(view)}: vùng trích đang trống nên giữ hình cũ. Kéo vùng trích về mặt bằng là vẽ lại.");
                    view.Region = drawn; // số liệu = hình đang thấy
                }
            }
            else
            {
                ToolBlocks.SetTexts(_tr, reference, ViewTexts.Apply(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    [SymbolAttributeTags.Title] = DetailRules.Title(view),
                    [SymbolAttributeTags.Scale] = ViewRules.ScaleText(view.DetailScale),
                }, view.Texts));
            }

            Save(reference, DetailStorage.Details.Wrap(view), stamp, view.Id, BimKinds.Detail);
        }

        /// <summary>Khung vùng trích của trích đoạn: theo handle đã lưu, không còn → tìm lại theo mã trích đoạn.</summary>
        private BlockReference? FindBoundary(DetailView view)
        {
            if (view.BoundaryHandle != 0 && _db.TryGetObjectId(new Handle(view.BoundaryHandle), out ObjectId boundaryId) && !boundaryId.IsErased
                && _tr.GetObject(boundaryId, OpenMode.ForRead) is BlockReference boundary && EnvelopeStore.Read(_tr, boundary) is DataEnvelope data && DetailStorage.IsCallout(data)
                && DetailStorage.Callouts.Unwrap(data).DetailId == view.BoundaryKey)
            {
                return boundary;
            }

            ObjectId found = ViewReader.All(_tr, _db).Callouts.Where(c => c.Callout.DetailId == view.BoundaryKey).Select(c => c.Id).FirstOrDefault();
            return found.IsNull ? null : (BlockReference)_tr.GetObject(found, OpenMode.ForRead);
        }

        /// <summary>
        /// B6c3c (người dùng chốt 17/11 câu 3 + 4): hình phóng k = tỷ lệ khung ÷ tỷ lệ trích đoạn; chữ / bóng trục / dim vẽ theo TỶ LỆ KHUNG (cùng kiểu dim với khung), dim
        /// DIMLFAC = 1 ÷ k → số đúng kích thước thật; chú thích chép từ mặt bằng thu trước khi phóng để sau phóng có cỡ như khung.
        /// </summary>
        private Dictionary<string, string> FillDetail(BlockTableRecord block, DetailView view, ObjectId self)
        {
            using (AtScale(DetailRules.FrameScale(view, LevelScales.Default(_base))))
            {
                return FillDetailAtScale(block, view, self);
            }
        }

        private Dictionary<string, string> FillDetailAtScale(BlockTableRecord block, DetailView view, ObjectId self)
        {
            double k = view.Magnification;
            Vector2 center = view.Center;

            // 1. Nét chép từ mặt bằng: block ẩn danh chứa bản chép (toạ độ thật) → lồng vào khung, phóng k, cắt theo vùng.
            ObjectIdCollection sources = CollectSources(view, self);
            if (sources.Count > 0)
            {
                BlockTableRecord content = NewBlock();
                using (var mapping = new IdMapping())
                {
                    _db.DeepCloneObjects(sources, content.ObjectId, mapping, false);
                    double ratio = DetailRules.CopyRatio(view, ScaleAt(center)); // chú thích của mặt bằng nguồn (tỷ lệ tầng) → cỡ như khung sau khi phóng
                    if (Math.Abs(ratio - 1) > 1e-9)
                    {
                        ScaleCopiedAnnotations(mapping, ratio);
                    }
                }

                var nested = new BlockReference(Point3d.Origin, content.ObjectId);
                nested.SetDatabaseDefaults(_db);
                nested.LayerId = _db.LayerZero; // không theo layer hiện hành (tắt / đóng băng layer đó → mất nét chép)
                Matrix3d toFrame = Matrix3d.Scaling(k, Point3d.Origin)
                    * Matrix3d.Rotation(-view.Angle, Vector3d.ZAxis, Point3d.Origin)
                    * Matrix3d.Displacement(Point3d.Origin - center.ToPoint3d());
                nested.TransformBy(toFrame);
                _tr.AppendTo(block, nested);
                _parts?.Add((nested, CopiedRole));
                Clip(nested, DetailRules.Corners(center, view.Angle, view.Width, view.Height));
            }

            // 2. Lưới cắt theo vùng, dim trục, viền, tên.
            PlacedGrid? placed = PlacedGridAt(center);
            IReadOnlyList<ClippedAxis> axes = placed is null
                ? new List<ClippedAxis>()
                : DetailRules.ClipAxes(placed, center, view.Angle, view.Width, view.Height);
            if (placed is null && AllGrids().Any())
            {
                Warnings.Add($"Trích đoạn {view.Name}: vùng trích không nằm trên lưới trục nào — không vẽ trục / dim.");
            }

            double radius = GridRenderer.BubbleRadius(_settings);
            DetailLayout layout = DetailRules.Layout(view, axes, TextHeight, radius, ViewRules.ScaleText(view.DetailScale));
            ObjectId text = Layer(LayerIds.Text);
            ObjectId axisLayer = Layer(LayerIds.WallAxis);
            ObjectId dimLayer = Layer(LayerIds.Dim);

            using (As("vien"))
            {
                foreach (Segment2 edge in layout.Border)
                {
                    Add(block, EntityFactory.CreateLine(edge), text);
                }
            }

            if (!view.HideAxes)
            {
                for (int i = 0; i < layout.Axes.Count; i++)
                {
                    using (As(AxisRole + layout.Bubbles[i].Name)) // mỗi trục một nét, một bóng
                    {
                        Add(block, EntityFactory.CreateLine(layout.Axes[i]), axisLayer);
                    }
                }

                foreach ((Curve2 arc, string name) in layout.Arcs.Zip(axes.Where(a => a.Arc != null), (arc, axis) => (arc, axis.Name)))
                {
                    using (As("cung/" + name))
                    {
                        Add(block, new Arc(arc.Center.ToPoint3d(), arc.Radius, arc.StartAngle, arc.EndAngle), axisLayer); // trục cung (G4)
                    }
                }

                foreach ((Vector2 bubble, string name) in layout.Bubbles)
                {
                    using (As(BubbleRole + name))
                    {
                        AddGridBubble(block, bubble, name); // ADR-0020: cùng ký hiệu bóng với lưới mặt bằng
                    }
                }
            }

            if (layout.Dims.Count > 0 && !view.HideDims)
            {
                ObjectId style = EnsureDimStyle(_settings.DrawingScale); // kiểu dim của khung (M-Dim_1.<tỷ lệ khung>)
                double factor = DetailRules.DimLengthFactor(view);
                foreach (DimLine dim in layout.Dims)
                {
                    AddDetailDim(block, dim, dimLayer, style, factor);
                }
            }

            return AddTitle(block, layout.Title, text);
        }

        /// <summary>Dim AutoCAD thật trên hình đã phóng: kiểu dim của khung, DIMLFAC = 1 ÷ độ phóng (số = kích thước thật).</summary>
        private void AddDetailDim(BlockTableRecord block, DimLine dim, ObjectId layer, ObjectId style, double lengthFactor)
        {
            var dimension = new RotatedDimension((dim.B - dim.A).Angle, dim.A.ToPoint3d(), dim.B.ToPoint3d(), dim.A.ToPoint3d(), string.Empty, style);
            Add(block, dimension, layer);
            dimension.DimensionStyle = style; // SetDatabaseDefaults (trong Add) đặt về kiểu hiện hành
            dimension.Dimlfac = lengthFactor;
            dimension.Dimtix = true;
            dimension.RecomputeDimensionBlock(true);
        }

        /// <summary>Mọi đối tượng Model giao vùng trích (theo khung bao), trừ lưới / khung tên / trích đoạn / khung vùng trích.</summary>
        private ObjectIdCollection CollectSources(DetailView view, ObjectId self)
        {
            List<Vector2> corners = DetailRules.Corners(view.Center, view.Angle, view.Width, view.Height);
            double minX = corners.Min(p => p.X);
            double minY = corners.Min(p => p.Y);
            double maxX = corners.Max(p => p.X);
            double maxY = corners.Max(p => p.Y);
            var ids = new ObjectIdCollection();
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)_tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (id == self || !(_tr.GetObject(id, OpenMode.ForRead) is Entity entity) || !entity.Visible)
                {
                    continue;
                }

                if (((entity is BlockReference || entity is Polyline) && !entity.ExtensionDictionary.IsNull && EnvelopeStore.Read(_tr, entity) is DataEnvelope data
                    && (ViewReader.IsFrameObject(data) || ViewCategories.ForDataType(data.Type) == ViewCategories.Grid))
                    || TPArch.Cad.AutoCAD.Grids.GridAxisCarrier.IsLeader(entity)) // nét trục Polyline + đường gãy (27/11)
                {
                    continue; // lưới / trục / bóng trục: trích đoạn tự vẽ trục + bóng theo tỷ lệ khung (B6c3c — trước đây chép thêm một bản bị phóng k)
                }

                if (DeployRepresentation.IsRepresentation(entity))
                {
                    continue; // nét rời của bộ triển khai phòng (TK6) — không phải mô hình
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
                if (e.MaxPoint.X < minX || e.MinPoint.X > maxX || e.MaxPoint.Y < minY || e.MinPoint.Y > maxY || FrameShapes.IsSymbolPiece(entity))
                {
                    continue;
                }

                ids.Add(id);
            }

            return ids;
        }

        /// <summary>Lưới trục (block lưới trong Model) có khung bao chứa tâm vùng trích.</summary>
        private PlacedGrid? PlacedGridAt(Vector2 point) => GridEntryAt(point)?.Grid;

        /// <summary>Như <see cref="PlacedGridAt"/>, kèm id block lưới (neo) — tra block nhóm của lưới (ADR-0022).</summary>
        private (ObjectId Id, PlacedGrid Grid)? GridEntryAt(Vector2 point)
        {
            foreach (var entry in AllGrids())
            {
                if (ViewRules.Contains(entry.Grid, GridRenderer.BubbleRadius(_base, entry.Grid), point))
                {
                    return entry;
                }
            }

            return null;
        }

        /// <summary>Block lưới ở Model + trong block nhóm Hệ trục (ADR-0022 — định nghĩa giữ toạ độ thật).</summary>
        private IEnumerable<(ObjectId Id, PlacedGrid Grid)> AllGrids()
        {
            if (_model is null)
            {
                return ScanGrids();
            }

            return _model.Grids ??= ScanGrids().ToList();
        }

        private IEnumerable<(ObjectId Id, PlacedGrid Grid)> ScanGrids()
        {
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in GroupBlockSpaces.ModelEntities(_tr, _db))
            {
                if (id.ObjectClass.IsDerivedFrom(referenceClass) && GridReader.TryRead(_tr, _tr.GetObject(id, OpenMode.ForRead)) is PlacedGrid grid)
                {
                    yield return (id, grid);
                }
            }
        }

        /// <summary>
        /// Khung XCLIP của bản chép (trích đoạn, bản vẽ kịch bản) ẩn hẳn — không hiện, không in (người dùng chốt 24/10: XCLIPFRAME = 0).
        /// Cố ý KHÔNG trả lại giá trị cũ: XCLIPFRAME lưu theo bản vẽ, là thiết lập hiển thị người dùng chọn; chỉ đặt khi khác 0.
        /// </summary>
        private static void HideClipFrame()
        {
            object? value = Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("XCLIPFRAME");
            if (value != null && System.Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture) != 0)
            {
                Autodesk.AutoCAD.ApplicationServices.Application.SetSystemVariable("XCLIPFRAME", 0);
            }
        }

        /// <summary>Đỉnh đường cắt gần nhau hơn số này (đơn vị block, mm) coi là trùng.</summary>
        private const double ClipTolerance = 0.5;

        /// <summary>XCLIP block lồng theo đa giác (toạ độ định nghĩa block — bộ lọc có ma trận đơn vị). Bản chèn cấp ngoài cùng: thêm <see cref="CloneClipped"/>.</summary>
        private void Clip(BlockReference nested, IReadOnlyList<Vector2> polygon)
        {
            HideClipFrame();
            var points = new Point2dCollection();
            foreach (Vector2 p in polygon)
            {
                // Đỉnh trùng liền kề (góc bo của đường bao gặp góc lõm — phòng có hốc cột, thử X5 02/12; cạnh 0,0014 mm — ABC_HOUSE 04/12) → SpatialFilter.Definition báo
                // InvalidInput: bỏ (đường bao đã dọn ở Core `DeployMarkupRules.Tidy`; đây là chặn cuối).
                if (points.Count == 0 || points[points.Count - 1].GetDistanceTo(new Point2d(p.X, p.Y)) > ClipTolerance)
                {
                    points.Add(new Point2d(p.X, p.Y));
                }
            }

            while (points.Count > 3 && points[0].GetDistanceTo(points[points.Count - 1]) <= ClipTolerance)
            {
                points.RemoveAt(points.Count - 1);
            }

            var definition = new SpatialFilterDefinition(points, Vector3d.ZAxis, 0.0, 0.0, 0.0, true);
            var filter = new SpatialFilter { Definition = definition };
            ClipFilters.Attach(_tr, nested, filter); // ngăn ACAD_FILTER liên kết chặt: Ctrl+C / Ctrl+V sang bản vẽ khác không mất khung cắt (08/12)
        }

        /// <summary>
        /// Bản chèn CẤP NGOÀI CÙNG vừa XCLIP (<see cref="Clip"/>) → chép một bản (như lệnh COPY) rồi xóa bản vừa tạo; trả bản chép (mở để ghi).
        /// Đã thử AutoCAD 2021 (12/11, mặt bằng triển khai theo block nhóm — ADR-0022 B4): bộ lọc tạo mới trong phiên có dữ liệu ĐÚNG nhưng bản chèn không cắt (REGEN,
        /// entmod cũng không); bản COPY của nó thì cắt (bộ lọc được chép qua bộ ghi / đọc như lúc mở file). Gán <c>Definition</c> sau khi bộ lọc vào bản vẽ thì cắt được
        /// nhưng AutoCAD thỉnh thoảng sập — không dùng. Block lồng trong block ẩn danh (trích đoạn, kịch bản) không bị (bản chèn ngoài vẽ lại từ đầu).
        /// </summary>
        private Entity CloneClipped(BlockTableRecord space, BlockReference reference)
        {
            var ids = new ObjectIdCollection();
            ids.Add(reference.ObjectId);
            using (var map = new IdMapping())
            {
                _db.DeepCloneObjects(ids, space.ObjectId, map, false);
                ObjectId cloneId = map[reference.ObjectId].Value;
                reference.Erase();
                return (Entity)_tr.GetObject(cloneId, OpenMode.ForWrite);
            }
        }

        /// <summary>Xóa nội dung khung trích đoạn, kể cả block ẩn danh chứa nét chép cũ.</summary>
        private void ClearDetail(BlockTableRecord block)
        {
            var contents = new List<ObjectId>();
            foreach (ObjectId id in block)
            {
                DBObject obj = _tr.GetObject(id, OpenMode.ForWrite, false, true);
                if (obj is BlockReference nested)
                {
                    contents.Add(nested.BlockTableRecord);
                }

                obj.Erase();
            }

            foreach (ObjectId content in contents.Distinct())
            {
                EraseAnonymous(content);
            }
        }

        /// <summary>
        /// Xóa block ẩn danh không còn ai dùng cùng các block ẩn danh lồng bên trong (bản chép kịch bản tỷ lệ riêng có block con: nội dung block nhóm, bộ dim chỉ hình —
        /// B6c3). Còn tham chiếu khác (vd. bản chép đối tác EXPLODE ra Model, bộ dim của Model) / block có tên → giữ.
        /// </summary>
        private void EraseAnonymous(ObjectId recordId)
        {
            var record = (BlockTableRecord)_tr.GetObject(recordId, OpenMode.ForRead);
            if (!record.IsAnonymous || record.IsErased || record.IsLayout || ToolBlocks.CountLiveReferences(record) > 0)
            {
                return;
            }

            record.UpgradeOpen();
            var nested = new List<ObjectId>();
            foreach (ObjectId inner in record)
            {
                DBObject obj = _tr.GetObject(inner, OpenMode.ForWrite, false, true);
                if (obj is BlockReference reference)
                {
                    nested.Add(reference.BlockTableRecord);
                }

                obj.Erase();
            }

            record.Erase();
            foreach (ObjectId child in nested.Distinct())
            {
                EraseAnonymous(child);
            }
        }

        private void AddDim(BlockTableRecord block, DimLine dim, ObjectId layer)
        {
            Vector2 u = (dim.B - dim.A).Normalized();
            Vector2 n = u.PerpendicularLeft();
            double tick = TextHeight * 0.35;
            Add(block, EntityFactory.CreateLine(new Segment2(dim.A - (u * tick), dim.B + (u * tick))), layer);
            foreach (Vector2 p in new[] { dim.A, dim.B })
            {
                Add(block, EntityFactory.CreateLine(new Segment2(p - ((u + n) * tick), p + ((u + n) * tick))), layer);
                Add(block, EntityFactory.CreateLine(new Segment2(p - (n * tick * 1.6), p + (n * tick * 1.6))), layer);
            }

            var text = new DBText
            {
                TextString = dim.Text,
                Height = TextHeight,
                HorizontalMode = TextHorizontalMode.TextCenter,
                VerticalMode = TextVerticalMode.TextVerticalMid,
                Rotation = dim.TextRotation ?? (dim.Vertical ? Math.PI / 2 : 0),
            };
            Add(block, text, layer);
            text.AlignmentPoint = dim.TextAt.ToPoint3d();
            text.AdjustAlignment(_db);
        }
    }
}
