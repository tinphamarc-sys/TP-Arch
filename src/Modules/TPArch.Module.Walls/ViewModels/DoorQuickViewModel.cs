using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Một kiểu cửa trên danh sách (tab Cửa, mini panel).</summary>
    public sealed class DoorTypeItem
    {
        internal DoorTypeItem(DoorType type)
        {
            Id = type.Id;
            Code = type.Code;
            Detail = type.SizeText + (type.Description.Length > 0 ? " · " + type.Description : string.Empty);
        }

        public string Id { get; }

        public string Code { get; }

        /// <summary>"900×2200 · Cửa đi 1 cánh 900".</summary>
        public string Detail { get; }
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

        public ICommand FlipHingeCommand { get; }

        public ICommand FlipSwingCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand MoveCommand { get; }

        public ICommand TypesCommand { get; }

        internal void Load(bool isEdit, IEnumerable<DoorType> types, string typeId, string info, bool showJambCoat = false, bool jambCoat = true)
        {
            _loading = true;
            try
            {
                IsEdit = isEdit;
                ShowJambCoat = isEdit && showJambCoat;
                JambCoat = jambCoat;
                List<DoorType> list = types.ToList();
                if (!Types.Select(t => t.Id).SequenceEqual(list.Select(t => t.Id)) || Types.Count == 0)
                {
                    Types.Clear();
                    foreach (DoorType type in list)
                    {
                        Types.Add(new DoorTypeItem(type));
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
