using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Cửa theo mẫu trên hình triển khai (spec walls/door-views.md, chặng DV2): block có tên <c>&lt;Mã dự án&gt;_CUA_&lt;mã cửa&gt;_MD / _MC</c> — mọi cửa cùng mã + cỡ dùng chung
    /// MỘT định nghĩa (câu 1), đối tác sửa bằng BEDIT. Định nghĩa chỉ vẽ lại khi nội dung tool sinh ra đổi (dấu nội dung ở Comments) — sửa tay trong block được giữ.
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        private const string DoorBlockComment = "TP-Arch: cửa theo mẫu (mặt đứng / mặt cắt) — sửa bằng BEDIT; đổi mẫu trên mini panel cửa thì tool vẽ lại.";

        /// <summary>Định nghĩa đã xét trong giao dịch này (tên thật → dấu nội dung): nhiều cửa cùng block không dựng lại nhiều lần.</summary>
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
            string marker = "#" + SectionBlockRules.DoorContentHash(door) + "-" + Math.Round(scale).ToString(CultureInfo.InvariantCulture);

            // Cùng tên mà lần vẽ này đã dựng nội dung KHÁC (cửa cùng mã khác cỡ, ô Riêng…) → tên phụ _2, _3… — không ghi đè hình của cửa vừa vẽ.
            string name = door.Name;
            for (int k = 2; k < 50; k++)
            {
                if (!_doorBlocks.TryGetValue(ToolBlocks.Real(_tr, _db, name), out string? claimed) || claimed == marker)
                {
                    break;
                }

                name = door.Name + "_" + k.ToString(CultureInfo.InvariantCulture);
            }

            string real = ToolBlocks.Real(_tr, _db, name);
            ObjectId id = ToolBlocks.Find(_tr, _db, name);
            if (!id.IsNull && _doorBlocks.TryGetValue(real, out string? done) && done == marker)
            {
                return id;
            }

            List<Entity>? capture = _capture;
            _capture = null; // nét trong định nghĩa block không phải nét rời của bộ
            try
            {
                BlockTableRecord record;
                if (!id.IsNull)
                {
                    record = (BlockTableRecord)_tr.GetObject(id, OpenMode.ForRead);
                    if ((record.Comments ?? string.Empty).EndsWith(marker, StringComparison.Ordinal))
                    {
                        _doorBlocks[real] = marker; // nội dung tool sinh ra không đổi → giữ (kể cả chỗ đối tác sửa trong block)
                        return id;
                    }

                    record.UpgradeOpen();
                    foreach (ObjectId old in record)
                    {
                        if (!old.IsErased)
                        {
                            _tr.GetObject(old, OpenMode.ForWrite, false, true).Erase();
                        }
                    }
                }
                else
                {
                    id = ToolBlocks.Create(_tr, _db, name, DoorBlockComment);
                    record = (BlockTableRecord)_tr.GetObject(id, OpenMode.ForWrite);
                }

                foreach (DeployHatch hatch in door.Hatches)
                {
                    Fill(record, hatch, Vector2.Zero, scale); // hatch trước → nằm dưới nét
                }

                foreach (DeployPolyline polyline in door.Polylines)
                {
                    Styled(Stroke(record, Poly(polyline, Vector2.Zero), polyline.Kind, scale, polyline.LayerRole), polyline);
                }

                record.Comments = DoorBlockComment + " " + marker;
                _doorBlocks[real] = marker;
                return id;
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
