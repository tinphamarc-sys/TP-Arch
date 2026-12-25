using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Sections;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Cad.AutoCAD.Sections
{
    /// <summary>
    /// Nhận lại cấu kiện vẽ rời sau khi người dùng sửa bằng lệnh AutoCAD (AGENTS.md mục 29, 37 — tự do tuyệt đối): HÌNH TRÊN BẢN VẼ LUÔN ĐÚNG, tool chỉ đọc lại số đo và cho lớp vữa / hatch đi
    /// theo. Không bao giờ đặt hình về chỗ cũ, không đổi màu / layer, không vẽ lại thứ người dùng đã xóa.
    /// <list type="bullet">
    /// <item>MOVE / ROTATE / MIRROR / SCALE / STRETCH / grip: đọc lại số đo; lớp vữa còn áp mặt → giữ; bị bỏ lại (chỉ dời nét bao) → đưa theo; người dùng đã sửa tay → thành nét thường, để yên.</item>
    /// <item>COPY / dán: bản chép thành cấu kiện riêng, nhận hatch + lớp vữa chép theo; chép thiếu → vẽ bù.</item>
    /// <item>Hở / cắt đứt (TRIM, BREAK, PEDIT mở): thành nét thường, giữ nguyên hình.</item>
    /// <item>Xóa: hatch + lớp vữa xóa theo; EXPLODE, JOIN, BLOCK…: giữ lại thành nét thường. OOPS: vẽ lại hatch + lớp vữa.</item>
    /// <item>Cửa, hốc: tường chỗ cũ liền lại, chỗ mới hở; dời / chép cả cụm tường + cửa thì không đụng gì. Tường người dùng đã sửa khác lúc khoét thì để yên.</item>
    /// </list>
    /// </summary>
    public static class SectionSync
    {
        /// <summary>Lệnh XÓA thật (nét bao mất thì hatch + vữa cũng đi); lệnh khác làm mất nét bao là BIẾN nó thành thứ khác → giữ phần còn lại. Rỗng = LISP xóa.</summary>
        private static readonly HashSet<string> Erasers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { string.Empty, "ERASE", "CUTCLIP", "CUTBASE" };

        /// <summary>Có gì phải nhận lại không (chỉ đọc, chạy lúc AutoCAD rảnh).</summary>
        public static bool Needed(Transaction tr, Database db, ICollection<long> scope)
        {
            foreach (long handle in scope)
            {
                if (!(Open(tr, db, handle) is DBObject obj))
                {
                    continue;
                }

                if (IsDebris(obj))
                {
                    if (!obj.IsErased && InSpace(tr, db, obj))
                    {
                        return true;
                    }
                }
                else if (SectionEntities.ReadMark(obj) is SectionMark mark)
                {
                    if (obj.IsErased)
                    {
                        if (mark.Self == handle && (mark.Hole?.Hole?.Bed != null || SectionEntities.Handles(mark).Any(h => Follows(tr, db, h, handle))))
                        {
                            return true;
                        }
                    }
                    else if (InSpace(tr, db, obj)
                        && (mark.Self != handle || EditSync.WasRestored(db, handle) || !string.Equals(mark.Shape, PolylineShapes.Of((Polyline)obj), StringComparison.Ordinal)))
                    {
                        return true;
                    }
                }
                else if (!obj.IsErased && IsOrphan(tr, db, obj) && InSpace(tr, db, obj))
                {
                    return true; // lớp vữa chép lẻ
                }
            }

            return false;
        }

        /// <param name="retype">Số đo vừa đổi → chọn lại kiểu khớp cỡ (module giữ danh sách kiểu); null = bỏ qua.</param>
        /// <returns>Số cấu kiện đã nhận lại.</returns>
        public static int Run(SectionWriter writer, Transaction tr, Database db, ICollection<long> scope, string lastCommand, Action<SectionPart>? retype)
        {
            List<(Polyline Line, SectionFollower Mark)> loose = Loose(tr, db, scope);
            bool erasing = Erasers.Contains(lastCommand ?? string.Empty), others = false;
            var holes = new List<HoleWork>(); // xét chỗ đứng SAU khi mọi tường trong lượt đã nhận lại
            var gone = new List<(SectionPart Part, List<Vector2> Outline)>();
            int count = 0;
            foreach (long handle in scope.OrderBy(h => h).ToList())
            {
                DBObject? obj = Open(tr, db, handle);
                if (IsDebris(obj) && !obj!.IsErased && InSpace(tr, db, obj))
                {
                    SectionEntities.Release(tr, (Entity)obj); // mảnh của nét bao / lớp vữa vừa phá: nét thường
                    continue;
                }

                if (!(obj is Polyline carrier) || !(SectionEntities.ReadMark(carrier) is SectionMark mark))
                {
                    continue;
                }

                if (carrier.IsErased)
                {
                    if (mark.Self == handle)
                    {
                        count += Removed(tr, db, carrier, mark, erasing) ? 1 : 0;
                        others |= mark.Hole is null;
                        if (erasing && mark.Hole?.Hole?.Bed != null)
                        {
                            gone.Add((mark.Hole, PolylineShapes.Parse(mark.Shape)));
                        }
                    }

                    continue;
                }

                if (!InSpace(tr, db, carrier))
                {
                    continue; // nằm trong định nghĩa block không đang mở: để yên
                }

                if (!carrier.Closed || carrier.NumberOfVertices < 3 || !(SectionEntities.Read(tr, carrier) is SectionPart part))
                {
                    if (mark.Self == handle)
                    {
                        ReleaseAll(tr, carrier, mark);
                    }
                    else
                    {
                        SectionEntities.Release(tr, carrier); // mảnh cắt ra từ nét bao: nét thường
                    }

                    count++;
                }
                else if (part.IsHole)
                {
                    HoleWork? work = mark.Self != handle ? CopiedHole(writer, tr, db, carrier, mark, part, loose)
                        : EditSync.WasRestored(db, handle) ? RestoredHole(writer, db, carrier, mark, part)
                        : !string.Equals(mark.Shape, PolylineShapes.Of(carrier), StringComparison.Ordinal) ? FollowedHole(writer, tr, carrier, mark, part) : null;
                    if (work != null)
                    {
                        if (SectionWriter.Read(carrier, work.Part))
                        {
                            retype?.Invoke(work.Part);
                        }

                        holes.Add(work);
                        count++;
                    }
                }
                else if (mark.Self != handle)
                {
                    Copied(writer, tr, db, carrier, mark, part, loose, retype);
                    count++;
                }
                else if (EditSync.WasRestored(db, handle))
                {
                    Restored(writer, tr, carrier, mark, part);
                    EditSync.ForgetRestored(db, handle);
                    count++;
                }
                else if (!string.Equals(mark.Shape, PolylineShapes.Of(carrier), StringComparison.Ordinal))
                {
                    Followed(writer, tr, carrier, mark, part, retype);
                    count++;
                }
            }

            if (holes.Count + gone.Count > 0)
            {
                Reseat(writer, tr, db, holes, gone, others);
            }

            foreach ((Polyline line, SectionFollower _) in loose)
            {
                SectionEntities.Release(tr, line); // vữa chép lẻ, không thuộc cấu kiện nào: nét thường
            }

            return count;
        }

        /// <summary>Một cửa / hốc vừa được dời, chép, đưa lại: dữ liệu bây giờ, chỗ cũ, nét còn dùng được.</summary>
        private sealed class HoleWork
        {
            public HoleWork(Polyline carrier, SectionPart part, Dictionary<string, ObjectId> alive)
            {
                Carrier = carrier;
                Part = part;
                Alive = alive;
                Outline = PolylineShapes.Vertices(carrier);
            }

            public Polyline Carrier { get; }

            public SectionPart Part { get; }

            public List<Vector2> Outline { get; }

            public Dictionary<string, ObjectId> Alive { get; }

            /// <summary>Lúc còn khoét tường ở chỗ cũ; null = ô mới có.</summary>
            public SectionPart? Before { get; set; }

            public List<Vector2>? From { get; set; }

            public bool? Adapt { get; set; }
        }

        private static HoleWork FollowedHole(SectionWriter writer, Transaction tr, Polyline carrier, SectionMark mark, SectionPart part)
        {
            List<Vector2> from = PolylineShapes.Parse(mark.Shape);
            Dictionary<string, ObjectId> alive = writer.Alive(carrier, mark);
            foreach (long handle in SectionEntities.Handles(mark))
            {
                if (SectionEntities.TryOpen(tr, carrier.Database, handle, out DBObject? obj) && SectionEntities.ReadFollower(obj)?.Owner == mark.Self && !alive.ContainsValue(obj!.ObjectId))
                {
                    SectionEntities.Release(tr, (Entity)obj); // người dùng đã sửa tay nét này: từ đây là nét của họ
                }
            }

            SectionEntities.MarkMissing(part, from, alive.Keys);
            var work = new HoleWork(carrier, part.Clone(), alive) { Before = part, From = from };
            SectionEntities.Rescale(work.Part, from, work.Outline);
            return work;
        }

        /// <summary>Bản chép nhận khung, kính, lanh tô chép theo; chép thiếu (chỉ chép nét bao) thì vẽ bù đúng những nét bản gốc đang có.</summary>
        private static HoleWork CopiedHole(SectionWriter writer, Transaction tr, Database db, Polyline carrier, SectionMark mark, SectionPart part, List<(Polyline Line, SectionFollower Mark)> loose)
        {
            Polyline? source = SourceOf(tr, db, mark);
            ICollection<string> had = source is null ? mark.Layers.Select(l => l.Side).ToList() : (ICollection<string>)writer.Alive(source, mark).Keys;
            List<Vector2> from = PolylineShapes.Parse(mark.Shape), outline = PolylineShapes.Vertices(carrier);
            SectionEntities.MarkMissing(part, from, had);
            var alive = new Dictionary<string, ObjectId>(StringComparer.Ordinal);
            foreach (SectionBit bit in SectionEntities.Expected(mark, outline))
            {
                int at = loose.FindIndex(l => l.Mark.Side == bit.Key && l.Mark.Owner == mark.Self && SectionShapes.Same(bit.Points, PolylineShapes.Vertices(l.Line)));
                if (at < 0)
                {
                    continue;
                }

                alive[bit.Key] = loose[at].Line.ObjectId;
                if (LinkedHatch(tr, loose[at].Line) is Hatch hatch)
                {
                    alive[bit.Key + SectionHoles.HatchSuffix] = hatch.ObjectId;
                }

                loose.RemoveAt(at);
            }

            part.Id = Guid.NewGuid().ToString("N");
            SectionEntities.Rescale(part, from, outline);
            return new HoleWork(carrier, part, alive);
        }

        private static HoleWork RestoredHole(SectionWriter writer, Database db, Polyline carrier, SectionMark mark, SectionPart part)
        {
            EditSync.ForgetRestored(db, carrier.Handle.Value);
            SectionEntities.MarkMissing(part, PolylineShapes.Parse(mark.Shape), mark.Layers.Select(l => l.Side).ToList());
            return new HoleWork(carrier, part, writer.Alive(carrier, mark)) { Adapt = false };
        }

        /// <summary>
        /// Tường theo cửa: liền ở chỗ ô vừa rời đi / vừa xóa, hở ở chỗ ô vừa tới. Ô đi cùng tường của nó (dời, chép, lật cả cụm) thì tường đã đúng sẵn, chỉ ghi lại số.
        /// </summary>
        /// <param name="others">Cấu kiện khác cũng bị xóa trong lượt này: người dùng đang dọn cả mảng, không dựng lại bức tường đã bị cửa chiếm hết.</param>
        private static void Reseat(SectionWriter writer, Transaction tr, Database db, List<HoleWork> holes, List<(SectionPart Part, List<Vector2> Outline)> gone, bool others)
        {
            SectionSceneReader reader = writer.ReadAround(holes.SelectMany(h => h.Outline.Concat(h.From ?? new List<Vector2>())).Concat(gone.SelectMany(g => g.Outline)));
            SectionWallSet walls = reader.Scene.Walls;
            foreach ((SectionPart part, List<Vector2> outline) in gone)
            {
                if (others)
                {
                    part.Hole!.Bed!.Wall = null;
                }

                walls.Heal(-1, part, outline);
            }

            var keys = new Dictionary<int, HoleWork>();
            foreach (HoleWork hole in holes)
            {
                int key = reader.KeyOf(hole.Carrier.ObjectId);
                keys[key > 0 ? key : -2 - keys.Count] = hole;
            }

            List<SectionHoleMove> moves = keys.Where(k => !walls.Stands(k.Value.Part, k.Value.Outline))
                .Select(k => new SectionHoleMove(k.Key, k.Value.Part, k.Value.Outline, k.Value.Before, k.Value.From) { Adapt = k.Value.Adapt }).ToList();
            Dictionary<int, SectionHoleChange> moved = walls.Move(moves).ToDictionary(m => m.Key);
            writer.Rebuild(walls, reader.IdOf, db.CurrentSpaceId);
            foreach (KeyValuePair<int, HoleWork> item in keys)
            {
                bool changed = moved.TryGetValue(item.Key, out SectionHoleChange? change);
                SectionPart part = changed ? change!.Part : item.Value.Part;
                List<Vector2> outline = changed ? change!.Outline : item.Value.Outline;
                part.Hole!.Sill = SectionPlacer.SillOf(part, outline, reader.Scene) ?? part.Hole.Sill;
                writer.Settle(item.Value.Carrier, part, outline, item.Value.Alive);
            }
        }

        /// <summary>Nét bao bị xóa: xóa hatch + lớp phụ, hoặc trả chúng thành nét thường.</summary>
        private static bool Removed(Transaction tr, Database db, Polyline carrier, SectionMark mark, bool erase)
        {
            var followers = new List<(ObjectId Id, bool Ours)>();
            foreach (long handle in SectionEntities.Handles(mark))
            {
                if (SectionEntities.TryOpen(tr, db, handle, out DBObject? obj) && SectionEntities.ReadFollower(obj)?.Owner == mark.Self)
                {
                    followers.Add((obj!.ObjectId, SectionEntities.Belongs(tr, carrier, mark, obj) != null)); // hỏi hết trước khi xóa: hatch lanh tô phải còn nét của nó
                }
            }

            foreach ((ObjectId id, bool ours) in followers)
            {
                var entity = (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true);
                if (erase && ours)
                {
                    entity.Erase();
                }
                else
                {
                    SectionEntities.Release(tr, entity);
                }
            }

            return followers.Count > 0;
        }

        private static void ReleaseAll(Transaction tr, Polyline carrier, SectionMark mark)
        {
            foreach ((ObjectId id, SectionFollower _) in SectionEntities.Followers(tr, carrier, mark))
            {
                SectionEntities.Release(tr, (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true));
            }

            SectionEntities.Release(tr, carrier);
        }

        private static void Followed(SectionWriter writer, Transaction tr, Polyline carrier, SectionMark mark, SectionPart part, Action<SectionPart>? retype)
        {
            var next = new SectionMark { Id = part.Id, Kind = part.Kind };
            Dictionary<string, ObjectId> alive = writer.Alive(carrier, mark);
            bool straight = !PolylineShapes.HasArc(carrier);
            List<Vector2> outline = PolylineShapes.Vertices(carrier);
            bool sameEdges = PolylineShapes.Parse(mark.Shape).Count == outline.Count; // số cạnh đổi thì tên "right.3" không còn trỏ đúng cạnh
            var layers = new List<SectionLayer>();
            foreach (KeyValuePair<string, ObjectId> follower in alive)
            {
                if (follower.Key == SectionEntities.HatchSide)
                {
                    next.Hatch = follower.Value.Handle.Value;
                    continue;
                }

                if (Follow(writer, tr, carrier, part, outline, follower.Key, follower.Value, straight, sameEdges) is SectionLayer layer)
                {
                    layers.Add(layer);
                    next.Layers.Add((layer.Key, follower.Value.Handle.Value));
                }
            }

            part.Layers = layers;
            Trim(part, next, mark);
            if (SectionWriter.Read(carrier, part))
            {
                retype?.Invoke(part);
            }

            writer.Save(carrier, part, next);
        }

        /// <summary>Một lớp phụ sau khi nét bao đổi: tool vẽ và chưa ai đụng → đưa theo; đã đi cùng nét bao / đã sửa mà còn áp mặt → đọc lại số đo; khác nữa → nét thường, null.</summary>
        private static SectionLayer? Follow(SectionWriter writer, Transaction tr, Polyline carrier, SectionPart part, List<Vector2> outline, string key, ObjectId id, bool straight, bool sameEdges)
        {
            var layer = (Polyline)tr.GetObject(id, OpenMode.ForRead);
            bool untouched = SectionEntities.ReadFollower(layer)?.Shape == PolylineShapes.Of(layer);
            SectionLayer? own = part.Layers.Find(l => l.Key == key);
            SectionLayer? Moved()
            {
                if (!straight || !untouched || own is null || !(SectionShapes.Layer(part.Kind, outline, own) is List<Vector2> points))
                {
                    return null;
                }

                writer.MoveLayer(id, carrier, key, points);
                return own;
            }

            SectionLayer? Attached()
            {
                if (!straight || !(SectionShapes.AttachedLayer(part.Kind, outline, SectionSides.Of(key), PolylineShapes.Vertices(layer)) is SectionLayer found))
                {
                    return null;
                }

                found.Thickness = SectionWriter.Round(found.Thickness);
                if (!untouched || found.Key != key)
                {
                    SectionEntities.WriteFollower(tr, (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true), carrier.Handle.Value, found.Key);
                }

                return found;
            }

            SectionLayer? result = sameEdges ? Moved() ?? Attached() : Attached() ?? Moved();
            if (result is null)
            {
                SectionEntities.Release(tr, (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true));
            }

            return result;
        }

        private static void Copied(SectionWriter writer, Transaction tr, Database db, Polyline carrier, SectionMark mark, SectionPart part,
            List<(Polyline Line, SectionFollower Mark)> loose, Action<SectionPart>? retype)
        {
            Polyline? source = SourceOf(tr, db, mark);
            Dictionary<string, ObjectId>? sourceAlive = source is null ? null : writer.Alive(source, mark);
            part.Id = Guid.NewGuid().ToString("N");
            var next = new SectionMark { Id = part.Id, Kind = part.Kind };
            var space = (BlockTableRecord)tr.GetObject(carrier.OwnerId, OpenMode.ForWrite);
            long self = carrier.Handle.Value;
            bool added = false;
            if (LinkedHatch(tr, carrier) is Hatch hatch)
            {
                SectionEntities.WriteFollower(tr, (Entity)tr.GetObject(hatch.ObjectId, OpenMode.ForWrite, false, true), self, SectionEntities.HatchSide);
                next.Hatch = hatch.Handle.Value;
            }
            else if (mark.Hatch != 0 && (sourceAlive is null || sourceAlive.ContainsKey(SectionEntities.HatchSide)))
            {
                next.Hatch = writer.AddHatch(space, carrier, part); // chỉ chép nét bao: bản chép vẫn đủ hatch
                added = true;
            }

            bool straight = !PolylineShapes.HasArc(carrier);
            List<Vector2> outline = PolylineShapes.Vertices(carrier);
            var layers = new List<SectionLayer>();
            foreach ((string key, long _) in mark.Layers)
            {
                SectionLayer? layer = null;
                int at = straight ? loose.FindIndex(l => l.Mark.Side == key && l.Mark.Owner == mark.Self
                    && (layer = SectionShapes.AttachedLayer(part.Kind, outline, SectionSides.Of(key), PolylineShapes.Vertices(l.Line))) != null) : -1;
                if (at >= 0)
                {
                    Polyline line = loose[at].Line;
                    loose.RemoveAt(at);
                    layer!.Thickness = SectionWriter.Round(layer.Thickness);
                    SectionEntities.WriteFollower(tr, (Entity)tr.GetObject(line.ObjectId, OpenMode.ForWrite, false, true), self, layer.Key);
                    next.Layers.Add((layer.Key, line.Handle.Value));
                    layers.Add(layer);
                }
                else if (straight && (sourceAlive is null || sourceAlive.ContainsKey(key)) && part.Layers.Find(l => l.Key == key) is SectionLayer own
                    && SectionShapes.Layer(part.Kind, outline, own) is List<Vector2> points)
                {
                    next.Layers.Add((key, writer.AddLayer(space, carrier, key, points)));
                    layers.Add(own);
                    added = true;
                }
            }

            part.Layers = layers;
            Trim(part, next, mark);
            if (SectionWriter.Read(carrier, part))
            {
                retype?.Invoke(part);
            }

            writer.Save(carrier, part, next);
            if (added)
            {
                writer.Order(space, carrier, part, next);
            }
        }

        /// <summary>OOPS đưa nét bao về, hatch / vữa tool xóa theo thì vẽ lại.</summary>
        private static void Restored(SectionWriter writer, Transaction tr, Polyline carrier, SectionMark mark, SectionPart part)
        {
            var next = new SectionMark { Id = part.Id, Kind = part.Kind };
            Dictionary<string, ObjectId> alive = writer.Alive(carrier, mark);
            var space = (BlockTableRecord)tr.GetObject(carrier.OwnerId, OpenMode.ForWrite);
            next.Hatch = alive.TryGetValue(SectionEntities.HatchSide, out ObjectId hatch) ? hatch.Handle.Value : mark.Hatch != 0 ? writer.AddHatch(space, carrier, part) : 0;
            List<Vector2> outline = PolylineShapes.Vertices(carrier);
            foreach ((string key, long _) in mark.Layers)
            {
                if (alive.TryGetValue(key, out ObjectId layer))
                {
                    next.Layers.Add((key, layer.Handle.Value));
                }
                else if (part.Layers.Find(l => l.Key == key) is SectionLayer own && SectionShapes.Layer(part.Kind, outline, own) is List<Vector2> points)
                {
                    next.Layers.Add((key, writer.AddLayer(space, carrier, key, points)));
                }
            }

            writer.Save(carrier, part, next);
            writer.Order(space, carrier, part, next);
        }

        /// <summary>Lớp / hatch không còn trên bản vẽ → bỏ khỏi dữ liệu (người dùng đã xóa hoặc đã sửa tay).</summary>
        private static void Trim(SectionPart part, SectionMark next, SectionMark before)
        {
            part.Layers.RemoveAll(l => !next.Layers.Exists(n => n.Side == l.Key));
            if (next.Hatch == 0 && before.Hatch != 0)
            {
                part.MaterialId = string.Empty;
            }
        }

        /// <summary>Cấu kiện gốc của một bản chép; đã mất (cắt dán, bản vẽ khác) → null.</summary>
        private static Polyline? SourceOf(Transaction tr, Database db, SectionMark mark) =>
            SectionEntities.TryOpen(tr, db, mark.Self, out DBObject? found) && found is Polyline origin && SectionEntities.ReadMark(origin)?.Id == mark.Id ? origin : null;

        /// <summary>Hatch liên kết với polyline (kể cả hatch chép theo — AutoCAD nối lại liên kết cho bản chép).</summary>
        private static Hatch? LinkedHatch(Transaction tr, Polyline carrier)
        {
            using (ObjectIdCollection reactors = carrier.GetPersistentReactorIds())
            {
                foreach (ObjectId id in reactors)
                {
                    if (!id.IsNull && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Hatch hatch && SectionEntities.ReadFollower(hatch) != null)
                    {
                        return hatch;
                    }
                }
            }

            return null;
        }

        /// <summary>Lớp phụ vừa chép (dấu còn trỏ về cấu kiện gốc nhưng gốc không liệt kê nó).</summary>
        private static List<(Polyline Line, SectionFollower Mark)> Loose(Transaction tr, Database db, ICollection<long> scope)
        {
            var result = new List<(Polyline, SectionFollower)>();
            foreach (long handle in scope)
            {
                if (Open(tr, db, handle) is Polyline line && !line.IsErased && InSpace(tr, db, line) && IsOrphan(tr, db, line))
                {
                    result.Add((line, SectionEntities.ReadFollower(line)!));
                }
            }

            return result;
        }

        /// <summary>LINE / ARC còn dính dấu của polyline vừa EXPLODE (AutoCAD chép XData sang từng mảnh).</summary>
        private static bool IsDebris(DBObject? obj) =>
            obj is Curve && !(obj is Polyline) && (SectionEntities.ReadMark(obj) != null || SectionEntities.ReadFollower(obj) != null);

        private static bool IsOrphan(Transaction tr, Database db, DBObject obj)
        {
            if (!(obj is Polyline) || !(SectionEntities.ReadFollower(obj) is SectionFollower follower))
            {
                return false;
            }

            if (!db.TryGetObjectId(new Handle(follower.Owner), out ObjectId ownerId) || ownerId.IsNull)
            {
                return true; // dán từ bản vẽ khác
            }

            SectionMark? owner = SectionEntities.ReadMark(tr.GetObject(ownerId, OpenMode.ForRead, true));
            long handle = obj.Handle.Value;
            return owner is null || owner.Self != follower.Owner || !SectionEntities.Handles(owner).Contains(handle);
        }

        private static bool Follows(Transaction tr, Database db, long handle, long owner) =>
            SectionEntities.TryOpen(tr, db, handle, out DBObject? obj) && SectionEntities.ReadFollower(obj)?.Owner == owner;

        private static DBObject? Open(Transaction tr, Database db, long handle)
        {
            try
            {
                return db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsNull ? tr.GetObject(id, OpenMode.ForRead, true) : null;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null; // đã bị dọn khỏi bản vẽ
            }
        }

        /// <summary>Nằm ở Model / Layout hoặc trong block đang mở sửa — bản chép nằm trong định nghĩa block khác thì không đụng.</summary>
        private static bool InSpace(Transaction tr, Database db, DBObject obj) =>
            obj.OwnerId == db.CurrentSpaceId || (tr.GetObject(obj.OwnerId, OpenMode.ForRead) is BlockTableRecord owner && owner.IsLayout);
    }
}
