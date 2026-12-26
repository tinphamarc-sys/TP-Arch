using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Selection
{
    /// <summary>Một loại đối tượng trong vùng chọn: "5 tường".</summary>
    public sealed class KindCount
    {
        public KindCount(string dataType, string name, int count)
        {
            DataType = dataType;
            Name = name;
            Count = count;
        }

        /// <summary>Loại dữ liệu TP-Arch (vd. "tpa.wall").</summary>
        public string DataType { get; }

        /// <summary>Tên ngắn viết hoa chữ đầu, hiện trên chip ("Tường").</summary>
        public string Name { get; }

        public int Count { get; }

        /// <summary>"5 tường".</summary>
        public string Text => Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + Name.ToLowerInvariant();
    }

    /// <summary>Kết quả phân loại vùng chọn.</summary>
    public sealed class SelectionMixResult
    {
        public SelectionMixResult(IReadOnlyList<KindCount> kinds, int others)
        {
            Kinds = kinds;
            Others = others;
        }

        /// <summary>Các loại có thể sửa bằng mini panel, theo thứ tự quy trình (tường → cửa → cột …).</summary>
        public IReadOnlyList<KindCount> Kinds { get; }

        /// <summary>Đối tượng khác (nét AutoCAD, loại TP-Arch không có mini panel).</summary>
        public int Others { get; }

        public int Total => Kinds.Sum(k => k.Count);

        /// <summary>Từ hai loại trở lên → hiện hàng chip để lọc.</summary>
        public bool IsMixed => Kinds.Count > 1;

        /// <summary>"5 tường · 2 cửa" (rỗng khi không có gì).</summary>
        public string Summary => string.Join(" · ", Kinds.Select(k => k.Text));
    }

    /// <summary>
    /// Phân loại vùng chọn theo loại dữ liệu TP-Arch (Quy chuẩn UI v2 — mini panel nhiều đối tượng): đếm từng loại có mini panel,
    /// để hiện hàng chip "Tường 5 · Cửa 2" và lọc vùng chọn về một loại. Thuần — Cad đọc loại dữ liệu từng đối tượng rồi gọi đây.
    /// Test <c>SelectionMixTests</c>.
    /// </summary>
    public static class SelectionMix
    {
        private static readonly string[][] Known =
        {
            new[] { "tpa.wall", "Tường" },
            new[] { "tpa.opening", "Cửa" },
            new[] { "tpa.column", "Cột" },
            new[] { "tpa.beam", "Dầm" },
            new[] { "tpa.slab", "Sàn" },
            new[] { "tpa.room", "Phòng" },
            new[] { "tpa.furniture", "Nội thất" },
            new[] { "tpa.furnitureface", "Đồ trên mặt cắt" },
            new[] { "tpa.gridaxis", "Trục" },
            new[] { "tpa.sectionpart", "Cấu kiện cắt" },
        };

        /// <summary>Loại có mini panel không.</summary>
        public static bool IsKnown(string? dataType) => Index(dataType) >= 0;

        /// <summary>Tên chip của loại (rỗng nếu không biết).</summary>
        public static string NameOf(string? dataType)
        {
            int i = Index(dataType);
            return i < 0 ? string.Empty : Known[i][1];
        }

        /// <param name="dataTypes">Loại dữ liệu từng đối tượng đang chọn; null / rỗng = không phải đối tượng TP-Arch.</param>
        /// <param name="meant">Loại nào đã biết người dùng đang chỉ mấy cái (tường: một tường có nét biên, hatch, nét trát, mà nhiều tường lại chung một nét) → số đó thay cho số nét đếm được.</param>
        public static SelectionMixResult Classify(IEnumerable<string?> dataTypes, IReadOnlyDictionary<string, int>? meant = null)
        {
            var counts = new int[Known.Length];
            int others = 0;
            foreach (string? type in dataTypes ?? Enumerable.Empty<string?>())
            {
                int i = Index(type);
                if (i < 0)
                {
                    others++;
                }
                else
                {
                    counts[i]++;
                }
            }

            var kinds = new List<KindCount>();
            for (int i = 0; i < Known.Length; i++)
            {
                if (counts[i] > 0)
                {
                    int count = meant != null && meant.TryGetValue(Known[i][0], out int own) && own > 0 ? own : counts[i];
                    kinds.Add(new KindCount(Known[i][0], Known[i][1], count));
                }
            }

            return new SelectionMixResult(kinds, others);
        }

        private static int Index(string? dataType)
        {
            if (string.IsNullOrEmpty(dataType))
            {
                return -1;
            }

            for (int i = 0; i < Known.Length; i++)
            {
                if (string.Equals(Known[i][0], dataType, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
