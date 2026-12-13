using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Đồng hồ đo từng bước một lần đồng bộ (AGENTS.md mục 33 — đo trước khi báo xong): ghi MỘT dòng vào log, như <c>RedrawTimer</c> của module Công trình.
    /// </summary>
    internal sealed class SyncTimer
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

        public void Log(string title) => InteriorRuntime.Logger?.Info($"{title}: {_watch.ElapsedMilliseconds} ms —{_steps}");
    }
}
