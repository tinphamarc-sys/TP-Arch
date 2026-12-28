using System.Collections.Generic;
using TPArch.Core.Walls;

namespace TPArch.UI.Shell
{
    /// <summary>Kiểu tường của bản vẽ đang mở cho module khác (vẽ tường trên mặt cắt — spec docs/specs/ui/draw-any-view.md): cùng danh sách, cùng kiểu đang dùng, cùng hình với tab. Module Tường đăng ký.</summary>
    public interface IWallTypeCatalog
    {
        IReadOnlyList<WallType> Types { get; }

        /// <summary>Kiểu đang chọn để vẽ — đổi ở đây là mặt bằng cũng dùng kiểu đó.</summary>
        string CurrentId { get; set; }

        /// <summary>Ô hình các kiểu hay dùng cho bảng nhỏ (<see cref="QuickStrip"/>).</summary>
        IReadOnlyList<QuickStripItem> Strip();

        /// <summary>Mở bảng kiểu tường ở kiểu <paramref name="selectId"/>; đóng bảng thì chạy lại lệnh <paramref name="resume"/> (rỗng = không).</summary>
        void OpenTable(string selectId, string resume);
    }
}
