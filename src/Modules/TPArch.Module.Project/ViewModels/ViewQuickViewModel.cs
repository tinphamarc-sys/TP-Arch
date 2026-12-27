using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Figures;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một mặt bằng đã quét trên bảng nhỏ: bấm bật / tắt cho hình đang chọn.</summary>
    public sealed class ViewPlanItem : ObservableObject
    {
        private readonly Action<string, bool> _pick;
        private readonly string _id;
        private bool _isOn;

        public ViewPlanItem(ViewPlanChoice plan, Action<string, bool> pick)
        {
            _id = plan.Id;
            _isOn = plan.On;
            _pick = pick;
            Name = plan.Name;
        }

        public string Name { get; }

        public bool IsOn
        {
            get => _isOn;
            set
            {
                if (SetProperty(ref _isOn, value))
                {
                    _pick(_id, value);
                }
            }
        }
    }

    /// <summary>
    /// Bảng nhỏ "Khung nhìn" (spec docs/specs/project/view-panel.md): đường cắt, mặt cắt, mặt đứng, vùng trích, trích đoạn. Chữ và kích thước gõ ngay trên hình, tỷ lệ, bật tắt lớp,
    /// lật, đến nửa kia, xóa cả cặp. Không gọi AutoCAD: mỗi ô đổi = một <see cref="ViewFramePatch"/>, bên host gửi lệnh.
    /// </summary>
    public sealed class ViewQuickViewModel : ObservableObject
    {
        private readonly IReadOnlyList<ScaleItem> _sectionScales, _detailScales;
        private ViewPanelInfo? _info;
        private bool _loading, _canGoto, _onFrame, _solids, _axes, _levels, _dims;
        private string _scale = string.Empty, _title = string.Empty;

        public ViewQuickViewModel()
        {
            _sectionScales = ScaleItem.List(ViewPanelInfo.SectionScales, PickScale);
            _detailScales = ScaleItem.List(ViewPanelInfo.DetailScales, PickScale);
            FlipCommand = new RelayCommand(() => Raise(new ViewFramePatch { Flip = true }));
            FreshCommand = new RelayCommand(() => Raise(new ViewFramePatch { Fresh = true }));
            ToolTextsCommand = new RelayCommand(() => Raise(new ViewFramePatch { ToolTexts = true }));
            GotoCommand = new RelayCommand(() => GotoRequested?.Invoke(this, EventArgs.Empty));
            DrawCommand = new RelayCommand(() => DrawRequested?.Invoke(this, EventArgs.Empty));
            DeleteCommand = new RelayCommand(() => DeleteRequested?.Invoke(this, EventArgs.Empty));
        }

        public event EventHandler<ViewFramePatch>? Changed;

        public event EventHandler? GotoRequested;

        public event EventHandler? DrawRequested;

        public event EventHandler? DeleteRequested;

        public ICommand FlipCommand { get; }

        public ICommand GotoCommand { get; }

        public ICommand DrawCommand { get; }

        public ICommand DeleteCommand { get; }

        /// <summary>Vẽ lại từ đầu, bỏ nét người dùng sửa trong khối.</summary>
        public ICommand FreshCommand { get; }

        /// <summary>Bỏ chữ gõ riêng.</summary>
        public ICommand ToolTextsCommand { get; }

        /// <summary>Nút "Áp cho N mặt cắt khác".</summary>
        public SpreadOffer Spread { get; } = new SpreadOffer();

        /// <summary>Hình đường cắt / vùng trích, chữ và số gõ thẳng trên đó.</summary>
        public Figure? Figure { get; private set; }

        /// <summary>Thay đổi đang báo là chữ, số vừa gõ trên hình (không phải bấm nút).</summary>
        public bool IsTyping { get; private set; }

        public bool HasFigure => Figure != null;

        public bool HasFrame => _info?.HasFrame == true;

        /// <summary>Đúng một cặp, hình còn trên bản vẽ: có ô tên.</summary>
        public bool HasTitle => HasFrame && _info?.Count == 1;

        /// <summary>Mặt cắt, mặt đứng: có cấu kiện và cos để bật tắt; trích đoạn chỉ có trục và dim.</summary>
        public bool IsSection => _info?.IsDetail == false;

        public bool CanFlip => IsSection && _info!.Count == 1 && _info.HasSymbol;

        public bool CanGoto => _canGoto;

        public string GotoTip => "Đến " + (_onFrame ? _info?.SymbolName : _info?.FrameName);

        public string DeleteTip => _info is null ? string.Empty : _info.HasSymbol && _info.HasFrame ? $"Xóa {_info.SymbolName} và hình" : "Xóa";

        /// <summary>Cặp đang thiếu một nửa: nút vẽ nửa đó.</summary>
        public bool CanDraw => _info?.Count == 1 && _info.HasSymbol != _info.HasFrame;

        public string DrawText => _info is null ? string.Empty : _info.HasFrame ? "Vẽ lại " + _info.SymbolName : "Vẽ " + _info.FrameName;

        public IReadOnlyList<ScaleItem> ScalePresets => _info?.IsDetail == true ? _detailScales : _sectionScales;

        /// <summary>Tỷ lệ gõ tự do: "50", "1/75", "1:20". Trống = các hình đang chọn khác nhau.</summary>
        public string Scale
        {
            get => _scale;
            set
            {
                if (_loading || string.Equals(_scale, value ?? string.Empty, StringComparison.Ordinal))
                {
                    return;
                }

                if (DoorTagRules.ParseScale(value) is double scale)
                {
                    _scale = DoorTagRules.ScaleText(scale);
                    ScaleItem.Sync(ScalePresets, scale);
                    Raise(new ViewFramePatch { Scale = scale });
                }
                else
                {
                    TPArch.UI.Feedback.Toasts.Warning("Tỷ lệ dạng 1/50 hoặc 50", "view.panel");
                }

                OnPropertyChanged(nameof(Scale)); // gõ sai → chữ cũ
            }
        }

        public bool Solids
        {
            get => _solids;
            set => Switch(ref _solids, value, nameof(Solids), new ViewFramePatch { Solids = value });
        }

        public bool Axes
        {
            get => _axes;
            set => Switch(ref _axes, value, nameof(Axes), new ViewFramePatch { Axes = value });
        }

        public bool Levels
        {
            get => _levels;
            set => Switch(ref _levels, value, nameof(Levels), new ViewFramePatch { Levels = value });
        }

        public bool Dims
        {
            get => _dims;
            set => Switch(ref _dims, value, nameof(Dims), new ViewFramePatch { Dims = value });
        }

        /// <summary>Tên người dùng đặt; trống = tên tool tự đặt (<see cref="AutomaticTitle"/>).</summary>
        public string Title
        {
            get => _title;
            set
            {
                if (SetProperty(ref _title, (value ?? string.Empty).Trim()) && !_loading)
                {
                    OnPropertyChanged(nameof(ShowsAutomatic));
                    Raise(new ViewFramePatch { Title = _title });
                }
            }
        }

        public string AutomaticTitle => _info?.Automatic ?? string.Empty;

        public bool ShowsAutomatic => _title.Length == 0;

        public IReadOnlyList<ViewPlanItem> Plans { get; private set; } = Array.Empty<ViewPlanItem>();

        public bool HasPlans => Plans.Count > 0;

        public bool HasOwnTexts => _info?.OwnTexts == true;

        /// <summary>Số vừa gõ trên hình.</summary>
        public void SetNumber(string key, double? value)
        {
            if (value is double number && number > 0)
            {
                Type(Figure?.With(key, number), key == ViewFigureKeys.Length ? new ViewFramePatch { Length = number }
                    : key == ViewFigureKeys.Width ? new ViewFramePatch { Width = number } : new ViewFramePatch { Height = number });
            }
        }

        /// <summary>Chữ vừa gõ trên hình.</summary>
        public void SetLabel(string key, string text) =>
            Type(Figure?.With(key, text), key == ViewFigureKeys.End ? new ViewFramePatch { End = text } : new ViewFramePatch { Start = text });

        /// <param name="shown">Hình hiện ngay chữ vừa gõ trong lúc bản vẽ đang vẽ lại.</param>
        private void Type(Figure? shown, ViewFramePatch patch)
        {
            Figure = shown;
            OnPropertyChanged(nameof(Figure));
            IsTyping = true;
            try
            {
                Raise(patch);
            }
            finally
            {
                IsTyping = false;
            }
        }

        /// <param name="canGoto">Nửa kia còn trên bản vẽ.</param>
        /// <param name="onFrame">Đang chọn hình (không phải ký hiệu trên mặt bằng).</param>
        internal void Load(ViewPanelInfo info, bool canGoto, bool onFrame)
        {
            _loading = true;
            try
            {
                (_info, _canGoto, _onFrame) = (info, canGoto, onFrame);
                Figure = info.Figure;
                _scale = info.Scale is double scale ? DoorTagRules.ScaleText(scale) : string.Empty;
                ScaleItem.Sync(ScalePresets, info.Scale);
                (_solids, _axes, _levels, _dims) = (info.Solids == true, info.Axes == true, info.Levels == true, info.Dims == true);
                _title = info.Title;
                Plans = info.Plans.Select(p => new ViewPlanItem(p, (id, on) => Raise(new ViewFramePatch { Plan = id, PlanOn = on }))).ToList();
                OnPropertyChanged(string.Empty); // nạp lại mọi ô
            }
            finally
            {
                _loading = false;
            }
        }

        private void PickScale(double value) => Scale = DoorTagRules.ScaleText(value);

        private void Switch(ref bool field, bool value, string name, ViewFramePatch patch)
        {
            if (SetProperty(ref field, value, name) && !_loading)
            {
                Raise(patch);
            }
        }

        private void Raise(ViewFramePatch patch)
        {
            if (!_loading)
            {
                Changed?.Invoke(this, patch);
            }
        }
    }
}
