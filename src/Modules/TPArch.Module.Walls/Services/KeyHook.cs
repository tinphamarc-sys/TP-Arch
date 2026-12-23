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
        /// Đặt / sửa cửa: lật bản lề (F), vào / ra (V), hút giữa (G), gõ số trên dim (Tab), thông số riêng (T), hai mép ô cửa (W), xoay cửa đứng riêng (R), mã gần đây (1–5).
        /// Bỏ mũi tên (22/12, spec door-free-place câu 7 — hai phím một việc; mũi tên trả lại AutoCAD).
        /// Khoảng cách / thông số / hai mép cần thoát lượt rê → gửi từ khóa vào dòng lệnh (jig nhận như người dùng gõ).
        /// </summary>
        /// <param name="pickRecent">Phím 1–5: chọn mã thứ i (0…4) của hàng ô "gần đây"; null = không gán (vd. khi sửa cửa).</param>
        public static KeyHook ForDoor(OpeningPlacementJig jig, Action<int>? pickRecent = null)
        {
            var hook = new KeyHook();
            hook._keys.Bind(ToolActions.Flip, jig.FlipHinge);
            hook._keys.Bind(ToolActions.Swing, jig.FlipSwing);
            hook._keys.Bind(ToolActions.Center, jig.ToggleCenter);
            hook._keys.Bind(ToolActions.Distance, () => SendKeyword(OpeningPlacementJig.KeyDistance));
            hook._keys.Bind(ToolActions.Params, () => SendKeyword(OpeningPlacementJig.KeyParams));
            if (!jig.EditMode)
            {
                hook._keys.Bind(ToolActions.Edges, () => SendKeyword(OpeningPlacementJig.KeyEdges));
                hook._keys.Bind(ToolActions.Rotate, jig.RotateStanding);
            }

            if (pickRecent != null)
            {
                for (int i = 0; i < ToolActions.Codes.Count; i++)
                {
                    int index = i;
                    hook._keys.Bind(ToolActions.Codes[i], () => pickRecent(index));
                }
            }

            return hook;
        }

        /// <summary>Tạm thả mọi phím (đang hỏi điểm phụ — người dùng gõ số / toạ độ được).</summary>
        public bool Paused
        {
            get => _keys.Paused;
            set => _keys.Paused = value;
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
