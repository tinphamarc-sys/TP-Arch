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
    }

    /// <summary>Một dòng bảng "Danh sách vật liệu".</summary>
    public sealed class MaterialRowViewModel : RowViewModel
    {
        private string _name;
        private string _code;
        private string _hatch;
        private double _hatchScale;
        private double _hatchScaleAtUnit;
        private double _drawingScale;
        private string _color;
        private string _surfaceHatch;
        private readonly MaterialDefinition _source;

        public MaterialRowViewModel(MaterialDefinition source, Action onChanged, IHatchPicker hatchPicker)
            : base(onChanged)
        {
            if (hatchPicker is null)
            {
                throw new ArgumentNullException(nameof(hatchPicker));
            }

            Id = source.Id;
            _source = source.Clone();
            _color = source.Color ?? string.Empty;
            _surfaceHatch = source.SurfaceHatch ?? string.Empty;
            _name = source.Name;
            _code = source.Code;
            _hatch = source.Hatch;
            _hatchScale = source.HatchScale;

            // Bấm MỘT LẦN vào ô Hatch → bảng chọn mẫu có ảnh xem trước.
            PickHatchCommand = new RelayCommand(() =>
            {
                string? picked = hatchPicker.Pick(Hatch);
                if (picked != null)
                {
                    Hatch = picked;
                }
            });
        }

        public string Id { get; }

        public string Name { get => _name; set => Set(ref _name, value ?? string.Empty); }

        public string Code { get => _code; set => Set(ref _code, (value ?? string.Empty).Trim().ToUpperInvariant()); }

        /// <summary>Tên mẫu hatch; rỗng = không hatch.</summary>
        public string Hatch
        {
            get => _hatch;
            set
            {
                if (Set(ref _hatch, (value ?? string.Empty).Trim().ToUpperInvariant()))
                {
                    OnPropertyChanged(nameof(HatchLabel));
                }
            }
        }

        /// <summary>Chữ hiện trong ô Hatch: tên mẫu, hoặc "(không)".</summary>
        public string HatchLabel => string.IsNullOrEmpty(_hatch) ? "(không)" : _hatch;

        public ICommand PickHatchCommand { get; }

        /// <summary>Người dùng gõ tay → ghi nhớ lại tỉ lệ gốc theo tỷ lệ bản vẽ hiện tại.</summary>
        public double HatchScale
        {
            get => _hatchScale;
            set
            {
                if (Set(ref _hatchScale, value))
                {
                    RememberDrawingScale(_drawingScale);
                }
            }
        }

        /// <summary>
        /// Ghi nhớ tỉ lệ hatch ứng với tỷ lệ bản vẽ <paramref name="drawingScale"/> (gọi khi nạp cài đặt / người dùng gõ tay).
        /// Tính từ giá trị GỐC này mỗi lần đổi tỷ lệ → đổi qua lại nhiều lần không bị sai số dồn.
        /// </summary>
        public void RememberDrawingScale(double drawingScale)
        {
            _drawingScale = drawingScale;
            _hatchScaleAtUnit = drawingScale > 0 ? _hatchScale / drawingScale : 0;
        }

        /// <summary>Tỷ lệ bản vẽ đổi → tỉ lệ hatch đổi tỉ lệ thuận (SettingsRules.HatchScaleFor).</summary>
        public void ApplyDrawingScale(double drawingScale)
        {
            if (!(drawingScale > 0) || !(_hatchScaleAtUnit > 0))
            {
                return;
            }

            // Giữ nguyên _hatchScaleAtUnit (không ghi nhớ lại) để đổi qua lại nhiều lần không dồn sai số làm tròn.
            _drawingScale = drawingScale;
            Set(ref _hatchScale, SettingsRules.HatchScaleFor(_hatchScaleAtUnit, drawingScale), nameof(HatchScale));
        }

        /// <summary>Màu trong mô hình 3D "#RRGGBB" (chặng M6); rỗng = mặc định.</summary>
        public string Color { get => _color; set => Set(ref _color, (value ?? string.Empty).Trim().ToUpperInvariant()); }

        /// <summary>Hatch bề mặt trên mặt đứng / khai triển (gõ tên mẫu AutoCAD; rỗng = không).</summary>
        public string SurfaceHatch { get => _surfaceHatch; set => Set(ref _surfaceHatch, (value ?? string.Empty).Trim().ToUpperInvariant()); }

        public MaterialDefinition ToModel()
        {
            MaterialDefinition model = _source.Clone();
            model.Id = Id;
            model.Name = Name.Trim();
            model.Code = Code;
            model.Hatch = Hatch;
            model.HatchScale = HatchScale;
            model.Color = Color;
            model.SurfaceHatch = SurfaceHatch;
            if (model.SurfaceHatch.Length > 0 && !(model.SurfaceHatchScale > 0))
            {
                model.SurfaceHatchScale = 1;
            }

            return model;
        }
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
        private string _layer;
        private short _color;

        public LayerRowViewModel(LayerDefinition source, IColorPicker colorPicker, Action onChanged)
            : base(onChanged)
        {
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

        public string Layer { get => _layer; set => Set(ref _layer, (value ?? string.Empty).Trim()); }

        public short Color { get => _color; set => Set(ref _color, value); }

        public ICommand PickColorCommand { get; }

        public LayerDefinition ToModel() => new LayerDefinition(Id, Name, Layer, Color);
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
            new Option(NamingGrouping.SameSize, "Cùng kích thước chung tên"),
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
