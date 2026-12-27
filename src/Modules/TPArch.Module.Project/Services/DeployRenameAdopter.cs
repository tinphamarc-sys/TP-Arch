using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Persistence;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mặt cắt của bộ triển khai đổi tên (ô tên ở panel Thiết lập bộ, hoặc sửa chữ trên ký hiệu hướng nhìn). Tên là KHÓA HÌNH: đổi mỗi tên thì lần vẽ sau coi là hình mới — hình
    /// nhảy về chỗ tự xếp, khung bản vẽ đứng trơ, mất nét sửa tay (24/12). Vì vậy trước khi dựng lại phải đổi khóa ở MỌI nơi: dữ liệu bộ (Core <see cref="DeployRenames"/>), thẻ
    /// trên nét rời, block mặt cắt.
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        /// <summary>Tên lần vẽ trước (đang ghi trong khung) → tên bây giờ của các mặt cắt vừa đổi tên; không đổi → rỗng. Chỉ đọc.</summary>
        private Dictionary<string, string> PendingRenames(BlockReference reference, RoomDeploy deploy)
        {
            DataEnvelope? envelope = EnvelopeStore.Read(_tr, reference);
            if (envelope is null || !RoomDeployStorage.IsDeploy(envelope))
            {
                return new Dictionary<string, string>();
            }

            RoomDeploy drawn = RoomDeployStorage.Serializer.Unwrap(envelope);
            return drawn.Id == deploy.Id ? DeployRenames.Between(drawn.Elevations, deploy.Elevations) : new Dictionary<string, string>();
        }

        /// <summary>Đổi khóa hình của các mặt cắt vừa đổi tên trong dữ liệu <paramref name="deploy"/> và trên bản vẽ. Gọi MỘT lần mỗi lần vẽ, trước khi dựng hình.</summary>
        private void AdoptRenames(BlockReference reference, RoomDeploy deploy)
        {
            Dictionary<string, string> map = PendingRenames(reference, deploy);
            if (map.Count == 0)
            {
                return;
            }

            DeployRenames.Apply(deploy, map);
            foreach (long handle in deploy.Handles)
            {
                if (_db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && _tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity && IsLoose(entity)
                    && DeployRepresentation.Read(entity) is DeployTag tag && tag.DeployId == deploy.Id && map.ContainsKey(tag.View))
                {
                    RenameTitle(entity, tag, map[tag.View]);
                    RenameTag(entity, tag, map);
                }
            }

            RenameSectionBlocks(deploy, map);
        }

        private void RenameTag(Entity entity, DeployTag tag, IReadOnlyDictionary<string, string> map) =>
            DeployRepresentation.Write((Entity)_tr.GetObject(entity.ObjectId, OpenMode.ForWrite, false, true), tag.WithView(DeployRenames.View(map, tag.View), DeployRenames.Key(map, tag.Key)));

        /// <summary>Tên hình "MẶT CẮT A" người dùng đã dời / đổi cỡ (được giữ, không vẽ lại) mà chữ vẫn của tool → theo tên mới, giữ chỗ. Chữ người dùng tự gõ thì để nguyên.</summary>
        private void RenameTitle(Entity entity, DeployTag tag, string name)
        {
            if (entity is DBText text && tag.Key == tag.View + "/TT" && text.TextString == RoomDeployRules.SectionTitle(tag.View)
                && tag.Fingerprint != DeployRepresentation.Fingerprint(text))
            {
                text = (DBText)_tr.GetObject(text.ObjectId, OpenMode.ForWrite, false, true);
                text.TextString = RoomDeployRules.SectionTitle(name);
                text.AdjustAlignment(_db);
            }
        }

        /// <summary>
        /// Block mặt cắt của bộ (B5): khóa hình, thẻ nét bên trong, vị trí và tên block (DA-MCA-P1-TUONG → DA-MC1-P1-TUONG). Nội dung không đổi → bản người dùng sửa trong block còn
        /// nguyên, không báo lệch.
        /// </summary>
        private void RenameSectionBlocks(RoomDeploy deploy, IReadOnlyDictionary<string, string> map)
        {
            HashSet<string> taken = DeployRenames.Taken(map);
            var names = new List<(BlockTableRecord Record, string Name)>();
            foreach ((ObjectId id, GroupBlockData data) in GroupBlockSpaces.SectionDefinitions(_tr, _db).Where(d => d.Data.DeployId == deploy.Id))
            {
                if (taken.Contains(data.ViewKey))
                {
                    data.ViewKey = string.Empty; // block sót của tên này từ trước: không được nhận nhầm là hình vừa đổi tên (⟳ dọn khi không còn bản chèn)
                    GroupBlockSpaces.Write(_tr, id, data);
                    continue;
                }

                if (!map.TryGetValue(data.ViewKey, out string? to))
                {
                    continue;
                }

                var record = (BlockTableRecord)_tr.GetObject(id, OpenMode.ForWrite);
                foreach (ObjectId item in record)
                {
                    if (!item.IsErased && _tr.GetObject(item, OpenMode.ForRead, false, true) is Entity entity && DeployRepresentation.Read(entity) is DeployTag tag && tag.View == data.ViewKey)
                    {
                        RenameTag(entity, tag, map);
                    }
                }

                if (GroupBlockNames.RenameSection(data.Location, data.ViewKey, to) is string location)
                {
                    if (!data.Editing && GroupBlockNames.RenameCode(record.Name, data.Location, location) is string name)
                    {
                        names.Add((record, name));
                    }

                    data.Location = location;
                }

                data.ViewKey = to;
                GroupBlockSpaces.Write(_tr, id, data);
            }

            foreach ((BlockTableRecord record, string _) in names)
            {
                record.Name = "TPA_DOITEN_" + record.Handle; // qua tên tạm: đổi chỗ A ↔ B thì hai tên đang chiếm của nhau
            }

            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            foreach ((BlockTableRecord record, string name) in names)
            {
                string free = name;
                for (int i = 2; table.Has(free); i++)
                {
                    free = name + "-" + i.ToString(CultureInfo.InvariantCulture);
                }

                record.Name = free;
            }
        }
    }
}
