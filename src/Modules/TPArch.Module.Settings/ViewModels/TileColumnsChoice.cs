using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Palette;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Settings.ViewModels
{
    /// <summary>
    /// Bảng nhỏ "Số ô một hàng" (người dùng chốt 18/12): bấm số lượng layer / vật liệu trên đầu khối → 2 · 3 · 4 · 5 ô, ô đang dùng tô cam; bấm một ô = đổi ngay, menu tự đóng
    /// (<c>MenuWindow</c> đóng khi bấm nút). Dựng mới mỗi lần mở — không cần báo đổi.
    /// </summary>
    public sealed class TileColumnsChoice
    {
        public TileColumnsChoice(int current, Action<int> apply)
        {
            if (apply is null)
            {
                throw new ArgumentNullException(nameof(apply));
            }

            Options = TileColumns.Options.Select(n => new TileColumnsOption(n, n == current, new RelayCommand(() => apply(n)))).ToList();
        }

        public IReadOnlyList<TileColumnsOption> Options { get; }
    }

    /// <summary>Một lựa chọn trong bảng: số ô, có đang dùng không, lệnh áp. <see cref="Bars"/> = các vạch của hình nhỏ (mỗi vạch một ô).</summary>
    public sealed class TileColumnsOption
    {
        public TileColumnsOption(int count, bool isCurrent, ICommand apply)
        {
            Count = count;
            IsCurrent = isCurrent;
            Apply = apply;
            Bars = Enumerable.Range(0, count).ToList();
        }

        public int Count { get; }

        public bool IsCurrent { get; }

        public ICommand Apply { get; }

        public IReadOnlyList<int> Bars { get; }

        public string Tip => Count + " ô một hàng";
    }
}
