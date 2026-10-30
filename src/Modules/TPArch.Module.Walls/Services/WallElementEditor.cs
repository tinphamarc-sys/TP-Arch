using System.Collections.Generic;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Bim3d;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Bộ sửa tường / cửa cho cửa sổ 3D (chặng M4, ADR-0014): đổi kiểu, cao tường; đổi kiểu cửa — đặt việc sửa đang chờ của mini panel (cùng lệnh
    /// <c>TPA_WALL_QUICKEDIT</c> / <c>TPA_OPENING_QUICKEDIT</c>) cho đúng đối tượng theo handle.
    /// </summary>
    internal sealed class WallElementEditor : IElementEditor
    {
        public IReadOnlyCollection<string> Kinds { get; } = new[] { BimKinds3d.Wall, BimKinds3d.Opening };

        public string? Prepare(BimEdit edit, out string message)
        {
            message = string.Empty;
            if (edit.Kind == BimKinds3d.Opening)
            {
                if (edit.Key != BimEditKeys.Type || edit.Value.Length == 0)
                {
                    message = "cửa chỉ đổi được kiểu từ 3D (kích thước theo kiểu cửa).";
                    return null;
                }

                WallsRuntime.PendingDoorPatch = new DoorQuickPatch { TypeId = edit.Value };
                WallsRuntime.ForcedDoorHandle = edit.Handle;
                return WallCommandNames.OpeningQuickEdit;
            }

            var patch = new WallQuickPatch();
            switch (edit.Key)
            {
                case BimEditKeys.Type:
                    patch.TypeId = edit.Value;
                    break;
                case BimEditKeys.Height when edit.TryNumber(out double height) && height >= 100:
                    patch.ManualHeight = true;
                    patch.HeightValue = height;
                    break;
                default:
                    message = "thông số này của tường chưa sửa được từ 3D.";
                    return null;
            }

            WallsRuntime.PendingPatch = patch;
            WallsRuntime.ForcedHandles = new[] { edit.Handle };
            return WallCommandNames.QuickEdit;
        }
    }
}
