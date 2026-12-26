using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Vách chung (26/12, spec wall-loose "Tường chồng nhau"): tường vừa vẽ / chép / kéo tới có đoạn trùng khít tường đang có → đoạn đó dùng chung tường đang có, dữ liệu chỉ còn MỘT tường
    /// (Core <see cref="WallDuplicates"/>). Hình trên bản vẽ không đổi. Phòng đang giữ vách bị xóa / dời / đổi cạnh → phòng bên lấy lại vách của nó (Core <see cref="WallShares"/>).
    /// </summary>
    public sealed partial class WallCommands
    {
        private const string SharedNote = "đoạn trùng tường đang có dùng chung tường đó";

        /// <summary>
        /// Vẽ thêm các tường <paramref name="fresh"/> vào không gian hiện tại (hoặc không gian ghi kèm): bỏ đoạn trùng tường đang có, nối góc, rồi vẽ MỘT lần. Trả các tường thật sự vẽ (tường
        /// trùng một đoạn có thể còn vài đoạn); <paramref name="shared"/> = có đoạn dùng chung.
        /// </summary>
        private static List<Wall> DrawNew(WallRenderer renderer, Database db, IEnumerable<(Wall Wall, ObjectId Space)> fresh, out bool shared)
        {
            List<(Wall Wall, ObjectId Space)> created = fresh.Select(f => (f.Wall, Space: f.Space.IsNull ? db.CurrentSpaceId : f.Space)).ToList();
            shared = Settle(renderer, db, created, Array.Empty<ObjectId>());
            return created.Select(c => c.Wall).ToList();
        }

        private static List<Wall> DrawNew(WallRenderer renderer, Database db, IEnumerable<Wall> fresh, out bool shared) =>
            DrawNew(renderer, db, fresh.Select(w => (w, ObjectId.Null)), out shared);

        /// <summary>
        /// Bỏ đoạn trùng, nối góc rồi vẽ: các tường sắp vẽ <paramref name="created"/>, các tường đang có <paramref name="moved"/> vừa ghi hình mới (tay nắm, dim tạm). true = có đoạn dùng chung.
        /// Trong transaction của <see cref="Render"/>.
        /// </summary>
        /// <param name="before">Tường lúc chưa sửa (<see cref="Snapshot"/>) — lệnh có xóa / đổi hình tường đang có.</param>
        private static bool Settle(WallRenderer renderer, Database db, List<(Wall Wall, ObjectId Space)> created, ICollection<ObjectId> moved,
            IReadOnlyCollection<(Wall Wall, ObjectId Space)>? before = null)
        {
            Transaction tr = db.TransactionManager.TopTransaction;
            List<WallItem> walls = WallSelection.All(tr, db, new List<string>()); // tường đọc lỗi: AutoJoin báo
            HashSet<ObjectId> whole = GiveBack(tr, walls, before ?? Array.Empty<(Wall, ObjectId)>(), item => renderer.Erase((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true)));
            var changed = new HashSet<ObjectId>(whole);
            var parts = new List<(Wall Wall, ObjectId Space)>();
            Share(tr, walls, whole, parts, changed); // đoạn nào vẫn còn tường khác che thì vẫn dùng chung
            bool shared = Share(tr, walls, moved.Except(whole).ToList(), created, changed);
            created.AddRange(parts);
            if (WallsRuntime.AutoJoin)
            {
                changed.UnionWith(JoinFirst(tr, walls, created).Select(w => w.Id));
            }

            foreach (WallItem item in walls.Where(w => changed.Contains(w.Id)))
            {
                renderer.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Wall);
            }

            created.ForEach(c => renderer.Create(c.Wall, c.Space));
            return shared;
        }

        /// <summary>Tường lúc chưa sửa, kèm không gian — chỉ chép khi có phòng dùng chung vách.</summary>
        private static List<(Wall Wall, ObjectId Space)> Snapshot(Transaction tr, IEnumerable<(ObjectId Id, Wall Wall)> walls)
        {
            List<(ObjectId Id, Wall Wall)> all = walls.ToList();
            return all.Any(w => w.Wall.Shared != null)
                ? all.Select(w => (WallStorage.Clone(w.Wall), tr.GetObject(w.Id, OpenMode.ForRead).OwnerId)).ToList()
                : new List<(Wall Wall, ObjectId Space)>();
        }

        private static List<(Wall Wall, ObjectId Space)> Snapshot(Transaction tr, Database db) => Snapshot(tr, WallSelection.All(tr, db, new List<string>()).Select(w => (w.Id, w.Wall)));

        /// <summary>
        /// Phòng bên của tường vừa bị xóa / dời / đổi cạnh lấy lại đoạn vách từng dùng chung, sửa ngay trong danh sách. Hai mảnh liền lại thành một tường → mảnh thừa bỏ khỏi danh sách,
        /// <paramref name="drop"/> xóa nó. Trả các tường đã đổi.
        /// </summary>
        private static HashSet<ObjectId> GiveBack(Transaction tr, List<WallItem> walls, IReadOnlyCollection<(Wall Wall, ObjectId Space)> before, Action<WallItem> drop)
        {
            var whole = new HashSet<ObjectId>();
            foreach (IGrouping<ObjectId, (Wall Wall, ObjectId Space)> space in before.GroupBy(b => b.Space).Where(s => s.Any(b => b.Wall.Shared != null)))
            {
                List<WallItem> items = walls.Where(w => tr.GetObject(w.Id, OpenMode.ForRead).OwnerId == space.Key).ToList();
                if (items.Select(i => i.Wall.Id).Distinct(StringComparer.Ordinal).Count() < items.Count)
                {
                    continue; // nét tim vừa chép còn trùng mã tường gốc
                }

                WallShareResult result = WallShares.Restore(items.Select(w => w.Wall).ToList(), space.Select(b => b.Wall).ToList());
                foreach (WallItem item in items)
                {
                    if (result.Updated.TryGetValue(item.Wall.Id, out Wall? wall))
                    {
                        item.Wall = wall;
                        whole.Add(item.Id);
                    }
                    else if (result.Removed.Contains(item.Wall.Id))
                    {
                        walls.Remove(item);
                        drop(item);
                    }
                }
            }

            return whole;
        }

        /// <summary>
        /// Các tường sắp chép (lệnh Chép, Mảng), kèm không gian: phòng dùng chung vách với phòng không được chọn → có đủ mọi mặt và cửa ở vách, đúng như đang thấy. Bản chép tới nơi lại trùng
        /// tường đang có thì <see cref="Share"/> tính sau.
        /// </summary>
        private static List<(Wall Wall, ObjectId Space)> Detached(Database db, List<WallItem> picked) => db.Run(tr =>
        {
            ObjectId SpaceOf(ObjectId id) => tr.GetObject(id, OpenMode.ForRead).OwnerId;
            var sources = new List<(Wall Wall, ObjectId Space)>();
            List<WallItem> all = picked.Any(p => p.Wall.Shared != null) ? WallSelection.All(tr, db, new List<string>()) : new List<WallItem>();
            foreach (IGrouping<ObjectId, WallItem> space in picked.GroupBy(p => SpaceOf(p.Id)))
            {
                List<Wall> walls = space.Select(p => p.Wall).ToList();
                WallShareResult result = WallShares.Detached(walls, all.Where(w => SpaceOf(w.Id) == space.Key && picked.All(p => p.Id != w.Id)).Select(w => w.Wall).ToList());
                sources.AddRange(walls.Where(w => !result.Removed.Contains(w.Id)).Select(w => (result.Updated.TryGetValue(w.Id, out Wall? whole) ? whole : w, space.Key)));
            }

            return sources;
        });

        /// <summary>
        /// Bỏ đoạn trùng, sửa ngay trong danh sách: tường đang có vừa bị kéo tới (<paramref name="moved"/>) còn đoạn dài nhất, các đoạn khác vào <paramref name="created"/>; tường sắp vẽ thay
        /// bằng các đoạn còn lại; cửa trên đoạn trùng sang tường kia. Tường đang có phải vẽ lại thêm vào <paramref name="changed"/>. true = có đoạn dùng chung.
        /// </summary>
        private static bool Share(Transaction tr, IReadOnlyCollection<WallItem> walls, ICollection<ObjectId> moved, List<(Wall Wall, ObjectId Space)> created, ISet<ObjectId> changed)
        {
            if (!WallsRuntime.AutoJoin)
            {
                return false; // tắt trim giao: mỗi tường giữ nguyên nét của nó
            }

            bool shared = false;
            Dictionary<ObjectId, List<WallItem>> spaces = walls.GroupBy(w => tr.GetObject(w.Id, OpenMode.ForRead).OwnerId).ToDictionary(g => g.Key, g => g.ToList());
            foreach (ObjectId space in created.Select(c => c.Space).Concat(spaces.Where(s => s.Value.Any(w => moved.Contains(w.Id))).Select(s => s.Key)).Distinct().ToList())
            {
                List<WallItem> items = spaces.TryGetValue(space, out List<WallItem>? here) ? here : new List<WallItem>();
                List<Wall> added = created.Where(c => c.Space == space).Select(c => c.Wall).ToList();
                List<string> ids = items.Select(i => i.Wall.Id).Concat(added.Select(w => w.Id)).ToList();
                if (ids.Any(string.IsNullOrEmpty) || ids.Distinct(StringComparer.Ordinal).Count() < ids.Count)
                {
                    continue; // nét tim vừa chép còn trùng mã tường gốc
                }

                void Apply(WallDuplicateResult result)
                {
                    foreach (KeyValuePair<string, Wall> host in result.Updated)
                    {
                        Put(host.Key, new List<Wall> { host.Value });
                    }

                    foreach (KeyValuePair<string, List<Wall>> rest in result.Rest)
                    {
                        Put(rest.Key, rest.Value);
                        shared = true;
                    }
                }

                void Put(string id, List<Wall> pieces)
                {
                    if (items.FirstOrDefault(i => i.Wall.Id == id) is WallItem item)
                    {
                        item.Wall = pieces[0];
                        changed.Add(item.Id);
                        created.AddRange(pieces.Skip(1).Select(p => (p, space)));
                        return;
                    }

                    int at = created.FindIndex(c => c.Wall.Id == id);
                    created.RemoveAt(at);
                    created.InsertRange(at, pieces.Select(p => (p, space)));
                }

                List<WallItem> pulled = items.Where(i => moved.Contains(i.Id)).ToList();
                if (pulled.Count > 0)
                {
                    Apply(WallDuplicates.Resolve(pulled.Select(w => w.Wall).ToList(), items.Except(pulled).Select(w => w.Wall).ToList(), among: false));
                }

                if (added.Count > 0)
                {
                    Apply(WallDuplicates.Resolve(added, items.Select(w => w.Wall).ToList()));
                }
            }

            return shared;
        }
    }
}
