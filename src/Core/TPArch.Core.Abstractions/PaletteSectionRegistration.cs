using System;

namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Khối của module góp vào một tab GHÉP (Vẽ / Bản vẽ / Ghi chú / Thống kê — V2, spec docs/specs/ui/icon-tabs.md): phần có trạng thái mà một hàng nút lệnh không
    /// chở được (danh sách mẫu, kịch bản, ký hiệu…). Host xếp khối xen với hàng nút theo <see cref="Order"/> (cùng thang với <c>CommandGroup.Order</c>), vẽ tên khối
    /// + nút ▾ thu gọn (nhớ trên máy). <see cref="CreateView"/> trả về WPF UIElement KHÔNG có ScrollViewer / tiêu đề riêng — gọi một lần khi tạo palette.
    /// </summary>
    public sealed class PaletteSectionRegistration
    {
        public PaletteSectionRegistration(string tabId, string id, string title, int order, Func<object> createView, bool startOpen = true, bool isRow = false)
        {
            if (string.IsNullOrWhiteSpace(tabId))
            {
                throw new ArgumentException("Thiếu mã tab.", nameof(tabId));
            }

            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("Thiếu mã khối.", nameof(id));
            }

            TabId = tabId;
            Id = id;
            Title = title ?? string.Empty;
            Order = order;
            CreateView = createView ?? throw new ArgumentNullException(nameof(createView));
            StartOpen = startOpen;
            IsRow = isRow;
        }

        public string TabId { get; }

        /// <summary>Mã khối (nhớ đóng / mở: <c>palette.group.&lt;Id&gt;.open</c>).</summary>
        public string Id { get; }

        public string Title { get; }

        public int Order { get; }

        public Func<object> CreateView { get; }

        public bool StartOpen { get; }

        /// <summary>Khối chỉ có nút: tên khối nằm ở cột trái, ngang hàng với nút, như nhóm nút lệnh.</summary>
        public bool IsRow { get; }
    }

    /// <summary>
    /// Trạng thái một nút lệnh trên tab ghép do module báo (V2): <see cref="IsEnabled"/> sai → nút mờ, không bấm được (vd. "Cập nhật trần" khi không có nét trần chờ);
    /// <see cref="Note"/> nối vào chú thích rê chuột (vd. "3 cửa chờ ghi"); <see cref="IsActive"/> đúng → icon màu nhấn (vd. đang ở chế độ vẽ khe rèm; không khai thì
    /// nút bật = màu nhấn, hợp với nút "có việc chờ"). Host gọi lại khi <see cref="Subscribe"/> báo đổi (luồng giao diện).
    /// </summary>
    public sealed class PaletteCommandState
    {
        public PaletteCommandState(string command, Func<bool> isEnabled, Action<EventHandler> subscribe, Func<string>? note = null, Func<bool>? isActive = null)
        {
            Command = command ?? throw new ArgumentNullException(nameof(command));
            IsEnabled = isEnabled ?? throw new ArgumentNullException(nameof(isEnabled));
            Subscribe = subscribe ?? throw new ArgumentNullException(nameof(subscribe));
            Note = note;
            IsActive = isActive;
        }

        public string Command { get; }

        public Func<bool> IsEnabled { get; }

        public Action<EventHandler> Subscribe { get; }

        public Func<string>? Note { get; }

        public Func<bool>? IsActive { get; }
    }
}
