using System;
using Autodesk.AutoCAD.ApplicationServices;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Mở bảng lớn từ mini panel GIỮA LÚC VẼ rồi vẽ tiếp (V3 06/12, spec docs/specs/ui/free-drawing.md mục 3: "mini panel lúc VẼ và lúc CHỌN cùng bố cục"):
    /// bấm ⚙ Kiểu trên panel vẽ tường → lệnh vẽ dừng (CommandInvoker hủy lệnh đang chạy — lệnh vẽ thấy <see cref="IsPending"/> thì tạo phần đã vẽ thay vì bỏ),
    /// bảng kiểu mở; đóng bảng → lệnh vẽ tự chạy lại với kiểu đang chọn. Chỉ một yêu cầu chờ, gắn với bản vẽ gửi; lệnh bảng gọi <see cref="Run"/> trong <c>finally</c>
    /// (OK / Hủy / lỗi đều vẽ tiếp). Yêu cầu không được dùng (bảng không mở, đổi bản vẽ) thì hết hạn — không bao giờ tự chạy lệnh vẽ khi người dùng tự gõ lệnh bảng sau đó.
    /// </summary>
    public static class CommandResume
    {
        private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);
        private static string _after = string.Empty;
        private static string _resume = string.Empty;
        private static Document? _doc;
        private static DateTime _at;

        /// <summary>Gửi lệnh bảng <paramref name="command"/>; khi nó xong thì chạy lại <paramref name="resume"/> (rỗng = không chạy lại gì).</summary>
        public static void Send(string command, string resume)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            _after = command ?? string.Empty;
            _resume = doc is null ? string.Empty : resume ?? string.Empty;
            _doc = doc;
            _at = DateTime.UtcNow;
            CommandInvoker.Send(command!);
        }

        /// <summary>Lệnh <paramref name="resume"/> đang bị dừng để mở bảng (sẽ chạy lại) — lệnh vẽ dùng để giữ phần đã vẽ khi bị hủy.</summary>
        public static bool IsPending(string resume) =>
            _resume.Length > 0 && string.Equals(_resume, resume, StringComparison.OrdinalIgnoreCase) && Fresh();

        /// <summary>Lệnh bảng <paramref name="command"/> vừa xong: có lệnh vẽ chờ → gửi lại (chạy sau khi lệnh hiện tại kết thúc).</summary>
        public static void Run(string command)
        {
            if (_resume.Length == 0 || !string.Equals(_after, command, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string resume = _resume;
            bool fresh = Fresh();
            _after = string.Empty;
            _resume = string.Empty;
            _doc = null;
            if (!fresh)
            {
                return;
            }

            try
            {
                CommandInvoker.Send(resume);
            }
            catch (Exception)
            {
                // Không có bản vẽ đang mở: thôi vẽ tiếp.
            }
        }

        private static bool Fresh() =>
            _doc != null && ReferenceEquals(_doc, AcApp.DocumentManager.MdiActiveDocument) && DateTime.UtcNow - _at < Lifetime;
    }
}
