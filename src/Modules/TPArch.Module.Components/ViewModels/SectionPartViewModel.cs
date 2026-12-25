using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Figures;
using TPArch.Core.Palette;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Components.ViewModels
{
    /// <summary>Một vật liệu trong danh sách của bảng nhỏ: mẫu hatch + tên.</summary>
    public sealed class SectionMaterialItem
    {
        internal SectionMaterialItem(MaterialDefinition material)
        {
            Id = material.Id;
            Name = material.Name;
            Pattern = material.Hatch;
        }

        public string Id { get; }

        public string Name { get; }

        public string Pattern { get; }
    }

    /// <summary>Tỷ lệ hình (mật độ hatch): "1/50".</summary>
    public sealed class SectionScaleItem
    {
        internal SectionScaleItem(double value)
        {
            Value = value;
            Text = "1/" + value.ToString("0.#", CultureInfo.InvariantCulture);
        }

        public double Value { get; }

        public string Text { get; }
    }

    /// <summary>
    /// Bảng nhỏ của cấu kiện vẽ rời trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md mục 4) — lúc vẽ và lúc chọn CÙNG bố cục: hình có số nằm trên dim, hàng ô kiểu, một hàng icon. Mỗi thao tác →
    /// <see cref="Changed"/> mang một <see cref="SectionPartPatch"/>; không gọi AutoCAD.
    /// </summary>
    public sealed class SectionPartViewModel : ObservableObject
    {
        private static readonly SectionPart Nothing = new SectionPart();

        private SectionPart _part = Nothing;
        private bool _loading;
        private bool _edit;
        private bool _mixed;
        private bool _free;
        private bool _canTurn;
        private bool _fixed;
        private bool _mouthLeft;

        public SectionPartViewModel()
        {
            TurnCommand = new RelayCommand(() => Raise(new SectionPartPatch { Turn = true }));
            TouchCommand = new RelayCommand(() => Raise(new SectionPartPatch { Touch = true }));
            FlipCommand = new RelayCommand(() => Raise(new SectionPartPatch { Flip = true }));
            DeleteCommand = new RelayCommand(() => Raise(new SectionPartPatch { Delete = true }));
            TypesCommand = new RelayCommand(() => TypesRequested?.Invoke(this, EventArgs.Empty));
        }

        public event EventHandler<SectionPartPatch>? Changed;

        public event EventHandler? TypesRequested;

        /// <summary>Vừa nạp cấu kiện khác / số mới — hàng ô kiểu nạp lại.</summary>
        public event EventHandler? Loaded;

        public Figure? Figure { get; private set; }

        /// <summary>Hình phóng to của chi tiết nhỏ (máng hắt, dày tấm trần) trong phần gập; loại khác null.</summary>
        public Figure? Detail { get; private set; }

        public bool ShowDetail => !_mixed && Detail != null;

        /// <summary>Đang sửa cấu kiện đã vẽ (khác: đang vẽ).</summary>
        public bool IsEdit => _edit;

        public bool IsWall => _part.IsWall;

        /// <summary>Chọn lẫn nhiều loại thì không có hình chung.</summary>
        public bool ShowFigure => !_mixed;

        /// <summary>Mảng tường trên mặt đứng không thấy bề dày, hốc không có bảng kiểu → không có gì để chọn kiểu. Trần: bốn hình để thêm / bỏ, hình người dùng đã sửa khác đi thì thôi.</summary>
        public bool ShowTypes => !_mixed && !(_part.IsWall && !_part.IsCut) && !_part.IsNiche && !(_part.IsCeiling && _free);

        /// <summary>Loại có bảng kiểu để mở.</summary>
        public bool HasTable => ShowTypes && !_part.IsCeiling;

        /// <summary>Cửa, hốc trên mặt cắt nằm gọn trong tường, trần chạy từ tường tới tường: không có gì để canh theo điểm bấm.</summary>
        public bool CanAlign => !_mixed && !_free && !_part.IsSlab && !_part.IsRun && !_part.IsCeiling && !IsCutHole;

        /// <summary>Cửa trên mặt cắt: thân sát mặt trái, giữa, sát mặt phải tường.</summary>
        public bool CanPlace => !_mixed && SectionHoles.CanPlace(_part);

        public bool CanSide => !_mixed && !_free && _part.IsSlab;

        public bool CanTurn => !_mixed && !_free && _canTurn;

        /// <summary>Tường, cột: tự chạm sàn dưới – dầm / sàn trên; trần: khít hai tường, cao theo sàn trên. Lúc vẽ chỉ cần khi đã gõ cao.</summary>
        public bool CanTouch => !_mixed && !_free && (_part.IsWall || _part.IsColumn || _part.IsCeiling) && (_edit || _fixed);

        public string TouchTip => !_part.IsCeiling ? "Tự chạm sàn – dầm" : _edit ? "Khít hai tường, cao theo sàn trên" : "Cao tự theo sàn trên";

        /// <summary>Trần: máng hắt ở các chỗ đổi cao.</summary>
        public bool CanCove => !_mixed && !_free && SectionCeilings.CanCove(_part.Ceiling);

        /// <summary>Trần: khung xương và ty treo.</summary>
        public bool CanHang => !_mixed && _part.IsCeiling;

        public bool CanCoat => !_mixed && _part.IsCut && (_part.IsWall || _part.IsSlab);

        public bool CanFlip => !_mixed
            && (SectionHoles.CanFlip(_part) || (_part.IsWall && _part.IsCut && Math.Abs(_part.LayerAt(SectionSides.Left) - _part.LayerAt(SectionSides.Right)) > 0.01)
                || (!_free && SectionCeilings.CanMirror(_part.Ceiling)));

        public string FlipTip => _part.IsNiche ? "Miệng hốc sang mặt kia" : _part.IsWall ? "Đổi bên lớp trát" : _part.IsOpening && _part.IsCut ? "Cửa mở sang phía kia" : "Lật trái – phải";

        /// <summary>Hatch, vật liệu: thứ của cấu kiện đặc. Cửa, hốc là chỗ trống; tấm trần mỏng chỉ là nét.</summary>
        public bool CanHatch => _mixed || (!_part.IsHole && !_part.IsCeiling);

        /// <summary>Nét cắt ↔ nét thấy.</summary>
        public bool CanSee => _edit && (_mixed || !_part.IsHole);

        public bool CanLintelTop => IsCutHole;

        /// <summary>Cửa đứng ngay trên sàn thì không có bậu để đỡ.</summary>
        public bool CanLintelBottom => IsCutHole && (_part.Hole?.Sill > 0 || LintelBottom);

        /// <summary>Tắt / bật thân cửa: mặt đứng chưa có mẫu thì chỉ có biên dạng ô.</summary>
        public bool CanFrame => !_mixed && _part.IsOpening && _part.Hole is SectionHole hole && !hole.IsEmpty && (_part.IsCut || hole.Sample != null);

        /// <summary>Có nhóm nút trước vạch ngăn, và sau vạch còn nút khác.</summary>
        public bool HasPlacing => (CanAlign || CanPlace || CanSide || CanTurn || CanTouch) && (CanHatch || CanHang || IsCutHole || CanFrame);

        /// <summary>Mặt đứng của cửa, hốc không có hatch → tỷ lệ không đổi gì.</summary>
        public bool ShowMore => CanHatch || CanHang || IsCutHole;

        private bool IsCutHole => !_mixed && _part.IsHole && _part.IsCut;

        public string TurnTip => _part.IsCeiling ? "Giữa cao ↔ giữa thấp" : !_part.IsBeam ? "Đổi cạnh nhìn thấy" : _part.Along ? "Cắt ngang" : "Nhìn dọc";

        public string CoatTip => _part.IsSlab ? "Lớp hoàn thiện" : "Vữa trát";

        public bool AlignLeft
        {
            get => _part.Align < 0;
            set => SetAlign(value, -1);
        }

        public bool AlignCenter
        {
            get => _part.Align == 0;
            set => SetAlign(value, 0);
        }

        public bool AlignRight
        {
            get => _part.Align > 0;
            set => SetAlign(value, 1);
        }

        public bool PlaceLeft
        {
            get => IsPlaced(-1);
            set => SetPlace(value, -1);
        }

        public bool PlaceMiddle
        {
            get => IsPlaced(0);
            set => SetPlace(value, 0);
        }

        public bool PlaceRight
        {
            get => IsPlaced(1);
            set => SetPlace(value, 1);
        }

        public bool Coats
        {
            get => _part.Layers.Count > 0;
            set
            {
                if (value != Coats)
                {
                    Raise(new SectionPartPatch { Coats = value });
                }
            }
        }

        public bool Hatch
        {
            get => _part.MaterialId.Length > 0;
            set
            {
                if (value != Hatch)
                {
                    Raise(new SectionPartPatch { Hatch = value });
                }
            }
        }

        public bool LintelTop
        {
            get => Lintel(SectionHoles.LintelTop, _part.Hole?.LintelTop) > 0;
            set
            {
                if (value != LintelTop)
                {
                    Raise(new SectionPartPatch { LintelTop = Toggled(value, _part.Hole?.LintelTop) });
                }
            }
        }

        public bool LintelBottom
        {
            get => Lintel(SectionHoles.LintelBottom, _part.Hole?.LintelBottom) > 0;
            set
            {
                if (value != LintelBottom)
                {
                    Raise(new SectionPartPatch { LintelBottom = Toggled(value, _part.Hole?.LintelBottom) });
                }
            }
        }

        /// <summary>Thân cửa: khung, cánh, kính hoặc mẫu của kiểu.</summary>
        public bool Frame
        {
            get => _part.Hole is SectionHole hole && SectionHoles.HasBody(hole);
            set
            {
                if (value != Frame)
                {
                    Raise(new SectionPartPatch { Frame = value });
                }
            }
        }

        /// <summary>Máng hắt giấu đèn.</summary>
        public bool Cove
        {
            get => SectionCeilings.HasCove(_part.Ceiling);
            set
            {
                if (value != Cove)
                {
                    Raise(new SectionPartPatch { Cove = value });
                }
            }
        }

        /// <summary>Khung xương và ty treo; bật lại là hiện lại cả nét người dùng đã tự xóa.</summary>
        public bool Hang
        {
            get => _part.Ceiling is SectionCeiling ceiling && !(ceiling.IsOff(SectionCeilings.Frame) && ceiling.IsOff(SectionCeilings.Hanger));
            set
            {
                if (value != Hang)
                {
                    Raise(new SectionPartPatch { Frame = value });
                }
            }
        }

        /// <summary>Chỉ thấy, không cắt qua.</summary>
        public bool IsSeen
        {
            get => !_part.IsCut;
            set
            {
                if (value != IsSeen)
                {
                    Raise(new SectionPartPatch { View = value ? DrawViews.Elevation : DrawViews.Section });
                }
            }
        }

        public IReadOnlyList<SectionMaterialItem> Materials { get; private set; } = Array.Empty<SectionMaterialItem>();

        public SectionMaterialItem? SelectedMaterial
        {
            get => Materials.FirstOrDefault(m => m.Id == _part.MaterialId);
            set
            {
                if (value != null && value.Id != _part.MaterialId)
                {
                    Raise(new SectionPartPatch { MaterialId = value.Id });
                }
            }
        }

        public IReadOnlyList<SectionScaleItem> Scales { get; private set; } = Array.Empty<SectionScaleItem>();

        public SectionScaleItem? SelectedScale
        {
            get => Scales.FirstOrDefault(s => Math.Abs(s.Value - _part.Scale) < 1e-6);
            set
            {
                if (value != null && Math.Abs(value.Value - _part.Scale) > 1e-6)
                {
                    Raise(new SectionPartPatch { Scale = value.Value });
                }
            }
        }

        /// <summary>Thay đổi đang báo là số vừa gõ trên hình (không phải bấm nút).</summary>
        public bool IsTyping { get; private set; }

        public ICommand TurnCommand { get; }

        public ICommand TouchCommand { get; }

        public ICommand FlipCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand TypesCommand { get; }

        /// <summary>Bấm ô kiểu.</summary>
        public void UseType(string id) => Raise(new SectionPartPatch { TypeId = id });

        /// <summary>Số vừa gõ trên hình (null = xóa trống).</summary>
        public void SetNumber(string key, double? value)
        {
            SectionPartPatch? patch = null;
            if (key == SectionFigures.Width)
            {
                patch = value > 0 ? new SectionPartPatch { Width = value } : null;
            }
            else if (key == SectionFigures.Height)
            {
                patch = value > 0 ? new SectionPartPatch { Height = value } : _part.IsBeam || _part.IsHole ? null : new SectionPartPatch { Touch = true };
            }
            else if (key == SectionFigures.Sill)
            {
                patch = new SectionPartPatch { Sill = value ?? 0 };
            }
            else if (key == SectionFigures.Depth)
            {
                patch = value > 0 ? new SectionPartPatch { Depth = value } : null;
            }
            else if (key == SectionFigures.LintelTop)
            {
                patch = new SectionPartPatch { LintelTop = value ?? 0 };
            }
            else if (key == SectionFigures.LintelBottom)
            {
                patch = new SectionPartPatch { LintelBottom = value ?? 0 };
            }
            else if (key == SectionCeilings.CoveKey || key == SectionCeilings.LipKey || key.StartsWith(SectionCeilings.SpanPrefix, StringComparison.Ordinal) || key.StartsWith(SectionCeilings.StepPrefix, StringComparison.Ordinal))
            {
                patch = new SectionPartPatch { CeilingKey = key, CeilingValue = value ?? 0 };
            }
            else if (SectionFigures.SideOf(key) is string side)
            {
                patch = new SectionPartPatch { LayerSide = side, LayerThickness = value ?? 0 };
            }

            if (patch is null)
            {
                return;
            }

            IsTyping = true;
            try
            {
                Raise(patch);
            }
            finally
            {
                IsTyping = false;
            }
        }

        /// <param name="height">Cao hiện trên hình: lúc vẽ tường / cột = số gõ tay (0 = tự chạm), lúc sửa = cao thật.</param>
        /// <param name="mixed">Chọn lẫn nhiều loại: chỉ còn hatch, nét thấy, xóa.</param>
        /// <param name="free">Hình người dùng đã sửa khác đi: hiện hình, không có số.</param>
        /// <param name="mouthLeft">Miệng hốc / phía cửa mở ở mặt trái tường, cửa mặt đứng không bị lật: hình trên bảng quay đúng như trên bản vẽ.</param>
        internal void Load(SectionPart part, double height, bool edit, bool mixed, bool free, bool mouthLeft, bool canTurn, IEnumerable<MaterialDefinition> materials)
        {
            _loading = true;
            try
            {
                _part = part ?? Nothing;
                _edit = edit;
                _mixed = mixed;
                _free = free;
                _canTurn = canTurn;
                _mouthLeft = mouthLeft;
                _fixed = height > 0;
                LoadMaterials(materials);
                LoadScales();
                Figure = SectionFigures.Of(_part, SelectedMaterial?.Pattern ?? string.Empty, height, free, mouthLeft);
                Detail = SectionFigures.Detail(_part, free);
                OnPropertyChanged(string.Empty);
            }
            finally
            {
                _loading = false;
            }

            Loaded?.Invoke(this, EventArgs.Empty);
        }

        private void LoadMaterials(IEnumerable<MaterialDefinition> materials)
        {
            List<SectionMaterialItem> items = materials.Where(m => m.HasHatch).Select(m => new SectionMaterialItem(m)).ToList();
            if (!items.Select(Look).SequenceEqual(Materials.Select(Look)))
            {
                Materials = items;
            }

            static string Look(SectionMaterialItem item) => item.Id + "|" + item.Name + "|" + item.Pattern;
        }

        private void LoadScales()
        {
            List<double> values = LevelScales.SheetScales.Concat(new[] { _part.Scale }).Where(v => v > 0).Distinct().OrderBy(v => v).ToList();
            if (!values.SequenceEqual(Scales.Select(s => s.Value)))
            {
                Scales = values.Select(v => new SectionScaleItem(v)).ToList();
            }
        }

        /// <summary>Cao lanh tô đang vẽ; người dùng đã tự xóa nét → 0.</summary>
        private double Lintel(string key, double? height) => _part.Hole is SectionHole hole && !hole.IsOff(key) ? height ?? 0 : 0;

        private static double Toggled(bool on, double? height) => !on ? 0 : height > 0 ? height.Value : SectionPartEdits.DefaultLintel;

        private void SetAlign(bool on, int align)
        {
            if (on && _part.Align != align)
            {
                Raise(new SectionPartPatch { Align = align });
            }
        }

        /// <summary>Thân đang ở phía này của tường (−1 trái, 0 giữa, +1 phải); đã dời tay thì không ở chỗ canh sẵn nào.</summary>
        private bool IsPlaced(int side) => _part.Hole?.Offset is null && _part.Align == (_mouthLeft ? side : -side);

        private void SetPlace(bool on, int side)
        {
            if (on && !IsPlaced(side))
            {
                Raise(new SectionPartPatch { WallSide = side });
            }
        }

        private void Raise(SectionPartPatch patch)
        {
            if (!_loading)
            {
                Changed?.Invoke(this, patch);
            }
        }
    }
}
