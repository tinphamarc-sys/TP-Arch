using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.Core.Interior;
using TPArch.Module.Interior.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Interior.ViewModels
{
    /// <summary>Việc trên thư viện biên dạng (ô hình + menu chuột phải, spec interior/ceiling-molding.md câu 6).</summary>
    public enum MoldingLibraryAction
    {
        /// <summary>⌖ cạnh ô hình: lấy biên dạng mới từ polyline kín.</summary>
        Pick,
        SetDefault,
        Repick,
        Flip,
        Insert,
        Duplicate,
        Delete,

        /// <summary>Lưu bảng nhập (Mã, Tên, Vật liệu, Mã NCC, Giá) — biên dạng mới hoặc đổi tên / thông tin.</summary>
        Save,

        /// <summary>⌖ Nét trần: gắn chỉ đang sửa vào phòng.</summary>
        Bind,
    }

    public sealed class MoldingLibraryRequest
    {
        public MoldingLibraryRequest(MoldingLibraryAction action, string code, MoldingProfile? profile = null)
        {
            Action = action;
            Code = code ?? string.Empty;
            Profile = profile;
        }

        public MoldingLibraryAction Action { get; }

        /// <summary>Mã biên dạng (khi Lưu: mã CŨ — đổi mã = đổi tên file).</summary>
        public string Code { get; }

        public MoldingProfile? Profile { get; }
    }

    /// <summary>Một ô hình biên dạng (hình thu nhỏ vẽ từ đỉnh biên dạng, góc trần – tường ở trên trái).</summary>
    public sealed class MoldingTile : ObservableObject
    {
        private bool _isSelected;

        public MoldingTile(MoldingProfile profile)
        {
            Profile = profile;
            Data = Thumbnail(profile);
        }

        public MoldingProfile Profile { get; }

        public string Code => Profile.Code;

        public bool IsBuiltIn => MoldingProfiles.IsBuiltIn(Profile.Code);

        /// <summary>Sửa được (biên dạng của tool chỉ nhân bản được).</summary>
        public bool IsUser => !IsBuiltIn;

        public Geometry Data { get; }

        public string Tip
        {
            get
            {
                string material = string.IsNullOrWhiteSpace(Profile.Material) ? string.Empty : " · " + Profile.Material;
                return $"{Profile.Code} {Profile.Name}{material} · {Profile.Width:0}×{Profile.Height:0}";
            }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }

        private static Geometry Thumbnail(MoldingProfile profile)
        {
            const double box = 22, pad = 3;
            double w = Math.Max(profile.Width, 1), h = Math.Max(profile.Height, 1);
            double s = box / Math.Max(w, h);
            var sb = new StringBuilder();
            for (int i = 0; i < profile.Points.Count; i++)
            {
                MoldingPoint p = profile.Points[i];
                sb.Append(i == 0 ? "M" : " L")
                    .Append((pad + (p.X * s)).ToString("0.##", CultureInfo.InvariantCulture)).Append(',')
                    .Append((pad + (p.Y * s)).ToString("0.##", CultureInfo.InvariantCulture));
            }

            sb.Append(" Z");
            try
            {
                Geometry geometry = Geometry.Parse(sb.ToString());
                geometry.Freeze();
                return geometry;
            }
            catch (FormatException)
            {
                return Geometry.Empty;
            }
        }
    }

    /// <summary>
    /// Nội dung mini panel chỉ trần (spec interior/ceiling-molding.md, demo lượt 5 người dùng duyệt 20/12):
    /// đầu bảng ⇄ Lật · 🗑 Xóa; [Tự do | Phòng] (+ ⌖ Nét trần) · [Vát | Vuông]; 4 ô biên dạng gần đây + ⌖ lấy hình · ▤ cả thư viện; Cao · Rộng · 🔒 · Cos một hàng;
    /// ▸ Nâng cao: [Gân | Viền] · Mã · Giá. Đổi ô = <see cref="Changed"/>; việc trên thư viện = <see cref="Library"/>.
    /// </summary>
    public sealed class MoldingQuickViewModel : ObservableObject
    {
        private const int RecentCount = 4;

        private bool _loading;
        private bool _isEdit;
        private bool _isSection;
        private bool _isRoom;
        private bool _square;
        private bool _outlineOnly;
        private bool _lockRatio = true;
        private bool _showAll;
        private string _width = string.Empty;
        private string _height = string.Empty;
        private string _cos = string.Empty;
        private string _supplier = string.Empty;
        private string _price = string.Empty;
        private string _room = string.Empty;
        private CeilingMolding _committed = new CeilingMolding();
        private IReadOnlyList<MoldingProfile> _library = MoldingProfiles.BuiltIn;
        private IReadOnlyList<string> _recent = Array.Empty<string>();

        // Bảng nhập biên dạng (lưu mới / đổi tên / thông tin).
        private bool _editorVisible;
        private string _editorTitle = string.Empty;
        private string _editorOldCode = string.Empty;
        private MoldingProfile? _editorProfile;
        private string _editCode = string.Empty;
        private string _editName = string.Empty;
        private string _editMaterial = string.Empty;
        private string _editSupplier = string.Empty;
        private string _editPrice = string.Empty;
        private string _editorError = string.Empty;

        public MoldingQuickViewModel()
        {
            FlipCommand = new RelayCommand(() => Raise(new MoldingPatch { Flip = true }));
            DeleteCommand = new RelayCommand(() => Raise(new MoldingPatch { Delete = true }), () => _isEdit);
            BindCommand = new RelayCommand(() => Ask(MoldingLibraryAction.Bind, string.Empty));
            PickCommand = new RelayCommand(() => Ask(MoldingLibraryAction.Pick, string.Empty));
            ToggleAllCommand = new RelayCommand(() => ShowAll = !ShowAll);
            UseCommand = new RelayCommand(p => Use(p as MoldingTile));
            DefaultCommand = new RelayCommand(p => AskTile(p, MoldingLibraryAction.SetDefault));
            RenameCommand = new RelayCommand(p => OpenEditor(p as MoldingTile, "Đổi tên", false), p => (p as MoldingTile)?.IsUser == true);
            InfoCommand = new RelayCommand(p => OpenEditor(p as MoldingTile, "Thông tin", true));
            RepickCommand = new RelayCommand(p => AskTile(p, MoldingLibraryAction.Repick), p => (p as MoldingTile)?.IsUser == true);
            FlipProfileCommand = new RelayCommand(p => AskTile(p, MoldingLibraryAction.Flip), p => (p as MoldingTile)?.IsUser == true);
            InsertCommand = new RelayCommand(p => AskTile(p, MoldingLibraryAction.Insert));
            DuplicateCommand = new RelayCommand(p => AskTile(p, MoldingLibraryAction.Duplicate));
            DeleteProfileCommand = new RelayCommand(p => AskTile(p, MoldingLibraryAction.Delete), p => (p as MoldingTile)?.IsUser == true);
            SaveEditorCommand = new RelayCommand(SaveEditor);
            CancelEditorCommand = new RelayCommand(() => EditorVisible = false);
            CommitWidthCommand = new RelayCommand(() => CommitSize(_width, _committed.Width, true));
            CommitHeightCommand = new RelayCommand(() => CommitSize(_height, _committed.Height, false));
            CommitCosCommand = new RelayCommand(CommitCos);
            CommitSupplierCommand = new RelayCommand(() =>
            {
                string text = (_supplier ?? string.Empty).Trim();
                if (!string.Equals(text, _committed.SupplierCode ?? string.Empty, StringComparison.Ordinal))
                {
                    _committed.SupplierCode = text;
                    Raise(new MoldingPatch { SupplierCode = text });
                }
            });
            CommitPriceCommand = new RelayCommand(() =>
            {
                string text = (_price ?? string.Empty).Trim();
                double value = 0;
                if (text.Length > 0 && !TryParse(text.Replace(".", string.Empty), out value))
                {
                    PriceText = Money(_committed.UnitPrice);
                    return;
                }

                if (Math.Abs(value - _committed.UnitPrice) >= 0.5)
                {
                    _committed.UnitPrice = Math.Max(0, value);
                    Raise(new MoldingPatch { UnitPrice = _committed.UnitPrice });
                }

                PriceText = Money(_committed.UnitPrice);
            });
        }

        public event EventHandler<MoldingPatch>? Changed;

        public event EventHandler<MoldingLibraryRequest>? Library;

        public ObservableCollection<MoldingTile> RecentTiles { get; } = new ObservableCollection<MoldingTile>();

        public ObservableCollection<MoldingTile> AllTiles { get; } = new ObservableCollection<MoldingTile>();

        public bool IsEdit
        {
            get => _isEdit;
            private set
            {
                if (SetProperty(ref _isEdit, value))
                {
                    OnPropertyChanged(nameof(CanBind));
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        /// <summary>Chỉ trên mặt cắt: không có Vát / Vuông, Gân / Viền.</summary>
        public bool IsSection
        {
            get => _isSection;
            private set
            {
                if (SetProperty(ref _isSection, value))
                {
                    OnPropertyChanged(nameof(IsPlan));
                }
            }
        }

        public bool IsPlan => !_isSection;

        /// <summary>Gạt [Tự do | Phòng] — Tự do mặc định (người dùng chốt 20/12 "vẽ tự do hơn, không gò ép").</summary>
        public bool IsRoom
        {
            get => _isRoom;
            set
            {
                if (!SetProperty(ref _isRoom, value))
                {
                    return;
                }

                OnPropertyChanged(nameof(IsFree));
                OnPropertyChanged(nameof(CanBind));
                if (_loading)
                {
                    return;
                }

                if (!value && _committed.InRoom)
                {
                    _committed.RoomId = string.Empty;
                    _committed.RoomName = string.Empty;
                    RoomText = string.Empty;
                    Raise(new MoldingPatch { Unbind = true });
                }
                else if (value && _isEdit && !_committed.InRoom)
                {
                    Ask(MoldingLibraryAction.Bind, string.Empty); // gạt sang Phòng → bấm nét trần / trong phòng để bám ngay
                }
                else if (!_isEdit)
                {
                    Ask(MoldingLibraryAction.Bind, string.Empty); // lúc vẽ: host nhớ lựa chọn gạt
                }
            }
        }

        public bool IsFree
        {
            get => !_isRoom;
            set => IsRoom = !value;
        }

        /// <summary>Nút ⌖ Nét trần: chỉ khi đang sửa một chỉ và gạt Phòng.</summary>
        public bool CanBind => _isEdit && _isRoom;

        /// <summary>Tên phòng đang gắn (chữ mờ trên đầu bảng do host đặt).</summary>
        public string RoomText
        {
            get => _room;
            private set => SetProperty(ref _room, value ?? string.Empty);
        }

        /// <summary>Đầu chỉ vuông (false = vát 45°).</summary>
        public bool Square
        {
            get => _square;
            set
            {
                if (SetProperty(ref _square, value))
                {
                    OnPropertyChanged(nameof(Miter));
                    if (!_loading)
                    {
                        _committed.SquareEnds = value;
                        Raise(new MoldingPatch { SquareEnds = value });
                    }
                }
            }
        }

        public bool Miter
        {
            get => !_square;
            set => Square = !value;
        }

        /// <summary>Mặt bằng chỉ vẽ viền (false = đủ gân — mặc định).</summary>
        public bool OutlineOnly
        {
            get => _outlineOnly;
            set
            {
                if (SetProperty(ref _outlineOnly, value))
                {
                    OnPropertyChanged(nameof(Ribs));
                    if (!_loading)
                    {
                        _committed.OutlineOnly = value;
                        Raise(new MoldingPatch { OutlineOnly = value });
                    }
                }
            }
        }

        public bool Ribs
        {
            get => !_outlineOnly;
            set => OutlineOnly = !value;
        }

        /// <summary>🔒 giữ tỷ lệ Cao / Rộng (bật mặc định).</summary>
        public bool LockRatio
        {
            get => _lockRatio;
            set
            {
                if (SetProperty(ref _lockRatio, value) && !_loading)
                {
                    _committed.FreeRatio = !value;
                    Raise(new MoldingPatch { FreeRatio = !value });
                }
            }
        }

        public bool ShowAll
        {
            get => _showAll;
            set => SetProperty(ref _showAll, value);
        }

        public string WidthText
        {
            get => _width;
            set => SetProperty(ref _width, value ?? string.Empty);
        }

        public string HeightText
        {
            get => _height;
            set => SetProperty(ref _height, value ?? string.Empty);
        }

        public string CosText
        {
            get => _cos;
            set => SetProperty(ref _cos, value ?? string.Empty);
        }

        public string SupplierText
        {
            get => _supplier;
            set => SetProperty(ref _supplier, value ?? string.Empty);
        }

        public string PriceText
        {
            get => _price;
            set => SetProperty(ref _price, value ?? string.Empty);
        }

        public bool EditorVisible
        {
            get => _editorVisible;
            set => SetProperty(ref _editorVisible, value);
        }

        public string EditorTitle
        {
            get => _editorTitle;
            private set => SetProperty(ref _editorTitle, value);
        }

        public string EditCode
        {
            get => _editCode;
            set => SetProperty(ref _editCode, value ?? string.Empty);
        }

        public string EditName
        {
            get => _editName;
            set => SetProperty(ref _editName, value ?? string.Empty);
        }

        public string EditMaterial
        {
            get => _editMaterial;
            set => SetProperty(ref _editMaterial, value ?? string.Empty);
        }

        public string EditSupplier
        {
            get => _editSupplier;
            set => SetProperty(ref _editSupplier, value ?? string.Empty);
        }

        public string EditPrice
        {
            get => _editPrice;
            set => SetProperty(ref _editPrice, value ?? string.Empty);
        }

        /// <summary>Bảng nhập đang hiện thông tin đủ (Mã NCC, Giá) — "Thông tin" / lưu mới.</summary>
        public bool EditorFull { get; private set; }

        /// <summary>Lỗi bảng nhập (mã trùng / trống) — thay dòng nhắc.</summary>
        public string EditorError
        {
            get => _editorError;
            private set => SetProperty(ref _editorError, value ?? string.Empty);
        }

        public ICommand FlipCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand BindCommand { get; }

        public ICommand PickCommand { get; }

        public ICommand ToggleAllCommand { get; }

        public ICommand UseCommand { get; }

        public ICommand DefaultCommand { get; }

        public ICommand RenameCommand { get; }

        public ICommand InfoCommand { get; }

        public ICommand RepickCommand { get; }

        public ICommand FlipProfileCommand { get; }

        public ICommand InsertCommand { get; }

        public ICommand DuplicateCommand { get; }

        public ICommand DeleteProfileCommand { get; }

        public ICommand SaveEditorCommand { get; }

        public ICommand CancelEditorCommand { get; }

        public ICommand CommitWidthCommand { get; }

        public ICommand CommitHeightCommand { get; }

        public ICommand CommitCosCommand { get; }

        public ICommand CommitSupplierCommand { get; }

        public ICommand CommitPriceCommand { get; }

        internal CeilingMolding Committed => _committed;

        /// <summary>Nạp chỉ (đang vẽ / đang sửa) + thư viện + mã gần đây.</summary>
        internal void Load(bool isEdit, CeilingMolding molding, IReadOnlyList<MoldingProfile> library, IReadOnlyList<string> recent)
        {
            _loading = true;
            try
            {
                _committed = molding.Clone();
                _library = library ?? MoldingProfiles.BuiltIn;
                _recent = recent ?? Array.Empty<string>();
                IsEdit = isEdit;
                IsSection = !molding.IsPlan;
                IsRoom = molding.InRoom || (_isRoom && !isEdit); // lúc vẽ nhớ lựa chọn gạt; lúc sửa theo chỉ
                RoomText = molding.RoomName ?? string.Empty;
                Square = molding.SquareEnds;
                OutlineOnly = molding.OutlineOnly;
                LockRatio = !molding.FreeRatio;
                WidthText = N(molding.Width);
                HeightText = N(molding.Height);
                CosText = MoldingRules.ElevationText(molding.Elevation);
                SupplierText = molding.SupplierCode ?? string.Empty;
                PriceText = Money(molding.UnitPrice);
                FillTiles();
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>Gạt Phòng lúc VẼ (host nhớ trên máy); không phát thay đổi.</summary>
        internal void SetRoomChoice(bool room)
        {
            _loading = true;
            try
            {
                IsRoom = room;
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>Mở bảng nhập cho biên dạng MỚI vừa lấy từ bản vẽ (mã kế tiếp, đủ ô).</summary>
        internal void OpenNew(MoldingProfile profile)
        {
            _editorProfile = profile;
            _editorOldCode = string.Empty;
            EditorFull = true;
            OnPropertyChanged(nameof(EditorFull));
            EditorTitle = "Lưu biên dạng";
            EditCode = profile.Code;
            EditName = profile.Name;
            EditMaterial = profile.Material;
            EditSupplier = profile.SupplierCode;
            EditPrice = Money(profile.UnitPrice);
            EditorError = string.Empty;
            EditorVisible = true;
        }

        /// <summary>Host báo lỗi lưu (mã trùng…).</summary>
        internal void ShowEditorError(string message)
        {
            EditorError = message;
            EditorVisible = true;
        }

        private void FillTiles()
        {
            string current = _committed.Profile?.Code ?? string.Empty;
            RecentTiles.Clear();
            List<MoldingProfile> recent = MoldingLibraryRules.Recent(_library, _recent, RecentCount);
            if (!recent.Any(p => string.Equals(p.Code, current, StringComparison.OrdinalIgnoreCase)) && _committed.Profile != null && recent.Count > 0)
            {
                recent[recent.Count - 1] = _library.FirstOrDefault(p => string.Equals(p.Code, current, StringComparison.OrdinalIgnoreCase)) ?? _committed.Profile;
            }

            foreach (MoldingProfile p in recent)
            {
                RecentTiles.Add(new MoldingTile(p) { IsSelected = string.Equals(p.Code, current, StringComparison.OrdinalIgnoreCase) });
            }

            AllTiles.Clear();
            foreach (MoldingProfile p in _library)
            {
                AllTiles.Add(new MoldingTile(p) { IsSelected = string.Equals(p.Code, current, StringComparison.OrdinalIgnoreCase) });
            }
        }

        private void Use(MoldingTile? tile)
        {
            if (tile is null)
            {
                return;
            }

            ShowAll = false;
            if (string.Equals(tile.Code, _committed.Profile?.Code, StringComparison.OrdinalIgnoreCase)
                && PointsEqual(tile.Profile, _committed.Profile))
            {
                return;
            }

            var patch = new MoldingPatch { Profile = tile.Profile };
            patch.ApplyTo(_committed);
            _loading = true;
            try
            {
                WidthText = N(_committed.Width);
                HeightText = N(_committed.Height);
                SupplierText = _committed.SupplierCode ?? string.Empty;
                PriceText = Money(_committed.UnitPrice);
                FillTiles();
            }
            finally
            {
                _loading = false;
            }

            Raise(patch);
        }

        private void AskTile(object? parameter, MoldingLibraryAction action)
        {
            if (parameter is MoldingTile tile)
            {
                Ask(action, tile.Code);
            }
        }

        private void Ask(MoldingLibraryAction action, string code, MoldingProfile? profile = null) =>
            Library?.Invoke(this, new MoldingLibraryRequest(action, code, profile));

        private void OpenEditor(MoldingTile? tile, string title, bool full)
        {
            if (tile is null)
            {
                return;
            }

            _editorProfile = tile.Profile;
            _editorOldCode = tile.Code;
            EditorFull = full;
            OnPropertyChanged(nameof(EditorFull));
            EditorTitle = title + " " + tile.Code;
            EditCode = tile.Code;
            EditName = tile.Profile.Name;
            EditMaterial = tile.Profile.Material;
            EditSupplier = tile.Profile.SupplierCode;
            EditPrice = Money(tile.Profile.UnitPrice);
            EditorError = string.Empty;
            EditorVisible = true;
        }

        private void SaveEditor()
        {
            if (_editorProfile is null)
            {
                EditorVisible = false;
                return;
            }

            string code = (_editCode ?? string.Empty).Trim();
            if (code.Length == 0)
            {
                EditorError = "Cần mã biên dạng";
                return;
            }

            if (MoldingProfiles.IsBuiltIn(code) && !string.Equals(code, _editorOldCode, StringComparison.OrdinalIgnoreCase))
            {
                EditorError = "Mã trùng biên dạng của tool";
                return;
            }

            double price = 0;
            string priceText = (_editPrice ?? string.Empty).Trim();
            if (priceText.Length > 0 && !TryParse(priceText.Replace(".", string.Empty), out price))
            {
                EditorError = "Giá là số (đ/m)";
                return;
            }

            MoldingProfile edited = _editorProfile.Clone();
            edited.Code = code;
            edited.Name = (_editName ?? string.Empty).Trim();
            edited.Material = (_editMaterial ?? string.Empty).Trim();
            edited.SupplierCode = (_editSupplier ?? string.Empty).Trim();
            edited.UnitPrice = Math.Max(0, price);
            EditorError = string.Empty;
            EditorVisible = false;
            Ask(MoldingLibraryAction.Save, _editorOldCode, edited);
        }

        private void CommitSize(string text, double committed, bool width)
        {
            if (!TryParse(text, out double value) || value < MoldingRules.MinSize || Math.Abs(value - committed) < 0.05)
            {
                WidthText = N(_committed.Width);
                HeightText = N(_committed.Height);
                return;
            }

            var patch = width ? new MoldingPatch { Width = value } : new MoldingPatch { Height = value };
            patch.ApplyTo(_committed);
            _loading = true;
            try
            {
                WidthText = N(_committed.Width);
                HeightText = N(_committed.Height);
            }
            finally
            {
                _loading = false;
            }

            Raise(patch);
        }

        private void CommitCos()
        {
            double? value = MoldingRules.ParseElevation(_cos);
            if (value is double cos && Math.Abs(cos - _committed.Elevation) >= 0.5)
            {
                _committed.Elevation = cos;
                Raise(new MoldingPatch { Elevation = cos });
            }

            CosText = MoldingRules.ElevationText(_committed.Elevation);
        }

        private void Raise(MoldingPatch patch)
        {
            if (!_loading)
            {
                Changed?.Invoke(this, patch);
            }
        }

        private static bool PointsEqual(MoldingProfile? a, MoldingProfile? b)
        {
            if (a is null || b is null || a.Points.Count != b.Points.Count)
            {
                return false;
            }

            for (int i = 0; i < a.Points.Count; i++)
            {
                if (Math.Abs(a.Points[i].X - b.Points[i].X) > 1e-6 || Math.Abs(a.Points[i].Y - b.Points[i].Y) > 1e-6)
                {
                    return false;
                }
            }

            return true;
        }

        private static string N(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

        /// <summary>Giá đ/m: 0 = để trống; nghìn cách bằng dấu chấm (85.000).</summary>
        private static string Money(double value) =>
            value <= 0 ? string.Empty : value.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.');

        private static bool TryParse(string text, out double value) =>
            double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
