using System.Collections.Generic;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Bim3d;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Bộ sửa cột / dầm / sàn cho cửa sổ 3D (chặng M4, ADR-0014): đổi kiểu, cao cột, dài dầm, cao độ đỉnh sàn — đặt việc sửa đang chờ của mini panel
    /// (lệnh <c>TPA_COLUMN_QUICKEDIT</c> / <c>TPA_BEAM_QUICKEDIT</c> / <c>TPA_SLAB_QUICKEDIT</c>) cho đúng handle.
    /// </summary>
    internal sealed class ComponentElementEditor : IElementEditor
    {
        public IReadOnlyCollection<string> Kinds { get; } = new[] { BimKinds3d.Column, BimKinds3d.Beam, BimKinds3d.Slab };

        public string? Prepare(BimEdit edit, out string message)
        {
            message = "thông số này chưa sửa được từ 3D.";
            bool number = edit.TryNumber(out double value);
            switch (edit.Kind)
            {
                case BimKinds3d.Column:
                {
                    var patch = new ColumnQuickPatch();
                    if (edit.Key == BimEditKeys.Type)
                    {
                        patch.TypeId = edit.Value;
                    }
                    else if (edit.Key == BimEditKeys.Height && number && value >= 100)
                    {
                        patch.HeightByLevel = false;
                        patch.Height = value;
                    }
                    else
                    {
                        return null;
                    }

                    ComponentsRuntime.PendingColumnPatch = patch;
                    ComponentsRuntime.ForcedHandles = new[] { edit.Handle };
                    return ComponentCommandNames.ColumnQuickEdit;
                }

                case BimKinds3d.Beam:
                {
                    var patch = new BeamQuickPatch();
                    if (edit.Key == BimEditKeys.Type)
                    {
                        patch.TypeId = edit.Value;
                    }
                    else if (edit.Key == BimEditKeys.Length && number && value >= 100)
                    {
                        patch.Length = value;
                    }
                    else
                    {
                        return null;
                    }

                    ComponentsRuntime.PendingBeamPatch = patch;
                    ComponentsRuntime.ForcedHandles = new[] { edit.Handle };
                    return ComponentCommandNames.BeamQuickEdit;
                }

                case BimKinds3d.Slab:
                {
                    var patch = new SlabQuickPatch();
                    if (edit.Key == BimEditKeys.Type)
                    {
                        patch.TypeId = edit.Value;
                    }
                    else if (edit.Key == BimEditKeys.TopElevation && number)
                    {
                        patch.TopByLevel = false;
                        patch.TopElevation = value;
                    }
                    else
                    {
                        return null;
                    }

                    ComponentsRuntime.PendingSlabPatch = patch;
                    ComponentsRuntime.ForcedHandles = new[] { edit.Handle };
                    return ComponentCommandNames.SlabQuickEdit;
                }
            }

            return null;
        }
    }
}
