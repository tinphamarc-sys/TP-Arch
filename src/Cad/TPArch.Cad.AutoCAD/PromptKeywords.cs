using Autodesk.AutoCAD.EditorInput;
using TPArch.Core.Shortcuts;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Thêm từ khóa cho lời nhắc / jig: tên hiện "&lt;chữ tắt&gt; &lt;tên&gt;" (Core <see cref="KeywordLabels"/>) — bấm được cả ở dòng lệnh lẫn menu cạnh con trỏ. MỌI từ khóa hiện
    /// của tool thêm qua đây (đừng tự ghép "Tên (X)": bấm menu gửi sai chữ — thử 28/11). Kết quả <c>StringResult</c> vẫn là tên <paramref name="global"/>.
    /// </summary>
    public static class PromptKeywords
    {
        public static void AddKey(this KeywordCollection keywords, string global, string letter, string label) =>
            keywords.Add(global, letter, KeywordLabels.Display(letter, label));
    }
}
