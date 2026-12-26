using System;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>Lệnh ERASE / CUTCLIP vừa chạy: người dùng đã bấm, quét vào đâu.</summary>
    internal sealed class WallEraseSelection
    {
        public WallEraseSelection(WallPickLog log, bool cut)
        {
            Log = log ?? throw new ArgumentNullException(nameof(log));
            Cut = cut;
        }

        public WallPickLog Log { get; }

        /// <summary>Cắt vào bộ nhớ tạm (Ctrl+X), không phải xóa.</summary>
        public bool Cut { get; }

        /// <summary>
        /// Hatch tường bị xóa vì người dùng BẤM / QUÉT trúng nó: phóng gần thì trong thân tường chỉ có hatch để bấm → đang chỉ tường ở chỗ đó, không phải mẫu tô của cả nhà. Chọn bằng cách khác
        /// (QSELECT, LISP) hoặc Ctrl+X (thứ nằm trong bộ nhớ tạm chỉ là hatch) → đúng là riêng cái hatch.
        /// </summary>
        public bool MeansWall(long hatch) => !Cut && Log.Knows(hatch);
    }
}
