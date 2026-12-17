using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Settings.ViewModels
{
    /// <summary>
    /// Một ô layer trên tab ⚙ Tiêu chuẩn (người dùng chốt 17/12, spec settings/system-layers.md): MỘT tên layer, gom mọi loại đối tượng dùng chung (Core <c>LayerGroups</c>).
    /// Sửa tên / màu ở ô = sửa mọi dòng trong nhóm. Bấm = layer hiện hành (chưa chọn gì) / gán (đang chọn); chuột phải (layer thường) = làm layer dim / hatch.
    /// </summary>
    public sealed class LayerTileViewModel : ObservableObject
    {
        private bool _isCurrent;
        private bool _isDimLayer;
        private bool _isHatchLayer;
        private bool _settingLayer;

        public LayerTileViewModel(IReadOnlyList<LayerRowViewModel> members, bool isSystem, IColorPicker colorPicker)
        {
            if (members is null || members.Count == 0)
            {
                throw new ArgumentException("Ô layer cần ít nhất một dòng.", nameof(members));
            }

            Members = members;
            IsSystem = isSystem;
            First.PropertyChanged += OnFirstChanged;
            PickColorCommand = new RelayCommand(() =>
            {
                short? picked = colorPicker.Pick(Color);
                if (picked.HasValue)
                {
                    Color = picked.Value;
                }
            });
            RenameCommand = new RelayCommand(StartRename);
        }

        public IReadOnlyList<LayerRowViewModel> Members { get; }

        public LayerRowViewModel First => Members[0];

        /// <summary>Id dòng đầu — id lưu cho layer dim / hatch của bộ chuẩn.</summary>
        public string Id => First.Id;

        public bool IsSystem { get; }

        /// <summary>Layer thường (menu chuột phải có Làm layer dim / hatch).</summary>
        public bool IsNormal => !IsSystem;

        /// <summary>Tên layer đúng như trong bản vẽ (vd. A_Dim — người dùng 17/12: không bỏ tiền tố). Đổi = đổi mọi dòng chung layer.</summary>
        public string Layer
        {
            get => First.Layer;
            set
            {
                _settingLayer = true; // đổi xong cả nhóm mới báo — tab xếp lại ô theo tên mới một lần
                try
                {
                    foreach (LayerRowViewModel row in Members)
                    {
                        row.Layer = value;
                    }
                }
                finally
                {
                    _settingLayer = false;
                }

                OnPropertyChanged(nameof(Layer));
                OnPropertyChanged(nameof(Tip));
            }
        }

        public short Color
        {
            get => First.Color;
            set
            {
                foreach (LayerRowViewModel row in Members)
                {
                    row.Color = value;
                }
            }
        }

        public ICommand PickColorCommand { get; }

        public bool IsDashed => First.IsDashed;

        public string StyleText => First.StyleText;

        /// <summary>Loại đối tượng dùng layer này: "Tường BTCT · Cột · Dầm · Sàn".</summary>
        public string Uses => string.Join(" · ", Members.Select(m => m.Name));

        public string Tip => Layer + (RouteMark.Length > 0 ? "  (layer " + RouteMark.ToLowerInvariant() + ")" : string.Empty) + "\n" + Uses + "\n" + StyleText
            + "\nBấm: layer hiện hành · đang chọn đối tượng: đưa vào layer"
            + (IsSystem ? "\nChuột phải: đổi tên, màu" : "\nChuột phải: đổi tên, màu, layer dim / hatch");

        /// <summary>Layer hiện hành (CLAYER) của bản vẽ đang mở.</summary>
        public bool IsCurrent { get => _isCurrent; set => SetProperty(ref _isCurrent, value); }

        public bool IsDimLayer
        {
            get => _isDimLayer;
            set
            {
                if (SetProperty(ref _isDimLayer, value))
                {
                    OnRouteChanged();
                }
            }
        }

        public bool IsHatchLayer
        {
            get => _isHatchLayer;
            set
            {
                if (SetProperty(ref _isHatchLayer, value))
                {
                    OnRouteChanged();
                }
            }
        }

        /// <summary>Chữ nhỏ cạnh nét cam: "Dim", "Hatch", "Dim · Hatch".</summary>
        public string RouteMark => _isDimLayer && _isHatchLayer ? "Dim · Hatch" : _isDimLayer ? "Dim" : _isHatchLayer ? "Hatch" : string.Empty;

        /// <summary>Chữ cam trên ô layer dim / hatch của bộ chuẩn (người dùng chốt 17/12 thay 2 ô Dim / Hatch cuối nhóm; ô 4 cột hẹp): "D", "H", "DH".</summary>
        public string RouteLetter => (_isDimLayer ? "D" : string.Empty) + (_isHatchLayer ? "H" : string.Empty);

        /// <summary>Đang đổi tên ngay trên ô (chuột phải › Đổi tên…, layer mới thêm); Enter / bấm ra ngoài = xong, Esc = bỏ.</summary>
        public bool IsRenaming { get => _isRenaming; set => SetProperty(ref _isRenaming, value); }

        public ICommand RenameCommand { get; }

        /// <summary>Chữ đang gõ trong ô đổi tên.</summary>
        public string EditName { get => _editName; set => SetProperty(ref _editName, value ?? string.Empty); }

        public void StartRename()
        {
            EditName = Layer;
            IsRenaming = true;
        }

        /// <summary>Enter: đổi tên (rỗng / như cũ → thôi). Đổi = mọi loại đối tượng trong ô; tab gộp / tách ô theo tên mới.</summary>
        public void CommitRename()
        {
            string name = EditName.Trim();
            IsRenaming = false;
            if (name.Length > 0 && !string.Equals(name, Layer, StringComparison.Ordinal))
            {
                Layer = name;
            }
        }

        public void CancelRename() => IsRenaming = false;

        private bool _isRenaming;
        private string _editName = string.Empty;

        private void OnRouteChanged()
        {
            OnPropertyChanged(nameof(RouteMark));
            OnPropertyChanged(nameof(RouteLetter));
            OnPropertyChanged(nameof(Tip));
        }

        public bool Matches(string filter) =>
            filter.Length == 0
            || Layer.IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) >= 0
            || Members.Any(m => (m.Name ?? string.Empty).IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) >= 0);

        /// <summary>Bỏ nghe dòng đầu (ô bị thay khi xếp lại).</summary>
        public void Detach() => First.PropertyChanged -= OnFirstChanged;

        private void OnFirstChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(LayerRowViewModel.Layer))
            {
                if (_settingLayer)
                {
                    return;
                }

                OnPropertyChanged(nameof(Layer));
                OnPropertyChanged(nameof(Tip));
            }
            else if (e.PropertyName == nameof(LayerRowViewModel.Color))
            {
                OnPropertyChanged(nameof(Color));
            }
        }
    }

    /// <summary>
    /// Ô cuối nhóm Layer thường: layer dim (DIMLAYER) / layer hatch (HPLAYER) đang đặt trong bộ chuẩn. Bấm = như ô layer đó; chuột phải › Theo layer hiện hành = tắt.
    /// </summary>
    public sealed class LayerRouteViewModel : ObservableObject
    {
        private LayerTileViewModel? _tile;

        public LayerRouteViewModel(string title)
        {
            Title = title;
        }

        /// <summary>"Dim" / "Hatch".</summary>
        public string Title { get; }

        public LayerTileViewModel? Tile
        {
            get => _tile;
            set
            {
                if (SetProperty(ref _tile, value))
                {
                    OnPropertyChanged(nameof(IsOn));
                    OnPropertyChanged(nameof(LayerText));
                    OnPropertyChanged(nameof(Tip));
                }
            }
        }

        public bool IsOn => _tile != null;

        /// <summary>Tên layer, hoặc "Theo hiện hành" khi tắt.</summary>
        public string LayerText => _tile?.Layer ?? "Theo hiện hành";

        public string Tip => _tile is null
            ? Title + " mới theo layer hiện hành (như AutoCAD gốc)\nChuột phải một ô layer › Làm layer " + Title.ToLowerInvariant()
            : Title + " mới tự vào layer " + _tile.Layer + "\nChuột phải: theo layer hiện hành";

        /// <summary>Tên layer đổi trên ô → chữ trên ô cuối đổi theo.</summary>
        public void Refresh()
        {
            OnPropertyChanged(nameof(LayerText));
            OnPropertyChanged(nameof(Tip));
        }
    }
}
