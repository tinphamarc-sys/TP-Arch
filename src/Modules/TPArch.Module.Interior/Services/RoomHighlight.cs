using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Interior;
using Polyline = Autodesk.AutoCAD.DatabaseServices.Polyline;

namespace TPArch.Module.Interior.Services
{
    /// <summary>Biên phòng đang chọn hiện tạm (xanh lá, nét dày) — không ghi vào bản vẽ. Ẩn khi bỏ chọn / bảng nhỏ đóng.</summary>
    internal static class RoomHighlight
    {
        private static readonly List<Entity> Items = new List<Entity>();

        public static void Show(IEnumerable<Room> rooms)
        {
            Clear();
            TransientManager manager = TransientManager.CurrentTransientManager;
            foreach (Room room in rooms)
            {
                if (room.Boundary.Count < 3)
                {
                    continue;
                }

                Polyline outline = EntityFactory.CreateArcPolyline(room.Points, true);
                outline.ColorIndex = 3;
                outline.ConstantWidth = 0;
                outline.LineWeight = LineWeight.LineWeight050;
                manager.AddTransient(outline, TransientDrawingMode.DirectShortTerm, 128, new IntegerCollection());
                Items.Add(outline);
            }
        }

        public static void Clear()
        {
            if (Items.Count == 0)
            {
                return;
            }

            TransientManager manager = TransientManager.CurrentTransientManager;
            foreach (Entity entity in Items)
            {
                try
                {
                    manager.EraseTransient(entity, new IntegerCollection());
                }
                catch (System.Exception)
                {
                    // Bản vẽ đã đóng.
                }

                entity.Dispose();
            }

            Items.Clear();
        }
    }
}
