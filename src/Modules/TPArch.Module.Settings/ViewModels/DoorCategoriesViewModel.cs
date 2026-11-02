using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Settings;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Settings.ViewModels
{
    /// <summary>
    /// Bảng Loại cửa (TPA_DOOR_CATEGORIES, mở từ tab Cửa — chuyển khỏi tab Tiêu chuẩn 02/11): Mã (tiền tố đánh số D-1, W-1…) · Loại · Vẽ như. Thao tác bảng = icon;
    /// chân bảng = dòng nhắc (lỗi thay chỗ) + Hủy + Lưu. Không gọi AutoCAD API.
    /// </summary>
    public sealed class DoorCategoriesViewModel : ObservableObject
    {
        private readonly ProjectSettings _base;
        private DoorTypeRowViewModel? _selected;
        private string _message = string.Empty;

        public DoorCategoriesViewModel(ProjectSettings settings)
        {
            _base = settings ?? throw new ArgumentNullException(nameof(settings));
            foreach (DoorTypeDefinition d in settings.DoorTypes)
            {
                Rows.Add(new DoorTypeRowViewModel(d, () => { }));
            }

            AddCommand = new RelayCommand(Add);
            RemoveCommand = new RelayCommand(Remove, () => Selected != null);
        }

        public ObservableCollection<DoorTypeRowViewModel> Rows { get; } = new ObservableCollection<DoorTypeRowViewModel>();

        public DoorTypeRowViewModel? Selected
        {
            get => _selected;
            set => SetProperty(ref _selected, value);
        }

        /// <summary>Dòng nhắc chân bảng; lỗi kiểm tra thay chỗ.</summary>
        public string Message
        {
            get => _message;
            private set
            {
                if (SetProperty(ref _message, value))
                {
                    OnPropertyChanged(nameof(HasError));
                    OnPropertyChanged(nameof(FooterText));
                }
            }
        }

        public bool HasError => _message.Length > 0;

        public string FooterText => HasError ? _message : "Mã = tiền tố đánh số cửa khi ghi chú (D → D-1, D-2…).";

        public ICommand AddCommand { get; }

        public ICommand RemoveCommand { get; }

        public List<DoorTypeDefinition> Build() => Rows.Select(r => r.ToModel()).ToList();

        /// <summary>Kiểm tra trước khi lưu; lỗi → hiện ở chân bảng, trả false.</summary>
        public bool Validate()
        {
            ProjectSettings check = SettingsStorage.Clone(_base);
            check.DoorTypes = Build();
            IReadOnlyList<string> errors = SettingsValidator.Validate(check);
            Message = errors.Count == 0 ? string.Empty : string.Join(" · ", errors);
            return errors.Count == 0;
        }

        private void Add()
        {
            var row = new DoorTypeRowViewModel(
                new DoorTypeDefinition("door-type-" + Guid.NewGuid().ToString("N").Substring(0, 8), "Loại cửa mới", string.Empty), () => { });
            Rows.Add(row);
            Selected = row;
        }

        private void Remove()
        {
            if (Selected != null && Rows.Remove(Selected))
            {
                Selected = null;
            }
        }
    }
}
