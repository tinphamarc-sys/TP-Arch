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
    /// <summary>Một kiểu dầm trên danh sách (tab Cấu kiện, mini panel).</summary>
    public sealed class BeamTypeItem
    {
        internal BeamTypeItem(BeamType type)
        {
            Id = type.Id;
            Code = type.Code;
            Detail = type.SizeText + (type.Description.Length > 0 ? " · " + type.Description : string.Empty);
            Shape = ColumnShape.Rectangle;
            SectionA = type.Width;
            SectionB = type.Depth;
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
    /// Nội dung mini panel dầm (R3b): kiểu + lệch tim (⇄ đổi phía, ⊏ bằng mặt); khi SỬA thêm chiều dài, xóa.
    /// Mỗi thay đổi → <see cref="Changed"/> mang một <see cref="BeamQuickPatch"/>.
    /// </summary>
    public sealed class BeamQuickViewModel : ObservableObject
    {
        private bool _loading;
        private bool _isEdit;
        private BeamTypeItem? _selectedType;
        private string _info = string.Empty;
        private string _offset = "0";
        private string _offsetCommitted = "0";
        private string _length = string.Empty;
        private string _lengthCommitted = string.Empty;

        public BeamQuickViewModel()
        {
            FlipCommand = new RelayCommand(() => Raise(new BeamQuickPatch { FlipOffset = true }));
            AlignFaceCommand = new RelayCommand(() => Raise(new BeamQuickPatch { AlignFace = true }));
            DeleteCommand = new RelayCommand(() => Raise(new BeamQuickPatch { Delete = true }), () => _isEdit);
            TypesCommand = new RelayCommand(() => TypesRequested?.Invoke(this, EventArgs.Empty));
            CommitOffsetCommand = new RelayCommand(CommitOffset);
            CommitLengthCommand = new RelayCommand(CommitLength);
        }

        public event EventHandler<BeamQuickPatch>? Changed;

        public event EventHandler? TypesRequested;

        public ObservableCollection<BeamTypeItem> Types { get; } = new ObservableCollection<BeamTypeItem>();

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

        public BeamTypeItem? SelectedType
        {
            get => _selectedType;
            set
            {
                if (SetProperty(ref _selectedType, value) && !_loading && value != null)
                {
                    Raise(new BeamQuickPatch { TypeId = value.Id });
                }
            }
        }

        public string Info
        {
            get => _info;
            private set => SetProperty(ref _info, value);
        }

        public string Offset
        {
            get => _offset;
            set => SetProperty(ref _offset, value ?? string.Empty);
        }

        public string LengthValue
        {
            get => _length;
            set => SetProperty(ref _length, value ?? string.Empty);
        }

        public ICommand FlipCommand { get; }

        public ICommand AlignFaceCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand TypesCommand { get; }

        public ICommand CommitOffsetCommand { get; }

        public ICommand CommitLengthCommand { get; }

        internal void Load(bool isEdit, IEnumerable<BeamType> types, string typeId, string info, double offset, double length)
        {
            _loading = true;
            try
            {
                IsEdit = isEdit;
                var items = types.Select(t => new BeamTypeItem(t)).ToList();
                if (!Types.Select(t => t.Id + t.Code + t.Detail).SequenceEqual(items.Select(t => t.Id + t.Code + t.Detail)))
                {
                    Types.Clear();
                    foreach (BeamTypeItem item in items)
                    {
                        Types.Add(item);
                    }
                }

                SelectedType = Types.FirstOrDefault(t => t.Id == (typeId ?? string.Empty));
                Info = info ?? string.Empty;
                Offset = N(offset);
                _offsetCommitted = Offset;
                LengthValue = length > 0 ? N(length) : string.Empty;
                _lengthCommitted = LengthValue;
            }
            finally
            {
                _loading = false;
            }
        }

        private void CommitOffset()
        {
            if (_offset == _offsetCommitted || !TryParse(_offset, out double value))
            {
                return;
            }

            _offsetCommitted = _offset;
            Raise(new BeamQuickPatch { Offset = value });
        }

        private void CommitLength()
        {
            if (_length == _lengthCommitted || !TryParse(_length, out double value) || value <= 0)
            {
                return;
            }

            _lengthCommitted = _length;
            Raise(new BeamQuickPatch { Length = value });
        }

        private void Raise(BeamQuickPatch patch)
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
