using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using TPArch.UI.Mvvm;

namespace TPArch.UI.QuickPanel
{
    /// <summary>Cửa đang sửa trên mini panel cửa dùng chung đến từ đâu.</summary>
    public enum DoorPanelSource
    {
        /// <summary>Cửa tool vẽ ngay trong file (module Tường): có kiểu, lật / dời / xóa, bước kéo, vữa má.</summary>
        Tool,

        /// <summary>Cửa tool nằm trong xref ở file tổng (<see cref="XrefDoorEdits"/>): vị trí / bản lề sửa trong tab xref.</summary>
        Xref,

        /// <summary>Ô cửa nền đối tác (nét đối tác): rộng theo nét — chỉ xem.</summary>
        Partner,
    }

    /// <summary>Nút thao tác trên mini panel cửa (hàng icon / bánh răng).</summary>
    public enum DoorPanelAction
    {
        FlipHinge,
        FlipSwing,
        Move,
        Delete,
        Types,
        Categories,
        LintelSettings,
        Replace,
        Source,
        Save,
    }

    /// <summary>Thao tác trên ô mẫu một mặt cửa: quét / bỏ / xoay lật / vị trí trong tường.</summary>
    public sealed class DoorPanelSample
    {
        /// <summary>Mặt cửa (<see cref="DoorViewKind"/>: "mb" / "md" / "mc"); rỗng khi chỉ đổi vị trí trong tường.</summary>
        public string View { get; set; } = string.Empty;

        public bool Pick { get; set; }

        public bool Clear { get; set; }

        /// <summary>Phép xoay / lật (<see cref="DoorSampleTransform"/>).</summary>
        public string? Transform { get; set; }

        /// <summary>Vị trí trong bề dày tường (<see cref="DoorDepthPlacement"/>).</summary>
        public string? Placement { get; set; }
    }

    /// <summary>Thông số nạp vào mini panel cửa dùng chung.</summary>
    public sealed class DoorPanelState
    {
        public DoorPanelSource Source { get; set; }

        /// <summary>false = lúc ĐẶT cửa (chỉ kiểu + bước kéo).</summary>
        public bool Edit { get; set; } = true;

        /// <summary>Ô cửa nền đối tác bấm 2 mép (không có Đồng bộ | Riêng; xóa = thùng rác).</summary>
        public bool Manual { get; set; }

        public string Kind { get; set; } = PartnerOpeningType.Door;

        public double Width { get; set; }

        public double Height { get; set; }

        public double Sill { get; set; }

        public bool Own { get; set; }

        public string Code { get; set; } = string.Empty;

        public bool LintelTop { get; set; } = true;

        public bool LintelBottom { get; set; }

        public OpeningStyle? Style { get; set; }

        /// <summary>Chỗ trong tường do người dùng dời tay (mm từ mặt phía mở); null = theo nút.</summary>
        public double? Depth { get; set; }

        /// <summary>Ô "Vữa má cửa": null = ẩn (tường không trát / không phải cửa tool).</summary>
        public bool? JambCoat { get; set; }

        /// <summary>Từ trạng thái panel cửa xref / nền đối tác (<see cref="PartnerOpeningState"/>).</summary>
        public static DoorPanelState From(PartnerOpeningState state, DoorPanelSource source) => new DoorPanelState
        {
            Source = source,
            Manual = state.Manual,
            Kind = state.Kind,
            Width = state.Width,
            Height = state.Height,
            Sill = state.Sill,
            Own = state.Own,
            Code = state.Code,
            LintelTop = state.LintelTop,
            LintelBottom = state.LintelBottom,
            Style = state.Style,
        };
    }

