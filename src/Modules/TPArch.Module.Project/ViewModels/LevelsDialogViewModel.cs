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
        private string _quickError = string.Empty;
        private string _error = string.Empty;
        private ImageSource? _preview;

        public LevelsDialogViewModel(ProjectModel source)
        {
            _source = (source ?? throw new ArgumentNullException(nameof(source))).Clone();
            _defaultBeamDepth = _source.DefaultBeamDepth;

            _loading = true;
            foreach (BuildingLevel level in ProjectRules.Sorted(_source.Levels).AsEnumerable().Reverse())
            {
                Levels.Add(new LevelRowViewModel(level, OnLevelEdited));
            }

            _workingLevel = Levels.FirstOrDefault(r => r.Id == _source.CurrentLevelId) ?? Levels.LastOrDefault();
            MarkWorking();
            List<LevelRowViewModel> ascending = Levels.Reverse().ToList();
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
            }

            _loading = false;
            AddLevelCommand = new RelayCommand(AddLevel);
            RemoveLevelCommand = new RelayCommand(RemoveLevel, () => SelectedLevel != null && Levels.Count > 1);
            ApplyQuickCommand = new RelayCommand(ApplyQuick);
            Recompute();
        }

        public ObservableCollection<LevelRowViewModel> Levels { get; } = new ObservableCollection<LevelRowViewModel>();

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

                return $"{sorted.Count} tầng, từ {ProjectRules.FormatCos(sorted[0].Elevation)} đến {ProjectRules.FormatCos(sorted[sorted.Count - 1].Elevation)}"
                    + $" — tổng cao {N(sorted[sorted.Count - 1].Elevation - sorted[0].Elevation)}";
            }
        }

        public ImageSource Preview => _preview ??=
            Views.ElevationPreview.Render(Levels.Select(r => r.ToLevel()).ToList(), _selectedLevel?.Id, _workingLevel?.Id);

        public ICommand AddLevelCommand { get; }

        public ICommand RemoveLevelCommand { get; }

        public ICommand ApplyQuickCommand { get; }

        /// <summary>Khung với tầng / dầm / tầng đang vẽ mới; null + <see cref="Error"/> nếu chưa hợp lệ.</summary>
        public ProjectModel? TryBuild()
        {
            ProjectModel model = BuildModel();
            IReadOnlyList<string> errors = ProjectRules.Validate(model);
            Error = errors.Count == 0 ? string.Empty : "Chưa lưu được:\n• " + string.Join("\n• ", errors);
            return errors.Count == 0 ? model : null;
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

            if (heights.Any(h => h <= 0))
            {
                QuickError = "Chiều cao tầng phải lớn hơn 0.";
                return;
            }

            QuickError = string.Empty;
            List<string> keep = Levels.OrderBy(r => r.Elevation)
                .Where(r => !string.Equals(r.Name.Trim(), ProjectRules.BaseName, StringComparison.OrdinalIgnoreCase))
                .Where(r => !string.Equals(r.Name.Trim(), ProjectRules.RoofName, StringComparison.OrdinalIgnoreCase))
                .Select(r => r.Name)
                .Take(heights.Count)
                .ToList();
            double? oldWorking = _workingLevel?.Elevation;
            List<BuildingLevel> generated = ProjectRules.Generate(_quickFirst, heights, _quickHasBase ? _quickBase : (double?)null, keep);

            Levels.Clear();
            foreach (BuildingLevel level in Enumerable.Reverse(generated))
            {
                Levels.Add(new LevelRowViewModel(level, OnLevelEdited));
            }

            _workingLevel = Levels.FirstOrDefault(r => oldWorking.HasValue && Math.Abs(r.Elevation - oldWorking.Value) < 0.5)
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
