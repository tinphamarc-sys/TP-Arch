using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Lần xóa tường gần nhất: người dùng xóa NÉT tường, tool xóa theo nét tim, cửa, hatch và sửa tường còn lại. OOPS chỉ đưa lại nét người dùng đã xóa → tool lấy lại ĐÚNG các đối tượng cũ
    /// kia (chỗ dời, màu, chữ người dùng đã sửa còn nguyên), trả dữ liệu tường bị sửa theo. Tường người dùng đã sửa tiếp sau lúc xóa thì để yên. Sống theo phiên bản vẽ
    /// (<see cref="EditSync.Session{T}"/>): OOPS cũng chỉ đưa lại lần ERASE cuối.
    /// </summary>
    internal sealed class WallEraseLog
    {
        /// <summary>Nét vùng người dùng đã xóa (handle).</summary>
        private readonly HashSet<long> _erased = new HashSet<long>();

        /// <summary>Đối tượng tool xóa theo: nét tim, cửa, hatch, nét của vùng vẽ lại.</summary>
        private readonly HashSet<ObjectId> _swept = new HashSet<ObjectId>();

        /// <summary>Hatch mất nét biên vì lần xóa đó → handle biên ngoài cũ của nó.</summary>
        private readonly List<(ObjectId Hatch, long Outer)> _hatches = new List<(ObjectId, long)>();

        /// <summary>Tường còn lại bị sửa theo: dữ liệu trước lúc xóa, dữ liệu sau (để biết người dùng có sửa tiếp không).</summary>
        private readonly List<(ObjectId Carrier, Wall Before, string After)> _changed = new List<(ObjectId, Wall, string)>();

        /// <summary>Tường tool vẽ thêm cho mảnh còn lại.</summary>
        private readonly List<(ObjectId Carrier, string After)> _added = new List<(ObjectId, string)>();

        /// <summary>Nét trát của mặt thôi trát theo lần xóa đó, đã trả cho người dùng: thẻ vùng, dữ liệu vùng lúc còn là nét của tool, hình lúc trả.</summary>
        private readonly List<(ObjectId Line, TypedValue[] Tag, DataEnvelope Data, List<BulgePoint> Shape)> _freed = new List<(ObjectId, TypedValue[], DataEnvelope, List<BulgePoint>)>();

        /// <summary>Nét chép ra cho phần thôi trát của một nét trát chung với tường khác, hình lúc chép.</summary>
        private readonly List<(ObjectId Line, List<BulgePoint> Shape)> _own = new List<(ObjectId, List<BulgePoint>)>();

        private bool _open;

        public static WallEraseLog Of(Database db) => EditSync.Session<WallEraseLog>(db);

        /// <summary>Quên lần xóa cũ.</summary>
        public void Forget()
        {
            _open = false;
            _erased.Clear();
            _swept.Clear();
            _hatches.Clear();
            _changed.Clear();
            _added.Clear();
            _freed.Clear();
            _own.Clear();
        }

        /// <summary>Bắt đầu ghi lần xóa mới: người dùng vừa xóa các nét <paramref name="erased"/>.</summary>
        public void Begin(IEnumerable<long> erased)
        {
            Forget();
            _erased.UnionWith(erased);
            _open = true;
        }

        public void Change(ObjectId carrier, Wall before, Wall after) => _changed.Add((carrier, before, Text(after)));

        public void Add(ObjectId carrier, Wall wall) => _added.Add((carrier, Text(wall)));

        /// <summary>Sắp trả nét trát <paramref name="entity"/> cho người dùng (chưa gỡ thẻ).</summary>
        public void Free(Transaction tr, Entity entity)
        {
            if (_open && entity is Polyline line && WallEntities.RawTag(line) is TypedValue[] tag && EnvelopeStore.Read(tr, line) is DataEnvelope data
                && WallEntities.CarrierVertices(line, out bool _) is List<BulgePoint> shape)
            {
                _freed.Add((line.ObjectId, tag, data, shape));
            }
        }

        public void Own(Polyline part)
        {
            if (_open && WallEntities.CarrierVertices(part, out bool _) is List<BulgePoint> shape)
            {
                _own.Add((part.ObjectId, shape));
            }
        }

        /// <summary>Dựng xong vùng gộp: ghi nốt thứ tool đã tự xóa, hatch mất biên.</summary>
        public void End(WallRenderer renderer)
        {
            if (!_open)
            {
                return;
            }

            _open = false;
            _swept.UnionWith(renderer.Swept);
            _hatches.AddRange(renderer.LostHatches);
        }

        /// <summary>Trong <paramref name="scope"/> có nét tường vừa được OOPS đưa lại mà lần xóa đó tool đã xóa / sửa theo.</summary>
        public bool Wants(Database db, ICollection<long>? scope) => scope != null && _swept.Count + _changed.Count + _added.Count > 0
            && _erased.Any(h => scope.Contains(h) && EditSync.WasRestored(db, h));

        /// <summary>Lấy lại mọi thứ của lần xóa đó (chạy lại lần nữa không hại: thứ đã có thì để yên).</summary>
        /// <returns>
        /// Nét người dùng đã xóa, nay về lại (handle). Tường đã đủ dữ liệu cũ → KHÔNG đọc các nét này như một lần sửa hình: trên bản vẽ còn cả nét tool vẽ thay chúng, đọc chung thì tường bên
        /// cạnh thành hình lạ. Tầng đó được vẽ lại, lấy đúng các nét vừa về.
        /// </returns>
        public HashSet<long> Restore(Transaction tr, Database db, WallRenderer renderer)
        {
            var back = new HashSet<long>();
            foreach (long handle in _erased)
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is { } line && WallEntities.RegionTag(line) is { } tag)
                {
                    back.Add(handle);
                    renderer.TouchLevel(line.OwnerId, tag.Level);
                }
            }

            var walls = new List<(Entity Carrier, Wall Wall)>();
            foreach (ObjectId id in _swept.Where(i => i.IsErased).ToList())
            {
                DBObject obj = tr.GetObject(id, OpenMode.ForWrite, true, true);
                obj.Erase(false);
                if (WallEntities.ReadRaw(tr, obj) is Wall wall)
                {
                    renderer.Faces.Note(null, wall);
                    renderer.TouchLevel(obj.OwnerId, wall.LevelId ?? string.Empty);
                    walls.Add(((Entity)obj, wall));
                }
            }

            foreach ((ObjectId id, TypedValue[] tag, DataEnvelope data, List<BulgePoint> shape) in _freed)
            {
                if (Still(tr, id, shape) is Polyline line)
                {
                    WallEntities.Retag(tr, line, tag); // mặt đó lại có trát: nét này lại là lớp trát của tool, không vẽ thêm nét trùng
                    EnvelopeStore.Write(tr, line, data);
                }
            }

            foreach ((ObjectId id, List<BulgePoint> shape) in _own)
            {
                if (Still(tr, id, shape) is Polyline part)
                {
                    tr.ForWriting(part).Erase(); // nét trát chung nay phủ lại chỗ này
                }
            }

            foreach ((ObjectId hatch, long outer) in _hatches)
            {
                renderer.Rebind(hatch, outer);
            }

            foreach ((ObjectId id, string after) in _added)
            {
                if (!id.IsErased && Now(tr, id) is Wall piece && Text(piece) == after)
                {
                    renderer.Erase((Entity)tr.GetObject(id, OpenMode.ForWrite, false, true)); // mảnh tách ra vì lần xóa đó
                }
            }

            foreach ((ObjectId id, Wall before, string after) in _changed)
            {
                if (id.IsErased || !(Now(tr, id) is Wall now) || Text(now) != after)
                {
                    continue; // người dùng đã sửa tiếp tường này
                }

                foreach (KeyValuePair<string, long> door in now.OpeningRefs.Where(d => !before.OpeningRefs.ContainsValue(d.Value)))
                {
                    if (db.TryGetObjectId(new Handle(door.Value), out ObjectId block) && !block.IsErased && tr.GetObject(block, OpenMode.ForRead) is BlockReference reference)
                    {
                        renderer.Spare(reference, door.Key); // cửa nhận hộ tường vừa xóa: trả lại
                    }
                }

                renderer.Update((Entity)tr.GetObject(id, OpenMode.ForWrite, false, true), WallStorage.Clone(before));
            }

            foreach ((Entity carrier, Wall wall) in walls.Where(w => w.Wall.OpeningRefs.Values.Any(h => OpeningRefScanner.IsElsewhere(tr, db, h, w.Carrier.Handle.Value))))
            {
                renderer.Update(carrier, wall); // cửa của nó đã sang tường bên lúc xóa: nhận lại đúng block đó
            }

            return back;
        }

        /// <summary>Nét còn đó và người dùng chưa sửa hình từ lúc ghi.</summary>
        private static Polyline? Still(Transaction tr, ObjectId id, List<BulgePoint> shape) => !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Polyline line
            && WallEntities.CarrierVertices(line, out bool _) is List<BulgePoint> now && now.Count == shape.Count
            && now.Zip(shape, (a, b) => a.Point.DistanceTo(b.Point) <= WallRegionReuse.Tolerance && Math.Abs(a.Bulge - b.Bulge) <= 1e-6).All(same => same) ? line : null;

        private static Wall? Now(Transaction tr, ObjectId id) => WallEntities.ReadRaw(tr, tr.GetObject(id, OpenMode.ForRead));

        /// <summary>Dữ liệu tường để so, bỏ phần tool tự tính lại (nối góc, block cửa).</summary>
        private static string Text(Wall wall)
        {
            Wall copy = WallStorage.Clone(wall);
            copy.Joins = new WallJoins();
            copy.OpeningRefs.Clear();
            return JsonCodec.Serialize(copy);
        }
    }
}
