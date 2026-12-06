using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using TPArch.Core.Grids;
using TPArch.UI.Mvvm;
using TPArch.UI.State;

namespace TPArch.UI.Grids
{
    /// <summary>Một dòng của ô "Mẫu" trên bảng vẽ lưới gọn: nhập số (mặc định) hoặc một lưới đã lưu ★.</summary>
    public sealed class GridQuickTemplate
    {
        public GridQuickTemplate(string label, GridSystem? grid)
        {
            Label = label;
            Grid = grid;
        }

        public string Label { get; }

        /// <summary>null = nhập số ở bốn ô.</summary>
        public GridSystem? Grid { get; }

        public override string ToString() => Label;
    }

    /// <summary>
    /// Bảng vẽ lưới GỌN (V4 06/12, spec docs/specs/ui/free-drawing.md câu V4-2): Mẫu ★ · Trục dọc (khoảng + tên đầu) · Trục ngang (khoảng + tên đầu) · xem trước → Vẽ → lệnh
    /// hỏi điểm gốc. Không Gắn tại / Góc; đoạn thò, bóng tên, Đồng bộ ở mini panel lưới. Bốn ô nhớ trên máy (ToolState <c>grid.quick.*</c>, AGENTS mục 22). Mẫu ★ không phải lưới
    /// chữ nhật (quạt, cung…) → vẽ nguyên mẫu, bốn ô mờ.
    /// </summary>
    public sealed class GridQuickViewModel : ObservableObject
    {
        public const string KeyX = "grid.quick.x";
        public const string KeyXFirst = "grid.quick.xFirst";
        public const string KeyY = "grid.quick.y";
        public const string KeyYFirst = "grid.quick.yFirst";
        public const string KeyTemplate = "grid.quick.template";

        private string _xSpacing;
        private string _xFirst;
        private string _ySpacing;
        private string _yFirst;
        private GridQuickTemplate _template;
        private ImageSource? _preview;
        private string _xError = string.Empty;
        private string _yError = string.Empty;
        private string _error = string.Empty;
        private bool _loading;

        public GridQuickViewModel(IGridTemplateStore? store = null)
        {
            _xSpacing = ToolState.GetString(KeyX, "4x3600");
            _xFirst = ToolState.GetString(KeyXFirst, "1");
            _ySpacing = ToolState.GetString(KeyY, "3x3000");
            _yFirst = ToolState.GetString(KeyYFirst, "A");
            var templates = new List<GridQuickTemplate> { new GridQuickTemplate("Nhập số", null) };
            PersonalGridLibrary library = (store ?? FileGridTemplateStore.Default).Load();
            templates.AddRange(library.Templates.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(t => new GridQuickTemplate(PersonalGridLibrary.Marker + t.Name, t.Grid.Clone())));
            Templates = templates;
            _template = templates[0];
            string remembered = ToolState.GetString(KeyTemplate, string.Empty);
            if (templates.FirstOrDefault(t => t.Grid != null && t.Label == remembered) is GridQuickTemplate last)
            {
                Template = last; // mẫu ★ lần trước (nạp số của mẫu)
            }

            Refresh();
        }

        public IReadOnlyList<GridQuickTemplate> Templates { get; }

        public GridQuickTemplate Template
        {
            get => _template;
            set
            {
                if (value is null || !SetProperty(ref _template, value))
                {
                    return;
                }

                ToolState.SetString(KeyTemplate, value.Grid != null ? value.Label : string.Empty); // nhớ ngay khi đổi (AGENTS mục 22)

                if (value.Grid != null && GridQuick.Describe(value.Grid) is GridQuickInput input)
                {
                    _loading = true;
                    XSpacing = input.XSpacing;
                    XFirst = input.XFirst;
                    YSpacing = input.YSpacing;
                    YFirst = input.YFirst;
                    _loading = false;
                }
                else if (value.Grid is null)
                {
                    // Về "Nhập số": trả lại số người dùng gõ lần trước (không giữ số của mẫu ★).
                    _loading = true;
                    XSpacing = ToolState.GetString(KeyX, "4x3600");
                    XFirst = ToolState.GetString(KeyXFirst, "1");
                    YSpacing = ToolState.GetString(KeyY, "3x3000");
                    YFirst = ToolState.GetString(KeyYFirst, "A");
                    _loading = false;
                }

                OnPropertyChanged(nameof(IsCustom));
                OnPropertyChanged(nameof(CanType));
                Refresh();
            }
        }

