using System.Globalization;
using TPArch.Core.Sheets;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Sheets.ViewModels
{
    /// <summary>Một dòng trên tab Xuất bản: số hiệu, tên, khổ · tỷ lệ.</summary>
    public sealed class SheetRowViewModel : ObservableObject
    {
        private bool _isCurrent;

        internal SheetRowViewModel(long handle, SheetFrame frame)
        {
            Handle = handle;
            Number = frame.Number;
            Name = string.IsNullOrWhiteSpace(frame.Name) ? "(chưa đặt tên)" : frame.Name;
            Group = frame.Group;
            Detail = string.Format(CultureInfo.InvariantCulture, "{0} {1} · 1:{2:0.##}", frame.Paper, frame.Landscape ? "ngang" : "dọc", frame.Scale);
        }

        public long Handle { get; }

        public string Number { get; }

        public string Name { get; }

        public string Group { get; }

        public string Detail { get; }

        /// <summary>Khung đang xem (vừa zoom tới) — tô nhấn.</summary>
        public bool IsCurrent
        {
            get => _isCurrent;
            set => SetProperty(ref _isCurrent, value);
        }
    }
}
