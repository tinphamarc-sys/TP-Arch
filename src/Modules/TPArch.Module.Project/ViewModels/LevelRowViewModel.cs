using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một dòng bảng "Tầng &amp; cao độ". Cột tính (cos chữ, cao tầng, cao tường) do <see cref="ProjectViewModel"/> điền.</summary>
    public sealed class LevelRowViewModel : ObservableObject
    {
        private readonly Action _changed;
        private string _name;
        private double _elevation;
        private string _beamText;
        private string _storeyText = string.Empty;
        private string _wallText = string.Empty;
        private bool _isWorking;
        private string _kindText = string.Empty;

        public LevelRowViewModel(BuildingLevel level, Action changed)
        {
            if (level is null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            _changed = changed ?? throw new ArgumentNullException(nameof(changed));
            Id = string.IsNullOrEmpty(level.Id) ? Guid.NewGuid().ToString("D") : level.Id;
            _name = level.Name ?? string.Empty;
            _elevation = level.Elevation;
            _beamText = level.BeamDepth >= 0 ? level.BeamDepth.ToString("0", CultureInfo.InvariantCulture) : string.Empty;
            _scale = level.Scale;
        }

        /// <summary>Tỷ lệ riêng của tầng (B6c — đổi ở bảng nhỏ khung mặt bằng) — bảng tầng không sửa, chỉ giữ khi lưu.</summary>
        private readonly double _scale;

        public string Id { get; }

        public string Name
        {
            get => _name;
            set
            {
                if (SetProperty(ref _name, value ?? string.Empty))
                {
                    _changed();
                }
            }
        }

        /// <summary>Cos tầng (mm, so với ±0.000).</summary>
        public double Elevation
        {
            get => _elevation;
            set
            {
                if (SetProperty(ref _elevation, value))
                {
                    OnPropertyChanged(nameof(CosText));
                    OnPropertyChanged(nameof(CosInput));
                    _changed();
                }
            }
        }

        public string CosText => ProjectRules.FormatCos(_elevation);

        /// <summary>
        /// Ô Cos sửa được: hiện "+3.600"; gõ mét ("-3.000", "-3", "+3,6") hoặc mm ("-3000") đều được (<see cref="ProjectRules.TryParseCos"/>). Gõ sai → giữ cos cũ.
        /// </summary>
        public string CosInput
        {
            get => CosText;
            set
            {
                if (ProjectRules.TryParseCos(value, out double mm))
                {
                    Elevation = mm;
                }

                OnPropertyChanged();
            }
        }

        /// <summary>Loại tầng hiện ở cột "Loại": Hầm (dưới mặt đất), Nền, Mái; tầng thường để trống.</summary>
        public string KindText
        {
            get => _kindText;
            private set => SetProperty(ref _kindText, value);
        }

        /// <summary>Cao dầm riêng của tầng (mm); trống = theo "cao dầm mặc định".</summary>
        public string BeamText
        {
            get => _beamText;
            set
            {
                if (SetProperty(ref _beamText, (value ?? string.Empty).Trim()))
                {
                    _changed();
                }
            }
        }

        public string StoreyText
        {
            get => _storeyText;
            set => SetProperty(ref _storeyText, value);
        }

        public string WallText
        {
            get => _wallText;
            set => SetProperty(ref _wallText, value);
        }

        /// <summary>Tầng đang vẽ (tường mới lấy cao độ của tầng này).</summary>
        public bool IsWorking
        {
            get => _isWorking;
            set => SetProperty(ref _isWorking, value);
        }

        /// <summary>Hiện trong ô chọn "Tầng đang vẽ".</summary>
        public string Display => $"{Name}  ({CosText})";

        public BuildingLevel ToLevel() => new BuildingLevel(Name.Trim(), Elevation, ParseBeam(BeamText)) { Id = Id, Scale = _scale };

        internal static double ParseBeam(string text) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && value >= 0
                ? value
                : -1;

        internal void RefreshDisplay() => OnPropertyChanged(nameof(Display));

        /// <summary>Điền cột tính (cao tầng, cao tường) theo khung <paramref name="model"/> (đã chứa đúng các tầng của dòng).</summary>
        internal static void FillComputed(IEnumerable<LevelRowViewModel> rows, ProjectModel model)
        {
            foreach (LevelRowViewModel row in rows)
            {
                BuildingLevel? level = model.Levels.FirstOrDefault(l => l.Id == row.Id);
                if (level is null)
                {
                    continue;
                }

                double? storey = ProjectRules.StoreyHeight(model, level);
                double? wall = ProjectRules.WallHeight(model, level);
                row.StoreyText = storey.HasValue ? storey.Value.ToString("0.##", CultureInfo.InvariantCulture) : "—";
                row.WallText = wall.HasValue ? wall.Value.ToString("0.##", CultureInfo.InvariantCulture) : "—";
                row.KindText = ProjectRules.IsBasement(model.Levels, level) ? "Hầm"
                    : string.Equals(level.Name.Trim(), ProjectRules.BaseName, StringComparison.OrdinalIgnoreCase) ? "Nền"
                    : ProjectRules.Above(model, level) is null && model.Levels.Count > 1 ? "Mái" : string.Empty;
                row.RefreshDisplay();
            }
        }
    }
}
