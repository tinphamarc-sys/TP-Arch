using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.UI.Mvvm;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Một kiểu cửa trên danh sách (tab Cửa, mini panel): mã → ký hiệu thu nhỏ (<c>DoorTypeSwatch</c>) → kích thước; mô tả ở chú thích rê chuột.</summary>
    public sealed class DoorTypeItem
    {
        /// <param name="settings">Cài đặt để biết ký hiệu của loại cửa (kiểu chưa chọn ký hiệu riêng); null = đoán theo mã loại.</param>
        internal DoorTypeItem(DoorType type, ProjectSettings? settings = null)
        {
            Id = type.Id;
            Code = type.Code;
            Size = type.SizeText;
            Detail = type.SizeText + (type.Description.Length > 0 ? " · " + type.Description : string.Empty);
            Template = DoorTypeRules.ToTemplate(type);
            Symbol = DoorSymbol.IsValid(type.Symbol) ? type.Symbol
                : settings?.FindDoorType(type.DoorTypeId)?.Symbol ?? DoorSymbol.Guess(type.DoorTypeId);
        }

        public string Id { get; }

        public string Code { get; }

        /// <summary>"900×2200" — chữ ngắn cạnh hình.</summary>
        public string Size { get; }

        /// <summary>"900×2200 · Cửa đi 1 cánh 900" — chú thích khi rê chuột.</summary>
        public string Detail { get; }

        /// <summary>Thông số để vẽ ký hiệu thu nhỏ.</summary>
        public OpeningTemplate Template { get; }

        public string Symbol { get; }
    }

    /// <summary>
    /// Nội dung mini panel cửa (R2c): kiểu cửa; khi SỬA thêm lật bản lề, mở vào / ra, dời, xóa.
    /// Mỗi thay đổi → <see cref="Changed"/> mang một <see cref="DoorQuickPatch"/>.
    /// </summary>
    public sealed class DoorQuickViewModel : ObservableObject
    {
        private bool _loading;
        private bool _isEdit;
        private DoorTypeItem? _selectedType;
        private string _info = string.Empty;
        private bool _showJambCoat;
        private bool _jambCoat = true;
        private bool _lintelTop = true;
        private bool _lintelBottom;
        private OpeningStyle _style = new OpeningStyle();

        public DoorQuickViewModel()
        {
            Build.Committed += (_, text) => Raise(new DoorQuickPatch { Construction = text });
            FlipHingeCommand = new RelayCommand(() => Raise(new DoorQuickPatch { FlipHinge = true }), () => _isEdit);
            FlipSwingCommand = new RelayCommand(() => Raise(new DoorQuickPatch { FlipSwing = true }), () => _isEdit);
            DeleteCommand = new RelayCommand(() => Raise(new DoorQuickPatch { Delete = true }), () => _isEdit);
            MoveCommand = new RelayCommand(() => MoveRequested?.Invoke(this, EventArgs.Empty), () => _isEdit);
            TypesCommand = new RelayCommand(() => TypesRequested?.Invoke(this, EventArgs.Empty)); // lúc đặt cửa cũng mở được (V3)
            CategoriesCommand = new RelayCommand(() => CommandRequested?.Invoke(this, TPArch.Core.Abstractions.TpaCommandNames.DoorCategories));
            LintelCommand = new RelayCommand(() => CommandRequested?.Invoke(this, TPArch.Core.Abstractions.TpaCommandNames.LintelSettings), () => _isEdit);
            ReplaceCommand = new RelayCommand(() => CommandRequested?.Invoke(this, WallCommandNames.OpeningReplace), () => _isEdit);
            PickSampleCommand = new RelayCommand((object? arg) =>
            {
                if (!_loading && arg is string view)
                {
                    SampleRequested?.Invoke(this, new DoorSampleRequest { View = view });
                }
            });
            TransformSampleCommand = new RelayCommand((object? arg) =>
            {
                if (!_loading && arg is string text && text.Split('|') is string[] parts && parts.Length == 2)
                {
                    SampleRequested?.Invoke(this, new DoorSampleRequest { View = parts[0], Transform = parts[1] });
                }
            });
            SaveToLibraryCommand = new RelayCommand(() => SaveRequested?.Invoke(this, EventArgs.Empty), () => CanSaveSample);
            ClearSampleCommand = new RelayCommand((object? arg) =>
            {
                if (!_loading && arg is string view)
                {
                    SampleRequested?.Invoke(this, new DoorSampleRequest { View = view, Clear = true });
                }
            });
            WallsRuntime.SnapStepChanged += (sender, args) => OnPropertyChanged(nameof(Step));
        }

        public event EventHandler<DoorQuickPatch>? Changed;

        public event EventHandler? TypesRequested;

        public event EventHandler? MoveRequested;

        /// <summary>Nút mở bảng / lệnh của "▸ Nâng cao" (V3 06/12 — trước ở tab Cửa): Loại cửa, Lanh tô, Thay nhiều cửa. Tham số = tên lệnh TPA_….</summary>
        public event EventHandler<string>? CommandRequested;

        /// <summary>Bảng Loại cửa (D-1 / W-1…).</summary>
        public ICommand CategoriesCommand { get; }

        /// <summary>Bảng thiết lập lanh tô (cao, gối, bê tông).</summary>
        public ICommand LintelCommand { get; }

        /// <summary>Thay cửa bằng model thư viện (nhiều cửa / mọi cửa cùng loại — lệnh TPA_OPENING_REPLACE).</summary>
        public ICommand ReplaceCommand { get; }

        /// <summary>Ô mẫu cửa (spec walls/door-views.md): quét mẫu / bỏ mẫu / vị trí trong tường → lệnh TPA_OPENING_SAMPLE.</summary>
        public event EventHandler<DoorSampleRequest>? SampleRequested;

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

        /// <summary>Tham số "mặt|phép" (<c>DoorSampleTransform</c>) — xoay / lật mẫu đang có.</summary>
        public ICommand TransformSampleCommand { get; }

        public DoorSample? PlanSample => _style.Sample(DoorViewKind.Plan);

        public DoorSample? ElevationSample => _style.Sample(DoorViewKind.Elevation);

        public DoorSample? SectionSample => _style.Sample(DoorViewKind.Section);

        public bool HasPlanSample => PlanSample != null;

        public bool HasElevationSample => ElevationSample != null;

        public bool HasSectionSample => SectionSample != null;

        public bool NoPlanSample => PlanSample is null;

        public bool NoElevationSample => ElevationSample is null;

        public bool NoSectionSample => SectionSample is null;

        /// <summary>
        /// Vị trí mẫu trong bề dày tường (câu 5). Cửa người dùng đã dời tay trong tường (<see cref="WallOpening.Depth"/>, 10/12) hoặc mẫu còn giữ khoảng trống như lúc lấy (cửa đối tác
        /// chuẩn hóa — đúng chỗ gốc) → không nút nào sáng; bấm nút = về đúng nút.
        /// </summary>
        public bool PlaceOpen
        {
            get => AtButton && DoorDepthPlacement.Normalize(_style.DepthPlacement) == DoorDepthPlacement.Open;
            set => SetPlacement(value, DoorDepthPlacement.Open);
        }

        public bool PlaceCenter
        {
            get => AtButton && _style.DepthPlacement == DoorDepthPlacement.Center;
            set => SetPlacement(value, DoorDepthPlacement.Center);
        }

        public bool PlaceOther
        {
            get => AtButton && _style.DepthPlacement == DoorDepthPlacement.Other;
            set => SetPlacement(value, DoorDepthPlacement.Other);
        }

        /// <summary>Hàng "Trong tường": chỉ khi sửa cửa CÓ mẫu mặt bằng — ký hiệu tham số choán đủ bề dày tường, nút không dời được (10/12); dời tay (MOVE) vẫn dời mọi cửa.</summary>
        public bool ShowPlacement => _isEdit && HasPlanSample;

        /// <summary>Cửa đang đứng đúng một nút: chưa dời tay, mẫu mặt bằng không còn khoảng trống tới mặt tường phía mở (Phía mở mặc định = như mẫu).</summary>
        private bool AtButton => _handDepth is null && !(PlanSample is DoorSample plan && DoorSamples.PlanBody(plan.Shapes).Top > 0.5);

        /// <summary>Chỗ trong tường do người dùng dời tay (mm từ mặt phía mở); null = theo nút.</summary>
        private double? _handDepth;

        public ObservableCollection<DoorTypeItem> Types { get; } = new ObservableCollection<DoorTypeItem>();

        public IReadOnlyList<StepOption> Steps => StepOption.All;

        /// <summary>Ô Bước luôn hiện (đặt cửa: bước làm tròn khoảng cách tới nách).</summary>
        public bool ShowStep => true;

        /// <summary>Bước nhảy khi rê / kéo cửa (dùng chung với tường).</summary>
        public double Step
        {
            get => WallsRuntime.SnapStep;
            set => WallsRuntime.SnapStep = value;
        }

        public bool IsEdit
        {
            get => _isEdit;
            private set
            {
                if (SetProperty(ref _isEdit, value))
                {
                    OnPropertyChanged(nameof(HasBuild));
                    OnPropertyChanged(nameof(ShowPlacement));
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public DoorTypeItem? SelectedType
        {
            get => _selectedType;
            set
            {
                if (SetProperty(ref _selectedType, value) && !_loading && value != null)
                {
                    Raise(new DoorQuickPatch { TypeId = value.Id });
                }
            }
        }

        /// <summary>Dòng thông tin dưới ô kiểu (thông số riêng, kích thước đang dùng…).</summary>
        public string Info
        {
            get => _info;
            private set => SetProperty(ref _info, value);
        }

        /// <summary>Ô "Vữa má cửa" (28/10): chỉ khi sửa cửa trên tường có trát.</summary>
        public bool ShowJambCoat
        {
            get => _showJambCoat;
            private set => SetProperty(ref _showJambCoat, value);
        }

        public bool JambCoat
        {
            get => _jambCoat;
            set
            {
                if (SetProperty(ref _jambCoat, value))
                {
                    Raise(new DoorQuickPatch { JambCoat = value });
                }
            }
        }

        /// <summary>Đà lanh tô trên cửa (cao / gối chung thiết lập lanh tô của bản vẽ).</summary>
        public bool LintelTop
        {
            get => _lintelTop;
            set
            {
                if (SetProperty(ref _lintelTop, value))
                {
                    Raise(new DoorQuickPatch { LintelTop = value });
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
                    Raise(new DoorQuickPatch { LintelBottom = value });
                }
            }
        }

        public ICommand FlipHingeCommand { get; }

        public ICommand FlipSwingCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand MoveCommand { get; }

        public ICommand TypesCommand { get; }

        internal void Load(bool isEdit, IEnumerable<DoorType> types, string typeId, string info, bool showJambCoat = false, bool jambCoat = true, bool lintelTop = true, bool lintelBottom = false,
            OpeningStyle? style = null, double? depth = null)
        {
            _loading = true;
            try
            {
                _style = style?.Clone() ?? new OpeningStyle();
                _handDepth = depth;
                foreach (string property in new[] { nameof(PlanSample), nameof(ElevationSample), nameof(SectionSample), nameof(HasPlanSample), nameof(ShowPlacement), nameof(HasElevationSample),
                    nameof(HasSectionSample), nameof(NoPlanSample), nameof(NoElevationSample), nameof(NoSectionSample), nameof(PlaceOpen), nameof(PlaceCenter), nameof(PlaceOther), nameof(CanSaveSample) })
                {
                    OnPropertyChanged(property);
                }

                IsEdit = isEdit;
                ShowJambCoat = isEdit && showJambCoat;
                JambCoat = jambCoat;
                LintelTop = lintelTop;
                LintelBottom = lintelBottom;
                List<DoorType> list = types.ToList();
                if (!Types.Select(t => t.Id + "|" + t.Detail).SequenceEqual(list.Select(t => t.Id + "|" + t.SizeText + (t.Description.Length > 0 ? " · " + t.Description : string.Empty)))
                    || Types.Count == 0)
                {
                    ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
                    Types.Clear();
                    foreach (DoorType type in list)
                    {
                        Types.Add(new DoorTypeItem(type, settings));
                    }
                }

                SelectedType = Types.FirstOrDefault(t => t.Id == (typeId ?? string.Empty));
                Info = info ?? string.Empty;
            }
            finally
            {
                _loading = false;
            }
        }

        private void SetPlacement(bool on, string placement)
        {
            if (!on || _loading || (AtButton && DoorDepthPlacement.Normalize(_style.DepthPlacement) == placement))
            {
                return;
            }

            _handDepth = null;
            DoorSamples.Place(_style, placement); // như lệnh: bỏ khoảng trống mẫu → nút sáng ngay
            OnPropertyChanged(nameof(PlaceOpen));
            OnPropertyChanged(nameof(PlaceCenter));
            OnPropertyChanged(nameof(PlaceOther));
            SampleRequested?.Invoke(this, new DoorSampleRequest { Placement = placement });
        }

        /// <summary>Ô ▸ Cấu tạo (10/12): theo mã cửa, mẫu đề xuất + mẫu của tôi; ghi qua <see cref="DoorQuickPatch.Construction"/>.</summary>
        public DoorBuildEditor Build { get; } = new DoorBuildEditor();

        /// <summary>Hiện ô ▸ Cấu tạo: đang sửa cửa CÓ mã (cấu tạo ghi theo mã — cửa chưa mã không có chỗ ghi).</summary>
        public bool HasBuild => _isEdit && _buildCode;

        /// <summary>Nạp cấu tạo của mã cửa đang sửa (không ghi).</summary>
        internal void LoadBuild(string code, string? text)
        {
            _buildCode = !string.IsNullOrWhiteSpace(code);
            OnPropertyChanged(nameof(HasBuild));
            Build.Load(text);
        }

        private bool _buildCode;

        private void Raise(DoorQuickPatch patch)
        {
            if (!_loading)
            {
                Changed?.Invoke(this, patch);
            }
        }
    }
}
