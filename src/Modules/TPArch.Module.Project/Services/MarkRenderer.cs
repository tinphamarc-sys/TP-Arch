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
    /// Tên bản vẽ dưới mặt bằng và ký hiệu cos: block có thuộc tính, dữ liệu nằm trên bản chèn. Vẽ lại chỉ đổi đúng phần đã khác. Chỗ, góc, cỡ, lật, màu, layer, chữ kéo riêng, nét sửa trong khối
    /// (BEDIT) là của người dùng: giữ (AGENTS mục 29, 37). Nét nằm trên layer 0, màu theo bản chèn: đổi màu ký hiệu là thấy ngay.
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        private const string PlanComment = "TP-Arch: tên bản vẽ (thuộc tính TEN_BAN_VE / TY_LE — dữ liệu BIM trên block reference)";

        /// <summary>Khối tên bản vẽ của tool, kể cả khi người dùng đã đổi tên khối.</summary>
        internal static bool IsPlanTitle(BlockTableRecord record) =>
            ToolBlocks.Is(record.Name, SymbolObjects.PlanTitlePrefix) || string.Equals(record.Comments, PlanComment, StringComparison.Ordinal);

        private const string MarkComment = "TP-Arch: ký hiệu cos (thuộc tính COS / TEN_TANG — dữ liệu BIM trên block reference)";

        // ---------- Tên bản vẽ dưới mặt bằng ----------

        public ObjectId CreatePlanView(PlanView view)
        {
            PlanTitleLayout layout = PlanLayout(view, null);
            ObjectId blockId = ToolBlocks.Create(_tr, _db, SymbolObjects.BlockName(SymbolObjects.PlanTitlePrefix, view.Id), PlanComment);
            Dictionary<string, string> texts = FillPlan(blockId, layout);
            var reference = new BlockReference(new Point3d(view.OriginX, view.OriginY, 0), blockId) { Rotation = view.Angle };
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            ToolBlocks.SetAttributes(_tr, reference, texts);
            EnvelopeStore.Write(_tr, reference, ViewStorage.PlanViews.Wrap(view));
            Fingerprints.Stamp(_tr, reference, view.Id, BimKinds.PlanTitle);
            return id;
        }

        /// <summary>
        /// Tên, tỷ lệ theo khung công trình hiện tại. Lưới dời thì tên đi theo; tên người dùng đã dời, xoay, phóng, lật thì giữ đúng chỗ đó so với lưới (<see cref="ViewRules.TitleFollow"/>), lưới
        /// thêm bớt gian cũng không kéo nó đi. Khối người dùng đã tự sửa (BEDIT, khối động, khối khác) → chỉ thay chữ.
        /// </summary>
        public void UpdatePlanView(BlockReference reference, PlanView view)
        {
            BimFingerprint? stamp = Fingerprints.Read(_tr, reference);
            if (GridByHandle(view.GridHandle) is PlacedGrid placed)
            {
                PlanView last = EnvelopeStore.Read(_tr, reference) is DataEnvelope stored && ViewStorage.IsPlanView(stored) ? ViewStorage.PlanViews.Unwrap(stored) : view;
                PlanarMap? follow = ViewRules.TitleFollow(reference.ToPose(), stamp is null ? (BlockPose?)null : BlockPose.Of(stamp),
                    new BlockPose(new Vector2(last.OriginX, last.OriginY), last.Angle), new BlockPose(placed.Origin, placed.Angle));
                if (follow != null)
                {
                    reference = _tr.ForWriting(reference);
                    reference.TransformBy(follow.ToMatrix3d()); // chữ đi theo
                }

                view.OriginX = placed.OriginX;
                view.OriginY = placed.OriginY;
                view.Angle = placed.Angle;
            }

            ObjectId definition = ToolBlocks.DefinitionOf(reference);
            bool old = ((BlockTableRecord)_tr.GetObject(definition, OpenMode.ForRead)).IsAnonymous; // bản vẽ cũ: khối ẩn danh
            bool follows = false;
            PlanTitleLayout? seen = old || !IsTool(definition, SymbolObjects.PlanTitlePrefix) ? null : ReadTitle(definition, out follows);
            bool moved = !reference.ToPose().Near(new BlockPose(new Vector2(view.OriginX, view.OriginY), view.Angle));
            double height = view.DrawnHeight;
            PlanTitleLayout wanted = PlanLayout(view, moved ? seen : null);
            var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [SymbolAttributeTags.Title] = wanted.Title,
                [SymbolAttributeTags.Scale] = wanted.ScaleText,
            };

            if (old || (seen != null && !(follows && seen.SameShape(wanted))))
            {
                AttributeEdits edits = ToolBlocks.MovedAttributes(_tr, reference); // đọc TRƯỚC khi vẽ lại khối
                reference = _tr.ForWriting(reference);
                FillPlan(ToolBlocks.Prepare(_tr, _db, reference, SymbolObjects.BlockName(SymbolObjects.PlanTitlePrefix, view.Id), SymbolObjects.PlanTitlePrefix, PlanComment,
                    ignoreNestedCopies: true), wanted);
                ToolBlocks.SetAttributes(_tr, reference, texts, edits);
                reference.RecordGraphicsModified(true);
            }
            else
            {
                if (seen is null && height > 0 && Math.Abs((view.DrawnHeight / height) - 1) > 1e-9)
                {
                    reference = _tr.ForWriting(reference);
                    reference.TransformBy(Matrix3d.Scaling(view.DrawnHeight / height, Middle(reference))); // khối người dùng tự sửa: đổi tỷ lệ bản vẽ thì phóng tại chỗ
                }

                ToolBlocks.SetTexts(_tr, reference, texts);
            }

            Save(reference, ViewStorage.PlanViews.Wrap(view), stamp, view.Id, BimKinds.PlanTitle);
        }

        /// <summary>Bố cục tên bản vẽ; ghi tỷ lệ, cao chữ đang dùng vào <paramref name="view"/>. <paramref name="keep"/> = hình đang có của tên người dùng đã dời: giữ tâm chữ.</summary>
        private PlanTitleLayout PlanLayout(PlanView view, PlanTitleLayout? keep)
        {
            // B6c: tên + "TL" theo tỷ lệ của tầng; tầng chưa đặt riêng → tỷ lệ ghi riêng trên khung (bản vẽ cũ) → Cài đặt. Bóng trục theo lưới thật (lưới có sửa chưa quét
            // được giữ nguyên tỷ lệ cũ — tên không lệch bóng).
            double scale = LevelScales.Plan(_project, _base, view.LevelId, view.Scale);
            if (LevelScales.Own(_project, view.LevelId) > 0)
            {
                view.Scale = scale; // sửa chữ TY_LE sau đó so với số này (SymbolEditSync)
            }

            string title = ViewRules.PlanTitle(_project, view), scaleText = ViewRules.ScaleText(scale);
            PlacedGrid? grid = GridByHandle(view.GridHandle);
            using (AtScale(scale))
            {
                view.DrawnHeight = TextHeight;
                return keep != null
                    ? ViewRules.PlanTitleAt(keep.TitleCenter, TextHeight, title, scaleText)
                    : ViewRules.PlanTitleLayout(
                        _project.Grid, grid is null ? GridRenderer.BubbleRadius(_settings) : GridRenderer.BubbleRadius(_base, grid), TextHeight, title, scaleText,
                        BottomDimReserve(view.GridHandle)); // dim tự động lòi khỏi bóng trục phía dưới → tên bản vẽ xuống dưới dim
            }
        }

        private Dictionary<string, string> FillPlan(ObjectId blockId, PlanTitleLayout layout)
        {
            Dictionary<string, string> texts = AddTitle((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), layout, _db.LayerZero);
            ToolBlocks.FollowInsert(_tr, blockId, texts: true);
            return texts;
        }

        /// <summary>Tên bản vẽ đang có trong khối. Null = khối có thứ tool không vẽ: người dùng đã mở khối ra sửa.</summary>
        private PlanTitleLayout? ReadTitle(ObjectId blockId, out bool follows)
        {
            var seen = new PlanTitleLayout();
            var lines = new List<Segment2>();
            var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Entity entity in ToolParts(blockId, out follows) ?? Enumerable.Empty<Entity>())
            {
                switch (entity)
                {
                    case Line line:
                        lines.Add(new Segment2(line.StartPoint.ToVector2(), line.EndPoint.ToVector2()));
                        break;
                    case AttributeDefinition text when text.Justify == AttachmentPoint.MiddleCenter && Math.Abs(text.Rotation) < 1e-9 && tags.Add(text.Tag):
                        if (string.Equals(text.Tag, SymbolAttributeTags.Title, StringComparison.OrdinalIgnoreCase))
                        {
                            seen.TitleCenter = text.AlignmentPoint.ToVector2();
                            seen.TitleHeight = text.Height;
                        }
                        else if (string.Equals(text.Tag, SymbolAttributeTags.Scale, StringComparison.OrdinalIgnoreCase))
                        {
                            seen.ScaleCenter = text.AlignmentPoint.ToVector2();
                            seen.ScaleHeight = text.Height;
                        }
                        else
                        {
                            return null;
                        }

                        break;
                    default:
                        return null;
                }
            }

            if (lines.Count != 2 || tags.Count != 2)
            {
                return null;
            }

            seen.Underline = lines[0].Start.Y > lines[1].Start.Y ? lines[0] : lines[1];
            Segment2 second = lines[0].Start.Y > lines[1].Start.Y ? lines[1] : lines[0];
            return ViewRules.IsToolTitle(seen) && second.Start.IsEqualTo(seen.SecondLine.Start, 0.01) && second.End.IsEqualTo(seen.SecondLine.End, 0.01) ? seen : null;
        }

        // ---------- Ký hiệu cos ----------

        public ObjectId CreateMark(LevelMark mark, Point3d position, double rotation)
        {
            if (string.IsNullOrEmpty(mark.Id))
            {
                mark.Id = Guid.NewGuid().ToString("D");
            }

            Dictionary<string, string> texts = MarkTexts(mark);
            mark.Scale = GridAt(position.ToVector2())?.Grid.Scale ?? 0; // tỷ lệ của mặt bằng chứa nó (B6c)
            using (AtScale(mark.Scale))
            {
                ObjectId blockId;
                if (CustomMarkBlock(texts) is ObjectId custom)
                {
                    blockId = custom;
                    mark.DrawnScale = CustomScale;
                }
                else
                {
                    blockId = ToolBlocks.Create(_tr, _db, SymbolObjects.BlockName(SymbolObjects.LevelMarkPrefix, mark.Id), MarkComment);
                    FillMark(blockId, ViewRules.DefaultMark(texts[SymbolAttributeTags.Level], TextHeight));
                    mark.DrawnScale = 1;
                }

                mark.DrawnHeight = TextHeight;
                var reference = new BlockReference(position, blockId) { Rotation = rotation, ScaleFactors = new Scale3d(mark.DrawnScale) };
                reference.SetDatabaseDefaults(_db);
                reference.LayerId = Layer(LayerIds.Text);
                ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
                reference.SetByLayer();
                ToolBlocks.SetAttributes(_tr, reference, texts);
                EnvelopeStore.Write(_tr, reference, ViewStorage.LevelMarks.Wrap(mark));
                Fingerprints.Stamp(_tr, reference, mark.Id, BimKinds.LevelMark);
                return id;
            }
        }

        /// <summary>
        /// Chữ cos theo khung công trình hiện tại; đổi tỷ lệ bản vẽ thì phóng thêm đúng phần chênh, cỡ và lật người dùng đã đặt còn nguyên (<see cref="ViewRules.MarkFactor"/>). Ký hiệu tự vẽ của công
        /// trình → bản chèn của CHÍNH block đó. Mẫu của tool → khối riêng, vẽ lại khi số chữ hay cỡ chữ đổi; người dùng đã tự sửa khối (BEDIT, khối động, khối khác) → chỉ thay chữ.
        /// </summary>
        public void UpdateMark(BlockReference reference, LevelMark mark)
        {
            if (string.IsNullOrEmpty(mark.Id) || ToolBlocks.IsCopy(_tr, _db, reference, o => ViewReader.TryReadMark(_tr, o) != null))
            {
                mark.Id = Guid.NewGuid().ToString("D");
            }

            BimFingerprint? stamp = Fingerprints.Read(_tr, reference);
            double stamped = stamp?.ScaleX ?? reference.ScaleFactors.X;
            Dictionary<string, string> texts = MarkTexts(mark);
            mark.Scale = GridAt(reference.Position.ToVector2())?.Grid.Scale ?? mark.Scale; // ra ngoài mọi mặt bằng: giữ cỡ của mặt bằng vừa rời
            using (AtScale(mark.Scale))
            {
                ObjectId drawn = reference.BlockTableRecord, definition = ToolBlocks.DefinitionOf(reference);
                bool old = ((BlockTableRecord)_tr.GetObject(definition, OpenMode.ForRead)).IsAnonymous;
                bool tool = old || IsTool(definition, SymbolObjects.LevelMarkPrefix);
                double scale = 1;
                AttributeEdits? edits = null;
                bool rebuilt = false;
                if (CustomMarkBlock(texts) is ObjectId custom)
                {
                    scale = CustomScale;
                    if (definition != custom) // khối động: so với định nghĩa gốc, gán lại sẽ đưa mọi tham số về mặc định (I8c)
                    {
                        reference = _tr.ForWriting(reference);
                        reference.BlockTableRecord = custom;
                        rebuilt = true;
                    }
                }
                else
                {
                    bool follows = false;
                    LevelMarkShape? seen = tool && !old ? ReadMark(definition, out follows) : null;
                    LevelMarkShape wanted = ViewRules.DefaultMark(texts[SymbolAttributeTags.Level], TextHeight);
                    if (old || IsTool(definition, SymbolBlocks.MarkPrefix) || (seen != null && !(follows && seen.SameShape(wanted)))) // MarkPrefix: vừa bỏ ký hiệu tự vẽ, về mẫu của tool
                    {
                        edits = tool ? ToolBlocks.MovedAttributes(_tr, reference) : null; // đọc TRƯỚC khi vẽ lại khối
                        reference = _tr.ForWriting(reference);
                        FillMark(ToolBlocks.Prepare(_tr, _db, reference, SymbolObjects.BlockName(SymbolObjects.LevelMarkPrefix, mark.Id), SymbolObjects.LevelMarkPrefix, MarkComment,
                            ignoreNestedCopies: true), wanted);
                        rebuilt = true;
                    }
                    else if (seen is null && mark.DrawnScale > 0)
                    {
                        scale = mark.DrawnHeight > 0 ? mark.DrawnScale * TextHeight / mark.DrawnHeight : mark.DrawnScale; // khối người dùng tự sửa: phóng theo cỡ chữ
                    }
                }

                double factor = ViewRules.MarkFactor(mark, scale, stamped);
                if (factor != 1)
                {
                    reference = _tr.ForWriting(reference);
                    reference.TransformBy(Matrix3d.Scaling(factor, reference.Position)); // chữ đi theo
                }

                if (rebuilt)
                {
                    ToolBlocks.SetAttributes(_tr, reference, texts, edits);
                    ToolBlocks.PurgeUnused(_tr, drawn, SymbolObjects.LevelMarkPrefix);
                    reference.RecordGraphicsModified(true);
                }
                else
                {
                    ToolBlocks.SetTexts(_tr, reference, texts);
                }

                mark.DrawnScale = scale;
                mark.DrawnHeight = TextHeight;
            }

            Save(reference, ViewStorage.LevelMarks.Wrap(mark), stamp, mark.Id, BimKinds.LevelMark);
        }

        /// <summary>Chữ trên ký hiệu: cos, tên tầng.</summary>
        private Dictionary<string, string> MarkTexts(LevelMark mark)
        {
            string? cos = ViewRules.MarkText(_project, mark);
            if (cos is null)
            {
                Warnings.Add("Có ký hiệu cos của tầng đã xóa — ghi \"?\" (xóa hoặc đặt lại ký hiệu đó).");
                cos = "?";
            }

            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [SymbolAttributeTags.Level] = cos,
                [SymbolAttributeTags.LevelName] = _project.Levels.FirstOrDefault(l => l.Id == mark.LevelId)?.Name ?? string.Empty,
            };
        }

        private double CustomScale => LevelMarkSymbol.InsertScale(_project.LevelMarkerScale, _settings.DrawingScale);

        /// <summary>
        /// Block ký hiệu cos tự vẽ của công trình — chỉ dùng khi có thuộc tính chứa "COS" (để chữ cos sửa được); không → mẫu tool. Thuộc tính của nó tên gì (COS…, TEN… / TANG… / NAME…) thì
        /// thêm vào <paramref name="texts"/> theo tên đó.
        /// </summary>
        private ObjectId? CustomMarkBlock(Dictionary<string, string> texts)
        {
            if (string.IsNullOrEmpty(_project.LevelMarkerBlock))
            {
                return null;
            }

            ObjectId symbolId = ToolBlocks.Find(_tr, _db, _project.LevelMarkerBlock); // tên theo mã dự án (27/11)
            if (symbolId.IsNull)
            {
                Warnings.Add($"Không thấy block ký hiệu cos \"{_project.LevelMarkerBlock}\" — dùng mẫu của tool.");
                return null;
            }

            List<string> tags = ((BlockTableRecord)_tr.GetObject(symbolId, OpenMode.ForRead)).Cast<ObjectId>().Select(id => _tr.GetObject(id, OpenMode.ForRead))
                .OfType<AttributeDefinition>().Where(d => !d.Constant).Select(d => d.Tag).ToList();
            if (!tags.Any(t => t.ToUpperInvariant().Contains("COS")))
            {
                Warnings.Add($"Block ký hiệu cos \"{_project.LevelMarkerBlock}\" chưa có thuộc tính COS — dùng mẫu của tool (thêm thuộc tính COS vào block để dùng).");
                return null;
            }

            string cos = texts[SymbolAttributeTags.Level], name = texts[SymbolAttributeTags.LevelName];
            foreach (string tag in tags)
            {
                string upper = tag.ToUpperInvariant();
                if (upper.Contains("COS"))
                {
                    texts[tag] = cos;
                }
                else if (upper.Contains("TEN") || upper.Contains("TANG") || upper.Contains("NAME"))
                {
                    texts[tag] = name;
                }
            }

            return symbolId;
        }

        /// <summary>Mẫu cos của tool: ▽ + nét + thuộc tính COS (hiện) / TEN_TANG (ẩn).</summary>
        private void FillMark(ObjectId blockId, LevelMarkShape shape)
        {
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite);
            Vector2 a = shape.Triangle[0];
            Vector2 b = shape.Triangle[1];
            Vector2 c = shape.Triangle[2];
            Add(block, new Solid(a.ToPoint3d(), b.ToPoint3d(), c.ToPoint3d(), c.ToPoint3d()), _db.LayerZero);
            foreach (Segment2 line in shape.Lines)
            {
                Add(block, EntityFactory.CreateLine(line), _db.LayerZero);
            }

            AddAttribute(block, SymbolAttributeTags.Level, "Cos (vd. +3.600)", shape.TextPosition, shape.TextHeight, _db.LayerZero, centered: false);
            ToolBlocks.AddAttributeDefinitions(_tr, _db, blockId, new[] { (SymbolAttributeTags.LevelName, "Tên tầng") }, Point3d.Origin);
            ToolBlocks.FollowInsert(_tr, blockId, texts: true);
        }

        /// <summary>Ký hiệu cos đang có trong khối. Null = khối có thứ tool không vẽ: người dùng đã mở khối ra sửa.</summary>
        private LevelMarkShape? ReadMark(ObjectId blockId, out bool follows)
        {
            var seen = new LevelMarkShape();
            foreach (Entity entity in ToolParts(blockId, out follows) ?? Enumerable.Empty<Entity>())
            {
                switch (entity)
                {
                    case Solid solid when seen.Triangle.Count == 0:
                        for (short i = 0; i < 3; i++)
                        {
                            seen.Triangle.Add(solid.GetPointAt(i).ToVector2());
                        }

                        break;
                    case Line line:
                        seen.Lines.Add(new Segment2(line.StartPoint.ToVector2(), line.EndPoint.ToVector2()));
                        break;
                    case AttributeDefinition text when seen.TextHeight == 0 && text.Justify == AttachmentPoint.BaseLeft && Math.Abs(text.Rotation) < 1e-9
                        && string.Equals(text.Tag, SymbolAttributeTags.Level, StringComparison.OrdinalIgnoreCase):
                        seen.TextPosition = text.Position.ToVector2();
                        seen.TextHeight = text.Height;
                        break;
                    case AttributeDefinition name when string.Equals(name.Tag, SymbolAttributeTags.LevelName, StringComparison.OrdinalIgnoreCase):
                        break;
                    default:
                        return null;
                }
            }

            return ViewRules.IsToolMark(seen) ? seen : null;
        }

        // ---------- Chung ----------

        /// <summary>
        /// Nét, chữ trong khối, khi cả khối còn nguyên kiểu tool vẽ: chung một layer, màu theo layer (bản vẽ trước 26/12) hoặc theo bản chèn (<paramref name="follows"/>). Có nét khác kiểu = người
        /// dùng đã đổi màu, layer trong khối → null.
        /// </summary>
        private List<Entity>? ToolParts(ObjectId blockId, out bool follows)
        {
            var parts = new List<Entity>();
            follows = true;
            foreach (ObjectId id in (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead))
            {
                if (id.IsErased || !(_tr.GetObject(id, OpenMode.ForRead) is Entity entity))
                {
                    continue;
                }

                if (entity is AttributeDefinition hidden && hidden.Invisible)
                {
                    parts.Add(entity);
                    continue;
                }

                bool byInsert = entity.Color.IsByBlock && entity.LayerId == _db.LayerZero;
                if ((!byInsert && !entity.Color.IsByLayer) || (parts.Count > 0 && parts.FirstOrDefault(p => !(p is AttributeDefinition a && a.Invisible)) is Entity first && first.LayerId != entity.LayerId))
                {
                    return null;
                }

                follows &= byInsert;
                parts.Add(entity);
            }

            return parts;
        }

        private bool IsTool(ObjectId blockId, string prefix) => ToolBlocks.Is(((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead)).Name, prefix);

        private static Point3d Middle(BlockReference reference)
        {
            try
            {
                Extents3d box = reference.GeometricExtents;
                return box.MinPoint + ((box.MaxPoint - box.MinPoint) / 2);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return reference.Position;
            }
        }

        /// <summary>Ghi dữ liệu, vân tay = hiện trạng, layer theo ⚙ Tiêu chuẩn (người dùng đã chuyển layer → để yên). Đang đúng rồi thì không ghi (AGENTS mục 33).</summary>
        private void Save(BlockReference reference, DataEnvelope data, BimFingerprint? stamp, string id, string kind)
        {
            if (!string.Equals(EnvelopeStore.Read(_tr, reference)?.Payload, data.Payload, StringComparison.Ordinal))
            {
                EnvelopeStore.Write(_tr, _tr.ForWriting(reference), data);
            }

            ObjectId layer = Layer(LayerIds.Text);
            if (stamp is null || stamp.BimId != id || stamp.Handle != reference.Handle.Value || !Fingerprints.OnLayer(_tr, reference, layer)
                || ChangeScanner.Diff(stamp, Fingerprints.Capture(_tr, reference, id, kind)).Count > 0)
            {
                Fingerprints.StampOnLayer(_tr, _tr.ForWriting(reference), id, kind, layer);
            }
        }
    }
}
