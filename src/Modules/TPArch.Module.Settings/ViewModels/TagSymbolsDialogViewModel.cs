using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.Core.Settings;
using TPArch.Module.Settings.Services;
using TPArch.Module.Settings.Views;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Settings.ViewModels
{
    /// <summary>Một loại tag (Tường / Cửa đi / Cửa sổ) trong bảng ký hiệu + ký hiệu đang sửa của loại đó.</summary>
    public sealed class TagKindRow : ObservableObject
    {
        private TagSymbol _symbol;

        public TagKindRow(string kind, TagSymbol symbol)
        {
            Kind = kind;
            _symbol = symbol.Clone().Normalize();
        }

        public string Kind { get; }

        public string Title => TagKinds.DisplayName(Kind);

        public TagSymbol Symbol
        {
            get => _symbol;
            set
            {
                _symbol = value;
                Refresh();
            }
        }

        public string Summary => TagSymbolsDialogViewModel.Describe(_symbol);

        public void Refresh()
        {
            OnPropertyChanged(nameof(Symbol));
            OnPropertyChanged(nameof(Summary));
        }
    }

    /// <summary>Mục trong ô "Chọn mẫu": mẫu của tool hoặc ký hiệu trong thư viện cá nhân.</summary>
    public sealed class TagTemplateItem
    {
        public TagTemplateItem(TagSymbol symbol, bool fromLibrary)
        {
            Symbol = symbol;
            FromLibrary = fromLibrary;
        }

        public TagSymbol Symbol { get; }

        public bool FromLibrary { get; }

        public string DisplayName => (FromLibrary ? "★ " : string.Empty) + Symbol.Name;
    }

    public sealed class TagShapeOption
    {
        public TagShapeOption(string id)
        {
            Id = id;
        }

        public string Id { get; }

        public string Name => TagShapes.DisplayName(Id);
    }

    /// <summary>
    /// Bảng "Ký hiệu tag" giữa màn hình (spec tags-v2 T3 + T4): chọn loại → chọn mẫu / sửa hình, nội dung, cỡ chữ, đệm, kẻ ngang → ô xem trước
    /// với giá trị mẫu; lưu vào thư viện cá nhân; hoặc dùng block công ty có thuộc tính. Không gọi AutoCAD: "Lấy block trong bản vẽ" đóng bảng
    /// với <see cref="PickBlockRequested"/> — lệnh TPA_TAG_SYMBOLS hỏi block rồi mở lại bảng.
    /// </summary>
    public sealed class TagSymbolsDialogViewModel : ObservableObject
    {
        private readonly TagSymbolLibrary _library;
        private TagKindRow? _selectedKind;
        private TagTemplateItem? _selectedTemplate;
        private ImageSource? _preview;
        private string _message = string.Empty;
        private bool _loading;

        public TagSymbolsDialogViewModel(TagSymbolSettings current, TagSymbolLibrary library, string? kind = null)
        {
            _library = library ?? throw new ArgumentNullException(nameof(library));
            TagSymbolSettings source = (current ?? new TagSymbolSettings()).Clone();
            foreach (string k in TagKinds.All)
            {
                Kinds.Add(new TagKindRow(k, source.For(k)));
            }

            Shapes = TagShapes.All.Select(s => new TagShapeOption(s)).ToList();
            ApplyTemplateCommand = new RelayCommand(ApplyTemplate, () => SelectedTemplate != null && SelectedKind != null);
            SaveToLibraryCommand = new RelayCommand(SaveToLibrary, () => SelectedKind != null);
            RemoveFromLibraryCommand = new RelayCommand(RemoveFromLibrary, () => SelectedTemplate?.FromLibrary == true);
            PickBlockCommand = new RelayCommand(() =>
            {
                PickBlockRequested = true;
                CloseRequested?.Invoke(this, EventArgs.Empty);
            });
            ClearBlockCommand = new RelayCommand(() => Edit(s => s.Block = string.Empty), () => SelectedKind?.Symbol.UsesBlock == true);
            LoadTemplates(null);
            SelectedKind = Kinds.FirstOrDefault(r => r.Kind == kind) ?? Kinds[0];
        }

        /// <summary>Bảng xin đóng để lệnh hỏi block trong bản vẽ.</summary>
        public event EventHandler? CloseRequested;

        public ObservableCollection<TagKindRow> Kinds { get; } = new ObservableCollection<TagKindRow>();

        public ObservableCollection<TagTemplateItem> Templates { get; } = new ObservableCollection<TagTemplateItem>();

        public IReadOnlyList<TagShapeOption> Shapes { get; }

        public ICommand ApplyTemplateCommand { get; }

        public ICommand SaveToLibraryCommand { get; }

        public ICommand RemoveFromLibraryCommand { get; }

        public ICommand PickBlockCommand { get; }

        public ICommand ClearBlockCommand { get; }

        /// <summary>Người dùng bấm "Lấy block trong bản vẽ…" (loại = <see cref="SelectedKind"/>).</summary>
        public bool PickBlockRequested { get; set; }

        public string LibraryFolder => _library.Folder;

        public TagKindRow? SelectedKind
        {
            get => _selectedKind;
            set
            {
                if (SetProperty(ref _selectedKind, value))
                {
                    RefreshEditor();
                }
            }
        }

        public TagTemplateItem? SelectedTemplate
        {
            get => _selectedTemplate;
            set => SetProperty(ref _selectedTemplate, value);
        }

        public string Name
        {
            get => Current?.Name ?? string.Empty;
            set => Edit(s => s.Name = value ?? string.Empty);
        }

        public string Shape
        {
            get => Current?.Shape ?? TagShapes.None;
            set => Edit(s => s.Shape = TagShapes.Normalize(value));
        }

        public string Line1
        {
            get => LineAt(0);
            set => SetLine(0, value);
        }

        public string Line2
        {
            get => LineAt(1);
            set => SetLine(1, value);
        }

        public string Line3
        {
            get => LineAt(2);
            set => SetLine(2, value);
        }

        public string TextScaleText
        {
            get => Format(Current?.TextScale ?? 1);
            set
            {
                if (TryParse(value, out double v) && v > 0 && v <= 5)
                {
                    Edit(s => s.TextScale = v);
                }
            }
        }

        public string PaddingText
        {
            get => Format(Current?.Padding ?? 0.4);
            set
            {
                if (TryParse(value, out double v) && v >= 0 && v <= 3)
                {
                    Edit(s => s.Padding = v);
                }
            }
        }

        public bool Dividers
        {
            get => Current?.Dividers ?? false;
            set => Edit(s => s.Dividers = value);
        }

        public bool UsesBlock => Current?.UsesBlock == true;

        public string BlockText => UsesBlock
            ? $"Block công ty: \"{Current!.Block}\" (vẽ cho tỷ lệ 1:{Format(Current.DrawnScale)}). Thuộc tính điền theo tên: Kyhieucua / MA → mã, "
              + "Kich thuoc → rộng x cao, Cao do → cao độ đáy, TEN → tên. Điểm chèn của block = tâm ký hiệu. Hình + dòng bên trên chỉ dùng khi bản vẽ thiếu block."
            : "Chưa dùng block — vẽ theo hình + dòng nội dung bên trên.";

        public ImageSource? Preview
        {
            get => _preview;
            private set => SetProperty(ref _preview, value);
        }

        public string Message
        {
            get => _message;
            private set => SetProperty(ref _message, value);
        }

        public string Hint => "Mẫu nội dung: {ma} mã kiểu, {rong} {cao} kích thước cửa, {caodo} cao độ đáy cửa, {day} dày tường, {ten} mô tả kiểu. "
            + "Xem trước dùng giá trị mẫu D1, 1200 × 1500, 900.";

        private TagSymbol? Current => _selectedKind?.Symbol;

        /// <summary>Mô tả ngắn một ký hiệu (bảng + tab Tiêu chuẩn).</summary>
        public static string Describe(TagSymbol symbol)
        {
            if (symbol is null)
            {
                return string.Empty;
            }

            string lines = string.Join(" / ", (symbol.Lines ?? new List<string>()).Where(l => !string.IsNullOrWhiteSpace(l)));
            string text = TagShapes.DisplayName(symbol.Shape) + ": " + lines + (symbol.Dividers ? " (kẻ ngang)" : string.Empty);
            return symbol.UsesBlock ? $"Block \"{symbol.Block}\" — dự phòng {text}" : text;
        }

        /// <summary>Gán block công ty cho loại đang chọn (sau khi lệnh lấy được block + ghi .dwg vào thư viện).</summary>
        public void SetBlock(string block, double drawnScale)
        {
            Edit(s =>
            {
                s.Block = block ?? string.Empty;
                s.DrawnScale = drawnScale > 0 ? drawnScale : 0;
            });
            Message = $"Đã gán block \"{block}\" cho tag {SelectedKind?.Title.ToLowerInvariant()}.";
        }

        public void SetMessage(string message) => Message = message ?? string.Empty;

        public TagSymbolSettings Build()
        {
            var result = new TagSymbolSettings();
            foreach (TagKindRow row in Kinds)
            {
                result.Set(row.Kind, row.Symbol);
            }

            return result;
        }

        private void ApplyTemplate()
        {
            if (SelectedTemplate is null || SelectedKind is null)
            {
                return;
            }

            TagSymbol copy = SelectedTemplate.Symbol.Clone().Normalize(); // thay hoàn toàn (kể cả block công ty đang gán)
            SelectedKind.Symbol = copy;
            RefreshEditor();
            Message = $"Đã dùng \"{copy.Name}\" cho tag {SelectedKind.Title.ToLowerInvariant()}.";
        }

        private void SaveToLibrary()
        {
            TagSymbol? symbol = Current;
            if (symbol is null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(symbol.Name) || symbol.Name.StartsWith("Mẫu tool", StringComparison.Ordinal))
            {
                Message = "Đặt tên riêng cho ký hiệu (ô Tên) trước khi lưu vào thư viện.";
                return;
            }

            try
            {
                _library.Add(symbol);
                LoadTemplates(symbol.Name);
                Message = $"Đã lưu \"{symbol.Name}\" vào thư viện cá nhân ({_library.Folder}).";
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Message = "Không ghi được thư viện: " + ex.Message;
            }
        }

        private void RemoveFromLibrary()
        {
            if (SelectedTemplate?.FromLibrary != true)
            {
                return;
            }

            string name = SelectedTemplate.Symbol.Name;
            try
            {
                _library.Remove(name);
                LoadTemplates(null);
                Message = $"Đã xóa \"{name}\" khỏi thư viện cá nhân (bản vẽ đang dùng vẫn giữ).";
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Message = "Không ghi được thư viện: " + ex.Message;
            }
        }

        private void LoadTemplates(string? select)
        {
            Templates.Clear();
            foreach (TagSymbol preset in TagSymbolRules.Presets())
            {
                Templates.Add(new TagTemplateItem(preset, fromLibrary: false));
            }

            foreach (TagSymbol item in _library.Load().Items.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                Templates.Add(new TagTemplateItem(item.Normalize(), fromLibrary: true));
            }

            SelectedTemplate = Templates.FirstOrDefault(t => t.FromLibrary && string.Equals(t.Symbol.Name, select, StringComparison.OrdinalIgnoreCase))
                ?? Templates.FirstOrDefault();
        }

        private string LineAt(int index)
        {
            List<string>? lines = Current?.Lines;
            return lines != null && index < lines.Count ? lines[index] : string.Empty;
        }

        private void SetLine(int index, string value)
        {
            Edit(s =>
            {
                var lines = new List<string> { LineAt(0), LineAt(1), LineAt(2) };
                lines[index] = value ?? string.Empty;
                while (lines.Count > 1 && string.IsNullOrWhiteSpace(lines[lines.Count - 1]))
                {
                    lines.RemoveAt(lines.Count - 1);
                }

                s.Lines = lines;
            });
        }

        private void Edit(Action<TagSymbol> change)
        {
            if (_loading || Current is null)
            {
                return;
            }

            change(Current);
            Current.Normalize();
            SelectedKind!.Refresh();
            RefreshEditor();
        }

        private void RefreshEditor()
        {
            _loading = true;
            try
            {
                foreach (string name in new[]
                {
                    nameof(Name), nameof(Shape), nameof(Line1), nameof(Line2), nameof(Line3), nameof(TextScaleText), nameof(PaddingText),
                    nameof(Dividers), nameof(UsesBlock), nameof(BlockText),
                })
                {
                    OnPropertyChanged(name);
                }
            }
            finally
            {
                _loading = false;
            }

            Preview = Current is null ? null : TagSymbolPreview.Render(Current, TagSymbolRules.SampleValues);
            RelayCommand.RaiseCanExecuteChanged();
        }

        private static string Format(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        private static bool TryParse(string? text, out double value) =>
            double.TryParse((text ?? string.Empty).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