    /// <summary>
    /// Nội dung mini panel CỬA dùng chung (người dùng chốt 11/12: "2 minitab này từ giờ giống nhau, sửa hoặc nâng cấp thì tự đồng bộ") — một bố cục (<see cref="DoorPanel"/>) cho cửa
    /// tool vẽ trong file, cửa xref ở file tổng và ô cửa nền đối tác: Loại · Kiểu ⚙ · Kích thước R × C · Bậu / Đỉnh · Lanh tô ⚙ · Đồng bộ | Riêng · hàng icon (lật, dời, loại cửa, sửa
    /// trong xref … xóa) · Mẫu cửa 3 mặt · Trong tường · ▸ Cấu tạo · ▸ Nâng cao. Phần chỉ có ở một nguồn thì ẩn theo <see cref="DoorPanelSource"/>. Lớp con (mỗi module) chỉ nối các
    /// hook <c>On…</c> vào lệnh của mình. Không gọi AutoCAD.
    /// </summary>
    public abstract class DoorPanelModel : ObservableObject
    {
        private DoorPanelSource _source;
        private bool _edit = true;
        private bool _manual;
        private string _kind = PartnerOpeningType.Door;
        private string _width = string.Empty;
        private string _height = string.Empty;
        private string _sill = string.Empty;
        private string _goodWidth = string.Empty;
        private string _goodHeight = string.Empty;
        private string _goodSill = string.Empty;
        private bool _own;
        private string _code = string.Empty;
        private bool _lintelTop = true;
        private bool _lintelBottom;
        private OpeningStyle _style = new OpeningStyle();
        private double? _handDepth;
        private bool? _jambCoat;
        private DoorTypeItem? _selectedType;
        private IDoorLibraryService? _library;

        protected DoorPanelModel()
        {
            Build.Committed += (_, text) => OnConstruction(text);
            PickSampleCommand = new RelayCommand((object? arg) => Sample(arg, view => new DoorPanelSample { View = view, Pick = true }));
            ClearSampleCommand = new RelayCommand((object? arg) => Sample(arg, view => new DoorPanelSample { View = view, Clear = true }));
            TransformSampleCommand = new RelayCommand((object? arg) =>
            {
                // Tham số "mặt|phép" (vd. "md|flipx") — xoay / lật mẫu đang có, không phải chọn lại (người dùng 30/11).
                if (!Loading && arg is string text && text.Split('|') is string[] parts && parts.Length == 2)
                {
                    OnSample(new DoorPanelSample { View = parts[0], Transform = parts[1] });
                }
            });
            FlipHingeCommand = Action(DoorPanelAction.FlipHinge);
            FlipSwingCommand = Action(DoorPanelAction.FlipSwing);
            MoveCommand = Action(DoorPanelAction.Move);
            DeleteCommand = Action(DoorPanelAction.Delete);
            TypesCommand = Action(DoorPanelAction.Types);
            CategoriesCommand = Action(DoorPanelAction.Categories);
            LintelCommand = Action(DoorPanelAction.LintelSettings);
            ReplaceCommand = Action(DoorPanelAction.Replace);
            OpenSourceCommand = Action(DoorPanelAction.Source);
            SaveToLibraryCommand = new RelayCommand(OpenSave, () => CanSaveSample);
            BrowseSetsCommand = new RelayCommand(BrowseSets);
        }

        // ------------------------------------------------------------------ nguồn / chế độ

        public bool IsEdit => _edit;

        public bool IsTool => _source == DoorPanelSource.Tool;

        public bool IsXref => _source == DoorPanelSource.Xref;

        /// <summary>Chú thích rê chuột ô mẫu Mặt bằng — dòng "Kéo ra bản vẽ" chỉ khi kéo được (cửa tool / cửa xref).</summary>
        public string PlanSampleTip => "Quét nét mẫu mặt bằng, rồi bấm góc bản lề phía cửa mở" + (IsTool || IsXref ? "\nKéo ra bản vẽ: đặt cửa" : string.Empty);

        public string ElevationSampleTip => "Quét nét mẫu mặt đứng (nhìn từ phía cửa mở, bản lề bên trái)" + (IsTool || IsXref ? "\nKéo ra bản vẽ: đặt hình mặt đứng" : string.Empty);

