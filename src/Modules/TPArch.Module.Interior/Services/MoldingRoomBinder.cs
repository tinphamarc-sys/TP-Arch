using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Settings;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Gắn chỉ trần / len đã có trên bản vẽ vào phòng (24/12 — luật Core <see cref="MoldingRooms"/>, AGENTS mục 34): đặt tag SAU khi vẽ chỉ, chép cả phòng, chép chỉ sang phòng khác.
    /// Gọi trong lệnh (transaction ghi).
    /// </summary>
    internal static class MoldingRoomBinder
    {
        /// <summary>
        /// Phòng vừa đặt → gắn chỉ / len đang chờ nằm theo biên của nó, vẽ lại bảng thống kê chỉ. <paramref name="copiedFrom"/> = mã phòng gốc khi tag là bản COPY: chỉ chép theo còn mang
        /// mã phòng gốc cũng về phòng mới. Bản vẽ chưa có chỉ nào → không quét gì. Trả số chỉ vừa gắn.
        /// </summary>
        public static int Adopt(Transaction tr, Database db, ProjectSettings settings, Room room, string? copiedFrom)
        {
            if (!MoldingEntities.Any(tr, db))
            {
                return 0;
            }

            HashSet<string>? rooms = null;
            bool Exists(string id) => (rooms ??= new HashSet<string>(RoomReader.All(tr, db).Select(r => r.Room.Id), StringComparer.Ordinal)).Contains(id);
            int count = 0;
            foreach ((ObjectId id, CeilingMolding molding) in MoldingEntities.Carriers(tr, db))
            {
                bool followsCopy = copiedFrom != null && molding.IsPlan && string.Equals(molding.RoomId, copiedFrom, StringComparison.Ordinal);
                if (!followsCopy && !MoldingRooms.Waits(molding, Exists))
                {
                    continue;
                }

                var carrier = (Polyline)tr.GetObject(id, OpenMode.ForRead);
                if (!MoldingRooms.Follows(MoldingEntities.Points(carrier), carrier.Closed, room.Points))
                {
                    continue;
                }

                MoldingRooms.Attach(molding, room, null);
                MoldingWriter.WriteData(tr, tr.ForWriting(carrier), molding); // chỉ đổi phòng; bản chép còn chờ đồng bộ chỉ nhận lại các nét chép theo
                count++;
            }

            if (count > 0)
            {
                MoldingScheduleRenderer.UpdateAll(tr, db, settings); // cột Phòng
            }

            return count;
        }

        /// <summary>Tên phòng đang gắn theo tag HIỆN TẠI (đổi tên phòng thì bảng nhỏ chỉ / len ghi tên mới); tag đã xóa → tên lúc gắn.</summary>
        public static string RoomLabel(Transaction tr, Database db, CeilingMolding molding)
        {
            Room? room = RoomReader.All(tr, db).Select(r => r.Room).FirstOrDefault(r => string.Equals(r.Id, molding.RoomId, StringComparison.Ordinal));
            return room is null ? MoldingRooms.Caption(molding) : MoldingRooms.Label(room);
        }

        /// <summary>
        /// Chỉ vừa COPY sang chỗ khác: không còn nằm theo phòng đang gắn mà nằm theo phòng khác → về phòng đó (triển khai phòng gốc không kéo theo chỉ của phòng bên). Không phòng nào →
        /// giữ nguyên. <paramref name="rooms"/> = mọi phòng, đọc một lần cho cả lệnh.
        /// </summary>
        public static void Rebind(CeilingMolding molding, Polyline carrier, IReadOnlyList<Room> rooms)
        {
            if (!molding.IsPlan || (!molding.InRoom && !molding.AwaitRoom))
            {
                return;
            }

            List<Vector2> path = MoldingEntities.Points(carrier);
            List<Room> around = rooms.Where(r => MoldingRooms.Follows(path, carrier.Closed, r.Points)).ToList();
            if (around.Count > 0 && !around.Any(r => string.Equals(r.Id, molding.RoomId, StringComparison.Ordinal)))
            {
                MoldingRooms.Attach(molding, around[0], null);
            }
        }
    }
}
