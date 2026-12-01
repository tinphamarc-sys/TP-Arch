using TPArch.Core.Walls;
using TPArch.UI.State;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Thông số đặt tường khi VẼ (R2b — mini panel): Vẽ từ, lệch tim, cao — nhớ trên máy (<see cref="ToolState"/>, nguyên tắc giao diện 22).
    /// Kiểu tường ở <see cref="WallTypeStore.CurrentId"/>. Không dùng AutoCAD API.
    /// </summary>
    public sealed class WallDrawState
    {
        private const string JustificationKey = "walls.draw.justification";
        private const string AxisOffsetKey = "walls.draw.axisOffset";
        private const string ManualHeightKey = "walls.draw.manualHeight";
        private const string HeightValueKey = "walls.draw.heightValue";
        private const string StartCoatKey = "walls.draw.startCoat";
        private const string EndCoatKey = "walls.draw.endCoat";

        private string _justification = Normalize(ToolState.GetString(JustificationKey, WallJustification.Left));
        private double _axisOffset = ToolState.GetNumber(AxisOffsetKey, 0);
        private bool _manualHeight = ToolState.GetFlag(ManualHeightKey, false);
        private double _manualHeightValue = ToolState.GetNumber(HeightValueKey, 3200);
        private bool _startCoat = ToolState.GetFlag(StartCoatKey, true);
        private bool _endCoat = ToolState.GetFlag(EndCoatKey, true);

        public string Justification
        {
            get => _justification;
            set
            {
                _justification = Normalize(value);
                ToolState.SetString(JustificationKey, _justification);
            }
        }

        /// <summary>Lệch tim (mm, dương = sang trái đường vẽ).</summary>
        public double AxisOffset
        {
            get => _axisOffset;
            set
            {
                _axisOffset = value;
                ToolState.SetNumber(AxisOffsetKey, value);
            }
        }

        public bool ManualHeight
        {
            get => _manualHeight;
            set
            {
                _manualHeight = value;
                ToolState.SetFlag(ManualHeightKey, value);
            }
        }

        public double ManualHeightValue
        {
            get => _manualHeightValue;
            set
            {
                _manualHeightValue = value;
                ToolState.SetNumber(HeightValueKey, value);
            }
        }

        /// <summary>
        /// Vữa bọc đầu tường ở điểm ĐẦU / CUỐI đường vẽ của tường sắp vẽ — nhớ trên máy (người dùng 01/12: "tắt vữa đầu tường thì vẽ tường khác vẫn tắt"). Đổi trên mini
        /// panel lúc vẽ hoặc lúc sửa một tường (bước trước) đều ghi vào đây.
        /// </summary>
        public bool StartCoat
        {
            get => _startCoat;
            set
            {
                _startCoat = value;
                ToolState.SetFlag(StartCoatKey, value);
            }
        }

        public bool EndCoat
        {
            get => _endCoat;
            set
            {
                _endCoat = value;
                ToolState.SetFlag(EndCoatKey, value);
            }
        }

        /// <summary>Đưa lựa chọn vữa đầu vào tường vừa tạo (tường kín không có đầu).</summary>
        public void ApplyEnds(Wall wall)
        {
            if (wall is null || wall.Closed)
            {
                return;
            }

            wall.NoStartCoat = !StartCoat;
            wall.NoEndCoat = !EndCoat;
        }

        /// <summary>Sửa vữa đầu của một tường trên mini panel (đầu thấp / cao theo màn hình) → nhớ theo đầu / cuối đường vẽ của tường đó cho lần vẽ sau.</summary>
        public void RememberEnds(Wall wall, bool? low, bool? high)
        {
            if (wall is null || wall.Closed)
            {
                return;
            }

            bool startIsLow = WallEnds.StartIsLow(wall);
            if (low.HasValue)
            {
                if (startIsLow)
                {
                    StartCoat = low.Value;
                }
                else
                {
                    EndCoat = low.Value;
                }
            }

            if (high.HasValue)
            {
                if (startIsLow)
                {
                    EndCoat = high.Value;
                }
                else
                {
                    StartCoat = high.Value;
                }
            }
        }

        private static string Normalize(string? value) =>
            value == WallJustification.Center || value == WallJustification.Right ? value! : WallJustification.Left;

        /// <summary>Phím F (đổi đường vẽ, 29/10 — trước là Tab): Trái → Tim → Phải → Trái.</summary>
        public void CycleJustification() => Justification = Justification == WallJustification.Left
            ? WallJustification.Center
            : Justification == WallJustification.Center ? WallJustification.Right : WallJustification.Left;

        /// <summary>Nút lật trên mini panel: lật phía thân tường so với đường vẽ (trái ↔ phải, lệch đổi dấu).</summary>
        public void Flip()
        {
            Justification = WallQuickPatch.Mirror(Justification);
            AxisOffset = -AxisOffset;
        }

        /// <summary>Đưa Vẽ từ / lệch / cao vào bộ thông số vẽ.</summary>
        public void ApplyTo(WallTemplate template)
        {
            template.Justification = Justification;
            template.AxisOffset = AxisOffset;
            template.ManualHeight = ManualHeight;
            template.ManualHeightValue = ManualHeightValue;
        }
    }
}
