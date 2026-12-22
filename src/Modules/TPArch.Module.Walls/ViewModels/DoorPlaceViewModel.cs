using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.UI.Mvvm;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Một ô mã cửa "gần đây" trên mini panel lúc đặt (spec door-free-place câu 4): ký hiệu thu nhỏ + mã + phím 1–5.</summary>
    public sealed class DoorPlaceTile : ObservableObject
    {
        private bool _isSelected;

        public DoorPlaceTile(DoorTypeItem item, string key)
        {
            Item = item ?? throw new ArgumentNullException(nameof(item));
            Key = key ?? string.Empty;
        }

        public DoorTypeItem Item { get; }

        public string Code => Item.Code;

        public OpeningTemplate Template => Item.Template;

        public string Symbol => Item.Symbol;

        /// <summary>Phím chọn nhanh (theo bảng Phím tắt, mặc định 1–5); rỗng = chưa gán.</summary>
        public string Key { get; }

        public bool HasKey => Key.Length > 0;

        public string Tip => Item.Code + " · " + Item.Size + (Key.Length > 0 ? " · phím " + Key : string.Empty);

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }
    }

    /// <summary>
    /// Phần riêng lúc ĐẶT cửa trên mini panel cửa (spec door-free-place): hàng 5 ô mã gần đây (trên ô Kiểu), Bước kéo · Hút giữa · Bản lề sát nách, ▸ Cách nách.
    /// Mọi ô nhớ trên máy (AGENTS mục 22 — <see cref="WallsRuntime"/>). Đổi ô → <see cref="OptionsChanged"/> (jig vẽ lại ngay); bấm ô mã → <see cref="TilePicked"/>.
    /// </summary>
    public sealed class DoorPlaceViewModel : ObservableObject
    {
        private string _nachText = string.Empty;

        public DoorPlaceViewModel()
        {
            UseCommand = new RelayCommand(p =>
            {
                if (p is DoorPlaceTile tile)
                {
                    TilePicked?.Invoke(this, tile.Item.Id);
                }
            });
            CommitNachCommand = new RelayCommand(CommitNach);
            Refresh();
        }

        public event EventHandler<string>? TilePicked;

        public event EventHandler? OptionsChanged;

        public ObservableCollection<DoorPlaceTile> Tiles { get; } = new ObservableCollection<DoorPlaceTile>();

        public bool HasTiles => Tiles.Count > 0;

        public ICommand UseCommand { get; }

        public ICommand CommitNachCommand { get; }

        public IReadOnlyList<StepOption> Steps => StepOption.All;

        /// <summary>Bước kéo (dùng chung tường + cửa — <see cref="WallsRuntime.SnapStep"/>).</summary>
        public double Step
        {
            get => WallsRuntime.SnapStep;
            set
            {
                WallsRuntime.SnapStep = value;
                OnPropertyChanged();
                OptionsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool CenterSnap
        {
            get => WallsRuntime.DoorCenterSnap;
            set
            {
                WallsRuntime.DoorCenterSnap = value;
                OnPropertyChanged();
                OptionsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool HingeNear
        {
            get => WallsRuntime.DoorHingeNear;
            set
            {
                WallsRuntime.DoorHingeNear = value;
                OnPropertyChanged();
                OptionsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Mép cửa cách nách (mm, 0 = tắt).</summary>
        public string NachText
        {
            get => _nachText;
            set => SetProperty(ref _nachText, value);
        }

        /// <summary>Nạp hàng ô: <paramref name="types"/> theo thứ tự ô, <paramref name="keys"/> phím từng ô; ô trùng <paramref name="selectedId"/> tô sáng.</summary>
        internal void LoadTiles(IReadOnlyList<DoorType> types, IReadOnlyList<string> keys, string selectedId, ProjectSettings? settings)
        {
            Tiles.Clear();
            for (int i = 0; i < types.Count; i++)
            {
                var tile = new DoorPlaceTile(new DoorTypeItem(types[i], settings), i < keys.Count ? keys[i] : string.Empty)
                {
                    IsSelected = string.Equals(types[i].Id, selectedId, StringComparison.Ordinal),
                };
                Tiles.Add(tile);
            }

            OnPropertyChanged(nameof(HasTiles));
        }

        /// <summary>Tô sáng ô của kiểu đang dùng (không nạp lại hàng ô).</summary>
        internal void Select(string typeId)
        {
            foreach (DoorPlaceTile tile in Tiles)
            {
                tile.IsSelected = string.Equals(tile.Item.Id, typeId, StringComparison.Ordinal);
            }
        }

        /// <summary>Đọc lại các ô từ chỗ nhớ (vd. sau khi bấm G trong lệnh).</summary>
        internal void Refresh()
        {
            _nachText = N(WallsRuntime.DoorNachOffset);
            OnPropertyChanged(nameof(NachText));
            OnPropertyChanged(nameof(Step));
            OnPropertyChanged(nameof(CenterSnap));
            OnPropertyChanged(nameof(HingeNear));
        }

        private void CommitNach()
        {
            if (!double.TryParse((_nachText ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value < 0)
            {
                NachText = N(WallsRuntime.DoorNachOffset); // gõ sai → trả số cũ
                return;
            }

            if (Math.Abs(value - WallsRuntime.DoorNachOffset) > 1e-6)
            {
                WallsRuntime.DoorNachOffset = value;
                OptionsChanged?.Invoke(this, EventArgs.Empty);
            }

            NachText = N(value);
        }

        private static string N(double value) => value.ToString("0", CultureInfo.InvariantCulture);
    }
}
