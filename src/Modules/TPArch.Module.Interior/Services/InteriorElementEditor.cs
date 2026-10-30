using System.Collections.Generic;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Bim3d;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Bộ sửa phòng / đồ nội thất cho cửa sổ 3D (chặng M4, ADR-0014): số, tên, hoàn thiện sàn / tường / trần, cao trần, chênh sàn của phòng; rộng / sâu /
    /// cao của đồ — đặt việc sửa đang chờ của mini panel (lệnh <c>TPA_ROOM_QUICKEDIT</c> / <c>TPA_FURNITURE_QUICKEDIT</c>) cho đúng handle.
    /// </summary>
    internal sealed class InteriorElementEditor : IElementEditor
    {
        public IReadOnlyCollection<string> Kinds { get; } = new[] { BimKinds3d.Room, BimKinds3d.Furniture };

        public string? Prepare(BimEdit edit, out string message)
        {
            message = string.Empty;
            if (edit.Kind == BimKinds3d.Furniture)
            {
                var furniture = new FurnitureQuickPatch();
                if (!edit.TryNumber(out double size) || size < 0)
                {
                    message = "cần một số (mm).";
                    return null;
                }

                switch (edit.Key)
                {
                    case BimEditKeys.Width when size >= 50:
                        furniture.Width = size;
                        break;
                    case BimEditKeys.Depth when size >= 50:
                        furniture.Depth = size;
                        break;
                    case BimEditKeys.Height:
                        furniture.Height = size;
                        break;
                    default:
                        message = "thông số này của đồ chưa sửa được từ 3D.";
                        return null;
                }

                InteriorRuntime.PendingFurniturePatch = furniture;
                InteriorRuntime.ForcedHandles = new[] { edit.Handle };
                return InteriorCommandNames.FurnitureQuickEdit;
            }

            var patch = new RoomQuickPatch();
            switch (edit.Key)
            {
                case BimEditKeys.Name:
                    patch.Name = edit.Value;
                    break;
                case BimEditKeys.Number:
                    patch.Number = edit.Value;
                    break;
                case BimEditKeys.FloorFinish:
                    patch.FloorFinish = edit.Value;
                    break;
                case BimEditKeys.WallFinish:
                    patch.WallFinish = edit.Value;
                    break;
                case BimEditKeys.CeilingFinish:
                    patch.CeilingFinish = edit.Value;
                    break;
                case BimEditKeys.CeilingHeight when edit.TryNumber(out double ceiling) && ceiling >= 1000:
                    patch.CeilingHeight = ceiling;
                    break;
                case BimEditKeys.FloorOffset when edit.TryNumber(out double offset):
                    patch.FloorOffset = offset;
                    break;
                default:
                    message = "thông số này của phòng chưa sửa được từ 3D.";
                    return null;
            }

            InteriorRuntime.PendingPatch = patch;
            InteriorRuntime.ForcedHandles = new[] { edit.Handle };
            return InteriorCommandNames.RoomQuickEdit;
        }
    }
}
