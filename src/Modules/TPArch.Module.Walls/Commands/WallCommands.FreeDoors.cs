using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Cửa tự do (người dùng chốt 10/12 — spec <c>docs/specs/project/normalize.md</c> "Cửa tự do"): block cửa tool đứng riêng, không thuộc tường (Core <see cref="FreeDoor"/>).
    /// Sửa bằng CÙNG mini panel Cửa (<c>TPA_OPENING_QUICKEDIT</c>): đổi kiểu, lật bản lề / phía mở, xóa; mẫu 3 mặt qua <c>TPA_OPENING_SAMPLE</c>; đổi kiểu ở bảng kiểu cửa → cửa
    /// tự do cùng kiểu vẽ lại. Chỗ / góc / lật do người dùng đặt (MOVE, ROTATE, MIRROR) luôn giữ — vẽ lại chỉ thay hình trong block.
    /// </summary>
    public sealed partial class WallCommands
    {
        /// <summary>Áp một thay đổi của mini panel lên cửa tự do đang chọn (trong lệnh <c>TPA_OPENING_QUICKEDIT</c> — một bước UNDO).</summary>
        private static void FreeDoorQuickEdit(Document doc, Editor ed, ProjectSettings settings, DoorQuickPatch patch)
        {
            WallEditSession session = WallsRuntime.Session;
            Database db = doc.Database;
            ObjectId id = ObjectId.Null;
            FreeDoor? door = db.TryGetObjectId(new Handle(session.OpeningWallHandle), out id) && !id.IsErased ? db.Run(tr => FreeDoorEntities.Read(tr, id)) : null;
            if (door is null)
            {
                session.EndOpeningEdit();
                WallsRuntime.DoorPanel?.Hide();
                ed.WriteMessage("\nTP-Arch: cửa đang chọn không còn trong bản vẽ.");
                return;
            }

            WallOpening opening = door.Opening;
            if (patch.Construction != null)
            {
                WriteConstruction(db, ed, opening, patch.Construction); // theo mã, không vẽ lại cửa
                if (!patch.WithOther)
                {
                    return;
                }
            }

            if (patch.Delete)
            {
                int keptLines = 0;
                db.Run(tr =>
                {
                    keptLines = RawDoorCutter.BeforeErase(tr, db, id); // cửa trên nét CAD → nét liền lại
                    tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
                });
                if (keptLines > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: giữ {keptLines} nét tường bạn đã sửa (không nối lại).");
                }

                UpdateSchedules(db, settings);
                session.EndOpeningEdit();
                WallsRuntime.DoorPanel?.Hide();
                ed.WriteMessage($"\nTP-Arch: đã xóa {Label(opening)}.");
                return;
            }

            var warnings = new List<string>();
            if (patch.TypeId != null)
            {
                DoorType? type = DoorTypeRules.Find(WallsRuntime.DoorTypes?.Types, patch.TypeId);
                if (type is null)
                {
                    ed.WriteMessage("\nTP-Arch: kiểu cửa không còn trong bản vẽ.");
                    return;
                }

                DoorBlocks.EnsureFor(db, WallsRuntime.Library, type.Style, warnings);
                DoorTypeRules.ApplyTo(type, opening, 0);
            }

            if ((patch.FlipHinge || patch.FlipSwing) && !FreeDoors.IsPlan(door))
            {
                // Hình mặt đứng / mặt cắt kéo ra từ ô mẫu (14/12): lật = MIRROR bản chèn quanh trục đứng qua giữa hình (dữ liệu cửa giữ — hình là block mẫu chung của mã).
                db.Run(tr =>
                {
                    var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite);
                    Extents3d box = reference.GeometricExtents;
                    Point3d middle = box.MinPoint + ((box.MaxPoint - box.MinPoint) / 2);
                    Vector3d up = Vector3d.YAxis.RotateBy(reference.Rotation, Vector3d.ZAxis);
                    reference.TransformBy(Matrix3d.Mirroring(new Plane(middle, up.CrossProduct(Vector3d.ZAxis)))); // như MIRROR: đối xứng qua mặt phẳng đứng (Line3d = xoay 180° trong 3D → úp mặt)
                    TPArch.Cad.AutoCAD.Interop.Fingerprints.Stamp(tr, reference, OpeningObjects.BimId(door.Opening), TPArch.Core.Interop.BimKinds.Door); // tool vừa lật — không coi là sửa tay
                });
                ed.SetImpliedSelection(new[] { id });
                return;
            }

            if (patch.FlipHinge)
            {
                opening.Hinge = opening.Hinge == OpeningHinge.Start ? OpeningHinge.End : OpeningHinge.Start;
            }

            if (patch.FlipSwing)
            {
                opening.Swing = opening.Swing == OpeningSwing.Left ? OpeningSwing.Right : OpeningSwing.Left;
            }

            if (patch.JambCoat.HasValue)
            {
                opening.NoJambCoat = !patch.JambCoat.Value;
            }

            if (patch.LintelTop.HasValue)
            {
                opening.LintelTop = patch.LintelTop.Value;
            }

            if (patch.LintelBottom.HasValue)
            {
                opening.LintelBottom = patch.LintelBottom.Value;
            }

            WallRenderer renderer = Render(db, settings, r =>
            {
                Transaction tr = db.TransactionManager.TopTransaction;
                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                r.RenderFreeDoor(reference.OwnerId, door, reference, Vector2.Zero, 0);
                RawDoorCutter.Refresh(tr, db, r, id); // cửa trên nét CAD đổi rộng → cắt lại chỗ hở
            });
            PrintWarnings(ed, warnings.Concat(renderer.Warnings));
            UpdateSchedules(db, settings);
            ed.SetImpliedSelection(new[] { id });
            WallsRuntime.DoorPanel?.ShowEdit(opening);
        }

        /// <summary>Cửa tự do theo các kiểu vừa đổi (bảng kiểu cửa) → áp kiểu + vẽ lại hình trong block (giữ chỗ). Trả số cửa đã vẽ lại.</summary>
        private static int UpdateFreeDoors(Transaction tr, Database db, WallRenderer renderer, IReadOnlyCollection<DoorType> changed, ObjectId skip = default)
        {
            int count = 0;
            foreach ((ObjectId id, FreeDoor door) in FreeDoorEntities.All(tr, db).Concat(NestedDoors.BlockFreeDoors(tr, db))) // + block thường (14/12)
            {
                DoorType? type = id == skip ? null : changed.FirstOrDefault(t => t.Id == door.Opening.TypeId); // skip: cửa tự do đang sửa — người gọi tự vẽ
                if (type is null || !DoorTypeRules.ApplyTo(type, door.Opening, 0))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                renderer.RenderFreeDoor(reference.OwnerId, door, reference, Vector2.Zero, 0);
                RawDoorCutter.Refresh(tr, db, renderer, id); // cửa trên nét CAD đổi rộng → cắt lại chỗ hở
                count++;
            }

            return count;
        }
    }
}
