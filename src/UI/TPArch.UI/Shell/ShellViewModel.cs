using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.Core.Abstractions;
using TPArch.UI.Feedback;
using TPArch.UI.Mvvm;
using TPArch.UI.Themes;

namespace TPArch.UI.Shell
{
    /// <summary>
    /// Khung palette TP-Arch (ADR-0007, spec docs/specs/ui/README.md): thanh icon theo chặng quy trình, đầu khung (⟳, sáng / tối,
    /// nút gạt thanh icon), trang của tab đang chọn. Mỗi trang tạo một lần lúc mở lần đầu rồi giữ lại.
    /// </summary>
    public sealed class ShellViewModel : ObservableObject
    {
        private readonly ICommandSender _commands;
        private readonly ShellPreferences _preferences;
        private ShellTab? _selected;
        private bool _isExpanded;

        /// <param name="headerItems">Phần tử module gắn vào đầu khung cạnh logo (vd. ô tầng đang vẽ); không có → hiện chữ "TP-Arch".</param>
        /// <param name="railItems">Nút module gắn vào thanh icon dọc, dưới các ô tab.</param>
        public ShellViewModel(IEnumerable<ShellTab> tabs, ICommandSender commands, ShellPreferences preferences, IEnumerable<object>? headerItems = null, IEnumerable<object>? railItems = null)
        {
            foreach (object item in railItems ?? Enumerable.Empty<object>())
            {
                RailItems.Add(item);
            }

            foreach (object item in headerItems ?? Enumerable.Empty<object>())
            {
                HeaderItems.Add(item);
            }

            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
            List<ShellTab> ordered = (tabs ?? throw new ArgumentNullException(nameof(tabs)))
                .OrderBy(t => t.Stage).ThenBy(t => t.Order).ToList();

            PaletteStage? last = null;
            foreach (ShellTab tab in ordered.Where(t => t.Stage != PaletteStage.Footer))
            {
                if (last != tab.Stage)
                {
                    MainEntries.Add(new StageHeader(tab.Stage, last is null));
                    last = tab.Stage;
                }

                MainEntries.Add(tab);
            }

            foreach (ShellTab tab in ordered.Where(t => t.Stage == PaletteStage.Footer))
            {
                FooterTabs.Add(tab);
            }

            SelectCommand = new RelayCommand(p => Select(p as ShellTab));
            ToggleRailCommand = new RelayCommand(() => IsExpanded = !IsExpanded);
            CollapseCommand = new RelayCommand(() => IsExpanded = false);
            ToggleThemeCommand = new RelayCommand(ToggleTheme);
            ShortcutsCommand = new RelayCommand(() => _commands.Send(TpaCommandNames.Shortcuts));
            RefreshCommand = new RelayCommand(() =>
            {
                // Mô hình trước (tường → cấu kiện → phòng), khung nhìn sau: trích đoạn / bản vẽ kịch bản chép lại từ mô hình đã cập nhật.
                foreach (string command in TpaCommandNames.RefreshAll)
                {
                    _commands.Send(command);
                }
            });

            TpaPalette.Changed += (sender, args) =>
            {
                OnPropertyChanged(nameof(ThemeIcon));
                OnPropertyChanged(nameof(ThemeTip));
            };

            Feedback.Toasts.Commands = _commands;
            ShellContext.Changed += (sender, args) =>
            {
                OnPropertyChanged(nameof(ContextText));
                OnPropertyChanged(nameof(HasContext));
                OnPropertyChanged(nameof(HasNoContext));
            };

            Select(ordered.FirstOrDefault(t => t.Id == TPArch.Core.Palette.CommandPlacements.CurrentTab(_preferences.LastTab) && !t.IsPlaceholder) ?? ordered.FirstOrDefault(t => !t.IsPlaceholder));
        }

        /// <summary>Phần trên thanh icon: tiêu đề chặng + các tab.</summary>
        public ObservableCollection<object> MainEntries { get; } = new ObservableCollection<object>();

        /// <summary>Phần tử module gắn vào đầu khung (hiện ở mọi tab).</summary>
        public ObservableCollection<object> HeaderItems { get; } = new ObservableCollection<object>();

        public bool HasHeaderItems => HeaderItems.Count > 0;

        /// <summary>Nút module góp vào thanh icon dọc, dưới các ô tab (Bộ dữ liệu dự án, Ghi xref — 15/12).</summary>
        public ObservableCollection<object> RailItems { get; } = new ObservableCollection<object>();

        /// <summary>Đáy thanh icon: Tiêu chuẩn, Trợ giúp.</summary>
        public ObservableCollection<ShellTab> FooterTabs { get; } = new ObservableCollection<ShellTab>();

        /// <summary>Thông báo nhỏ đang hiện ở đáy palette (Quy chuẩn UI v2 B2).</summary>
        public ObservableCollection<ToastItem> Toasts => Feedback.Toasts.Items;

        /// <summary>Dòng ngữ cảnh dưới tên tab (đang vẽ / đang chọn); rỗng = hiện mô tả tab.</summary>
        public string ContextText => ShellContext.Text;

        public bool HasContext => ContextText.Length > 0;

        public bool HasNoContext => !HasContext;

        /// <summary>Tất cả tab (kể cả đáy thanh icon), để chọn theo mã.</summary>
        public IEnumerable<ShellTab> AllTabs => MainEntries.OfType<ShellTab>().Concat(FooterTabs);

        public ShellTab? Selected
        {
            get => _selected;
            private set => SetProperty(ref _selected, value);
        }

