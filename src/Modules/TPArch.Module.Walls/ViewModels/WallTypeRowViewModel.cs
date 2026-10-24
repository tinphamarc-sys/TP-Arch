using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using TPArch.Core.Walls;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Một kiểu tường đang sửa trong bảng kiểu tường (giữ Id; trát 4 mặt dùng lại <see cref="FinishRowViewModel"/>).</summary>
    public sealed class WallTypeRowViewModel : ObservableObject
    {
        private string _code;
        private string _description;
        private string _materialId;
        private double _thickness;
        private bool _hatch;

        internal WallTypeRowViewModel(WallType type, int usage, double wallHeight)
        {
            Id = type.Id;
            Usage = usage;
            _code = type.Code;
            _description = type.Description;
            _materialId = type.MaterialId;
            _thickness = type.Thickness;
            _hatch = type.Hatch;
            Finishes = new ObservableCollection<FinishRowViewModel>
            {
                new FinishRowViewModel("Trái", true, type.Finishes.Left) { WallHeight = wallHeight },
                new FinishRowViewModel("Phải", true, type.Finishes.Right) { WallHeight = wallHeight },
                new FinishRowViewModel("Trên", false, type.Finishes.Top),
                new FinishRowViewModel("Dưới", false, type.Finishes.Bottom),
            };
            foreach (FinishRowViewModel row in Finishes)
            {
                row.PropertyChanged += OnFinishChanged;
            }
        }

        public string Id { get; }

        /// <summary>Số tường đang dùng kiểu này (không xóa được khi &gt; 0).</summary>
        public int Usage { get; }

        public string UsageText => Usage == 0 ? "chưa dùng" : Usage.ToString(CultureInfo.InvariantCulture) + " tường";

        public string Code
        {
            get => _code;
            set => SetProperty(ref _code, (value ?? string.Empty).Trim());
        }

        public string Description
        {
            get => _description;
            set => SetProperty(ref _description, value ?? string.Empty);
        }

        public string MaterialId
        {
            get => _materialId;
            set => SetProperty(ref _materialId, value ?? string.Empty);
        }

        public double Thickness
        {
            get => _thickness;
            set
            {
                if (SetProperty(ref _thickness, value))
                {
                    OnPropertyChanged(nameof(Summary));
                }
            }
        }

        public bool Hatch
        {
            get => _hatch;
            set => SetProperty(ref _hatch, value);
        }

        /// <summary>Trái, Phải, Trên, Dưới.</summary>
        public ObservableCollection<FinishRowViewModel> Finishes { get; }

        /// <summary>Dày lớp trát mặt trái (0 = không trát) — cho hình xem trước.</summary>
        public double LeftCoat => Coat(Finishes[0]);

        public double RightCoat => Coat(Finishes[1]);

        /// <summary>"dày 110 · tổng 140".</summary>
        public string Summary => string.Format(CultureInfo.InvariantCulture, "dày {0:0.#} · tổng {1:0.#}", Thickness, Thickness + LeftCoat + RightCoat);

        public WallType ToType() => new WallType
        {
            Id = Id,
            Code = Code,
            Description = Description.Trim(),
            MaterialId = MaterialId,
            Thickness = Thickness,
            Hatch = Hatch,
            Finishes = new WallFinishes
            {
                Left = Finishes[0].ToFinish(),
                Right = Finishes[1].ToFinish(),
                Top = Finishes[2].ToFinish(),
                Bottom = Finishes[3].ToFinish(),
            },
        };

        private static double Coat(FinishRowViewModel row) =>
            string.Equals(row.Type, FinishType.None, StringComparison.Ordinal) || row.Thickness < 0 ? 0 : row.Thickness;

        private void OnFinishChanged(object? sender, PropertyChangedEventArgs e)
        {
            OnPropertyChanged(nameof(LeftCoat));
            OnPropertyChanged(nameof(RightCoat));
            OnPropertyChanged(nameof(Summary));
        }
    }
}
