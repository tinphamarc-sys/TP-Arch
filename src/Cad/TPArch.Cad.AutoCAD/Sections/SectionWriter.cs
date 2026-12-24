using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Cad.AutoCAD.Sections
{
    /// <summary>
    /// Vẽ / sửa cấu kiện vẽ rời trên mặt cắt, mặt đứng (spec docs/specs/ui/draw-any-view.md) đúng quy ước hình triển khai đã duyệt: mỗi khối MỘT polyline kín trên layer của cấu kiện, hatch vật
    /// liệu liên kết, lớp vữa / hoàn thiện nét mảnh không hatch, tường nằm dưới bê tông. Sửa NGAY TRÊN đối tượng đang có — màu, layer, nét in người dùng đã đổi giữ nguyên. Một phiên bản dùng
    /// cho một transaction ghi.
    /// </summary>
    public sealed class SectionWriter
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private HashSet<string>? _patterns;

        public SectionWriter(Transaction tr, Database db, ProjectSettings settings)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>Câu báo ngắn (thiếu mẫu hatch…) — lệnh in một lần.</summary>
        public HashSet<string> Warnings { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Layer của nét bao: cắt → theo cấu kiện (⚙ Tiêu chuẩn; tường theo vật liệu như mặt bằng), mặt đứng → nét thấy.</summary>
        private ObjectId OutlineLayer(SectionPart part)
        {
            if (part.IsCut && part.IsWall && _settings.FindLayer(LayerIds.WallEdgeFor(_settings, part.MaterialId)) is LayerDefinition edge)
            {
                return SymbolTables.EnsureLayer(_tr, _db, edge);
            }

            return Role(!part.IsCut ? nameof(DeployStroke.Visible)
                : part.IsSlab ? DeployLayers.Slab
                : part.IsBeam ? DeployLayers.Beam
                : part.IsColumn ? DeployLayers.Column
                : nameof(DeployStroke.Cut));
        }

        public ObjectId Create(ObjectId spaceId, SectionPart part, IReadOnlyList<Vector2> outline)
        {
            var space = (BlockTableRecord)_tr.GetObject(spaceId.IsNull ? _db.CurrentSpaceId : spaceId, OpenMode.ForWrite);
            Polyline carrier = EntityFactory.CreatePolyline(outline, true);
            carrier.SetDatabaseDefaults(_db);
            carrier.LayerId = OutlineLayer(part);
            _tr.AppendTo(space, carrier);
            carrier.SetByLayer();
            Dress(space, carrier, part);
            return carrier.ObjectId;
        }

        /// <summary>
        /// Polyline kín của người dùng thành cấu kiện NGAY TẠI CHỖ (từ khóa N Từ nét): cùng đối tượng, thêm hatch + lớp phụ, lên layer của cấu kiện; hình giữ nguyên kể cả có cung, số đo đọc theo hình.
        /// Polyline chưa đóng nhưng điểm cuối trùng điểm đầu cũng nhận. Trả về false khi hình hở.
        /// </summary>
        /// <param name="retype">Số đo đọc xong → chọn kiểu khớp cỡ (module giữ danh sách kiểu).</param>
        public bool Adopt(Polyline polyline, SectionPart part, Action<SectionPart>? retype = null)
        {
            int last = polyline.NumberOfVertices - 1;
            bool returns = last >= 3 && polyline.GetPoint2dAt(0).GetDistanceTo(polyline.GetPoint2dAt(last)) <= SectionShapes.Tol;
            if ((!polyline.Closed && !returns) || last < (returns ? 3 : 2))
            {
                return false;
            }

            Write(polyline);
            if (returns)
            {
                polyline.RemoveVertexAt(last);
            }

            polyline.Closed = true;
            if (!PolylineShapes.HasArc(polyline))
            {
                PolylineShapes.SetVertices(polyline, SectionShapes.Arrange(part.Kind, PolylineShapes.Vertices(polyline)));
            }

            polyline.LayerId = OutlineLayer(part);
            polyline.SetByLayer();
            if (Read(polyline, part))
            {
                retype?.Invoke(part);
            }

            Dress((BlockTableRecord)_tr.GetObject(polyline.OwnerId, OpenMode.ForWrite), polyline, part);
            return true;
        }

        /// <summary>
        /// Người dùng đổi trên bảng nhỏ: <paramref name="outline"/> = hình mới (null = giữ hình). Chỉ đụng thứ đổi: hatch đổi khi đổi vật liệu / tỷ lệ, lớp phụ đang áp được sửa tại chỗ, lớp mới thêm,
        /// lớp bỏ thì xóa.
        /// </summary>
        public void Apply(Polyline carrier, SectionPart before, SectionPart after, IReadOnlyList<Vector2>? outline)
        {
            SectionMark mark = SectionEntities.ReadMark(carrier) ?? new SectionMark();
            Dictionary<string, ObjectId> followers = Alive(carrier, mark);
            Write(carrier);
            bool reshaped = outline != null && !SectionShapes.Same(outline, PolylineShapes.Vertices(carrier), 1e-6);
            if (reshaped)
            {
                PolylineShapes.SetVertices(carrier, outline!);
                carrier.Closed = true;
            }

            bool restyled = before.View != after.View || (before.MaterialId != after.MaterialId && after.MaterialId.Length > 0);
            if (restyled && carrier.LayerId == OutlineLayer(before))
            {
                carrier.LayerId = OutlineLayer(after); // tường gạch ↔ bê tông, nét cắt ↔ nét thấy khác layer; tắt hatch hoặc người dùng tự đổi layer thì giữ
            }

            var space = (BlockTableRecord)_tr.GetObject(carrier.OwnerId, OpenMode.ForWrite);
            var next = new SectionMark { Id = after.Id, Kind = after.Kind };
            next.Hatch = ApplyHatch(space, carrier, before, after, followers, reshaped);
            List<Vector2> shape = PolylineShapes.Vertices(carrier);
            foreach (string side in new[] { SectionSides.Left, SectionSides.Right, SectionSides.Top, SectionSides.Bottom })
            {
                followers.TryGetValue(side, out ObjectId old);
                List<Vector2>? points = after.LayerAt(side) > 0 ? SectionShapes.Layer(after.Kind, shape, side, after.LayerAt(side)) : null;
                if (points is null)
                {
                    if (!old.IsNull && after.LayerAt(side) <= 0)
                    {
                        _tr.GetObject(old, OpenMode.ForWrite, false, true).Erase();
                    }
                    else if (!old.IsNull)
                    {
                        next.Layers.Add((side, old.Handle.Value)); // hình tự do: lớp đang có để yên
                    }

                    continue;
                }

                next.Layers.Add((side, old.IsNull ? AddLayer(space, carrier, side, points) : MoveLayer(old, carrier, side, points)));
            }

            bool added = next.Hatch != mark.Hatch || next.Layers.Any(l => !mark.Layers.Contains(l));
            Save(carrier, after, next);
            if (added)
            {
                Order(space, carrier, after, next);
            }
        }

        /// <summary>Đổi nét bao tại chỗ (tường, dầm nhường phần nằm trong sàn vừa vẽ).</summary>
        public void Reshape(Polyline carrier, SectionPart part, IReadOnlyList<Vector2> outline) => Apply(carrier, part, part, outline);

        /// <summary>Xóa cấu kiện + hatch + lớp phụ của nó.</summary>
        public void Erase(Polyline carrier)
        {
            foreach ((ObjectId id, SectionFollower _) in SectionEntities.Followers(_tr, carrier))
            {
                _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
            }

            Write(carrier);
            carrier.Erase();
        }

        /// <summary>Lùi "Từ nét": xóa hatch + lớp phụ tool vẽ thêm, trả polyline của người dùng về đúng như trước.</summary>
        public void GiveBack(Polyline carrier, PolylineSnapshot before)
        {
            foreach ((ObjectId id, SectionFollower _) in SectionEntities.Followers(_tr, carrier))
            {
                _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
            }

            Write(carrier);
            SectionEntities.Release(_tr, carrier);
            before.Restore(carrier);
        }

        /// <summary>Vẽ hatch + lớp phụ từ đầu cho polyline vừa tạo / vừa nhận, ghi dữ liệu.</summary>
        internal void Dress(BlockTableRecord space, Polyline carrier, SectionPart part)
        {
            if (string.IsNullOrEmpty(part.Id))
            {
                part.Id = Guid.NewGuid().ToString("N");
            }

            var mark = new SectionMark { Id = part.Id, Kind = part.Kind, Hatch = AddHatch(space, carrier, part) };
            List<Vector2> outline = PolylineShapes.Vertices(carrier);
            foreach (SectionLayer layer in part.Layers.ToList())
            {
                if (SectionShapes.Layer(part.Kind, outline, layer.Side, layer.Thickness) is List<Vector2> points)
                {
                    mark.Layers.Add((layer.Side, AddLayer(space, carrier, layer.Side, points)));
                }
            }

            Save(carrier, part, mark);
            Order(space, carrier, part, mark);
        }

        internal long AddHatch(BlockTableRecord space, Polyline carrier, SectionPart part)
        {
            MaterialDefinition? material = ConstructionMaterials.Find(_settings.Materials, part.MaterialId);
            if (material is null || !material.HasHatch)
            {
                return 0;
            }

            if (!HasPattern(material.Hatch))
            {
                Warnings.Add("Máy chưa có mẫu hatch " + material.Hatch + " — vẽ không hatch.");
                return 0;
            }

            try
            {
                Hatch hatch = _tr.AppendLinkedHatch(space, carrier.ObjectId, material.Hatch, HatchScale(material, part), Role(DeployLayers.Hatch), material.HatchAngleRadians);
                SectionEntities.WriteFollower(_tr, hatch, carrier.Handle.Value, SectionEntities.HatchSide);
                return hatch.Handle.Value;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                Warnings.Add("Không tạo được hatch (" + ex.ErrorStatus + ").");
                return 0;
            }
        }

        internal long AddLayer(BlockTableRecord space, Polyline carrier, string side, IReadOnlyList<Vector2> points)
        {
            Polyline layer = EntityFactory.CreatePolyline(points, true);
            layer.SetDatabaseDefaults(_db);
            layer.LayerId = Role(nameof(DeployStroke.Thin));
            _tr.AppendTo(space, layer);
            layer.SetByLayer();
            SectionEntities.WriteFollower(_tr, layer, carrier.Handle.Value, side);
            return layer.Handle.Value;
        }

        /// <summary>Sửa đỉnh lớp phụ ngay trên polyline đang có (giữ màu, layer người dùng đã đổi).</summary>
        internal long MoveLayer(ObjectId id, Polyline carrier, string side, IReadOnlyList<Vector2> points)
        {
            var layer = (Polyline)_tr.GetObject(id, OpenMode.ForWrite, false, true);
            if (!SectionShapes.Same(points, PolylineShapes.Vertices(layer), 1e-6))
            {
                PolylineShapes.SetVertices(layer, points);
                layer.Closed = true;
            }

            SectionEntities.WriteFollower(_tr, layer, carrier.Handle.Value, side);
            return layer.Handle.Value;
        }

        /// <summary>Ghi dữ liệu + vân tay + dấu.</summary>
        internal void Save(Polyline carrier, SectionPart part, SectionMark mark)
        {
            Write(carrier);
            EnvelopeStore.Write(_tr, carrier, SectionPartStorage.Serializer.Wrap(part));
            Fingerprints.Stamp(_tr, carrier, part.Id, BimKinds.SectionPart);
            mark.Id = part.Id;
            mark.Kind = part.Kind;
            SectionEntities.WriteMark(_tr, carrier, mark);
        }

        /// <summary>Đọc số đo từ hình đang có vào dữ liệu. Hình tự do → giữ số cũ, trả false.</summary>
        public static bool Read(Polyline carrier, SectionPart part)
        {
            if (PolylineShapes.HasArc(carrier))
            {
                return false;
            }

            SectionMeasure measure = SectionShapes.Measure(part.Kind, PolylineShapes.Vertices(carrier));
            if (measure.IsBand)
            {
                part.Width = Round(measure.Thickness);
                return true;
            }

            if (!measure.IsRect || part.IsSlab)
            {
                return false;
            }

            double shown = part.Height - part.Cover;
            if (part.Cover > 0 && part.Width > 0 && shown > 0 && !part.IsRun)
            {
                // SCALE đều: phần nằm trong sàn cũng theo tỉ lệ.
                double x = measure.Width / part.Width, y = measure.Height / shown;
                if (Math.Abs(x - y) < 1e-3 && Math.Abs(x - 1) > 1e-3)
                {
                    part.Cover = Round(part.Cover * x);
                }
            }

            if (!part.IsRun)
            {
                part.Width = Round(measure.Width);
            }

            part.Height = Round(measure.Height + part.Cover);
            return true;
        }

        internal static double Round(double value) => Math.Round(value, 1);

        internal Dictionary<string, ObjectId> Alive(Polyline carrier, SectionMark mark)
        {
            var result = new Dictionary<string, ObjectId>(StringComparer.Ordinal);
            foreach ((ObjectId id, SectionFollower follower) in SectionEntities.Followers(_tr, carrier, mark))
            {
                result[follower.Side] = id;
            }

            return result;
        }

        internal static void Write(DBObject obj)
        {
            if (!obj.IsWriteEnabled)
            {
                obj.UpgradeOpen();
            }
        }

        /// <summary>Hatch dưới nét của nó; tường xuống dưới cùng (bê tông nằm trên gạch, gạch trên vữa — như tường mặt bằng và hình triển khai).</summary>
        internal void Order(BlockTableRecord space, Polyline carrier, SectionPart part, SectionMark mark)
        {
            try
            {
                var order = (DrawOrderTable)_tr.GetObject(space.DrawOrderTableId, OpenMode.ForWrite);
                ObjectId hatch = Id(mark.Hatch);
                List<ObjectId> layers = mark.Layers.Select(l => Id(l.Handle)).Where(i => !i.IsNull).ToList();
                if (part.IsWall && part.IsCut)
                {
                    order.MoveToBottom(new ObjectIdCollection { carrier.ObjectId });
                    if (layers.Count > 0)
                    {
                        order.MoveToBottom(new ObjectIdCollection(layers.ToArray()));
                    }

                    if (!hatch.IsNull)
                    {
                        order.MoveToBottom(new ObjectIdCollection { hatch });
                    }
                }
                else if (!hatch.IsNull)
                {
                    order.MoveBelow(new ObjectIdCollection { hatch }, carrier.ObjectId);
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Không xếp được thứ tự: hình vẫn đúng.
            }
        }

        private long ApplyHatch(BlockTableRecord space, Polyline carrier, SectionPart before, SectionPart after, Dictionary<string, ObjectId> followers, bool reshaped)
        {
            followers.TryGetValue(SectionEntities.HatchSide, out ObjectId id);
            if (string.IsNullOrEmpty(after.MaterialId))
            {
                if (!id.IsNull)
                {
                    _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
                }

                return 0;
            }

            bool restyle = before.MaterialId != after.MaterialId || Math.Abs(before.Scale - after.Scale) > 1e-6;
            if (id.IsNull)
            {
                // Người dùng đã tự xóa hatch thì không vẽ lại khi chỉ đổi cỡ; chọn vật liệu mới mới vẽ.
                return before.MaterialId != after.MaterialId ? AddHatch(space, carrier, after) : 0;
            }

            if (!restyle && !reshaped)
            {
                return id.Handle.Value;
            }

            var hatch = (Hatch)_tr.GetObject(id, OpenMode.ForWrite, false, true);
            try
            {
                if (restyle)
                {
                    MaterialDefinition? material = ConstructionMaterials.Find(_settings.Materials, after.MaterialId);
                    if (material is null || !material.HasHatch || !HasPattern(material.Hatch))
                    {
                        hatch.Erase();
                        if (material != null && material.HasHatch)
                        {
                            Warnings.Add("Máy chưa có mẫu hatch " + material.Hatch + " — vẽ không hatch.");
                        }

                        return 0;
                    }

                    EntityFactory.SetPattern(hatch, material.Hatch, HatchScale(material, after), material.HatchAngleRadians, existing: true);
                }

                if (reshaped)
                {
                    Relink(hatch, carrier.ObjectId);
                }

                hatch.EvaluateHatch(true);
                return hatch.Handle.Value;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                hatch.Erase(); // mẫu / biên không dựng được trên hatch cũ: vẽ hatch mới
                return AddHatch(space, carrier, after);
            }
        }

        /// <summary>Lấy lại biên theo polyline ngay (AutoCAD chỉ tự cập nhật hatch liên kết khi lệnh kết thúc).</summary>
        private static void Relink(Hatch hatch, ObjectId boundary)
        {
            while (hatch.NumberOfLoops > 0)
            {
                hatch.RemoveLoopAt(hatch.NumberOfLoops - 1);
            }

            hatch.Associative = true;
            hatch.AppendLoop(HatchLoopTypes.External, new ObjectIdCollection { boundary });
        }

        private double HatchScale(MaterialDefinition material, SectionPart part) =>
            HatchPatternCatalog.ScaleFor(_db, material.Hatch, material.HatchSpacing, part.Scale > 0 ? part.Scale : _settings.DrawingScale, material.HatchScale);

        private bool HasPattern(string name) =>
            (_patterns ??= new HashSet<string>(HatchPatternCatalog.GetNames(_db), StringComparer.OrdinalIgnoreCase)).Contains(name);

        private ObjectId Role(string role) => RoleLayers.Ensure(_tr, _db, _settings, role);

        private ObjectId Id(long handle) =>
            handle != 0 && _db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? id : ObjectId.Null;
    }
}
