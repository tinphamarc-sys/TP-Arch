using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>
    /// Mini panel CỬA của nền đối tác (đợt 2b, spec partner-base): bấm một cửa trên hình triển khai → loại (Cửa đi / Cửa sổ / Bỏ), cao, bậu, Đồng bộ (sửa cả mẫu block) |
    /// Riêng (chỉ ô này). Ô cửa bấm 2 mép: không có Đồng bộ / Riêng, "Bỏ" = xóa ô. Đổi ô = áp ngay (lệnh). Không gọi AutoCAD.
    /// </summary>
    public sealed class PartnerOpeningQuickViewModel : ObservableObject
    {
        private bool _loading;
        private string _kind = PartnerOpeningType.Door;
        private string _height = string.Empty;
        private string _sill = string.Empty;
        private string _goodHeight = string.Empty;
        private string _goodSill = string.Empty;
        private string _width = string.Empty;
        private string _goodWidth = string.Empty;
        private bool _own;
        private bool _manual;
        private bool _xref;
        private string _code = string.Empty;
        private bool _lintelTop = true;
        private bool _lintelBottom;
        private OpeningStyle _style = new OpeningStyle();

        public PartnerOpeningQuickViewModel()
        {
            DeleteCommand = new RelayCommand(() => Raise(new PartnerOpeningPatch { Kind = PartnerOpeningType.Skip }));
            Build.Committed += (_, text) => Raise(new PartnerOpeningPatch { Construction = text, BuildCode = _code });
            PickSampleCommand = new RelayCommand((object? arg) =>
            {
                if (!_loading && arg is string view)
                {
                    SampleRequested?.Invoke(this, view);
                }
            });
            TransformSampleCommand = new RelayCommand((object? arg) =>
            {
                // Tham số "mặt|phép" (vd. "md|flipx") — xoay / lật mẫu đang có, không phải chọn lại (người dùng 30/11).
                if (arg is string text && text.Split('|') is string[] parts && parts.Length == 2)
                {
                    Raise(new PartnerOpeningPatch { SampleView = parts[0], SampleTransform = parts[1] });
                }
            });
            OpenSourceCommand = new RelayCommand(() => SourceRequested?.Invoke(this, EventArgs.Empty));
            SaveToLibraryCommand = new RelayCommand(() => SaveRequested?.Invoke(this, EventArgs.Empty), () => CanSaveSample);
            ClearSampleCommand = new RelayCommand((object? arg) =>
            {
                if (arg is string view)
                {
                    Raise(new PartnerOpeningPatch { SampleView = view, Sample = null });
                }
            });
        }

        public event EventHandler<PartnerOpeningPatch>? Changed;

        /// <summary>Bấm ô mẫu một mặt (<see cref="DoorViewKind"/>) → lệnh quét nét mẫu trên bản vẽ (spec walls/door-views.md).</summary>
        public event EventHandler<string>? SampleRequested;

        /// <summary>Tham số = mặt cửa ("mb" / "md" / "mc").</summary>
        public ICommand PickSampleCommand { get; }

        public ICommand ClearSampleCommand { get; }

        /// <summary>Mẫu đã lưu trong thư viện cá nhân (có mẫu 3 mặt) — chọn = áp cả 3 mặt cho cửa này (theo Đồng bộ / Riêng).</summary>
        public System.Collections.ObjectModel.ObservableCollection<TPArch.Core.Abstractions.DoorLibraryEntry> LibraryModels { get; } =
            new System.Collections.ObjectModel.ObservableCollection<TPArch.Core.Abstractions.DoorLibraryEntry>();

        private TPArch.Core.Abstractions.DoorLibraryEntry? _libraryModel;

        public TPArch.Core.Abstractions.DoorLibraryEntry? SelectedLibraryModel
        {
            get => _libraryModel;
            set
            {
                if (SetProperty(ref _libraryModel, value) && value != null && !_loading)
                {
                    LibraryPicked?.Invoke(this, value.Id);
                }
            }
        }

        public bool HasLibrary => LibraryModels.Count > 0;

        /// <summary>Có ít nhất một mặt mẫu → lưu được vào thư viện.</summary>
        public bool CanSaveSample => _style.Samples.Count > 0;

        public event EventHandler<string>? LibraryPicked;

        public event EventHandler? SaveRequested;

        /// <summary>Cửa trong xref: mở tab xref sửa vị trí / bản lề.</summary>
        public event EventHandler? SourceRequested;

        public ICommand OpenSourceCommand { get; }

        /// <summary>Cửa tool nằm trong xref đã chuẩn hóa (<see cref="XrefDoorEdits"/>).</summary>
        public bool IsXref => _xref;

        /// <summary>Lựa chọn thứ ba: nền đối tác "Bỏ" (không phải cửa), xref "Ô trống".</summary>
        public string SkipText => _xref ? "Ô trống" : "Bỏ";

        public string SkipTip => _xref ? "Ô trống, không cánh" : "Không phải cửa";

        public string SharedTip => _xref ? "Mọi cửa cùng mã" : "Mọi ô cùng mẫu";

        public string OwnTip => _xref ? "Chỉ cửa này" : "Chỉ ô này";

        /// <summary>Lưu mẫu 3 mặt của cửa này vào thư viện cá nhân (dùng lại cho bản vẽ khác).</summary>
        public ICommand SaveToLibraryCommand { get; }

        /// <summary>Chi tiết vẽ đang hiện (bản chép) — lưu thư viện.</summary>
        internal OpeningStyle CurrentStyle => _style.Clone();

        internal void SetLibrary(IEnumerable<TPArch.Core.Abstractions.DoorLibraryEntry> models)
        {
            _loading = true;
            try
            {
                var list = (models ?? Enumerable.Empty<TPArch.Core.Abstractions.DoorLibraryEntry>()).ToList();
                if (!LibraryModels.SequenceEqual(list)) // mỗi lần bấm cửa: thư viện không đổi thì giữ danh sách (khỏi dựng lại ô chọn — 11/12 bấm cửa khựng)
                {
                    LibraryModels.Clear();
                    foreach (TPArch.Core.Abstractions.DoorLibraryEntry model in list)
                    {
                        LibraryModels.Add(model);
                    }
                }

                SelectedLibraryModel = null;
                OnPropertyChanged(nameof(HasLibrary));
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>Tham số "mặt|phép" (<see cref="DoorSampleTransform"/>).</summary>
        public ICommand TransformSampleCommand { get; }

        public DoorSample? PlanSample => _style.Sample(DoorViewKind.Plan);

        public DoorSample? ElevationSample => _style.Sample(DoorViewKind.Elevation);

        public DoorSample? SectionSample => _style.Sample(DoorViewKind.Section);

        public bool HasPlanSample => PlanSample != null;

        public bool HasElevationSample => ElevationSample != null;

        public bool HasSectionSample => SectionSample != null;

        /// <summary>Ô chưa có mẫu → chữ "Chọn mẫu".</summary>
        public bool NoPlanSample => PlanSample is null;

        public bool NoElevationSample => ElevationSample is null;

        public bool NoSectionSample => SectionSample is null;

        /// <summary>Vị trí mẫu trong bề dày tường (câu 5): sát mặt phía mở / giữa / sát mặt kia.</summary>
        public bool PlaceOpen
        {
            get => DoorDepthPlacement.Normalize(_style.DepthPlacement) == DoorDepthPlacement.Open;
            set => SetPlacement(value, DoorDepthPlacement.Open);
        }

        public bool PlaceCenter
        {
            get => _style.DepthPlacement == DoorDepthPlacement.Center;
            set => SetPlacement(value, DoorDepthPlacement.Center);
        }

        public bool PlaceOther
        {
            get => _style.DepthPlacement == DoorDepthPlacement.Other;
            set => SetPlacement(value, DoorDepthPlacement.Other);
        }

        /// <summary>Xóa ô cửa tự thêm (thùng rác).</summary>
        public ICommand DeleteCommand { get; }

        public bool IsManual => _manual;

        /// <summary>Ô cửa tự thêm không có "Bỏ" (xóa = thùng rác).</summary>
        public int KindColumns => _manual ? 2 : 3;

        public bool IsDoor
        {
            get => _kind == PartnerOpeningType.Door;
            set => SetKind(value, PartnerOpeningType.Door);
        }

        public bool IsWindow
        {
            get => _kind == PartnerOpeningType.Window;
            set => SetKind(value, PartnerOpeningType.Window);
        }

        public bool IsSkip
        {
            get => _kind == PartnerOpeningType.Skip;
            set => SetKind(value, PartnerOpeningType.Skip);
        }

        public bool HasSize => _xref || _kind != PartnerOpeningType.Skip;

        /// <summary>Đồng bộ | Riêng chỉ có ở ô cửa theo mẫu block.</summary>
        public bool HasScope => !_manual;

        public bool IsShared
        {
            get => !_own;
            set
            {
                if (value && _own)
                {
                    SetOwn(false);
                }
            }
        }

        public bool IsOwn
        {
            get => _own;
            set
            {
                if (value && !_own)
                {
                    SetOwn(true);
                }
            }
        }

        /// <summary>Mã ô cửa (D1…) + cao — tên gợi ý khi lưu thư viện. Mã hiện + đổi tên trên đầu panel (dòng "Mã …" đã bỏ — 09/12).</summary>
        internal string Code => _code;

        internal string HeightText => _height;

        /// <summary>
        /// Đỉnh cửa = bậu + cao (người dùng 09/12: "thêm thông số đỉnh cửa, khi đó tool tự tính toán lại cao cửa"): gõ đỉnh → cao = đỉnh − bậu (bậu giữ, như ô "Cao độ đỉnh cửa"
        /// của bảng cửa); đổi cao / bậu → đỉnh tự tính lại.
        /// </summary>
        public string Top
        {
            get => TryParse(_height, out double h) && TryParse(_sill, out double s) ? (s + h).ToString("0.#", CultureInfo.InvariantCulture) : string.Empty;
            set
            {
                if (_loading || value == Top)
                {
                    return;
                }

                if (TryParse(value ?? string.Empty, out double top) && TryParse(_goodSill, out double sill)
                    && PartnerOpeningEdits.HeightFromTop(top, sill) is double height)
                {
                    Height = height.ToString("0.#", CultureInfo.InvariantCulture); // áp như gõ ô Cao
                    return;
                }

                TPArch.UI.Feedback.Toasts.Warning("Đỉnh phải cao hơn bậu (mm)", "partner.opening");
                OnPropertyChanged(nameof(Top)); // ô trả về đỉnh đang có
            }
        }

        /// <summary>Bề rộng ô cửa (người dùng 09/12 "thêm độ rộng cửa vào bảng"): cửa xref đổi được; cửa nền đối tác rộng theo nét đối tác — chỉ xem.</summary>
        public string Width
        {
            get => _width;
            set
            {
                if (!SetProperty(ref _width, value ?? string.Empty) || _loading)
                {
                    return;
                }

                if (WidthLocked)
                {
                    _width = _goodWidth;
                    OnPropertyChanged(nameof(Width));
                    return;
                }

                if (TryParse(_width, out double v) && v >= PartnerOpeningEdits.MinWidth)
                {
                    _goodWidth = _width;
                    Raise(new PartnerOpeningPatch { Width = v });
                    return;
                }

                TPArch.UI.Feedback.Toasts.Warning("Rộng là số ≥ 100 (mm)", "partner.opening");
                _width = _goodWidth;
                OnPropertyChanged(nameof(Width));
            }
        }

        /// <summary>Ô Rộng chỉ xem: cửa nền đối tác (rộng theo nét đối tác).</summary>
        public bool WidthLocked => !_xref;

        public string WidthTip => _xref ? "Rộng ô cửa" : "Rộng theo nét đối tác";

        public string Height
        {
            get => _height;
            set
            {
                if (!SetProperty(ref _height, value ?? string.Empty) || _loading)
                {
                    return;
                }

                if (TryParse(_height, out double v) && v > 0)
                {
                    _goodHeight = _height;
                    Raise(new PartnerOpeningPatch { Height = v });
                    OnPropertyChanged(nameof(Top));
                    return;
                }

                TPArch.UI.Feedback.Toasts.Warning("Cao là số > 0 (mm)", "partner.opening");
                _height = _goodHeight;
                OnPropertyChanged(nameof(Height));
            }
        }

        public string Sill
        {
            get => _sill;
            set
            {
                if (!SetProperty(ref _sill, value ?? string.Empty) || _loading)
                {
                    return;
                }

                if (TryParse(_sill, out double v) && v >= 0)
                {
                    _goodSill = _sill;
                    Raise(new PartnerOpeningPatch { Sill = v });
                    OnPropertyChanged(nameof(Top)); // bậu đổi, cao giữ → đỉnh dời theo
                    return;
                }

                TPArch.UI.Feedback.Toasts.Warning("Bậu là số ≥ 0 (mm)", "partner.opening");
                _sill = _goodSill;
                OnPropertyChanged(nameof(Sill));
            }
        }

        /// <summary>Đà lanh tô trên cửa (cao / gối chung panel Lanh tô — spec deploy-components câu 4).</summary>
        public bool LintelTop
        {
            get => _lintelTop;
            set
            {
                if (SetProperty(ref _lintelTop, value))
                {
                    Raise(new PartnerOpeningPatch { LintelTop = value });
                }
            }
        }

        /// <summary>Đà lanh tô dưới bậu (cửa sổ mặc định có).</summary>
        public bool LintelBottom
        {
            get => _lintelBottom;
            set
            {
                if (SetProperty(ref _lintelBottom, value))
                {
                    Raise(new PartnerOpeningPatch { LintelBottom = value });
                }
            }
        }

        /// <summary>Ô ▸ Cấu tạo (10/12): theo mã cửa, mẫu đề xuất + mẫu của tôi.</summary>
        public TPArch.UI.QuickPanel.DoorBuildEditor Build { get; } = new TPArch.UI.QuickPanel.DoorBuildEditor();

        /// <summary>Cửa có mã → hiện ô Cấu tạo (cấu tạo gắn theo mã).</summary>
        public bool HasCode => !string.IsNullOrWhiteSpace(_code);

        internal void Load(PartnerOpeningState state)
        {
            _loading = true;
            try
            {
                _kind = state.Kind;
                _own = state.Own;
                _manual = state.Manual;
                _xref = state.Xref;
                _code = state.Code;
                LintelTop = state.LintelTop;
                LintelBottom = state.LintelBottom;
                Width = state.Width > 0 ? state.Width.ToString("0.#", CultureInfo.InvariantCulture) : string.Empty;
                _goodWidth = _width;
                Height = state.Height.ToString("0.#", CultureInfo.InvariantCulture);
                Sill = state.Sill.ToString("0.#", CultureInfo.InvariantCulture);
                _goodHeight = _height;
                _goodSill = _sill;
                _style = state.Style ?? new OpeningStyle();
                RaiseAll();
            }
            finally
            {
                _loading = false;
            }
        }

        private void SetKind(bool on, string kind)
        {
            if (!on || _kind == kind)
            {
                return;
            }

            _kind = kind;
            RaiseAll();
            Raise(new PartnerOpeningPatch { Kind = kind });
        }

        private void SetPlacement(bool on, string placement)
        {
            if (!on || DoorDepthPlacement.Normalize(_style.DepthPlacement) == placement)
            {
                return;
            }

            _style.DepthPlacement = placement;
            RaiseAll();
            Raise(new PartnerOpeningPatch { DepthPlacement = placement });
        }

        private void SetOwn(bool own)
        {
            _own = own;
            RaiseAll();
            Raise(new PartnerOpeningPatch { Own = own });
        }

        private void RaiseAll()
        {
            foreach (string property in new[] { nameof(IsDoor), nameof(IsWindow), nameof(IsSkip), nameof(HasSize), nameof(HasScope), nameof(IsShared), nameof(IsOwn), nameof(Top), nameof(WidthLocked), nameof(WidthTip),
                nameof(IsXref), nameof(SkipText), nameof(SkipTip), nameof(SharedTip), nameof(OwnTip), nameof(IsManual), nameof(KindColumns),
                nameof(PlanSample), nameof(ElevationSample), nameof(SectionSample), nameof(HasPlanSample), nameof(HasElevationSample), nameof(HasSectionSample), nameof(NoPlanSample), nameof(NoElevationSample), nameof(NoSectionSample),
                nameof(PlaceOpen), nameof(PlaceCenter), nameof(PlaceOther), nameof(CanSaveSample), nameof(HasCode) })
            {
                OnPropertyChanged(property);
            }
        }

        private void Raise(PartnerOpeningPatch patch)
        {
            if (!_loading)
            {
                Changed?.Invoke(this, patch);
            }
        }

        private static bool TryParse(string text, out double value) =>
            double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
