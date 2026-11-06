using System;

namespace TPArch.Core.Feedback
{
    /// <summary>
    /// Đếm bước cho thanh tiến độ của lệnh dài (Quy chuẩn UI v2): ít việc thì không hiện (đỡ nháy), nhiều việc thì chỉ báo khoảng mỗi 1 %
    /// để không làm chậm vòng lặp. Thuần — Cad dùng qua <c>CadProgress</c>. Test <c>ProgressStepsTests</c>.
    /// </summary>
    public sealed class ProgressSteps
    {
        /// <summary>Dưới số này việc làm quá nhanh — không hiện thanh tiến độ.</summary>
        public const int MinTotal = 25;

        private readonly int _stride;
        private int _sinceReport;

        public ProgressSteps(int total)
        {
            Total = Math.Max(0, total);
            _stride = Math.Max(1, Total / 100);
        }

        public int Total { get; }

        public int Done { get; private set; }

        public bool Visible => Total >= MinTotal;

        /// <summary>Số bước báo một lần (≥ 1).</summary>
        public int Stride => _stride;

        /// <summary>Xong một việc. Trả về số bước cần đẩy thanh tiến độ (0 = chưa cần vẽ lại).</summary>
        public int Tick()
        {
            if (Done >= Total)
            {
                return 0;
            }

            Done++;
            _sinceReport++;
            if (_sinceReport < _stride && Done < Total)
            {
                return 0;
            }

            int report = _sinceReport;
            _sinceReport = 0;
            return report;
        }
    }
}