        public string SectionSampleTip => "Quét nét mẫu mặt cắt (bên trái = phía cửa mở)" + (IsTool || IsXref ? "\nKéo ra bản vẽ: đặt hình mặt cắt" : string.Empty);

        public bool IsManual => _manual;

        /// <summary>Ô Kiểu (+ ⚙ bảng kiểu cửa): cửa tool vẽ trong file — lúc đặt lẫn lúc sửa.</summary>
        public bool ShowTypes => IsTool;

        /// <summary>Lật bản lề / mở vào ra / dời: cửa tool đang sửa (cửa xref → "Sửa trong xref").</summary>
        public bool ShowTools => IsTool && _edit;

        public bool ShowCategories => IsTool && _edit;

        public bool ShowSource => IsXref && _edit;

        public bool CanDelete => _edit && (IsTool || _manual);

        /// <summary>Hàng icon thao tác (một hàng ngang — người dùng 11/12 "đừng mất nguyên 1 dòng chỉ để đặt 1 nút").</summary>
        public bool ShowActions => HasScope || ShowTools || ShowCategories || ShowSource || CanDelete;

        // ------------------------------------------------------------------ loại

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

        /// <summary>Ô cửa nền đối tác tự thêm không có "Bỏ" (xóa = thùng rác).</summary>
        public int KindColumns => _manual ? 2 : 3;

        /// <summary>Lựa chọn thứ ba: nền đối tác "Bỏ" (không phải cửa), cửa tool / xref "Ô trống".</summary>
        public string SkipText => _source == DoorPanelSource.Partner ? "Bỏ" : "Ô trống";

        public string SkipTip => _source == DoorPanelSource.Partner ? "Không phải cửa" : "Ô trống, không cánh";

        public bool ShowSkip => !_manual;

        // ------------------------------------------------------------------ kích thước (2 ô một hàng — người dùng 11/12)

        public bool HasSize => _edit && (_source != DoorPanelSource.Partner || _kind != PartnerOpeningType.Skip);

        /// <summary>Ô Rộng chỉ xem: ô cửa nền đối tác (rộng theo nét đối tác).</summary>
        public bool WidthLocked => _source == DoorPanelSource.Partner;

        public bool WidthEditable => !WidthLocked;

        public string WidthTip => WidthLocked ? "Rộng theo nét đối tác" : "Rộng ô cửa (mm)";

        public string Width
        {
            get => _width;
            set
            {
                if (!SetProperty(ref _width, value ?? string.Empty) || Loading)
                {
                    return;
                }

                if (!WidthLocked && TryParse(_width, out double v) && v >= PartnerOpeningEdits.MinWidth)
                {
                    _goodWidth = _width;
                    OnEdit(new PartnerOpeningPatch { Width = v });
                    return;
                }

                if (!WidthLocked)
                {
                    TPArch.UI.Feedback.Toasts.Warning("Rộng là số ≥ 100 (mm)", "door.panel");
                }

                _width = _goodWidth;
                OnPropertyChanged(nameof(Width));
            }
        }

        public string Height
        {
            get => _height;
            set
            {
                if (!SetProperty(ref _height, value ?? string.Empty) || Loading)
                {
                    return;
                }

                if (TryParse(_height, out double v) && v > 0)
                {
                    _goodHeight = _height;
                    OnEdit(new PartnerOpeningPatch { Height = v });
                    OnPropertyChanged(nameof(Top));
                    return;
                }

                TPArch.UI.Feedback.Toasts.Warning("Cao là số > 0 (mm)", "door.panel");
                _height = _goodHeight;
                OnPropertyChanged(nameof(Height));
            }
        }

