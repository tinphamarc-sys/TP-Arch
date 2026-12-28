using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Input;
using TPArch.Core.Interior;
using TPArch.Module.Interior.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Interior.ViewModels
{
    /// <summary>
    /// Nội dung mini panel phòng (R4a): tên, hoàn thiện sàn / tường / trần (ô gõ hoặc chọn); khi SỬA thêm số phòng, hạ cos, cao trần, xóa.
    /// Ô chữ áp khi rời ô (chọn trong danh sách / Enter). Mỗi thay đổi → <see cref="Changed"/>.
    /// </summary>
    public sealed class RoomQuickViewModel : ObservableObject
    {
        private bool _loading;
        private bool _isEdit;
        private string _name = string.Empty;
        private string _number = string.Empty;
        private string _floor = string.Empty;
        private string _wall = string.Empty;
        private string _ceiling = string.Empty;
        private string _offset = "0";
        private string _ceilingHeight = string.Empty;
        private string _info = string.Empty;
        private bool _showName = true;
        private bool _showArea = true;
        private bool _showLevel = true;
        private string _cos = string.Empty;

        public RoomQuickViewModel()
        {
            DeleteCommand = new RelayCommand(() => Raise(new RoomQuickPatch { Delete = true }), () => _isEdit);
            UpdateCommand = new RelayCommand(() => UpdateRequested?.Invoke(this, EventArgs.Empty), () => _isEdit);
            ToggleNameCommand = new RelayCommand(() =>
            {
                _showName = !_showName; // đổi ngay (bấm liên tiếp trước khi lệnh chạy vẫn đúng)
                OnPropertyChanged(nameof(ShowName));
                OnPropertyChanged(nameof(ShowNameTip));
                Raise(new RoomQuickPatch { HideName = !_showName });
            });
            ToggleLevelCommand = new RelayCommand(() =>
            {
                _showLevel = !_showLevel;
                OnPropertyChanged(nameof(ShowLevel));
                OnPropertyChanged(nameof(ShowLevelTip));
                Raise(new RoomQuickPatch { HideLevel = !_showLevel });
            });
            ToggleAreaCommand = new RelayCommand(() =>
            {
                _showArea = !_showArea;
                OnPropertyChanged(nameof(ShowArea));
                OnPropertyChanged(nameof(ShowAreaTip));
                Raise(new RoomQuickPatch { HideArea = !_showArea });
            });
        }

        public event EventHandler<RoomQuickPatch>? Changed;

        /// <summary>Nút ⟳ "Cập nhật theo tường" (mọi phòng — lệnh TPA_ROOM_UPDATE; trước là nút trên tab, V3 06/12).</summary>
        public event EventHandler? UpdateRequested;

        public System.Windows.Input.ICommand UpdateCommand { get; }

        public IReadOnlyList<string> Names => RoomRules.Names;

        public IReadOnlyList<string> FloorFinishes => RoomRules.FloorFinishes;

        public IReadOnlyList<string> WallFinishes => RoomRules.WallFinishes;

        public IReadOnlyList<string> CeilingFinishes => RoomRules.CeilingFinishes;

        public bool IsEdit
        {
            get => _isEdit;
            private set
            {
                if (SetProperty(ref _isEdit, value))
                {
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public string Info
        {
            get => _info;
            private set => SetProperty(ref _info, value);
        }

        public string RoomName
        {
            get => _name;
            set
            {
                string v = value ?? string.Empty;
                if (SetProperty(ref _name, v) && !_loading && v.Trim().Length > 0)
                {
                    Raise(new RoomQuickPatch { Name = v });
                }
            }
        }

        public string Number
        {
            get => _number;
            set
            {
                if (SetProperty(ref _number, value ?? string.Empty) && !_loading)
                {
                    Raise(new RoomQuickPatch { Number = _number });
                }
            }
        }

        public string FloorFinish
        {
            get => _floor;
            set
            {
                if (SetProperty(ref _floor, value ?? string.Empty) && !_loading)
                {
                    Raise(new RoomQuickPatch { FloorFinish = _floor });
                }
            }
        }

        public string WallFinish
        {
            get => _wall;
            set
            {
                if (SetProperty(ref _wall, value ?? string.Empty) && !_loading)
                {
                    Raise(new RoomQuickPatch { WallFinish = _wall });
                }
            }
        }

        public string CeilingFinish
        {
            get => _ceiling;
            set
            {
                if (SetProperty(ref _ceiling, value ?? string.Empty) && !_loading)
                {
                    Raise(new RoomQuickPatch { CeilingFinish = _ceiling });
                }
            }
        }

        /// <summary>Hạ / nâng cos sàn (mm).</summary>
        public string FloorOffset
        {
            get => _offset;
            set
            {
                if (SetProperty(ref _offset, value ?? string.Empty) && !_loading && TryParse(_offset, out double v))
                {
                    Raise(new RoomQuickPatch { FloorOffset = v });
                }
            }
        }

        /// <summary>Cao trần (mm).</summary>
        public string CeilingHeight
        {
            get => _ceilingHeight;
            set
            {
                if (SetProperty(ref _ceilingHeight, value ?? string.Empty) && !_loading && TryParse(_ceilingHeight, out double v) && v > 0)
                {
                    Raise(new RoomQuickPatch { CeilingHeight = v });
                }
            }
        }

        public ICommand DeleteCommand { get; }

        /// <summary>Nút mắt: ẩn / hiện dòng tên / diện tích trên tag (mọi hình của phòng).</summary>
        public ICommand ToggleNameCommand { get; }

        public ICommand ToggleAreaCommand { get; }

        public ICommand ToggleLevelCommand { get; }

        public bool ShowLevel => _showLevel;

        public string ShowLevelTip => _showLevel ? "Ẩn cos dưới tag" : "Hiện cos dưới tag";

        /// <summary>Cos sàn hoàn thiện của phòng (chữ mờ cạnh nút mắt Cos).</summary>
        public string Cos
        {
            get => _cos;
            private set => SetProperty(ref _cos, value);
        }

        public bool ShowName => _showName;

        public bool ShowArea => _showArea;

        public string ShowNameTip => _showName ? "Ẩn tên trên tag" : "Hiện tên trên tag";

        public string ShowAreaTip => _showArea ? "Ẩn diện tích trên tag" : "Hiện diện tích trên tag";

        internal void Load(bool isEdit, string name, string number, string floor, string wall, string ceiling, double offset, double ceilingHeight,
            string info, bool showName = true, bool showArea = true, bool showLevel = true, string cos = "")
        {
            _loading = true;
            try
            {
                IsEdit = isEdit;
                RoomName = name;
                Number = number;
                FloorFinish = floor;
                WallFinish = wall;
                CeilingFinish = ceiling;
                FloorOffset = offset.ToString("0.#", CultureInfo.InvariantCulture);
                CeilingHeight = ceilingHeight > 0 ? ceilingHeight.ToString("0.#", CultureInfo.InvariantCulture) : string.Empty;
                Info = info ?? string.Empty;
                _showName = showName;
                _showArea = showArea;
                _showLevel = showLevel;
                Cos = cos ?? string.Empty;
                foreach (string property in new[] { nameof(ShowName), nameof(ShowNameTip), nameof(ShowArea), nameof(ShowAreaTip), nameof(ShowLevel), nameof(ShowLevelTip) })
                {
                    OnPropertyChanged(property);
                }
            }
            finally
            {
                _loading = false;
            }
        }

        private void Raise(RoomQuickPatch patch)
        {
            if (!_loading)
            {
                Changed?.Invoke(this, patch);
            }
        }

        private static bool TryParse(string text, out double value) =>
            double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
