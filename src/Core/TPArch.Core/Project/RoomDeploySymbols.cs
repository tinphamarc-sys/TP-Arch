using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Một mẫu ký hiệu người dùng tự vẽ cho mặt bằng gốc (workflow v2 V4, người dùng chốt 08/11): block có thuộc tính, lưu trong thư viện trên máy
    /// (<c>%AppData%\TPArch\Symbols\deploy-symbols.json</c> + <c>&lt;block&gt;.dwg</c>), chép vào bản vẽ khi dùng. <see cref="Tags"/> = tag thuộc tính theo vai trò:
    /// hướng nhìn = 4 ô trên / phải / dưới / trái; trích đoạn = số chi tiết, số bản vẽ.
    /// </summary>
    [DataContract]
    public sealed class DeploySymbolItem
    {
        public DeploySymbolItem()
        {
            SetDefaults();
        }

        /// <summary><see cref="DeploySymbolKinds.Elevation"/> hoặc <see cref="DeploySymbolKinds.Callout"/>.</summary>
        [DataMember(Name = "kind", Order = 1)]
        public string Kind { get; set; } = null!;

        /// <summary>Tên block (cũng là tên hiện trên mini panel).</summary>
        [DataMember(Name = "block", Order = 2)]
        public string Block { get; set; } = null!;

        [DataMember(Name = "tags", Order = 3)]
        public List<string> Tags { get; set; } = null!;

        /// <summary>Tỷ lệ bản vẽ lúc chọn block (chèn ở tỷ lệ khác → co giãn theo).</summary>
        [DataMember(Name = "captureScale", Order = 4)]
        public double CaptureScale { get; set; }

        /// <summary>Nửa kích thước hình (mm thật lúc chọn) — để đặt né vật cản, leader bắt đầu từ mép.</summary>
        [DataMember(Name = "radius", Order = 5)]
        public double Radius { get; set; }

        /// <summary>Tâm hình trong toạ độ block (gốc block có thể không ở giữa).</summary>
        [DataMember(Name = "centerX", Order = 6)]
        public double CenterX { get; set; }

        [DataMember(Name = "centerY", Order = 7)]
        public double CenterY { get; set; }

        public DeploySymbolItem Clone()
        {
            var copy = (DeploySymbolItem)MemberwiseClone();
            copy.Tags = Tags.ToList();
            return copy;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Kind ??= string.Empty;
            Block = (Block ?? string.Empty).Trim();
            Tags = (Tags ?? new List<string>()).Select(t => t ?? string.Empty).ToList();
        }

        private void SetDefaults()
        {
            Kind = string.Empty;
            Block = string.Empty;
            Tags = new List<string>();
            CaptureScale = 50;
            Radius = 0;
        }
    }

    [DataContract]
    public sealed class DeploySymbolLibraryData
    {
        public DeploySymbolLibraryData()
        {
            Items = new List<DeploySymbolItem>();
        }

        [DataMember(Name = "items", Order = 1)]
        public List<DeploySymbolItem> Items { get; set; }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) =>
            Items = (Items ?? new List<DeploySymbolItem>()).Where(i => i != null && i.Block.Length > 0).ToList();
    }

    /// <summary>Thư viện + nhận block tự vẽ (thuần — test <c>RoomDeploySymbolTests</c>).</summary>
    public static class DeploySymbolRules
    {
        public static DeploySymbolItem? Find(DeploySymbolLibraryData? data, string kind, string? block) =>
            string.IsNullOrWhiteSpace(block) ? null
                : data?.Items.FirstOrDefault(i => i.Kind == kind && string.Equals(i.Block, block!.Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>Thêm / thay (cùng loại + tên block).</summary>
        public static void Upsert(DeploySymbolLibraryData data, DeploySymbolItem item)
        {
            data.Items.RemoveAll(i => i.Kind == item.Kind && string.Equals(i.Block, item.Block, StringComparison.OrdinalIgnoreCase));
            data.Items.Add(item);
        }

        public static bool Remove(DeploySymbolLibraryData data, string kind, string block) =>
            data.Items.RemoveAll(i => i.Kind == kind && string.Equals(i.Block, block, StringComparison.OrdinalIgnoreCase)) > 0;

        /// <summary>
        /// Block hướng nhìn: cần ≥ 4 thuộc tính; mỗi ô (trên / phải / dưới / trái quanh tâm các thuộc tính) lấy thuộc tính nằm đúng phía đó nhất, không trùng. Trả 4 tag theo thứ
        /// tự ô; không đủ → null + lỗi tiếng Việt.
        /// </summary>
        public static List<string>? MapElevation(IReadOnlyList<(string Tag, Vector2 Position)> attributes, out string error)
        {
            error = string.Empty;
            List<(string Tag, Vector2 Position)> list = (attributes ?? Array.Empty<(string, Vector2)>()).Where(a => !string.IsNullOrWhiteSpace(a.Tag)).ToList();
            if (list.Count < 4)
            {
                error = $"Block cần 4 thuộc tính (ô trên / phải / dưới / trái) — mới có {list.Count}.";
                return null;
            }

            var center = new Vector2(list.Average(a => a.Position.X), list.Average(a => a.Position.Y));
            Vector2[] directions = { new Vector2(0, 1), new Vector2(1, 0), new Vector2(0, -1), new Vector2(-1, 0) };
            var result = new string[4];
            var used = new HashSet<int>();

            // Ghép tham lam theo điểm cao nhất: (ô, thuộc tính) có cos góc lớn nhất trước.
            var pairs = new List<(int Slot, int Index, double Score)>();
            for (int s = 0; s < 4; s++)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    Vector2 v = list[i].Position - center;
                    double length = v.Length;
                    pairs.Add((s, i, length <= Tolerance.Length ? -2 : v.Dot(directions[s]) / length));
                }
            }

            foreach ((int slot, int index, double score) in pairs.OrderByDescending(p => p.Score))
            {
                if (result[slot] != null || used.Contains(index) || score < 0.5)
                {
                    continue;
                }

                result[slot] = list[index].Tag;
                used.Add(index);
            }

            if (result.Any(r => r is null))
            {
                error = "Không nhận ra 4 thuộc tính nằm ở 4 phía trên / phải / dưới / trái của block.";
                return null;
            }

            return result.ToList();
        }

        /// <summary>Block trích đoạn: cần ≥ 2 thuộc tính; cao nhất = số chi tiết, thấp nhất = số bản vẽ.</summary>
        public static List<string>? MapCallout(IReadOnlyList<(string Tag, Vector2 Position)> attributes, out string error)
        {
            error = string.Empty;
            List<(string Tag, Vector2 Position)> list = (attributes ?? Array.Empty<(string, Vector2)>()).Where(a => !string.IsNullOrWhiteSpace(a.Tag)).ToList();
            if (list.Count < 2)
            {
                error = $"Block cần 2 thuộc tính (số chi tiết ở trên, số bản vẽ ở dưới) — mới có {list.Count}.";
                return null;
            }

            (string Tag, Vector2 Position) top = list.OrderByDescending(a => a.Position.Y).First();
            (string Tag, Vector2 Position) bottom = list.OrderBy(a => a.Position.Y).First();
            if (top.Position.Y - bottom.Position.Y <= Tolerance.Length)
            {
                error = "Hai thuộc tính phải nằm trên / dưới nhau (số chi tiết trên, số bản vẽ dưới).";
                return null;
            }

            return new List<string> { top.Tag, bottom.Tag };
        }
    }
}
