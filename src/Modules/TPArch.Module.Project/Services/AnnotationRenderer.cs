using System;
using System.Collections.Generic;
using System.Globalization;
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
using TPArch.Core.Walls;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Chú thích tự động của một mặt bằng (R6b, spec docs/specs/project/annotations.md): bộ dim (3 lớp mỗi phía, dim AutoCAD thật theo
    /// kiểu dim mẫu M-Dim_1.&lt;tỷ lệ&gt;) và bộ tag (mã kiểu tường có khung, mã kiểu cửa — TagRenderer.cs). Block đặt tại gốc + góc của lưới, nội dung toạ độ lưới,
    /// đọc tường thuộc lưới đó (tâm nằm trong khung bao lưới). ⟳ = vẽ lại, bám lưới nếu người dùng dời mặt bằng.
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        /// <summary>Lưới có khung bao chứa điểm (toàn cục), kèm id block lưới.</summary>
        public (ObjectId Id, PlacedGrid Grid)? GridAt(Vector2 point)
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

        /// <summary>Mọi block lưới cấp ngoài cùng của Model.</summary>
        public List<(ObjectId Id, PlacedGrid Grid)> PlanGrids() => AllGrids().ToList();

        public ObjectId CreateAnnotation(AnnotationSet set, bool dims, PlacedGrid placed)
        {
            BlockTableRecord block = NewBlock();
            var reference = new BlockReference(placed.Origin.ToPoint3d(), block.ObjectId) { Rotation = placed.Angle };
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(dims ? LayerIds.Dim : LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            if (dims)
            {
                FillDims(block, set, placed);
                EnvelopeStore.Write(_tr, reference, AnnotationStorage.DimSets.Wrap(set));
            }
            else
            {
                UpdateTags(reference, set, placed, again: true); // block bộ tag để trống: tag đặt riêng ngoài Model (ADR-0010)
            }

            return id;
        }

        /// <summary>
        /// Bộ dim CHỈ HÌNH (không dữ liệu bộ dim) vẽ vào <paramref name="owner"/> theo tỷ lệ <see cref="PlacedGrid.Scale"/> của <paramref name="placed"/> — bản chép có tỷ lệ
        /// riêng (kịch bản B6c3). Trả đoạn thò trục cần cho dim ở tỷ lệ đó (người gọi vẽ lưới chỉ hình theo) — không cảnh báo "chạy lại Dim tự động".
        /// </summary>
        internal GridOverhangNeeds AddPlainDims(BlockTableRecord owner, AnnotationSet set, PlacedGrid placed)
        {
            BlockTableRecord block = NewBlock();
            var reference = new BlockReference(placed.Origin.ToPoint3d(), block.ObjectId) { Rotation = placed.Angle };
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Dim);
            _tr.AppendTo(owner, reference);
            reference.SetByLayer();
            var needs = new GridOverhangNeeds();
            _plainDimNeeds = needs;
            try
            {
                FillDims(block, set, placed);
            }
            finally
            {
                _plainDimNeeds = null;
            }

            return needs;
        }

        /// <summary>Đang vẽ bộ dim chỉ hình (<see cref="AddPlainDims"/>): đoạn thò cần ghi vào đây, không vào <see cref="DimOverhangNeeds"/>, không cảnh báo.</summary>
        private GridOverhangNeeds? _plainDimNeeds;

        /// <summary>Vẽ lại theo mô hình + bám vị trí / góc lưới. Lưới đã xóa → giữ nguyên + cảnh báo.</summary>
        /// <param name="again">Người dùng vừa bấm nút tag: tag đã xóa hiện lại.</param>
        public void UpdateAnnotation(BlockReference reference, AnnotationSet set, bool dims, bool again = false)
        {
            PlacedGrid? placed = GridByHandle(set.GridHandle);
            if (placed is null)
            {
                if (dims || HasTags(set))
                {
                    Warnings.Add(dims ? "Bộ dim tự động: lưới trục của mặt bằng đã bị xóa — xóa bộ này hoặc tạo lại."
                        : "Tag tường: lưới trục của mặt bằng đã bị xóa nên tag không theo tường nữa — vẽ lại lưới rồi bấm Tag tường.");
                }
                else
                {
                    _tr.ForWriting(reference).Erase(); // cả mặt bằng đã xóa, chỉ còn khối rỗng không ai thấy
                }

                return;
            }

            if (!dims)
            {
                UpdateTags(reference, set, placed, again);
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
            FillDims(block, set, placed);
            EnvelopeStore.Write(_tr, reference, AnnotationStorage.DimSets.Wrap(set));
            reference.RecordGraphicsModified(true);
        }

        private void FillDims(BlockTableRecord block, AnnotationSet set, PlacedGrid placed)
        {
            using (AtScale(placed.Scale)) // B6c: dim theo tỷ lệ của lưới (= tỷ lệ tầng)
            {
                FillDims(block, set, placed.System, PlanWalls(placed)); // G2b: theo nhóm song song (lưới vuông góc: y hệt trước)
            }
        }

        private void FillDims(BlockTableRecord block, AnnotationSet set, GridSystem local, List<Wall> walls)
        {
            double scale = _settings.DrawingScale > 0 ? _settings.DrawingScale : 100;
            List<SectionSolid> solids = walls.SelectMany(SectionSolids.FromWallFinished).ToList(); // dim tới mặt lớp vữa (24/11)
            double space = _settings.Dim.Spacing(scale);
            var options = new GridLayoutOptions { Tolerances = _settings.Grid };
            List<DimChain> chains = AnnotationRules.DimChains(local, solids, space, set.Sides, options);
            List<FanDim> fans = AnnotationRules.FanDims(local, space, options); // G4: quạt = dim góc, cung = dim bán kính
            if (local.Axes.Any(a => string.IsNullOrEmpty(a.Group)))
            {
                Warnings.Add("Dim tự động: trục lẻ (trục phụ, trục xoay quanh nút, nét CAD lẻ) không có dim — dim tay nếu cần.");
            }

            ObjectId style = EnsureDimStyle(scale);
            ObjectId layer = Layer(LayerIds.Dim);
            double foot = space; // chân đường gióng dài 1 × dimspace về phía công trình (người dùng 24/10)
            double t = DimStyles.TextHeight(_tr, style, TextHeight); // cỡ chữ THẬT của kiểu dim (kiểu có sẵn trong bản vẽ có thể khác mẫu)
            GridOverhangNeeds need = AnnotationRules.RequiredAxisOverhangs(local, chains, space, options);
            AnnotationRules.RequiredFanOverhangs(local, fans, space, need, options);
            if (_plainDimNeeds != null)
            {
                _plainDimNeeds.Raise(need);
            }
            else
            {
                DimOverhangNeeds.Raise(need);
            }

            if (_plainDimNeeds is null && need.Short(local, AnnotationRules.Merge))
            {
                Warnings.Add("Dim tự động: đoạn thò trục chưa đủ để dim nằm trong bóng trục — chạy lại ⊢ Dim tự động để tool tự chỉnh đoạn thò.");
            }

            foreach (DimChain chain in chains)
            {
                // Chữ "trên" đường dim theo DIMTAD: dim ngang → +Y, dim đứng (xoay 90°) → −X — trong khung của chuỗi (dim xiên: khung nhóm, G2b).
                double rotation = (chain.Horizontal ? 0 : Math.PI / 2) + chain.FrameAngle;
                Vector2 up = TPArch.Core.Geometry.Angles.Direction(rotation + (Math.PI / 2));
                List<(double At, int Row)> texts = AnnotationRules.DimTextPositions(chain.Stations, t);
                for (int i = 0; i + 1 < chain.Stations.Count; i++)
                {
                    double a = chain.Stations[i];
                    double b = chain.Stations[i + 1];
                    double mid = (a + b) / 2;
                    double footAt = chain.Line + (chain.Toward * foot);
                    var dimension = new RotatedDimension(rotation, chain.Local(a, footAt).ToPoint3d(), chain.Local(b, footAt).ToPoint3d(),
                        chain.Local(mid, chain.Line).ToPoint3d(), string.Empty, style);
                    Add(block, dimension, layer);
                    dimension.DimensionStyle = style; // SetDatabaseDefaults (trong Add) đã đặt về kiểu dim hiện hành
                    dimension.Dimtix = true; // số luôn giữa hai đường gióng — AutoCAD không tự đẩy số ra ngoài đoạn hẹp (ảnh thử 24/10)
                    (double at, int row) = texts[i];
                    if (row > 0 || Math.Abs(at - mid) > AnnotationRules.Merge)
                    {
                        // Đoạn ngắn: số đặt ra ngoài / lên hàng 2 (AnnotationRules.DimTextPositions), không kèm leader, không dời đường dim.
                        Vector2 position = chain.Local(at, chain.Line) + (up * ((0.8 * scale) + (t / 2) + (row * t * 1.2)));
                        dimension.Dimtmove = 2;
                        dimension.TextPosition = position.ToPoint3d();
                    }

                    // Dựng ngay khối hình của dim: bản vẽ kịch bản chép bộ dim trong CÙNG lượt ⟳ cần khung bao của nó.
                    dimension.RecomputeDimensionBlock(true);
                }
            }

            foreach (FanDim fan in fans)
            {
                Dimension dimension = fan.Angular
                    ? new Point3AngularDimension(fan.Center.ToPoint3d(), fan.A.ToPoint3d(), fan.B.ToPoint3d(), fan.At.ToPoint3d(), string.Empty, style)
                    : (Dimension)new AlignedDimension(fan.A.ToPoint3d(), fan.B.ToPoint3d(), fan.At.ToPoint3d(), string.Empty, style);
                Add(block, dimension, layer);
                dimension.DimensionStyle = style;
                dimension.RecomputeDimensionBlock(true);
            }
        }

        /// <summary>Bỏ hẳn một bộ dim / tag (vd. bộ thứ hai trên lưới chồng vừa gộp): tag của bộ + block reference bộ.</summary>
        internal void DropAnnotation(BlockReference reference, AnnotationSet set, bool dims)
        {
            if (!dims)
            {
                EraseTags(set);
            }

            reference.UpgradeOpen();
            reference.Erase();
        }

        /// <summary>Kiểu dim mẫu theo tỷ lệ (M-Dim_1.&lt;tỷ lệ&gt; — người dùng chốt 11/11); bản vẽ có sẵn kiểu cùng tên → dùng nguyên.</summary>
        private ObjectId EnsureDimStyle(double scale) => DimStyles.Ensure(_tr, _db, _settings.Dim?.Style ?? new DimStyleSpec(), scale);

        /// <summary>Tường có tâm (đoạn đầu) nằm trong khung bao của lưới — đổi sang toạ độ lưới. Tường ngoài khung (toạ độ thật) vào <paramref name="outside"/>.</summary>
        private List<Wall> PlanWalls(PlacedGrid placed, ICollection<Wall>? outside = null)
        {
            var result = new List<Wall>();
            Func<Vector2, bool> inside = ViewRules.Containment(placed, GridRenderer.BubbleRadius(_base, placed)); // khung bao tính một lần
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            Autodesk.AutoCAD.Runtime.RXClass curveClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve)); // tường nét rời: nét tim (ADR-0021)
            foreach (ObjectId id in GroupBlockSpaces.ModelEntities(_tr, _db)) // + block nhóm (ADR-0022)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass) && !id.ObjectClass.IsDerivedFrom(curveClass))
                {
                    continue;
                }

                var reference = (Entity)_tr.GetObject(id, OpenMode.ForRead);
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
                if (solids.Count == 0 || !inside(solids[0].Centroid))
                {
                    outside?.Add(wall);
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
        /// <summary>Mã tag của tường: mã kiểu; kiểu đã xóa / chưa có kiểu → "T" + dày.</summary>
        private static string WallCode(Wall wall, List<WallType> wallTypes) =>
            WallTypeRules.Find(wallTypes, wall.TypeId)?.Code ?? "T" + wall.Thickness.ToString("0.#", CultureInfo.InvariantCulture);

        /// <summary>Đoạn thò trục vừa khít dim của từng nhóm, lớn nhất trong các bộ dim đã vẽ bằng renderer này (mm; null = đầu không có dim).</summary>
        internal GridOverhangNeeds DimOverhangNeeds { get; } = new GridOverhangNeeds();

        internal double BottomDimReserve(long gridHandle)
        {
            PlacedGrid? placed = GridByHandle(gridHandle);
            AnnotationSet? set = placed is null
                ? null
                : ViewReader.All(_tr, _db).DimSets.Select(s => s.Set).FirstOrDefault(s => s.GridHandle == gridHandle);
            if (set is null || (set.Sides ?? DimSides.All).IndexOf(DimSides.Bottom, StringComparison.OrdinalIgnoreCase) < 0)
            {
                return 0;
            }

            double radius = GridRenderer.BubbleRadius(_settings);
            List<SectionSolid> solids = PlanWalls(placed!).SelectMany(SectionSolids.FromWallFinished).ToList(); // dim tới mặt lớp vữa (24/11)
            double scale = _settings.DrawingScale > 0 ? _settings.DrawingScale : 100;
            List<DimChain> chains = AnnotationRules.DimChains(placed!.System, solids, _settings.Dim.Spacing(scale), set.Sides,
                new GridLayoutOptions { Tolerances = _settings.Grid });
            (Vector2 gmin, _) = ViewRules.GridBounds(placed.System, radius);
            List<FanDim> fans = AnnotationRules.FanDims(placed.System, _settings.Dim.Spacing(scale), new GridLayoutOptions { Tolerances = _settings.Grid });
            return AnnotationRules.BottomReserve(chains, fans, gmin.Y, TextHeight); // G7: chừa cả dim quạt / cung
        }

        internal PlacedGrid? GridByHandle(long handle)
        {
            if (handle == 0 || !_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
            {
                return null;
            }

            return GridReader.TryRead(_tr, _tr.GetObject(id, OpenMode.ForRead));
        }

        internal List<WallType> ReadWallTypes()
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
