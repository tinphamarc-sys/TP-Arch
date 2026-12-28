using System.Collections.Generic;
using TPArch.Core.Walls;

namespace TPArch.UI.Shell
{
    /// <summary>
    /// Kiểu cửa và bộ số hốc của bản vẽ đang mở cho module khác (cửa, hốc trên mặt cắt / mặt đứng — spec docs/specs/ui/draw-any-view.md mục 9): cùng danh sách, cùng kiểu đang dùng, cùng hình với tab.
    /// Module Tường đăng ký.
    /// </summary>
    public interface IOpeningCatalog
    {
        IReadOnlyList<DoorType> Types { get; }

        /// <summary>Kiểu đang chọn để đặt — đổi ở đây là mặt bằng cũng dùng kiểu đó.</summary>
        string CurrentId { get; set; }

        /// <summary>Số đo hốc của lần đặt gần nhất: mặt bằng và mặt cắt dùng chung một bộ, nhớ trên máy.</summary>
        WallNiche Niche { get; set; }

        /// <summary>Ô hình các kiểu hay dùng cho bảng nhỏ (<see cref="QuickStrip"/>); <paramref name="selectedId"/> luôn có mặt.</summary>
        IReadOnlyList<QuickStripItem> Strip(string selectedId);

        /// <summary>Vừa đặt một cửa kiểu này → kiểu lên đầu danh sách hay dùng.</summary>
        void Used(string typeId);

        /// <summary>Mở bảng kiểu cửa ở kiểu <paramref name="selectId"/>; đóng bảng thì chạy lại lệnh <paramref name="resume"/> (rỗng = không).</summary>
        void OpenTable(string selectId, string resume);
    }
}
