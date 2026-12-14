using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// <c>TPA_DOOR_DRAG</c> — nhấn giữ ô mẫu Mặt bằng / Mặt đứng / Mặt cắt trên mini panel cửa rồi kéo ra bản vẽ (người dùng 14/12: "kéo được block cửa tự do ra, cửa này vẫn đúng
    /// là cửa của mã đó, chọn vào vẫn hiện minitab đồng bộ"; hỏi 3 câu — spec walls/door-views.md "Kéo cửa từ ô mẫu"): nhả chuột → cửa CÙNG mã theo con trỏ, bấm chỗ đặt (X xoay,
    /// L lật, bấm nhiều chỗ, Space xong). Mặt bằng = cửa tự do (Core <see cref="FreeDoor"/>); mặt đứng / mặt cắt = bản chèn block mẫu của mã (cùng block hình triển khai). Một lệnh =
    /// một bước UNDO.
    /// </summary>
    public sealed partial class WallCommands
    {
        [CommandMethod(WallCommandNames.DoorDrag, CommandFlags.UsePickSet | CommandFlags.Redraw)] // giữ chọn cửa vừa đặt → mini panel của nó
        public void DoorDrag()
        {
            Run("đặt cửa", (doc, ed, settings) =>
            {
                string view = WallsRuntime.PendingDoorDrag ?? DoorViewKind.Plan;
                WallsRuntime.PendingDoorDrag = null;
                WallEditSession session = WallsRuntime.Session;
                if (!session.IsEditingOpening || !ReferenceEquals(session.OpeningOwner, doc))
                {
                    ed.WriteMessage("\nTP-Arch: chọn một cửa trước, rồi nhấn giữ ô mẫu trên mini panel kéo ra bản vẽ.");
                    return;
                }

                Database db = doc.Database;
                ObjectId space = db.CurrentSpaceId;
                if (space != SymbolUtilityServices.GetBlockModelSpaceId(db))
                {
                    ed.WriteMessage("\nTP-Arch: kéo cửa ra Model (đang ở không gian giấy) — vào khung nhìn hoặc tab Model rồi kéo lại.");
                    return; // cửa tool chỉ quản lý trong Model (đếm, đồng bộ theo mã)
                }

                (WallOpening Opening, double Thickness, double Angle)? source = db.Run(tr => DragSource(tr, db, session, settings));
                if (!(source is (WallOpening opening, double thickness, double angle)))
                {
                    Lost(ed);
                    return;
                }

                if (view != DoorViewKind.Plan && opening.Style?.Sample(view) is null)
                {
                    ed.WriteMessage($"\nTP-Arch: cửa chưa có mẫu {ViewLabel(view)} — bấm ô đó để quét mẫu trước.");
                    return;
                }

                // Mặt bằng: góc như cửa gốc; mặt đứng / mặt cắt: đứng thẳng theo UCS.
                double rotation = view == DoorViewKind.Plan ? angle : UcsAngle(ed);
                FreeDoor template = FreeDoors.DragCopy(opening, thickness, view);
                template.Opening.Id = opening.Id; // block mẫu ghi cửa NGUỒN thật (BEDIT đọc lại được) — cửa đặt ra mỗi cái một mã riêng (DragCopy bên dưới)
                var warnings = new List<string>();
                ObjectId blockId = ObjectId.Null;
                Render(db, settings, r =>
                {
                    blockId = r.FreeDoorBlock(template);
                    warnings.AddRange(r.Warnings);
                });
                if (blockId.IsNull)
                {
                    PrintWarnings(ed, warnings);
                    return;
                }

                var jig = new FreeDoorJig(blockId, Point3d.Origin, rotation, false);
                ObjectId last = ObjectId.Null;
                FreeDoor? lastDoor = null;
                int placed = 0;
                try
                {
                    while (true)
                    {
                        PromptResult result = ed.Drag(jig);
                        if (result.Status == PromptStatus.Keyword)
                        {
                            if (result.StringResult == FreeDoorJig.KeywordRotate)
                            {
                                jig.Rotation += Math.PI / 2;
                            }
                            else if (result.StringResult == FreeDoorJig.KeywordFlip)
                            {
                                jig.Flipped = !jig.Flipped;
                            }

                            continue;
                        }

                        if (result.Status != PromptStatus.OK)
                        {
                            break; // Space / Enter = xong, Esc = thôi (cửa đã đặt giữ nguyên)
                        }

                        FreeDoor door = FreeDoors.DragCopy(template.Opening, template.Thickness, view); // mỗi chỗ một cửa (mã ô cửa riêng)
                        Point3d at = jig.Point;
                        double turn = jig.Rotation;
                        bool flipped = jig.Flipped;
                        ObjectId placedId = ObjectId.Null;
                        Render(db, settings, r =>
                        {
                            // Lật như MIRROR (cửa tự do đọc dấu tỷ lệ — bản lề sang đầu kia): đặt tỷ lệ −1 TRƯỚC thuộc tính + vân tay.
                            placedId = r.RenderFreeDoor(space, door, null, new TPArch.Core.Geometry.Vector2(at.X, at.Y), turn, flipped);
                            warnings.AddRange(r.Warnings);
                        });
                        if (!placedId.IsNull)
                        {
                            last = placedId;
                            lastDoor = door;
                            placed++;
                        }
                    }
                }
                finally
                {
                    jig.Reference.Dispose(); // bản chèn tạm của jig không thuộc bản vẽ
                }

                PrintWarnings(ed, warnings);
                if (placed == 0)
                {
                    return;
                }

                if (view == DoorViewKind.Plan)
                {
                    UpdateSchedules(db, settings); // cửa mặt bằng đếm vào bảng thống kê cửa
                }

                string code = DoorTypeRules.Find(WallsRuntime.DoorTypes?.Types, opening.TypeId)?.Code ?? opening.Name;
                string what = view == DoorViewKind.Plan ? "cửa" : "hình " + ViewLabel(view) + " cửa";
                ed.WriteMessage($"\nTP-Arch: đã đặt {placed} {what} {code}".TrimEnd() + " — cùng mã, Đồng bộ như cửa gốc.");
                TPArch.UI.Feedback.Toasts.Success($"Đã đặt {placed} {what} {code}".TrimEnd(), "door.drag");

                // Chọn cửa vừa đặt → mini panel cửa của nó (như bấm chọn).
                session.BeginOpeningEdit(doc, last.Handle.Value, lastDoor!.Opening.Id, OpeningTemplate.FromOpening(lastDoor.Opening),
                    (code.Length > 0 ? code + " " : string.Empty) + $"{lastDoor.Opening.Width:0}×{lastDoor.Opening.Height:0}", free: true);
                ed.SetImpliedSelection(new[] { last });
                WallsRuntime.DoorPanel?.ShowEdit(lastDoor.Opening);
            });
        }

        private static string ViewLabel(string view) => view == DoorViewKind.Section ? "mặt cắt" : view == DoorViewKind.Elevation ? "mặt đứng" : "mặt bằng";

        private static double UcsAngle(Editor ed)
        {
            Vector3d x = ed.CurrentUserCoordinateSystem.CoordinateSystem3d.Xaxis;
            return Math.Atan2(x.Y, x.X);
        }

        /// <summary>Cửa đang sửa trên mini panel: thông số (đã áp kiểu hiện tại — mẫu 3 mặt mới nhất), bề dày tường / khung, góc trên bản vẽ. Không còn → null.</summary>
        private static (WallOpening Opening, double Thickness, double Angle)? DragSource(Transaction tr, Database db, WallEditSession session, ProjectSettings settings)
        {
            if (!db.TryGetObjectId(new Handle(session.OpeningWallHandle), out ObjectId id) || id.IsErased)
            {
                return null;
            }

            WallOpening? opening;
            double thickness, angle;
            if (session.OpeningFree)
            {
                if (!(FreeDoorEntities.Read(tr, id) is FreeDoor door))
                {
                    return null;
                }

                opening = door.Opening.Clone();
                thickness = door.Thickness;
                angle = ((BlockReference)tr.GetObject(id, OpenMode.ForRead)).Rotation;
            }
            else
            {
                WallItem? item = WallSelection.TryRead(tr, id, new List<string>());
                WallOpening? found = item?.Wall.Openings.FirstOrDefault(o => o.Id == session.OpeningId);
                (TPArch.Core.Geometry.Vector2 Point, double Angle)? anchor = item is null || found is null ? null : OpeningObjects.Anchor(item.Wall, found);
                if (item is null || found is null || !anchor.HasValue)
                {
                    return null;
                }

                opening = found.Clone();
                thickness = item.Wall.Thickness;
                angle = anchor.Value.Angle;
            }

            DoorType? type = opening.TypeId.Length > 0 ? DoorTypeRules.Find(DoorTypeStore.Read(tr, db, settings, out _), opening.TypeId) : null;
            if (type != null)
            {
                DoorTypeRules.ApplyTo(type, opening, 0); // Đồng bộ: mẫu / cỡ theo kiểu hiện tại
            }

            return (opening, thickness, angle);
        }
    }
}
