using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>
    /// Bảng "Thiết lập tầng &amp; cao độ" (mở giữa màn hình bằng lệnh TPA_LEVELS_FORM): gõ nhanh, bảng tầng, tầng đang vẽ,
    /// hình mặt đứng lớn. Sửa trên bản sao; OK → <see cref="TryBuild"/> trả khung đã kiểm tra, lệnh ghi vào bản vẽ.
    /// </summary>
    public sealed class LevelsDialogViewModel : ObservableObject
    {
        private readonly ProjectModel _source;
        private bool _loading;
        private double _defaultBeamDepth;
        private LevelRowViewModel? _selectedLevel;
        private LevelRowViewModel? _workingLevel;
        private double _quickFirst;
        private string _quickHeights = "3600 3x3300";
        private bool _quickHasBase = true;
        private double _quickBase = -450;
        private string _quickBasements = string.Empty;
        private string _quickError = string.Empty;
        private string _error = string.Empty;
        private ImageSource? _preview;

        public LevelsDialogViewModel(ProjectModel source, bool setMode = false)
        {
            _source = (source ?? throw new ArgumentNullException(nameof(source))).Clone();
            SetMode = setMode;
            _defaultBeamDepth = _source.DefaultBeamDepth;

            _loading = true;
            foreach (BuildingLevel level in ProjectRules.Sorted(_source.Levels).AsEnumerable().Reverse())
            {
                Levels.Add(new LevelRowViewModel(level, OnLevelEdited));
            }

            _workingLevel = setMode ? null : Levels.FirstOrDefault(r => r.Id == _source.CurrentLevelId) ?? Levels.LastOrDefault(); // bộ riêng: không có "tầng đang vẽ"
            MarkWorking();
            List<BuildingLevel> all = Levels.Select(r => r.ToLevel()).ToList();
            List<LevelRowViewModel> basements = Levels.Where(r => ProjectRules.IsBasement(all, r.ToLevel())).ToList(); // từ trên xuống
            List<LevelRowViewModel> ascending = Levels.Reverse().Where(r => !basements.Contains(r)).ToList();
            if (ascending.Count > 0)
            {
                // Ô gõ nhanh gợi ý theo khung hiện có.
                LevelRowViewModel? baseRow = ascending.FirstOrDefault(r => r.Name.Trim() == ProjectRules.BaseName);
                _quickHasBase = baseRow != null;
                if (baseRow != null)
                {
                    _quickBase = baseRow.Elevation;
                    ascending.Remove(baseRow);
                }

                if (ascending.Count > 0)
                {
                    _quickFirst = ascending[0].Elevation;
                }

                if (ascending.Count > 1)
                {
                    _quickHeights = GridSpacing.Format(ascending.Skip(1).Select((r, i) => r.Elevation - ascending[i].Elevation));
                }

                if (basements.Count > 0 && ascending.Count > 0)
                {
                    double above = ascending[0].Elevation;
                    var heights = new List<double>();
                    foreach (LevelRowViewModel row in basements)
                    {
                        heights.Add(above - row.Elevation);
                        above = row.Elevation;
                    }

                    _quickBasements = GridSpacing.Format(heights);
                }
            }

            _loading = false;
            AddLevelCommand = new RelayCommand(AddLevel);
            AddBasementCommand = new RelayCommand(AddBasement);
            RemoveLevelCommand = new RelayCommand(RemoveLevel, () => SelectedLevel != null && Levels.Count > 1);
            ApplyQuickCommand = new RelayCommand(ApplyQuick);
            Recompute();
        }

        public ObservableCollection<LevelRowViewModel> Levels { get; } = new ObservableCollection<LevelRowViewModel>();

        /// <summary>
        /// Bảng của MỘT bộ trục cos Riêng (14/12 — nút Bảng cao độ trên mini panel trục cos Riêng, như bảng đầy đủ của lưới Riêng): Lưu chỉ đổi các trục của bộ đó, Bảng cao độ của
        /// dự án giữ nguyên. Bỏ cột dầm / cao tường; tên được để trống / trùng (nét cos chưa đặt tên).
        /// </summary>
        public bool SetMode { get; }

        public double DefaultBeamDepth
        {
            get => _defaultBeamDepth;
            set
            {
                if (SetProperty(ref _defaultBeamDepth, value))
                {
                    Recompute();
                }
            }
        }

        public LevelRowViewModel? SelectedLevel
        {
            get => _selectedLevel;
            set
            {
                if (SetProperty(ref _selectedLevel, value))
                {
                    RefreshPreview();
                }
            }
        }

        /// <summary>Tầng đang vẽ sau khi OK.</summary>
        public LevelRowViewModel? WorkingLevel
        {
            get => _workingLevel;
            set
            {
                if (!SetProperty(ref _workingLevel, value) || value is null)
                {
                    return;
                }

                MarkWorking();
                RefreshPreview();
                OnPropertyChanged(nameof(WorkingText));
            }
        }

        public string WorkingText
        {
            get
            {
                if (_workingLevel is null)
                {
                    return string.Empty;
                }

                ProjectModel model = BuildModel();
                BuildingLevel? level = model.Levels.FirstOrDefault(l => l.Id == _workingLevel.Id);
                if (level is null)
                {
                    return string.Empty;
                }

                double? wall = ProjectRules.WallHeight(model, level);
                string height = wall.HasValue ? $"cao tường mặc định {N(wall.Value)}" : "tầng trên cùng — cao tường theo tầng dưới";
                return $"Tường mới: chân tường {ProjectRules.FormatCos(level.Elevation)}, {height}.";
            }
        }

        public double QuickFirst
        {
            get => _quickFirst;
            set => SetProperty(ref _quickFirst, value);
        }

        /// <summary>Chiều cao các tầng từ dưới lên, gõ nhanh: "3600 3x3300".</summary>
        public string QuickHeights
        {
            get => _quickHeights;
            set => SetProperty(ref _quickHeights, value ?? string.Empty);
        }

        /// <summary>Cao từng tầng hầm từ trên xuống, gõ nhanh: "3000 3300" = Hầm 1 cao 3000 (ngay dưới tầng 1), Hầm 2 cao 3300. Trống = không có hầm.</summary>
        public string QuickBasements
        {
            get => _quickBasements;
            set => SetProperty(ref _quickBasements, value ?? string.Empty);
        }

        public bool QuickHasBase
        {
            get => _quickHasBase;
            set => SetProperty(ref _quickHasBase, value);
        }

        public double QuickBase
        {
            get => _quickBase;
            set => SetProperty(ref _quickBase, value);
        }

        public string QuickError
        {
            get => _quickError;
            private set => SetProperty(ref _quickError, value);
        }

        public string Error
        {
            get => _error;
            private set => SetProperty(ref _error, value);
        }

        public string Summary
        {
            get
            {
                List<BuildingLevel> sorted = ProjectRules.Sorted(Levels.Select(r => r.ToLevel()));
                if (sorted.Count == 0)
                {
                    return string.Empty;
                }

                int basements = sorted.Count(l => ProjectRules.IsBasement(sorted, l));
                return $"{sorted.Count} tầng" + (basements > 0 ? $" (gồm {basements} hầm)" : string.Empty)
                    + $", từ {ProjectRules.FormatCos(sorted[0].Elevation)} đến {ProjectRules.FormatCos(sorted[sorted.Count - 1].Elevation)}"
                    + $" — tổng cao {N(sorted[sorted.Count - 1].Elevation - sorted[0].Elevation)}";
            }
        }

        public ImageSource Preview => _preview ??=
            Views.ElevationPreview.Render(Levels.Select(r => r.ToLevel()).ToList(), _selectedLevel?.Id, _workingLevel?.Id);

        public ICommand AddLevelCommand { get; }

        public ICommand AddBasementCommand { get; }

        public ICommand RemoveLevelCommand { get; }

        public ICommand ApplyQuickCommand { get; }

        /// <summary>Khung với tầng / dầm / tầng đang vẽ mới; null + <see cref="Error"/> nếu chưa hợp lệ.</summary>
        public ProjectModel? TryBuild()
        {
            ProjectModel model = BuildModel();
            IReadOnlyList<string> errors = SetMode ? SetErrors(model) : ProjectRules.Validate(model);
            Error = errors.Count == 0 ? string.Empty : "Chưa lưu được:\n• " + string.Join("\n• ", errors);
            return errors.Count == 0 ? model : null;
        }

        /// <summary>Bộ riêng: chỉ cần có tầng và không trùng cos.</summary>
        private static IReadOnlyList<string> SetErrors(ProjectModel model)
        {
            var errors = new List<string>();
            if (model.Levels.Count == 0)
            {
                errors.Add("Bộ trục cos cần ít nhất một cao độ.");
            }

            List<BuildingLevel> sorted = ProjectRules.Sorted(model.Levels);
            for (int i = 1; i < sorted.Count; i++)
            {
                if (sorted[i].Elevation - sorted[i - 1].Elevation < TPArch.Core.Geometry.Tolerance.Length)
                {
                    errors.Add($"Trùng cos {ProjectRules.FormatCos(sorted[i].Elevation)}.");
                }
            }

            return errors;
        }

        internal ProjectModel BuildModel()
        {
            ProjectModel model = _source.Clone();
            model.DefaultBeamDepth = _defaultBeamDepth;
            model.Levels = Levels.Select(r => r.ToLevel()).ToList();
            model.CurrentLevelId = _workingLevel?.Id ?? model.Levels.FirstOrDefault()?.Id ?? string.Empty;
            return model;
        }

        private void AddLevel()
        {
            List<LevelRowViewModel> sorted = Levels.OrderBy(r => r.Elevation).ToList();
            double top = sorted.Count > 0 ? sorted[sorted.Count - 1].Elevation : 0;
            double step = sorted.Count > 1 ? top - sorted[sorted.Count - 2].Elevation : 3300;
            var row = new LevelRowViewModel(new BuildingLevel(UniqueName(), top + Math.Max(step, 1000)), OnLevelEdited);
            Levels.Insert(0, row);
            SelectedLevel = row;
            OnLevelEdited();
        }

        /// <summary>Thêm một tầng hầm dưới tầng thấp nhất (cao bằng hầm dưới cùng đang có, chưa có → 3000), tên "Hầm n".</summary>
        private void AddBasement()
        {
            List<BuildingLevel> all = Levels.Select(r => r.ToLevel()).ToList();
            List<LevelRowViewModel> basements = Levels.Where(r => ProjectRules.IsBasement(all, r.ToLevel())).OrderBy(r => r.Elevation).ToList();
            List<LevelRowViewModel> above = Levels.Where(r => !basements.Contains(r)
                && !string.Equals(r.Name.Trim(), ProjectRules.BaseName, StringComparison.OrdinalIgnoreCase)).OrderBy(r => r.Elevation).ToList();
            double bottom = basements.Count > 0 ? basements[0].Elevation : above.Count > 0 ? above[0].Elevation : 0;
            double step = basements.Count > 1 ? basements[1].Elevation - basements[0].Elevation
                : basements.Count == 1 && above.Count > 0 ? above[0].Elevation - basements[0].Elevation
                : 3000;
            int k = basements.Count + 1;
            string name = $"{ProjectRules.BasementPrefix} {k}";
            while (Levels.Any(r => string.Equals(r.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)))
            {
                name = $"{ProjectRules.BasementPrefix} {++k}";
            }

            var row = new LevelRowViewModel(new BuildingLevel(name, bottom - Math.Max(step, 2000)), OnLevelEdited);
            Levels.Add(row);
            SelectedLevel = row;
            OnLevelEdited();
        }

        private void RemoveLevel()
        {
            if (_selectedLevel is null || Levels.Count <= 1)
            {
                return;
            }

            LevelRowViewModel removed = _selectedLevel;
            bool wasWorking = ReferenceEquals(removed, _workingLevel);
            Levels.Remove(removed);
            SelectedLevel = null;
            if (wasWorking)
            {
                // Tầng đang vẽ bị xóa → tầng có cos gần nhất.
                _workingLevel = Levels.OrderBy(r => Math.Abs(r.Elevation - removed.Elevation)).First();
                MarkWorking();
                OnPropertyChanged(nameof(WorkingLevel));
            }

            OnLevelEdited();
        }

        private void ApplyQuick()
        {
            if (!GridSpacing.TryParse(_quickHeights, out List<double> heights, out string error))
            {
                QuickError = error;
                return;
            }

            var basementHeights = new List<double>();
            if (_quickBasements.Trim().Length > 0 && !GridSpacing.TryParse(_quickBasements, out basementHeights, out string basementError))
            {
                QuickError = "Tầng hầm: " + basementError;
                return;
            }

            if (heights.Any(h => h <= 0) || basementHeights.Any(h => h <= 0))
            {
                QuickError = "Chiều cao tầng / tầng hầm phải lớn hơn 0.";
                return;
            }

            QuickError = string.Empty;
            List<BuildingLevel> all = Levels.Select(r => r.ToLevel()).ToList();
            List<string> keepBasements = Levels.OrderByDescending(r => r.Elevation)
                .Where(r => ProjectRules.IsBasement(all, r.ToLevel()))
                .Select(r => r.Name)
                .ToList();
            List<string> keep = Levels.OrderBy(r => r.Elevation)
                .Where(r => !ProjectRules.IsBasement(all, r.ToLevel()))
                .Where(r => !string.Equals(r.Name.Trim(), ProjectRules.BaseName, StringComparison.OrdinalIgnoreCase))
                .Where(r => !string.Equals(r.Name.Trim(), ProjectRules.RoofName, StringComparison.OrdinalIgnoreCase))
                .Select(r => r.Name)
                .Take(heights.Count)
                .ToList();
            double? oldWorking = _workingLevel?.Elevation;
            List<BuildingLevel> generated = ProjectRules.Generate(_quickFirst, heights, _quickHasBase ? _quickBase : (double?)null, keep, basementHeights,
                keepBasements);

            Levels.Clear();
            foreach (BuildingLevel level in Enumerable.Reverse(generated))
            {
                Levels.Add(new LevelRowViewModel(level, OnLevelEdited));
            }

            _workingLevel = SetMode ? null
                : Levels.FirstOrDefault(r => oldWorking.HasValue && Math.Abs(r.Elevation - oldWorking.Value) < 0.5)
                ?? Levels.FirstOrDefault(r => Math.Abs(r.Elevation - _quickFirst) < 0.5)
                ?? Levels.Last();
            MarkWorking();
            SelectedLevel = null;
            OnPropertyChanged(nameof(WorkingLevel));
            OnLevelEdited();
        }

        private void OnLevelEdited()
        {
            if (_loading)
            {
                return;
            }

            Recompute();
        }

        private void Recompute()
        {
            LevelRowViewModel.FillComputed(Levels, BuildModel());
            Error = string.Empty;
            RefreshPreview();
            OnPropertyChanged(nameof(WorkingText));
            OnPropertyChanged(nameof(Summary));
        }

        private void RefreshPreview()
        {
            _preview = null;
            OnPropertyChanged(nameof(Preview));
        }

        private void MarkWorking()
        {
            foreach (LevelRowViewModel row in Levels)
            {
                row.IsWorking = ReferenceEquals(row, _workingLevel);
            }
        }

        private string UniqueName()
        {
            int k = Levels.Count + 1;
            string name = $"Tầng {k}";
            while (Levels.Any(r => string.Equals(r.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)))
            {
                name = $"Tầng {++k}";
            }

            return name;
        }

        private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
