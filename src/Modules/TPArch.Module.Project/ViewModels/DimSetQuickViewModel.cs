using System;
using System.Windows.Input;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Bộ dim của dim đang chọn (bộ theo dõi đọc ra) → nạp mini panel.</summary>
    public sealed class DimSetInfo
    {
        public string RegionId { get; set; } = string.Empty;

        /// <summary>Các phía có dim: chữ trong "BTLR".</summary>
        public string Sides { get; set; } = DimSides.All;

        /// <summary>true = bộ đang đứng yên (đặt Riêng ở bản trước 23/12, hoặc hình bị biến đổi không khớp) — Cập nhật thì theo lại.</summary>
        public bool Own { get; set; }

        /// <summary>Số dim của bộ còn trên bản vẽ.</summary>
        public int Count { get; set; }

        /// <summary>Số dim người dùng đã sửa tay (tool giữ nguyên).</summary>
        public int Hand { get; set; }
    }

    /// <summary>Một thay đổi trên mini panel Bộ dim → lệnh <c>TPA_DIM_SET_EDIT</c>.</summary>
    public sealed class DimSetPatch
    {
        public const string Update = "update";

        public const string Reset = "reset";

        public const string Delete = "delete";

        /// <summary>Bên host điền: mã bộ dim.</summary>
        public string RegionId { get; set; } = string.Empty;

        /// <summary>Bật / tắt một phía (B / T / L / R); null = không đổi.</summary>
        public char? Side { get; set; }

        /// <summary><see cref="Update"/> (cập nhật, giữ sửa tay) / <see cref="Reset"/> (về gốc, bỏ sửa tay) / <see cref="Delete"/> (xóa bộ dim); null = không.</summary>
        public string? Action { get; set; }
    }

    /// <summary>
    /// Mini panel Bộ dim (V8a, spec docs/specs/project/annotate-free.md mục 1): 4 phía · Cập nhật · Gốc · Xóa; dim luôn tự theo tường, cửa (23/12 — bỏ nút gạt). Không gọi AutoCAD — đổi ô = sự kiện
    /// <see cref="Changed"/> (host gửi lệnh).
    /// </summary>
    public sealed class DimSetQuickViewModel : ObservableObject
    {
        private bool _loading;
        private string _sides = DimSides.All;
        private string _summary = string.Empty;

        public DimSetQuickViewModel()
        {
            UpdateCommand = new RelayCommand(() => Raise(new DimSetPatch { Action = DimSetPatch.Update }));
            ResetCommand = new RelayCommand(() => Raise(new DimSetPatch { Action = DimSetPatch.Reset }));
            DeleteCommand = new RelayCommand(() => Raise(new DimSetPatch { Action = DimSetPatch.Delete }));
        }

        public event EventHandler<DimSetPatch>? Changed;

        public ICommand UpdateCommand { get; }

        public ICommand ResetCommand { get; }

        public ICommand DeleteCommand { get; }

        public bool Bottom
        {
            get => Has('B');
            set => Toggle('B', value);
        }

        public bool Top
        {
            get => Has('T');
            set => Toggle('T', value);
        }

        public bool Left
        {
            get => Has('L');
            set => Toggle('L', value);
        }

        public bool Right
        {
            get => Has('R');
            set => Toggle('R', value);
        }

        /// <summary>Tóm tắt mờ: "24 dim · 3 sửa tay".</summary>
        public string Summary
        {
            get => _summary;
            private set => SetProperty(ref _summary, value);
        }

        public void Load(DimSetInfo info)
        {
            if (info is null)
            {
                throw new ArgumentNullException(nameof(info));
            }

            _loading = true;
            try
            {
                _sides = DimRegionRules.NormalizeSides(info.Sides);
                Summary = DimRegionRules.Describe(info.Count, info.Hand);
                OnPropertyChanged(nameof(Bottom));
                OnPropertyChanged(nameof(Top));
                OnPropertyChanged(nameof(Left));
                OnPropertyChanged(nameof(Right));
            }
            finally
            {
                _loading = false;
            }
        }

        private bool Has(char side) => _sides.IndexOf(side) >= 0;

        private void Toggle(char side, bool value)
        {
            if (_loading || Has(side) == value)
            {
                return;
            }

            string next = DimRegionRules.ToggleSide(_sides, side);
            if (string.Equals(next, _sides, StringComparison.Ordinal))
            {
                OnPropertyChanged(SideName(side)); // phía cuối cùng không tắt được — ô đánh dấu lại
                return;
            }

            _sides = next;
            OnPropertyChanged(SideName(side));
            Raise(new DimSetPatch { Side = side });
        }

        private void Raise(DimSetPatch patch)
        {
            if (!_loading)
            {
                Changed?.Invoke(this, patch);
            }
        }

        private static string SideName(char side) => side switch
        {
            'B' => nameof(Bottom),
            'T' => nameof(Top),
            'L' => nameof(Left),
            _ => nameof(Right),
        };
    }
}
