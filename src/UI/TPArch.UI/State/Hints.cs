using System;

namespace TPArch.UI.State
{
    /// <summary>
    /// Gợi ý lần đầu đã tắt (Quy chuẩn UI v2 — F1, quy tắc 22): khóa <c>hints.&lt;id&gt;.dismissed</c> trong state.json. Control <c>HintBar</c> và
    /// ViewModel (Trợ giúp › Hiện lại gợi ý) dùng chung, không ViewModel nào gọi thẳng control.
    /// </summary>
    public static class Hints
    {
        public const string KeyPrefix = "hints.";

        /// <summary>Có người bấm "Hiện lại gợi ý" → gợi ý đang mở hiện lại.</summary>
        public static event EventHandler? Reset;

        public static string KeyFor(string hintId) => KeyPrefix + hintId + ".dismissed";

        public static bool IsDismissed(string hintId) => string.IsNullOrEmpty(hintId) || ToolState.GetFlag(KeyFor(hintId), false);

        public static void Dismiss(string hintId)
        {
            if (!string.IsNullOrEmpty(hintId))
            {
                ToolState.SetFlag(KeyFor(hintId), true);
            }
        }

        /// <summary>Hiện lại mọi gợi ý đã tắt.</summary>
        public static void ResetAll()
        {
            ToolState.RemoveWhere(KeyPrefix);
            Reset?.Invoke(null, EventArgs.Empty);
        }
    }
}
