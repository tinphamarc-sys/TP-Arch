using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Components;
using TPArch.Module.Components.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Components.ViewModels
{
    /// <summary>Một kiểu sàn trên danh sách (tab Cấu kiện, mini panel).</summary>
    public sealed class SlabTypeItem
    {
        internal SlabTypeItem(SlabType type)
        {
            Id = type.Id;
            Code = type.Code;
            Detail = type.SizeText + (type.Description.Length > 0 ? " · " + type.Description : string.Empty);
            Shape = Views.SectionSwatch.SlabKind;
            SectionA = 1000;
            SectionB = type.Thickness;
            Size = type.SizeText;
            Description = type.Description;
        }

        /// <summary>Hình thu nhỏ (<see cref="Views.SectionSwatch"/>): kiểu hình + hai cạnh, mm.</summary>
        public string Shape { get; }

        public double SectionA { get; }

        public double SectionB { get; }

        public string Size { get; }

        public string Description { get; }

        public string Id { get; }

        public string Code { get; }

        public string Detail { get; }
    }

    /// <summary>
    /// Nội dung mini panel sàn (R3c): kiểu; khi SỬA thêm cos mặt sàn (theo tầng / nhập tay), xóa. Mỗi thay đổi → <see cref="Changed"/>.
    /// </summary>
    public sealed class SlabQuickViewModel : ObservableObject
    {
        private bool _loading;
        private bool _isEdit;
        private SlabTypeItem? _selectedType;
        private string _info = string.Empty;
        private string _top = string.Empty;
        private string _topCommitted = string.Empty;
        private bool _topByLevel = true;
        private string _levelText = string.Empty;

        public SlabQuickViewModel()
        {
            DeleteCommand = new RelayCommand(() => Raise(new SlabQuickPatch { Delete = true }), () => _isEdit);
            TypesCommand = new RelayCommand(() => TypesRequested?.Invoke(this, EventArgs.Empty));
            CommitTopCommand = new RelayCommand(CommitTop);
        }

        public event EventHandler<SlabQuickPatch>? Changed;

        public event EventHandler? TypesRequested;

        public ObservableCollection<SlabTypeItem> Types { get; } = new ObservableCollection<SlabTypeItem>();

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

        public SlabTypeItem? SelectedType
        {
            get => _selectedType;
            set
            {
                if (SetProperty(ref _selectedType, value) && !_loading && value != null)
                {
                    Raise(new SlabQuickPatch { TypeId = value.Id });
                }
            }
        }

        public string Info
        {
            get => _info;
            private set => SetProperty(ref _info, value);
        }

        /// <summary>Cos mặt sàn (mm) — gõ rồi Enter = nhập tay.</summary>
        public string TopValue
        {
            get => _top;
            set => SetProperty(ref _top, value ?? string.Empty);
        }

        public bool TopByLevel
        {
            get => _topByLevel;
            set
            {
                if (SetProperty(ref _topByLevel, value) && !_loading)
                {
                    Raise(value ? new SlabQuickPatch { TopByLevel = true } : new SlabQuickPatch { TopByLevel = false });
                }
            }
        }

        public string LevelText
        {
            get => _levelText;
            private set => SetProperty(ref _levelText, value);
        }

        public ICommand DeleteCommand { get; }

        public ICommand TypesCommand { get; }

        public ICommand CommitTopCommand { get; }

        internal void Load(bool isEdit, IEnumerable<SlabType> types, string typeId, string info, double top, bool topByLevel, string levelText)
        {
            _loading = true;
            try
            {
                IsEdit = isEdit;
                var items = types.Select(t => new SlabTypeItem(t)).ToList();
                if (!Types.Select(t => t.Id + t.Code + t.Detail).SequenceEqual(items.Select(t => t.Id + t.Code + t.Detail)))
                {
                    Types.Clear();
                    foreach (SlabTypeItem item in items)
                    {
                        Types.Add(item);
                    }
                }

                SelectedType = Types.FirstOrDefault(t => t.Id == (typeId ?? string.Empty));
                Info = info ?? string.Empty;
                TopValue = top.ToString("0.#", CultureInfo.InvariantCulture);
                _topCommitted = TopValue;
                TopByLevel = topByLevel;
                LevelText = levelText ?? string.Empty;
            }
            finally
            {
                _loading = false;
            }
        }

        private void CommitTop()
        {
            if (_top == _topCommitted
                || !double.TryParse(_top.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
            {
                return;
            }

            _topCommitted = _top;
            _topByLevel = false;
            OnPropertyChanged(nameof(TopByLevel));
            Raise(new SlabQuickPatch { TopElevation = value });
        }

        private void Raise(SlabQuickPatch patch)
        {
            if (!_loading)
            {
                Changed?.Invoke(this, patch);
            }
        }
    }
}
