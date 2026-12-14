using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Project;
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
                (string OpeningId, string View)? xref = DoorDrags.TakeXref(); // panel cửa xref ở file tổng (14/12 — "lấy cửa từ bất cứ chỗ nào")
                string view = xref?.View ?? WallsRuntime.PendingDoorDrag ?? DoorViewKind.Plan;
                WallsRuntime.PendingDoorDrag = null;
                if (view.Length == 0)
                {
                    view = DoorViewKind.Plan;
                }

                WallEditSession session = WallsRuntime.Session;
                if (xref is null && (!session.IsEditingOpening || !ReferenceEquals(session.OpeningOwner, doc)))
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

                bool pulled = false;
                DragFrom? source = db.Run(tr => xref is (string OpeningId, string _) x ? XrefDragSource(tr, db, x.OpeningId, settings, out pulled) : DragSource(tr, db, session, settings));
                if (source is null)
                {
                    if (xref != null)
                    {
                        ed.WriteMessage("\nTP-Arch: cửa không còn trong xref (xref đã gỡ / tải lại?) — bấm lại cửa rồi kéo.");
                        return;
                    }

                    Lost(ed);
                    return;
                }

                WallOpening opening = source.Opening;
                double thickness = source.Thickness;
                double angle = source.Angle;
                if (pulled)
                {
                    // Cửa xref đã sửa riêng trong file xref: kiểu ở file tổng theo cửa xref (nối mã 2 chiều) → cửa cùng kiểu đã có ở file tổng vẽ lại theo.
                    var pullWarnings = new List<string>();
                    int followed = 0;
                    string typeCode = opening.Name;
                    Render(db, settings, r =>
                    {
                        Transaction tr = db.TransactionManager.TopTransaction;
                        DoorType? type = DoorTypeRules.Find(DoorTypeStore.Read(tr, db, settings, out _), opening.TypeId);
                        if (type != null)
                        {
                            var list = new[] { type };
                            typeCode = type.Code;
                            followed += ApplyTypeChanges(tr, r, WallSelection.All(tr, db, pullWarnings).Concat(NestedDoors.BlockWalls(tr, db, pullWarnings)), list, pullWarnings);
                            followed += UpdateFreeDoors(tr, db, r, list, ObjectId.Null);
                        }

                        pullWarnings.AddRange(r.Warnings);
                    });
                    PrintWarnings(ed, pullWarnings);
                    ed.WriteMessage($"\nTP-Arch: kiểu {typeCode} lấy theo cửa xref" + (followed > 0 ? $" — {followed} cửa cùng kiểu trong file đổi theo." : "."));
                    WallsRuntime.DoorTypes?.Refresh();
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

                var jig = new FreeDoorJig(blockId, Point3d.Origin, rotation, view == DoorViewKind.Plan && source.Mirrored); // cửa gốc lật (MIRROR / block chèn lật) → bản kéo ra lật như vậy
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

        /// <summary>Nguồn kéo: thông số cửa (đã áp kiểu — mẫu 3 mặt mới nhất), bề dày tường / khung, góc + lật trên bản vẽ.</summary>
        private sealed class DragFrom
        {
            public DragFrom(WallOpening opening, double thickness, double angle, bool mirrored)
            {
                Opening = opening;
                Thickness = thickness;
                Angle = angle;
                Mirrored = mirrored;
            }

            public WallOpening Opening { get; }

            public double Thickness { get; }

            public double Angle { get; }

            public bool Mirrored { get; }
        }

        /// <summary>
        /// Cửa đang sửa trên mini panel (trong Model hoặc nằm trong block — góc / lật qua bản chèn block, 14/12). Không còn → null.
        /// </summary>
        private static DragFrom? DragSource(Transaction tr, Database db, WallEditSession session, ProjectSettings settings)
        {
            if (!db.TryGetObjectId(new Handle(session.OpeningWallHandle), out ObjectId id) || id.IsErased)
            {
                return null;
            }

            WallOpening? opening;
            double thickness, angle;
            bool mirrored;
            if (session.OpeningFree)
            {
                if (!(FreeDoorEntities.Read(tr, id) is FreeDoor door))
                {
                    return null;
                }

                opening = door.Opening.Clone();
                thickness = door.Thickness;
                Matrix3d own = ((BlockReference)tr.GetObject(id, OpenMode.ForRead)).BlockTransform;
                angle = NestedDoors.WorldAngle(tr, db, id, 0, own, session.OpeningPin, out mirrored);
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
                angle = NestedDoors.WorldAngle(tr, db, id, anchor.Value.Angle, Matrix3d.Identity, session.OpeningPin, out mirrored);
            }

            DoorType? type = opening.TypeId.Length > 0 ? DoorTypeRules.Find(DoorTypeStore.Read(tr, db, settings, out _), opening.TypeId) : null;
            if (type != null)
            {
                DoorTypeRules.ApplyTo(type, opening, 0); // Đồng bộ: mẫu / cỡ theo kiểu hiện tại
            }

            return new DragFrom(opening, thickness, angle, mirrored);
        }

        /// <summary>
        /// Cửa xref <paramref name="openingId"/> (mã ở file tổng, đã áp sửa đang chờ — 14/12 "lấy cửa từ bất cứ chỗ nào"): cửa kéo ra là cửa tự do của FILE TỔNG mang CÙNG mã kiểu
        /// (Core <see cref="XrefDoorLinks.Resolve"/> — chưa có kiểu thì chép sang; file xref sửa riêng → kiểu file tổng theo cửa xref, <paramref name="pulled"/>). Không còn → null.
        /// </summary>
        private static DragFrom? XrefDragSource(Transaction tr, Database db, string openingId, ProjectSettings settings, out bool pulled)
        {
            pulled = false;
            foreach (XrefModel model in XrefModels.Read(tr, db))
            {
                foreach (Wall wall in model.DoorWalls)
                {
                    WallOpening? placed = wall.Openings.FirstOrDefault(o => o.Id == openingId);
                    if (placed is null)
                    {
                        continue;
                    }

                    if (!(OpeningObjects.Anchor(wall, placed) is (TPArch.Core.Geometry.Vector2 _, double angle)))
                    {
                        return null;
                    }

                    WallOpening opening = placed.Clone();
                    opening.Id = model.RawId(placed.Id);
                    List<DoorType> types = DoorTypeStore.Read(tr, db, settings, out _);
                    DoorType? type = XrefDoorLinks.Resolve(opening, types, out bool changed);
                    if (changed)
                    {
                        DoorTypeStore.Write(tr, db, types, linkXref: false); // kiểu lấy THEO xref: không ghi chờ ngược lại cho xref
                        pulled = true;
                    }

                    if (type != null)
                    {
                        DoorTypeRules.ApplyTo(type, opening, 0);
                    }

                    return new DragFrom(opening, wall.Thickness, angle, false); // tường xref đã đổi sang toạ độ file tổng (góc theo bản chèn xref)
                }
            }

            return null;
        }
    }
}
