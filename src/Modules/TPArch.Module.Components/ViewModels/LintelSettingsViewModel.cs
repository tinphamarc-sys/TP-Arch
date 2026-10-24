using System.Collections.Generic;
using TPArch.Core.Components;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Components.ViewModels
{
    /// <summary>Bảng "Lanh tô" (R3d): bật / tắt, cao tiết diện, gối mỗi bên, mác bê tông, rộng lỗ tối thiểu.</summary>
    public sealed class LintelSettingsViewModel : ObservableObject
    {
        private bool _enabled;
        private double _height;
        private double _bearing;
        private string _concrete;
        private double _minWidth;
        private string _error = string.Empty;

        internal LintelSettingsViewModel(LintelSettings settings)
        {
            _enabled = settings.Enabled;
            _height = settings.Height;
            _bearing = settings.Bearing;
            _concrete = settings.Concrete;
            _minWidth = settings.MinOpeningWidth;
        }

        public bool Enabled
        {
            get => _enabled;
            set => SetProperty(ref _enabled, value);
        }

        public double Height
        {
            get => _height;
            set => SetProperty(ref _height, value);
        }

        public double Bearing
        {
            get => _bearing;
            set => SetProperty(ref _bearing, value);
        }

        public string Concrete
        {
            get => _concrete;
            set => SetProperty(ref _concrete, (value ?? string.Empty).Trim());
        }

        public double MinOpeningWidth
        {
            get => _minWidth;
            set => SetProperty(ref _minWidth, value);
        }

        public IReadOnlyList<double> HeightOptions { get; } = new[] { 100.0, 150, 200, 220, 300 };

        public IReadOnlyList<double> BearingOptions { get; } = new[] { 150.0, 200, 250, 300 };

        public IReadOnlyList<string> Concretes { get; } = new[] { "B15", "B20", "B22.5", "B25" };

        public string Error
        {
            get => _error;
            private set => SetProperty(ref _error, value);
        }

        public LintelSettings? TryBuild()
        {
            var settings = new LintelSettings
            {
                Enabled = _enabled,
                Height = _height,
                Bearing = _bearing,
                Concrete = _concrete.Length == 0 ? "B20" : _concrete,
                MinOpeningWidth = _minWidth,
            };
            IReadOnlyList<string> errors = LintelRules.Validate(settings);
            Error = string.Join(" ", errors);
            return errors.Count == 0 ? settings : null;
        }
    }
}
