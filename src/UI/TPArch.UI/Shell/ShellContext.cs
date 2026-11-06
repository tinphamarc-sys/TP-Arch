using System;
using System.Collections.Generic;

namespace TPArch.UI.Shell
{
    /// <summary>
    /// Dòng ngữ cảnh dưới tên tab (Quy chuẩn UI v2 — E2): "Đang vẽ · T220 · Tim", "4 tường". Khi có, dòng này THAY dòng mô tả của tab (không đẩy nội dung).
    /// Nguồn chính: tiêu đề mini panel đang hiện (QuickPanelWindow tự báo) — module không phải làm gì thêm. Nhiều nguồn cùng lúc → nguồn báo sau cùng thắng.
    /// </summary>
    public static class ShellContext
    {
        private static readonly List<KeyValuePair<object, string>> Entries = new List<KeyValuePair<object, string>>();

        public static event EventHandler? Changed;

        /// <summary>Chữ đang hiện; rỗng = hiện mô tả tab.</summary>
        public static string Text => Entries.Count == 0 ? string.Empty : Entries[Entries.Count - 1].Value;

        public static void Set(object owner, string? text)
        {
            if (owner is null)
            {
                return;
            }

            string before = Text;
            Entries.RemoveAll(e => ReferenceEquals(e.Key, owner));
            if (!string.IsNullOrWhiteSpace(text))
            {
                Entries.Add(new KeyValuePair<object, string>(owner, text!.Trim()));
            }

            if (!string.Equals(before, Text, StringComparison.Ordinal))
            {
                Changed?.Invoke(null, EventArgs.Empty);
            }
        }

        public static void Clear(object owner) => Set(owner, null);
    }
}
