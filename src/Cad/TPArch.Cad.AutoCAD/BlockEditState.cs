using System;
using System.Globalization;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Đang sửa block tại chỗ (REFEDIT) hoặc trong Block Editor (BEDIT)? Lúc đó AutoCAD đưa MỌI đối tượng mới tạo vào block đang sửa → lệnh tool tự vẽ lại (đồng bộ bộ triển
    /// khai, ⟳…) sẽ nhét nét chú thích vào block (thấy 16/11: block tường chứa 566 nét triển khai + bản chèn block nhóm lồng nhau). Tool hoãn việc tự chạy tới khi đóng.
    /// </summary>
    public static class BlockEditState
    {
        /// <summary>Lời nhắc chung khi lệnh tool từ chối chạy lúc đang sửa block.</summary>
        public const string Message = "đang sửa block (REFEDIT / BEDIT) — đóng xong (REFCLOSE / BCLOSE) rồi chạy lại";

        public static bool IsEditing()
        {
            try
            {
                string refEdit = Convert.ToString(AcApp.GetSystemVariable("REFEDITNAME"), CultureInfo.InvariantCulture) ?? string.Empty;
                if (refEdit.Trim().Length > 0)
                {
                    return true;
                }

                object? editor = AcApp.GetSystemVariable("BLOCKEDITOR");
                return editor != null && Convert.ToInt32(editor, CultureInfo.InvariantCulture) != 0;
            }
            catch (System.Exception)
            {
                return false; // biến không có (bản AutoCAD khác) → coi như không sửa
            }
        }
    }
}
