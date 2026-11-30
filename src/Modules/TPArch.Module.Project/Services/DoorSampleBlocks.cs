using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Cửa theo mẫu trên mặt đứng / mặt cắt triển khai (spec walls/door-views.md, DV2): block <c>&lt;Mã dự án&gt;_CUA_&lt;mã cửa&gt;_MD / _MC</c> — mọi cửa cùng mã + cỡ dùng chung MỘT
    /// định nghĩa (câu 1), đối tác sửa bằng BEDIT (<see cref="DoorBlockDefinitions"/>).
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        /// <summary>Định nghĩa đã xét trong giao dịch này (tên thật → dấu nội dung).</summary>
        private readonly Dictionary<string, string> _doorBlocks = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Bản chèn block cửa theo mẫu tại chỗ của nó trong hình (gốc hình <paramref name="o"/>); lật X khi cửa lật.</summary>
        private Entity? DoorInsert(BlockTableRecord space, DeployDoorBlock door, Vector2 o, double scale)
        {
            ObjectId blockId = EnsureDoorBlock(door, scale);
            if (blockId.IsNull)
            {
                return null;
            }

            var reference = new BlockReference((door.Position + o).ToPoint3d(), blockId)
            {
                ScaleFactors = new Scale3d(door.Mirror ? -1 : 1, 1, 1),
            };
            return Append(space, reference, DeployLayer(DeployLayers.Door));
        }

        private ObjectId EnsureDoorBlock(DeployDoorBlock door, double scale)
        {
            string marker = SectionBlockRules.DoorContentHash(door) + "-" + Math.Round(scale).ToString(CultureInfo.InvariantCulture);
            List<Entity>? capture = _capture;
            _capture = null; // nét trong định nghĩa block không phải nét rời của bộ
            try
            {
                return DoorBlockDefinitions.Ensure(_tr, _db, door.Name, marker, _doorBlocks, record =>
                {
                    foreach (DeployHatch hatch in door.Hatches)
                    {
                        Fill(record, hatch, Vector2.Zero, scale); // hatch trước → nằm dưới nét
                    }

                    foreach (DeployPolyline polyline in door.Polylines)
                    {
                        Styled(Stroke(record, Poly(polyline, Vector2.Zero), polyline.Kind, scale, polyline.LayerRole), polyline);
                    }
                });
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Block cửa theo mẫu " + door.Name, ex);
                Warnings.Add($"Cửa {door.Name}: chưa tạo được block mẫu ({ex.ErrorStatus}) — vẽ lại bằng ⟳.");
                return ObjectId.Null;
            }
            finally
            {
                _capture = capture;
            }
        }
    }
}
