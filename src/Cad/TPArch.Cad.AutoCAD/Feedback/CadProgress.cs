using System;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Feedback;

namespace TPArch.Cad.AutoCAD.Feedback
{
    /// <summary>
    /// Thanh tiến độ cho lệnh dài (Quy chuẩn UI v2 — B1): dùng thanh tiến độ trên THANH TRẠNG THÁI AutoCAD (<see cref="ProgressMeter"/>), vì lệnh chạy
    /// đồng bộ trên luồng giao diện nên palette WPF không vẽ lại được giữa chừng. Ít việc (&lt; 25) thì không hiện. Không DoEvents (vòng lặp đang mở
    /// transaction). Dùng:
    /// <code>using (var progress = new CadProgress("Cập nhật khung nhìn", total)) { foreach (...) { ...; progress.Step(); } }</code>
    /// </summary>
    public sealed class CadProgress : IDisposable
    {
        private readonly ProgressSteps _steps;
        private ProgressMeter? _meter;

        public CadProgress(string label, int total)
        {
            _steps = new ProgressSteps(total);
            if (!_steps.Visible)
            {
                return;
            }

            try
            {
                _meter = new ProgressMeter();
                _meter.Start(label ?? string.Empty);
                _meter.SetLimit(_steps.Total);
            }
            catch (System.Exception)
            {
                _meter = null;
            }
        }

        /// <summary>Xong một việc.</summary>
        public void Step()
        {
            int advance = _steps.Tick();
            if (_meter is null)
            {
                return;
            }

            try
            {
                for (int i = 0; i < advance; i++)
                {
                    _meter.MeterProgress();
                }
            }
            catch (System.Exception)
            {
                // Thanh tiến độ chỉ để xem — không được làm hỏng lệnh.
            }
        }

        public void Dispose()
        {
            ProgressMeter? meter = _meter;
            _meter = null;
            if (meter is null)
            {
                return;
            }

            try
            {
                meter.Stop();
                meter.Dispose();
            }
            catch (System.Exception)
            {
                // Bỏ qua.
            }
        }
    }
}
