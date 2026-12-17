using System;
using System.Collections.Generic;
using System.Windows.Input;
using TPArch.Core.Settings;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Settings.ViewModels
{
    /// <summary>Lớp cơ sở cho một dòng trong bảng: báo cho ViewModel cha biết có thay đổi (để hiện "chưa lưu").</summary>
    public abstract class RowViewModel : ObservableObject
    {
        private readonly Action _onChanged;

        protected RowViewModel(Action onChanged)
        {
            _onChanged = onChanged ?? throw new ArgumentNullException(nameof(onChanged));
        }

        protected bool Set<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
        {
            if (!SetProperty(ref field, value, name))
            {
                return false;
            }

            _onChanged();
            return true;
        }

        /// <summary>Báo ViewModel cha có thay đổi (thuộc tính tự ghi, không qua <see cref="Set{T}"/>).</summary>
        protected void NotifyChanged() => _onChanged();
    }

    /// <summary>Một dòng bảng "Danh sách vật liệu".</summary>
    public sealed class MaterialRowViewModel : RowViewModel
    {
        private readonly IHatchPicker _hatchPicker;
        private readonly double _hatchScale;
        private string _name;
        private string _code;
        private string _hatch;
        private double _hatchSpacing;
        private bool _hatchMissing;

        /// <param name="afterPick">Gọi sau mỗi lần mở bảng chọn mẫu (có thể đã Thêm thư viện → dòng khác hết thiếu mẫu).</param>
        /// <param name="colorPicker">Hộp màu cho dòng Màu của menu chuột phải (ByLayer / ByBlock / Index); null = dòng Màu không mở hộp.</param>
        public MaterialRowViewModel(MaterialDefinition source, Action onChanged, IHatchPicker hatchPicker, Action? afterPick = null, IColorPicker? colorPicker = null)
            : base(onChanged)
        {
            _hatchPicker = hatchPicker ?? throw new ArgumentNullException(nameof(hatchPicker));

            Id = source.Id;
            _name = source.Name;
            _code = source.Code;
            _hatch = source.Hatch;
            _hatchScale = source.HatchScale; // giữ nguyên làm dự phòng, không hiện
            _hatchSpacing = source.HatchSpacing;
            _hatchAngle = source.HatchAngle; // giữ góc hatch (kính / gương 45°) khi sửa dòng khác
            _hatchMissing = !string.IsNullOrEmpty(_hatch) && !hatchPicker.IsAvailable(_hatch);
            _layerId = source.LayerId;
            _color = source.Color;

            // Chuột phải › Màu… → hộp màu AutoCAD có nút ByLayer / ByBlock (người dùng chốt 17/12 lượt 5).
            PickColorCommand = new RelayCommand(() =>
            {
                short? picked = colorPicker?.PickWithByLayer(Color);
                if (picked.HasValue)
                {
                    Color = picked.Value;
                }
            });

            // Bấm MỘT LẦN vào ô Hatch → bảng chọn mẫu có ảnh xem trước.
            PickHatchCommand = new RelayCommand(() =>
            {
                string? picked = hatchPicker.Pick(Hatch);
                if (picked != null)
                {
                    Hatch = picked;
                }

                afterPick?.Invoke();
            });

            EditNameCommand = new RelayCommand(() => BeginEdit(FieldName));
            EditCodeCommand = new RelayCommand(() => BeginEdit(FieldCode));
            EditSpacingCommand = new RelayCommand(() => BeginEdit(FieldSpacing));
            EditAngleCommand = new RelayCommand(() => BeginEdit(FieldAngle));
        }

        public string Id { get; }

        public string Name
        {
            get => _name;
            set
            {
                if (Set(ref _name, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(Tip));
                }
            }
        }

        public string Code { get => _code; set => Set(ref _code, (value ?? string.Empty).Trim().ToUpperInvariant()); }

        /// <summary>Tên mẫu hatch; rỗng = không hatch.</summary>
        public string Hatch
        {
            get => _hatch;
            set
            {
                if (Set(ref _hatch, (value ?? string.Empty).Trim().ToUpperInvariant()))
                {
                    RefreshAvailability();
                    OnPropertyChanged(nameof(HatchLabel));
                    OnPropertyChanged(nameof(SubText));
                    OnPropertyChanged(nameof(Tip));
                }
            }
        }

        /// <summary>Máy chưa có mẫu đã chọn → vẽ sẽ không hatch (ô viền cam, chú thích hướng dẫn cài).</summary>
        public bool HatchMissing => _hatchMissing;

        /// <summary>Chú thích ô Hatch: tên mẫu, "(không)", hoặc nhắc cài khi máy chưa có mẫu.</summary>
        public string HatchLabel => string.IsNullOrEmpty(_hatch) ? "(không)"
            : _hatchMissing ? _hatch + " — máy chưa có mẫu này. Bấm › Thêm thư viện để cài" : _hatch;

        /// <summary>Đọc lại máy có mẫu không (sau khi Thêm thư viện).</summary>
        public void RefreshAvailability()
        {
            bool missing = !string.IsNullOrEmpty(_hatch) && !_hatchPicker.IsAvailable(_hatch);
            if (missing != _hatchMissing)
            {
                _hatchMissing = missing;
                OnPropertyChanged(nameof(HatchMissing));
                OnPropertyChanged(nameof(HatchLabel));
                OnPropertyChanged(nameof(SubText));
            }
        }

        public ICommand PickHatchCommand { get; }

        public ICommand PickColorCommand { get; }

        /// <summary>Màu hatch vẽ từ ô: <see cref="MaterialColors.ByLayer"/> (mặc định), ByBlock (0) hoặc Index 1–255.</summary>
        public short Color
        {
            get => _color;
            set
            {
                if (Set(ref _color, MaterialColors.IsValid(value) ? value : MaterialColors.ByLayer))
                {
                    OnPropertyChanged(nameof(ColorLabel));
                    OnPropertyChanged(nameof(SwatchColor));
                    OnPropertyChanged(nameof(HasOwnColor));
                    OnPropertyChanged(nameof(Tip));
                }
            }
        }

        /// <summary>Chữ mờ dòng Màu: "ByLayer", "ByBlock", "Màu 1"…</summary>
        public string ColorLabel => MaterialColors.Label(_color);

        /// <summary>Màu ô vuông dòng Màu: ByLayer → màu của layer hatch sẽ vào (thấy đúng màu sẽ ra); ByBlock → 0 (ô rỗng).</summary>
        public short SwatchColor => _color == MaterialColors.ByLayer ? _layerColor : _color;

        /// <summary>Có màu riêng (khác ByLayer) → chấm màu trên ô vật liệu.</summary>
        public bool HasOwnColor => _color != MaterialColors.ByLayer;

        /// <summary>Chú thích rê chuột ô vật liệu (spec material-tiles): tên, mẫu, layer, cách bấm.</summary>
        public string Tip => Name + "\n" + (string.IsNullOrEmpty(_hatch) ? "Chưa có mẫu hatch" : "Mẫu " + _hatch) + " · layer " + _layerText + " · màu " + MaterialColors.Label(_color)
            + "\nBấm: vẽ hatch · đang chọn hatch thì đổi sang vật liệu này\nChuột phải: sửa, mẫu, layer, màu";

        /// <summary>Dòng chữ mờ thứ hai của ô: mẫu hatch (+ layer riêng nếu có).</summary>
        public string SubText => (string.IsNullOrEmpty(_hatch) ? "(không)" : _hatchMissing ? _hatch + " — chưa có mẫu" : _hatch)
            + (string.IsNullOrEmpty(_layerId) ? string.Empty : " · " + _layerText);

        /// <summary>Id dòng layer riêng (rỗng = theo layer hatch HPLAYER của bộ chuẩn) — chọn ở chuột phải › Layer.</summary>
        public string LayerId
        {
            get => _layerId;
            set
            {
                if (Set(ref _layerId, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(SubText));
                    OnPropertyChanged(nameof(Tip));
                }
            }
        }

        /// <summary>Tên layer hatch sẽ vào (ViewModel cha tra từ bảng layer): tên layer riêng, hoặc "theo layer hatch (A_Hatch)".</summary>
        public string LayerText => _layerText;

        /// <summary>Chữ mờ bên phải dòng Layer của menu chuột phải: tên layer riêng, hoặc "Theo hatch".</summary>
        public string LayerShort => string.IsNullOrEmpty(_layerId) ? "Theo hatch" : _layerText;

        /// <summary>Menu con chuột phải › Layer: "Theo layer hatch" + các ô layer thường (ViewModel cha dựng lại khi bảng layer / lựa chọn đổi).</summary>
        public IReadOnlyList<MaterialLayerChoice> LayerChoices => _layerChoices;

        /// <param name="layerColor">Màu (ACI) của layer hatch sẽ vào — ô vuông dòng Màu khi ByLayer; 0 = chưa biết (ô rỗng).</param>
        internal void SetLayerInfo(string layerText, IReadOnlyList<MaterialLayerChoice> choices, short layerColor)
        {
            if (_layerColor != layerColor)
            {
                _layerColor = layerColor;
                OnPropertyChanged(nameof(SwatchColor));
            }

            _layerChoices = choices;
            OnPropertyChanged(nameof(LayerChoices));
            if (_layerText != layerText)
            {
                _layerText = layerText;
                OnPropertyChanged(nameof(LayerText));
                OnPropertyChanged(nameof(LayerShort));
                OnPropertyChanged(nameof(SubText));
                OnPropertyChanged(nameof(Tip));
            }
        }

        /// <summary>Mật độ hatch = khoảng nét khi in (mm). Tỉ lệ hatch tự tính theo tỷ lệ bản vẽ lúc vẽ (ADR-0018) — không phải nhân tay.</summary>
        public double HatchSpacing
        {
            get => _hatchSpacing;
            set
            {
                if (Set(ref _hatchSpacing, value))
                {
                    OnPropertyChanged(nameof(SpacingText));
                }
            }
        }

        /// <summary>Góc hatch (độ) — chuột phải ô › Góc… (17/12).</summary>
        public double HatchAngle
        {
            get => _hatchAngle;
            set
            {
                if (Set(ref _hatchAngle, value))
                {
                    OnPropertyChanged(nameof(AngleText));
                }
            }
        }

        /// <summary>Chữ mờ bên phải dòng Mật độ của menu: "2 mm".</summary>
        public string SpacingText => TileFieldInput.Format(_hatchSpacing) + " mm";

        /// <summary>Chữ mờ bên phải dòng Góc của menu: "45°".</summary>
        public string AngleText => TileFieldInput.Format(_hatchAngle) + "°";

        // ---- Ô nhập ngay trên ô vật liệu (người dùng 17/12 lượt 6: ô nhập TRONG menu chuột phải không gõ được trong AutoCAD — menu là cửa sổ nổi riêng, AutoCAD
        //      không chuyển phím vào; ô trên palette thì gõ được như Đổi tên layer). Chuột phải › Tên… / Mã… / Mật độ… / Góc… → ô hiện trên chính ô vật liệu.
        public const string FieldName = "Name";
        public const string FieldCode = "Code";
        public const string FieldSpacing = "Spacing";
        public const string FieldAngle = "Angle";

        public ICommand EditNameCommand { get; }

        public ICommand EditCodeCommand { get; }

        public ICommand EditSpacingCommand { get; }

        public ICommand EditAngleCommand { get; }

        /// <summary>Ô đang sửa trên ô vật liệu ("" = không sửa).</summary>
        public string EditField
        {
            get => _editField;
            private set
            {
                if (SetProperty(ref _editField, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(IsEditing));
                    OnPropertyChanged(nameof(IsEditingNumber));
                    OnPropertyChanged(nameof(EditLabel));
                    OnPropertyChanged(nameof(EditUnit));
                }
            }
        }

        public bool IsEditing => _editField.Length > 0;

        /// <summary>Đang sửa ô số (Mật độ / Góc) — chữ căn phải.</summary>
        public bool IsEditingNumber => _editField == FieldSpacing || _editField == FieldAngle;

        public string EditLabel => _editField == FieldName ? "Tên" : _editField == FieldCode ? "Mã" : _editField == FieldSpacing ? "Mật độ" : _editField == FieldAngle ? "Góc" : string.Empty;

        public string EditUnit => _editField == FieldSpacing ? "mm" : _editField == FieldAngle ? "°" : string.Empty;

        /// <summary>Chữ đang gõ (chưa ghi tới khi Enter / bấm ra ngoài).</summary>
        public string EditText { get => _editText; set => SetProperty(ref _editText, value ?? string.Empty); }

        public void BeginEdit(string field)
        {
            EditText = field == FieldName ? Name : field == FieldCode ? Code : field == FieldSpacing ? TileFieldInput.Format(_hatchSpacing)
                : field == FieldAngle ? TileFieldInput.Format(_hatchAngle) : string.Empty;
            EditField = field;
        }

        /// <summary>Enter / bấm ra ngoài: ghi ô đang sửa. Số sai → giữ số cũ, trả false (tab báo).</summary>
        public bool CommitEdit()
        {
            string field = _editField;
            string text = _editText.Trim();
            EditField = string.Empty;
            switch (field)
            {
                case FieldName:
                    if (text.Length > 0)
                    {
                        Name = text;
                    }

                    return true;
                case FieldCode:
                    Code = text;
                    return true;
                case FieldSpacing:
                    if (TileFieldInput.TrySpacing(text, out double spacing))
                    {
                        HatchSpacing = spacing;
                        return true;
                    }

                    return false;
                case FieldAngle:
                    if (TileFieldInput.TryAngle(text, out double angle))
                    {
                        HatchAngle = angle;
                        return true;
                    }

                    return false;
                default:
                    return true;
            }
        }

        public void CancelEdit() => EditField = string.Empty;

        public MaterialDefinition ToModel() =>
            new MaterialDefinition(Id, Name.Trim(), Code, Hatch, _hatchScale) { HatchSpacing = _hatchSpacing, HatchAngle = _hatchAngle, LayerId = _layerId, Color = _color };

        private double _hatchAngle;
        private string _editField = string.Empty;
        private string _editText = string.Empty;
        private string _layerId;
        private short _color;
        private short _layerColor;
        private string _layerText = string.Empty;
        private IReadOnlyList<MaterialLayerChoice> _layerChoices = Array.Empty<MaterialLayerChoice>();
    }

    /// <summary>Một dòng menu con chuột phải › Layer của ô vật liệu.</summary>
    public sealed class MaterialLayerChoice
    {
        public MaterialLayerChoice(string label, bool isChecked, ICommand command)
        {
            Label = label;
            IsChecked = isChecked;
            Command = command;
        }

        public string Label { get; }

        public bool IsChecked { get; }

        public ICommand Command { get; }
    }

    /// <summary>Một dòng bảng "Danh sách loại cửa" (Tên | Ký hiệu | Kiểu ký hiệu vẽ).</summary>
    public sealed class DoorTypeRowViewModel : RowViewModel
    {
        /// <summary>Lựa chọn cho cột "Kiểu" (spec opening.md).</summary>
        public static readonly IReadOnlyList<Option> SymbolOptions = new[]
        {
            new Option(DoorSymbol.Door1, DoorSymbol.Label(DoorSymbol.Door1)),
            new Option(DoorSymbol.Door2, DoorSymbol.Label(DoorSymbol.Door2)),
            new Option(DoorSymbol.Door4, DoorSymbol.Label(DoorSymbol.Door4)),
            new Option(DoorSymbol.Sliding, DoorSymbol.Label(DoorSymbol.Sliding)),
            new Option(DoorSymbol.Window, DoorSymbol.Label(DoorSymbol.Window)),
            new Option(DoorSymbol.Glass, DoorSymbol.Label(DoorSymbol.Glass)),
            new Option(DoorSymbol.Hole, DoorSymbol.Label(DoorSymbol.Hole)),
        };

        private string _name;
        private string _code;
        private string _symbol;

        public DoorTypeRowViewModel(DoorTypeDefinition source, Action onChanged)
            : base(onChanged)
        {
            Id = source.Id;
            _name = source.Name;
            _code = source.Code;
            _symbol = DoorSymbol.Normalize(source.Symbol, source.Id);
        }

        public string Id { get; }

        public string Name { get => _name; set => Set(ref _name, value ?? string.Empty); }

        public string Code { get => _code; set => Set(ref _code, (value ?? string.Empty).Trim().ToUpperInvariant()); }

        public string Symbol { get => _symbol; set => Set(ref _symbol, DoorSymbol.Normalize(value, Id)); }

        public DoorTypeDefinition ToModel() => new DoorTypeDefinition(Id, Name.Trim(), Code, Symbol);
    }

    /// <summary>Một dòng bảng "Layer &amp; màu". Bấm ô màu → <see cref="PickColorCommand"/>.</summary>
    public sealed class LayerRowViewModel : RowViewModel
    {
        private readonly LayerDefinition _source;
        private string _layer;
        private short _color;

        public LayerRowViewModel(LayerDefinition source, IColorPicker colorPicker, Action onChanged)
            : base(onChanged)
        {
            _source = source.Clone(); // giữ màu RGB / kiểu nét / độ dày / trong suốt (bảng layer công ty) khi Lưu
            Id = source.Id;
            Name = source.Name;
            _layer = source.Layer;
            _color = source.Color;
            PickColorCommand = new RelayCommand(() =>
            {
                short? picked = colorPicker.Pick(Color);
                if (picked.HasValue)
                {
                    Color = picked.Value;
                }
            });
        }

        public string Id { get; }

        /// <summary>Tên đối tượng: "Tim tường" (không sửa).</summary>
        public string Name { get; }

        public string Layer
        {
            get => _layer;
            set
            {
                if (Set(ref _layer, (value ?? string.Empty).Trim()))
                {
                    OnPropertyChanged(nameof(ShortName));
                }
            }
        }

        /// <summary>Tên ngắn trên ô layer kiểu C (bỏ tiền tố "A_"): A_Wall → Wall.</summary>
        public string ShortName => _layer.StartsWith("A_", StringComparison.OrdinalIgnoreCase) && _layer.Length > 2 ? _layer.Substring(2) : _layer;

        /// <summary>Nét đứt (kiểu nét khác Continuous) — ô layer kiểu C vẽ vạch đứt.</summary>
        public bool IsDashed => !string.IsNullOrWhiteSpace(_source.Linetype) && !string.Equals(_source.Linetype, "Continuous", StringComparison.OrdinalIgnoreCase);

        /// <summary>Chú thích rê chuột ô layer: đối tượng · layer · kiểu nét; bấm = gán cho đối tượng đang chọn.</summary>
        public string Tip => Name + " — " + _layer + " · " + StyleText + "\nBấm: đưa đối tượng đang chọn vào layer này";

        public short Color { get => _color; set => Set(ref _color, value); }

        /// <summary>Kiểu nét (bảng sửa layer — chuột phải ô, 17/12); rỗng = Continuous.</summary>
        public string Linetype
        {
            get => string.IsNullOrWhiteSpace(_source.Linetype) ? "Continuous" : _source.Linetype;
            set
            {
                string text = (value ?? string.Empty).Trim();
                string stored = LayerStyles.LinetypeToLoad(text) ?? string.Empty;
                if (string.Equals(stored, _source.Linetype, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                _source.Linetype = stored;
                _source.StyleSet = true; // Áp chuẩn đặt cả giá trị mặc định (Continuous / Mặc định / 0 %)
                OnStyleChanged(nameof(Linetype));
            }
        }

        /// <summary>Độ dày nét in, 1/100 mm; âm = mặc định.</summary>
        public int LineWeight
        {
            get => _source.LineWeight;
            set
            {
                int weight = LayerStyles.NearestLineWeight(value);
                if (weight == _source.LineWeight)
                {
                    return;
                }

                _source.LineWeight = weight;
                _source.StyleSet = true; // Áp chuẩn đặt cả giá trị mặc định (Continuous / Mặc định / 0 %)
                OnStyleChanged(nameof(LineWeight));
            }
        }

        /// <summary>Độ trong suốt 0–90 (%).</summary>
        public int Transparency
        {
            get => _source.Transparency;
            set
            {
                int percent = LayerStyles.ClampTransparency(value);
                if (percent == _source.Transparency)
                {
                    return;
                }

                _source.Transparency = percent;
                _source.StyleSet = true; // Áp chuẩn đặt cả giá trị mặc định (Continuous / Mặc định / 0 %)
                OnStyleChanged(nameof(Transparency));
            }
        }

        private void OnStyleChanged(string name)
        {
            OnPropertyChanged(name);
            OnPropertyChanged(nameof(IsDashed));
            OnPropertyChanged(nameof(StyleText));
            OnPropertyChanged(nameof(Tip));
            NotifyChanged();
        }

        public ICommand PickColorCommand { get; }

        /// <summary>Kiểu nét · độ dày · trong suốt — chữ mờ trên chú thích rê chuột ô Layer.</summary>
        public string StyleText
        {
            get
            {
                string linetype = string.IsNullOrWhiteSpace(_source.Linetype) ? "Continuous" : _source.Linetype;
                string weight = _source.LineWeight < 0 ? "Default" : (_source.LineWeight / 100.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " mm";
                string color = string.IsNullOrWhiteSpace(_source.TrueColor) ? string.Empty : " · RGB " + _source.TrueColor;
                string transparency = _source.Transparency > 0 ? " · trong suốt " + _source.Transparency + "%" : string.Empty;
                return linetype + " · " + weight + color + transparency;
            }
        }

        /// <summary>Đổi màu ACI trên tab → bỏ màu RGB (người dùng đã chọn màu khác); thuộc tính khác giữ nguyên.</summary>
        public LayerDefinition ToModel()
        {
            LayerDefinition model = _source.Clone();
            model.Layer = Layer;
            if (Color != _source.Color)
            {
                model.Color = Color;
                model.TrueColor = string.Empty;
            }

            return model;
        }
    }

    /// <summary>Lựa chọn cho ComboBox: giá trị lưu + chữ hiển thị.</summary>
    public sealed class Option
    {
        public Option(string value, string text)
        {
            Value = value;
            Text = text;
        }

        public string Value { get; }

        public string Text { get; }
    }

    /// <summary>Một dòng nhóm "Quy tắc đặt tên" (spec naming-rules.md).</summary>
    public sealed class NamingRuleRowViewModel : RowViewModel
    {
        public static readonly IReadOnlyList<Option> GroupingOptions = new[]
        {
            new Option(NamingGrouping.SameSize, "Cùng cỡ chung tên"),
            new Option(NamingGrouping.EachUnique, "Mỗi cái một tên"),
        };

        public static readonly IReadOnlyList<Option> OrderOptions = new[]
        {
            new Option(NamingOrder.LeftRightTopBottom, "Trái → phải, trên → dưới"),
            new Option(NamingOrder.TopBottomLeftRight, "Trên → dưới, trái → phải"),
            new Option(NamingOrder.Size, "Theo kích thước"),
            new Option(NamingOrder.SelectionOrder, "Theo thứ tự chọn"),
        };

        private readonly NamingRule _source;
        private string _prefix;
        private int _startNumber;
        private string _grouping;
        private string _order;
        private string _instanceFormat;

        public NamingRuleRowViewModel(NamingRule source, Action onChanged)
            : base(onChanged)
        {
            _source = source;
            _prefix = source.Prefix;
            _startNumber = source.StartNumber;
            _grouping = source.Grouping;
            _order = source.Order;
            _instanceFormat = source.InstanceFormat;
        }

        public string ObjectType => _source.ObjectType;

        public string ObjectTypeText
        {
            get
            {
                switch (_source.ObjectType)
                {
                    case NamingObjectTypes.Wall:
                        return "Tường";
                    case NamingObjectTypes.Opening:
                        return "Cửa / lỗ mở";
                    case NamingObjectTypes.Component:
                        return "Cấu kiện";
                    default:
                        return _source.ObjectType;
                }
            }
        }

        public string Prefix { get => _prefix; set => Set(ref _prefix, value ?? string.Empty); }

        public int StartNumber { get => _startNumber; set => Set(ref _startNumber, value); }

        public string Grouping { get => _grouping; set => Set(ref _grouping, value ?? NamingGrouping.SameSize); }

        public string Order { get => _order; set => Set(ref _order, value ?? NamingOrder.LeftRightTopBottom); }

        public string InstanceFormat { get => _instanceFormat; set => Set(ref _instanceFormat, value ?? "{name}"); }

        public NamingRule ToModel() => new NamingRule
        {
            ObjectType = _source.ObjectType,
            Prefix = Prefix,
            StartNumber = StartNumber,
            Grouping = Grouping,
            Order = Order,
            InstanceFormat = InstanceFormat,
            KeepLockedNames = _source.KeepLockedNames,
        };
    }
}
