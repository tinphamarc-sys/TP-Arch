using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Shortcuts;
using TPArch.Module.Interior.Services;
using TPArch.UI.Mvvm;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Interior.ViewModels
{
    /// <summary>Một ô đồ gần đây trên mini panel: hình thu nhỏ + tên + phím 1–5.</summary>
    public sealed class FurnitureTile
    {
        public FurnitureTile(FurnitureChoice choice, string key, bool selected)
        {
            Choice = choice ?? throw new ArgumentNullException(nameof(choice));
            Key = key ?? string.Empty;
            IsSelected = selected;
        }

        public FurnitureChoice Choice { get; }

        public string Name => Choice.Name;

        /// <summary>Mã hình dựng sẵn; block → rỗng (ô vẽ khung chung).</summary>
        public string Kind => Choice.IsBuiltin ? Choice.Key : string.Empty;

        public double ItemWidth => Choice.Width;

        public double ItemDepth => Choice.Depth;

        /// <summary>Phím chọn nhanh khi đang đặt; rỗng = không có.</summary>
        public string Key { get; }

        public bool HasKey => Key.Length > 0;

        public bool IsSelected { get; }

        public string Tip => Choice.Name + " · " + (Choice.IsBuiltin ? Choice.SizeText : Choice.Category) + (HasKey ? " · phím " + Key : string.Empty);
    }

    /// <summary>
    /// Nội dung mini panel đồ nội thất (spec furniture-free-place phần 1): 5 ô hình gần đây, danh sách, rộng × sâu (đồ dựng sẵn), áp tường + bước kéo (khi đặt), xoay 90°,
    /// lật gương, xóa (khi sửa).
    /// </summary>
    public sealed class FurnitureQuickViewModel : ObservableObject
    {
        private bool _loading;
        private bool _isEdit;
        private FurnitureChoice? _selected;
        private string _width = string.Empty;
        private string _depth = string.Empty;
        private double _loadedWidth;
        private double _loadedDepth;

        public FurnitureQuickViewModel()
        {
            RotateCommand = new RelayCommand(() => Raise(new FurnitureQuickPatch { Rotate90 = true }));
            OpenLibraryCommand = new RelayCommand(OpenLibrary);
            FlipCommand = new RelayCommand(() => Raise(new FurnitureQuickPatch { Flip = true }));
            DeleteCommand = new RelayCommand(() => Raise(new FurnitureQuickPatch { Delete = true }), () => _isEdit);
            CommitSizeCommand = new RelayCommand(CommitSize);
            UseCommand = new RelayCommand(p =>
            {
                if (p is FurnitureTile tile && !tile.IsSelected)
                {
                    Raise(new FurnitureQuickPatch { ChoiceId = tile.Choice.Id });
                }
            });
        }

        public event EventHandler<FurnitureQuickPatch>? Changed;

        public ObservableCollection<FurnitureChoice> Choices { get; } = new ObservableCollection<FurnitureChoice>();

        /// <summary>5 ô hình: dùng gần đây trước.</summary>
        public ObservableCollection<FurnitureTile> Tiles { get; } = new ObservableCollection<FurnitureTile>();

        public ICommand UseCommand { get; }

        public bool IsEdit
        {
            get => _isEdit;
            private set
            {
                if (SetProperty(ref _isEdit, value))
                {
                    OnPropertyChanged(nameof(IsPlace));
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public bool IsPlace => !_isEdit;

        public FurnitureChoice? Selected
        {
            get => _selected;
            set
            {
                if (SetProperty(ref _selected, value))
                {
                    OnPropertyChanged(nameof(CanResize));
                    if (!_loading && value != null)
                    {
                        _loading = true;
                        try
                        {
                            WidthValue = N(value.Width);
                            DepthValue = N(value.Depth);
                        }
                        finally
                        {
                            _loading = false;
                        }

                        Raise(new FurnitureQuickPatch { ChoiceId = value.Id });
                    }
                }
            }
        }

        /// <summary>Đổi được B × S (đồ dựng sẵn).</summary>
        public bool CanResize => _selected?.IsBuiltin == true;

        public string WidthValue
        {
            get => _width;
            set => SetProperty(ref _width, value ?? string.Empty);
        }

        public string DepthValue
        {
            get => _depth;
            set => SetProperty(ref _depth, value ?? string.Empty);
        }

        public bool SnapToWall
        {
            get => InteriorRuntime.FurnitureSnap;
            set
            {
                if (InteriorRuntime.FurnitureSnap != value)
                {
                    InteriorRuntime.FurnitureSnap = value;
                    OnPropertyChanged();
                    Raise(new FurnitureQuickPatch { Options = true });
                }
            }
        }

        public IReadOnlyList<StepOption> Steps => StepOption.All;

        /// <summary>Khoảng tới góc / đồ bên cạnh làm tròn theo bước này (mm, 0 = tắt).</summary>
        public double Step
        {
            get => InteriorRuntime.FurnitureStep;
            set
            {
                if (_loading || Math.Abs(InteriorRuntime.FurnitureStep - value) < 1e-9)
                {
                    return;
                }

                InteriorRuntime.FurnitureStep = value;
                OnPropertyChanged();
                Raise(new FurnitureQuickPatch { Options = true });
            }
        }

        public string RotateTip => "Xoay 90°" + (_isEdit ? string.Empty : " · " + ToolShortcuts.KeyName(ToolActions.Rotate));

        public string FlipTip => "Lật gương" + (_isEdit ? string.Empty : " · " + ToolShortcuts.KeyName(ToolActions.Flip));

        public string SizeTip => CanResize ? "Enter để áp" : "Block giữ cỡ gốc";

        /// <summary>Mở thư mục thư viện đồ cá nhân trong Explorer (chép .dwg vào là hiện trong ô Đồ) — chuyển từ tab Nội thất cũ (V2 06/12).</summary>
        public ICommand OpenLibraryCommand { get; }

        public ICommand RotateCommand { get; }

        public ICommand FlipCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand CommitSizeCommand { get; }

        internal void Load(bool isEdit, IEnumerable<FurnitureChoice> choices, string selectedId, double width, double depth)
        {
            _loading = true;
            try
            {
                IsEdit = isEdit;
                List<FurnitureChoice> list = choices.ToList();
                if (!Choices.Select(c => c.Id).SequenceEqual(list.Select(c => c.Id)))
                {
                    Choices.Clear();
                    foreach (FurnitureChoice choice in list)
                    {
                        Choices.Add(choice);
                    }
                }

                Selected = Choices.FirstOrDefault(c => c.Id == selectedId);
                (_loadedWidth, _loadedDepth) = (width, depth);
                WidthValue = width > 0 ? N(width) : string.Empty;
                DepthValue = depth > 0 ? N(depth) : string.Empty;
                OnPropertyChanged(nameof(SnapToWall));
                OnPropertyChanged(nameof(Step));
                OnPropertyChanged(nameof(RotateTip));
                OnPropertyChanged(nameof(FlipTip));
                OnPropertyChanged(nameof(SizeTip));
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>Nạp hàng ô hình; ô trùng <paramref name="selectedId"/> tô sáng, <paramref name="keys"/> = phím từng ô (sửa: không có).</summary>
        internal void LoadTiles(IReadOnlyList<FurnitureChoice> tiles, IReadOnlyList<string> keys, string selectedId)
        {
            Tiles.Clear();
            for (int i = 0; i < tiles.Count; i++)
            {
                Tiles.Add(new FurnitureTile(tiles[i], i < keys.Count ? keys[i] : string.Empty, tiles[i].Id == selectedId));
            }
        }

        private void CommitSize()
        {
            if (!CanResize)
            {
                return;
            }

            if (!TryParse(_width, out double w) || !TryParse(_depth, out double d) || w < FurnitureQuickPatch.MinSize || d < FurnitureQuickPatch.MinSize)
            {
                WidthValue = N(_loadedWidth); // gõ sai → trả số cũ
                DepthValue = N(_loadedDepth);
                return;
            }

            if (Math.Abs(w - _loadedWidth) < 0.05 && Math.Abs(d - _loadedDepth) < 0.05)
            {
                return; // rời ô mà không đổi số
            }

            (_loadedWidth, _loadedDepth) = (w, d);
            Raise(new FurnitureQuickPatch { Width = w, Depth = d });
        }

        private void Raise(FurnitureQuickPatch patch)
        {
            if (!_loading)
            {
                Changed?.Invoke(this, patch);
            }
        }

        private static string N(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);

        private static bool TryParse(string text, out double value) =>
            double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        private static void OpenLibrary()
        {
            try
            {
                System.IO.Directory.CreateDirectory(FurnitureLibrary.Folder);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + FurnitureLibrary.Folder + "\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                InteriorRuntime.Logger?.Warn("Không mở được thư mục thư viện đồ: " + ex.Message);
                TPArch.UI.Feedback.Toasts.Warning("Không mở được thư mục thư viện");
            }
        }
    }
}
