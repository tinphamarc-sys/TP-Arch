using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>
    /// Một mẫu trong cửa sổ Thư viện cửa: ô sửa (tên, nhóm, ghi chú, vị trí trong tường; Bộ cửa thêm loại / ký hiệu / R × C / bậu / khuôn / cánh) + hình demo
    /// vẽ từ dữ liệu. Sửa trên bản chép — <see cref="DoorLibraryViewModel"/> ghi file khi Lưu / chọn mẫu khác.
    /// </summary>
    public sealed class DoorLibraryRow : ObservableObject
    {
        private readonly DoorLibraryRecord _record;
        private readonly Func<string, string> _typeSymbol;
        private string _name;
        private string _group;
        private bool _recordChanged;

        internal DoorLibraryRow(DoorLibraryItem item, Func<string, string> typeSymbol)
        {
            Item = item ?? throw new ArgumentNullException(nameof(item));
            _typeSymbol = typeSymbol;
            _record = item.Entry?.Clone() ?? new DoorLibraryRecord { Kind = item.Section };
            _name = item.Name;
            _group = item.Group;
        }

        public event EventHandler? Changed;

        internal DoorLibraryItem Item { get; }

        public string Path => Item.Path;

        public string Id => _record.Id;

        public bool IsSet => Item.Section == DoorLibrarySection.Set;

        public bool IsPart => !IsSet;

        /// <summary>File có dữ liệu TP-Arch (false = .dwg chép tay vào thư mục, chưa dùng được).</summary>
        public bool IsReady => Item.Entry != null;

        public bool NotReady => !IsReady;

        public bool IsDirty => _recordChanged || _name != Item.Name || !string.Equals(_group, Item.Group, StringComparison.Ordinal);

        internal bool RecordChanged => _recordChanged;

        public string Name
        {
            get => _name;
            set
            {
                if (SetProperty(ref _name, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(NameError));
                    Changed?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        /// <summary>Lỗi ô Tên (FieldError — quy chuẩn UI mục 26).</summary>
        public string NameError => _name.Trim().Length == 0 ? "Nhập tên mẫu" : string.Empty;

        public string Group
        {
            get => _group;
            set
            {
                if (SetProperty(ref _group, value ?? string.Empty))
                {
                    Changed?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public string Note
        {
            get => (IsSet ? _record.Model?.Note : _record.Note) ?? string.Empty;
            set => Edit(() =>
            {
                _record.Note = value ?? string.Empty;
                if (_record.Model != null)
                {
                    _record.Model.Note = value ?? string.Empty;
                }
            });
        }

        // ------------------------------------------------------------------ hình

        public DoorSample? PlanSample => _record.SampleOf(DoorViewKind.Plan);

        public DoorSample? ElevationSample => _record.SampleOf(DoorViewKind.Elevation);

        public DoorSample? SectionSample => _record.SampleOf(DoorViewKind.Section);

        public bool NoPlanSample => PlanSample is null;

        public bool NoElevationSample => ElevationSample is null;

        public bool NoSectionSample => SectionSample is null;

        /// <summary>Hình nhỏ trong danh sách / hình lớn của mẫu rời.</summary>
        public DoorSample? Preview => IsSet ? ElevationSample ?? PlanSample ?? SectionSample : _record.Sample;

        public bool NoPreview => Preview is null;

        // ------------------------------------------------------------------ thông số đo / đọc

        public string SizeText
        {
            get
            {
                if (!IsReady)
                {
                    return "Chưa chuẩn hóa";
                }

                (double w, double h) = _record.Size;
                return w > 0 ? $"{N(w)} × {N(h)}" : string.Empty;
            }
        }

        public string ModifiedText => DateTime.TryParse(_record.Modified, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime when)
            ? "Sửa lần cuối " + when.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)
            : string.Empty;

        /// <summary>Mẫu rời: khung + dải mép giữ nguyên khi giãn (STRETCH) + số lát.</summary>
        public string MeasureText
        {
            get
            {
                DoorSample? sample = _record.Sample;
                if (sample is null)
                {
                    return string.Empty;
                }

                string frame = sample.View == DoorViewKind.Plan
                    ? $"Rộng {N(sample.Width)} · ra phía mở {N(sample.Height)} · trong tường {N(sample.Depth)}"
                    : sample.View == DoorViewKind.Section
                        ? $"Sâu {N(sample.Width)} · cao {N(sample.Height)}"
                        : $"Rộng {N(sample.Width)} · cao {N(sample.Height)}";
                string bands = $"Dải mép trái {N(sample.Left)} · phải {N(sample.Right)} · dưới {N(sample.Bottom)} · trên {N(sample.Top)}";
                int slices = Math.Max(0, (sample.XCuts?.Count ?? 0) - 1) + Math.Max(0, (sample.YCuts?.Count ?? 0) - 1);
                return frame + "\n" + bands + (slices > 0 ? $" · {slices} lát giãn" : string.Empty) + (sample.Dynamic != null ? "\nBlock động: " + sample.Dynamic.Block : string.Empty);
            }
        }

        /// <summary>Hatch / vật liệu đã nhận trong mẫu (mọi mặt của bộ).</summary>
        public string HatchText
        {
            get
            {
                IEnumerable<DoorSample?> samples = IsSet ? new[] { PlanSample, ElevationSample, SectionSample } : new[] { _record.Sample };
                List<string> patterns = samples.Where(s => s != null).SelectMany(s => s!.Shapes).Where(s => s.IsHatch && !s.IsSolidFill)
                    .Select(s => s.Pattern).Where(p => !string.IsNullOrEmpty(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                return patterns.Count == 0 ? "Không có hatch" : string.Join(", ", patterns);
            }
        }

        // ------------------------------------------------------------------ vị trí trong tường (mặt bằng / bộ)

        public bool HasPlacement => IsSet || Item.Section == DoorViewKind.Plan;

        public bool PlaceOpen
        {
            get => Placement == DoorDepthPlacement.Open;
            set => SetPlacement(value, DoorDepthPlacement.Open);
        }

        public bool PlaceCenter
        {
            get => Placement == DoorDepthPlacement.Center;
            set => SetPlacement(value, DoorDepthPlacement.Center);
        }

        public bool PlaceOther
        {
            get => Placement == DoorDepthPlacement.Other;
            set => SetPlacement(value, DoorDepthPlacement.Other);
        }

        private string Placement => DoorDepthPlacement.Normalize(_record.PlacementOrEmpty);

        // ------------------------------------------------------------------ Bộ cửa: thông số cửa (dùng khi Thay cửa theo bộ)

        public string DoorTypeId
        {
            get => Model.DoorTypeId;
            set => Edit(() => Model.DoorTypeId = value ?? string.Empty, value, Model.DoorTypeId);
        }

        public string Symbol
        {
            get => Model.Symbol;
            set => Edit(() => Model.Symbol = value ?? string.Empty, value, Model.Symbol);
        }

        public double Width
        {
            get => Model.Width;
            set => Edit(() => Model.Width = value, value, Model.Width);
        }

        public double Height
        {
            get => Model.Height;
            set => Edit(() => Model.Height = value, value, Model.Height);
        }

        public double SillHeight
        {
            get => Model.SillHeight;
            set => Edit(() => Model.SillHeight = value, value, Model.SillHeight);
        }

        public string OpeningName
        {
            get => Model.OpeningName;
            set => Edit(() => Model.OpeningName = value ?? string.Empty, value, Model.OpeningName);
        }

        public double FrameWidth
        {
            get => Model.Style.FrameWidth;
            set => Edit(() => Model.Style.FrameWidth = Math.Max(0, value), value, Model.Style.FrameWidth);
        }

        public double LeafThickness
        {
            get => Model.Style.LeafThickness;
            set => Edit(() => Model.Style.LeafThickness = Math.Max(0, value), value, Model.Style.LeafThickness);
        }

        public double SwingAngle
        {
            get => Model.Style.SwingAngle;
            set => Edit(() => Model.Style.SwingAngle = Math.Min(Math.Max(value, OpeningStyle.MinSwingAngle), OpeningStyle.MaxSwingAngle), value, Model.Style.SwingAngle);
        }

        /// <summary>Tỉ lệ cánh phía bản lề (cửa 2 cánh), theo %.</summary>
        public double LeafPercent
        {
            get => Math.Round(Model.Style.LeafRatio * 100, 1);
            set => Edit(() => Model.Style.LeafRatio = Math.Min(Math.Max(value / 100, 0.1), 0.9), value, LeafPercent);
        }

        public string SymbolLabel => DoorSymbol.Label(DoorSymbol.IsValid(Model.Symbol) ? Model.Symbol : _typeSymbol(Model.DoorTypeId));

        public bool HasBlock => IsSet && Model.Style.HasBlock;

        public string BlockText => !HasBlock
            ? "Chưa gắn block (vẽ theo mẫu 3 mặt / tham số)."
            : Model.Style.IsDynamic
                ? $"Block động: {Model.Style.BlockName} — {Model.Style.Dynamic.Describe()}"
                : $"Block: {Model.Style.BlockName} (rộng gốc {N(Model.Style.BlockBaseWidth)} mm, giãn theo R)";

        private DoorModel Model => _record.Model ??= new DoorModel { Id = _record.Id };

        // ------------------------------------------------------------------ thao tác

        /// <summary>Đặt / bỏ một mặt của Bộ cửa (chép mẫu — sửa mẫu rời sau không đổi bộ).</summary>
        public void SetSample(string view, DoorSample? sample, string? placement = null)
        {
            if (!IsSet || !DoorLibrarySection.IsView(view))
            {
                return;
            }

            Edit(() =>
            {
                Model.Style.SetSample(view, sample is null ? null : JsonCodec.Deserialize<DoorSample>(JsonCodec.Serialize(sample)));
                if (!string.IsNullOrEmpty(placement))
                {
                    Model.Style.DepthPlacement = DoorDepthPlacement.Normalize(placement);
                }

                Model.Style.Normalize();
            });
        }

        public void RemoveBlock() => Edit(() =>
        {
            Model.Style.BlockName = string.Empty;
            Model.Style.BlockBaseWidth = 0;
            Model.Style.Dynamic = new DoorBlockMap();
        });

        /// <summary>Dữ liệu để ghi (bản chép).</summary>
        internal DoorLibraryRecord ToRecord() => _record.Clone();

        private void SetPlacement(bool on, string placement)
        {
            if (!on || Placement == placement || !HasPlacement)
            {
                return;
            }

            Edit(() =>
            {
                if (IsSet)
                {
                    Model.Style.DepthPlacement = placement;
                }
                else
                {
                    _record.Placement = placement;
                }
            });
        }

        private void Edit<T>(Action apply, T value, T current)
        {
            if (!EqualityComparer<T>.Default.Equals(value, current))
            {
                Edit(apply);
            }
        }

        private void Edit(Action apply, [CallerMemberName] string? name = null)
        {
            apply();
            _recordChanged = true;
            OnPropertyChanged(string.Empty); // hình demo / tóm tắt / vị trí đọc lại
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private static string N(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
