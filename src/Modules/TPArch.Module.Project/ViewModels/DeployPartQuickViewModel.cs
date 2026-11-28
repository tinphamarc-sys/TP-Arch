using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Số đang có của cấu kiện được bấm (đọc lúc rảnh, chỉ đọc) — nạp vào mini panel Cấu kiện.</summary>
    public sealed class DeployPartInfo
    {
        public string Kind { get; set; } = string.Empty;

        public string RoomId { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public double SlabThickness { get; set; }

        public double CeilingHeight { get; set; }

        public string CeilingType { get; set; } = DeployParts.CeilingGypsum;

        public double CeilingThickness { get; set; }

        public bool HideHangers { get; set; }

        public double SkirtingHeight { get; set; }

        public double CorniceHeight { get; set; }

        public bool HideSkirting { get; set; }

        public bool HideCornice { get; set; }

        /// <summary>Bấm trên mặt bằng: mắt len / phào = nét polyline sửa được (mặc định ẩn).</summary>
        public bool OnPlan { get; set; }

        public List<(string Name, double Thickness)> FloorLayers { get; } = new List<(string Name, double Thickness)>();

        public List<DeployChoice> WallTypes { get; } = new List<DeployChoice>();

        public string WallTypeId { get; set; } = string.Empty;
    }

    /// <summary>Một lớp sàn trên mini panel (tên + dày).</summary>
    public sealed class DeployPartLayerRow : ObservableObject
    {
        private string _name;
        private string _thickness;

        public DeployPartLayerRow(string name, double thickness)
        {
            _name = name ?? string.Empty;
            _thickness = thickness.ToString("0.#", CultureInfo.InvariantCulture);
        }

        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value ?? string.Empty);
        }

        public string Thickness
        {
            get => _thickness;
            set => SetProperty(ref _thickness, value ?? string.Empty);
        }
    }

    /// <summary>
    /// Mini panel CẤU KIỆN trên mặt cắt triển khai (spec deploy-components C1c — người dùng 28/11 "mỗi cấu kiện có minitab để điều chỉnh nâng cao"): Sàn (dày) · Trần (cao, kiểu
    /// thạch cao / không trần, dày tấm, ẩn / hiện ty treo) · Lớp sàn (tên + dày, thêm / xóa) · Tường nền đối tác (kiểu tường). Đổi ô = áp ngay (lệnh). Không gọi AutoCAD.
    /// </summary>
    public sealed class DeployPartQuickViewModel : ObservableObject
    {
        private bool _loading;
        private string _kind = DeployParts.Slab;
        private string _slab = string.Empty;
        private string _ceilingHeight = string.Empty;
        private string _ceilingThickness = string.Empty;
        private string _ceilingType = DeployParts.CeilingGypsum;
        private bool _hideHangers;
        private bool _hideSkirting;
        private bool _hideCornice;
        private string _skirting = string.Empty;
        private string _cornice = string.Empty;
        private bool _onPlan;
        private DeployChoice? _wallType;
        private string _good = string.Empty;

        public DeployPartQuickViewModel()
        {
            ToggleHangersCommand = new RelayCommand(() =>
            {
                _hideHangers = !_hideHangers;
                RaiseAll();
                Raise(new DeployPartPatch { HideHangers = _hideHangers });
            });
            ToggleSkirtingCommand = new RelayCommand(() =>
            {
                _hideSkirting = !_hideSkirting;
                RaiseAll();
                Raise(new DeployPartPatch { HideSkirting = _hideSkirting });
            });
            ToggleCorniceCommand = new RelayCommand(() =>
            {
                _hideCornice = !_hideCornice;
                RaiseAll();
                Raise(new DeployPartPatch { HideCornice = _hideCornice });
            });
            ResetRunsCommand = new RelayCommand(() => Raise(new DeployPartPatch { ResetRuns = true }));
            AddLayerCommand = new RelayCommand(() =>
            {
                // Lớp mới chèn TRÊN lớp dưới cùng (vữa lót) — vữa lót bù dày, mặt sàn kết cấu đứng yên (người dùng 28/11).
                var row = new DeployPartLayerRow("Lớp " + (Layers.Count + 1), 10);
                Layers.Insert(Math.Max(0, Layers.Count - 1), row);
                CommitLayers();
            });
            DeleteLayerCommand = new RelayCommand(parameter =>
            {
                if (parameter is DeployPartLayerRow row && Layers.Remove(row))
                {
                    CommitLayers();
                }
            });
        }

        public event EventHandler<DeployPartPatch>? Changed;

        public ICommand ToggleHangersCommand { get; }

        public ICommand ToggleSkirtingCommand { get; }

        public ICommand ToggleCorniceCommand { get; }

        public ICommand AddLayerCommand { get; }

        /// <summary>Len / phào về chạy đủ quanh phòng (bỏ đoạn đã cắt trên mặt bằng).</summary>
        public ICommand ResetRunsCommand { get; }

        public ICommand DeleteLayerCommand { get; }

        public ObservableCollection<DeployPartLayerRow> Layers { get; } = new ObservableCollection<DeployPartLayerRow>();

        public ObservableCollection<DeployChoice> WallTypes { get; } = new ObservableCollection<DeployChoice>();

        public bool IsSlab => _kind == DeployParts.Slab;

        public bool IsCeiling => _kind == DeployParts.Ceiling;

        public bool IsFloor => _kind == DeployParts.Floor;

        public bool IsWall => _kind == DeployParts.PartnerWall;

        public bool IsWallFinish => _kind == DeployParts.WallFinish;

        public string Skirting
        {
            get => _skirting;
            set => Number(ref _skirting, value, nameof(Skirting), v => v >= 0, "Cao len là số ≥ 0 (mm)", v => new DeployPartPatch { SkirtingHeight = v });
        }

        public string Cornice
        {
            get => _cornice;
            set => Number(ref _cornice, value, nameof(Cornice), v => v >= 0, "Cao phào là số ≥ 0 (mm)", v => new DeployPartPatch { CorniceHeight = v });
        }

        public bool ShowSkirting => !_hideSkirting;

        public bool ShowCornice => !_hideCornice;

        public string SkirtingTip => _onPlan ? (_hideSkirting ? "Hiện nét len để sửa" : "Ẩn nét len") : _hideSkirting ? "Hiện len" : "Ẩn len";

        public string CorniceTip => _onPlan ? (_hideCornice ? "Hiện nét phào để sửa" : "Ẩn nét phào") : _hideCornice ? "Hiện phào" : "Ẩn phào";

        public bool HasLayers => Layers.Count > 0;

        public bool NoLayers => Layers.Count == 0;

        public string Slab
        {
            get => _slab;
            set => Number(ref _slab, value, nameof(Slab), v => v > 0, "Dày sàn là số > 0 (mm)", v => new DeployPartPatch { SlabThickness = v });
        }

        public string CeilingHeight
        {
            get => _ceilingHeight;
            set => Number(ref _ceilingHeight, value, nameof(CeilingHeight), v => v > 0, "Cao trần là số > 0 (mm)", v => new DeployPartPatch { CeilingHeight = v });
        }

        public string CeilingThickness
        {
            get => _ceilingThickness;
            set => Number(ref _ceilingThickness, value, nameof(CeilingThickness), v => v > 0, "Dày tấm là số > 0 (mm)", v => new DeployPartPatch { CeilingThickness = v });
        }

        public bool IsGypsum
        {
            get => _ceilingType == DeployParts.CeilingGypsum;
            set => SetCeilingType(value, DeployParts.CeilingGypsum);
        }

        public bool IsNoCeiling
        {
            get => _ceilingType == DeployParts.CeilingNone;
            set => SetCeilingType(value, DeployParts.CeilingNone);
        }

        public bool ShowHangers => !_hideHangers;

        public string HangersTip => _hideHangers ? "Hiện ty treo" : "Ẩn ty treo";

        public string HangersState => _hideHangers ? "Ẩn" : "Hiện";

        public DeployChoice? WallType
        {
            get => _wallType;
            set
            {
                if (!SetProperty(ref _wallType, value) || _loading || value is null)
                {
                    return;
                }

                Raise(new DeployPartPatch { WallTypeId = value.Id });
            }
        }

        /// <summary>Ô lớp sàn vừa sửa (Enter / rời ô) → gửi cả danh sách.</summary>
        public void CommitLayers()
        {
            OnPropertyChanged(nameof(HasLayers));
            OnPropertyChanged(nameof(NoLayers));
            if (_loading)
            {
                return;
            }

            var layers = new List<(string Name, double Thickness)>();
            foreach (DeployPartLayerRow row in Layers)
            {
                if (!TryParse(row.Thickness, out double t) || t <= 0)
                {
                    TPArch.UI.Feedback.Toasts.Warning("Dày lớp là số > 0 (mm)", "deploy.part");
                    return;
                }

                layers.Add((row.Name, t));
            }

            Raise(new DeployPartPatch { FloorLayers = layers });
        }

        internal void Load(DeployPartInfo info)
        {
            _loading = true;
            try
            {
                _kind = info.Kind;
                _ceilingType = info.CeilingType;
                _hideHangers = info.HideHangers;
                _hideSkirting = info.HideSkirting;
                _hideCornice = info.HideCornice;
                _onPlan = info.OnPlan;
                Skirting = Format(info.SkirtingHeight);
                Cornice = Format(info.CorniceHeight);
                Slab = Format(info.SlabThickness);
                CeilingHeight = Format(info.CeilingHeight);
                CeilingThickness = Format(info.CeilingThickness);
                Layers.Clear();
                foreach ((string name, double thickness) in info.FloorLayers)
                {
                    Layers.Add(new DeployPartLayerRow(name, thickness));
                }

                WallTypes.Clear();
                foreach (DeployChoice choice in info.WallTypes)
                {
                    WallTypes.Add(choice);
                }

                _wallType = WallTypes.FirstOrDefault(t => t.Id == info.WallTypeId) ?? WallTypes.FirstOrDefault();
                OnPropertyChanged(nameof(WallType));
                RaiseAll();
            }
            finally
            {
                _loading = false;
            }
        }

        private void Number(ref string field, string value, string property, Func<double, bool> valid, string error, Func<double, DeployPartPatch> patch)
        {
            string old = field;
            if (!SetProperty(ref field, value ?? string.Empty, property) || _loading)
            {
                return;
            }

            if (TryParse(field, out double v) && valid(v))
            {
                Raise(patch(v));
                return;
            }

            TPArch.UI.Feedback.Toasts.Warning(error, "deploy.part");
            field = old;
            OnPropertyChanged(property);
        }

        private void SetCeilingType(bool on, string type)
        {
            if (!on || _ceilingType == type)
            {
                return;
            }

            _ceilingType = type;
            RaiseAll();
            Raise(new DeployPartPatch { CeilingType = type });
        }

        private void RaiseAll()
        {
            foreach (string property in new[]
            {
                nameof(IsSlab), nameof(IsCeiling), nameof(IsFloor), nameof(IsWall), nameof(IsGypsum), nameof(IsNoCeiling), nameof(ShowHangers), nameof(HangersTip),
                nameof(HangersState), nameof(HasLayers), nameof(NoLayers), nameof(IsWallFinish), nameof(ShowSkirting), nameof(ShowCornice), nameof(SkirtingTip), nameof(CorniceTip),
            })
            {
                OnPropertyChanged(property);
            }
        }

        private void Raise(DeployPartPatch patch)
        {
            if (!_loading)
            {
                patch.Kind = _kind;
                Changed?.Invoke(this, patch);
            }
        }

        private static string Format(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

        private static bool TryParse(string text, out double value) =>
            double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