        /// <summary>Thanh tên đang mở rộng (đè lên nội dung; chọn tab hoặc bấm ra ngoài → thu lại).</summary>
        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (SetProperty(ref _isExpanded, value))
                {
                    OnPropertyChanged(nameof(RailIcon));
                    OnPropertyChanged(nameof(RailTip));
                }
            }
        }

        public Geometry RefreshIcon => ShellIcons.Get("refresh");

        /// <summary>Mở bảng Phím tắt (gõ tắt lệnh + phím trong lúc vẽ).</summary>
        public ICommand ShortcutsCommand { get; }

        public Geometry ThemeIcon => ShellIcons.Get(TpaPalette.ThemeId == TPArch.Core.Feedback.ThemeIds.GitHub ? "theme-alt" : TpaPalette.IsDark ? "moon" : "sun");

        /// <summary>"Giao diện: Tối · bấm → GitHub" — vòng đổi Tối → GitHub → Sáng.</summary>
        public string ThemeTip => "Giao diện: " + TPArch.Core.Feedback.ThemeIds.Title(TpaPalette.ThemeId) + " · bấm → " + TPArch.Core.Feedback.ThemeIds.Title(TPArch.Core.Feedback.ThemeIds.Next(TpaPalette.ThemeId));

        public Geometry RailIcon => ShellIcons.Get(_isExpanded ? "rail-close" : "rail");

        public string RailTip => _isExpanded ? "Thu gọn thanh icon" : "Mở rộng: hiện tên các bước";

        public ICommand SelectCommand { get; }

        public ICommand ToggleRailCommand { get; }

        public ICommand CollapseCommand { get; }

        public ICommand ToggleThemeCommand { get; }

        public ICommand RefreshCommand { get; }

        public void Select(ShellTab? tab)
        {
            IsExpanded = false;
            if (tab is null || ReferenceEquals(tab, _selected))
            {
                return;
            }

            if (_selected != null)
            {
                _selected.IsSelected = false;
            }

            tab.IsSelected = true;
            tab.EnsureView();
            Selected = tab;
            if (!tab.IsPlaceholder)
            {
                _preferences.LastTab = tab.Id;
                _preferences.Save();
            }
        }

        /// <summary>Chọn tab theo mã (PaletteTabIds) — vd. bấm một bước quy trình trên tab Dự án. Trả về false nếu không có / là ô "sắp có".</summary>
        public bool SelectById(string? id)
        {
            id = TPArch.Core.Palette.CommandPlacements.CurrentTab(id);
            ShellTab? tab = AllTabs.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.Ordinal) && !t.IsPlaceholder);
            if (tab is null)
            {
                return false;
            }

            Select(tab);
            return true;
        }

        private void ToggleTheme()
        {
            TpaPalette.Apply(TPArch.Core.Feedback.ThemeIds.Next(TpaPalette.ThemeId)); // Tối → GitHub → Sáng → Tối
            _preferences.Theme = TpaPalette.ThemeId;
            _preferences.Save();
        }
    }

    /// <summary>Một ô trên thanh icon.</summary>
    public sealed class ShellTab : ObservableObject
    {
        private readonly Func<object> _createView;
        private object? _view;
        private bool _isSelected;

        public ShellTab(string id, string title, string subtitle, PaletteStage stage, int order, Func<object> createView, bool isPlaceholder = false)
        {
            Id = id ?? string.Empty;
            Title = title ?? string.Empty;
            Subtitle = subtitle ?? string.Empty;
            Stage = stage;
            Order = order;
            IsPlaceholder = isPlaceholder;
            _createView = createView ?? throw new ArgumentNullException(nameof(createView));
            Icon = ShellIcons.Get(Id);
        }

        public static ShellTab From(PaletteTabRegistration registration) =>
            new ShellTab(registration.Id, registration.Title, registration.Subtitle, registration.Stage, registration.Order, registration.CreateView);

        public string Id { get; }

        public string Title { get; }

        public string Subtitle { get; }

        public PaletteStage Stage { get; }

        public int Order { get; }

        /// <summary>Ô của chặng chưa làm: hiện mờ + "sắp có".</summary>
        public bool IsPlaceholder { get; }

        public Geometry Icon { get; }

        public string Tooltip => IsPlaceholder ? Title + " — sắp có" : Title;

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }

        /// <summary>Trang của tab (tạo lần đầu khi mở).</summary>
        public object? View
        {
            get => _view;
            private set => SetProperty(ref _view, value);
        }

        public void EnsureView()
        {
            if (_view != null)
            {
                return;
            }

            try
            {
                View = _createView();
            }
            catch (Exception ex)
            {
                View = ShellPlaceholder.Create(Title, new[] { "Không tạo được trang: " + ex.Message, "Gõ TPA_DIAG và gửi file log." });
            }
        }
    }

    /// <summary>Tiêu đề chặng trên thanh icon (thu gọn: vạch ngăn; mở rộng: chữ nhỏ in hoa).</summary>
    public sealed class StageHeader
    {
        public StageHeader(PaletteStage stage, bool isFirst)
        {
            Stage = stage;
            IsFirst = isFirst;
        }

        public PaletteStage Stage { get; }

        public bool IsFirst { get; }

        public string Caption => Stage switch
        {
            PaletteStage.Setup => "THIẾT LẬP",
            PaletteStage.Model => "DỰNG HÌNH",
            PaletteStage.Drawings => "BẢN VẼ",
            PaletteStage.Publish => "XUẤT BẢN",
            _ => string.Empty,
        };
    }
}
