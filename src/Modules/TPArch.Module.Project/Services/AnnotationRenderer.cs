using System;
using System.Collections.Generic;
using System.Globalization;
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
using TPArch.Core.Walls;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Chú thích tự động của một mặt bằng (R6b, spec docs/specs/project/annotations.md): bộ dim (3 lớp mỗi phía, dim AutoCAD thật theo
    /// kiểu dim TPA_DIM_&lt;tỷ lệ&gt;) và bộ tag (mã kiểu tường có khung, mã kiểu cửa). Block đặt tại gốc + góc của lưới, nội dung toạ độ lưới,
    /// đọc tường thuộc lưới đó (tâm nằm trong khung bao lưới). ⟳ = vẽ lại, bám lưới nếu người dùng dời mặt bằng.
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        /// <summary>Lưới có khung bao chứa điểm (toàn cục), kèm id block lưới.</summary>
        public (ObjectId Id, AxisGrid Grid)? GridAt(Vector2 point)
        {
            double radius = GridRenderer.BubbleRadius(_settings);
            foreach (var entry in AllGrids())
            {
                if (ViewRules.Contains(entry.Grid, radius, entry.Grid.Origin, entry.Grid.Angle, point))
                {
                    return entry;
                }
            }

            return null;
        }

        /// <summary>Mọi block lưới cấp ngoài cùng của Model.</summary>
        public List<(ObjectId Id, AxisGrid Grid)> PlanGrids() => AllGrids().ToList();

        public ObjectId CreateAnnotation(AnnotationSet set, bool dims, AxisGrid placed)
        {
            BlockTableRecord block = NewBlock();
            var reference = new BlockReference(placed.Origin.ToPoint3d(), block.ObjectId) { Rotation = placed.Angle };
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(dims ? LayerIds.Dim : LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            FillAnnotation(block, set, dims, placed);
            EnvelopeStore.Write(_tr, reference, (dims ? AnnotationStorage.DimSets : AnnotationStorage.TagSets).Wrap(set));
            return id;
        }

        /// <summary>Vẽ lại theo mô hình + bám vị trí / góc lưới. Lưới đã xóa → giữ nguyên + cảnh báo.</summary>
        public void UpdateAnnotation(BlockReference reference, AnnotationSet set, bool dims)
        {
            AxisGrid? placed = GridByHandle(set.GridHandle);
            if (placed is null)
            {
                Warnings.Add((dims ? "Bộ dim" : "Bộ tag") + " tự động: lưới trục của mặt bằng đã bị xóa — xóa bộ này hoặc tạo lại.");
                return;
            }

            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForWrite);
            int users = block.GetBlockReferenceIds(true, false).Cast<ObjectId>().Count(i => !i.IsErased);
            if (users > 1)
            {
                block = NewBlock();
                reference.BlockTableRecord = block.ObjectId;
            }
            else
            {
                Clear(block);
            }

            reference.Position = placed.Origin.ToPoint3d();
            reference.Rotation = placed.Angle;
            reference.ScaleFactors = new Scale3d(1);
            FillAnnotation(block, set, dims, placed);
            EnvelopeStore.Write(_tr, reference, (dims ? AnnotationStorage.DimSets : AnnotationStorage.TagSets).Wrap(set));
            reference.RecordGraphicsModified(true);
        }

        private void FillAnnotation(BlockTableRecord block, AnnotationSet set, bool dims, AxisGrid placed)
        {
            AxisGrid local = placed.Clone();
            local.OriginX = 0;
            local.OriginY = 0;
            local.Angle = 0;
            List<Wall> walls = PlanWalls(placed);
            if (dims)
            {
                FillDims(block, set, local, walls);
            }
            else
            {
                FillTags(block, walls, set);
            }
        }

        private void FillDims(BlockTableRecord block, AnnotationSet set, AxisGrid local, List<Wall> walls)
        {
            double scale = _settings.DrawingScale > 0 ? _settings.DrawingScale : 100;
            List<SectionSolid> solids = walls.SelectMany(SectionSolids.FromWall).ToList();
            double space = _settings.Dim.Spacing(scale);
            List<DimChain> chains = AnnotationRules.DimChains(local, solids, space, set.Sides);
            ObjectId style = EnsureDimStyle(scale);
            ObjectId layer = Layer(LayerIds.Dim);
            double foot = 2.5 * scale; // chân đường gióng: 2,5 mm giấy về phía công trình
            double t = TextHeight;
            DimSideValues need = AnnotationRules.RequiredOverhangs(local, chains, space);
            DimOverhangNeeds.Raise(need);
            bool shortSide = (need.Bottom ?? 0) > local.BottomOverhang + AnnotationRules.Merge || (need.Top ?? 0) > local.TopOverhang + AnnotationRules.Merge
                || (need.Left ?? 0) > local.LeftOverhang + AnnotationRules.Merge || (need.Right ?? 0) > local.RightOverhang + AnnotationRules.Merge;
            if (shortSide)
            {
                Warnings.Add("Dim tự động: đoạn thò trục chưa đủ để dim nằm trong bóng trục — chạy lại ⊢ Dim tự động để tool tự chỉnh đoạn thò.");
            }

            foreach (DimChain chain in chains)
            {
                // Chữ "trên" đường dim theo DIMTAD: dim ngang → +Y, dim đứng (xoay 90°) → −X.
                Vector2 up = chain.Horizontal ? new Vector2(0, 1) : new Vector2(-1, 0);
                List<(double At, int Row)> texts = AnnotationRules.DimTextPositions(chain.Stations, t);
                for (int i = 0; i + 1 < chain.Stations.Count; i++)
                {
                    double a = chain.Stations[i];
                    double b = chain.Stations[i + 1];
                    double mid = (a + b) / 2;
                    double footAt = chain.Line + (chain.Toward * foot);
                    RotatedDimension dimension = chain.Horizontal
                        ? new RotatedDimension(0, new Point3d(a, footAt, 0), new Point3d(b, footAt, 0), new Point3d(mid, chain.Line, 0), string.Empty, style)
                        : new RotatedDimension(Math.PI / 2, new Point3d(footAt, a, 0), new Point3d(footAt, b, 0), new Point3d(chain.Line, mid, 0), string.Empty, style);
                    Add(block, dimension, layer);
                    dimension.DimensionStyle = style; // SetDatabaseDefaults (trong Add) đã đặt về kiểu dim hiện hành
                    (double at, int row) = texts[i];
                    if (row > 0 || Math.Abs(at - mid) > AnnotationRules.Merge)
                    {
                        // Đoạn ngắn: số đặt ra ngoài / lên hàng 2 (AnnotationRules.DimTextPositions), không kèm leader, không dời đường dim.
                        Vector2 onLine = chain.Horizontal ? new Vector2(at, chain.Line) : new Vector2(chain.Line, at);
                        Vector2 position = onLine + (up * ((0.8 * scale) + (t / 2) + (row * t * 1.2)));
                        dimension.Dimtmove = 2;
                        dimension.TextPosition = position.ToPoint3d();
                    }
                }
            }
        }

        private void FillTags(BlockTableRecord block, List<Wall> walls, AnnotationSet set)
        {
            List<WallType> wallTypes = ReadWallTypes();
            List<DoorType> doorTypes = ReadDoorTypes();
            ObjectId wallLayer = Layer(LayerIds.WallTag);
            ObjectId doorLayer = Layer(LayerIds.DoorTag);
            double t = TextHeight;

            // Tag tường theo mặt tường liền (Đầy đủ / Gọn, spec tags-v2 T1); ghi chú của kiểu Gọn nằm ở khung mặt bằng (TagNote).
            if (set.TagsWalls)
            {
                foreach (TagPlacement tag in AnnotationRules.WallTags(walls, w => WallCode(w, wallTypes), t, set.TagMode).Tags)
                {
                    AddTag(block, tag, wallLayer);
                }
            }

            foreach (Wall wall in set.TagsDoors ? walls : new List<Wall>())
            {
                foreach (TagPlacement door in AnnotationRules.DoorTags(wall, o =>
                    DoorTypeRules.Find(doorTypes, o.TypeId)?.Code ?? (string.IsNullOrWhiteSpace(o.Name) ? string.Empty : o.Name), t))
                {
                    AddTag(block, door, doorLayer);
                }
            }
        }

        private void AddTag(BlockTableRecord block, TagPlacement tag, ObjectId layer)
        {
            double t = TextHeight;
            var text = new DBText
            {
                TextString = tag.Text,
                Height = t,
                Rotation = tag.Rotation,
                HorizontalMode = TextHorizontalMode.TextCenter,
                VerticalMode = TextVerticalMode.TextVerticalMid,
            };
            Add(block, text, layer);
            text.AlignmentPoint = tag.At.ToPoint3d();
            text.AdjustAlignment(_db);
            if (!tag.Boxed)
            {
                return;
            }

            double halfW = (ViewRules.EstimateWidth(tag.Text, t) / 2) + (t * 0.4);
            double halfH = t * 0.8;
            var u = new Vector2(Math.Cos(tag.Rotation), Math.Sin(tag.Rotation));
            Vector2 n = u.PerpendicularLeft();
            var corners = new[]
            {
                tag.At - (u * halfW) - (n * halfH), tag.At + (u * halfW) - (n * halfH),
                tag.At + (u * halfW) + (n * halfH), tag.At - (u * halfW) + (n * halfH),
            };
            Add(block, EntityFactory.CreatePolyline(corners, true), layer);
        }

        /// <summary>Kiểu dim của tool theo tỷ lệ: chữ 2,5 mm trên đường dim, gạch chéo 1 mm, số nguyên mm, chữ theo kiểu chữ hiện hành.</summary>
        private ObjectId EnsureDimStyle(double scale)
        {
            string name = "TPA_DIM_" + scale.ToString("0.##", CultureInfo.InvariantCulture);
            var table = (DimStyleTable)_tr.GetObject(_db.DimStyleTableId, OpenMode.ForRead);
            if (table.Has(name))
            {
                return table[name];
            }

            var style = new DimStyleTableRecord
            {
                Name = name,
                Dimscale = scale,
                Dimtxt = 2.5,
                Dimtsz = 1.0,
                Dimasz = 1.0,
                Dimdle = 1.0,
                Dimexo = 0.6,
                Dimexe = 1.2,
                Dimgap = 0.8,
                Dimdec = 0,
                Dimtad = 1,
                Dimtih = false,
                Dimtoh = false,
                Dimlunit = 2,
                Dimzin = 8,
                Dimtxsty = _db.Textstyle,
            };
            table.UpgradeOpen();
            ObjectId id = table.Add(style);
            _tr.AddNewlyCreatedDBObject(style, true);
            return id;
        }

        /// <summary>Tường có tâm (đoạn đầu) nằm trong khung bao của lưới — đổi sang toạ độ lưới.</summary>
        private List<Wall> PlanWalls(AxisGrid placed)
        {
            var result = new List<Wall>();
            double radius = GridRenderer.BubbleRadius(_settings);
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)_tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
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
                if (!WallStorage.IsWall(envelope))
                {
                    continue;
                }

                Wall wall;
                try
                {
                    wall = WallStorage.Serializer.Unwrap(envelope!);
                }
                catch (System.Exception)
                {
                    continue;
                }

                List<SectionSolid> solids = SectionSolids.FromWall(wall);
                if (solids.Count == 0 || !ViewRules.Contains(placed, radius, placed.Origin, placed.Angle, solids[0].Centroid))
                {
                    continue;
                }

                Wall local = WallStorage.Clone(wall);
                local.Path = wall.Path.Select(v =>
                {
                    Vector2 p = ToLocal(new Vector2(v.X, v.Y), placed.Origin, placed.Angle);
                    return new WallVertex(p.X, p.Y, v.Bulge);
                }).ToList();
                result.Add(local);
            }

            return result;
        }

        /// <summary>
        /// Khoảng chừa dưới lưới cho dim tự động phía dưới của mặt bằng có lưới <paramref name="gridHandle"/> (toạ độ lưới, mm) — để tên
        /// bản vẽ không đè lên dim. 0 nếu lưới chưa có bộ dim hoặc bộ dim không có phía dưới.
        /// </summary>
        /// <summary>
        /// Ghi chú dưới tên bản vẽ của mặt bằng có lưới <paramref name="gridHandle"/>: bộ tag kiểu Gọn → "Tường không ghi ký hiệu là …";
        /// không có bộ tag / kiểu Đầy đủ / không có tường → rỗng.
        /// </summary>
        internal string TagNote(long gridHandle)
        {
            AxisGrid? placed = GridByHandle(gridHandle);
            AnnotationSet? set = placed is null
                ? null
                : ViewReader.All(_tr, _db).TagSets.Select(s => s.Set).FirstOrDefault(s => s.GridHandle == gridHandle && s.TagsWalls);
            if (set is null || TagModes.IsFull(set.TagMode))
            {
                return string.Empty;
            }

            List<WallType> wallTypes = ReadWallTypes();
            return AnnotationRules.WallTags(PlanWalls(placed!), w => WallCode(w, wallTypes), TextHeight, set.TagMode).Note;
        }

        /// <summary>Mã tag của tường: mã kiểu; kiểu đã xóa / chưa có kiểu → "T" + dày.</summary>
        private static string WallCode(Wall wall, List<WallType> wallTypes) =>
            WallTypeRules.Find(wallTypes, wall.TypeId)?.Code ?? "T" + wall.Thickness.ToString("0.#", CultureInfo.InvariantCulture);

        /// <summary>Đoạn thò trục vừa khít dim từng phía, lớn nhất trong các bộ dim đã vẽ bằng renderer này (mm; null = phía không có dim).</summary>
        internal DimSideValues DimOverhangNeeds { get; } = new DimSideValues();

        internal double BottomDimReserve(long gridHandle)
        {
            AxisGrid? placed = GridByHandle(gridHandle);
            AnnotationSet? set = placed is null
                ? null
                : ViewReader.All(_tr, _db).DimSets.Select(s => s.Set).FirstOrDefault(s => s.GridHandle == gridHandle);
            if (set is null || (set.Sides ?? DimSides.All).IndexOf(DimSides.Bottom, StringComparison.OrdinalIgnoreCase) < 0)
            {
                return 0;
            }

            AxisGrid local = placed!.Clone();
            local.OriginX = 0;
            local.OriginY = 0;
            local.Angle = 0;
            double radius = GridRenderer.BubbleRadius(_settings);
            List<SectionSolid> solids = PlanWalls(placed).SelectMany(SectionSolids.FromWall).ToList();
            double scale = _settings.DrawingScale > 0 ? _settings.DrawingScale : 100;
            List<DimChain> chains = AnnotationRules.DimChains(local, solids, _settings.Dim.Spacing(scale), set.Sides);
            (Vector2 gmin, _) = ViewRules.GridBounds(local, radius);
            return AnnotationRules.BottomReserve(chains, gmin.Y, TextHeight);
        }

        private AxisGrid? GridByHandle(long handle)
        {
            if (handle == 0 || !_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
            {
                return null;
            }

            return GridReader.TryRead(_tr, _tr.GetObject(id, OpenMode.ForRead));
        }

        private List<WallType> ReadWallTypes()
        {
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(_tr, _db, WallTypeStorage.Key);
            if (envelope != null && string.Equals(envelope.Type, WallTypeStorage.DataType, StringComparison.Ordinal))
            {
                try
                {
                    List<WallType> types = WallTypeStorage.Serializer.Unwrap(envelope).Types;
                    if (types.Count > 0)
                    {
                        return types;
                    }
                }
                catch (System.Exception)
                {
                    // Hỏng / bản mới hơn: mặc định.
                }
            }

            return WallTypeRules.Defaults(_settings);
        }

        private List<DoorType> ReadDoorTypes()
        {
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(_tr, _db, DoorTypeStorage.Key);
            if (envelope != null && string.Equals(envelope.Type, DoorTypeStorage.DataType, StringComparison.Ordinal))
            {
                try
                {
                    List<DoorType> types = DoorTypeStorage.Serializer.Unwrap(envelope).Types;
                    if (types.Count > 0)
                    {
                        return types;
                    }
                }
                catch (System.Exception)
                {
                    // Hỏng / bản mới hơn: mặc định.
                }
            }

            return DoorTypeRules.Defaults(_settings);
        }
    }
}
