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
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Interior.ViewModels
{
    /// <summary>Việc trên thư viện biên dạng (khối Thư viện trong mini panel — demo người dùng duyệt 21/12).</summary>
    public enum MoldingLibraryAction
    {
        /// <summary>＋ Từ bản vẽ: lấy biên dạng mới từ polyline kín — tự lưu vào "Của tôi", dùng ngay.</summary>
        Pick,

        /// <summary>Lấy lại hình biên dạng đang dùng từ polyline.</summary>
        Repick,
        Insert,
        Duplicate,
        Delete,

        /// <summary>Đổi Tên / Vật liệu của biên dạng đang dùng (lưu ngay).</summary>
        SaveInfo,

        /// <summary>☆ / ★ hay dùng.</summary>
        Favorite,

        /// <summary>Mở thư mục thư viện trong Explorer.</summary>
        OpenFolder,

        /// <summary>Tạo bộ mới (thư mục con) — tên trong <see cref="MoldingLibraryRequest.Code"/>.</summary>
        NewSet,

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

        /// <summary>Mã biên dạng (Bộ mới: tên bộ).</summary>
        public string Code { get; }

        public MoldingProfile? Profile { get; }
    }

    /// <summary>Một mục trong ô chọn bộ thư viện.</summary>
    public sealed class MoldingSetOption
    {
        public MoldingSetOption(string key, string label)
        {
            Key = key;
            Label = label;
        }

        /// <summary><see cref="MoldingLibraryRules.AllSets"/>, <see cref="MoldingLibraryRules.ToolSet"/>, "" (Của tôi), tên bộ, hoặc <see cref="MoldingQuickViewModel.NewSetKey"/>.</summary>
        public string Key { get; }

        public string Label { get; }

        public override string ToString() => Label;
    }

    /// <summary>
    /// Một ô hình biên dạng (hình thu nhỏ vẽ từ đỉnh biên dạng) + mã dưới hình. Chỉ trần: góc trần – tường ở TRÊN trái (hình chúc xuống); len: góc sàn – tường ở DƯỚI trái
    /// (hình đứng trên sàn — ảnh thử 22/12 "len tường bị ngược so với thực tế").
    /// </summary>
    public sealed class MoldingTile : ObservableObject
    {
        private const double Box = 32;
        private const double Pad = 4;

        private bool _isSelected;

        public MoldingTile(MoldingProfile profile, bool favorite, bool up = false)
        {
            Profile = profile;
            Favorite = favorite;
            Data = Thumbnail(profile, up);
        }

        private MoldingTile()
        {
            Profile = new MoldingProfile();
            IsAdd = true;
            Data = Geometry.Empty;
        }

        public MoldingProfile Profile { get; }

        public string Code => Profile.Code;

        public bool Favorite { get; }

        /// <summary>Ô đầu lưới "＋ Từ bản vẽ".</summary>
        public bool IsAdd { get; }

        /// <summary>Chữ dưới hình: ★ + mã.</summary>
        public string Label => IsAdd ? "Từ bản vẽ" : (Favorite ? "★" : string.Empty) + Profile.Code;

        public Geometry Data { get; }

        public string Tip
        {
            get
            {
                if (IsAdd)
                {
                    return "Lấy biên dạng từ polyline kín — tự lưu vào Của tôi";
                }

                var sb = new StringBuilder(Profile.Code);
                if (!string.IsNullOrWhiteSpace(Profile.Name))
                {
                    sb.Append(" · ").Append(Profile.Name);
                }

                if (!string.IsNullOrWhiteSpace(Profile.Material))
                {
                    sb.Append(" · ").Append(Profile.Material);
                }

                sb.Append(" · ").Append(Profile.Width.ToString("0", CultureInfo.InvariantCulture)).Append('×').Append(Profile.Height.ToString("0", CultureInfo.InvariantCulture));
                sb.Append(" · ").Append(MoldingLibraryRules.SetLabel(Profile.Set));
                return sb.ToString();
            }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }

        public static MoldingTile AddTile() => new MoldingTile();

        /// <param name="up">Biên dạng hướng LÊN khỏi sàn (len): Y biên dạng ngược chiều Y màn hình.</param>
        private static Geometry Thumbnail(MoldingProfile profile, bool up)
        {
            double w = Math.Max(profile.Width, 1), h = Math.Max(profile.Height, 1);
            double s = Box / Math.Max(w, h);
            var sb = new StringBuilder();
            for (int i = 0; i < profile.Points.Count; i++)
            {
                MoldingPoint p = profile.Points[i];
                sb.Append(i == 0 ? "M" : " L")
                    .Append((Pad + (p.X * s)).ToString("0.##", CultureInfo.InvariantCulture)).Append(',')
                    .Append((Pad + ((up ? h - p.Y : p.Y) * s)).ToString("0.##", CultureInfo.InvariantCulture));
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
    /// Nội dung mini panel chỉ trần (spec interior/ceiling-molding.md, demo người dùng duyệt 21/12 "demo-thu-vien-chi-v2"): đầu bảng ⇄ Lật · 🗑 Xóa; [Tự do | Phòng] (+ ⌖ Nét trần) ·
    /// [Vát | Vuông] (chỉ nhiều điểm: Đầu A / Đầu B); 5 biên dạng gần đây; Cao · Rộng · 🔒 · Cos; ▸ THƯ VIỆN (tìm, bộ, chip ★ / vật liệu, lưới — bấm ô = dùng ngay, ＋ Từ bản vẽ;
    /// thông tin biên dạng đang dùng: Tên / V.liệu lưu ngay, ☆ ⧉ ⤓ ⟲ 🗑 📁); ▸ Nâng cao: [Gân | Viền] · Mã NCC · Giá. Đổi ô = <see cref="Changed"/>; việc thư viện = <see cref="Library"/>.
    /// </summary>
    public sealed class MoldingQuickViewModel : ObservableObject
    {
        /// <summary>Mục "＋ Bộ mới…" trong ô chọn bộ.</summary>
        public const string NewSetKey = "#new";

        private const int RecentCount = 5;
        private const string ChipFavorite = "star";

        private bool _loading;
        private bool _isEdit;
        private bool _isSection;
        private bool _isRun;
        private bool _backward;
        private CeilingMolding? _runPicture;
        private bool _isRoom;
        private bool _square;
        private bool _handCut;
        private bool _outlineOnly;
        private bool _continuous;
        private string _place = MoldingPlaces.Ceiling;
        private bool _lockRatio = true;
        private string _width = string.Empty;
        private string _height = string.Empty;
        private string _cos = string.Empty;
        private string _supplier = string.Empty;
        private string _price = string.Empty;
        private string _room = string.Empty;
        private string _query = string.Empty;
        private string _set = MoldingLibraryRules.AllSets;
        private string _chip = string.Empty;
        private string _infoName = string.Empty;
        private string _infoMaterial = string.Empty;
        private string _newSetName = string.Empty;
        private bool _newSetVisible;
        private int _endA;
        private int _endB;
        private CeilingMolding _committed = new CeilingMolding();
        private IReadOnlyList<MoldingProfile> _library = MoldingProfiles.BuiltIn;
        private IReadOnlyList<string> _recent = Array.Empty<string>();
        private IReadOnlyList<string> _favorites = Array.Empty<string>();
        private IReadOnlyList<string> _sets = Array.Empty<string>();

        public MoldingQuickViewModel()
        {
            FlipCommand = new RelayCommand(() => Raise(new MoldingPatch { Flip = true }));
            NextLeftCommand = new RelayCommand(() => NextEnd(left: true));
            NextRightCommand = new RelayCommand(() => NextEnd(left: false));
            DeleteCommand = new RelayCommand(() => Raise(new MoldingPatch { Delete = true }), () => _isEdit);
            BindCommand = new RelayCommand(() => Ask(MoldingLibraryAction.Bind, string.Empty));
            PickCommand = new RelayCommand(() => Ask(MoldingLibraryAction.Pick, string.Empty));
            UseCommand = new RelayCommand(p => Use(p as MoldingTile));
            FavoriteCommand = new RelayCommand(() => Ask(MoldingLibraryAction.Favorite, CurrentCode));
            DuplicateCommand = new RelayCommand(() => Ask(MoldingLibraryAction.Duplicate, CurrentCode, Current));
            InsertCommand = new RelayCommand(() => Ask(MoldingLibraryAction.Insert, CurrentCode, Current));
            RepickCommand = new RelayCommand(() => Ask(MoldingLibraryAction.Repick, CurrentCode), () => IsCurrentUser);
            DeleteProfileCommand = new RelayCommand(() => Ask(MoldingLibraryAction.Delete, CurrentCode), () => IsCurrentUser);
            OpenFolderCommand = new RelayCommand(() => Ask(MoldingLibraryAction.OpenFolder, string.Empty));
            CommitInfoCommand = new RelayCommand(CommitInfo);
            CommitNewSetCommand = new RelayCommand(CommitNewSet);
            CancelNewSetCommand = new RelayCommand(() =>
            {
                NewSetVisible = false;
                NewSetName = string.Empty;
            });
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

        /// <summary>Lưới thư viện đã lọc (ô "＋ Từ bản vẽ" đứng đầu, vẽ riêng trong view).</summary>
        public ObservableCollection<MoldingTile> LibraryTiles { get; } = new ObservableCollection<MoldingTile>();

        public ObservableCollection<MoldingSetOption> SetOptions { get; } = new ObservableCollection<MoldingSetOption>();

        /// <summary>Kiểu đầu chỉ nhiều điểm (Cắt / Thấy / Cụt).</summary>
        /// <summary>Dải chỉ thu nhỏ (đầu A = trái, đầu B = phải) cho hình trên bảng; null = không phải mặt cắt / mặt đứng.</summary>
        public CeilingMolding? RunPicture
        {
            get => _runPicture;
            private set => SetProperty(ref _runPicture, value);
        }

        public string LeftTip => EndTip("trái", LeftEnd);

        public string RightTip => EndTip("phải", RightEnd);

        /// <summary>Dải bấm từ phải sang trái: đầu bấm trước nằm bên phải.</summary>
        private int LeftEnd => _backward ? _endB : _endA;

        private int RightEnd => _backward ? _endA : _endB;

        public bool IsEdit
        {
            get => _isEdit;
            private set
            {
                if (SetProperty(ref _isEdit, value))
                {
                    OnPropertyChanged(nameof(CanBind));
                    OnPropertyChanged(nameof(ShowDoorCut));
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        /// <summary>Chỉ trên mặt cắt (một biên dạng / nhiều điểm): không có Vát / Vuông, Gân / Viền.</summary>
        public bool IsSection
        {
            get => _isSection;
            private set
            {
                if (SetProperty(ref _isSection, value))
                {
                    OnPropertyChanged(nameof(IsPlan));
                    OnPropertyChanged(nameof(ShowPlanStyle));
                    OnPropertyChanged(nameof(ShowDoorCut));
                }
            }
        }

        public bool IsPlan => !_isSection;

        /// <summary>Chỗ của panel (host đặt một lần): chỉ trần / len chân tường (spec skirting.md).</summary>
        public string Place
        {
            get => _place;
            set
            {
                string place = MoldingPlaces.Normalize(value);
                if (SetProperty(ref _place, place))
                {
                    _library = MoldingPlaces.BuiltIn(place); // tới lần Load đầu (host đặt chỗ ngay khi tạo panel)
                    FillTiles(); // ô hình theo hướng của chỗ (len đứng trên sàn)
                    OnPropertyChanged(string.Empty); // mọi nhãn / ô ẩn hiện theo chỗ
                }
            }
        }

        public bool IsFloor => MoldingPlaces.IsFloor(_place);

        /// <summary>[Vát | Vuông] + [Gân | Viền]: chỉ trần mặt bằng (len nằm trùng mặt tường — không có, spec skirting.md câu 3).</summary>
        public bool ShowPlanStyle => IsPlan && !IsFloor;

        /// <summary>[Cắt cửa | Liền]: len mặt bằng; lúc vẽ thì mặt cắt, mặt đứng cũng dừng ở cửa.</summary>
        public bool ShowDoorCut => IsFloor && (IsPlan || !_isEdit);

        /// <summary>Len: Liền (không dừng ở cửa đi).</summary>
        public bool Continuous
        {
            get => _continuous;
            set
            {
                if (SetProperty(ref _continuous, value))
                {
                    OnPropertyChanged(nameof(CutDoors));
                    if (!_loading)
                    {
                        _committed.Continuous = value;
                        Raise(new MoldingPatch { Continuous = value });
                    }
                }
            }
        }

        /// <summary>Len: dừng ở má cửa đi (mặc định).</summary>
        public bool CutDoors
        {
            get => !_continuous;
            set => Continuous = !value;
        }

        public string WidthLabel => IsFloor ? "Dày" : "Rộng";

        public string WidthTip => IsFloor ? "Dày len (mm) — đo ra khỏi mặt tường" : "Rộng chỉ (mm) — đo trên trần, từ mặt tường";

        public string HeightTip => IsFloor ? "Cao len (mm) — đo từ mặt sàn lên" : "Cao chỉ (mm) — đo dọc tường";

        public string LockTip => IsFloor ? "Giữ tỷ lệ Cao / Dày" : "Giữ tỷ lệ Cao / Rộng";

        public string CosTip => IsFloor ? "Cos mặt sàn hoàn thiện chỗ len (gõ 0 hoặc 0.15)" : "Cos đáy trần chỗ gắn chỉ (gõ 2.7 hoặc 2700)";

        public string RoomTip => IsFloor ? "Phòng: cos theo sàn hoàn thiện của phòng, len có tên phòng" : "Phòng: cos theo trần phòng, chỉ có tên phòng";

        public string BindTip => IsFloor ? "Nét sàn · bấm trong phòng" : "Nét trần · bấm trong phòng";

        public string DeleteTip => IsFloor ? "Xóa len" : "Xóa chỉ";

        public string SetTip => "Bộ thư viện = thư mục con của Thư viện › " + (IsFloor ? "Len chân tường" : "Chỉ trần");

        public string FolderTip => "Mở thư mục Thư viện › " + (IsFloor ? "Len chân tường" : "Chỉ trần");

        public string MaterialTip => IsFloor ? "Vật liệu (gỗ, gạch, nhựa, nhôm…) — Enter / rời ô là lưu" : "Vật liệu (PU, thạch cao, gỗ…) — Enter / rời ô là lưu";

        private IReadOnlyList<string> Chips => MoldingPlaces.MaterialChips(_place);

        public string Chip1Label => Chips.Count > 0 ? Chips[0] : string.Empty;

        public string Chip2Label => Chips.Count > 1 ? Chips[1] : string.Empty;

        public string Chip3Label => Chips.Count > 2 ? Chips[2] : string.Empty;

        public string Chip4Label => Chips.Count > 3 ? Chips[3] : string.Empty;

        public bool Chip4Visible => Chips.Count > 3;

        public bool Chip1
        {
            get => Chips.Count > 0 && _chip == Chips[0];
            set => SetChip(Chips[0], value);
        }

        public bool Chip2
        {
            get => Chips.Count > 1 && _chip == Chips[1];
            set => SetChip(Chips[1], value);
        }

        public bool Chip3
        {
            get => Chips.Count > 2 && _chip == Chips[2];
            set => SetChip(Chips[2], value);
        }

        public bool Chip4
        {
            get => Chips.Count > 3 && _chip == Chips[3];
            set
            {
                if (Chips.Count > 3)
                {
                    SetChip(Chips[3], value);
                }
            }
        }

        /// <summary>Chỉ / len trên mặt cắt, mặt đứng → hiện hình dải chỉ, bấm đầu nào đổi đầu đó.</summary>
        public bool ShowEnds => _isRun;

        /// <summary>[Tự do | Phòng]: đang vẽ trên mặt cắt, mặt đứng thì chưa gắn phòng (vẽ xong bấm chọn mới gắn).</summary>
        public bool ShowRoom => _isEdit || !_isRun;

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

                bool bound = _committed.InRoom || _committed.AwaitRoom; // chờ tag phòng cũng là đang ở chế độ Phòng (24/12)
                if (!value && bound)
                {
                    _committed.RoomId = string.Empty;
                    _committed.RoomName = string.Empty;
                    _committed.AwaitRoom = false;
                    RoomText = string.Empty;
                    Raise(new MoldingPatch { Unbind = true });
                }
                else if (value && _isEdit && !bound)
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

        public string RoomText
        {
            get => _room;
            private set => SetProperty(ref _room, value ?? string.Empty);
        }

        /// <summary>Đầu chỉ vuông (false = vát 45°). Người dùng đã cắt tay một đầu (TRIM) → không ô nào sáng; bấm ô nào thì cả hai đầu theo ô đó.</summary>
        public bool Square
        {
            get => _square && !_handCut;
            set
            {
                if (_square == value && !_handCut)
                {
                    return;
                }

                _square = value;
                _handCut = false;
                OnPropertyChanged(nameof(Square));
                OnPropertyChanged(nameof(Miter));
                if (!_loading)
                {
                    _committed.Ends = value;
                    Raise(new MoldingPatch { SquareEnds = value });
                }
            }
        }

        public bool Miter
        {
            get => !_square && !_handCut;
            set => Square = !value;
        }

        /// <summary>Đầu bấm trước của dải (<see cref="MoldingEnds"/>).</summary>
        public int EndA
        {
            get => _endA;
            set
            {
                if (SetProperty(ref _endA, MoldingEnds.Normalize(value)) && !_loading)
                {
                    Picture();
                    Raise(new MoldingPatch { EndA = _endA });
                }
            }
        }

        public int EndB
        {
            get => _endB;
            set
            {
                if (SetProperty(ref _endB, MoldingEnds.Normalize(value)) && !_loading)
                {
                    Picture();
                    Raise(new MoldingPatch { EndB = _endB });
                }
            }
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

        // ---------------- Thư viện ----------------

        /// <summary>Chữ tìm (mã, tên, vật liệu, mã NCC — không phân biệt dấu). Gõ = lọc ngay.</summary>
        public string Query
        {
            get => _query;
            set
            {
                if (SetProperty(ref _query, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(QueryEmpty));
                    FillLibrary();
                }
            }
        }

        public bool QueryEmpty => _query.Length == 0;

        /// <summary>Bộ đang xem (khóa <see cref="MoldingSetOption.Key"/>). "＋ Bộ mới…" → hiện ô nhập tên.</summary>
        public string SelectedSet
        {
            get => _set;
            set
            {
                string key = value ?? MoldingLibraryRules.AllSets;
                if (key == NewSetKey)
                {
                    NewSetVisible = true;
                    OnPropertyChanged(nameof(SelectedSet)); // ô chọn quay về bộ đang xem
                    return;
                }

                if (SetProperty(ref _set, key))
                {
                    MoldingDrawState.For(_place).LibrarySet = key;
                    FillLibrary();
                }
            }
        }

        public bool NewSetVisible
        {
            get => _newSetVisible;
            set => SetProperty(ref _newSetVisible, value);
        }

        public string NewSetName
        {
            get => _newSetName;
            set
            {
                if (SetProperty(ref _newSetName, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(NewSetEmpty));
                }
            }
        }

        public bool NewSetEmpty => _newSetName.Length == 0;

        public bool ChipStar
        {
            get => _chip == ChipFavorite;
            set => SetChip(ChipFavorite, value);
        }


        /// <summary>Không có mẫu khớp bộ lọc → dòng nhắc.</summary>
        public bool LibraryEmpty => LibraryTiles.Count <= 1;

        /// <summary>Số mẫu trong thư viện (cạnh chữ tìm).</summary>
        public string LibraryCount => $"{_library.Count} mẫu";

        /// <summary>Biên dạng đang dùng (bản trong thư viện nếu có).</summary>
        public MoldingProfile? Current { get; private set; }

        public string CurrentCode => Current?.Code ?? _committed.Profile?.Code ?? string.Empty;

        /// <summary>"60×80 · Mẫu tool · chỉ xem".</summary>
        public string CurrentInfo
        {
            get
            {
                MoldingProfile? p = Current;
                if (p is null)
                {
                    return "chỉ có trong bản vẽ";
                }

                string text = $"{N(p.Width)}×{N(p.Height)} · {MoldingLibraryRules.SetLabel(p.Set)}";
                return IsCurrentUser ? text : text + " · chỉ xem";
            }
        }

        /// <summary>Biên dạng đang dùng sửa được (không phải mẫu tool, có trong thư viện).</summary>
        public bool IsCurrentUser => Current != null && !string.Equals(Current.Set, MoldingLibraryRules.ToolSet, StringComparison.Ordinal) && !MoldingProfiles.IsBuiltIn(Current.Code);

        public bool IsFavorite => _favorites.Any(c => string.Equals(c, CurrentCode, StringComparison.OrdinalIgnoreCase));

        public bool NotFavorite => !IsFavorite;

        public string FavoriteTip => IsFavorite ? "Bỏ hay dùng" : "Hay dùng";

        public string InfoName
        {
            get => _infoName;
            set => SetProperty(ref _infoName, value ?? string.Empty);
        }

        public string InfoMaterial
        {
            get => _infoMaterial;
            set => SetProperty(ref _infoMaterial, value ?? string.Empty);
        }

        /// <summary>Chữ mờ trong ô Tên khi mẫu mới chưa có tên.</summary>
        public bool InfoNameEmpty => _infoName.Length == 0 && IsCurrentUser;

        public ICommand FlipCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand BindCommand { get; }

        public ICommand PickCommand { get; }

        public ICommand UseCommand { get; }

        public ICommand FavoriteCommand { get; }

        public ICommand DuplicateCommand { get; }

        public ICommand InsertCommand { get; }

        public ICommand RepickCommand { get; }

        public ICommand DeleteProfileCommand { get; }

        public ICommand OpenFolderCommand { get; }

        public ICommand CommitInfoCommand { get; }

        public ICommand CommitNewSetCommand { get; }

        public ICommand CancelNewSetCommand { get; }

        public ICommand CommitWidthCommand { get; }

        public ICommand CommitHeightCommand { get; }

        public ICommand CommitCosCommand { get; }

        /// <summary>Bấm nửa trái / nửa phải của hình dải chỉ: cắt → thấy → cụt.</summary>
        public ICommand NextLeftCommand { get; }

        public ICommand NextRightCommand { get; }

        public ICommand CommitSupplierCommand { get; }

        public ICommand CommitPriceCommand { get; }

        internal CeilingMolding Committed => _committed;

        /// <summary>Nạp chỉ (đang vẽ / đang sửa) + thư viện + mã gần đây + mã hay dùng + các bộ.</summary>
        internal void Load(bool isEdit, CeilingMolding molding, IReadOnlyList<MoldingProfile> library, IReadOnlyList<string> recent, IReadOnlyList<string>? favorites = null,
            IReadOnlyList<string>? sets = null)
        {
            _loading = true;
            try
            {
                _committed = molding.Clone();
                _library = library ?? MoldingPlaces.BuiltIn(_place);
                _recent = recent ?? Array.Empty<string>();
                _favorites = favorites ?? _favorites;
                _sets = sets ?? _sets;
                IsEdit = isEdit;
                _isRun = molding.IsRun;
                IsSection = !molding.IsPlan;
                OnPropertyChanged(nameof(ShowEnds));
                OnPropertyChanged(nameof(ShowRoom));
                IsRoom = molding.InRoom || molding.AwaitRoom || (_isRoom && !isEdit); // lúc vẽ nhớ lựa chọn gạt; lúc sửa theo chỉ
                RoomText = molding.RoomName ?? string.Empty;
                _square = molding.SquareEnds;
                _handCut = molding.CutStart.HasValue || molding.CutEnd.HasValue;
                OnPropertyChanged(nameof(Square));
                OnPropertyChanged(nameof(Miter));
                OutlineOnly = molding.OutlineOnly;
                Continuous = molding.Continuous;
                LockRatio = !molding.FreeRatio;
                EndA = molding.Run?.EndA ?? MoldingEnds.Cut;
                EndB = molding.Run?.EndB ?? MoldingEnds.Cut;
                _backward = molding.Run?.RunsLeft == true;
                Picture();
                WidthText = N(molding.Width);
                HeightText = N(molding.Height);
                CosText = MoldingRules.ElevationText(molding.Elevation);
                SupplierText = molding.SupplierCode ?? string.Empty;
                PriceText = Money(molding.UnitPrice);
                if (_set == MoldingLibraryRules.AllSets)
                {
                    _set = MoldingDrawState.For(_place).LibrarySet; // bộ đang xem nhớ trên máy
                }

                FillSets();
                FillTiles();
                FillInfo();
            }
            finally
            {
                _loading = false;
            }
        }

        private static string EndTip(string side, int end) =>
            $"Đầu {side}: {MoldingEnds.Label(end).ToLowerInvariant()} — bấm đổi sang {MoldingEnds.Label(MoldingEnds.Next(end)).ToLowerInvariant()}";

        private void NextEnd(bool left)
        {
            if (left == _backward)
            {
                EndB = MoldingEnds.Next(EndB);
            }
            else
            {
                EndA = MoldingEnds.Next(EndA);
            }

            QuickPanelWindow.FocusDrawing();
        }

        /// <summary>Hình dải chỉ theo biên dạng, cỡ, hai đầu đang có.</summary>
        private void Picture()
        {
            CeilingMolding? picture = null;
            if (_isRun)
            {
                picture = _committed.Clone();
                picture.Run = new MoldingRun { EndA = LeftEnd, EndB = RightEnd };
            }

            RunPicture = picture;
            OnPropertyChanged(nameof(LeftTip));
            OnPropertyChanged(nameof(RightTip));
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

        private void SetChip(string chip, bool on)
        {
            string next = on ? chip : (_chip == chip ? string.Empty : _chip);
            if (next == _chip)
            {
                return;
            }

            _chip = next;
            OnPropertyChanged(nameof(ChipStar));
            OnPropertyChanged(nameof(Chip1));
            OnPropertyChanged(nameof(Chip2));
            OnPropertyChanged(nameof(Chip3));
            OnPropertyChanged(nameof(Chip4));
            FillLibrary();
        }

        private void FillSets()
        {
            string keep = _set;
            SetOptions.Clear();
            SetOptions.Add(new MoldingSetOption(MoldingLibraryRules.AllSets, "Tất cả bộ"));
            SetOptions.Add(new MoldingSetOption(MoldingLibraryRules.ToolSet, "Mẫu tool 🔒"));
            SetOptions.Add(new MoldingSetOption(string.Empty, "Của tôi"));
            foreach (string set in _sets)
            {
                SetOptions.Add(new MoldingSetOption(set, set));
            }

            SetOptions.Add(new MoldingSetOption(NewSetKey, "＋ Bộ mới…"));
            _set = SetOptions.Any(o => o.Key == keep) ? keep : MoldingLibraryRules.AllSets;
            OnPropertyChanged(nameof(SelectedSet));
        }

        private void FillTiles()
        {
            string current = _committed.Profile?.Code ?? string.Empty;
            Current = _library.FirstOrDefault(p => string.Equals(p.Code, current, StringComparison.OrdinalIgnoreCase));
            RecentTiles.Clear();
            List<MoldingProfile> recent = MoldingLibraryRules.Recent(_library, _recent, RecentCount);
            if (!recent.Any(p => string.Equals(p.Code, current, StringComparison.OrdinalIgnoreCase)) && _committed.Profile != null && recent.Count > 0)
            {
                recent[recent.Count - 1] = Current ?? _committed.Profile;
            }

            foreach (MoldingProfile p in recent)
            {
                RecentTiles.Add(Tile(p, current));
            }

            FillLibrary();
        }

        private void FillLibrary()
        {
            string current = _committed.Profile?.Code ?? string.Empty;
            List<string> materials = _chip.Length > 0 && _chip != ChipFavorite ? new List<string> { _chip } : new List<string>();
            LibraryTiles.Clear();
            LibraryTiles.Add(MoldingTile.AddTile());
            foreach (MoldingProfile p in MoldingLibraryRules.Filter(_library, _set, _query, _chip == ChipFavorite, _favorites, materials))
            {
                LibraryTiles.Add(Tile(p, current));
            }

            OnPropertyChanged(nameof(LibraryEmpty));
            OnPropertyChanged(nameof(LibraryCount));
        }

        private MoldingTile Tile(MoldingProfile p, string current) =>
            new MoldingTile(p, _favorites.Any(c => string.Equals(c, p.Code, StringComparison.OrdinalIgnoreCase)), MoldingPlaces.Away(_place) > 0)
            {
                IsSelected = string.Equals(p.Code, current, StringComparison.OrdinalIgnoreCase),
            };

        private void FillInfo()
        {
            InfoName = Current?.Name ?? _committed.Profile?.Name ?? string.Empty;
            InfoMaterial = Current?.Material ?? _committed.Profile?.Material ?? string.Empty;
            OnPropertyChanged(nameof(Current));
            OnPropertyChanged(nameof(CurrentCode));
            OnPropertyChanged(nameof(CurrentInfo));
            OnPropertyChanged(nameof(IsCurrentUser));
            OnPropertyChanged(nameof(IsFavorite));
            OnPropertyChanged(nameof(FavoriteTip));
            OnPropertyChanged(nameof(NotFavorite));
            OnPropertyChanged(nameof(InfoNameEmpty));
            RelayCommand.RaiseCanExecuteChanged();
        }

        private void Use(MoldingTile? tile)
        {
            if (tile is null)
            {
                return;
            }

            if (tile.IsAdd)
            {
                Ask(MoldingLibraryAction.Pick, string.Empty);
                return;
            }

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
                FillInfo();
            }
            finally
            {
                _loading = false;
            }

            Raise(patch);
        }

        private void CommitInfo()
        {
            OnPropertyChanged(nameof(InfoNameEmpty));
            MoldingProfile? p = Current;
            if (p is null || !IsCurrentUser)
            {
                return;
            }

            string name = (_infoName ?? string.Empty).Trim(), material = (_infoMaterial ?? string.Empty).Trim();
            if (string.Equals(name, p.Name ?? string.Empty, StringComparison.Ordinal) && string.Equals(material, p.Material ?? string.Empty, StringComparison.Ordinal))
            {
                return;
            }

            MoldingProfile edited = p.Clone();
            edited.Name = name;
            edited.Material = material;
            Ask(MoldingLibraryAction.SaveInfo, p.Code, edited);
        }

        private void CommitNewSet()
        {
            string name = (_newSetName ?? string.Empty).Trim();
            NewSetVisible = false;
            NewSetName = string.Empty;
            if (name.Length > 0)
            {
                Ask(MoldingLibraryAction.NewSet, name);
            }
        }

        /// <summary>Host vừa tạo bộ mới → xem bộ đó.</summary>
        internal void ShowSet(string set)
        {
            _set = set ?? MoldingLibraryRules.AllSets;
            MoldingDrawState.For(_place).LibrarySet = _set;
            FillSets();
            FillLibrary();
        }

        private void Ask(MoldingLibraryAction action, string code, MoldingProfile? profile = null) =>
            Library?.Invoke(this, new MoldingLibraryRequest(action, code, profile));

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
