using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Đồng hồ đo từng bước của một lần vẽ lại (AGENTS.md mục 33 — tốc độ vẽ): ghi MỘT dòng vào log để biết chỗ nào chậm trên bản vẽ thật của người dùng.
    /// </summary>
    internal sealed class RedrawTimer
    {
        private readonly Stopwatch _watch = Stopwatch.StartNew();
        private readonly StringBuilder _steps = new StringBuilder();
        private long _last;

        public void Step(string name)
        {
            long now = _watch.ElapsedMilliseconds;
            _steps.Append(' ').Append(name).Append('=').Append((now - _last).ToString(CultureInfo.InvariantCulture));
            _last = now;
        }

        /// <summary>Thời gian từ lúc tạo (ms) — ghi log chỉ khi chậm (việc chạy mỗi lần bấm).</summary>
        public long ElapsedMs => _watch.ElapsedMilliseconds;

        public void Log(string title) => ProjectRuntime.Logger?.Info($"{title}: {_watch.ElapsedMilliseconds} ms —{_steps}");
    }
}
