using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Sections;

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
                        if (mark.Self == handle && SectionEntities.Handles(mark).Any(h => Follows(tr, db, h, handle)))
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
                    count += mark.Self == handle && Removed(tr, db, carrier, mark, Erasers.Contains(lastCommand ?? string.Empty)) ? 1 : 0;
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

            foreach ((Polyline line, SectionFollower _) in loose)
            {
                SectionEntities.Release(tr, line); // vữa chép lẻ, không thuộc cấu kiện nào: nét thường
            }

            return count;
        }

        /// <summary>Nét bao bị xóa: xóa hatch + lớp phụ, hoặc trả chúng thành nét thường.</summary>
        private static bool Removed(Transaction tr, Database db, Polyline carrier, SectionMark mark, bool erase)
        {
            bool any = false;
            foreach (long handle in SectionEntities.Handles(mark))
            {
                if (!SectionEntities.TryOpen(tr, db, handle, out DBObject? obj) || SectionEntities.ReadFollower(obj)?.Owner != mark.Self)
                {
                    continue;
                }

                bool ours = SectionEntities.Belongs(carrier, mark, obj) != null;
                var entity = (Entity)tr.GetObject(obj!.ObjectId, OpenMode.ForWrite, false, true);
                if (erase && ours)
                {
                    entity.Erase();
                }
                else
                {
                    SectionEntities.Release(tr, entity);
                }

                any = true;
            }

            return any;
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
            foreach (KeyValuePair<string, ObjectId> follower in alive)
            {
                if (follower.Key == SectionEntities.HatchSide)
                {
                    next.Hatch = follower.Value.Handle.Value;
                    continue;
                }

                if (Follow(writer, tr, carrier, part, outline, follower.Key, follower.Value, straight))
                {
                    next.Layers.Add((follower.Key, follower.Value.Handle.Value));
                }
            }

            Trim(part, next, mark);
            if (SectionWriter.Read(carrier, part))
            {
                retype?.Invoke(part);
            }

            writer.Save(carrier, part, next);
        }

        /// <summary>Một lớp phụ sau khi nét bao đổi: còn áp mặt / kéo theo → true; người dùng đã sửa tay → nét thường, false.</summary>
        private static bool Follow(SectionWriter writer, Transaction tr, Polyline carrier, SectionPart part, List<Vector2> outline, string side, ObjectId id, bool straight)
        {
            var layer = (Polyline)tr.GetObject(id, OpenMode.ForRead);
            SectionFollower? stored = SectionEntities.ReadFollower(layer);
            if (straight && SectionShapes.AttachedLayer(part.Kind, outline, side, PolylineShapes.Vertices(layer)) is double thickness)
            {
                part.SetLayer(side, SectionWriter.Round(thickness));
                if (stored != null && stored.Shape != PolylineShapes.Of(layer))
                {
                    SectionEntities.WriteFollower(tr, (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true), carrier.Handle.Value, side);
                }

                return true;
            }

            if (straight && stored != null && stored.Shape == PolylineShapes.Of(layer) && SectionShapes.Layer(part.Kind, outline, side, part.LayerAt(side)) is List<Vector2> points)
            {
                writer.MoveLayer(id, carrier, side, points);
                return true;
            }

            SectionEntities.Release(tr, (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true));
            return false;
        }

        private static void Copied(SectionWriter writer, Transaction tr, Database db, Polyline carrier, SectionMark mark, SectionPart part,
            List<(Polyline Line, SectionFollower Mark)> loose, Action<SectionPart>? retype)
        {
            Polyline? source = SectionEntities.TryOpen(tr, db, mark.Self, out DBObject? found) && found is Polyline origin && SectionEntities.ReadMark(origin)?.Id == mark.Id ? origin : null;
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
            foreach ((string side, long _) in mark.Layers)
            {
                int at = straight
                    ? loose.FindIndex(l => l.Mark.Side == side && l.Mark.Owner == mark.Self && SectionShapes.AttachedLayer(part.Kind, outline, side, PolylineShapes.Vertices(l.Line)) != null)
                    : -1;
                if (at >= 0)
                {
                    Polyline line = loose[at].Line;
                    loose.RemoveAt(at);
                    part.SetLayer(side, SectionWriter.Round(SectionShapes.AttachedLayer(part.Kind, outline, side, PolylineShapes.Vertices(line))!.Value));
                    SectionEntities.WriteFollower(tr, (Entity)tr.GetObject(line.ObjectId, OpenMode.ForWrite, false, true), self, side);
                    next.Layers.Add((side, line.Handle.Value));
                }
                else if (straight && (sourceAlive is null || sourceAlive.ContainsKey(side)) && SectionShapes.Layer(part.Kind, outline, side, part.LayerAt(side)) is List<Vector2> points)
                {
                    next.Layers.Add((side, writer.AddLayer(space, carrier, side, points)));
                    added = true;
                }
            }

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
            foreach ((string side, long _) in mark.Layers)
            {
                if (alive.TryGetValue(side, out ObjectId layer))
                {
                    next.Layers.Add((side, layer.Handle.Value));
                }
                else if (SectionShapes.Layer(part.Kind, outline, side, part.LayerAt(side)) is List<Vector2> points)
                {
                    next.Layers.Add((side, writer.AddLayer(space, carrier, side, points)));
                }
            }

            writer.Save(carrier, part, next);
            writer.Order(space, carrier, part, next);
        }

        /// <summary>Lớp / hatch không còn trên bản vẽ → bỏ khỏi dữ liệu (người dùng đã xóa hoặc đã sửa tay).</summary>
        private static void Trim(SectionPart part, SectionMark next, SectionMark before)
        {
            foreach (string side in part.Layers.Select(l => l.Side).ToList())
            {
                if (!next.Layers.Exists(l => l.Side == side))
                {
                    part.SetLayer(side, 0);
                }
            }

            if (next.Hatch == 0 && before.Hatch != 0)
            {
                part.MaterialId = string.Empty;
            }
        }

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
