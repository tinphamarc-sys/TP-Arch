using System.Collections.Generic;

namespace TPArch.Standards
{
    /// <summary>
    /// Danh sách bộ tiêu chuẩn trong thư mục TP Arch cho nút Bộ chuẩn trên tab Tiêu chuẩn (spec settings/tp-arch-folder.md câu 6). Chỉ thao tác file (đổi tên, xóa);
    /// dùng bộ / lưu bộ mới đi qua lệnh (đặt tên chờ rồi gửi TPA_SETTINGS_LOAD / _SAVE).
    /// </summary>
    public interface IStandardsSets
    {
        /// <summary>Tên bộ đang dùng; null = chưa có bộ nào (tiêu chuẩn gốc).</summary>
        string? ActiveName { get; }

        /// <summary>Lỗi đọc bộ đang dùng (file hỏng…); rỗng = không lỗi.</summary>
        string ReadError { get; }

        /// <summary>Tên bộ chờ lệnh TPA_SETTINGS_LOAD.</summary>
        string? PendingLoad { get; set; }

        /// <summary>Tên bộ mới chờ lệnh TPA_SETTINGS_SAVE (null = ghi đè bộ đang dùng).</summary>
        string? PendingSaveAs { get; set; }

        /// <summary>Lệnh TPA_SETTINGS_SAVE vừa ghi xong thì áp luôn bộ đó lên bản vẽ (hộp hỏi "Lưu và áp" của nút Áp chuẩn).</summary>
        bool ApplyAfterSave { get; set; }

        /// <summary>Lần báo Changed đang chạy là do chuyển bản vẽ (tiêu chuẩn không đổi) — tab giữ bản nháp đang sửa.</summary>
        bool DocumentSwitch { get; }

        IReadOnlyList<string> SetNames();

        /// <summary>Đổi tên; tên trống / trùng → ArgumentException (lời báo tiếng Việt). Trả về tên mới.</summary>
        string Rename(string oldName, string newName);

        /// <summary>Xóa vào Thùng rác; bộ đang dùng → InvalidOperationException.</summary>
        void Delete(string name);
    }
}
