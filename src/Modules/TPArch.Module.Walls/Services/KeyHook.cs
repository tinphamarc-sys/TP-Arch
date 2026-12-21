using System;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Shortcuts;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Phím một chạm của lệnh tường / cửa / hốc (spec docs/specs/ui/shortcuts.md). Lõi chặn phím (bảng Phím tắt, không chặn Space / Enter / Esc, không chặn khi đang gõ dở hay
    /// đang ở ô của mini panel) nằm ở <see cref="OneTouchKeys"/> của lớp CAD — dùng chung với chỉ trần (21/12). Luôn dùng trong <c>using</c>.
    /// </summary>
    internal sealed class KeyHook : IDisposable
    {
        private const int VkLeft = 0x25;
        private const int VkUp = 0x26;
        private const int VkRight = 0x27;
        private const int VkDown = 0x28;

        private readonly OneTouchKeys _keys = new OneTouchKeys();

        private KeyHook()
        {
        }

        /// <summary>
        /// Vẽ tường: đổi đường vẽ mép trái → tim → mép phải (mặc định F), gõ số trên dim tạm tới tường bên cạnh / dài (mặc định Tab). Góp ý 29/10: Tab và F cũ
        /// (đường vẽ / lật phía) làm cùng một việc → gộp vào F, Tab dành cho dim tạm như đặt cửa.
        /// </summary>
        public static KeyHook ForWall(Action cycle, Action dim)
        {
            var hook = new KeyHook();
            hook._keys.Bind(ToolActions.Cycle, cycle).Bind(ToolActions.Distance, dim);
            return hook;
        }

        /// <summary>
        /// Đặt / sửa cửa: lật bản lề (F, ← →), vào / ra (V, ↑ ↓), hút giữa (G), gõ khoảng cách trên dim (Tab), thông số riêng (T).
        /// Khoảng cách / thông số cần thoát lượt rê → gửi từ khóa vào dòng lệnh (jig nhận như người dùng gõ).
        /// </summary>
        public static KeyHook ForDoor(OpeningPlacementJig jig)
        {
            var hook = new KeyHook();
            hook._keys.BindKey(VkLeft, jig.FlipHinge).BindKey(VkRight, jig.FlipHinge);
            hook._keys.BindKey(VkUp, jig.FlipSwing).BindKey(VkDown, jig.FlipSwing);
            hook._keys.Bind(ToolActions.Flip, jig.FlipHinge);
            hook._keys.Bind(ToolActions.Swing, jig.FlipSwing);
            hook._keys.Bind(ToolActions.Center, () =>
            {
                jig.CenterSnap = !jig.CenterSnap;
                jig.Invalidate();
            });
            hook._keys.Bind(ToolActions.Distance, () => SendKeyword(OpeningPlacementJig.KeyDistance));
            hook._keys.Bind(ToolActions.Params, () => SendKeyword(OpeningPlacementJig.KeyParams));
            return hook;
        }

        /// <summary>Đặt hốc tường: lật mặt khoét (F), gõ khoảng hở trên dim tạm (Tab) — như đặt cửa.</summary>
        public static KeyHook ForNiche(Action flip)
        {
            var hook = new KeyHook();
            hook._keys.Bind(ToolActions.Flip, flip);
            hook._keys.Bind(ToolActions.Distance, () => SendKeyword(NicheJig.KeyDistance));
            return hook;
        }

        /// <summary>Chữ nhắc phím hiện tại, vd. "F lật · V vào / ra" — theo bảng Phím tắt.</summary>
        public static string Hint(params (string Action, string Text)[] items) => OneTouchKeys.Hint(items);

        public void Dispose() => _keys.Dispose();

        /// <summary>Gửi từ khóa vào dòng lệnh (lượt hỏi điểm / jig đang chờ nhận như người dùng gõ).</summary>
        internal static void SendKeyword(string keyword) => OneTouchKeys.SendKeyword(keyword);
    }
}
