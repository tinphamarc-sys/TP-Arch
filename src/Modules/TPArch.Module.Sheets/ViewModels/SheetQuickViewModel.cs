using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Sheets.ViewModels
{
    /// <summary>Một lựa chọn trong ô của mini panel khung tên.</summary>
    public sealed class SheetChoice
    {
        public SheetChoice(string id, string label)
        {
            Id = id;
            Label = label;
        }

        public string Id { get; }

        public string Label { get; }

        public override string ToString() => Label;
    }

    /// <summary>Nút mắt một phần của hình (R3 — tag phòng, cos): bấm đổi ngay, báo <see cref="SheetQuickViewModel.ToggleChanged"/>.</summary>
    public sealed class SheetToggleViewModel : ObservableObject
    {
        private bool _on;

        public SheetToggleViewModel(string id, string label, bool on, Action<SheetToggleViewModel> changed)
        {
            Id = id;
            Label = label;
            _on = on;
            ToggleCommand = new RelayCommand(() =>
            {
                _on = !_on; // đổi ngay (bấm liên tiếp trước khi lệnh chạy vẫn đúng)
                OnPropertyChanged(nameof(On));
                OnPropertyChanged(nameof(Tip));
                OnPropertyChanged(nameof(State));
                changed(this);
            });
        }

        public string Id { get; }

        public string Label { get; }

        public bool On => _on;

        public string Tip => (_on ? "Ẩn " : "Hiện ") + Label.ToLowerInvariant() + " trên hình";

        /// <summary>Chữ mờ cạnh nút: đang hiện / đang ẩn.</summary>
        public string State => _on ? "Đang hiện" : "Đang ẩn";

        public System.Windows.Input.ICommand ToggleCommand { get; }
    }

    /// <summary>
    /// Mini panel khung bản vẽ (B6b, người dùng chốt 16/11): Khổ / Hướng / Tỷ lệ riêng bản vẽ đó + "Tự" (hình có cách tự chọn — bộ triển khai). Đổi ô = áp ngay
    /// (<see cref="Changed"/> → lệnh <c>TPA_SHEET_SETUP</c>). Không gọi AutoCAD.
    /// </summary>
    public sealed class SheetQuickViewModel : ObservableObject
    {
        /// <summary>Tỷ lệ chọn được (dãy chuẩn triển khai + 1:150, 1:200 cho mặt bằng tầng).</summary>
        public static readonly IReadOnlyList<double> ScaleValues = LevelScales.SheetScales;

        private SheetChoice _paper;
        private bool _landscape = true;
        private SheetChoice _scale;
        private bool _auto;
        private bool _canAuto;
        private string _hint = string.Empty;
        private bool _loading;

        public SheetQuickViewModel()
        {
            Papers = new ObservableCollection<SheetChoice>(SheetPapers.All.Select(p => new SheetChoice(p, p)));
            Scales = new ObservableCollection<SheetChoice>(ScaleValues.Select(ScaleChoice));
            _paper = Papers[1];
            _scale = Scales[3];
        }

        /// <summary>Người dùng đổi một ô (không phát khi đang nạp).</summary>
        public event EventHandler? Changed;

        /// <summary>Người dùng bấm nút mắt (id, đang hiện).</summary>
        public event EventHandler<(string Id, bool On)>? ToggleChanged;

        /// <summary>Người dùng chọn Tỷ lệ hình (mẫu số; 0 = theo khung).</summary>
        public event EventHandler<double>? ViewScaleChanged;

        private bool _canViewScale;
        private SheetChoice? _viewScale;

        /// <summary>Ô Tỷ lệ hình (R3b): "Theo khung" + dãy tỷ lệ.</summary>
        public ObservableCollection<SheetChoice> ViewScales { get; } = new ObservableCollection<SheetChoice>();

        public bool CanViewScale
        {
            get => _canViewScale;
            private set
            {
                if (SetProperty(ref _canViewScale, value))
                {
                    OnPropertyChanged(nameof(ShowViewScale));
                }
            }
        }

        public SheetChoice? SelectedViewScale
        {
            get => _viewScale;
            set
            {
                if (value != null && SetProperty(ref _viewScale, value) && !_loading)
                {
                    ViewScaleChanged?.Invoke(this, double.Parse(value.Id, CultureInfo.InvariantCulture));
                }
            }
        }

        /// <summary>Nạp ô Tỷ lệ hình (không phát sự kiện).</summary>
        public void LoadViewScale(bool can, double scale)
        {
            _loading = true;
            try
            {
                if (ViewScales.Count == 0)
                {
                    ViewScales.Add(new SheetChoice("0", "Theo khung"));
                    foreach (double s in ScaleValues)
                    {
                        ViewScales.Add(ScaleChoice(s));
                    }
                }

                CanViewScale = can;
                SheetChoice? same = ViewScales.FirstOrDefault(c => Math.Abs(double.Parse(c.Id, CultureInfo.InvariantCulture) - (scale > 0 ? scale : 0)) < 1e-6);
                if (same is null)
                {
                    same = ScaleChoice(scale);
                    int at = 1 + ViewScales.Skip(1).TakeWhile(c => double.Parse(c.Id, CultureInfo.InvariantCulture) < scale).Count(); // "Theo khung" giữ đầu, tỷ lệ tăng dần
                    ViewScales.Insert(at, same);
                }

                SelectedViewScale = same;
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>Nút ẩn / hiện riêng của hình trong khung (R3); rỗng = không hiện hàng.</summary>
        public ObservableCollection<SheetToggleViewModel> Toggles { get; } = new ObservableCollection<SheetToggleViewModel>();

        public bool HasToggles => Toggles.Count > 0;

        /// <summary>Nạp nút mắt của hình (không phát sự kiện).</summary>
        public void LoadToggles(IEnumerable<(string Id, string Label, bool On)> toggles)
        {
            Toggles.Clear();
            foreach ((string id, string label, bool on) in toggles ?? Enumerable.Empty<(string, string, bool)>())
            {
                Toggles.Add(new SheetToggleViewModel(id, label, on, t => ToggleChanged?.Invoke(this, (t.Id, t.On))));
            }

            OnPropertyChanged(nameof(HasToggles));
            OnPropertyChanged(nameof(ShowToggles));
        }

        public ObservableCollection<SheetChoice> Papers { get; }

        public ObservableCollection<SheetChoice> Scales { get; }

        public SheetChoice SelectedPaper
        {
            get => _paper;
            set
            {
                if (value != null && SetProperty(ref _paper, value))
                {
                    Raise();
                }
            }
        }

        public bool IsLandscape
        {
            get => _landscape;
            set
            {
                if (SetProperty(ref _landscape, value))
                {
                    OnPropertyChanged(nameof(IsPortrait));
                    Raise();
                }
            }
        }

        public bool IsPortrait
        {
            get => !_landscape;
            set => IsLandscape = !value;
        }

        public SheetChoice SelectedScale
        {
            get => _scale;
            set
            {
                if (value != null && SetProperty(ref _scale, value))
                {
                    Raise();
                }
            }
        }

        /// <summary>Hình tự chọn khổ / tỷ lệ (ô khổ, hướng, tỷ lệ mờ).</summary>
        public bool Auto
        {
            get => _auto;
            set
            {
                if (SetProperty(ref _auto, value))
                {
                    OnPropertyChanged(nameof(Manual));
                    Raise();
                }
            }
        }

        public bool Manual => !_auto;

        public bool CanAuto
        {
            get => _canAuto;
            private set
            {
                if (SetProperty(ref _canAuto, value))
                {
                    OnPropertyChanged(nameof(ShowAuto));
                }
            }
        }

        private bool _inRow;

        /// <summary>Ô Khoảng cách khung + nút Sắp xếp hàng (27/11) — khung thuộc một hàng (bộ triển khai mỗi hình một khung).</summary>
        public SheetArrangeViewModel Arrange { get; } = new SheetArrangeViewModel();

        public bool ShowArrange => !_border && _inRow;

        /// <param name="inRow">Khung thuộc hàng có từ hai khung.</param>
        public void LoadRow(bool inRow, double gap, double fallback)
        {
            _inRow = inRow;
            Arrange.Load(gap, fallback);
            OnPropertyChanged(nameof(ShowArrange));
        }

        /// <summary>Dòng nhắc vàng (hình không vừa khổ…); rỗng = ẩn.</summary>
        public string Hint
        {
            get => _hint;
            private set
            {
                if (SetProperty(ref _hint, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(HasHint));
                    OnPropertyChanged(nameof(ShowHint));
                }
            }
        }

        public bool HasHint => _hint.Length > 0;

        private bool _border;

        /// <summary>
        /// Panel VIỀN hình (bấm viền trích đoạn — người dùng 25/11: "tách riêng minitab của khung bản vẽ và của khung viền trích đoạn"): chỉ Tỷ lệ hình + nút mắt của hình.
        /// false = panel KHUNG bản vẽ: chỉ Khổ / Hướng / Tỷ lệ (+ Tự, dòng nhắc).
        /// </summary>
        public bool IsBorder
        {
            get => _border;
            set
            {
                if (SetProperty(ref _border, value))
                {
                    OnPropertyChanged(nameof(ShowFrame));
                    OnPropertyChanged(nameof(ShowViewScale));
                    OnPropertyChanged(nameof(ShowToggles));
                    OnPropertyChanged(nameof(ShowHint));
                    OnPropertyChanged(nameof(ShowAuto));
                    OnPropertyChanged(nameof(ShowArrange));
                }
            }
        }

        public bool ShowFrame => !_border;

        public bool ShowAuto => !_border && _canAuto;

        public bool ShowHint => !_border && HasHint;

        public bool ShowViewScale => (_border || _viewParts) && _canViewScale;

        public bool ShowToggles => (_border || _viewParts) && HasToggles;

        private bool _viewParts;

        /// <summary>Panel KHUNG mà hình không còn viền để bấm (ẩn nét đứt / xóa viền): hiện luôn tỷ lệ hình + nút mắt dưới các ô khung (không mất đường bật lại phần đã ẩn).</summary>
        public bool ViewPartsInFrame
        {
            get => _viewParts;
            set
            {
                if (SetProperty(ref _viewParts, value))
                {
                    OnPropertyChanged(nameof(ShowViewScale));
                    OnPropertyChanged(nameof(ShowToggles));
                }
            }
        }

        public string Paper => _paper.Id;

        public double Scale => double.Parse(_scale.Id, CultureInfo.InvariantCulture);

        /// <summary>Nạp giá trị khung đang chọn (không phát <see cref="Changed"/>).</summary>
        public void Load(string paper, bool landscape, double scale, bool auto, bool canAuto, string hint = "")
        {
            _loading = true;
            try
            {
                Hint = hint;
                SelectedPaper = PaperChoice(paper);
                IsLandscape = landscape;
                SelectedScale = ScaleOf(scale);
                CanAuto = canAuto;
                Auto = canAuto && auto;
            }
            finally
            {
                _loading = false;
            }
        }

        private static SheetChoice ScaleChoice(double s) =>
            new SheetChoice(s.ToString(CultureInfo.InvariantCulture), "1:" + s.ToString("0.##", CultureInfo.InvariantCulture));

        /// <summary>Tỷ lệ của khung; ngoài dãy (khung đặt tay 1:10, 1:500…) → thêm đúng giá trị đó, KHÔNG làm tròn (đổi hướng không lặng lẽ đổi tỷ lệ).</summary>
        private SheetChoice ScaleOf(double scale)
        {
            if (!(scale > 0))
            {
                return Scales[3];
            }

            SheetChoice? same = Scales.FirstOrDefault(s => Math.Abs(double.Parse(s.Id, CultureInfo.InvariantCulture) - scale) < 1e-6);
            if (same != null)
            {
                return same;
            }

            SheetChoice added = ScaleChoice(scale);
            int at = Scales.TakeWhile(s => double.Parse(s.Id, CultureInfo.InvariantCulture) < scale).Count();
            Scales.Insert(at, added);
            return added;
        }

        /// <summary>Khổ của khung; khổ lạ → thêm đúng khổ đó (không về A3).</summary>
        private SheetChoice PaperChoice(string paper)
        {
            SheetChoice? same = Papers.FirstOrDefault(p => string.Equals(p.Id, paper, StringComparison.OrdinalIgnoreCase));
            if (same != null || string.IsNullOrWhiteSpace(paper))
            {
                return same ?? Papers[1];
            }

            var added = new SheetChoice(paper, paper);
            Papers.Add(added);
            return added;
        }

        private void Raise()
        {
            if (!_loading)
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
