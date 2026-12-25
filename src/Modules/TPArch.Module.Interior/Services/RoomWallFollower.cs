using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Phòng đi theo tường: biên, diện tích. Một chỗ dùng chung cho nút ⟳ (mọi phòng) và lúc tường vừa đổi — khi đó chỉ xét phòng cạnh chỗ đổi, chỉ viết lại phòng thật sự khác (AGENTS mục 33; sổ
    /// <see cref="WallFaceChanges"/> do module Tường ghi). Luật: Core <see cref="RoomRegions.Follow"/>.
    /// </summary>
    internal sealed class RoomWallFollower
    {
        private readonly RoomSurroundings _around;
        private readonly WallFaceChanges _changes;
        private readonly List<(string Id, string Level, Vector2 Seed)> _seeds;

        public RoomWallFollower(Transaction tr, Database db, RoomSurroundings around)
        {
            _around = around;
            _changes = Notes(db);
            Rooms = RoomReader.All(tr, db);
            _seeds = Rooms.Where(r => !r.Room.FixedBoundary).Select(r => (r.Room.Id, r.Room.LevelId, RoomRules.Seed(r.Room))).ToList();
        }

        /// <summary>Phòng trong không gian đang vẽ.</summary>
        public List<RoomItem> Rooms { get; }

        /// <summary>Sổ mặt tường vừa đổi của bản vẽ.</summary>
        public static WallFaceChanges Notes(Database db) => EditSync.Session<WallFaceChanges>(db);

        /// <summary>Đưa phòng về đúng tường hiện tại (sửa thẳng <paramref name="room"/>, chưa ghi ra bản vẽ). Phòng theo nét CAD / polyline: tường tool không đổi biên của nó.</summary>
        public RoomFollow Follow(Room room)
        {
            if (room.FixedBoundary)
            {
                return RoomFollow.Same;
            }

            List<Vector2> others = _seeds.Where(s => s.Id != room.Id && s.Level == room.LevelId).Select(s => s.Seed).ToList();
            return _around.Walls(room.LevelId).Follow(room, others, _changes.Freed(room), () => _around.Lines(room.Points));
        }

        /// <summary>
        /// Có phòng nào phải viết lại vì tường đổi không — chỉ đọc, hỏi lúc rảnh. Không có → xóa sổ luôn; phòng vừa hở (không có gì để viết) thì báo ngay tại đây, không gửi lệnh: lệnh rỗng là một
        /// bước Ctrl+Z thừa (AGENTS mục 20).
        /// </summary>
        public static bool Needed(Transaction tr, Database db)
        {
            bool needed = false;
            try
            {
                List<(RoomItem Item, RoomFollow Result)> touched = new RoomWallFollower(tr, db, new RoomSurroundings(tr, db)).Touched(tr).ToList();
                needed = touched.Any(r => Writes(r.Result));
                if (!needed && Opened(db, touched) is string message && AcApp.DocumentManager.MdiActiveDocument is Document doc && doc.Database == db)
                {
                    TPArch.UI.Feedback.Toasts.Warning(message, "refresh");
                    doc.Editor.WriteMessage("\nTP-Arch: " + message + ".");
                    doc.Editor.PostCommandPrompt();
                }

                return needed;
            }
            finally
            {
                if (!needed)
                {
                    Notes(db).Clear(); // kể cả khi lỗi: không hỏi lại mãi
                }
            }
        }

        /// <summary>Viết lại những phòng tường vừa làm đổi rồi xóa sổ. Trả true = có phòng đổi (bảng thống kê phải theo).</summary>
        public static bool Run(Transaction tr, Database db, RoomRenderer renderer, RoomSurroundings around, List<string> messages)
        {
            List<(RoomItem Item, RoomFollow Result)> touched = new RoomWallFollower(tr, db, around).Touched(tr).ToList();
            foreach ((RoomItem item, RoomFollow _) in touched.Where(r => Writes(r.Result)))
            {
                renderer.Update((BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Room);
            }

            if (Opened(db, touched) is string message)
            {
                messages.Add(message);
            }

            Notes(db).Clear();
            return touched.Any(r => r.Result == RoomFollow.Changed);
        }

        private static bool Writes(RoomFollow result) => result == RoomFollow.Changed || result == RoomFollow.Held;

        /// <summary>Câu báo những phòng VỪA hở (đã báo rồi mà vẫn hở thì thôi); phòng kín lại thì quên đi để lần hở sau báo tiếp.</summary>
        private static string? Opened(Database db, IEnumerable<(RoomItem Item, RoomFollow Result)> touched)
        {
            HashSet<string> known = EditSync.Session<OpenRooms>(db).Ids;
            var opened = new List<string>();
            foreach ((RoomItem item, RoomFollow result) in touched)
            {
                if (result != RoomFollow.Open)
                {
                    known.Remove(item.Room.Id);
                }
                else if (known.Add(item.Room.Id))
                {
                    opened.Add(Label(item.Room));
                }
            }

            return opened.Count == 0 ? null : $"{opened.Count} phòng không còn kín, giữ diện tích cũ: {string.Join(", ", opened.Take(8))}";
        }

        public static string Label(Room room) => (room.Number + " " + room.Name).Trim();

        private IEnumerable<(RoomItem Item, RoomFollow Result)> Touched(Transaction tr)
        {
            foreach (RoomItem item in Rooms)
            {
                if ((_changes.Touches(item.Room) || _changes.Freed(item.Room)) && !ToolBlocks.HasPendingEdits(tr, (BlockReference)tr.GetObject(item.Id, OpenMode.ForRead)))
                {
                    yield return (item, Follow(item.Room));
                }
            }
        }

        /// <summary>Phòng đang hở đã báo trong phiên này: sửa tường tiếp mà nó vẫn hở thì không báo lại.</summary>
        private sealed class OpenRooms
        {
            public HashSet<string> Ids { get; } = new HashSet<string>(StringComparer.Ordinal);
        }
    }
}
