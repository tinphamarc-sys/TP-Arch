using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Module.Interior.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Interior.ViewModels
{
    /// <summary>
    /// Nội dung mini panel đồ nội thất (R4b): chọn đồ (nhóm · tên), B × S (đồ dựng sẵn), áp tường (khi đặt), xoay 90°, lật 180°, xóa (khi sửa).
    /// </summary>
    public sealed class FurnitureQuickViewModel : ObservableObject
    {
        private bool _loading;
        private bool _isEdit;
        private FurnitureChoice? _selected;
        private string _width = string.Empty;
        private string _depth = string.Empty;
        private bool _snap = true;
        private string _info = string.Empty;

        public FurnitureQuickViewModel()
        {
            RotateCommand = new RelayCommand(() => Raise(new FurnitureQuickPatch { Rotate90 = true }));
            OpenLibraryCommand = new RelayCommand(OpenLibrary);
            FlipCommand = new RelayCommand(() => Raise(new FurnitureQuickPatch { Flip = true }));
            DeleteCommand = new RelayCommand(() => Raise(new FurnitureQuickPatch { Delete = true }), () => _isEdit);
            CommitSizeCommand = new RelayCommand(CommitSize);
        }

        public event EventHandler<FurnitureQuickPatch>? Changed;

        public ObservableCollection<FurnitureChoice> Choices { get; } = new ObservableCollection<FurnitureChoice>();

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
            get => _snap;
            set
            {
                if (SetProperty(ref _snap, value) && !_loading)
                {
                    Raise(new FurnitureQuickPatch { SnapToWall = value });
                }
            }
        }

        public string Info
        {
            get => _info;
            private set => SetProperty(ref _info, value);
        }

        /// <summary>Mở thư mục thư viện đồ cá nhân trong Explorer (chép .dwg vào là hiện trong ô Đồ) — chuyển từ tab Nội thất cũ (V2 06/12).</summary>
        public ICommand OpenLibraryCommand { get; }

        public ICommand RotateCommand { get; }

        public ICommand FlipCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand CommitSizeCommand { get; }

        internal void Load(bool isEdit, IEnumerable<FurnitureChoice> choices, string selectedId, double width, double depth, bool snap, string info)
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
                WidthValue = width > 0 ? N(width) : string.Empty;
                DepthValue = depth > 0 ? N(depth) : string.Empty;
                SnapToWall = snap;
                Info = info ?? string.Empty;
            }
            finally
            {
                _loading = false;
            }
        }

        private void CommitSize()
        {
            if (!CanResize || !TryParse(_width, out double w) || !TryParse(_depth, out double d) || w < 100 || d < 100)
            {
                return;
            }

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
