using System;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;

namespace TPArch.Cad.AutoCAD.Placement
{
    /// <summary>
    /// Trong lúc rê: điểm AutoCAD vừa đưa có phải là điểm BẮT (OSNAP, dóng) không. Jig nắn tay (gần ngang → ngang, hút lưới…) chỉ nắn điểm rê tự do, không nắn điểm người dùng đã bắt vào nét
    /// có sẵn (AGENTS.md mục 37). Chỉ nghe điểm, không đọc bản vẽ. Luôn dùng trong <c>using</c>.
    /// </summary>
    public sealed class SnapWatch : IDisposable
    {
        private const PointHistoryBits Held = PointHistoryBits.ObjectSnapped | PointHistoryBits.CyclingPoint | PointHistoryBits.Aligned | PointHistoryBits.CartSnapped;

        private readonly Editor _editor;
        private Point3d _point;
        private bool _held;

        public SnapWatch(Editor editor)
        {
            _editor = editor ?? throw new ArgumentNullException(nameof(editor));
            _editor.PointMonitor += OnPointMonitor;
        }

        /// <summary><paramref name="point"/> là điểm vừa rê tới và nó đang bắt vào nét, đường dóng hoặc lưới của AutoCAD (ORTHO, POLAR không tính: chỉ giữ phương).</summary>
        public bool IsHeld(Point3d point) => _held && point.IsEqualTo(_point, new Tolerance(1e-6, 1e-6));

        public void Dispose() => _editor.PointMonitor -= OnPointMonitor;

        private void OnPointMonitor(object sender, PointMonitorEventArgs e)
        {
            try
            {
                _point = e.Context.ComputedPoint;
                _held = (e.Context.History & Held) != 0;
            }
            catch (System.Exception)
            {
                _held = false;
            }
        }
    }
}
