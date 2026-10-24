using TPArch.Core.Walls;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>
    /// Một dòng của bảng "2. Trát tường" (spec wall-finish.md). Dòng Trên / Dưới không có Hết / Cao
    /// (<see cref="SupportsHeight"/> = false). "Hết" bật → ô Cao khóa và hiện chiều cao tường.
    /// </summary>
    public sealed class FinishRowViewModel : ObservableObject
    {
        private string _type;
        private double _thickness;
        private bool _fullHeight;
        private double _height;
        private double _wallHeight;

        public FinishRowViewModel(string face, bool supportsHeight, WallFinish finish)
        {
            Face = face;
            SupportsHeight = supportsHeight;
            _type = finish.Type;
            _thickness = finish.Thickness;
            _fullHeight = finish.FullHeight;
            _height = finish.Height;
        }

        /// <summary>Trái / Phải / Trên / Dưới.</summary>
        public string Face { get; }

        public bool SupportsHeight { get; }

        public string Type
        {
            get => _type;
            set => SetProperty(ref _type, value);
        }

        public double Thickness
        {
            get => _thickness;
            set => SetProperty(ref _thickness, value);
        }

        public bool FullHeight
        {
            get => _fullHeight;
            set
            {
                if (SetProperty(ref _fullHeight, value))
                {
                    OnPropertyChanged(nameof(DisplayHeight));
                    OnPropertyChanged(nameof(IsHeightEditable));
                }
            }
        }

        public bool IsHeightEditable => SupportsHeight && !FullHeight;

        /// <summary>Ô "Cao": "Hết" → chiều cao tường (chỉ xem); ngược lại chiều cao trát nhập tay.</summary>
        public double DisplayHeight
        {
            get => FullHeight ? _wallHeight : _height;
            set
            {
                if (!FullHeight)
                {
                    SetProperty(ref _height, value);
                }
            }
        }

        /// <summary>Tab gán khi chiều cao tường đổi (để ô Cao của dòng "Hết" hiện đúng).</summary>
        public double WallHeight
        {
            get => _wallHeight;
            set
            {
                if (SetProperty(ref _wallHeight, value) && FullHeight)
                {
                    OnPropertyChanged(nameof(DisplayHeight));
                }
            }
        }

        public void Load(WallFinish finish)
        {
            Type = finish.Type;
            Thickness = finish.Thickness;
            FullHeight = finish.FullHeight;
            _height = finish.Height;
            OnPropertyChanged(nameof(DisplayHeight));
        }

        public WallFinish ToFinish() =>
            SupportsHeight
                ? new WallFinish(Type, Thickness, FullHeight, _height)
                : new WallFinish(Type, Thickness, true, 0);
    }
}
