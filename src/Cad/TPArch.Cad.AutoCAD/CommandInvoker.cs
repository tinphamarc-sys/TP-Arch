using System;
using Autodesk.AutoCAD.ApplicationServices;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Gọi lệnh TP-Arch từ palette / ribbon. Đây là cách DUY NHẤT để nút giao diện làm thay đổi bản vẽ:
    /// lệnh chạy trong command context nên có UNDO đúng nhóm, nhập điểm được, Enter để lặp lại.
    /// </summary>
    public static class CommandInvoker
    {
        /// <param name="commandName">Tên lệnh toàn cục, vd. "TPA_WALL_DRAW".</param>
        public static void Send(string commandName)
        {
            if (string.IsNullOrWhiteSpace(commandName))
            {
                throw new ArgumentException("Thiếu tên lệnh.", nameof(commandName));
            }

            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return;
            }

            // Nếu đang có lệnh khác chạy: gửi 2 lần ESC để hủy trước, tránh chữ bị nạp làm input cho lệnh đó.
            bool commandActive = Convert.ToInt32(AcApp.GetSystemVariable("CMDACTIVE")) != 0;
            string prefix = commandActive ? "\x03\x03" : string.Empty;

            // "_" = dùng tên lệnh gốc (không bị dịch theo ngôn ngữ AutoCAD); dấu cách cuối = Enter.
            doc.SendStringToExecute(prefix + "_" + commandName.Trim() + " ", true, false, false);

            // Palette giữ tiêu điểm (PaletteSet.KeepFocus — để ô nhập không mất chữ) → sau khi bấm nút, phím / chuột vẫn bám palette, lần bấm đầu vào bản vẽ chỉ để lấy lại
            // tiêu điểm ("chuột khựng, không vẽ được" — người dùng báo 11/11). Trả tiêu điểm về vùng vẽ ngay để lệnh vẽ / đặt nhận chuột luôn.
            try
            {
                doc.Window.Focus();
            }
            catch (System.Exception)
            {
                // Không có cửa sổ bản vẽ (đang đóng) — bỏ qua.
            }
        }
    }
}
