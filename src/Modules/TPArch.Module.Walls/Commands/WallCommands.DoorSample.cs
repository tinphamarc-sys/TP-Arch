using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Sections;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Sections;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.UI.State;
using SectionType = TPArch.Core.Sections.SectionType;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// <c>TPA_OPENING_SAMPLE</c> — mẫu 3 mặt của cửa TOOL VẼ (spec <c>docs/specs/walls/door-views.md</c>) từ ô mẫu trên mini panel cửa: quét nét mẫu một mặt / bỏ mẫu một mặt /
    /// đổi vị trí trong tường. Cửa theo KIỂU → ghi vào kiểu + mọi cửa cùng kiểu trong bản vẽ (câu 1: Đồng bộ); cửa thông số riêng → chỉ cửa này. Một lệnh = một bước UNDO.
    /// Mặt bằng: ký hiệu cửa vẽ theo mẫu (<c>OpeningSymbolGeometry</c>); mặt đứng / mặt cắt: bộ triển khai tự vẽ lại theo mô hình, cửa vẽ rời cùng mã đổi thân theo (25/12).
    /// </summary>
    public sealed partial class WallCommands
    {

        [CommandMethod(WallCommandNames.OpeningSample, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void OpeningSampleCommand()
        {
            Run("mẫu cửa", (doc, ed, settings) =>
            {
                DoorSampleRequest? request = WallsRuntime.PendingDoorSample;
                WallsRuntime.PendingDoorSample = null;
                WallEditSession session = WallsRuntime.Session;
                if (request is null || !session.IsEditingOpening || !ReferenceEquals(session.OpeningOwner, doc))
                {
                    return;
                }

                long wallHandle = session.OpeningWallHandle;
                string openingId = session.OpeningId ?? string.Empty;
                DoorSample? sample = null;
                bool pick = !request.Clear && request.Placement is null && request.Transform is null && request.LibraryModelId is null && request.View.Length > 0;
                OpeningStyle? library = request.LibraryModelId is string modelId ? WallsRuntime.Library.Load().Find(modelId)?.Style?.Clone() : null;
                if (request.LibraryModelId != null && library is null)
                {
                    ed.WriteMessage("\nTP-Arch: mẫu thư viện không còn.");
                    return;
                }
                if (pick)
                {
                    sample = DoorSamplePicker.Pick(ed, request.View);
                    if (sample is null)
                    {
                        return;
                    }
                }

                Database db = doc.Database;
                var warnings = new List<string>();
                int updated = 0;
                string scope = string.Empty;
                Wall? owner = null;
                WallOpening? target = null;
                bool free = session.OpeningFree;
                ObjectId freeId = ObjectId.Null;
                FreeDoor? freeTarget = null;
                var renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    List<WallItem> walls = WallSelection.All(tr, db, warnings).Concat(NestedDoors.BlockWalls(tr, db, warnings)).ToList(); // + block thường (14/12: cùng mã = một block)
                    WallItem? item = free ? null : walls.FirstOrDefault(i => i.Id.Handle.Value == wallHandle);
                    if (!free && item is null && db.TryGetObjectId(new Handle(wallHandle), out ObjectId nestedId) && WallSelection.TryRead(tr, nestedId, warnings) is WallItem nested)
                    {
                        walls.Add(item = nested); // cửa trong block thường (14/12 — kéo cửa từ mọi nơi): ngoài phạm vi All (Model + block nhóm)
                    }

                    WallOpening? opening = item?.Wall.Openings.FirstOrDefault(o => o.Id == openingId);
                    if (free && db.TryGetObjectId(new Handle(wallHandle), out freeId) && FreeDoorEntities.Read(tr, freeId) is FreeDoor picked)
                    {
                        opening = picked.Opening; // cửa tự do (10/12): cùng luật mẫu — theo kiểu thì đổi cả kiểu, riêng thì chỉ cửa này
                    }

                    if (opening is null || (item is null && !free))
                    {
                        return;
                    }

                    List<DoorType> types = DoorTypeStore.Read(tr, db, settings, out _);
                    DoorType? type = opening.TypeId.Length > 0 ? DoorTypeRules.Find(types, opening.TypeId) : null;
                    if (sample != null)
                    {
                        sample.ForWidth = type?.Width ?? opening.Width; // cửa cùng cỡ kiểu → block gốc <Mã>_CUA_<mã>_<mặt>; cỡ khác → hậu tố cỡ
                        sample.ForHeight = type?.Height ?? opening.Height;
                    }

                    void Apply(OpeningStyle style)
                    {
                        if (library != null)
                        {
                            style.Samples = library.Clone().Samples; // mẫu thư viện: đủ 3 mặt + vị trí trong tường
                            style.DepthPlacement = library.DepthPlacement;
                        }
                        else if (request.Placement != null)
                        {
                            DoorSamples.Place(style, request.Placement); // bỏ khoảng trống mẫu → Phía mở sát mặt (10/12)
                        }
                        else if (request.Transform != null)
                        {
                            if (style.Sample(request.View) is DoorSample existing)
                            {
                                style.SetSample(request.View, DoorSamples.Transformed(existing, request.Transform)); // xoay / lật, không chọn lại (30/11)
                            }
                        }
                        else
                        {
                            style.SetSample(request.View, request.Clear ? null : sample);
                        }

                        style.Normalize();
                    }

                    if (type != null)
                    {
                        int place = SectionType.Of(type, null).Place;
                        Apply(type.Style);
                        DoorTypeStore.Write(tr, db, types);
                        updated += SectionDoors.UseSample(tr, db, settings, type, place, warnings);
                        scope = $" (mọi cửa {type.Code})";
                    }
                    else
                    {
                        scope = " (chỉ cửa này — không theo kiểu)";
                    }

                    foreach (WallItem each in walls)
                    {
                        int count = 0;
                        foreach (WallOpening o in each.Wall.Openings.Where(o => type != null ? o.TypeId == type.Id : !free && each == item && o.Id == opening.Id))
                        {
                            o.Style ??= new OpeningStyle();
                            Apply(o.Style);
                            if (request.Placement != null && each == item && o.Id == openingId)
                            {
                                o.Depth = null; // bấm nút vị trí trên cửa đã dời tay → về đúng nút (10/12)
                            }

                            count++;
                        }

                        if (count == 0)
                        {
                            continue;
                        }

                        r.Update((Entity)tr.GetObject(each.Id, OpenMode.ForWrite, false, true), each.Wall);
                        updated += count;
                        if (each == item)
                        {
                            owner = each.Wall;
                            target = each.Wall.Openings.FirstOrDefault(o => o.Id == openingId);
                        }
                    }

                    List<(ObjectId Id, FreeDoor Door)> frees = FreeDoorEntities.All(tr, db).Concat(NestedDoors.BlockFreeDoors(tr, db)).ToList();
                    if (free && !freeId.IsNull && !frees.Any(f => f.Id == freeId) && FreeDoorEntities.Read(tr, freeId) is FreeDoor nestedFree)
                    {
                        frees.Add((freeId, nestedFree)); // cửa tự do trong block thường (14/12)
                    }

                    foreach ((ObjectId id, FreeDoor door) in frees)
                    {
                        if (type != null ? door.Opening.TypeId != type.Id : id != freeId)
                        {
                            continue;
                        }

                        door.Opening.Style ??= new OpeningStyle();
                        Apply(door.Opening.Style);
                        if (request.Placement != null && id == freeId)
                        {
                            door.Opening.Depth = null;
                        }

                        var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                        r.RenderFreeDoor(reference.OwnerId, door, reference, Vector2.Zero, 0);
                        updated++;
                        if (id == freeId)
                        {
                            freeTarget = door;
                        }
                    }
                });

                if (free)
                {
                    if (freeTarget is null)
                    {
                        session.EndOpeningEdit();
                        WallsRuntime.DoorPanel?.Hide();
                        ed.WriteMessage("\nTP-Arch: cửa đang chọn không còn trong bản vẽ.");
                        return;
                    }

                    WallsRuntime.DoorTypes?.Refresh();
                    ed.WriteMessage($"\nTP-Arch: mẫu cửa{scope} — vẽ lại {updated} cửa.");
                    PrintWarnings(ed, warnings.Concat(renderer.Warnings));
                    SelectDoor(ed, db, freeId);
                    WallsRuntime.DoorPanel?.ShowEdit(freeTarget.Opening);
                    return;
                }

                if (owner is null || target is null)
                {
                    session.EndOpeningEdit();
                    WallsRuntime.DoorPanel?.Hide();
                    ed.WriteMessage("\nTP-Arch: cửa đang chọn không còn trong bản vẽ.");
                    return;
                }

                WallsRuntime.DoorTypes?.Refresh();
                string what = library != null ? "mẫu thư viện"
                    : request.Placement != null ? "vị trí mẫu trong tường"
                    : request.Transform != null ? "xoay / lật mẫu " + DoorSamplePicker.Label(request.View)
                    : request.Clear ? "bỏ mẫu " + DoorSamplePicker.Label(request.View)
                    : $"mẫu {DoorSamplePicker.Label(request.View)} {sample!.Width:0} × {(request.View == DoorViewKind.Plan ? sample.Depth : sample.Height):0}";
                ed.WriteMessage($"\nTP-Arch: {what}{scope} — vẽ lại {updated} cửa.");
                TPArch.UI.Feedback.Toasts.Success(what + scope, "door.sample");
                PrintWarnings(ed, warnings.Concat(renderer.Warnings));
                ReselectDoor(ed, db, owner, openingId);
                WallsRuntime.DoorPanel?.ShowEdit(target, owner);
            });
        }
    }
}
