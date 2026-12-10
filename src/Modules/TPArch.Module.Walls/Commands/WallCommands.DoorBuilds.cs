using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    public sealed partial class WallCommands
    {
        /// <summary>
        /// Ô ▸ Cấu tạo của panel cửa (10/12, người dùng chốt "theo mã cửa"): ghi cấu tạo cho MÃ của cửa đang chọn vào bản ghi cấu tạo của bản vẽ — không vẽ lại tường; bảng
        /// thống kê cửa tự vẽ lại hàng CẤU TẠO (bộ theo dõi của module Dự án coi bản ghi này là dữ liệu bảng). Cùng lệnh sửa nhanh = một bước UNDO.
        /// </summary>
        private static void WriteConstruction(Database db, Editor ed, WallOpening opening, string text)
        {
            string code = (DoorTypeRules.Find(WallsRuntime.DoorTypes?.Types, opening.TypeId)?.Code ?? opening.Name ?? string.Empty).Trim();
            if (code.Length == 0)
            {
                ed.WriteMessage("\nTP-Arch: cửa chưa có mã — chọn kiểu cửa trước, cấu tạo ghi theo mã.");
                TPArch.UI.Feedback.Toasts.Warning("Cửa chưa có mã — chọn kiểu trước", "door.build");
                return;
            }

            if (db.Run(tr => DoorBuildStore.Set(tr, db, code, text)))
            {
                TPArch.UI.Feedback.Toasts.Success(text.Trim().Length > 0 ? $"Cấu tạo {code}: đã ghi" : $"Cấu tạo {code}: đã bỏ", "door.build");
            }
        }
    }
}
