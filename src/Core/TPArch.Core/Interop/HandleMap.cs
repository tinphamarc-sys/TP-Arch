using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TPArch.Core.Interop
{
    /// <summary>
    /// Handle cũ → handle mới của những món vừa sang handle khác mà vẫn là chính nó (EXPLODE khối tầng: AutoCAD chép nội dung ra Model, món trong khối thôi là mô hình). Mọi chỗ ghi handle cũ — vân
    /// tay, thẻ vùng tường, tường ↔ cửa, bộ dim — đổi theo bảng này; handle không có trong bảng giữ nguyên.
    /// </summary>
    public sealed class HandleMap
    {
        private readonly Dictionary<long, long> _moved = new Dictionary<long, long>();

        public int Count => _moved.Count;

        /// <summary>Ghi <paramref name="from"/> → <paramref name="to"/>; ghi lại lần nữa = thay. 0 = không phải handle → bỏ qua.</summary>
        public void Add(long from, long to)
        {
            if (from != 0 && to != 0)
            {
                _moved[from] = to;
            }
        }

        public bool Has(long handle) => _moved.ContainsKey(handle);

        /// <summary>Handle hiện tại của món từng ở <paramref name="handle"/>; không đổi → chính nó.</summary>
        public long Of(long handle) => _moved.TryGetValue(handle, out long now) ? now : handle;

        /// <summary>Đổi các handle trong <paramref name="handles"/> ngay tại chỗ, bỏ số trùng. Trả true nếu có gì đổi.</summary>
        public bool Apply(List<long> handles)
        {
            if (handles is null || !handles.Any(Has))
            {
                return false;
            }

            List<long> now = handles.Select(Of).Distinct().ToList();
            handles.Clear();
            handles.AddRange(now);
            return true;
        }

        /// <summary>Đổi các handle ghi ở phần giá trị của <paramref name="links"/> (mã ô cửa → block cửa). Trả true nếu có gì đổi.</summary>
        public bool Apply(IDictionary<string, long> links)
        {
            List<KeyValuePair<string, long>> old = links is null ? new List<KeyValuePair<string, long>>() : links.Where(l => Has(l.Value)).ToList();
            foreach (KeyValuePair<string, long> link in old)
            {
                links![link.Key] = Of(link.Value);
            }

            return old.Count > 0;
        }

        /// <summary>
        /// Chuỗi ghi handle dạng số mười sáu trong thẻ XData, có thể kèm tên phía trước (<paramref name="name"/>, vd. "self="). Trả chuỗi mới; không phải chuỗi đó / handle không đổi → null.
        /// </summary>
        public string? Rename(string? text, string name = "")
        {
            if (text is null || !text.StartsWith(name, StringComparison.Ordinal)
                || !long.TryParse(text.Substring(name.Length), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out long handle) || !Has(handle))
            {
                return null;
            }

            return name + Of(handle).ToString("X", CultureInfo.InvariantCulture);
        }
    }
}
