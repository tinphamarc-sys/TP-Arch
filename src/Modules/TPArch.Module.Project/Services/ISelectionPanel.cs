using Autodesk.AutoCAD.ApplicationServices;

namespace TPArch.Module.Project.Services
{
    /// <summary>Mini panel mở theo lựa chọn; <see cref="DimRegionWatcher"/> gọi lúc AutoCAD rảnh (AGENTS mục 20, 32).</summary>
    internal interface ISelectionPanel
    {
        /// <summary>Panel đang hiện cho đối tượng đang chọn.</summary>
        bool IsEditing { get; }

        Document? Owner { get; }

        /// <summary>Lệnh sửa của chính panel: chạy xong tự nạp lại panel nên bộ theo dõi không nạp thêm lần nữa.</summary>
        string EditCommand { get; }

        /// <summary>Lệnh vẽ xong để món vừa vẽ ở trạng thái chọn: bảng mở ngay (AutoCAD không báo "lựa chọn đổi" khi chính lệnh chọn giúp).</summary>
        bool OpensAfter(string command);

        /// <summary>Lựa chọn vừa đổi: hiện, nạp lại hoặc ẩn. Chỉ đọc.</summary>
        void Evaluate(Document doc);

        void Hide();
    }
}
