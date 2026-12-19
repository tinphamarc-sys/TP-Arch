using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Module.Settings.Services;
using TPArch.UI.Feedback;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Settings.ViewModels
{
    /// <summary>
    /// Mục KIỂU DIM của tab ⚙ Tiêu chuẩn (người dùng chốt 19/12, spec docs/specs/settings/dim-style.md): mẫu (hút từ bản vẽ, lưu ở TP Arch\Thư viện\Dim khi bấm Lưu), tên kiểu,
    /// thông số thường dùng + ▸ Nâng cao, tỷ lệ "Tạo cho". Ô khác bộ đã lưu → nhãn cam (<see cref="Edited"/>); "Áp dim chọn" đặt riêng các ô đó lên dim quét rồi trả ô về bộ đã lưu.
    /// </summary>
    public sealed class DimStyleViewModel : ObservableObject
    {
        /// <summary>Mã mẫu gốc của tool trong ô Mẫu.</summary>
        public const string ToolSample = "";

        private readonly ICommandSender _commands;
        private readonly IColorPicker _colorPicker;
        private readonly Action _changed;
        private readonly Func<double> _drawingScale;
        private DimStyleSpec _saved = new DimStyleSpec();
        private DimStyleSpec _draft = new DimStyleSpec();
        private DimSampleChoice? _selectedSample;
        private DimEdited _edited = new DimEdited(new List<DimField>());
        private string _newScale = string.Empty;
        private bool _loading;

        public DimStyleViewModel(ICommandSender commands, IColorPicker colorPicker, Action changed, Func<double> drawingScale)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _colorPicker = colorPicker ?? throw new ArgumentNullException(nameof(colorPicker));
            _changed = changed ?? throw new ArgumentNullException(nameof(changed));
            _drawingScale = drawingScale ?? throw new ArgumentNullException(nameof(drawingScale));

            PickSampleCommand = new RelayCommand(() => _commands.Send(SettingsCommandNames.DimSamplePick));
            ApplyPickedCommand = new RelayCommand(ApplyPicked, () => _edited.Count > 0);
            ArrowCommand = new RelayCommand(p => Arrow = p as string ?? string.Empty);
            PickLineColorCommand = new RelayCommand(() => PickColor(true));
            PickTextColorCommand = new RelayCommand(() => PickColor(false));
            AddScaleCommand = new RelayCommand(AddScale);
            RemoveScaleCommand = new RelayCommand(p => RemoveScale(p as DimScaleChip));
            StandardsPick.DimPicked += OnDimPicked;
            StandardsPick.DimApplied += Revert;
        }

        public ICommand PickSampleCommand { get; }

        /// <summary>Nút Áp dim chọn — chỉ sáng khi có ô khác bộ đã lưu.</summary>
        public ICommand ApplyPickedCommand { get; }

        public ICommand ArrowCommand { get; }

        public ICommand PickLineColorCommand { get; }

        public ICommand PickTextColorCommand { get; }

        public ICommand AddScaleCommand { get; }

        public ICommand RemoveScaleCommand { get; }

        /// <summary>Ô Mẫu: mẫu gốc của tool + mẫu trong thư viện + mẫu vừa hút (chờ Lưu).</summary>
        public ObservableCollection<DimSampleChoice> Samples { get; } = new ObservableCollection<DimSampleChoice>();

        public ObservableCollection<DimScaleChip> Scales { get; } = new ObservableCollection<DimScaleChip>();

        public IReadOnlyList<DimChoice> Arrows => DimStyleRules.Arrows;

        public IReadOnlyList<DimChoice> Fonts => DimStyleRules.Fonts;

        public IReadOnlyList<UnitPrecisionChoice> DecimalsChoices { get; } =
            Enumerable.Range(0, 4).Select(n => new UnitPrecisionChoice(n, DimStyleRules.DecimalsLabel(n))).ToList();

        public IReadOnlyList<DimTextPlace> TextPlaces { get; } = new[] { new DimTextPlace(true, "Trên đường"), new DimTextPlace(false, "Giữa đường") };

        /// <summary>Ô đã đổi so với bộ đã lưu — XAML <c>{Binding DimStyle.Edited[Arrow]}</c> tô nhãn cam.</summary>
        public DimEdited Edited
        {
            get => _edited;
            private set => SetProperty(ref _edited, value);
        }

        public bool HasEdits => _edited.Count > 0;

        public string ApplyTip => _edited.Count > 0
            ? "Áp dim chọn: " + DimStyleRules.Describe(_edited.Fields) + " → dim chọn / quét"
            : "Áp dim chọn — đổi ô trước, ô đổi hiện màu cam";

        public DimSampleChoice? SelectedSample
        {
            get => _selectedSample;
            set
            {
                if (value is null || ReferenceEquals(value, _selectedSample))
                {
                    return;
                }

                _selectedSample = value;
                OnPropertyChanged();
                if (!_loading)
                {
                    _draft = DimStyleRules.WithLook(_draft, value.Spec);
                    _draft.Sample = value.Code;
                    RefreshAll();
                }
            }
        }

        public string BaseName
        {
            get => DimStyleRules.BaseName(_draft.Name);
            set
            {
                string pattern = DimStyleRules.Pattern(value);
                if (pattern != _draft.Name)
                {
                    _draft.Name = pattern;
                    Changed(nameof(BaseName), nameof(NameSample));
                }
            }
        }

        public string NameSample => _draft.NameFor(_drawingScale()) + " …";

        public double TextHeight
        {
            get => _draft.TextHeight;
            set => SetNumber(value, v => _draft.TextHeight = v, _draft.TextHeight, nameof(TextHeight), nameof(TextModelText));
        }

        public string TextModelText => "→ " + Format(_draft.TextHeight * _drawingScale()) + " trên bản vẽ";

        public string Arrow
        {
            get => _draft.Arrow ?? string.Empty;
            set
            {
                if (!string.Equals(_draft.Arrow ?? string.Empty, value ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                {
                    _draft.Arrow = value ?? string.Empty;
                    Changed(nameof(Arrow), nameof(ArrowLabel));
                }
            }
        }

        public string ArrowLabel => DimStyleRules.Arrows.FirstOrDefault(a => string.Equals(a.Code, Arrow, StringComparison.OrdinalIgnoreCase))?.Label ?? Arrow;

        public double ArrowSize
        {
            get => _draft.ArrowSize;
            set => SetNumber(value, v => _draft.ArrowSize = v, _draft.ArrowSize, nameof(ArrowSize));
        }

        public double FixedExtension
        {
            get => _draft.FixedExtension;
            set => SetNumber(value, v => _draft.FixedExtension = v, _draft.FixedExtension, nameof(FixedExtension));
        }

        public double BaselineSpacing
        {
            get => _draft.BaselineSpacing;
            set => SetNumber(value, v => _draft.BaselineSpacing = v, _draft.BaselineSpacing, nameof(BaselineSpacing));
        }

        public int Decimals
        {
            get => _draft.Decimals;
            set
            {
                int v = Math.Max(0, Math.Min(8, value));
                if (v != _draft.Decimals)
                {
                    _draft.Decimals = v;
                    Changed(nameof(Decimals));
                }
            }
        }

        public short LineColor => _draft.LineColor;

        public short TextColor => _draft.TextColor;

        public string LineColorLabel => ColorLabel(_draft.LineColor);

        public string TextColorLabel => ColorLabel(_draft.TextColor);

        public bool TextAbove
        {
            get => _draft.TextAbove;
            set
            {
                if (value != _draft.TextAbove)
                {
                    _draft.TextAbove = value;
                    Changed(nameof(TextAbove));
                }
            }
        }

        public string TextStyle
        {
            get => _draft.TextStyle ?? string.Empty;
            set
            {
                DimChoice? font = DimStyleRules.Fonts.FirstOrDefault(f => string.Equals(f.Code, value, StringComparison.OrdinalIgnoreCase));
                if (font is null || string.Equals(font.Code, _draft.TextStyle, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                _draft.TextStyle = font.Code;
                _draft.Font = font.Extra;
                Changed(nameof(TextStyle));
            }
        }

        /// <summary>Kiểu chữ hiện có của mẫu (hút từ bản vẽ có thể là kiểu ngoài danh sách) — thêm vào ô chọn để vẫn hiện đúng.</summary>
        public IReadOnlyList<DimChoice> FontChoices =>
            DimStyleRules.Fonts.Any(f => string.Equals(f.Code, _draft.TextStyle, StringComparison.OrdinalIgnoreCase)) || string.IsNullOrWhiteSpace(_draft.TextStyle)
                ? DimStyleRules.Fonts
                : DimStyleRules.Fonts.Concat(new[] { new DimChoice(_draft.TextStyle, _draft.TextStyle + " (mẫu)", _draft.Font) }).ToList();

        public double TextWidth
        {
            get => _draft.TextWidth;
            set => SetNumber(value, v => _draft.TextWidth = v, _draft.TextWidth, nameof(TextWidth));
        }

        public double TextGap
        {
            get => _draft.TextGap;
            set => SetNumber(value, v => _draft.TextGap = v, _draft.TextGap, nameof(TextGap), allowZero: true);
        }

        public double DimLineExtend
        {
            get => _draft.DimLineExtend;
            set => SetNumber(value, v => _draft.DimLineExtend = v, _draft.DimLineExtend, nameof(DimLineExtend), allowZero: true);
        }

        public double ExtensionExtend
        {
            get => _draft.ExtensionExtend;
            set => SetNumber(value, v => _draft.ExtensionExtend = v, _draft.ExtensionExtend, nameof(ExtensionExtend), allowZero: true);
        }

        public double ExtensionOffset
        {
            get => _draft.ExtensionOffset;
            set => SetNumber(value, v => _draft.ExtensionOffset = v, _draft.ExtensionOffset, nameof(ExtensionOffset), allowZero: true);
        }

        public double Rounding
        {
            get => _draft.Rounding;
            set => SetNumber(value, v => _draft.Rounding = v, _draft.Rounding, nameof(Rounding), allowZero: true);
        }

        /// <summary>Ô gõ tỷ lệ cạnh nút ＋ của "Tạo cho" (mẫu số, vd. 75).</summary>
        public string NewScale
        {
            get => _newScale;
            set => SetProperty(ref _newScale, value ?? string.Empty);
        }

        public string ScalesSummary => Scales.Count(s => !s.IsAdd) + " tỷ lệ";

        /// <summary>Nạp bộ đã lưu: <paramref name="saved"/> = kiểu dim của bộ chuẩn đang dùng (bỏ mẫu hút chưa lưu).</summary>
        public void Load(DimStyleSpec saved)
        {
            _loading = true;
            try
            {
                StandardsPick.PendingDimSamples.Clear();
                _saved = DimStyleRules.Clone(saved ?? new DimStyleSpec());
                _draft = DimStyleRules.Clone(_saved);
                Samples.Clear();
                Samples.Add(new DimSampleChoice(ToolSample, "M-Dim (tool)", new DimStyleSpec()));
                foreach (DimStyleSpec sample in ReadLibrary())
                {
                    Samples.Add(new DimSampleChoice(sample.Sample, sample.Sample, sample));
                }

                SelectSampleQuietly(_draft.Sample);
            }
            finally
            {
                _loading = false;
            }

            RefreshAll(markChanged: false);
        }

        /// <summary>Ghi bản nháp vào <paramref name="settings"/> (BuildSettings). Khoảng lớp đổi → dimspace dim tự động theo (mm giấy × tỷ lệ).</summary>
        public void Write(ProjectSettings settings)
        {
            settings.Dim.Style = DimStyleRules.Clone(_draft);
            if (Math.Abs(_draft.BaselineSpacing - _saved.BaselineSpacing) > 1e-9 && _draft.BaselineSpacing > 0)
            {
                settings.Dim.SpacingPaper = _draft.BaselineSpacing;
                settings.Dim.SpacingByScale.Clear();
            }
        }

        /// <summary>Tỷ lệ bản vẽ trên tab đổi → chữ "trên bản vẽ" + tên mẫu đổi theo.</summary>
        public void OnDrawingScaleChanged()
        {
            OnPropertyChanged(nameof(TextModelText));
            OnPropertyChanged(nameof(NameSample));
        }

        private IEnumerable<DimStyleSpec> ReadLibrary()
        {
            try
            {
                return DimSampleLibrary.ReadAll(TpaFolder.DimFolder);
            }
            catch (Exception)
            {
                return Array.Empty<DimStyleSpec>();
            }
        }

        private void OnDimPicked(DimReading reading)
        {
            DimStyleSpec sample = DimStyleRules.FromDimension(reading, _draft, _drawingScale());
            DimSampleChoice? existing = Samples.FirstOrDefault(s => string.Equals(s.Code, sample.Sample, StringComparison.OrdinalIgnoreCase) && s.Code.Length > 0);
            var choice = new DimSampleChoice(sample.Sample, sample.Sample + " (mới)", sample);
            if (existing != null)
            {
                Samples[Samples.IndexOf(existing)] = choice;
            }
            else
            {
                Samples.Add(choice);
            }

            StandardsPick.PendingDimSamples.RemoveAll(s => string.Equals(s.Sample, sample.Sample, StringComparison.OrdinalIgnoreCase));
            StandardsPick.PendingDimSamples.Add(DimStyleRules.Clone(sample));
            _selectedSample = choice;
            _draft = DimStyleRules.WithLook(_draft, sample);
            RefreshAll();
            Toasts.Info("Đã lấy mẫu dim \"" + sample.Sample + "\" — bấm Lưu để giữ");
        }

        private void ApplyPicked()
        {
            List<DimField> fields = DimStyleRules.Changes(_saved, _draft);
            if (fields.Count == 0)
            {
                return;
            }

            StandardsPick.PendingDimApply = new DimApplyRequest(DimStyleRules.Clone(_draft), fields, _drawingScale());
            _commands.Send(SettingsCommandNames.DimApply);
        }

        /// <summary>Áp dim chọn xong → ô về bộ đã lưu (người dùng chốt 19/12: "Tự về như chuẩn"); tên kiểu, tỷ lệ "Tạo cho" đã sửa giữ nguyên.</summary>
        private void Revert()
        {
            DimStyleSpec reverted = DimStyleRules.WithLook(_draft, _saved);
            _draft = reverted;
            _loading = true;
            try
            {
                SelectSampleQuietly(_draft.Sample);
            }
            finally
            {
                _loading = false;
            }

            RefreshAll();
        }

        private void PickColor(bool line)
        {
            short? picked = _colorPicker.PickWithByLayer(line ? _draft.LineColor : _draft.TextColor);
            if (picked is null)
            {
                return;
            }

            if (line)
            {
                _draft.LineColor = picked.Value;
                _draft.ExtensionColor = picked.Value;
                Changed(nameof(LineColor), nameof(LineColorLabel));
            }
            else
            {
                _draft.TextColor = picked.Value;
                Changed(nameof(TextColor), nameof(TextColorLabel));
            }
        }

        private void AddScale()
        {
            string text = (_newScale ?? string.Empty).Trim().Replace("1:", string.Empty).Replace(',', '.');
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double scale) || scale <= 0)
            {
                Toasts.Warning("Gõ mẫu số tỷ lệ, vd. 75");
                return;
            }

            _draft.Scales = DimStyleRules.NormalizeScales(_draft.Scales.Concat(new[] { scale }));
            NewScale = string.Empty;
            RebuildScales();
            _changed();
        }

        private void RemoveScale(DimScaleChip? chip)
        {
            if (chip is null)
            {
                return;
            }

            _draft.Scales = _draft.Scales.Where(s => Math.Abs(s - chip.Value) > 1e-9).ToList();
            RebuildScales();
            _changed();
        }

        private void RebuildScales()
        {
            Scales.Clear();
            foreach (double scale in DimStyleRules.NormalizeScales(_draft.Scales))
            {
                Scales.Add(new DimScaleChip(scale, DimStyleRules.ScaleLabel(scale), RemoveScaleCommand));
            }

            // Ô "1 : [  ] ＋" đứng cuối hàng chip (cùng WrapPanel, không xuống dòng riêng — 19/12 làm gọn theo demo)
            Scales.Add(DimScaleChip.Adder());

            OnPropertyChanged(nameof(ScalesSummary));
        }

        private void SelectSampleQuietly(string? code)
        {
            _selectedSample = Samples.FirstOrDefault(s => string.Equals(s.Code, code ?? string.Empty, StringComparison.OrdinalIgnoreCase)) ?? Samples.FirstOrDefault();
            OnPropertyChanged(nameof(SelectedSample));
        }

        private void SetNumber(double value, Action<double> set, double current, string name, bool allowZero = false, string? also = null)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0 || (!allowZero && value <= 0) || Math.Abs(value - current) < 1e-9)
            {
                OnPropertyChanged(name);
                return;
            }

            set(value);
            Changed(name, also);
        }

        private void SetNumber(double value, Action<double> set, double current, string name, string also) => SetNumber(value, set, current, name, false, also);

        private void Changed(string name, string? also = null)
        {
            OnPropertyChanged(name);
            if (also != null)
            {
                OnPropertyChanged(also);
            }

            UpdateEdited();
            _changed();
        }

        private void RefreshAll(bool markChanged = true)
        {
            foreach (string name in new[]
            {
                nameof(BaseName), nameof(NameSample), nameof(TextHeight), nameof(TextModelText), nameof(Arrow), nameof(ArrowLabel), nameof(ArrowSize), nameof(FixedExtension),
                nameof(BaselineSpacing), nameof(Decimals), nameof(LineColor), nameof(TextColor), nameof(LineColorLabel), nameof(TextColorLabel), nameof(TextAbove),
                nameof(TextStyle), nameof(FontChoices), nameof(TextWidth), nameof(TextGap), nameof(DimLineExtend), nameof(ExtensionExtend), nameof(ExtensionOffset), nameof(Rounding),
            })
            {
                OnPropertyChanged(name);
            }

            RebuildScales();
            UpdateEdited();
            if (markChanged)
            {
                _changed();
            }
        }

        private void UpdateEdited()
        {
            Edited = new DimEdited(DimStyleRules.Changes(_saved, _draft));
            OnPropertyChanged(nameof(HasEdits));
            OnPropertyChanged(nameof(ApplyTip));
            RelayCommand.RaiseCanExecuteChanged();
        }

        private static string ColorLabel(short aci) => aci == 256 ? "ByLayer" : aci == 0 ? "ByBlock" : "Màu " + aci.ToString(CultureInfo.InvariantCulture);

        private static string Format(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>Ô đã đổi — indexer theo tên <see cref="DimField"/> cho XAML (<c>Edited[Arrow]</c>).</summary>
    public sealed class DimEdited
    {
        private readonly HashSet<DimField> _fields;

        public DimEdited(IEnumerable<DimField> fields)
        {
            Fields = fields.ToList();
            _fields = new HashSet<DimField>(Fields);
        }

        public IReadOnlyList<DimField> Fields { get; }

        public int Count => _fields.Count;

        /// <summary>Tên một <see cref="DimField"/>; "Color" = màu nét hoặc màu chữ.</summary>
        public bool this[string name] => name == "Color"
            ? _fields.Contains(DimField.LineColor) || _fields.Contains(DimField.TextColor)
            : Enum.TryParse(name, out DimField field) && _fields.Contains(field);
    }

    /// <summary>Một mục của ô Mẫu.</summary>
    public sealed class DimSampleChoice
    {
        public DimSampleChoice(string code, string label, DimStyleSpec spec)
        {
            Code = code ?? string.Empty;
            Label = label;
            Spec = spec;
        }

        public string Code { get; }

        public string Label { get; }

        public DimStyleSpec Spec { get; }

        public string Summary => "Chữ " + Spec.TextHeight.ToString("0.##", CultureInfo.InvariantCulture) + " · "
            + (DimStyleRules.Arrows.FirstOrDefault(a => string.Equals(a.Code, Spec.Arrow ?? string.Empty, StringComparison.OrdinalIgnoreCase))?.Label ?? Spec.Arrow) + " "
            + Spec.ArrowSize.ToString("0.##", CultureInfo.InvariantCulture);

        public override string ToString() => Label;
    }

    /// <summary>Chip tỷ lệ của "Tạo cho" (× = bỏ).</summary>
    public sealed class DimScaleChip
    {
        public DimScaleChip(double value, string label, ICommand remove)
        {
            Value = value;
            Label = label;
            RemoveCommand = remove;
        }

        public double Value { get; }

        public string Label { get; }

        public ICommand RemoveCommand { get; }

        /// <summary>Phần tử cuối danh sách = ô thêm tỷ lệ (XAML đổi mẫu theo cờ này).</summary>
        public bool IsAdd { get; private set; }

        public static DimScaleChip Adder() => new DimScaleChip(0, string.Empty, null) { IsAdd = true };
    }

    /// <summary>Vị trí chữ dim: trên đường (DIMTAD 1) / giữa đường (0).</summary>
    public sealed class DimTextPlace
    {
        public DimTextPlace(bool above, string label)
        {
            Above = above;
            Label = label;
        }

        public bool Above { get; }

        public string Label { get; }
    }
}