        public string Sill
        {
            get => _sill;
            set
            {
                if (!SetProperty(ref _sill, value ?? string.Empty) || Loading)
                {
                    return;
                }

                if (TryParse(_sill, out double v) && v >= 0)
                {
                    _goodSill = _sill;
                    OnEdit(new PartnerOpeningPatch { Sill = v });
                    OnPropertyChanged(nameof(Top)); // bậu đổi, cao giữ → đỉnh dời theo
                    return;
                }

                TPArch.UI.Feedback.Toasts.Warning("Bậu là số ≥ 0 (mm)", "door.panel");
                _sill = _goodSill;
                OnPropertyChanged(nameof(Sill));
            }
        }

        /// <summary>Đỉnh = bậu + cao (09/12): gõ đỉnh → cao = đỉnh − bậu (bậu giữ); đổi cao / bậu → đỉnh tự tính lại.</summary>
        public string Top
        {
            get => TryParse(_height, out double h) && TryParse(_sill, out double s) ? (s + h).ToString("0.#", CultureInfo.InvariantCulture) : string.Empty;
            set
            {
                if (Loading || value == Top)
                {
                    return;
                }

                if (TryParse(value ?? string.Empty, out double top) && TryParse(_goodSill, out double sill) && PartnerOpeningEdits.HeightFromTop(top, sill) is double height)
                {
                    Height = height.ToString("0.#", CultureInfo.InvariantCulture); // áp như gõ ô Cao
                    return;
                }

                TPArch.UI.Feedback.Toasts.Warning("Đỉnh phải cao hơn bậu (mm)", "door.panel");
                OnPropertyChanged(nameof(Top));
            }
        }

        /// <summary>Chữ cao của cửa đang sửa (tên gợi ý khi lưu thư viện).</summary>
        public string HeightText => _height;

        // ------------------------------------------------------------------ lanh tô · phạm vi

        /// <summary>Đà lanh tô trên cửa (cao / gối chung thiết lập lanh tô — spec deploy-components câu 4).</summary>
        public bool LintelTop
        {
            get => _lintelTop;
            set
            {
                if (SetProperty(ref _lintelTop, value) && !Loading)
                {
                    OnEdit(new PartnerOpeningPatch { LintelTop = value });
                }
            }
        }

        /// <summary>Đà lanh tô dưới bậu (cửa sổ mặc định có).</summary>
        public bool LintelBottom
        {
            get => _lintelBottom;
            set
            {
                if (SetProperty(ref _lintelBottom, value) && !Loading)
                {
                    OnEdit(new PartnerOpeningPatch { LintelBottom = value });
                }
            }
        }

        /// <summary>Đồng bộ | Riêng: không có ở ô cửa nền đối tác tự thêm.</summary>
        public bool HasScope => _edit && !_manual;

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

        public string SharedTip => _source == DoorPanelSource.Partner ? "Mọi ô cùng mẫu" : "Mọi cửa cùng mã";

        public string OwnTip => _source == DoorPanelSource.Partner ? "Chỉ ô này" : "Chỉ cửa này";

        // ------------------------------------------------------------------ kiểu (cửa tool)

        public ObservableCollection<DoorTypeItem> Types { get; } = new ObservableCollection<DoorTypeItem>();

        public DoorTypeItem? SelectedType
        {
            get => _selectedType;
            set
            {
                if (SetProperty(ref _selectedType, value) && !Loading && value != null)
                {
                    OnTypePicked(value.Id);
                }
            }
        }

        public bool ShowJambCoat => _edit && _jambCoat.HasValue;

