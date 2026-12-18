using System;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Walls;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Một thay đổi trên mini panel hốc (chỉ ô vừa đổi có giá trị).</summary>
    public sealed class NicheQuickPatch
    {
        public double? Width { get; set; }

        public double? Depth { get; set; }

        public double? Sill { get; set; }

        public double? Height { get; set; }

        public double? Top { get; set; }

        public bool? LintelTop { get; set; }

        public bool? LintelBottom { get; set; }

        public string? Name { get; set; }

        public bool Flip { get; set; }

        public bool Delete { get; set; }

        /// <summary>Áp lên hốc (số kẹp ở <see cref="NicheRules.Normalize"/>); hốc tự do bỏ qua rộng / sâu (đọc từ hình).</summary>
        public void ApplyTo(WallNiche niche)
        {
            if (niche is null)
            {
                return;
            }

            if (!niche.IsFree)
            {
                niche.Width = Width ?? niche.Width;
                niche.Depth = Depth ?? niche.Depth;
            }

            niche.Sill = Sill ?? niche.Sill;
            niche.Height = Height ?? niche.Height;
            if (Top.HasValue)
            {
                NicheRules.SetTop(niche, Top.Value);
            }

            niche.LintelTop = LintelTop ?? niche.LintelTop;
            niche.LintelBottom = LintelBottom ?? niche.LintelBottom;
            niche.Name = Name ?? niche.Name;
            NicheRules.Normalize(niche);
        }
    }

    /// <summary>
    /// Nội dung mini panel hốc tường (spec walls/niche.md): lớp ngoài Rộng · Sâu · Bậu · Cao · Đỉnh + Lật mặt / Xóa; ▸ Nâng cao: lanh tô trên, đà dưới bậu, mã. Gõ số + Enter (hoặc rời ô)
    /// = áp; mỗi thay đổi → <see cref="Changed"/>.
    /// </summary>
    public sealed class NicheQuickViewModel : ObservableObject
    {
        private bool _loading;
        private bool _isEdit;
        private bool _isFree;
        private string _width = string.Empty;
        private string _depth = string.Empty;
        private string _sill = string.Empty;
        private string _height = string.Empty;
        private string _top = string.Empty;
        private string _name = string.Empty;
        private bool _lintelTop;
        private bool _lintelBottom;
        private string _info = string.Empty;
        private WallNiche _committed = new WallNiche();

        public NicheQuickViewModel()
        {
            FlipCommand = new RelayCommand(() => Raise(new NicheQuickPatch { Flip = true }));
            DeleteCommand = new RelayCommand(() => Raise(new NicheQuickPatch { Delete = true }), () => _isEdit);
            CommitWidthCommand = new RelayCommand(() => Commit(_width, _committed.Width, v => new NicheQuickPatch { Width = v }));
            CommitDepthCommand = new RelayCommand(() => Commit(_depth, _committed.Depth, v => new NicheQuickPatch { Depth = v }));
            CommitSillCommand = new RelayCommand(() => Commit(_sill, _committed.Sill, v => new NicheQuickPatch { Sill = v }, allowZero: true));
            CommitHeightCommand = new RelayCommand(() => Commit(_height, _committed.Height, v => new NicheQuickPatch { Height = v }));
            CommitTopCommand = new RelayCommand(() => Commit(_top, _committed.Top, v => new NicheQuickPatch { Top = v }));
            CommitNameCommand = new RelayCommand(() =>
            {
                string name = (_name ?? string.Empty).Trim();
                if (!string.Equals(name, _committed.Name ?? string.Empty, StringComparison.Ordinal))
                {
                    _committed.Name = name;
                    Raise(new NicheQuickPatch { Name = name });
                }
            });
        }

        public event EventHandler<NicheQuickPatch>? Changed;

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

        /// <summary>Hốc tự do (vẽ từ nét): rộng / sâu theo hình, không gõ được.</summary>
        public bool IsFree
        {
            get => _isFree;
            private set
            {
                if (SetProperty(ref _isFree, value))
                {
                    OnPropertyChanged(nameof(CanSize));
                }
            }
        }

        public bool CanSize => !_isFree;

        public string WidthText
        {
            get => _width;
            set => SetProperty(ref _width, value ?? string.Empty);
        }

        public string DepthText
        {
            get => _depth;
            set => SetProperty(ref _depth, value ?? string.Empty);
        }

        public string SillText
        {
            get => _sill;
            set => SetProperty(ref _sill, value ?? string.Empty);
        }

        public string HeightText
        {
            get => _height;
            set => SetProperty(ref _height, value ?? string.Empty);
        }

        public string TopText
        {
            get => _top;
            set => SetProperty(ref _top, value ?? string.Empty);
        }

        public string NameText
        {
            get => _name;
            set => SetProperty(ref _name, value ?? string.Empty);
        }

        public bool LintelTop
        {
            get => _lintelTop;
            set
            {
                if (SetProperty(ref _lintelTop, value) && !_loading)
                {
                    _committed.LintelTop = value;
                    Raise(new NicheQuickPatch { LintelTop = value });
                }
            }
        }

        public bool LintelBottom
        {
            get => _lintelBottom;
            set
            {
                if (SetProperty(ref _lintelBottom, value) && !_loading)
                {
                    _committed.LintelBottom = value;
                    Raise(new NicheQuickPatch { LintelBottom = value });
                }
            }
        }

        /// <summary>Dòng mờ dưới các ô: hốc xuyên / tự do, bề dày tường.</summary>
        public string Info
        {
            get => _info;
            private set => SetProperty(ref _info, value);
        }

        public ICommand FlipCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand CommitWidthCommand { get; }

        public ICommand CommitDepthCommand { get; }

        public ICommand CommitSillCommand { get; }

        public ICommand CommitHeightCommand { get; }

        public ICommand CommitTopCommand { get; }

        public ICommand CommitNameCommand { get; }

        internal void Load(bool isEdit, WallNiche niche)
        {
            _loading = true;
            try
            {
                _committed = niche.Clone();
                IsEdit = isEdit;
                IsFree = niche.IsFree;
                WidthText = N(niche.Width);
                DepthText = N(niche.Depth);
                SillText = N(niche.Sill);
                HeightText = N(niche.Height);
                TopText = N(niche.Top);
                NameText = niche.Name ?? string.Empty;
                LintelTop = niche.LintelTop;
                LintelBottom = niche.LintelBottom;
                bool through = NicheRules.Through(niche, niche.Thickness) && !niche.IsFree;
                string wall = niche.Thickness > 0 ? "tường " + N(niche.Thickness) : string.Empty;
                Info = string.Join(" · ", new[] { niche.IsFree ? "hốc tự do" : through ? "hốc xuyên" : string.Empty, wall }.Where(s => s.Length > 0));
            }
            finally
            {
                _loading = false;
            }
        }

        private void Commit(string text, double committed, Func<double, NicheQuickPatch> make, bool allowZero = false)
        {
            if (!TryParse(text, out double value) || value < 0 || (!allowZero && value < NicheRules.MinSize) || Math.Abs(value - committed) < 0.05)
            {
                return;
            }

            NicheQuickPatch patch = make(value);
            patch.ApplyTo(_committed);
            Raise(patch);
        }

        private void Raise(NicheQuickPatch patch)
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
