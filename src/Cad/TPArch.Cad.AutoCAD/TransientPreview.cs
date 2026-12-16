using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Hình xem trước tạm thời trong lúc lệnh hỏi điểm (vd. hai mép tường khi đang vẽ). Không ghi vào bản vẽ,
    /// không vào UNDO. Luôn dùng trong <c>using</c> để chắc chắn xóa hình khi lệnh kết thúc / ESC / lỗi.
    /// </summary>
    public sealed class TransientPreview : IDisposable
    {
        /// <summary>Màu hình xem trước "tạm" (ACI 30, cam — hợp màu nhấn của tool, khác nét thật của bản vẽ).</summary>
        public const short TentativeColor = 30;

        private readonly List<Entity> _items = new List<Entity>();

        /// <summary>Thêm một entity (CHƯA nằm trong bản vẽ). Preview giữ và tự Dispose entity.</summary>
        public void Add(Entity entity, short colorIndex)
        {
            if (entity is null)
            {
                throw new ArgumentNullException(nameof(entity));
            }

            entity.ColorIndex = colorIndex;
            TransientManager.CurrentTransientManager.AddTransient(
                entity, TransientDrawingMode.DirectShortTerm, 128, new IntegerCollection());
            _items.Add(entity);
        }

        public void Clear()
        {
            if (_items.Count == 0)
            {
                return; // không có gì để xóa: khỏi lấy TransientManager (lúc đóng AutoCAD nó ném InvalidOperationException — log 110 lần, 16/12)
            }

            TransientManager manager;
            try
            {
                manager = TransientManager.CurrentTransientManager;
            }
            catch (InvalidOperationException)
            {
                // AutoCAD đang đóng: không còn màn hình để xóa hình tạm — chỉ giải phóng entity.
                foreach (Entity entity in _items)
                {
                    entity.Dispose();
                }

                _items.Clear();
                return;
            }

            try
            {
                foreach (Entity entity in _items)
                {
                    try
                    {
                        manager.EraseTransient(entity, new IntegerCollection());
                    }
                    finally
                    {
                        entity.Dispose();
                    }
                }
            }
            finally
            {
                _items.Clear(); // một lần xóa lỗi không làm hỏng mọi lần sau
            }
        }

        public void Dispose() => Clear();
    }
}
