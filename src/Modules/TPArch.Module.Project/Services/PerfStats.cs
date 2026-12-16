using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Cộng dồn thời gian theo bước qua nhiều lần gọi (vd. bước "đọc nguồn" của 13 bộ triển khai) — cho lệnh đo tốc độ <c>TPA_PERF</c> (AGENTS.md mục 33: đo trước khi báo
    /// xong). Rất nhẹ (một lần đọc đồng hồ mỗi bước); null = không đo.
    /// </summary>
    internal sealed class PerfStats
    {
        private readonly Dictionary<string, long> _ticks = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly List<string> _order = new List<string>();

        public static long Now => Stopwatch.GetTimestamp();

        /// <summary>Cộng thời gian từ <paramref name="mark"/> tới giờ vào bước <paramref name="key"/>, rồi dời mốc tới giờ.</summary>
        public void Add(string key, ref long mark)
        {
            long now = Stopwatch.GetTimestamp();
            if (!_ticks.ContainsKey(key))
            {
                _ticks[key] = 0;
                _order.Add(key);
            }

            _ticks[key] += now - mark;
            mark = now;
        }

        public long Ms(string key) => _ticks.TryGetValue(key, out long ticks) ? ticks * 1000 / Stopwatch.Frequency : 0;

        public override string ToString() =>
            string.Join(" ", _order.Select(k => k + "=" + Ms(k).ToString(CultureInfo.InvariantCulture)));
    }
}
