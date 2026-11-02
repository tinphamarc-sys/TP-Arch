using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TPArch.Core.Hatching
{
    /// <summary>Một mẫu hatch tách ra từ thư viện .pat: tên mẫu + nội dung file &lt;tên&gt;.pat (dòng tiêu đề + dòng định nghĩa, giữ nguyên chữ).</summary>
    public sealed class PatEntry
    {
        public PatEntry(string name, string fileName, string content)
        {
            Name = name;
            FileName = fileName;
            Content = content;
        }

        public string Name { get; }

        /// <summary>"&lt;tên&gt;.pat" — AutoCAD chỉ dùng được mẫu tự thêm khi file mang đúng tên mẫu.</summary>
        public string FileName { get; }

        public string Content { get; }
    }

    /// <summary>
    /// File .pat của người dùng (02/11 — ảnh lỗi tên mẫu thành ô vuông): đọc đúng mã chữ (UTF-8 có / không BOM, hoặc mã chữ Windows của máy như AutoCAD) và tách
    /// thư viện nhiều mẫu thành từng file &lt;tên&gt;.pat (AutoCAD chỉ nhận mẫu tự thêm khi tên file = tên mẫu, trừ acad.pat / acadiso.pat). Thuần — test
    /// <c>PatLibraryTests</c>.
    /// </summary>
    public static class PatLibrary
    {
        private static readonly char[] BadFileChars = Path.GetInvalidFileNameChars().Concat(new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' }).Distinct().ToArray();

        /// <summary>
        /// Byte của file .pat → chữ: có BOM → theo BOM; đọc được trọn vẹn bằng UTF-8 → UTF-8; còn lại → <paramref name="ansi"/> (mã chữ Windows của máy — cách AutoCAD đọc).
        /// <paramref name="encoding"/> = mã chữ đã dùng (để ghi file tách ra cùng mã).
        /// </summary>
        public static string Decode(byte[] bytes, Encoding ansi, out Encoding encoding)
        {
            if (bytes is null)
            {
                throw new ArgumentNullException(nameof(bytes));
            }

            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                encoding = new UTF8Encoding(true);
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            }

            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            {
                encoding = Encoding.Unicode;
                return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            }

            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            {
                encoding = Encoding.BigEndianUnicode;
                return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            }

            try
            {
                string text = new UTF8Encoding(false, true).GetString(bytes);
                encoding = new UTF8Encoding(false);
                return text;
            }
            catch (DecoderFallbackException)
            {
                encoding = ansi ?? throw new ArgumentNullException(nameof(ansi));
                return ansi.GetString(bytes);
            }
        }

        /// <summary>
        /// Tách nội dung .pat thành từng mẫu. Dòng chú thích / trống trước mẫu đầu bỏ qua; tên trùng → giữ mẫu đầu; tên không làm được tên file (ký tự cấm, "acad",
        /// "acadiso") → bỏ qua. Nội dung mỗi file kết thúc bằng dòng trống (AutoCAD cần).
        /// </summary>
        public static List<PatEntry> Split(string content)
        {
            var result = new List<PatEntry>();
            if (string.IsNullOrEmpty(content))
            {
                return result;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string? name = null;
            var block = new StringBuilder();

            void Flush()
            {
                if (name != null && IsUsableName(name) && seen.Add(name))
                {
                    result.Add(new PatEntry(name, name + ".pat", block.ToString().TrimEnd() + "\r\n\r\n"));
                }

                block.Clear();
                name = null;
            }

            foreach (string raw in content.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.TrimEnd();
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("*", StringComparison.Ordinal))
                {
                    Flush();
                    int comma = trimmed.IndexOf(',');
                    string header = (comma < 0 ? trimmed.Substring(1) : trimmed.Substring(1, comma - 1)).Trim();
                    name = header.Length > 0 ? header : null;
                    block.Append(trimmed).Append("\r\n");
                    continue;
                }

                if (name != null && trimmed.Length > 0 && !trimmed.StartsWith(";", StringComparison.Ordinal))
                {
                    block.Append(trimmed).Append("\r\n");
                }
            }

            Flush();
            return result;
        }

        /// <summary>File .pat AutoCAD dùng được trực tiếp: một mẫu, tên file (không đuôi) = tên mẫu.</summary>
        public static bool IsSinglePatternFile(string fileNameWithoutExtension, IReadOnlyList<HatchPattern> patterns) =>
            patterns != null && patterns.Count == 1
            && string.Equals(patterns[0].Name, fileNameWithoutExtension, StringComparison.OrdinalIgnoreCase);

        private static bool IsUsableName(string name) =>
            name.IndexOfAny(BadFileChars) < 0
            && !string.Equals(name, "acad", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(name, "acadiso", StringComparison.OrdinalIgnoreCase)
            && name.Trim('.').Length > 0;
    }
}
