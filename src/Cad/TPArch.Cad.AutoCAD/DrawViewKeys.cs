using System;
using System.Linq;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Core.Palette;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Từ khóa đổi hình đang vẽ ở lời nhắc đầu của lệnh vẽ (spec docs/specs/ui/draw-any-view.md): M Mặt bằng / C Mặt cắt / D Mặt đứng — cùng chữ với Chỉ trần, chỉ hiện hai hình KHÔNG đang dùng.
    /// </summary>
    public static class DrawViewKeys
    {
        private const string Prefix = "View";

        public static void Add(KeywordCollection keywords, string? current)
        {
            foreach (string view in DrawViews.All.Where(v => v != DrawViews.Normalize(current)))
            {
                keywords.AddKey(Keyword(view), DrawViews.Letter(view), DrawViews.Name(view));
            }
        }

        /// <summary>Từ khóa gửi vào lệnh đang rê để sang hình này (<c>OneTouchKeys.SendKeyword</c>).</summary>
        public static string Keyword(string? view) => Prefix + DrawViews.Normalize(view);

        /// <summary>Hình của từ khóa; null = từ khóa khác.</summary>
        public static string? ViewOf(string? keyword) => DrawViews.All.FirstOrDefault(v => string.Equals(Prefix + v, keyword, StringComparison.OrdinalIgnoreCase));
    }
}
