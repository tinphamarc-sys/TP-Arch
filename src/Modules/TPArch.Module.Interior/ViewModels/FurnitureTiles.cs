using System;
using System.Globalization;
using TPArch.Core.Interior;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Interior.ViewModels
{
    /// <summary>Một ô đồ trên mini panel (5 ô mẫu / lưới Thư viện): hình thu nhỏ, mã, phím 1–5, ★ hay dùng, số thứ tự đặt lần lượt.</summary>
    public sealed class FurnitureTile : ObservableObject
    {
        private bool _isDragged;
        private bool _dropBefore;
        private bool _dropAfter;

        /// <param name="view">Nhìn món từ đâu: đang vẽ mặt bằng = từ trên, trên mặt cắt / mặt đứng = từ trước.</param>
        public FurnitureTile(FurnitureChoice choice, string key, bool selected, bool favorite, bool canTick, int order, FurnitureView view = FurnitureView.Plan)
        {
            Choice = choice ?? throw new ArgumentNullException(nameof(choice));
            View = view;
            Key = key ?? string.Empty;
            IsSelected = selected;
            IsFavorite = favorite;
            CanTick = canTick;
            Order = order > 0 ? order.ToString(CultureInfo.InvariantCulture) : string.Empty;
        }

        public FurnitureChoice Choice { get; }

        public FurnitureView View { get; }

        public string Label => Choice.Label;

        /// <summary>Mã hình dựng sẵn; rỗng → vẽ theo <see cref="Model"/>.</summary>
        public string Kind => Choice.IsBuiltin ? Choice.Key : string.Empty;

        /// <summary>Hình của file thư viện / block; null = chưa đọc được (ô vẽ khung chung).</summary>
        public FurnitureModel? Model => Choice.Model;

        /// <summary>Đang được kéo để xếp lại.</summary>
        public bool IsDragged { get => _isDragged; internal set => SetProperty(ref _isDragged, value); }

        /// <summary>Thả bây giờ thì món nằm ngay trước / ngay sau ô này.</summary>
        public bool DropBefore { get => _dropBefore; internal set => SetProperty(ref _dropBefore, value); }

        public bool DropAfter { get => _dropAfter; internal set => SetProperty(ref _dropAfter, value); }

        public double ItemWidth => Choice.Width;

        public double ItemDepth => Choice.Depth;

        public double ItemHeight => Choice.Height;

        /// <summary>Phím chọn nhanh khi đang đặt; rỗng = không có.</summary>
        public string Key { get; }

        public bool IsSelected { get; }

        public bool IsFavorite { get; }

        /// <summary>Có ô tích "đặt lần lượt" (lưới Thư viện lúc đặt).</summary>
        public bool CanTick { get; }

        public bool IsTicked => Order.Length > 0;

        /// <summary>Thứ tự trong danh sách đặt lần lượt.</summary>
        public string Order { get; }

        public string Tip => (Choice.Code.Length > 0 ? Choice.Code + " · " : string.Empty) + Choice.Name + (Choice.Width > 0 ? " · " + Choice.SizeText : string.Empty)
            + (Key.Length > 0 ? " · phím " + Key : string.Empty);

        public string StarTip => IsFavorite ? "Bỏ hay dùng" : "Hay dùng";
    }

    /// <summary>Một ô hình ở đầu bảng: món đang dùng nhìn từ trên / từ trước / từ bên. Ô sáng = mặt đang vẽ, bấm ô khác = vẽ mặt đó.</summary>
    public sealed class FurnitureFaceTile
    {
        public FurnitureFaceTile(FurnitureChoice choice, FurnitureView view, bool selected, string key)
        {
            Choice = choice ?? throw new ArgumentNullException(nameof(choice));
            View = view;
            IsSelected = selected;
            Tip = "Vẽ mặt " + Label.ToLowerInvariant() + (string.IsNullOrEmpty(key) ? string.Empty : " · " + key);
        }

        public FurnitureChoice Choice { get; }

        public FurnitureView View { get; }

        public bool IsSelected { get; }

        public string Label => View == FurnitureView.Plan ? "Bằng" : View == FurnitureView.Front ? "Đứng" : "Bên";

        public string Tip { get; }

        public string Kind => Choice.IsBuiltin ? Choice.Key : string.Empty;

        public FurnitureModel? Model => Choice.Model;

        public double ItemWidth => Choice.Width;

        public double ItemDepth => Choice.Depth;

        public double ItemHeight => Choice.Height;
    }

    /// <summary>Một chip chủ đề (loại đồ) của phòng.</summary>
    public sealed class FurnitureTopicChip : ObservableObject
    {
        private bool _isDropTarget;

        public FurnitureTopicChip(string topic, bool selected)
        {
            Topic = topic ?? string.Empty;
            IsSelected = selected;
        }

        /// <summary>Rỗng = tất cả.</summary>
        public string Topic { get; }

        public string Label => Topic.Length == 0 ? "Tất cả" : Topic;

        public bool IsSelected { get; }

        /// <summary>Đang kéo một ô ngang qua: thả = chuyển loại.</summary>
        public bool IsDropTarget { get => _isDropTarget; internal set => SetProperty(ref _isDropTarget, value); }
    }

    /// <summary>Một phòng trong ô chọn phòng, kèm số món.</summary>
    public sealed class FurnitureRoomOption
    {
        public FurnitureRoomOption(string name, int count)
        {
            Name = name ?? string.Empty;
            Count = count.ToString(CultureInfo.InvariantCulture);
        }

        public string Name { get; }

        public string Count { get; }

        public override string ToString() => Name;
    }

    /// <summary>Một phòng để thả ô vào (hàng này chỉ hiện trong lúc kéo).</summary>
    public sealed class FurnitureRoomDrop : ObservableObject
    {
        private bool _isDropTarget;

        public FurnitureRoomDrop(string name)
        {
            Name = name ?? string.Empty;
        }

        public string Name { get; }

        public bool IsDropTarget { get => _isDropTarget; internal set => SetProperty(ref _isDropTarget, value); }
    }

    /// <summary>Một món trong dải "đặt lần lượt".</summary>
    public sealed class FurnitureStepChip
    {
        public FurnitureStepChip(int index, string label, bool current, bool done)
        {
            Index = index;
            Label = label ?? string.Empty;
            IsCurrent = current;
            IsDone = done;
        }

        public int Index { get; }

        public string Label { get; }

        public bool IsCurrent { get; }

        public bool IsDone { get; }
    }
}
