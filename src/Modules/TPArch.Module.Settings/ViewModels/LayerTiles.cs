using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Settings;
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
        private bool _flash;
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

        /// <summary>Menu chuột phải › Kiểu nét ▸ (17/12 lượt 4): kiểu hay dùng + kiểu của bảng công ty; ✓ kiểu đang dùng.</summary>
        public IReadOnlyList<MenuChoice> LinetypeChoices =>
            LayerStyles.CommonLinetypes.Concat(Members.Select(m => m.Linetype)).Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(t => new MenuChoice(t, string.Equals(t, Linetype, StringComparison.OrdinalIgnoreCase), new RelayCommand(() => Linetype = t))).ToList();

        /// <summary>Menu chuột phải › Độ dày ▸: Mặc định + các độ dày AutoCAD cho phép; ✓ độ dày đang dùng.</summary>
        public IReadOnlyList<MenuChoice> LineWeightChoices =>
            new[] { LayerStyles.DefaultLineWeight }.Concat(LayerStyles.LineWeights)
                .Select(w => new MenuChoice(LayerStyles.LineWeightText(w), w == First.LineWeight,
                    new RelayCommand(() => LineWeightValue = w.ToString(System.Globalization.CultureInfo.InvariantCulture)))).ToList();

        /// <summary>Độ dày đang dùng — chữ mờ bên phải dòng Độ dày: "0.35 mm" / "Mặc định".</summary>
        public string LineWeightText => LayerStyles.LineWeightText(First.LineWeight);

        /// <summary>Kiểu nét — đổi = mọi loại đối tượng trong ô.</summary>
        public string Linetype
        {
            get => First.Linetype;
            set => ForAll(row => row.Linetype = value);
        }

        /// <summary>Độ dày nét (Value của <see cref="LineWeightOptions"/>).</summary>
        public string LineWeightValue
        {
            get => First.LineWeight.ToString(System.Globalization.CultureInfo.InvariantCulture);
            set
            {
                if (int.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int weight))
                {
                    ForAll(row => row.LineWeight = weight);
                }
            }
        }

        /// <summary>Độ trong suốt 0–90 (%).</summary>
        public int Transparency
        {
            get => First.Transparency;
            set => ForAll(row => row.Transparency = value);
        }

        /// <summary>Độ giãn nét (hệ số nhân, 1 = như tool tự tính theo tỷ lệ) — đổi = mọi loại đối tượng trong ô.</summary>
        public double LinetypeFactor
        {
            get => First.LinetypeFactor;
            set => ForAll(row => row.LinetypeFactor = value);
        }

        private void ForAll(Action<LayerRowViewModel> apply)
        {
            foreach (LayerRowViewModel row in Members)
            {
                apply(row);
            }
        }

        public bool IsDashed => First.IsDashed;

        public string StyleText => First.StyleText;

        /// <summary>Loại đối tượng dùng layer này: "Tường BTCT · Cột · Dầm · Sàn".</summary>
        public string Uses => string.Join(" · ", Members.Select(m => m.Name));

        public string Tip => Layer + (RouteMark.Length > 0 ? "  (layer " + RouteMark.ToLowerInvariant() + ")" : string.Empty) + "\n" + Uses + "\n" + StyleText
            + "\nBấm: layer hiện hành · đang chọn đối tượng: đưa vào layer"
            + (IsSystem ? "\nChuột phải: đổi tên, màu" : "\nChuột phải: đổi tên, màu, layer dim / hatch");

        /// <summary>Layer hiện hành (CLAYER) của bản vẽ đang mở.</summary>
        public bool IsCurrent { get => _isCurrent; set => SetProperty(ref _isCurrent, value); }

        /// <summary>Vừa gán đối tượng vào layer này → ô sáng xanh rồi mờ dần (kiểu D 18/12; XAML chạy hiệu ứng khi chuyển false → true).</summary>
        public bool Flash { get => _flash; private set => SetProperty(ref _flash, value); }

        /// <summary>Cho ô sáng xanh thoáng qua (gọi lại được nhiều lần).</summary>
        public void Blink()
        {
            Flash = false;
            Flash = true;
        }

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

        /// <summary>Đang đổi tên ngay trên ô (layer mới thêm); Enter / bấm ra ngoài = xong, Esc = bỏ.</summary>
        public bool IsRenaming { get => _isRenaming; set => SetProperty(ref _isRenaming, value); }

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

        /// <summary>Ô Tên trong menu chuột phải (17/12 lượt 7): đổi tên như <see cref="CommitRename"/> — rỗng / như cũ → thôi.</summary>
        public void ApplyName(string? text)
        {
            string name = (text ?? string.Empty).Trim();
            if (name.Length > 0 && !string.Equals(name, Layer, StringComparison.Ordinal))
            {
                Layer = name;
            }
        }

        /// <summary>Tên ô gõ trong menu chuột phải (Tag của ô).</summary>
        public const string FieldName = "Name";

        public const string FieldTransparency = "Transparency";

        /// <summary>Số trong ô Trong suốt của menu chuột phải ("30" — đơn vị % hiện trong ô; gõ thẳng trong menu, 17/12 lượt 7).</summary>
        public string TransparencyValue => Transparency.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Ghi số vừa gõ trong ô Trong suốt (Enter / rời ô; kẹp 0–90). Số sai → giữ số cũ, trả false (view báo).</summary>
        public bool ApplyTransparency(string? text)
        {
            if (string.Equals((text ?? string.Empty).Trim(), TransparencyValue, StringComparison.Ordinal))
            {
                return true; // chưa gõ gì (rời ô) — không đánh dấu thay đổi
            }

            if (!TileFieldInput.TryTransparency(text, out int percent))
            {
                return false;
            }

            Transparency = percent;
            return true;
        }

        public const string FieldLinetypeScale = "LinetypeScale";

        /// <summary>Số trong ô Giãn nét của menu chuột phải ("1", "0.5" — hệ số nhân, ký hiệu × hiện trong ô).</summary>
        public string LinetypeScaleValue => TileFieldInput.Format(LinetypeFactor);

        /// <summary>Ghi hệ số vừa gõ trong ô Giãn nét (Enter / rời ô; kẹp 0,01–100). Số sai / ≤ 0 → giữ số cũ, trả false (view báo).</summary>
        public bool ApplyLinetypeScale(string? text)
        {
            if (string.Equals((text ?? string.Empty).Trim(), LinetypeScaleValue, StringComparison.Ordinal))
            {
                return true; // chưa gõ gì (rời ô) — không đánh dấu thay đổi
            }

            if (!TileFieldInput.TryLinetypeFactor(text, out double factor))
            {
                return false;
            }

            double old = LinetypeFactor;
            LinetypeFactor = factor;
            if (Math.Abs(old - LinetypeFactor) > 1e-9)
            {
                FactorEdited?.Invoke(this);
            }

            return true;
        }

        /// <summary>Người dùng vừa gõ độ giãn nét khác số cũ (tab đồng bộ CELTSCALE khi ô đang hiện hành — 18/12).</summary>
        public event Action<LayerTileViewModel>? FactorEdited;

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
            else if (e.PropertyName == nameof(LayerRowViewModel.Linetype) || e.PropertyName == nameof(LayerRowViewModel.LineWeight)
                     || e.PropertyName == nameof(LayerRowViewModel.Transparency) || e.PropertyName == nameof(LayerRowViewModel.LinetypeFactor))
            {
                OnPropertyChanged(nameof(LinetypeFactor));
                OnPropertyChanged(nameof(LinetypeScaleValue));
                OnPropertyChanged(nameof(Linetype));
                OnPropertyChanged(nameof(LineWeightValue));
                OnPropertyChanged(nameof(Transparency));
                OnPropertyChanged(nameof(TransparencyValue));
                OnPropertyChanged(nameof(LinetypeChoices));
                OnPropertyChanged(nameof(LineWeightChoices));
                OnPropertyChanged(nameof(LineWeightText));
                OnPropertyChanged(nameof(IsDashed));
                OnPropertyChanged(nameof(StyleText));
                OnPropertyChanged(nameof(Tip));
            }
        }
    }

    /// <summary>Một dòng danh sách con trong menu chuột phải (kiểu nét, độ dày): chữ · ✓ đang dùng · lệnh chọn.</summary>
    public sealed class MenuChoice
    {
        public MenuChoice(string label, bool isChecked, ICommand command)
        {
            Label = label;
            IsChecked = isChecked;
            Command = command;
        }

        public string Label { get; }

        public bool IsChecked { get; }

        public ICommand Command { get; }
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