        /// <summary>Mẫu ★ không phải lưới chữ nhật: vẽ nguyên mẫu, bốn ô không dùng.</summary>
        public bool IsCustom => _template.Grid != null && GridQuick.Describe(_template.Grid) is null;

        public bool CanType => !IsCustom;

        /// <summary>Đang dùng một mẫu ★ (giữ đoạn thò / bóng tên của mẫu).</summary>
        public bool FromTemplate => _template.Grid != null;

        public string XSpacing
        {
            get => _xSpacing;
            set => Set(ref _xSpacing, value);
        }

        public string XFirst
        {
            get => _xFirst;
            set => Set(ref _xFirst, value);
        }

        public string YSpacing
        {
            get => _ySpacing;
            set => Set(ref _ySpacing, value);
        }

        public string YFirst
        {
            get => _yFirst;
            set => Set(ref _yFirst, value);
        }

        public ImageSource? Preview
        {
            get => _preview;
            private set => SetProperty(ref _preview, value);
        }

        public string XError
        {
            get => _xError;
            private set => SetProperty(ref _xError, value);
        }

        public string YError
        {
            get => _yError;
            private set => SetProperty(ref _yError, value);
        }

        /// <summary>Lỗi chung (tên trùng giữa hai phương…) — thay dòng nhắc ở chân bảng.</summary>
        public string Error
        {
            get => _error;
            private set
            {
                if (SetProperty(ref _error, value))
                {
                    OnPropertyChanged(nameof(HasError));
                    OnPropertyChanged(nameof(ShowHint));
                }
            }
        }

        public bool HasError => _error.Length > 0;

        /// <summary>Dòng nhắc chân bảng — lỗi chung hiện thay chỗ (Quy chuẩn UI v2, chân bảng chuẩn).</summary>
        public bool ShowHint => _error.Length == 0;

        public string Hint => "Bấm Vẽ rồi chọn điểm gốc (giao trục đầu).";

        /// <summary>Lưới để vẽ (toạ độ lưới, gốc = giao trục đầu); ô sai → null + lỗi hiện tại ô. Đúng → nhớ bốn ô trên máy.</summary>
        public GridSystem? TryBuild()
        {
            if (IsCustom)
            {
                return _template.Grid!.Clone();
            }

            GridSystem? system = Build();
            if (system != null)
            {
                if (_template.Grid != null)
                {
                    // Mẫu ★ dạng chữ nhật: giữ đoạn thò / bóng tên của mẫu.
                    system.Overhang = _template.Grid.Overhang;
                    system.BubbleBothEnds = _template.Grid.BubbleBothEnds;
                    system.FollowComponents = _template.Grid.FollowComponents;
                }
            }

            return system;
        }

        private GridSystem? Build()
        {
            var input = new GridQuickInput { XSpacing = XSpacing, XFirst = XFirst, YSpacing = YSpacing, YFirst = YFirst };
            GridSystem? system = GridQuick.Build(input, out string error);
            XError = error.StartsWith("Trục dọc:", StringComparison.Ordinal) ? error.Substring("Trục dọc:".Length).Trim() : string.Empty;
            YError = error.StartsWith("Trục ngang:", StringComparison.Ordinal) ? error.Substring("Trục ngang:".Length).Trim() : string.Empty;
            Error = XError.Length == 0 && YError.Length == 0 ? error : string.Empty;
            return system;
        }

        private void Set(ref string field, string? value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
        {
            if (SetProperty(ref field, value ?? string.Empty, name) && !_loading)
            {
                string? key = name switch
                {
                    nameof(XSpacing) => KeyX,
                    nameof(XFirst) => KeyXFirst,
                    nameof(YSpacing) => KeyY,
                    nameof(YFirst) => KeyYFirst,
                    _ => null,
                };
                if (key != null && _template.Grid is null)
                {
                    ToolState.SetString(key, field.Trim()); // nhớ ngay khi gõ (AGENTS mục 22) — số của mẫu ★ không ghi đè số người dùng gõ
                }

                Refresh();
            }
        }

        private void Refresh()
        {
            GridSystem? system = IsCustom ? _template.Grid : Build();
            if (IsCustom)
            {
                XError = YError = Error = string.Empty;
            }

            if (system != null)
            {
                Preview = GridPreview.RenderThumbnail(system);
            }
        }
    }
}
