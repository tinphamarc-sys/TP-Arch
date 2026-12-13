using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using TPArch.Core.Project;
using TPArch.Module.Project.Services;
using TPArch.UI.Mvvm;
using TPArch.UI.State;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một dòng của ô "Mẫu" trên bảng Vẽ cao độ: nhập số / Bảng cao độ (Đồng bộ) / một cao độ đã lưu ★.</summary>
    public sealed class LevelQuickTemplate
    {
        public LevelQuickTemplate(string label, IReadOnlyList<BuildingLevel>? levels, bool table = false)
        {
            Label = label;
            Levels = levels;
            IsTable = table;
        }

        public string Label { get; }

        /// <summary>null = nhập số ở ba ô.</summary>
        public IReadOnlyList<BuildingLevel>? Levels { get; }

        /// <summary>Theo Bảng cao độ của bản vẽ.</summary>
        public bool IsTable { get; }

        public override string ToString() => Label;
    }

    /// <summary>
    /// Bảng Vẽ cao độ GỌN (13/12, người dùng: cao độ "giống như lưới trục" — spec free-drawing "Cao độ như lưới trục"): Mẫu (Nhập số · Bảng cao độ · ★) · Cao tầng · Cos đầu ·
    /// Tên đầu · xem trước → Vẽ → bấm ±0.000 → đầu phải. Nhập số / ★ = bộ trục cos RIÊNG (không đổi Bảng cao độ); "Bảng cao độ" = trục Đồng bộ như nút Trục cos trước đây. Ba ô
    /// nhớ trên máy (<c>levels.quick.*</c>, AGENTS mục 22). Không gọi AutoCAD.
    /// </summary>
    public sealed class LevelQuickViewModel : ObservableObject
    {
        public const string KeyHeights = "levels.quick.heights";
        public const string KeyCos = "levels.quick.cos";
        public const string KeyName = "levels.quick.name";
        public const string KeyTemplate = "levels.quick.template";

        private const string TableLabel = "Bảng cao độ";

        private readonly bool _hasLevels;
        private string _heights;
        private string _firstCos;
        private string _firstName;
        private LevelQuickTemplate _template;
        private ImageSource? _preview;
        private string _heightsError = string.Empty;
        private string _cosError = string.Empty;
        private string _error = string.Empty;
        private bool _loading;

        /// <param name="tableLevels">Tầng của Bảng cao độ (chưa có → tầng mặc định ⚙ để vẽ, Riêng).</param>
        /// <param name="hasLevels">Bản vẽ đã có tầng — mẫu "Bảng cao độ" vẽ trục Đồng bộ.</param>
        internal LevelQuickViewModel(IReadOnlyList<BuildingLevel> tableLevels, bool hasLevels, ILevelTemplateStore? store = null)
        {
            _hasLevels = hasLevels;
            _heights = ToolState.GetString(KeyHeights, "3600 3x3300");
            _firstCos = ToolState.GetString(KeyCos, "±0.000");
            _firstName = ToolState.GetString(KeyName, "Tầng 1");
            var templates = new List<LevelQuickTemplate>
            {
                new LevelQuickTemplate("Nhập số", null),
                new LevelQuickTemplate(TableLabel, ProjectRules.Sorted(tableLevels ?? Array.Empty<BuildingLevel>()), table: true),
            };
            PersonalLevelLibrary library = (store ?? FileLevelTemplateStore.Default).Load();
            templates.AddRange(library.Templates.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(t => new LevelQuickTemplate(PersonalLevelLibrary.Marker + t.Name, ProjectRules.Sorted(t.Levels))));
            Templates = templates;
            _template = templates[0];
            string remembered = ToolState.GetString(KeyTemplate, string.Empty);
            if (templates.FirstOrDefault(t => t.Levels != null && t.Label == remembered) is LevelQuickTemplate last)
            {
                Template = last; // mẫu lần trước (Bảng cao độ / ★)
            }

            Refresh();
        }

        public IReadOnlyList<LevelQuickTemplate> Templates { get; }

        public LevelQuickTemplate Template
        {
            get => _template;
            set
            {
                if (value is null || !SetProperty(ref _template, value))
                {
                    return;
                }

                ToolState.SetString(KeyTemplate, value.Levels != null ? value.Label : string.Empty); // nhớ ngay khi đổi (AGENTS mục 22)
                _loading = true;
                if (value.Levels != null && LevelQuick.Describe(value.Levels) is LevelQuickInput input)
                {
                    Heights = input.Heights;
                    FirstCos = input.FirstCos;
                    FirstName = input.FirstName;
                }
                else if (value.Levels is null)
                {
                    // Về "Nhập số": trả lại số người dùng gõ lần trước (không giữ số của mẫu).
                    Heights = ToolState.GetString(KeyHeights, "3600 3x3300");
                    FirstCos = ToolState.GetString(KeyCos, "±0.000");
                    FirstName = ToolState.GetString(KeyName, "Tầng 1");
                }

                _loading = false;
                OnPropertyChanged(nameof(CanType));
                OnPropertyChanged(nameof(Note));
                OnPropertyChanged(nameof(HasNote));
                Refresh();
            }
        }

        /// <summary>Ba ô gõ được: Nhập số, hoặc mẫu ★ dựng lại được bằng ba ô. Bảng cao độ → sửa ở Bảng cao độ.</summary>
        public bool CanType => _template.Levels is null || (!_template.IsTable && LevelQuick.Describe(_template.Levels) != null);

        /// <summary>Vẽ theo Bảng cao độ, trục Đồng bộ (bản vẽ đã có tầng).</summary>
        public bool IsSynced => _template.IsTable && _hasLevels;

        /// <summary>Mẫu ★ đang dùng (null = nhập số / Bảng cao độ) — báo trong thông báo xong.</summary>
        public string? SavedLabel => _template.Levels != null && !_template.IsTable ? _template.Label : null;

        public string Note => _template.IsTable
            ? _hasLevels ? "Theo Bảng cao độ — trục Đồng bộ. Sửa tầng: bấm hình cao độ trên tab." : "Chưa có tầng — vẽ theo tầng mặc định ⚙ (cos riêng)."
            : !CanType ? "Mẫu này vẽ nguyên — sửa sau trên mini panel." : string.Empty;

        public bool HasNote => Note.Length > 0;

        public string Heights
        {
            get => _heights;
            set => Set(ref _heights, value);
        }

        public string FirstCos
        {
            get => _firstCos;
            set => Set(ref _firstCos, value);
        }

        public string FirstName
        {
            get => _firstName;
            set => Set(ref _firstName, value);
        }

        public ImageSource? Preview
        {
            get => _preview;
            private set => SetProperty(ref _preview, value);
        }

        public string HeightsError
        {
            get => _heightsError;
            private set => SetProperty(ref _heightsError, value);
        }

        public string CosError
        {
            get => _cosError;
            private set => SetProperty(ref _cosError, value);
        }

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

        public bool ShowHint => _error.Length == 0;

        public string Hint => "Bấm Vẽ rồi chọn điểm ±0.000 và đầu phải.";

        /// <summary>Các tầng để vẽ (dưới → trên); ô sai → null + lỗi tại ô. Mẫu Bảng cao độ → đúng các tầng của bảng (giữ mã tầng để Đồng bộ).</summary>
        public List<BuildingLevel>? TryBuild()
        {
            if (!CanType)
            {
                List<BuildingLevel> copy = _template.Levels!.ToList();
                if (copy.Count == 0)
                {
                    Error = "Bảng cao độ chưa có tầng.";
                    return null;
                }

                return _template.IsTable ? copy : copy.Select(l => new BuildingLevel { Id = string.Empty, Name = l.Name, Elevation = l.Elevation }).ToList();
            }

            return Build();
        }

        private List<BuildingLevel>? Build()
        {
            var input = new LevelQuickInput { Heights = Heights, FirstCos = FirstCos, FirstName = FirstName };
            List<BuildingLevel>? levels = LevelQuick.Build(input, out string error);
            HeightsError = error.StartsWith("Cao tầng:", StringComparison.Ordinal) ? error.Substring("Cao tầng:".Length).Trim() : string.Empty;
            CosError = error.StartsWith("Cos đầu:", StringComparison.Ordinal) ? error.Substring("Cos đầu:".Length).Trim() : string.Empty;
            Error = HeightsError.Length == 0 && CosError.Length == 0 ? error : string.Empty;
            return levels;
        }

        private void Set(ref string field, string? value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
        {
            if (SetProperty(ref field, value ?? string.Empty, name) && !_loading)
            {
                string? key = name switch
                {
                    nameof(Heights) => KeyHeights,
                    nameof(FirstCos) => KeyCos,
                    nameof(FirstName) => KeyName,
                    _ => null,
                };
                if (key != null && _template.Levels is null)
                {
                    ToolState.SetString(key, field.Trim()); // nhớ ngay khi gõ (AGENTS mục 22) — số của mẫu không ghi đè số người dùng gõ
                }

                Refresh();
            }
        }

        private void Refresh()
        {
            if (_loading)
            {
                return;
            }

            IReadOnlyList<BuildingLevel>? levels = CanType ? Build() : _template.Levels;
            if (!CanType)
            {
                HeightsError = CosError = Error = string.Empty;
            }

            if (levels != null)
            {
                Preview = Views.ElevationPreview.RenderThumbnail(levels, null);
            }
        }
    }
}