        /// <summary>Vữa bọc hai má cửa (cửa tool trên tường có trát).</summary>
        public bool JambCoat
        {
            get => _jambCoat ?? true;
            set
            {
                if (_jambCoat.HasValue && _jambCoat.Value != value)
                {
                    _jambCoat = value;
                    OnPropertyChanged();
                    if (!Loading)
                    {
                        OnJambCoat(value);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ mẫu 3 mặt · thư viện

        /// <summary>Thư viện cửa TP_Doors (module Tường đăng ký) — host gán; null = ẩn nút Bộ cửa / Lưu.</summary>
        public IDoorLibraryService? Library
        {
            get => _library;
            set
            {
                if (SetProperty(ref _library, value))
                {
                    OnPropertyChanged(nameof(HasLibrary));
                }
            }
        }

        public bool HasLibrary => _library != null;

        /// <summary>Nút Bộ cửa (câu 9): ô chọn nhanh phần Bộ cửa cạnh panel → áp 3 mặt.</summary>
        public ICommand BrowseSetsCommand { get; }

        /// <summary>Tên / nhóm người dùng vừa nhập ở ô Lưu (host đọc khi nhận <see cref="DoorPanelAction.Save"/>).</summary>
        public string SaveName { get; private set; } = string.Empty;

        public string SaveGroup { get; private set; } = string.Empty;

        /// <summary>Tên gợi ý khi lưu Bộ cửa (mã + cỡ).</summary>
        protected virtual string SuggestedSaveName => (_code + " " + Width + "×" + Height).Trim();

        /// <summary>Có ít nhất một mặt mẫu → lưu được vào thư viện.</summary>
        public bool CanSaveSample => _style.Samples.Count > 0;

        /// <summary>Mẫu cửa, Trong tường: chỉ lúc sửa.</summary>
        public bool ShowSamples => _edit;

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
        /// Nhấn giữ ô mẫu rồi kéo ra bản vẽ (14/12 — spec walls/door-views.md "Kéo cửa từ ô mẫu" / "Kéo cửa từ mọi nơi"): cửa tool đang sửa (trong file, trong block, trên hình triển khai)
        /// hoặc cửa xref ở file tổng (cửa nền đối tác chưa chuẩn hóa thì không); ô Mặt bằng luôn kéo được (chưa có mẫu = ký hiệu tham số), ô Mặt
        /// đứng / Mặt cắt cần có mẫu.
        /// </summary>
        public bool CanDrag(string? view) =>
            (IsTool || IsXref) && _edit && (view == DoorViewKind.Plan || (view == DoorViewKind.Elevation && HasElevationSample) || (view == DoorViewKind.Section && HasSectionSample));

        /// <summary>Thả ô mẫu <paramref name="view"/> ra ngoài panel → lệnh đặt cửa của module.</summary>
        public void DragOut(string view)
        {
            if (!Loading && CanDrag(view))
            {
                OnDragOut(view);
            }
        }

        /// <summary>
        /// Vị trí mẫu trong bề dày tường (câu 5). Cửa đã dời tay trong tường (10/12) hoặc mẫu còn giữ khoảng trống như lúc lấy (cửa đối tác chuẩn hóa — đúng chỗ gốc) → không nút
        /// nào sáng; bấm nút = về đúng nút.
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

        /// <summary>Hàng "Trong tường": chỉ khi cửa CÓ mẫu mặt bằng (ký hiệu tham số choán đủ bề dày tường — 10/12).</summary>
        public bool ShowPlacement => _edit && HasPlanSample;

        // ------------------------------------------------------------------ cấu tạo

        /// <summary>Ô ▸ Cấu tạo (10/12): theo mã cửa, mẫu đề xuất + mẫu của tôi.</summary>
        public DoorBuildEditor Build { get; } = new DoorBuildEditor();

        /// <summary>Hiện ô ▸ Cấu tạo: đang sửa cửa CÓ mã (cấu tạo ghi theo mã).</summary>
        public bool HasBuild => _edit && !string.IsNullOrWhiteSpace(_code);

        public string Code => _code;

        /// <summary>Chi tiết vẽ đang hiện (bản chép) — lưu thư viện.</summary>
        public OpeningStyle CurrentStyle => _style.Clone();

        // ------------------------------------------------------------------ lệnh

        public ICommand PickSampleCommand { get; }

        public ICommand ClearSampleCommand { get; }

        public ICommand TransformSampleCommand { get; }

        public ICommand FlipHingeCommand { get; }

        public ICommand FlipSwingCommand { get; }

        public ICommand MoveCommand { get; }

        public ICommand DeleteCommand { get; }

        /// <summary>⚙ bảng kiểu cửa (lúc đặt cửa cũng mở được — V3).</summary>
        public ICommand TypesCommand { get; }

        /// <summary>Bảng Loại cửa (D-1 / W-1…).</summary>
        public ICommand CategoriesCommand { get; }

        /// <summary>⚙ thiết lập lanh tô (cao, gối, bê tông).</summary>
        public ICommand LintelCommand { get; }

        /// <summary>Thay nhiều cửa bằng mẫu thư viện.</summary>
        public ICommand ReplaceCommand { get; }

        /// <summary>Cửa xref: mở tab xref sửa vị trí / bản lề.</summary>
        public ICommand OpenSourceCommand { get; }

        public ICommand SaveToLibraryCommand { get; }

        protected bool Loading { get; private set; }

        /// <summary>Ô chọn nhanh phần Bộ cửa (đọc thư mục lúc mở — bấm cửa không đọc thư viện).</summary>
        private void BrowseSets()
        {
            if (Loading || !(_library is IDoorLibraryService library))
            {
                return;
            }

            DoorLibraryPickerModel picker;
            try
            {
                picker = new DoorLibraryPickerModel(DoorLibrarySection.Set, library.Items(DoorLibrarySection.Set), library.Groups(DoorLibrarySection.Set));
            }
            catch (Exception ex) // thư mục thư viện lỗi (Drive mất mạng…) — nút panel không được làm sập AutoCAD
            {
                TPArch.UI.Feedback.Toasts.Error("Không đọc được thư viện cửa: " + ex.Message, "door.library");
                return;
            }

            IDisposable? open = null;
            picker.Chosen = entry =>
            {
                open?.Dispose();
                OnLibraryPicked(entry.Id);
            };
            picker.OpenLibrary = () =>
            {
                open?.Dispose();
                OnOpenLibrary();
            };
            open = DoorLibraryPicker.Open(picker, IntPtr.Zero);
        }

        /// <summary>Nút Lưu (câu 9): ô Lưu cạnh panel — tên + nhóm → host lưu 3 mặt thành Bộ cửa mới.</summary>
        private void OpenSave()
        {
            if (Loading || !(_library is IDoorLibraryService library))
            {
                return;
            }

            DoorLibraryPickerModel picker;
            try
            {
                picker = new DoorLibraryPickerModel(DoorLibrarySection.Set, Array.Empty<DoorLibraryEntry>(), library.Groups(DoorLibrarySection.Set))
                    .ForSave(SuggestedSaveName, library.DefaultGroup(IsWindow));
            }
            catch (Exception ex)
            {
                TPArch.UI.Feedback.Toasts.Error("Không đọc được thư viện cửa: " + ex.Message, "door.library");
                return;
            }

            IDisposable? open = null;
            picker.Saved = (name, group) =>
            {
                open?.Dispose();
                SaveName = name;
                SaveGroup = group;
                OnAction(DoorPanelAction.Save);
                QuickPanelWindow.FocusDrawing();
            };
            picker.OpenLibrary = () =>
            {
                open?.Dispose();
                OnOpenLibrary();
            };
            open = DoorLibraryPicker.Open(picker, IntPtr.Zero);
        }

        /// <summary>Nạp danh sách kiểu (giữ danh sách khi không đổi) và kiểu đang chọn.</summary>
        protected void SetTypes(IReadOnlyList<DoorTypeItem> items, string selectedId)
        {
            Loading = true;
            try
            {
                if (Types.Count == 0 || !Types.Select(t => t.Id + "|" + t.Detail + "|" + t.Symbol).SequenceEqual(items.Select(t => t.Id + "|" + t.Detail + "|" + t.Symbol)))
                {
                    Types.Clear();
                    foreach (DoorTypeItem item in items)
                    {
                        Types.Add(item);
                    }
                }

                SelectedType = Types.FirstOrDefault(t => t.Id == (selectedId ?? string.Empty));
            }
            finally
            {
                Loading = false;
            }
        }

        /// <summary>Nạp trạng thái cửa (không bắn hook).</summary>
        protected void LoadState(DoorPanelState state)
        {
            if (state is null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            Loading = true;
            try
            {
                _source = state.Source;
                _edit = state.Edit;
                _manual = state.Manual;
                _kind = state.Kind;
                _own = state.Own;
                _code = state.Code ?? string.Empty;
                _style = state.Style?.Clone() ?? new OpeningStyle();
                _handDepth = state.Depth;
                _jambCoat = state.JambCoat;
                LintelTop = state.LintelTop;
                LintelBottom = state.LintelBottom;
                Width = _goodWidth = state.Width > 0 ? state.Width.ToString("0.#", CultureInfo.InvariantCulture) : string.Empty;
                Height = _goodHeight = state.Height.ToString("0.#", CultureInfo.InvariantCulture);
                Sill = _goodSill = state.Sill.ToString("0.#", CultureInfo.InvariantCulture);
                RaiseAll();
            }
            finally
            {
                Loading = false;
            }
        }

        // ------------------------------------------------------------------ hook của từng module

        /// <summary>Loại / rộng / cao / bậu / Đồng bộ | Riêng / lanh tô.</summary>
        protected abstract void OnEdit(PartnerOpeningPatch patch);

        protected abstract void OnSample(DoorPanelSample sample);

        protected abstract void OnAction(DoorPanelAction action);

        protected abstract void OnLibraryPicked(string modelId);

        protected abstract void OnConstruction(string text);

        /// <summary>Mở cửa sổ Thư viện cửa đầy đủ (lệnh TPA_DOORLIB).</summary>
        protected virtual void OnOpenLibrary()
        {
        }

        protected virtual void OnTypePicked(string typeId)
        {
        }

        protected virtual void OnJambCoat(bool value)
        {
        }

        /// <summary>Kéo ô mẫu ra bản vẽ (<see cref="DragOut"/>) — module Tường (cửa tool) và Công trình (cửa xref ở file tổng).</summary>
        protected virtual void OnDragOut(string view)
        {
        }

        private bool AtButton => _handDepth is null && !(PlanSample is DoorSample plan && DoorSamples.PlanBody(plan.Shapes).Top > 0.5);

        private RelayCommand Action(DoorPanelAction action) => new RelayCommand(() =>
        {
            if (!Loading)
            {
                OnAction(action);
            }
        });

        private void Sample(object? arg, Func<string, DoorPanelSample> make)
        {
            if (!Loading && arg is string view)
            {
                OnSample(make(view));
            }
        }

        private void SetKind(bool on, string kind)
        {
            if (!on || _kind == kind || Loading)
            {
                return;
            }

            _kind = kind;
            RaiseAll();
            OnEdit(new PartnerOpeningPatch { Kind = kind });
        }

        private void SetOwn(bool own)
        {
            if (Loading)
            {
                return;
            }

            _own = own;
            RaiseAll();
            OnEdit(new PartnerOpeningPatch { Own = own });
        }

        private void SetPlacement(bool on, string placement)
        {
            if (!on || Loading || (AtButton && DoorDepthPlacement.Normalize(_style.DepthPlacement) == placement))
            {
                return;
            }

            _handDepth = null;
            DoorSamples.Place(_style, placement); // như lệnh: bỏ khoảng trống mẫu → nút sáng ngay
            OnPropertyChanged(nameof(PlaceOpen));
            OnPropertyChanged(nameof(PlaceCenter));
            OnPropertyChanged(nameof(PlaceOther));
            OnSample(new DoorPanelSample { Placement = placement });
        }

        private void RaiseAll()
        {
            OnPropertyChanged(string.Empty); // mọi ô đọc lại (nạp cửa mới / đổi loại, phạm vi)
            RelayCommand.RaiseCanExecuteChanged();
        }

        private static bool TryParse(string text, out double value) =>
            double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
