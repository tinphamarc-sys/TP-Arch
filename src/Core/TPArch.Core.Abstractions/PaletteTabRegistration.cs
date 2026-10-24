using System;

namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Khai báo một tab trên thanh icon của palette (ADR-0007). <see cref="CreateView"/> trả về một WPF UIElement
    /// (để kiểu object cho Abstractions không phụ thuộc WPF); Host gọi hàm này đúng một lần, lúc tab được mở lần đầu.
    /// Một module có thể đăng ký nhiều tab (vd. Walls → Tường + Cửa).
    /// </summary>
    public sealed class PaletteTabRegistration
    {
        /// <param name="id">Mã ô trên thanh icon (<see cref="PaletteTabIds"/>), cũng là mã icon.</param>
        /// <param name="title">Tên ngắn: "Tường".</param>
        /// <param name="subtitle">Mô tả một dòng dưới tên ở đầu trang.</param>
        /// <param name="stage">Chặng quy trình.</param>
        /// <param name="order">Thứ tự trong chặng (nhỏ trước).</param>
        public PaletteTabRegistration(string id, string title, string subtitle, PaletteStage stage, int order, Func<object> createView)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("Thiếu mã tab.", nameof(id));
            }

            if (string.IsNullOrWhiteSpace(title))
            {
                throw new ArgumentException("Thiếu tiêu đề tab.", nameof(title));
            }

            Id = id;
            Title = title;
            Subtitle = subtitle ?? string.Empty;
            Stage = stage;
            Order = order;
            CreateView = createView ?? throw new ArgumentNullException(nameof(createView));
        }

        /// <summary>Cách khai báo cũ (trước ADR-0007): tab xếp vào chặng Dựng hình, icon chung.</summary>
        public PaletteTabRegistration(string title, Func<object> createView, int order)
            : this(title?.Trim().ToLowerInvariant() ?? string.Empty, title ?? string.Empty, string.Empty, PaletteStage.Model, order, createView)
        {
        }

        public string Id { get; }

        public string Title { get; }

        public string Subtitle { get; }

        public PaletteStage Stage { get; }

        public int Order { get; }

        public Func<object> CreateView { get; }
    }
}
