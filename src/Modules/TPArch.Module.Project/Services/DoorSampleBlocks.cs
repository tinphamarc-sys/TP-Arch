using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Walls;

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

        /// <summary>Chữ mẫu cửa: tâm chữ = điểm canh giữa, cao / góc như mẫu, layer chữ ⚙; nhiều dòng → MText.</summary>
        private void DoorText(BlockTableRecord record, DeployDoorText note)
        {
            if (string.IsNullOrWhiteSpace(note.Text) || note.Height <= 0)
            {
                return;
            }

            ObjectId layer = DeployLayer(DeployLayers.Text);
            if (note.Text.IndexOf('\n') >= 0)
            {
                var paragraph = new MText
                {
                    Contents = note.Text.Replace("\r", string.Empty).Replace("\n", "\\P"),
                    TextHeight = note.Height,
                    Attachment = AttachmentPoint.MiddleCenter,
                    Location = note.Center.ToPoint3d(),
                    Rotation = note.Angle,
                };
                Add(record, paragraph, layer);
                return;
            }

            var text = new DBText
            {
                TextString = note.Text,
                Height = note.Height,
                Rotation = note.Angle,
                HorizontalMode = TextHorizontalMode.TextCenter,
                VerticalMode = TextVerticalMode.TextVerticalMid,
            };
            Add(record, text, layer);
            text.AlignmentPoint = note.Center.ToPoint3d();
            text.AdjustAlignment(_db);
        }

        /// <summary>Bảng cửa (spec project/door-board.md B2): chèn block mẫu ở toạ độ bản vẽ — cùng định nghĩa với cửa trên mặt đứng / mặt bằng triển khai.</summary>
        internal Entity? InsertSampleDoor(BlockTableRecord space, DeployDoorBlock door, double scale) => DoorInsert(space, door, Vector2.Zero, scale);

        /// <summary>
        /// Block mẫu mặt đứng / mặt cắt cho cửa kéo ra từ ô mẫu trên mini panel cửa (module Tường qua <see cref="DoorViewBlocks"/>, 14/12): CÙNG định nghĩa với hình triển khai / bảng cửa
        /// cùng mã + cỡ; ghi mã cửa nguồn để sửa BEDIT đọc lại được (block bảng cửa dựng trước chưa có nguồn).
        /// </summary>
        internal ObjectId ViewDoorBlock(DoorViewBlockRequest request)
        {
            DeployDoorBlock Drawn(bool cut) => RoomDeployRules.SampleDoorBlock(request.Code, request.View, request.Sample, request.Width, request.Height, Vector2.Zero,
                new DeploySource("opening", request.OpeningId), request.Mirror, cut, request.SectionDepth);
            DeployDoorBlock door = Drawn(request.Cut);
            request.MirroredContent = door.MirroredContent;

            // Block cùng tên + cùng NỘI DUNG đã có (hình triển khai dựng theo tỷ lệ của bộ) → dùng nguyên, không dựng lại theo tỷ lệ bản vẽ (block dùng chung — đổi là đổi mọi hình). Bảng cửa và hình cắt
            // vẽ cùng mẫu chỉ khác nét thấy / nét cắt: cũng dùng nguyên.
            ObjectId id = ToolBlocks.Find(_tr, _db, door.Name);
            string made = id.IsNull ? string.Empty : ((BlockTableRecord)_tr.GetObject(id, OpenMode.ForRead)).Comments ?? string.Empty;
            bool Has(DeployDoorBlock content) => made.IndexOf("#" + SectionBlockRules.DoorContentHash(content) + "-", StringComparison.Ordinal) >= 0;
            if (id.IsNull || !(Has(door) || (request.View == DoorViewKind.Section && Has(Drawn(!request.Cut)))))
            {
                id = EnsureDoorBlock(door, _settings.DrawingScale > 0 ? _settings.DrawingScale : 100);
            }

            request.Warnings.AddRange(Warnings);
            Warnings.Clear();
            if (!id.IsNull)
            {
                DoorBlockRecords.SetSource(_tr, (BlockTableRecord)_tr.GetObject(id, OpenMode.ForRead), request.OpeningId);
            }

            return id;
        }

        /// <summary>Layer theo vai trò triển khai (bảng layer ⚙ Tiêu chuẩn trước) — cho lệnh ngoài hình triển khai dùng cùng layer.</summary>
        internal ObjectId LayerFor(string role) => DeployLayer(role);

        private ObjectId EnsureDoorBlock(DeployDoorBlock door, double scale)
        {
            bool dynamic = door.Dynamic != null && ((BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead)).Has(door.Dynamic.Block);
            string marker = SectionBlockRules.DoorContentHash(door) + "-" + Math.Round(scale).ToString(CultureInfo.InvariantCulture) + (dynamic ? "-y" : string.Empty)
                + "-" + TPArch.Core.Walls.DoorSamples.BlockStyleVersion; // đổi cách vẽ nét → block cũ tạo lại
            var info = new DoorBlockInfo { View = door.View, OpeningId = door.Source.Id ?? string.Empty, Width = door.Width, Height = door.Height, Mirror = door.MirroredContent };
            List<Entity>? capture = _capture;
            _capture = null; // nét trong định nghĩa block không phải nét rời của bộ
            try
            {
                return DoorBlockDefinitions.Ensure(_tr, _db, door.Name, marker, _doorBlocks, info, record =>
                {
                    // Mẫu block động (DV4): chèn chính block đó, tham số theo cỡ cửa; bản vẽ không có block → nét đã giãn.
                    if (dynamic && DoorDynamicSamples.Insert(_tr, _db, record, door.Dynamic!, DeployLayer(DeployLayers.Door), Warnings))
                    {
                        return;
                    }

                    foreach (DeployHatch hatch in door.Hatches)
                    {
                        Fill(record, hatch, Vector2.Zero, scale); // hatch trước → nằm dưới nét
                    }

                    foreach (DeployPolyline polyline in door.Polylines)
                    {
                        Entity stroke = Styled(Stroke(record, Poly(polyline, Vector2.Zero), polyline.Kind, scale, polyline.LayerRole), polyline);
                        if (polyline.Kind == DeployStroke.Hidden && polyline.Line is null)
                        {
                            // Nét hướng mở / nét khuất của cửa: gạch dày theo cỡ cửa (10/12 "nét hướng mở bị thưa"); kiểu nét riêng của mẫu (polyline.Line) giữ như người dùng chọn.
                            LayerLinetypeScales.Set(_tr, stroke, TPArch.Core.Walls.DoorSamples.SwingLinetypeScale(scale));
                            if (stroke is Polyline curve)
                            {
                                curve.Plinegen = true; // mẫu nét chạy liền qua đỉnh gãy của nét hướng mở
                            }
                        }
                    }

                    foreach (DeployDoorText note in door.Texts)
                    {
                        DoorText(record, note); // chữ của người dùng trong mẫu (10/12)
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
