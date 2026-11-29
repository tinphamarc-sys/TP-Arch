using System;
using System.Linq;

namespace TPArch.Core.Shortcuts
{
    /// <summary>
    /// Tên hiện của từ khóa trong lời nhắc AutoCAD (người dùng 28/11: bấm mục trong menu cạnh con trỏ không chọn được). Đo trong AutoCAD 2021: bấm một mục của menu
    /// Dynamic Input → AutoCAD gửi đi PHẦN ĐẦU tên hiện (chuỗi chữ / số ASCII liền nhau ở đầu, dừng ở dấu cách, ngoặc, chữ có dấu) như thể người dùng gõ:
    /// "Cửa sổ (S)" → "C" (sai từ khóa), "(S) Cửa sổ" → "" (= Enter, chọn mục mặc định!), "S Cửa sổ" → "S" (đúng). Vì vậy tên hiện LUÔN là
    /// "&lt;chữ tắt&gt; &lt;tên&gt;" — dòng lệnh hiện "[D Cửa đi/S Cửa sổ]", chữ tắt sáng, bấm được cả ở dòng lệnh lẫn menu. Thuần — test <c>KeywordLabelsTests</c>.
    /// </summary>
    public static class KeywordLabels
    {
        /// <summary>"S" + "Cửa sổ" → "S Cửa sổ". Chữ tắt: 1–3 chữ / số ASCII, không dấu (người dùng gõ được).</summary>
        public static string Display(string letter, string label)
        {
            if (!IsLetter(letter))
            {
                throw new ArgumentException("Chữ tắt từ khóa phải là 1–3 chữ / số ASCII.", nameof(letter));
            }

            string text = (label ?? string.Empty).Trim();
            return text.Length == 0 ? letter : letter + " " + text;
        }

        /// <summary>Chuỗi AutoCAD gửi khi bấm mục có tên hiện <paramref name="display"/> trong menu cạnh con trỏ (phần chữ / số ASCII ở đầu).</summary>
        public static string ClickToken(string display)
        {
            string text = display ?? string.Empty;
            int end = 0;
            while (end < text.Length && IsAscii(text[end]))
            {
                end++;
            }

            return text.Substring(0, end);
        }

        public static bool IsLetter(string letter) =>
            !string.IsNullOrEmpty(letter) && letter.Length <= 3 && letter.All(IsAscii);

        private static bool IsAscii(char c) => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');
    }
}
