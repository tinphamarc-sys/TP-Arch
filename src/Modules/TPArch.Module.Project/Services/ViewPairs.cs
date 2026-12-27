using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Ghép ký hiệu trên mặt bằng (đường cắt, vùng trích) với hình của nó. Bấm chọn nửa nào cũng là chọn cả cặp: bảng nhỏ "Khung nhìn", đến hình, xóa, áp cho hình khác đều hỏi ở đây.
    /// </summary>
    internal static class ViewPairs
    {
        /// <summary>Các cặp ứng với đối tượng đang chọn; một nửa có thể không còn trên bản vẽ (null). Hình đứng trước, rồi tới ký hiệu chưa có hình nào được chọn.</summary>
        public static List<(ViewFrameItem? Symbol, ViewFrameItem? Frame)> Of(IReadOnlyCollection<ViewFrameItem> all, ICollection<long> chosen)
        {
            List<(ViewFrameItem? Symbol, ViewFrameItem? Frame)> pairs = all.Where(i => i.IsFrame && chosen.Contains(i.Handle)).Select(i => (Symbol(all, i), (ViewFrameItem?)i)).ToList();
            foreach (ViewFrameItem symbol in all.Where(i => !i.IsFrame && chosen.Contains(i.Handle)))
            {
                if (pairs.All(p => p.Symbol != symbol))
                {
                    pairs.Add((symbol, Main(all, symbol)));
                }
            }

            return pairs;
        }

        /// <summary>Hình chính của ký hiệu (cùng mã); đã xóa thì hình chép thêm đầu tiên.</summary>
        public static ViewFrameItem? Main(IEnumerable<ViewFrameItem> all, ViewFrameItem symbol)
        {
            List<ViewFrameItem> frames = Frames(all, symbol).ToList();
            return frames.FirstOrDefault(f => Same(f.Id, symbol.Id)) ?? frames.FirstOrDefault();
        }

        /// <summary>Mọi hình vẽ theo ký hiệu này.</summary>
        public static IEnumerable<ViewFrameItem> Frames(IEnumerable<ViewFrameItem> all, ViewFrameItem symbol) =>
            all.Where(i => i.IsFrame && (i.Detail != null) == (symbol.Callout != null) && Same(i.Link, symbol.Id));

        /// <summary>Ký hiệu mà hình này vẽ theo.</summary>
        public static ViewFrameItem? Symbol(IEnumerable<ViewFrameItem> all, ViewFrameItem frame) =>
            all.FirstOrDefault(i => !i.IsFrame && (i.Callout != null) == (frame.Detail != null) && Same(i.Id, frame.Link));

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.Ordinal);
    }
}
