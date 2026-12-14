using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Shortcuts;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.Module.Walls.ViewModels;
using TPArch.Module.Walls.Views;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Lệnh lỗ mở / cửa (P2). Spec: docs/specs/walls/opening.md
    /// Cửa nằm trong dữ liệu tường → mỗi thay đổi = sửa Wall.Openings rồi vẽ lại tường (một transaction).
    /// </summary>
    public sealed partial class WallCommands
    {
        /// <summary>
        /// Đặt cửa kiểu Revit: bảng "Thông tin cửa" giữa màn hình → rê cửa trên tường (hình cửa + kích thước tạm tới nách,
        /// hút giữa, Space / mũi tên lật) → bấm để đặt, lặp tới Enter / ESC.
        /// </summary>
        [CommandMethod(WallCommandNames.OpeningAdd)]
        public void AddOpening()
        {
            Run("đặt cửa", (doc, ed, settings) =>
            {
                WallsRuntime.Host?.GetService<TPArch.Core.Abstractions.IGroupBlockEditor>()?.OpenWorkingLevel(); // tầng đang vẽ đã đóng block → tự mở để sửa (ADR-0022 B3)
                // R2c: đặt theo KIỂU cửa đang chọn (đổi trên mini panel); gõ T = thông số riêng.
                OpeningTemplate template = PlacementTemplate(settings);
                WallsRuntime.Session.PublishOpeningTemplate(template);
                Database db = doc.Database;
                var warnings = new List<string>();
                DoorBlocks.EnsureFor(db, WallsRuntime.Library, template.Style, warnings);
                foreach (DoorType type in WallsRuntime.DoorTypes?.Types ?? (IReadOnlyList<DoorType>)Array.Empty<DoorType>())
                {
                    DoorBlocks.EnsureFor(db, WallsRuntime.Library, type.Style, warnings); // đổi kiểu giữa chừng không cần nạp block
                }
                List<WallCandidate> walls = db.Run(tr => WallCandidate.Collect(tr, db, warnings));
                PrintWarnings(ed, warnings);
                if (walls.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa có tường TP-Arch nào trong không gian hiện tại.");
                    return;
                }

                int placed = 0;
                using (var jig = new OpeningPlacementJig(
                    walls, template, WallsRuntime.SymbolOf(settings, template), TempDimDisplay.DefaultTextHeight(), PickTolerance()) // tỷ lệ tầng đang vẽ (B6c2)
                {
                    BlockLookup = BlockLookupFor(db),
                    Prompt = "\nBấm để đặt cửa (" + DoorKeyHint() + ")",
                })
                using (KeyHook.ForDoor(jig))
                using (WallsRuntime.DoorPanel?.ShowPlace(template, type =>
                {
                    OpeningTemplate next = DoorTypeRules.ToTemplate(type);
                    next.HingeOnViewerLeft = jig.HingeOnViewerLeft;
                    next.OpenTowardCursor = jig.OpenTowardCursor;
                    jig.SetTemplate(next, WallsRuntime.SymbolOf(settings, next));
                    WallsRuntime.Session.PublishOpeningTemplate(next);
                    WallsRuntime.DoorPanel?.RefreshPlace(next);
                }))
                {
                    while (true)
                    {
                        jig.Invalidate();
                        PromptResult result = ed.Drag(jig);
                        if (result.Status == PromptStatus.Keyword)
                        {
                            switch (result.StringResult)
                            {
                                case OpeningPlacementJig.KeyParams:
                                    OpeningTemplate? changed = ShowOpeningDialog(settings, jig.CurrentTemplate(), isEdit: false);
                                    if (changed != null)
                                    {
                                        KeepTypeIfSame(changed, jig.Template);
                                        WallsRuntime.DoorPanel?.RefreshPlace(changed);
                                        WallsRuntime.Session.PublishOpeningTemplate(changed);
                                        var blockWarnings = new List<string>();
                                        DoorBlocks.EnsureFor(db, WallsRuntime.Library, changed.Style, blockWarnings);
                                        PrintWarnings(ed, blockWarnings);
                                        jig.SetTemplate(changed, WallsRuntime.SymbolOf(settings, changed));
                                    }

                                    break;

                                case OpeningPlacementJig.KeyMiddle:
                                    jig.CenterSnap = !jig.CenterSnap;
                                    ed.WriteMessage(jig.CenterSnap ? "\nHút vào giữa: BẬT." : "\nHút vào giữa: TẮT.");
                                    break;

                                case OpeningPlacementJig.KeyDistance:
                                    if (PlaceAtTypedDistance(ed, db, settings, jig))
                                    {
                                        placed++;
                                    }

                                    break;
                            }

                            continue;
                        }

                        if (result.Status != PromptStatus.OK)
                        {
                            break;
                        }

                        if (jig.Wall is null || jig.Spot is null)
                        {
                            ed.WriteMessage("\nTP-Arch: rê con trỏ lên một tường rồi mới bấm.");
                            continue;
                        }

                        if (!jig.Spot.Valid)
                        {
                            ed.WriteMessage($"\nTP-Arch: không đặt được — {jig.Spot.Reason}");
                            continue;
                        }

                        if (Place(ed, db, settings, jig, jig.Wall, jig.Spot))
                        {
                            placed++;
                        }
                    }
                }

                if (placed > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: đã đặt {placed} cửa.");
                }
            });
        }

        /// <summary>
        /// Sửa cửa nhanh kiểu Revit (spec opening.md "Sửa cửa"): bấm lên cửa → cửa được "nhấc" lên và rê như lúc đặt
        /// (dời dọc tường / sang tường khác, dim tạm tới nách, Space / mũi tên lật, K khoảng cách, T bảng thông số);
        /// Enter = giữ vị trí (chỉ áp lật + thông số; đổi bề rộng thì giữ khoảng cách tới nách gần hơn). Lặp tới Enter / ESC.
        /// </summary>
        [CommandMethod(WallCommandNames.OpeningEdit, CommandFlags.Redraw)]
        public void EditOpening()
        {
            Run("sửa cửa", (doc, ed, settings) =>
            {
                // Nút "Dời cửa" trên mini panel: đúng cửa đang chọn, không hỏi bấm.
                (long WallHandle, string OpeningId)? pending = WallsRuntime.PendingDoorMove;
                WallsRuntime.PendingDoorMove = null;
                if (pending.HasValue)
                {
                    PickedWall? target = PickedFromHandle(ed, doc.Database, pending.Value.WallHandle, pending.Value.OpeningId);
                    WallsRuntime.Session.EndOpeningEdit();
                    WallsRuntime.DoorPanel?.Hide();
                    if (target != null && EditOneOpening(ed, doc.Database, settings, target, pending.Value.OpeningId))
                    {
                        ed.WriteMessage("\nTP-Arch: đã sửa 1 cửa.");
                    }

                    // Dời xong (hoặc Esc) → chọn lại cửa (có thể đã sang tường khác) → mini panel cửa hiện lại để sửa tiếp (28/10).
                    ReselectDoorAnywhere(ed, doc.Database, pending.Value.OpeningId);
                    return;
                }

                int edited = 0;
                while (true)
                {
                    PickedWall? picked = PickWall(ed, "\nBấm lên cửa cần sửa (Enter để kết thúc)", allowPlacementKeywords: false, out _);
                    if (picked is null)
                    {
                        break;
                    }

                    WallOpening? found = FindOpening(picked);
                    if (found is null)
                    {
                        ed.WriteMessage("\nTP-Arch: không thấy cửa tại điểm bấm — bấm lên ô cửa / cánh cửa.");
                        continue;
                    }

                    if (EditOneOpening(ed, doc.Database, settings, picked, found.Id))
                    {
                        edited++;
                    }
                }

                if (edited > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: đã sửa {edited} cửa.");
                }
            });
        }

        /// <summary>Lật nhanh cửa đã đặt (như mũi tên lật của Revit): bấm lên cửa → đổi bản lề hoặc hướng mở.</summary>
        [CommandMethod(WallCommandNames.OpeningFlip)]
        public void FlipOpening()
        {
            Run("lật cửa", (doc, ed, settings) =>
            {
                bool flipSwing = false;
                int flipped = 0;
                while (true)
                {
                    var options = new PromptEntityOptions(
                        flipSwing ? "\nBấm lên cửa để đổi MỞ VÀO / RA" : "\nBấm lên cửa để lật BẢN LỀ trái / phải")
                    {
                        AllowNone = true,
                        AppendKeywordsToMessage = true,
                    };
                    options.SetRejectMessage("\nChỉ chọn tường TP-Arch.");
                    options.AddAllowedClass(typeof(BlockReference), true);
                    options.AddAllowedClass(typeof(Polyline), true); // tường nét rời: nét tim / vùng gộp (ADR-0021)
                    options.AddAllowedClass(typeof(Hatch), true);
                    options.AddAllowedClass(typeof(Line), true);
                    options.Keywords.AddKey("Hinge", "B", "Bản lề");
                    options.Keywords.AddKey("Swing", "H", "Hướng mở");

                    PromptEntityResult result = ed.GetEntity(options);
                    if (result.Status == PromptStatus.Keyword)
                    {
                        flipSwing = result.StringResult == "Swing";
                        continue;
                    }

                    if (result.Status != PromptStatus.OK)
                    {
                        break;
                    }

                    var warnings = new List<string>();
                    WallItem? item = doc.Database.Run(tr => WallSelection.TryReadPicked(tr, result.ObjectId, warnings, result.PickedPoint.TransformBy(ed.CurrentUserCoordinateSystem).ToVector2()));
                    if (item is null)
                    {
                        continue;
                    }

                    Vector2 point = result.PickedPoint.TransformBy(ed.CurrentUserCoordinateSystem).ToVector2();
                    WallOpening? opening = FindOpening(new PickedWall(item.Id, item.Wall, point, result.PickedPoint));
                    if (opening is null || !DoorSymbol.HasLeaves(DoorSymbol.IsValid(opening.Symbol) ? opening.Symbol : WallsRuntime.SymbolOf(settings, opening.DoorTypeId)))
                    {
                        ed.WriteMessage("\nTP-Arch: không thấy cửa có cánh tại điểm bấm.");
                        continue;
                    }

                    if (flipSwing)
                    {
                        opening.Swing = opening.Swing == OpeningSwing.Left ? OpeningSwing.Right : OpeningSwing.Left;
                    }
                    else
                    {
                        opening.Hinge = opening.Hinge == OpeningHinge.Start ? OpeningHinge.End : OpeningHinge.Start;
                    }

                    PrintWarnings(ed, Redraw(doc.Database, settings, item.Id, item.Wall));
                    flipped++;
                }

                if (flipped > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: đã lật {flipped} cửa.");
                }
            });
        }

        [CommandMethod(WallCommandNames.OpeningUpdate)]
        public void UpdateOpening()
        {
            Run("cập nhật cửa", (doc, ed, settings) =>
            {
                WallEditSession session = WallsRuntime.Session;
                if (!session.IsEditingOpening || !ReferenceEquals(session.OpeningOwner, doc) || session.OpeningFree)
                {
                    ed.WriteMessage("\nTP-Arch: chưa chọn cửa để sửa — bấm \"Chọn Cửa sửa\" trước.");
                    return;
                }

                Database db = doc.Database;
                var warnings = new List<string>();
                WallItem? item = db.TryGetObjectId(new Handle(session.OpeningWallHandle), out ObjectId id)
                    ? db.Run(tr => WallSelection.TryRead(tr, id, warnings))
                    : null;
                WallOpening? opening = item?.Wall.Openings.FirstOrDefault(o => o.Id == session.OpeningId);
                if (item is null || opening is null)
                {
                    session.EndOpeningEdit();
                    ed.WriteMessage("\nTP-Arch: cửa đang sửa không còn trong bản vẽ.");
                    return;
                }

                OpeningTemplate panel = WallsRuntime.CurrentOpening(settings);
                double center = ResizedCenter(item.Wall, opening, panel.Width);
                panel.ApplyTo(opening);
                opening.Station = center;
                IReadOnlyList<string> errors = WallValidator.Validate(item.Wall);
                if (errors.Count > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: chưa cập nhật được — {errors[0]}");
                    return;
                }

                PrintWarnings(ed, warnings.Concat(Redraw(db, settings, item.Id, item.Wall)));
                session.EndOpeningEdit();
                ed.WriteMessage("\nTP-Arch: đã cập nhật cửa.");
            });
        }

        [CommandMethod(WallCommandNames.OpeningDelete)]
        public void DeleteOpening()
        {
            Run("xóa cửa", (doc, ed, settings) =>
            {
                int deleted = 0;
                while (true)
                {
                    PickedWall? picked = PickWall(ed, "\nBấm lên cửa cần xóa", allowPlacementKeywords: false, out _);
                    if (picked is null)
                    {
                        break;
                    }

                    WallOpening? opening = FindOpening(picked);
                    if (opening is null)
                    {
                        ed.WriteMessage("\nTP-Arch: không thấy cửa tại điểm bấm.");
                        continue;
                    }

                    picked.Wall.Openings.Remove(opening);
                    if (WallsRuntime.Session.OpeningId == opening.Id)
                    {
                        WallsRuntime.Session.EndOpeningEdit();
                    }

                    PrintWarnings(ed, Redraw(doc.Database, settings, picked.Id, picked.Wall));
                    deleted++;
                }

                ed.WriteMessage($"\nTP-Arch: đã xóa {deleted} cửa.");
            });
        }

        /// <summary>
        /// Áp MỘT thay đổi từ mini panel cửa (<see cref="WallsRuntime.PendingDoorPatch"/>) cho cửa đang chọn: đổi kiểu (đổi bề rộng giữ
        /// khoảng cách tới nách gần), lật bản lề, mở vào / ra, xóa. Một bước UNDO; giữ lựa chọn để sửa tiếp.
        /// </summary>
        [CommandMethod(WallCommandNames.OpeningQuickEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void OpeningQuickEdit()
        {
            Run("sửa cửa", (doc, ed, settings) =>
            {
                DoorQuickPatch? patch = WallsRuntime.PendingDoorPatch;
                WallsRuntime.PendingDoorPatch = null;
                WallEditSession session = WallsRuntime.Session;
                if (patch is null || !session.IsEditingOpening || !ReferenceEquals(session.OpeningOwner, doc))
                {
                    return;
                }

                if (patch.HasShape && !patch.Delete)
                {
                    DoorShapeEdit(doc, ed, settings, patch); // Loại / Rộng / Cao / Bậu / Đồng bộ | Riêng — luật chung với cửa xref (11/12)
                    return;
                }

                if (session.OpeningFree)
                {
                    FreeDoorQuickEdit(doc, ed, settings, patch); // cửa tự do (10/12)
                    return;
                }

                Database db = doc.Database;
                var warnings = new List<string>();
                WallItem? item = db.TryGetObjectId(new Handle(session.OpeningWallHandle), out ObjectId id)
                    ? db.Run(tr => WallSelection.TryRead(tr, id, warnings))
                    : null;
                WallOpening? opening = item?.Wall.Openings.FirstOrDefault(o => o.Id == session.OpeningId);
                if (item is null || opening is null)
                {
                    session.EndOpeningEdit();
                    WallsRuntime.DoorPanel?.Hide();
                    ed.WriteMessage("\nTP-Arch: cửa đang chọn không còn trong bản vẽ.");
                    return;
                }

                if (patch.Construction != null)
                {
                    WriteConstruction(db, ed, opening, patch.Construction); // theo mã, không vẽ lại tường
                    if (!patch.WithOther)
                    {
                        return;
                    }
                }

                if (patch.Delete)
                {
                    item.Wall.Openings.Remove(opening);
                    PrintWarnings(ed, warnings.Concat(Redraw(db, settings, item.Id, item.Wall)));
                    UpdateSchedules(db, settings);
                    session.EndOpeningEdit();
                    WallsRuntime.DoorPanel?.Hide();
                    ed.WriteMessage($"\nTP-Arch: đã xóa {Label(opening)}.");
                    return;
                }

                if (patch.DimIndex.HasValue && patch.DimValue.HasValue)
                {
                    // R2f: gõ số vào dim tạm của cửa → khoảng cách tới nách đó bằng số đã gõ.
                    long wallHandle = item.Id.Handle.Value;
                    string openingId = opening.Id;
                    TempDimService.DoorDims? info = db.Run(tr => TempDimService.ForDoor(tr, db, wallHandle, openingId, 1));
                    if (info is null || patch.DimIndex.Value >= info.Dims.Count)
                    {
                        ed.WriteMessage("\nTP-Arch: dim tạm đã đổi — chọn lại cửa.");
                        return;
                    }

                    opening.Station = TempDimRules.DoorStationFor(info.Dims[patch.DimIndex.Value], opening, info.Lower, info.Upper, patch.DimValue.Value);
                }

                if (patch.TypeId != null)
                {
                    DoorType? type = DoorTypeRules.Find(WallsRuntime.DoorTypes?.Types, patch.TypeId);
                    if (type is null)
                    {
                        ed.WriteMessage("\nTP-Arch: kiểu cửa không còn trong bản vẽ.");
                        return;
                    }

                    DoorBlocks.EnsureFor(db, WallsRuntime.Library, type.Style, warnings);
                    DoorTypeRules.ApplyTo(type, opening, ResizedCenter(item.Wall, opening, type.Width));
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
                    opening.LintelTop = patch.LintelTop.Value; // đà lanh tô trên / dưới từng cửa (spec deploy-components câu 4)
                }

                if (patch.LintelBottom.HasValue)
                {
                    opening.LintelBottom = patch.LintelBottom.Value;
                }

                IReadOnlyList<string> errors = WallValidator.Validate(item.Wall);
                if (errors.Count > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: chưa đổi được — {errors[0]}");
                    return;
                }

                PrintWarnings(ed, warnings.Concat(Redraw(db, settings, item.Id, item.Wall)));

                // Bảng thống kê cập nhật NGAY trong lệnh này (không để bộ theo dõi gửi lệnh thứ hai: thêm một bước UNDO và mất lựa chọn → bảng tắt).
                UpdateSchedules(db, settings);

                // Vẽ lại tạo block cửa MỚI (mã mới) → lựa chọn cũ trỏ block đã xóa, bộ theo dõi tưởng bỏ chọn và tắt bảng (lỗi 28/10). Chọn lại cửa.
                ReselectDoor(ed, db, item.Wall, opening.Id);
                WallsRuntime.DoorPanel?.ShowEdit(opening, item.Wall);
            });
        }

        /// <summary>Chọn lại block cửa của <paramref name="openingId"/> sau khi tường vẽ lại (block cửa có mã mới) — giữ mini panel cửa đang mở.</summary>
        private static void ReselectDoor(Editor ed, Database db, Wall wall, string openingId)
        {
            try
            {
                if (wall.OpeningRefs.TryGetValue(openingId, out long handle) && db.TryGetObjectId(new Handle(handle), out ObjectId doorId) && !doorId.IsErased)
                {
                    SelectDoor(ed, db, doorId);
                }
            }
            catch (System.Exception ex)
            {
                WallsRuntime.Logger?.Error("Không chọn lại được cửa sau khi sửa.", ex);
            }
        }

        /// <summary>
        /// Chọn lại block cửa <paramref name="doorId"/> sau khi sửa (mini panel giữ). Cửa nằm TRONG block (panel mở từ bản chèn block / hình triển khai — 14/12): không chọn được đối tượng
        /// trong block → chọn lại đúng vùng chọn lúc mở panel (<see cref="WallEditSession.OpeningPin"/>).
        /// </summary>
        private static void SelectDoor(Editor ed, Database db, ObjectId doorId)
        {
            WallEditSession session = WallsRuntime.Session;
            if (session.OpeningPin is long[] pin)
            {
                var ids = new List<ObjectId>();
                foreach (long handle in pin)
                {
                    if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased)
                    {
                        ids.Add(id);
                    }
                }

                ed.SetImpliedSelection(ids.ToArray());
                return;
            }

            if (db.Run(tr => tr.GetObject(tr.GetObject(doorId, OpenMode.ForRead).OwnerId, OpenMode.ForRead) is BlockTableRecord owner && owner.IsLayout)) // block cửa nằm thẳng trong Model / layout
            {
                ed.SetImpliedSelection(new[] { doorId });
            }
        }

        /// <summary>Chọn lại block cửa theo mã lỗ mở, tìm trong mọi tường của bản vẽ (cửa vừa dời có thể sang tường khác).</summary>
        private static void ReselectDoorAnywhere(Editor ed, Database db, string openingId)
        {
            var warnings = new List<string>();
            Wall? owner = db.Run(tr => WallSelection.All(tr, db, warnings).Select(i => i.Wall).FirstOrDefault(w => w.Openings.Any(o => o.Id == openingId)));
            if (owner != null)
            {
                ReselectDoor(ed, db, owner, openingId);
            }
        }

        /// <summary>Như trên nhưng đọc lại tường từ bản vẽ (sau lệnh có tự trim — tường có thể đã vẽ lại thêm lần nữa).</summary>
        private static void ReselectDoor(Editor ed, Database db, long wallHandle, string openingId)
        {
            if (!db.TryGetObjectId(new Handle(wallHandle), out ObjectId wallId))
            {
                return;
            }

            var warnings = new List<string>();
            WallItem? item = db.Run(tr => WallSelection.TryRead(tr, wallId, warnings));
            if (item != null)
            {
                ReselectDoor(ed, db, item.Wall, openingId);
            }
        }

        // ------------------------------------------------------------------ hỗ trợ

        /// <summary>Thông số đặt cửa: kiểu đang chọn (bản lề / hướng mở nhớ từ lần trước); chưa có kiểu → như trước R2c.</summary>
        private static OpeningTemplate PlacementTemplate(ProjectSettings settings)
        {
            DoorType? type = WallsRuntime.DoorTypes?.Current;
            if (type is null)
            {
                return WallsRuntime.DialogInitial(settings);
            }

            OpeningTemplate template = DoorTypeRules.ToTemplate(type);
            OpeningTemplate? last = WallsRuntime.Session.LastOpening;
            if (last != null)
            {
                template.HingeOnViewerLeft = last.HingeOnViewerLeft;
                template.OpenTowardCursor = last.OpenTowardCursor;
            }

            return template;
        }

        /// <summary>Gõ T rồi OK mà thông số vẫn y như kiểu → giữ kiểu; khác → cửa "thông số riêng" (không theo kiểu).</summary>
        private static void KeepTypeIfSame(OpeningTemplate changed, OpeningTemplate before)
        {
            DoorType? type = DoorTypeRules.Find(WallsRuntime.DoorTypes?.Types, before.TypeId);
            bool same = type != null
                && Math.Abs(changed.Width - type.Width) < 1e-6 && Math.Abs(changed.Height - type.Height) < 1e-6
                && Math.Abs(changed.SillHeight - type.SillHeight) < 1e-6
                && string.Equals(changed.DoorTypeId, type.DoorTypeId, StringComparison.Ordinal)
                && string.Equals(changed.Symbol, type.Symbol, StringComparison.Ordinal)
                && changed.Style.SameDrawing(type.Style);
            changed.TypeId = same ? type!.Id : string.Empty;
            if (same)
            {
                changed.Name = type!.Code;
            }
        }

        /// <summary>Cửa theo handle tường + id (nút Dời trên mini panel) → như vừa bấm lên tâm cửa.</summary>
        private static PickedWall? PickedFromHandle(Editor ed, Database db, long wallHandle, string openingId)
        {
            var warnings = new List<string>();
            WallItem? item = db.TryGetObjectId(new Handle(wallHandle), out ObjectId id) ? db.Run(tr => WallSelection.TryRead(tr, id, warnings)) : null;
            WallOpening? opening = item?.Wall.Openings.FirstOrDefault(o => o.Id == openingId);
            if (item is null || opening is null)
            {
                ed.WriteMessage("\nTP-Arch: cửa không còn trong bản vẽ.");
                return null;
            }

            WallPathFrame frame = FrameOf(item.Wall);
            if (!frame.Locate(opening.Station, out int k, out _))
            {
                return null;
            }

            Vector2 point = frame.PointAt(k, opening.Station - frame.SegmentStart(k), 0);
            Point3d ucs = point.ToPoint3d().TransformBy(ed.CurrentUserCoordinateSystem.Inverse());
            return new PickedWall(item.Id, item.Wall, point, ucs);
        }

        /// <summary>Mở bảng "Thông tin cửa / lỗ mở" giữa cửa sổ AutoCAD. Null nếu người dùng hủy.</summary>
        private static OpeningTemplate? ShowOpeningDialog(ProjectSettings settings, OpeningTemplate initial, bool isEdit)
        {
            var dialog = new OpeningDialog(new OpeningDialogViewModel(settings, initial, isEdit));
            bool? ok = AcApp.ShowModalWindow(dialog);
            return ok == true ? dialog.Result : null;
        }

        /// <summary>Đặt cửa tại vị trí jig đang hiện. Trả về true nếu đặt được.</summary>
        private static bool Place(Editor ed, Database db, ProjectSettings settings, OpeningPlacementJig jig, WallCandidate wall, OpeningSpot spot)
        {
            (string swing, string hinge) = jig.Orientation(spot);
            WallOpening opening = jig.Template.CreateOpening(spot.Center, hinge, swing);
            wall.Wall.Openings.Add(opening);
            IReadOnlyList<string> errors = WallValidator.Validate(wall.Wall);
            if (errors.Count > 0)
            {
                wall.Wall.Openings.Remove(opening);
                ed.WriteMessage($"\nTP-Arch: không đặt được — {errors[0]}");
                return false;
            }

            PrintWarnings(ed, Redraw(db, settings, wall.Id, wall.Wall));
            ed.WriteMessage(
                $"\nTP-Arch: đã đặt {(opening.Name.Length > 0 ? opening.Name : "cửa")} {N(opening.Width)}×{N(opening.Height)}"
                + $" — cách nách {N(spot.StartClearance)} / {N(spot.EndClearance)}.");
            return true;
        }

        /// <summary>Gõ K trong lúc rê: nhập khoảng cách chính xác từ nách GẦN CON TRỎ tới mép cửa rồi đặt.</summary>
        private static bool PlaceAtTypedDistance(Editor ed, Database db, ProjectSettings settings, OpeningPlacementJig jig)
        {
            OpeningSpot? exact = TypedSpot(ed, jig);
            return exact != null && jig.Wall != null && Place(ed, db, settings, jig, jig.Wall, exact);
        }

        /// <summary>Phím đang dùng khi rê cửa (theo bảng Phím tắt) — cho dòng nhắc.</summary>
        internal static string DoorKeyHint() => KeyHook.Hint(
            (ToolActions.Flip, "lật"), (ToolActions.Swing, "vào / ra"), (ToolActions.Distance, "khoảng cách"), (ToolActions.Center, "hút giữa"));

        /// <summary>
        /// Khoảng cách từ nách tới mép cửa → vị trí chính xác (null nếu hủy / không vừa). Ô gõ số hiện ĐÈ lên số của dim tạm phía nách gần con trỏ
        /// (như Revit — góp ý 27/10); trong ô: Enter = áp, Tab = sang nách bên kia, Esc = thôi. Không lấy được vị trí màn hình → hỏi ở dòng lệnh.
        /// </summary>
        private static OpeningSpot? TypedSpot(Editor ed, OpeningPlacementJig jig)
        {
            if (jig.Wall is null || jig.Spot is null)
            {
                ed.WriteMessage("\nTP-Arch: rê con trỏ lên tường trước.");
                return null;
            }

            OpeningSpot reference = jig.Spot;
            double cursorStation = jig.Wall.Frame.Project(jig.Cursor, out _);
            bool fromStart = cursorStation - reference.Lower <= reference.Upper - cursorStation;
            double? typed = null;
            for (int turn = 0; turn < 8; turn++)
            {
                double current = fromStart ? reference.StartClearance : reference.EndClearance;

                // Jig đã dừng (từ khóa) → hình tạm của nó biến mất; giữ hình cửa + dim đứng yên, dim đang gõ tô cam (lỗi 28/10).
                using (TransientPreview frozen = jig.Freeze(fromStart))
                {
                    ed.UpdateScreen();
                    if (!(jig.DimLabel(fromStart) is Point3d label) || !(ScreenOf(ed, label, jig.Cursor) is System.Windows.Point screen))
                    {
                        typed = AskDistance(ed, fromStart, current);
                        break;
                    }

                    (double? value, bool other) = DimInputBox.Ask(screen.X, screen.Y, N(current));
                    if (!other)
                    {
                        typed = value;
                        break;
                    }
                }

                fromStart = !fromStart;
            }

            if (!typed.HasValue)
            {
                return null;
            }

            double width = jig.Template.Width;
            double fromLower = fromStart ? typed.Value : reference.Upper - reference.Lower - width - typed.Value;
            OpeningSpot? exact = OpeningPlacementSolver.AtClearance(reference, fromLower, width);
            if (exact is null)
            {
                ed.WriteMessage($"\nTP-Arch: không vừa — khoảng trống chỉ còn {N(reference.Upper - reference.Lower)} mm.");
            }

            return exact;
        }

        private static double? AskDistance(Editor ed, bool fromStart, double current)
        {
            var options = new PromptDistanceOptions(
                $"\nKhoảng cách từ nách {(fromStart ? "phía đầu" : "phía cuối")} tường tới mép cửa <{N(current)}>: ")
            {
                AllowNegative = false,
                AllowNone = true,
                DefaultValue = current,
                UseDefaultValue = true,
            };
            PromptDoubleResult distance = ed.GetDistance(options);
            return distance.Status == PromptStatus.OK ? distance.Value : (double?)null;
        }

        /// <summary>
        /// Điểm màn hình (pixel) của một điểm WCS — cùng cách với ô số khi sửa tường / cửa (khung nhìn chuột vừa rê + ClientToScreen). Không được thì
        /// lấy con trỏ làm mốc (lệch nếu OSNAP vừa hút điểm). Null nếu không tính được.
        /// </summary>
        private static System.Windows.Point? ScreenOf(Editor ed, Point3d wcs, Vector2 cursorWcs)
        {
            if (TempDimInput.ScreenOf(ed.Document, wcs) is System.Windows.Point exact)
            {
                return exact;
            }

            try
            {
                (int x, int y) = TPArch.UI.QuickPanel.QuickPanelWindow.CursorPosition();
                int viewport = Convert.ToInt32(AcApp.GetSystemVariable("CVPORT"), System.Globalization.CultureInfo.InvariantCulture);
                System.Windows.Point target = ed.PointToScreen(wcs, viewport);
                System.Windows.Point mouse = ed.PointToScreen(cursorWcs.ToPoint3d(), viewport);
                return new System.Windows.Point(x + (target.X - mouse.X), y + (target.Y - mouse.Y));
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Sửa một cửa bằng jig. True nếu đã ghi thay đổi vào bản vẽ.</summary>
        private static bool EditOneOpening(Editor ed, Database db, ProjectSettings settings, PickedWall picked, string openingId)
        {
            var warnings = new List<string>();
            List<WallCandidate> walls = db.Run(tr => WallCandidate.Collect(tr, db, warnings));
            PrintWarnings(ed, warnings);
            WallCandidate? home = walls.FirstOrDefault(w => w.Id == picked.Id);
            WallOpening? opening = home?.Wall.Openings.FirstOrDefault(o => o.Id == openingId);
            if (home is null || opening is null)
            {
                ed.WriteMessage("\nTP-Arch: tường không nằm trong không gian đang mở — chuyển sang Model / Layout chứa tường.");
                return false;
            }

            // Nhấc cửa khỏi tường để bộ giải không coi chính nó là vật cản (ESC → không ghi gì).
            int index = home.Wall.Openings.IndexOf(opening);
            home.Wall.Openings.RemoveAt(index);

            home.Frame.Project(picked.Point, out double pickSide);
            bool pickOnLeft = pickSide >= 0;
            OpeningTemplate template = OpeningTemplate.FromOpening(opening);
            template.HingeOnViewerLeft = OpeningOrientation.HingeOnViewerLeft(opening);
            template.OpenTowardCursor = OpeningOrientation.OpenTowardCursor(opening, pickOnLeft);

            var blockWarnings = new List<string>();
            DoorBlocks.EnsureFor(db, WallsRuntime.Library, template.Style, blockWarnings);
            PrintWarnings(ed, blockWarnings);

            using (var jig = new OpeningPlacementJig(
                walls, template, WallsRuntime.SymbolOf(settings, template), TempDimDisplay.DefaultTextHeight(home.Wall.LevelId), PickTolerance()) // tầng của tường chứa cửa (B6c2)
            {
                EditMode = true,
                Prompt = "\nRê để dời cửa, bấm để đặt; Space = giữ chỗ (" + DoorKeyHint() + ")",
                Ghost = OpeningOutline(home, opening),
                BlockLookup = BlockLookupFor(db),
            })
            using (KeyHook.ForDoor(jig))
            {
                while (true)
                {
                    jig.Invalidate();
                    PromptResult result = ed.Drag(jig);
                    if (result.Status == PromptStatus.Keyword)
                    {
                        switch (result.StringResult)
                        {
                            case OpeningPlacementJig.KeyParams:
                                OpeningTemplate? changed = ShowOpeningDialog(settings, jig.CurrentTemplate(), isEdit: true);
                                if (changed != null)
                                {
                                    var changedWarnings = new List<string>();
                                    DoorBlocks.EnsureFor(db, WallsRuntime.Library, changed.Style, changedWarnings);
                                    PrintWarnings(ed, changedWarnings);
                                    jig.SetTemplate(changed, WallsRuntime.SymbolOf(settings, changed));
                                }

                                continue;

                            case OpeningPlacementJig.KeyMiddle:
                                jig.CenterSnap = !jig.CenterSnap;
                                ed.WriteMessage(jig.CenterSnap ? "\nHút vào giữa: BẬT." : "\nHút vào giữa: TẮT.");
                                continue;

                            case OpeningPlacementJig.KeyDistance:
                                OpeningSpot? exact = TypedSpot(ed, jig);
                                if (exact != null && jig.Wall != null)
                                {
                                    return MoveOpening(ed, db, settings, jig, home, opening, index, jig.Wall, exact);
                                }

                                continue;

                            case OpeningPlacementJig.KeyKeep:
                                return KeepOpeningInPlace(ed, db, settings, jig, home, opening, index, pickOnLeft);
                        }

                        continue;
                    }

                    if (result.Status == PromptStatus.None)
                    {
                        return KeepOpeningInPlace(ed, db, settings, jig, home, opening, index, pickOnLeft);
                    }

                    if (result.Status != PromptStatus.OK)
                    {
                        ed.WriteMessage("\nTP-Arch: bỏ qua, cửa giữ nguyên.");
                        return false;
                    }

                    if (jig.Wall is null || jig.Spot is null)
                    {
                        ed.WriteMessage("\nTP-Arch: rê con trỏ lên một tường rồi mới bấm (Enter = giữ vị trí).");
                        continue;
                    }

                    if (!jig.Spot.Valid)
                    {
                        ed.WriteMessage($"\nTP-Arch: không đặt được — {jig.Spot.Reason}");
                        continue;
                    }

                    return MoveOpening(ed, db, settings, jig, home, opening, index, jig.Wall, jig.Spot);
                }
            }
        }

        /// <summary>Enter khi sửa: giữ vị trí, áp thông số + lật. Đổi bề rộng → giữ khoảng cách tới nách gần hơn.</summary>
        private static bool KeepOpeningInPlace(
            Editor ed, Database db, ProjectSettings settings, OpeningPlacementJig jig, WallCandidate home, WallOpening opening, int index, bool pickOnLeft)
        {
            // Phía con trỏ (so với tường của cửa) quyết định "mở vào" như lúc đặt; chưa rê chuột → phía điểm bấm.
            Vector2 cursor = jig.Cursor;
            bool cursorOnLeft = pickOnLeft;
            if (!double.IsNaN(cursor.X) && !double.IsNaN(cursor.Y))
            {
                home.Frame.Project(cursor, out double side);
                cursorOnLeft = side >= 0;
            }

            (string swing, string hinge) = OpeningOrientation.ToModel(cursorOnLeft, jig.OpenTowardCursor, jig.HingeOnViewerLeft);
            double center = opening.Station;
            double newWidth = jig.Template.Width;
            if (Math.Abs(newWidth - opening.Width) > 1e-6
                && OpeningPlacementSolver.TryGap(
                    home.Frame, home.Limits, home.Wall.Openings, home.Crossings, opening.Station, out _, out double lower, out double upper, out _))
            {
                center = OpeningPlacementSolver.ResizeCenter(opening.Start, opening.End, lower, upper, newWidth);
            }

            WallOpening backup = Snapshot(opening);
            jig.Template.ApplyTo(opening);
            opening.Station = center;
            opening.Hinge = hinge;
            opening.Swing = swing;
            home.Wall.Openings.Insert(index, opening);

            IReadOnlyList<string> errors = WallValidator.Validate(home.Wall);
            if (errors.Count > 0)
            {
                Restore(opening, backup);
                ed.WriteMessage($"\nTP-Arch: chưa cập nhật được — {errors[0]}");
                return false;
            }

            PrintWarnings(ed, Redraw(db, settings, home.Id, home.Wall));
            ed.WriteMessage($"\nTP-Arch: đã cập nhật {Label(opening)} tại chỗ ({N(opening.Width)}×{N(opening.Height)}).");
            return true;
        }

        /// <summary>Bấm khi sửa: dời cửa tới vị trí mới (cùng tường hoặc tường khác).</summary>
        private static bool MoveOpening(
            Editor ed, Database db, ProjectSettings settings, OpeningPlacementJig jig, WallCandidate home, WallOpening opening, int index,
            WallCandidate target, OpeningSpot spot)
        {
            (string swing, string hinge) = jig.Orientation(spot);
            WallOpening backup = Snapshot(opening);
            jig.Template.ApplyTo(opening);
            opening.Station = spot.Center;
            opening.Hinge = hinge;
            opening.Swing = swing;
            if (ReferenceEquals(target, home))
            {
                home.Wall.Openings.Insert(index, opening);
            }
            else
            {
                target.Wall.Openings.Add(opening);
            }

            IReadOnlyList<string> errors = WallValidator.Validate(target.Wall);
            if (errors.Count > 0)
            {
                target.Wall.Openings.Remove(opening);
                Restore(opening, backup);
                ed.WriteMessage($"\nTP-Arch: không dời được — {errors[0]}");
                return false;
            }

            PrintWarnings(ed, Redraw(db, settings, target.Id, target.Wall));
            if (!ReferenceEquals(target, home))
            {
                PrintWarnings(ed, Redraw(db, settings, home.Id, home.Wall));
            }

            ed.WriteMessage(
                $"\nTP-Arch: đã dời {Label(opening)}{(ReferenceEquals(target, home) ? string.Empty : " sang tường " + target.Wall.Name)}"
                + $" — cách nách {N(spot.StartClearance)} / {N(spot.EndClearance)}.");
            return true;
        }

        /// <summary>Ô cửa hiện tại (hình chữ nhật qua hai mặt tường) — vẽ xám khi đang sửa.</summary>
        private static Point3dCollection? OpeningOutline(WallCandidate wall, WallOpening opening)
        {
            WallPathFrame frame = wall.Frame;
            if (!frame.Locate(opening.Station, out int k, out _))
            {
                return null;
            }

            double s0 = frame.SegmentStart(k);
            double t0 = opening.Start - s0;
            double t1 = opening.End - s0;
            return new Point3dCollection
            {
                frame.PointAt(k, t0, wall.LeftFace).ToPoint3d(),
                frame.PointAt(k, t1, wall.LeftFace).ToPoint3d(),
                frame.PointAt(k, t1, wall.RightFace).ToPoint3d(),
                frame.PointAt(k, t0, wall.RightFace).ToPoint3d(),
                frame.PointAt(k, t0, wall.LeftFace).ToPoint3d(),
            };
        }

        /// <summary>Tâm mới khi đổi bề rộng từ tab (lệnh Cập nhật): giữ khoảng cách tới nách gần hơn.</summary>
        private static double ResizedCenter(Wall wall, WallOpening opening, double newWidth)
        {
            if (Math.Abs(newWidth - opening.Width) <= 1e-6)
            {
                return opening.Station;
            }

            WallPathFrame frame = FrameOf(wall);
            return OpeningPlacementSolver.TryGap(
                    frame, WallGeometry.SegmentLimits(wall), wall.Openings.Where(o => o.Id != opening.Id), Array.Empty<double>(),
                    opening.Station, out _, out double lower, out double upper, out _)
                ? OpeningPlacementSolver.ResizeCenter(opening.Start, opening.End, lower, upper, newWidth)
                : opening.Station;
        }

        private static WallOpening Snapshot(WallOpening o)
        {
            WallOpening copy = WallOpening.CreateNew();
            Copy(o, copy);
            return copy;
        }

        private static void Restore(WallOpening target, WallOpening backup) => Copy(backup, target);

        private static void Copy(WallOpening from, WallOpening to)
        {
            to.DoorTypeId = from.DoorTypeId;
            to.TypeId = from.TypeId;
            to.Name = from.Name;
            to.Symbol = from.Symbol;
            to.Width = from.Width;
            to.Height = from.Height;
            to.SillHeight = from.SillHeight;
            to.Station = from.Station;
            to.Hinge = from.Hinge;
            to.Swing = from.Swing;
            to.Style = from.Style.Clone();
        }

        private static string Label(WallOpening o) => o.Name.Length > 0 ? o.Name : "cửa";

        /// <summary>Tìm block cửa trong bản vẽ cho jig (nhớ kết quả để không mở transaction mỗi lần vẽ).</summary>
        private static Func<string, ObjectId> BlockLookupFor(Database db)
        {
            var cache = new Dictionary<string, ObjectId>(StringComparer.Ordinal);
            return name =>
            {
                if (!cache.TryGetValue(name, out ObjectId id))
                {
                    id = db.Run(tr => DoorBlocks.Find(tr, db, name));
                    cache[name] = id;
                }

                return id;
            };
        }

        private static double PickTolerance()
        {
            double viewSize = Convert.ToDouble(
                AcadEnvironment.SafeGetSystemVariable("VIEWSIZE") ?? 0.0, System.Globalization.CultureInfo.InvariantCulture);
            return viewSize * 0.02;
        }

        /// <summary>Tường được bấm chọn + điểm bấm (WCS và UCS).</summary>
        private sealed class PickedWall
        {
            public PickedWall(ObjectId id, Wall wall, Vector2 point, Point3d pickedUcs)
            {
                Id = id;
                Wall = wall;
                Point = point;
                PickedUcs = pickedUcs;
            }

            public ObjectId Id { get; }

            public Wall Wall { get; }

            public Vector2 Point { get; }

            public Point3d PickedUcs { get; }
        }

        /// <summary>
        /// Hỏi bấm lên một tường. Trả về null khi ESC / Enter / không phải tường (đã báo).
        /// <paramref name="keyword"/> khác null khi người dùng gõ G / T / P (chế độ đặt cửa).
        /// </summary>
        private static PickedWall? PickWall(Editor ed, string message, bool allowPlacementKeywords, out string? keyword)
        {
            keyword = null;
            while (true)
            {
                var options = new PromptEntityOptions(message + (allowPlacementKeywords ? string.Empty : ": "))
                {
                    AllowNone = true,
                    AppendKeywordsToMessage = allowPlacementKeywords,
                };
                options.SetRejectMessage("\nChỉ chọn tường TP-Arch.");
                options.AddAllowedClass(typeof(BlockReference), true);
                options.AddAllowedClass(typeof(Polyline), true); // tường nét rời: nét tim / vùng gộp (ADR-0021)
                options.AddAllowedClass(typeof(Hatch), true);
                options.AddAllowedClass(typeof(Line), true);
                if (allowPlacementKeywords)
                {
                    options.Keywords.AddKey(OpeningPlacement.Center, "G", "Giữa");
                    options.Keywords.AddKey(OpeningPlacement.Start, "T", "Trái");
                    options.Keywords.AddKey(OpeningPlacement.End, "P", "Phải");
                }

                PromptEntityResult result = ed.GetEntity(options);
                if (result.Status == PromptStatus.Keyword)
                {
                    keyword = result.StringResult;
                    return null;
                }

                if (result.Status != PromptStatus.OK)
                {
                    return null;
                }

                var warnings = new List<string>();
                Database db = ed.Document.Database;
                WallItem? item = db.Run(tr => WallSelection.TryReadPicked(tr, result.ObjectId, warnings, result.PickedPoint.TransformBy(ed.CurrentUserCoordinateSystem).ToVector2()));
                PrintWarnings(ed, warnings);
                if (item is null)
                {
                    ed.WriteMessage("\nĐối tượng không phải tường TP-Arch — chọn lại.");
                    continue;
                }

                Vector2 point = result.PickedPoint.TransformBy(ed.CurrentUserCoordinateSystem).ToVector2();
                return new PickedWall(item.Id, item.Wall, point, result.PickedPoint);
            }
        }

        /// <summary>Cửa gần điểm bấm nhất (điểm bấm chiếu lên tường rơi vào ô cửa, nới thêm một bề dày tường).</summary>
        private static WallOpening? FindOpening(PickedWall picked)
        {
            WallPathFrame frame = FrameOf(picked.Wall);
            double station = frame.Project(picked.Point, out _);
            double slack = picked.Wall.Thickness;
            return picked.Wall.Openings
                .Where(o => station >= o.Start - slack && station <= o.End + slack)
                .OrderBy(o => Math.Abs(o.Station - station))
                .FirstOrDefault();
        }

        private static WallPathFrame FrameOf(Wall wall) =>
            new WallPathFrame(Polyline2.RemoveDuplicates(wall.Points, wall.Closed), wall.Closed);

        /// <summary>Vẽ lại một tường trong transaction riêng; trả về cảnh báo của lớp vẽ.</summary>
        private static List<string> Redraw(Database db, ProjectSettings settings, ObjectId id, Wall wall)
        {
            WallRenderer renderer = Render(db, settings, r =>
            {
                Transaction tr = db.TransactionManager.TopTransaction;
                var reference = (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true);
                r.Update(reference, wall);
            });
            return renderer.Warnings;
        }
    }
}
