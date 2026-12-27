using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Cad.AutoCAD.Sections
{
    /// <summary>Một món đã đổi trên bản vẽ — đủ để lùi trong lệnh vẽ (<see cref="SectionWriter.Revert"/>).</summary>
    public sealed class SectionEdit
    {
        public ObjectId Id { get; set; }

        /// <summary>Trước khi sửa; null = món mới vẽ.</summary>
        public SectionPart? Before { get; set; }

        public List<Vector2>? Old { get; set; }

        /// <summary>Sau khi sửa; null = món đã xóa.</summary>
        public SectionPart? After { get; set; }

        /// <summary>Nét đã xóa (nét bao, hatch, vữa) của món không còn.</summary>
        public List<ObjectId> Erased { get; } = new List<ObjectId>();
    }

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

        /// <summary>Block thân cửa vừa gắn trong giao dịch này — AutoCAD chưa đếm được bản chèn vừa đổi block, dọn block thừa phải tránh ra.</summary>
        private readonly HashSet<ObjectId> _bodies = new HashSet<ObjectId>();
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

            return Role(part.IsOpening && !part.IsCut ? DeployLayers.Door
                : !part.IsCut || part.IsHole ? nameof(DeployStroke.Visible) // cắt qua cửa: hai mặt tường nhìn thấy sau chỗ hở
                : part.IsSlab ? DeployLayers.Slab
                : part.IsBeam ? DeployLayers.Beam
                : part.IsColumn ? DeployLayers.Column
                : nameof(DeployStroke.Cut));
        }

        public ObjectId Create(ObjectId spaceId, SectionPart part, IReadOnlyList<Vector2> outline) => Create(spaceId, part, outline.Select(p => new BulgePoint(p, 0)).ToList());

        public ObjectId Create(ObjectId spaceId, SectionPart part, IReadOnlyList<BulgePoint> outline)
        {
            var space = (BlockTableRecord)_tr.GetObject(spaceId.IsNull ? _db.CurrentSpaceId : spaceId, OpenMode.ForWrite);
            Polyline carrier = EntityFactory.CreatePolyline(outline.Select(p => p.Point).ToList(), true);
            PolylineShapes.SetBulges(carrier, outline);
            carrier.SetDatabaseDefaults(_db);
            carrier.LayerId = OutlineLayer(part);
            _tr.AppendTo(space, carrier);
            carrier.SetByLayer();
            Dress(space, carrier, part);
            return carrier.ObjectId;
        }

        /// <summary>Mảnh tường tách ra khi khoét: màu, layer, nét in, mẫu hatch chép của tường gốc (người dùng có thể đã đổi).</summary>
        private ObjectId CreateLike(ObjectId sourceId, SectionPart part, IReadOnlyList<Vector2> outline)
        {
            var source = (Polyline)_tr.GetObject(sourceId, OpenMode.ForRead);
            ObjectId id = Create(source.OwnerId, part, outline);
            var carrier = (Polyline)_tr.GetObject(id, OpenMode.ForWrite);
            carrier.SetPropertiesFrom(source);
            List<(ObjectId Id, SectionFollower Mark)> styles = SectionEntities.Followers(_tr, source);
            foreach ((ObjectId own, SectionFollower follower) in SectionEntities.Followers(_tr, carrier))
            {
                ObjectId like = styles.Where(s => SectionSides.Of(s.Mark.Side) == SectionSides.Of(follower.Side)).Select(s => s.Id).FirstOrDefault();
                if (!like.IsNull)
                {
                    CopyStyle(like, own);
                }
            }

            return id;
        }

        private void CopyStyle(ObjectId from, ObjectId to)
        {
            var source = (Entity)_tr.GetObject(from, OpenMode.ForRead);
            var target = (Entity)_tr.GetObject(to, OpenMode.ForWrite, false, true);
            target.SetPropertiesFrom(source);
            if (source is Hatch old && target is Hatch hatch && (old.PatternName != hatch.PatternName || Math.Abs(old.PatternScale - hatch.PatternScale) > 1e-9 || Math.Abs(old.PatternAngle - hatch.PatternAngle) > 1e-9))
            {
                try
                {
                    EntityFactory.SetPattern(hatch, old.PatternName, old.PatternScale, old.PatternAngle, existing: true);
                    hatch.EvaluateHatch(true);
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Mẫu riêng của người dùng không dựng lại được: giữ mẫu của vật liệu.
                }
            }
        }

        /// <summary>Ghi tường sau khi khoét / liền (<see cref="SectionWallSet.Changes"/>): sửa ngay trên tường đang có, mảnh mới theo kiểu nét của tường gốc.</summary>
        /// <param name="idOf">Số thứ tự trong bộ tường → đối tượng.</param>
        /// <param name="spaceId">Nơi vẽ tường dựng lại từ đầu (cửa từng chiếm hết tường).</param>
        /// <param name="holes">Cửa, hốc ĐANG CÓ phải ghi lại vì tường của nó vừa đổi, hoặc vì chính nó vừa đổi.</param>
        public List<SectionEdit> Rebuild(SectionWallSet walls, Func<int, ObjectId> idOf, ObjectId spaceId, IEnumerable<SectionHoleChange>? holes = null)
        {
            var result = new List<SectionEdit>();
            List<SectionWallChange> changes = walls.Changes(out List<int> erased);
            foreach (SectionWallChange change in changes.Where(c => c.Key < 0)) // tách mảnh mới trước, lúc tường gốc còn đủ nét để chép kiểu
            {
                ObjectId from = change.From >= 0 ? idOf(change.From) : ObjectId.Null;
                ObjectId id = from.IsNull ? Create(spaceId, change.Part, change.Outline) : CreateLike(from, change.Part, change.Outline);
                result.Add(new SectionEdit { Id = id, After = change.Part });
            }

            foreach (SectionWallChange change in changes.Where(c => c.Key >= 0))
            {
                if (_tr.GetObject(idOf(change.Key), OpenMode.ForWrite, false, true) is Polyline carrier && SectionEntities.ReadActual(_tr, carrier) is SectionPart before)
                {
                    result.Add(Change(carrier, before, change.Part, change.Outline));
                }
            }

            foreach (int key in erased)
            {
                if (_tr.GetObject(idOf(key), OpenMode.ForWrite, false, true) is Polyline carrier)
                {
                    var edit = new SectionEdit { Id = carrier.ObjectId, Before = SectionEntities.ReadActual(_tr, carrier), Old = PolylineShapes.Vertices(carrier) };
                    edit.Erased.AddRange(SectionEntities.Followers(_tr, carrier).Select(f => f.Id));
                    edit.Erased.Add(carrier.ObjectId);
                    Erase(carrier);
                    result.Add(edit);
                }
            }

            foreach (SectionHoleChange hole in holes ?? Array.Empty<SectionHoleChange>())
            {
                if (_tr.GetObject(idOf(hole.Key), OpenMode.ForWrite, false, true) is Polyline carrier && SectionEntities.ReadActual(_tr, carrier) is SectionPart before)
                {
                    result.Add(Change(carrier, before, hole.Part, hole.Outline));
                }
            }

            return result;
        }

        /// <summary><see cref="Apply"/> + ghi nhớ để lùi.</summary>
        public SectionEdit Change(Polyline carrier, SectionPart before, SectionPart after, IReadOnlyList<Vector2>? outline)
        {
            var edit = new SectionEdit { Id = carrier.ObjectId, Before = before, Old = PolylineShapes.Vertices(carrier), After = after };
            Apply(carrier, before, after, outline);
            return edit;
        }

        /// <summary>Lùi các thay đổi, cái sau trước: tường, cửa về đúng như trước; món vừa vẽ bị xóa.</summary>
        public void Revert(IEnumerable<SectionEdit> edits)
        {
            foreach (SectionEdit edit in edits.Reverse())
            {
                if (edit.After is null)
                {
                    foreach (ObjectId id in edit.Erased)
                    {
                        _tr.GetObject(id, OpenMode.ForWrite, true, true).Erase(false);
                    }
                }
                else if (!edit.Id.IsErased && _tr.GetObject(edit.Id, OpenMode.ForWrite, false, true) is Polyline carrier)
                {
                    if (edit.Before is null)
                    {
                        Erase(carrier);
                    }
                    else
                    {
                        Apply(carrier, edit.After, edit.Before, edit.Old);
                    }
                }
            }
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
            else if (part.IsCeiling)
            {
                PolylineShapes.SetLoop(polyline, SectionCeilings.Arrange(PolylineShapes.Loop(polyline))); // trần vòm vẽ chiều nào cũng biết đâu là mặt trên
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
            bool reshaped = outline != null && (PolylineShapes.HasArc(carrier) || !SectionShapes.Same(outline, PolylineShapes.Vertices(carrier), 1e-6)); // hình mới luôn thẳng cạnh: trần vòm dựng lại thành phẳng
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
            if (SectionBits.Has(after))
            {
                DrawBits(space, carrier, after, followers, next, Math.Abs(before.Scale - after.Scale) > 1e-6);
            }
            else
            {
                next.Hatch = ApplyHatch(space, carrier, before, after, followers, reshaped);
                followers.Remove(SectionEntities.HatchSide);
                ApplyLayers(space, carrier, after, followers, next);
            }

            bool added = next.Hatch != mark.Hatch || next.Layers.Any(l => !mark.Layers.Contains(l));
            Save(carrier, after, next);
            if (added)
            {
                Order(space, carrier, after, next);
            }
        }

        /// <summary>Lớp vữa theo dữ liệu mới: dải cùng tên sửa tại chỗ; tên đổi (tường vừa có hốc, một mặt thành hai dải) thì dải cùng mặt được dùng lại; dải không còn trong dữ liệu thì xóa.</summary>
        private void ApplyLayers(BlockTableRecord space, Polyline carrier, SectionPart after, Dictionary<string, ObjectId> old, SectionMark next)
        {
            List<Vector2> shape = PolylineShapes.Vertices(carrier);
            var owners = new Dictionary<SectionLayer, ObjectId>();
            var styles = new Dictionary<string, ObjectId>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, ObjectId> item in old)
            {
                styles[SectionSides.Of(item.Key)] = item.Value;
            }

            foreach (bool exact in new[] { true, false })
            {
                foreach (SectionLayer layer in after.Layers.Where(l => !owners.ContainsKey(l)))
                {
                    string? key = exact ? (old.ContainsKey(layer.Key) ? layer.Key : null) : old.Keys.FirstOrDefault(k => SectionSides.Of(k) == layer.Side);
                    if (key != null)
                    {
                        owners[layer] = old[key];
                        old.Remove(key);
                    }
                }
            }

            foreach (SectionLayer layer in after.Layers)
            {
                bool had = owners.TryGetValue(layer, out ObjectId id);
                if (SectionShapes.Layer(after.Kind, shape, layer) is List<Vector2> points)
                {
                    long handle = had ? MoveLayer(id, carrier, layer.Key, points) : AddLayer(space, carrier, layer.Key, points);
                    next.Layers.Add((layer.Key, handle));
                    if (!had && styles.TryGetValue(layer.Side, out ObjectId like))
                    {
                        CopyStyle(like, Id(handle));
                    }
                }
                else if (had)
                {
                    next.Layers.Add((layer.Key, id.Handle.Value)); // hình tự do: lớp đang có để yên
                }
            }

            foreach (ObjectId id in old.Values)
            {
                _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
            }
        }

        /// <summary>
        /// Nét đi theo cửa, hốc, trần (<see cref="SectionBits.Of"/>) và thân cửa: nét đang có sửa tại chỗ, nét mới vẽ thêm, nét không còn (đổi loại cửa, bỏ lanh tô, bỏ giật cấp) thì xóa; nét người dùng đã
        /// xóa không vẽ lại.
        /// </summary>
        /// <param name="alive">Nét còn sống theo tên.</param>
        /// <param name="restyle">Tỷ lệ hình vừa đổi: mẫu hatch đổi mật độ.</param>
        /// <param name="from">Nét bao lúc các nét đang có được vẽ; null = vẫn hình đó.</param>
        internal void DrawBits(BlockTableRecord space, Polyline carrier, SectionPart part, Dictionary<string, ObjectId> alive, SectionMark next, bool restyle = false, IReadOnlyList<Vector2>? from = null)
        {
            List<BulgePoint> loop = PolylineShapes.Loop(carrier);
            if (SectionCeilings.IsFree(part, loop))
            {
                KeepLeds(carrier, part, alive, next, from);
            }

            foreach (SectionBit bit in SectionBits.Of(part, loop).Where(b => !SectionBits.IsOff(part, b.Key)))
            {
                if (bit.Fill is SectionFill fill)
                {
                    long area = DrawFill(space, bit, fill, part.Scale, alive.TryGetValue(bit.Key, out ObjectId had) ? had : ObjectId.Null, restyle, carrier.Handle.Value);
                    alive.Remove(bit.Key);
                    if (area != 0)
                    {
                        next.Layers.Add((bit.Key, area));
                    }

                    continue;
                }

                Polyline line;
                bool moved = false;
                if (alive.TryGetValue(bit.Key, out ObjectId id))
                {
                    alive.Remove(bit.Key);
                    line = (Polyline)_tr.GetObject(id, OpenMode.ForWrite, false, true);
                    moved = !SectionShapes.Same(bit.Points, PolylineShapes.Vertices(line), 1e-6);
                    if (moved)
                    {
                        PolylineShapes.SetVertices(line, bit.Points);
                        line.Closed = bit.Closed;
                    }
                }
                else
                {
                    line = EntityFactory.CreatePolyline(bit.Points, bit.Closed);
                    line.SetDatabaseDefaults(_db);
                    line.LayerId = Role(bit.Role);
                    _tr.AppendTo(space, line);
                    line.SetByLayer();
                }

                SectionEntities.WriteFollower(_tr, line, carrier.Handle.Value, bit.Key);
                next.Layers.Add((bit.Key, line.Handle.Value));
                string key = bit.Key + SectionHoles.HatchSuffix;
                bool has = alive.TryGetValue(key, out ObjectId hatchId);
                alive.Remove(key);
                if (bit.MaterialId.Length == 0 || SectionBits.IsOff(part, key))
                {
                    continue;
                }

                long hatch = !has ? AddHatch(space, line.ObjectId, bit.MaterialId, part.Scale, carrier.Handle.Value, key)
                    : moved || restyle ? Refill(hatchId, line.ObjectId, restyle ? ConstructionMaterials.Find(_settings.Materials, bit.MaterialId) : null, part.Scale) : hatchId.Handle.Value;
                if (hatch != 0)
                {
                    next.Layers.Add((key, hatch));
                    if (!has)
                    {
                        Below(space, Id(hatch), line.ObjectId);
                    }
                }
            }

            if (part.IsHole)
            {
                DrawBody(space, carrier, part, alive, next);
            }

            foreach (ObjectId id in alive.Values)
            {
                _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
            }
        }

        /// <summary>
        /// Trần người dùng đã sửa thành hình khác: không biết máng nằm đâu nữa nên dây LED đang có giữ nguyên. Nét bao vừa dời, xoay, lật nguyên khối mà bỏ chúng lại thì đưa theo.
        /// </summary>
        private void KeepLeds(Polyline carrier, SectionPart part, Dictionary<string, ObjectId> alive, SectionMark next, IReadOnlyList<Vector2>? from)
        {
            Func<Vector2, Vector2>? move = SectionShapes.Motion(from, PolylineShapes.Vertices(carrier));
            foreach (KeyValuePair<string, ObjectId> item in alive.Where(a => SectionCeilings.IsLed(a.Key) && !SectionBits.IsOff(part, a.Key)).ToList())
            {
                var led = (Polyline)_tr.GetObject(item.Value, OpenMode.ForWrite, false, true);
                if (move != null && SectionEntities.ReadFollower(led)?.Shape is string left && left == PolylineShapes.Of(led))
                {
                    PolylineShapes.SetVertices(led, PolylineShapes.Parse(left).Select(move).ToList());
                }

                SectionEntities.WriteFollower(_tr, led, carrier.Handle.Value, item.Key);
                next.Layers.Add((item.Key, item.Value.Handle.Value));
                alive.Remove(item.Key);
            }
        }

        /// <summary>Mảng ty treo sang chỗ mới, luôn có một nét ty ở giữa.</summary>
        private static void MoveArea(Hatch hatch, IReadOnlyList<Vector2> ring)
        {
            EntityFactory.SetLoop(hatch, ring);
            EntityFactory.SetOrigin(hatch, MiddleOf(ring));
        }

        /// <summary>Giữa cạnh trên của mảng: hai đỉnh cuối (<see cref="SectionCeilings.Bits(SectionPart, IReadOnlyList{BulgePoint})"/>).</summary>
        private static Vector2 MiddleOf(IReadOnlyList<Vector2> ring) => (ring[ring.Count - 2] + ring[ring.Count - 1]) * 0.5;

        /// <summary>
        /// Mảng hatch đứng riêng, không có nét bao (ty treo trần): mảng đang có chỉ đổi đường biên — màu, layer, mẫu người dùng đã đổi giữ nguyên; đổi tỷ lệ thì đổi mật độ. Nét của mẫu luôn đi qua giữa mảng: mảng
        /// hẹp cũng có một ty treo.
        /// </summary>
        private long DrawFill(BlockTableRecord space, SectionBit bit, SectionFill fill, double scale, ObjectId had, bool restyle, long owner)
        {
            double density = HatchPatternCatalog.ScaleFor(_db, fill.Pattern, fill.PaperSpacing, scale > 0 ? scale : _settings.DrawingScale, 1);
            try
            {
                Hatch hatch;
                if (had.IsNull)
                {
                    if (!HasPattern(fill.Pattern))
                    {
                        Warnings.Add("Máy chưa có mẫu hatch " + fill.Pattern + " — vẽ không hatch.");
                        return 0;
                    }

                    hatch = _tr.AppendHatch(space, new[] { bit.Points }, fill.Pattern, density, Role(DeployLayers.Hatch), fill.Angle, arcTolerance: 0, origin: MiddleOf(bit.Points)); // không gộp thành cung: biên đúng từng điểm như khi dời
                }
                else
                {
                    hatch = (Hatch)_tr.GetObject(had, OpenMode.ForWrite, false, true);
                    bool moved = !SectionShapes.SameCorners(bit.Points, SectionEntities.RingOf(hatch), 1e-6);
                    if (moved)
                    {
                        MoveArea(hatch, bit.Points);
                    }

                    if (restyle && HasPattern(fill.Pattern))
                    {
                        EntityFactory.SetPattern(hatch, fill.Pattern, density, fill.Angle, existing: true);
                    }

                    if (moved || restyle)
                    {
                        hatch.EvaluateHatch(true);
                    }
                }

                SectionEntities.WriteFollower(_tr, hatch, owner, bit.Key);
                return hatch.Handle.Value;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                Warnings.Add("Không tạo được hatch (" + ex.ErrorStatus + ").");
                return 0;
            }
        }

        /// <summary>
        /// Thân cửa (<see cref="SectionBody"/>) là MỘT block: bấm chỗ nào cũng trúng cả cửa. Bản chèn đang có chỉ đặt lại chỗ và đổi block theo cỡ — màu, layer người dùng đã đổi giữ nguyên; người dùng đã
        /// thay block khác vào thì giữ block của họ.
        /// </summary>
        private void DrawBody(BlockTableRecord space, Polyline carrier, SectionPart part, Dictionary<string, ObjectId> alive, SectionMark next)
        {
            if (part.Hole!.IsOff(SectionHoles.Body) || !(SectionBody.Of(part, PolylineShapes.Vertices(carrier)) is SectionBody body))
            {
                return;
            }

            BlockReference? reference = null;
            string name = string.Empty;
            if (alive.TryGetValue(SectionHoles.Body, out ObjectId id))
            {
                alive.Remove(SectionHoles.Body);
                reference = (BlockReference)_tr.GetObject(id, OpenMode.ForWrite, false, true);
                name = SectionEntities.ReadFollower(reference)?.Block ?? string.Empty;
            }

            bool turned = false;
            if (reference is null || name.Length == 0 || string.Equals(name, SectionEntities.NameOf(_tr, reference), StringComparison.OrdinalIgnoreCase))
            {
                ObjectId block = body.Sample is null ? PlainBody(body) : SampleBody(part, body, out turned);
                if (reference is null)
                {
                    if (block.IsNull)
                    {
                        return; // chưa dựng được block mẫu (đã báo)
                    }

                    reference = new BlockReference(Point3d.Origin, block);
                    reference.SetDatabaseDefaults(_db);
                    reference.LayerId = Role(DeployLayers.Door);
                    _tr.AppendTo(space, reference);
                    reference.SetByLayer();
                }
                else if (block.IsNull)
                {
                    turned = DoorBlockRecords.Read(_tr, (BlockTableRecord)_tr.GetObject(ToolBlocks.DefinitionOf(reference), OpenMode.ForRead))?.Mirror == true;
                }
                else if (ToolBlocks.DefinitionOf(reference) != block)
                {
                    reference.BlockTableRecord = block;
                }

                name = SectionEntities.NameOf(_tr, reference);
                _bodies.Add(ToolBlocks.DefinitionOf(reference));
            }

            Place(reference, turned ? new SectionPose(body.Pose.Origin, -body.Pose.X, body.Pose.Y) : body.Pose);
            SectionEntities.WriteBody(_tr, reference, carrier, part, name);
            next.Layers.Add((SectionHoles.Body, reference.Handle.Value));
        }

        /// <summary>Block của hình mặc định (khung + kính, khuôn + cánh): mọi cửa cùng cỡ dùng chung một block; người dùng sửa bằng BEDIT thì cửa vẽ sau cũng theo hình đó.</summary>
        private ObjectId PlainBody(SectionBody body)
        {
            ObjectId id = ToolBlocks.Find(_tr, _db, body.DefaultName);
            if (!id.IsNull)
            {
                return id;
            }

            DropPlainBodies();
            id = ToolBlocks.Create(_tr, _db, body.DefaultName, "TP-Arch: khung, cánh cửa trên mặt cắt — mọi cửa cùng cỡ dùng chung block này.");
            var record = (BlockTableRecord)_tr.GetObject(id, OpenMode.ForWrite);
            foreach ((List<Vector2> points, bool closed) in body.Lines())
            {
                Polyline line = EntityFactory.CreatePolyline(points, closed);
                line.SetDatabaseDefaults(_db);
                line.LayerId = Role(DeployLayers.Door);
                _tr.AppendTo(record, line);
                line.SetByLayer();
            }

            record.Comments += PlainPrint(record);
            return id;
        }

        /// <summary>Vân tay nét tool vừa vẽ, ghi ở cuối mô tả block: khác đi là người dùng đã sửa bằng BEDIT.</summary>
        private string PlainPrint(BlockTableRecord record) => " #" + DoorBlockRecords.Print(_tr, record);

        /// <summary>Kéo cửa qua mười cỡ không để lại mười block: cỡ không còn cửa nào dùng thì bỏ. Block người dùng đã sửa thì giữ, cửa cỡ đó vẽ sau còn dùng.</summary>
        private void DropPlainBodies()
        {
            string[] prefixes = { SectionBody.PlainPrefix(window: true), SectionBody.PlainPrefix(window: false) };
            foreach (ObjectId id in (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead))
            {
                if (!id.IsErased && !_bodies.Contains(id) && _tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord record && prefixes.Any(p => ToolBlocks.Is(record.Name, p))
                    && ToolBlocks.CountLiveReferences(record) == 0 && (record.Comments ?? string.Empty).EndsWith(PlainPrint(record), StringComparison.Ordinal))
                {
                    record.UpgradeOpen();
                    record.Erase();
                }
            }
        }

        /// <summary>Block mẫu của kiểu cửa — cùng block với hình triển khai. Mẫu chỉ còn cỡ (đọc từ dấu), chưa dựng được → Null: giữ block đang có.</summary>
        private ObjectId SampleBody(SectionPart part, SectionBody body, out bool turned)
        {
            turned = false;
            DoorSample sample = body.Sample!;
            if (sample.Shapes.Count == 0 && sample.Dynamic is null)
            {
                return ObjectId.Null;
            }

            bool cut = body.View == DoorViewKind.Section;
            var request = new DoorViewBlockRequest
            {
                Code = part.Hole!.SampleCode ?? part.Code,
                View = body.View,
                Sample = sample,
                Width = cut ? sample.Width : DoorSamples.RoundWidth(body.Width),
                Height = body.Height,
                SectionDepth = cut ? body.Width : (double?)null,
                Cut = cut,
                Mirror = body.Pose.ScaleX < 0,
            };
            ObjectId id = DoorViewBlocks.Ensure(_tr, _db, request);
            Warnings.UnionWith(request.Warnings);
            turned = request.MirroredContent;
            return id;
        }

        /// <summary>Đặt bản chèn đúng thế; đã đúng thì không đụng. Dời bằng TransformBy: thuộc tính (block người dùng thay vào) đi theo.</summary>
        private static void Place(BlockReference reference, SectionPose pose)
        {
            if (SectionShapes.Same(SectionEntities.PoseOf(reference).Points(), pose.Points(), 1e-6))
            {
                return;
            }

            if (!reference.Normal.IsEqualTo(Vector3d.ZAxis))
            {
                reference.Normal = Vector3d.ZAxis; // bị lật (MIRROR3D…)
            }

            reference.Rotation = pose.Rotation;
            reference.ScaleFactors = new Scale3d(pose.ScaleX, pose.ScaleY, pose.ScaleY);
            Vector2 off = pose.Origin - SectionEntities.PoseOf(reference).Origin;
            reference.TransformBy(Matrix3d.Displacement(new Vector3d(off.X, off.Y, 0)));
        }

        /// <summary>
        /// Nét bao cho một thân cửa người dùng chép riêng ra: cùng màu, layer với ô gốc. Chưa vẽ lanh tô, vữa bọc — <see cref="Settle"/> làm sau khi đã xét chỗ đứng trên tường.
        /// </summary>
        /// <param name="like">Nét bao của ô gốc; đã mất (dán từ bản vẽ khác) → null.</param>
        internal Polyline CreateOutline(ObjectId spaceId, Polyline? like, SectionPart part, IReadOnlyList<BulgePoint> outline)
        {
            var space = (BlockTableRecord)_tr.GetObject(spaceId, OpenMode.ForWrite);
            Polyline carrier = EntityFactory.CreatePolyline(outline.Select(p => p.Point).ToList(), true);
            carrier.SetDatabaseDefaults(_db);
            carrier.LayerId = OutlineLayer(part);
            _tr.AppendTo(space, carrier);
            carrier.SetByLayer();
            PolylineShapes.SetBulges(carrier, outline);
            if (like != null)
            {
                carrier.SetPropertiesFrom(like);
            }

            Save(carrier, part, new SectionMark());
            return carrier;
        }

        /// <summary>Hatch của một nét vừa dời / vừa đổi tỷ lệ: lấy lại biên, giữ màu và mẫu người dùng đã đổi.</summary>
        private long Refill(ObjectId id, ObjectId boundary, MaterialDefinition? restyle, double scale)
        {
            var hatch = (Hatch)_tr.GetObject(id, OpenMode.ForWrite, false, true);
            try
            {
                if (restyle != null && restyle.HasHatch && HasPattern(restyle.Hatch))
                {
                    EntityFactory.SetPattern(hatch, restyle.Hatch, HatchScale(restyle, scale), restyle.HatchAngleRadians, existing: true);
                }

                Relink(hatch, boundary);
                hatch.EvaluateHatch(true);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // AutoCAD tự dựng lại hatch liên kết khi lệnh xong.
            }

            return hatch.Handle.Value;
        }

        private void Below(BlockTableRecord space, ObjectId id, ObjectId over)
        {
            try
            {
                var order = (DrawOrderTable)_tr.GetObject(space.DrawOrderTableId, OpenMode.ForWrite);
                order.MoveBelow(new ObjectIdCollection { id }, over);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Không xếp được thứ tự: hình vẫn đúng.
            }
        }

        /// <summary>Tường, cửa, sàn quanh các điểm này — đủ để khoét, liền và đo cao đáy, khỏi đọc cả bản vẽ.</summary>
        public SectionSceneReader ReadAround(IEnumerable<Vector2> points)
        {
            List<Vector2> all = points.ToList();
            double reach = SectionPlacer.Reach;
            Extents3d? region = all.Count == 0 ? (Extents3d?)null : new Extents3d(
                new Point3d(all.Min(p => p.X) - reach, all.Min(p => p.Y) - reach, double.MinValue / 4), new Point3d(all.Max(p => p.X) + reach, all.Max(p => p.Y) + reach, double.MaxValue / 4));
            return SectionSceneReader.Read(_tr, _db, _settings, region, walls: true);
        }

        /// <summary>Cửa, hốc, trần về đúng hình + nét đi theo sau khi đã xét chỗ đứng trên tường / quanh sàn.</summary>
        /// <param name="alive">Nét còn dùng được theo tên.</param>
        /// <param name="from">Nét bao trước khi người dùng sửa.</param>
        public void Settle(Polyline carrier, SectionPart part, IReadOnlyList<Vector2> outline, Dictionary<string, ObjectId> alive, IReadOnlyList<Vector2>? from = null)
        {
            Write(carrier);
            if (!SectionShapes.Same(outline, PolylineShapes.Vertices(carrier), 1e-6))
            {
                PolylineShapes.SetVertices(carrier, outline);
                carrier.Closed = true;
            }

            var next = new SectionMark { Id = part.Id, Kind = part.Kind };
            DrawBits((BlockTableRecord)_tr.GetObject(carrier.OwnerId, OpenMode.ForWrite), carrier, part, alive, next, from: from);
            Save(carrier, part, next);
        }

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

            var mark = new SectionMark { Id = part.Id, Kind = part.Kind };
            if (SectionBits.Has(part))
            {
                DrawBits(space, carrier, part, new Dictionary<string, ObjectId>(StringComparer.Ordinal), mark);
                Save(carrier, part, mark);
                return;
            }

            mark.Hatch = AddHatch(space, carrier, part);
            ApplyLayers(space, carrier, part, new Dictionary<string, ObjectId>(StringComparer.Ordinal), mark);

            Save(carrier, part, mark);
            Order(space, carrier, part, mark);
        }

        internal long AddHatch(BlockTableRecord space, Polyline carrier, SectionPart part) =>
            AddHatch(space, carrier.ObjectId, part.MaterialId, part.Scale, carrier.Handle.Value, SectionEntities.HatchSide);

        private long AddHatch(BlockTableRecord space, ObjectId boundary, string materialId, double scale, long owner, string side)
        {
            MaterialDefinition? material = ConstructionMaterials.Find(_settings.Materials, materialId);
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
                Hatch hatch = _tr.AppendLinkedHatch(space, boundary, material.Hatch, HatchScale(material, scale), Role(DeployLayers.Hatch), material.HatchAngleRadians);
                SectionEntities.WriteFollower(_tr, hatch, owner, side);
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
            mark.Data = SectionBits.Has(part) ? part : null;
            SectionEntities.WriteMark(_tr, carrier, mark);
        }

        /// <summary>Đọc số đo từ hình đang có vào dữ liệu. Hình tự do → giữ số cũ, trả false.</summary>
        public static bool Read(Polyline carrier, SectionPart part)
        {
            if (PolylineShapes.HasArc(carrier))
            {
                return false;
            }

            if (part.IsCeiling)
            {
                List<Vector2> outline = PolylineShapes.Vertices(carrier);
                SectionCeilingPlacer.Measure(part, outline, null);
                return SectionCeilings.Read(outline, part.Ceiling!.Zoom) != null;
            }

            SectionMeasure measure = SectionShapes.Measure(part.Kind, PolylineShapes.Vertices(carrier));
            if (measure.IsBand)
            {
                part.Width = Round(measure.Thickness);
                return true;
            }

            if (measure.IsNotched)
            {
                (part.Width, part.Height) = (Round(measure.Width), Round(measure.Height));
                return true;
            }

            if (!measure.IsRect || part.IsSlab)
            {
                return false;
            }

            if (part.Hole is SectionHole hole)
            {
                part.Height = Round(measure.Height);
                (part.Width, hole.Depth) = part.IsCut ? (part.Width, Round(measure.Width)) : (Round(measure.Width), hole.Depth); // mặt cắt: bề ngang là bề dày tường / sâu hốc
                return true;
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

                    EntityFactory.SetPattern(hatch, material.Hatch, HatchScale(material, after.Scale), material.HatchAngleRadians, existing: true);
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

        private double HatchScale(MaterialDefinition material, double scale) =>
            HatchPatternCatalog.ScaleFor(_db, material.Hatch, material.HatchSpacing, scale > 0 ? scale : _settings.DrawingScale, material.HatchScale);

        private bool HasPattern(string name) =>
            (_patterns ??= new HashSet<string>(HatchPatternCatalog.GetNames(_db), StringComparer.OrdinalIgnoreCase)).Contains(name);

        private ObjectId Role(string role) => RoleLayers.Ensure(_tr, _db, _settings, role);

        private ObjectId Id(long handle) =>
            handle != 0 && _db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? id : ObjectId.Null;
    }
}
