using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Một kiểu cửa trên danh sách (tab Cửa, mini panel): mã → ký hiệu thu nhỏ (<c>DoorTypeSwatch</c>) → kích thước; mô tả ở chú thích rê chuột.</summary>
    public sealed class DoorTypeItem
    {
        /// <param name="settings">Cài đặt để biết ký hiệu của loại cửa (kiểu chưa chọn ký hiệu riêng); null = đoán theo mã loại.</param>
        internal DoorTypeItem(DoorType type, ProjectSettings? settings = null)
        {
            Id = type.Id;
            Code = type.Code;
            Size = type.SizeText;
            Detail = type.SizeText + (type.Description.Length > 0 ? " · " + type.Description : string.Empty);
            Template = DoorTypeRules.ToTemplate(type);
            Symbol = DoorSymbol.IsValid(type.Symbol) ? type.Symbol
                : settings?.FindDoorType(type.DoorTypeId)?.Symbol ?? DoorSymbol.Guess(type.DoorTypeId);
        }

        public string Id { get; }

        public string Code { get; }

        /// <summary>"900×2200" — chữ ngắn cạnh hình.</summary>
        public string Size { get; }

        /// <summary>"900×2200 · Cửa đi 1 cánh 900" — chú thích khi rê chuột.</summary>
        public string Detail { get; }

        /// <summary>Thông số để vẽ ký hiệu thu nhỏ.</summary>
        public OpeningTemplate Template { get; }

        public string Symbol { get; }
    }

    /// <summary>
    /// Nội dung mini panel cửa (R2c): kiểu cửa; khi SỬA thêm lật bản lề, mở vào / ra, dời, xóa.
    /// Mỗi thay đổi → <see cref="Changed"/> mang một <see cref="DoorQuickPatch"/>.
    /// </summary>
    public sealed class DoorQuickViewModel : ObservableObject
    {
        private bool _loading;
        private bool _isEdit;
        private DoorTypeItem? _selectedType;
        private string _info = string.Empty;
        private bool _showJambCoat;
        private bool _jambCoat = true;
        private bool _lintelTop = true;
        private bool _lintelBottom;

        public DoorQuickViewModel()
        {
            FlipHingeCommand = new RelayCommand(() => Raise(new DoorQuickPatch { FlipHinge = true }), () => _isEdit);
            FlipSwingCommand = new RelayCommand(() => Raise(new DoorQuickPatch { FlipSwing = true }), () => _isEdit);
            DeleteCommand = new RelayCommand(() => Raise(new DoorQuickPatch { Delete = true }), () => _isEdit);
            MoveCommand = new RelayCommand(() => MoveRequested?.Invoke(this, EventArgs.Empty), () => _isEdit);
            TypesCommand = new RelayCommand(() => TypesRequested?.Invoke(this, EventArgs.Empty), () => _isEdit);
            WallsRuntime.SnapStepChanged += (sender, args) => OnPropertyChanged(nameof(Step));
        }

        public event EventHandler<DoorQuickPatch>? Changed;

        public event EventHandler? TypesRequested;

        public event EventHandler? MoveRequested;

        public ObservableCollection<DoorTypeItem> Types { get; } = new ObservableCollection<DoorTypeItem>();

        public IReadOnlyList<StepOption> Steps => StepOption.All;

        /// <summary>Ô Bước luôn hiện (đặt cửa: bước làm tròn khoảng cách tới nách).</summary>
        public bool ShowStep => true;

        /// <summary>Bước nhảy khi rê / kéo cửa (dùng chung với tường).</summary>
        public double Step
        {
            get => WallsRuntime.SnapStep;
            set => WallsRuntime.SnapStep = value;
        }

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

        public DoorTypeItem? SelectedType
        {
            get => _selectedType;
            set
            {
                if (SetProperty(ref _selectedType, value) && !_loading && value != null)
                {
                    Raise(new DoorQuickPatch { TypeId = value.Id });
                }
            }
        }

        /// <summary>Dòng thông tin dưới ô kiểu (thông số riêng, kích thước đang dùng…).</summary>
        public string Info
        {
            get => _info;
            private set => SetProperty(ref _info, value);
        }

        /// <summary>Ô "Vữa má cửa" (28/10): chỉ khi sửa cửa trên tường có trát.</summary>
        public bool ShowJambCoat
        {
            get => _showJambCoat;
            private set => SetProperty(ref _showJambCoat, value);
        }

        public bool JambCoat
        {
            get => _jambCoat;
            set
            {
                if (SetProperty(ref _jambCoat, value))
                {
                    Raise(new DoorQuickPatch { JambCoat = value });
                }
            }
        }

        /// <summary>Đà lanh tô trên cửa (cao / gối chung thiết lập lanh tô của bản vẽ).</summary>
        public bool LintelTop
        {
            get => _lintelTop;
            set
            {
                if (SetProperty(ref _lintelTop, value))
                {
                    Raise(new DoorQuickPatch { LintelTop = value });
                }
            }
        }

        /// <summary>Đà lanh tô dưới bậu (cửa sổ mặc định có).</summary>
        public bool LintelBottom
        {
            get => _lintelBottom;
            set
            {
                if (SetProperty(ref _lintelBottom, value))
                {
                    Raise(new DoorQuickPatch { LintelBottom = value });
                }
            }
        }

        public ICommand FlipHingeCommand { get; }

        public ICommand FlipSwingCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand MoveCommand { get; }

        public ICommand TypesCommand { get; }

        internal void Load(bool isEdit, IEnumerable<DoorType> types, string typeId, string info, bool showJambCoat = false, bool jambCoat = true, bool lintelTop = true, bool lintelBottom = false)
        {
            _loading = true;
            try
            {
                IsEdit = isEdit;
                ShowJambCoat = isEdit && showJambCoat;
                JambCoat = jambCoat;
                LintelTop = lintelTop;
                LintelBottom = lintelBottom;
                List<DoorType> list = types.ToList();
                if (!Types.Select(t => t.Id + "|" + t.Detail).SequenceEqual(list.Select(t => t.Id + "|" + t.SizeText + (t.Description.Length > 0 ? " · " + t.Description : string.Empty)))
                    || Types.Count == 0)
                {
                    ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
                    Types.Clear();
                    foreach (DoorType type in list)
                    {
                        Types.Add(new DoorTypeItem(type, settings));
                    }
                }

                SelectedType = Types.FirstOrDefault(t => t.Id == (typeId ?? string.Empty));
                Info = info ?? string.Empty;
            }
            finally
            {
                _loading = false;
            }
        }

        private void Raise(DoorQuickPatch patch)
        {
            if (!_loading)
            {
                Changed?.Invoke(this, patch);
            }
        }
    }
}
