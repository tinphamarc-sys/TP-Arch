using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TPArch.Core.Settings;
using System.Windows.Input;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>
    /// Bảng "Thông tin cửa / lỗ mở" (mở giữa màn hình khi đặt / sửa cửa). Spec: docs/specs/walls/opening.md
    /// Nhóm ký hiệu: Ô thủng | Cửa sổ / vách kính | Cửa đi (1 cánh / 2 cánh / 4 cánh / trượt);
    /// Cánh trái / phải và Mở vào / ra nhìn từ phía cửa mở (đổi nhanh bằng Space / mũi tên khi đặt).
    /// </summary>
    public sealed class OpeningDialogViewModel : ObservableObject
    {
        private const string GroupHole = "hole";
        private const string GroupWindow = "window";
        private const string GroupDoor = "door";

        private readonly ProjectSettings _settings;
        private string _doorTypeId = string.Empty;
        private string _name = string.Empty;
        private double _width;
        private double _height;
        private double _sill;
        private string _group = GroupDoor;
        private string _doorSymbol = DoorSymbol.Door1;
        private bool _hingeLeft = true;
        private bool _openToward = true;
        private bool _loading;
        private string _error = string.Empty;
        private string _message = string.Empty;
        private string _modelId = string.Empty;
        private string _newModelName = string.Empty;
        private OpeningStyle _style = new OpeningStyle();
        private readonly DoorLibraryStore _library;
        private DoorLibrary _models = new DoorLibrary();

        public OpeningDialogViewModel(ProjectSettings settings, OpeningTemplate initial, bool isEdit)
            : this(settings, initial, isEdit, WallsRuntime.Library)
        {
        }

        internal OpeningDialogViewModel(ProjectSettings settings, OpeningTemplate initial, bool isEdit, DoorLibraryStore library)
        {
            _library = library ?? throw new ArgumentNullException(nameof(library));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            if (initial is null)
            {
                throw new ArgumentNullException(nameof(initial));
            }

            IsEdit = isEdit;
            foreach (DoorTypeDefinition door in settings.DoorTypes)
            {
                string label = string.IsNullOrWhiteSpace(door.Code) ? door.Name : $"{door.Name} ({door.Code})";
                DoorTypes.Add(new OptionItem(door.Id, label));
            }

            if (initial.DoorTypeId.Length > 0 && DoorTypes.All(d => d.Value != initial.DoorTypeId))
            {
                DoorTypes.Add(new OptionItem(initial.DoorTypeId, $"(không còn trong Cài đặt: {initial.DoorTypeId})"));
            }

            _loading = true;
            DoorTypeId = initial.DoorTypeId.Length > 0 ? initial.DoorTypeId : DoorTypes.FirstOrDefault()?.Value ?? string.Empty;
            Name = initial.Name;
            Width = initial.Width;
            Height = initial.Height;
            SillHeight = initial.SillHeight;
            SetSymbol(DoorSymbol.IsValid(initial.Symbol) ? initial.Symbol : TypeSymbol);
            HingeLeft = initial.HingeOnViewerLeft;
            OpenToward = initial.OpenTowardCursor;
            _style = (initial.Style ?? new OpeningStyle()).Clone().Normalize();
            ReloadModels();
            _modelId = Models.Any(m => m.Value == _style.ModelId) ? _style.ModelId : string.Empty;
            _loading = false;

            SaveAsModelCommand = new RelayCommand(SaveAsModel);
        }

        // ---- Model thư viện (spec door-library.md)

        /// <summary>"(Cửa thường của tool)" + các model trong thư viện cá nhân.</summary>
        public ObservableCollection<OptionItem> Models { get; } = new ObservableCollection<OptionItem>();

        /// <summary>Chọn model → điền loại, kiểu, B × H, bậu, tên gợi ý, chi tiết vẽ. Chọn "(Cửa thường)" → bỏ chi tiết riêng.</summary>
        public string ModelId
        {
            get => _modelId;
            set
            {
                if (!SetProperty(ref _modelId, value ?? string.Empty) || _loading)
                {
                    return;
                }

                DoorModel? model = _models.Find(_modelId);
                if (model is null)
                {
                    _style = new OpeningStyle();
                    RaiseStyleChanged();
                    return;
                }

                _loading = true;
                DoorTypeId = model.DoorTypeId;
                _loading = false;
                Width = model.Width;
                Height = model.Height;
                SillHeight = model.SillHeight;
                if (model.OpeningName.Length > 0)
                {
                    Name = model.OpeningName;
                }

                SetSymbol(DoorSymbol.IsValid(model.Symbol) ? model.Symbol : TypeSymbol);
                _style = model.StyleForOpening();
                RaiseStyleChanged();
                Message = model.Style.HasBlock ? "Model dùng block tự vẽ — co giãn theo bề rộng." : string.Empty;
            }
        }

        public double FrameWidth
        {
            get => _style.FrameWidth;
            set => SetStyle(() => _style.FrameWidth = Math.Max(0, value));
        }

        public double LeafThickness
        {
            get => _style.LeafThickness;
            set => SetStyle(() => _style.LeafThickness = Math.Max(0, value));
        }

        public double SwingAngle
        {
            get => _style.SwingAngle;
            set => SetStyle(() => _style.SwingAngle = Math.Min(Math.Max(value, OpeningStyle.MinSwingAngle), OpeningStyle.MaxSwingAngle));
        }

        public double LeafPercent
        {
            get => Math.Round(_style.LeafRatio * 100, 1);
            set => SetStyle(() => _style.LeafRatio = Math.Min(Math.Max(value / 100, 0.1), 0.9));
        }

        public string BlockText => _style.HasBlock ? "Block: " + _style.BlockName : string.Empty;

        public string NewModelName
        {
            get => _newModelName;
            set => SetProperty(ref _newModelName, value ?? string.Empty);
        }

        public string Message
        {
            get => _message;
            private set => SetProperty(ref _message, value);
        }

        public ICommand SaveAsModelCommand { get; }

        /// <summary>Đọc lại danh sách model (sau khi đóng cửa sổ Thư viện cửa).</summary>
        public void ReloadModels()
        {
            var warnings = new List<string>();
            _models = _library.Load(warnings);
            string keep = _modelId;
            Models.Clear();
            Models.Add(new OptionItem(string.Empty, "(Cửa thường của tool)"));
            foreach (DoorModel model in _models.Models)
            {
                Models.Add(new OptionItem(model.Id, model.Name));
            }

            if (warnings.Count > 0)
            {
                Message = string.Join(" ", warnings);
            }

            bool wasLoading = _loading;
            _loading = true;
            ModelId = Models.Any(m => m.Value == keep) ? keep : string.Empty;
            _loading = wasLoading;
            OnPropertyChanged(nameof(ModelId));
        }

        private void SaveAsModel()
        {
            OpeningTemplate? template = TryBuild();
            if (template is null)
            {
                return;
            }

            var warnings = new List<string>();
            DoorLibrary library = _library.Load(warnings);
            string baseName = NewModelName.Trim().Length > 0
                ? NewModelName.Trim()
                : $"{(Name.Trim().Length > 0 ? Name.Trim() : DoorSymbol.Label(Symbol))} {Width:0}x{Height:0}";
            DoorModel model = DoorModel.FromTemplate(template, library.UniqueName(baseName));
            library.Models.Add(model);
            try
            {
                _library.Save(library);
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Error = "Không lưu được model: " + ex.Message;
                return;
            }

            _modelId = model.Id;
            _style = model.StyleForOpening();
            ReloadModels();
            NewModelName = string.Empty;
            Message = $"Đã lưu model \"{model.Name}\" vào thư viện.";
        }

        private void SetStyle(Action apply)
        {
            apply();
            RaiseStyleChanged();
        }

        private void RaiseStyleChanged()
        {
            foreach (string name in new[] { nameof(FrameWidth), nameof(LeafThickness), nameof(SwingAngle), nameof(LeafPercent), nameof(BlockText) })
            {
                OnPropertyChanged(name);
            }
        }

        public bool IsEdit { get; }

        public string Title => IsEdit ? "Sửa cửa / lỗ mở" : "Thông tin cửa / lỗ mở";

        public string OkText => IsEdit ? "Áp dụng" : "OK — đặt cửa";

        public ObservableCollection<OptionItem> DoorTypes { get; } = new ObservableCollection<OptionItem>();

        /// <summary>Đổi loại → điền kiểu ký hiệu + kích thước mặc định, gợi ý tên = ký hiệu loại (D, W...).</summary>
        public string DoorTypeId
        {
            get => _doorTypeId;
            set
            {
                if (!SetProperty(ref _doorTypeId, value ?? string.Empty) || _loading)
                {
                    return;
                }

                OpeningTemplate defaults = OpeningTemplate.DefaultFor(_doorTypeId, TypeSymbol);
                Width = defaults.Width;
                Height = defaults.Height;
                SillHeight = defaults.SillHeight;
                SetSymbol(TypeSymbol);
                string code = _settings.FindDoorType(_doorTypeId)?.Code ?? string.Empty;
                if (string.IsNullOrWhiteSpace(Name) || _settings.DoorTypes.Any(d => string.Equals(d.Code, Name, StringComparison.OrdinalIgnoreCase)))
                {
                    Name = code;
                }
            }
        }

        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value ?? string.Empty);
        }

        public double Width
        {
            get => _width;
            set => SetProperty(ref _width, value);
        }

        public double Height
        {
            get => _height;
            set
            {
                if (SetProperty(ref _height, value))
                {
                    OnPropertyChanged(nameof(TopElevation));
                }
            }
        }

        public double SillHeight
        {
            get => _sill;
            set
            {
                if (SetProperty(ref _sill, value))
                {
                    OnPropertyChanged(nameof(TopElevation));
                }
            }
        }

        /// <summary>
        /// Cao độ đỉnh cửa = bậu + chiều cao (người dùng 26/11: "cửa 1500, bậu 900 thì đỉnh là 2400") — tự tính lại khi đổi bậu / cao; gõ thẳng đỉnh → chiều cao = đỉnh − bậu
        /// (giữ bậu).
        /// </summary>
        private const string TopError = "Đỉnh cửa phải cao hơn bậu.";

        public double TopElevation
        {
            get => _sill + _height;
            set
            {
                if (value - _sill > 0)
                {
                    Height = value - _sill;
                    if (Error == TopError)
                    {
                        Error = string.Empty;
                    }
                }
                else
                {
                    Error = TopError; // báo theo ô (không im lặng), ô trả về đỉnh đang có
                    OnPropertyChanged(nameof(TopElevation));
                }
            }
        }

        // ---- Nhóm ký hiệu (radio)
        public bool IsHole
        {
            get => _group == GroupHole;
            set => SetGroup(value, GroupHole);
        }

        public bool IsWindow
        {
            get => _group == GroupWindow;
            set => SetGroup(value, GroupWindow);
        }

        public bool IsDoor
        {
            get => _group == GroupDoor;
            set => SetGroup(value, GroupDoor);
        }

        public bool Leaves1
        {
            get => _doorSymbol == DoorSymbol.Door1;
            set => SetDoorSymbol(value, DoorSymbol.Door1);
        }

        public bool Leaves2
        {
            get => _doorSymbol == DoorSymbol.Door2;
            set => SetDoorSymbol(value, DoorSymbol.Door2);
        }

        public bool Leaves4
        {
            get => _doorSymbol == DoorSymbol.Door4;
            set => SetDoorSymbol(value, DoorSymbol.Door4);
        }

        public bool IsSliding
        {
            get => _doorSymbol == DoorSymbol.Sliding;
            set => SetDoorSymbol(value, DoorSymbol.Sliding);
        }

        public bool HingeLeft
        {
            get => _hingeLeft;
            set
            {
                if (SetProperty(ref _hingeLeft, value))
                {
                    OnPropertyChanged(nameof(HingeRight));
                }
            }
        }

        public bool HingeRight
        {
            get => !_hingeLeft;
            set => HingeLeft = !value;
        }

        public bool OpenToward
        {
            get => _openToward;
            set
            {
                if (SetProperty(ref _openToward, value))
                {
                    OnPropertyChanged(nameof(OpenAway));
                }
            }
        }

        public bool OpenAway
        {
            get => !_openToward;
            set => OpenToward = !value;
        }

        /// <summary>Chỉ cửa đi mới chọn số cánh / bản lề / hướng mở.</summary>
        public bool DoorOptionsEnabled => _group == GroupDoor;

        public string Error
        {
            get => _error;
            private set => SetProperty(ref _error, value);
        }

        public string Hint =>
            IsEdit
                ? "Sau khi Áp dụng: rê để dời cửa, Enter giữ vị trí · Space / ← → lật bản lề · ↑ ↓ mở vào / ra · "
                  + "đổi bề rộng thì khoảng cách tới nách gần hơn giữ nguyên."
                : "Khi đặt: rê lên tường (phía con trỏ = phía mở) · Space / ← → lật bản lề · ↑ ↓ mở vào / ra · K khoảng cách tới nách · Enter / ESC kết thúc.";

        /// <summary>Kiểu ký hiệu hiện chọn.</summary>
        public string Symbol
        {
            get
            {
                switch (_group)
                {
                    case GroupHole:
                        return DoorSymbol.Hole;
                    case GroupWindow:
                        return TypeSymbol == DoorSymbol.Glass ? DoorSymbol.Glass : DoorSymbol.Window;
                    default:
                        return _doorSymbol;
                }
            }
        }

        private string TypeSymbol => _settings.FindDoorType(_doorTypeId)?.Symbol ?? DoorSymbol.Guess(_doorTypeId);

        /// <summary>Kiểm tra + gom kết quả; null nếu dữ liệu sai (Error có lý do).</summary>
        public OpeningTemplate? TryBuild()
        {
            var errors = new List<string>();
            if (!(Width > 0))
            {
                errors.Add("Bề rộng phải lớn hơn 0.");
            }

            if (!(Height > 0))
            {
                errors.Add("Chiều cao phải lớn hơn 0.");
            }

            if (SillHeight < 0)
            {
                errors.Add("Cao độ bậu không được âm.");
            }

            Error = string.Join(" ", errors);
            if (errors.Count > 0)
            {
                return null;
            }

            string symbol = Symbol;
            return new OpeningTemplate
            {
                DoorTypeId = DoorTypeId,
                Name = Name.Trim(),
                Width = Width,
                Height = Height,
                SillHeight = SillHeight,
                Symbol = symbol == TypeSymbol ? string.Empty : symbol, // trùng kiểu của loại → để trống (theo loại)
                HingeOnViewerLeft = HingeLeft,
                OpenTowardCursor = OpenToward,
                Style = StyleForResult(),
            };
        }

        /// <summary>Chi tiết vẽ kèm model đang chọn ("Cửa thường" → không gắn model).</summary>
        private OpeningStyle StyleForResult()
        {
            OpeningStyle style = _style.Clone().Normalize();
            DoorModel? model = _models.Find(_modelId);
            style.ModelId = model?.Id ?? string.Empty;
            style.ModelName = model?.Name ?? string.Empty;
            return style;
        }

        private void SetSymbol(string symbol)
        {
            switch (symbol)
            {
                case DoorSymbol.Hole:
                    _group = GroupHole;
                    break;
                case DoorSymbol.Window:
                case DoorSymbol.Glass:
                    _group = GroupWindow;
                    break;
                default:
                    _group = GroupDoor;
                    _doorSymbol = symbol;
                    break;
            }

            RaiseSymbolChanged();
        }

        private void SetGroup(bool value, string group)
        {
            if (!value || _group == group)
            {
                return;
            }

            _group = group;
            RaiseSymbolChanged();
        }

        private void SetDoorSymbol(bool value, string symbol)
        {
            if (!value || _doorSymbol == symbol)
            {
                return;
            }

            _doorSymbol = symbol;
            _group = GroupDoor;
            RaiseSymbolChanged();
        }

        private void RaiseSymbolChanged()
        {
            foreach (string name in new[]
            {
                nameof(IsHole), nameof(IsWindow), nameof(IsDoor), nameof(Leaves1), nameof(Leaves2), nameof(Leaves4),
                nameof(IsSliding), nameof(DoorOptionsEnabled), nameof(Symbol),
            })
            {
                OnPropertyChanged(name);
            }
        }
    }
}
