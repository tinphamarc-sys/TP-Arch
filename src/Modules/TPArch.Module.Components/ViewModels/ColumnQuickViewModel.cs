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
    /// <summary>
    /// Nội dung mini panel cột (R3a): kiểu cột + nút xoay 90°; khi SỬA thêm góc, cao (theo tầng / nhập tay), xóa.
    /// Mỗi thay đổi → <see cref="Changed"/> mang một <see cref="ColumnQuickPatch"/>.
    /// </summary>
    public sealed class ColumnQuickViewModel : ObservableObject
    {
        private bool _loading;
        private bool _isEdit;
        private ColumnTypeItem? _selectedType;
        private string _info = string.Empty;
        private string _angle = "0";
        private string _angleCommitted = "0";
        private string _height = string.Empty;
        private string _heightCommitted = string.Empty;
        private bool _heightByLevel = true;
        private string _levelText = string.Empty;

        public ColumnQuickViewModel()
        {
            RotateCommand = new RelayCommand(() => Raise(new ColumnQuickPatch { Rotate90 = true }));
            DeleteCommand = new RelayCommand(() => Raise(new ColumnQuickPatch { Delete = true }), () => _isEdit);
            TypesCommand = new RelayCommand(() => TypesRequested?.Invoke(this, EventArgs.Empty));
            CommitAngleCommand = new RelayCommand(CommitAngle);
            CommitHeightCommand = new RelayCommand(CommitHeight);
        }

        public event EventHandler<ColumnQuickPatch>? Changed;

        public event EventHandler? TypesRequested;

        public ObservableCollection<ColumnTypeItem> Types { get; } = new ObservableCollection<ColumnTypeItem>();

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

        public ColumnTypeItem? SelectedType
        {
            get => _selectedType;
            set
            {
                if (SetProperty(ref _selectedType, value) && !_loading && value != null)
                {
                    Raise(new ColumnQuickPatch { TypeId = value.Id });
                }
            }
        }

        /// <summary>Dòng thông tin dưới ô kiểu (tiết diện, vị trí 1-A, khối lượng…).</summary>
        public string Info
        {
            get => _info;
            private set => SetProperty(ref _info, value);
        }

        /// <summary>Góc (độ) — gõ rồi Enter.</summary>
        public string Angle
        {
            get => _angle;
            set => SetProperty(ref _angle, value ?? string.Empty);
        }

        /// <summary>Chiều cao (mm) — gõ rồi Enter = cao nhập tay.</summary>
        public string HeightValue
        {
            get => _height;
            set => SetProperty(ref _height, value ?? string.Empty);
        }

        public bool HeightByLevel
        {
            get => _heightByLevel;
            set
            {
                if (SetProperty(ref _heightByLevel, value) && !_loading)
                {
                    Raise(value
                        ? new ColumnQuickPatch { HeightByLevel = true }
                        : new ColumnQuickPatch { HeightByLevel = false, Height = ParseHeight() });
                }
            }
        }

        /// <summary>Gợi ý ô "theo tầng": "Tầng 1: 0 → 3600".</summary>
        public string LevelText
        {
            get => _levelText;
            private set => SetProperty(ref _levelText, value);
        }

        public ICommand RotateCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand TypesCommand { get; }

        public ICommand CommitAngleCommand { get; }

        public ICommand CommitHeightCommand { get; }

        internal void Load(bool isEdit, IEnumerable<ColumnType> types, string typeId, string info, double angleDegrees, double height,
            bool heightByLevel, string levelText)
        {
            _loading = true;
            try
            {
                IsEdit = isEdit;
                List<ColumnType> list = types.ToList();
                var items = list.Select(t => new ColumnTypeItem(t)).ToList();
                if (!Types.Select(t => t.Id + t.Code + t.Detail).SequenceEqual(items.Select(t => t.Id + t.Code + t.Detail)))
                {
                    Types.Clear();
                    foreach (ColumnTypeItem item in items)
                    {
                        Types.Add(item);
                    }
                }

                SelectedType = Types.FirstOrDefault(t => t.Id == (typeId ?? string.Empty));
                Info = info ?? string.Empty;
                Angle = N(angleDegrees);
                _angleCommitted = Angle;
                HeightValue = height > 0 ? N(height) : string.Empty;
                _heightCommitted = HeightValue;
                HeightByLevel = heightByLevel;
                LevelText = levelText ?? string.Empty;
            }
            finally
            {
                _loading = false;
            }
        }

        private void CommitAngle()
        {
            if (_angle == _angleCommitted || !TryParse(_angle, out double value))
            {
                return;
            }

            _angleCommitted = _angle;
            Raise(new ColumnQuickPatch { AngleDegrees = value });
        }

        private void CommitHeight()
        {
            double? value = ParseHeight();
            if (_height == _heightCommitted || !value.HasValue)
            {
                return;
            }

            _heightCommitted = _height;
            _heightByLevel = false;
            OnPropertyChanged(nameof(HeightByLevel));
            Raise(new ColumnQuickPatch { HeightByLevel = false, Height = value });
        }

        private double? ParseHeight() => TryParse(_height, out double value) && value > 0 ? value : (double?)null;

        private void Raise(ColumnQuickPatch patch)
        {
            if (!_loading)
            {
                Changed?.Invoke(this, patch);
            }
        }

        private static string N(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

        private static bool TryParse(string text, out double value) =>
            double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
