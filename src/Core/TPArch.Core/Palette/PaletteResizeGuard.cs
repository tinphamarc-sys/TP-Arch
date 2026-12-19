using System;

namespace TPArch.Core.Palette
{
    /// <summary>
    /// Phân biệt NGƯỜI DÙNG kéo cỡ palette với AUTOCAD tự đổi cỡ (người dùng 19/12: vào Block Editor / REFEDIT → AutoCAD xếp palette Block Authoring chung cột, palette TP-Arch
    /// bị đẩy xuống + nới rộng; thoát ra vẫn to — "tool luôn giữ đúng kích thước và vị trí mà người dùng đã chỉnh trước đó").
    /// Đổi cỡ của AutoCAD: không ghi ui.json và đặt lại cỡ người dùng; của người dùng: ghi như cũ.
    /// Người dùng kéo = đang giữ chuột. Không giữ chuột mà đang có lệnh, hoặc ngay sau khi AutoCAD đổi bố cục (BLOCKEDITOR, REFEDITNAME, WSCURRENT…) → AutoCAD.
    /// Thời gian tính bằng mili giây (đồng hồ bất kỳ, chỉ cần tăng dần).
    /// </summary>
    public sealed class PaletteResizeGuard
    {
        /// <summary>Khoảng sau khi AutoCAD đổi bố cục mà mọi đổi cỡ (không giữ chuột) coi là của AutoCAD.</summary>
        public const long LayoutWindowMs = 2500;

        /// <summary>Khoảng sau mỗi lần tool tự đặt lại cỡ (dock lại sinh thêm sự kiện đổi cỡ đến trễ).</summary>
        public const long RestoreWindowMs = 1000;

        /// <summary>Số lần đặt lại tối đa trong một đợt — AutoCAD không chịu cỡ cũ thì thôi, không giằng co.</summary>
        public const int MaxRestores = 3;

        private long _guardUntil = long.MinValue;
        private int _restores;
        private bool _burstAuto;
        private bool _pending;

        /// <summary>AutoCAD sắp / vừa đổi bố cục palette (vào / ra Block Editor, REFEDIT, đổi workspace): mở đợt mới.</summary>
        public void LayoutChanged(long nowMs)
        {
            _guardUntil = Math.Max(_guardUntil, nowMs + LayoutWindowMs);
            _restores = 0;
            if (_pending)
            {
                // Đổi cỡ vừa rồi (chưa ghi) đi cùng lần đổi bố cục này — AutoCAD có thể đổi cỡ TRƯỚC khi đổi biến.
                _burstAuto = true;
            }
        }

        /// <summary>
        /// Một sự kiện đổi cỡ: true = người dùng kéo (sẽ ghi), false = AutoCAD tự đổi (đặt lại cỡ người dùng).
        /// Một sự kiện AutoCAD trong đợt đang chờ ghi → cả đợt không ghi (<see cref="TakeSave"/>).
        /// </summary>
        public bool OnResize(long nowMs, bool mouseDown, bool commandActive)
        {
            _pending = true;
            if (mouseDown)
            {
                return true;
            }

            if (commandActive || nowMs < _guardUntil)
            {
                _burstAuto = true;
                return false;
            }

            return true;
        }

        /// <summary>Hết đợt (đã thả tay ~400 ms): có ghi cỡ không. Gọi xong đợt mới bắt đầu sạch.</summary>
        public bool TakeSave()
        {
            bool save = _pending && !_burstAuto;
            _burstAuto = false;
            _pending = false;
            return save;
        }

        /// <summary>Được tự đặt lại cỡ lần nữa không (tối đa <see cref="MaxRestores"/> mỗi đợt); được → giữ cửa sổ bỏ qua thêm <see cref="RestoreWindowMs"/>.</summary>
        public bool TryRestore(long nowMs)
        {
            if (_restores >= MaxRestores)
            {
                return false;
            }

            _restores++;
            _guardUntil = Math.Max(_guardUntil, nowMs + RestoreWindowMs);
            return true;
        }

        /// <summary>Người dùng tự kéo cỡ xong (đã ghi): đếm số lần đặt lại từ đầu.</summary>
        public void UserResized() => _restores = 0;

        /// <summary>Biến hệ thống làm AutoCAD xếp lại palette.</summary>
        public static bool IsLayoutVariable(string? name) =>
            name != null
            && (string.Equals(name, "BLOCKEDITOR", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "REFEDITNAME", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "WSCURRENT", StringComparison.OrdinalIgnoreCase));
    }
}
