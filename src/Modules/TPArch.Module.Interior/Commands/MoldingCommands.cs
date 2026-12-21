using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Shortcuts;
using TPArch.Module.Interior.Services;
using TPArch.UI.Feedback;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Polyline = Autodesk.AutoCAD.DatabaseServices.Polyline;

[assembly: CommandClass(typeof(TPArch.Module.Interior.Commands.MoldingCommands))]

namespace TPArch.Module.Interior.Commands
{
    /// <summary>
    /// Chỉ trần (spec <c>docs/specs/interior/ceiling-molding.md</c>, người dùng chốt 20/12): vẽ như PLINE theo mặt tường (mép chỉ + gân nét mảnh, đầu vát 45°), N Từ nét, P quanh phòng
    /// (KHÔNG cắt ở cửa — chỉ trần không phải len chân tường), C mặt cắt (đặt biên dạng ở góc trần – tường). Mỗi chỉ = MỘT polyline thường mang dữ liệu — sửa bằng lệnh AutoCAD, tool
    /// nhận lại sau lệnh (<see cref="InteriorCommandNames.MoldingSyncAuto"/>).
    /// </summary>
    public sealed class MoldingCommands
    {
        private const string KeyFlip = "Flip";

        [CommandMethod(InteriorCommandNames.Molding)]
        public void Draw()
        {
            RoomCommands.RunShared("vẽ chỉ trần", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                MoldingPanelHost? host = InteriorRuntime.MoldingPanel;
                IReadOnlyList<MoldingProfile> library = host?.Library ?? MoldingLibraryRules.Merge(null);
                CeilingMolding template = MoldingDrawState.Template(library);
                double dash = MoldingPreview.DashSize(ed);
                MoldingPathJig? pathJig = null;
                MoldingSectionJig? sectionJig = null;
                MoldingRunJig? runJig = null;
                int drawn = 0;

                void Flip()
                {
                    if (runJig != null)
                    {
                        runJig.FlipLast();
                        if (runJig.Clicks.Count < 2)
                        {
                            MoldingDrawState.SectionFlip = runJig.Flip;
                        }
                    }
                    else if (sectionJig != null)
                    {
                        sectionJig.Flip = !sectionJig.Flip;
                        MoldingDrawState.SectionFlip = sectionJig.Flip;
                    }
                    else
                    {
                        template.WallLeft = !template.WallLeft;
                        MoldingDrawState.WallLeft = template.WallLeft;
                    }
                }

                // Phím một chạm F (bảng Phím tắt, thao tác Lật — như cửa / hốc; 21/12): lật ngay khi đang rê, không cần Enter. Tắt trong lượt hỏi phía (N / P — câu hỏi riêng).
                OneTouchKeys? keys = null;
                void KeysOn() => keys ??= new OneTouchKeys().Bind(ToolActions.Flip, Flip);
                void KeysOff()
                {
                    keys?.Dispose();
                    keys = null;
                }

                // Gọi lại lệnh vào thẳng cách vẽ lần trước (M Mặt bằng / N Từ nét / P Phòng / C Mặt cắt — người dùng 21/12); Enter / Esc ở lời nhắc đầu của cách nào cũng là xong lệnh.
                string mode = MoldingDrawState.Mode;
                string Hint(string m) => m == MoldingDrawState.ModeSection ? "mặt cắt · bấm góc trần" : m == MoldingDrawState.ModeLines ? "chọn nét mặt tường"
                    : m == MoldingDrawState.ModeRoom ? "bấm trong phòng" : "bấm theo mặt tường";

                IDisposable? panel = host?.ShowDraw(template, Hint(mode), patch =>
                {
                    if (patch.Flip)
                    {
                        Flip();
                    }
                    else
                    {
                        patch.ApplyTo(template);
                        MoldingDrawState.Save(template);
                        host.RefreshDraw(template, runJig != null ? "mặt cắt · bấm góc gấp, điểm cuối" : Hint(mode));
                    }

                    CursorNudge.Nudge(); // hình tạm vẽ lại ngay (AGENTS mục 16)
                });

                string? PlanMode()
                {
                    while (true)
                    {
                        var options = new PromptPointOptions("\nĐiểm đầu (theo mặt tường)") { AllowNone = true, AppendKeywordsToMessage = true };
                        MoldingModeKeys.Add(options.Keywords, MoldingDrawState.ModePlan);
                        options.Keywords.AddKey(KeyFlip, "F", "Lật");
                        PromptPointResult first = ed.GetPoint(options);
                        if (first.Status == PromptStatus.Keyword)
                        {
                            if (first.StringResult == KeyFlip)
                            {
                                Flip();
                                continue;
                            }

                            return MoldingModeKeys.ModeOf(first.StringResult);
                        }

                        if (first.Status != PromptStatus.OK)
                        {
                            return null;
                        }

                        pathJig = new MoldingPathJig(first.Value.TransformBy(ed.CurrentUserCoordinateSystem), template, dash);
                        bool keep = Path(ed, pathJig);
                        if (keep && pathJig.Points.Count >= 2)
                        {
                            List<Vector2> wall = pathJig.Points.ToList();
                            List<Vector2> edge = MoldingRules.EdgeFromWall(wall, false, template.WallLeft, template.Width, template.SquareEnds);
                            if (edge.Count >= 2)
                            {
                                CeilingMolding molding = Fresh(template);
                                BindAt(db, molding, wall[0] + ((wall[1] - wall[0]) * 0.5), MoldingPanelHost.DrawInRoom);
                                db.Run(tr => MoldingWriter.CreatePlan(tr, db, settings, db.CurrentSpaceId, edge, false, molding));
                                drawn++;
                            }
                        }

                        pathJig = null;
                    }
                }

                string? LinesMode()
                {
                    KeysOff(); // lượt hỏi phía có câu riêng [F Lật]
                    try
                    {
                        while (true)
                        {
                            var options = new PromptEntityOptions("\nChọn nét mặt tường") { AllowNone = true, AppendKeywordsToMessage = true };
                            options.SetRejectMessage("\nChọn Line / Polyline / Arc.");
                            options.AddAllowedClass(typeof(Curve), false);
                            MoldingModeKeys.Add(options.Keywords, MoldingDrawState.ModeLines);
                            PromptEntityResult picked = ed.GetEntity(options);
                            if (picked.Status == PromptStatus.Keyword)
                            {
                                return MoldingModeKeys.ModeOf(picked.StringResult);
                            }

                            if (picked.Status != PromptStatus.OK)
                            {
                                return null;
                            }

                            drawn += FromLine(ed, db, settings, template, picked.ObjectId) ? 1 : 0;
                        }
                    }
                    finally
                    {
                        KeysOn();
                    }
                }

                string? RoomMode()
                {
                    KeysOff();
                    try
                    {
                        while (true)
                        {
                            var options = new PromptPointOptions("\nBấm trong phòng") { AllowNone = true, AppendKeywordsToMessage = true };
                            MoldingModeKeys.Add(options.Keywords, MoldingDrawState.ModeRoom);
                            PromptPointResult picked = ed.GetPoint(options);
                            if (picked.Status == PromptStatus.Keyword)
                            {
                                return MoldingModeKeys.ModeOf(picked.StringResult);
                            }

                            if (picked.Status != PromptStatus.OK)
                            {
                                return null;
                            }

                            drawn += AroundRoom(ed, db, settings, template, picked.Value) ? 1 : 0;
                        }
                    }
                    finally
                    {
                        KeysOn();
                    }
                }

                string? SectionMode()
                {
                    sectionJig = new MoldingSectionJig(template, dash) { Flip = MoldingDrawState.SectionFlip };
                    try
                    {
                        (int placed, string? next) = Section(ed, db, settings, sectionJig, template, j => runJig = j, host);
                        drawn += placed;
                        return next;
                    }
                    finally
                    {
                        sectionJig = null;
                    }
                }

                KeysOn();
                try
                {
                    while (true)
                    {
                        host?.RefreshDraw(template, Hint(mode));
                        string? next = mode == MoldingDrawState.ModeSection ? SectionMode() : mode == MoldingDrawState.ModeLines ? LinesMode()
                            : mode == MoldingDrawState.ModeRoom ? RoomMode() : PlanMode();
                        if (next is null)
                        {
                            break;
                        }

                        mode = next;
                        MoldingDrawState.Mode = mode;
                    }
                }
                finally
                {
                    panel?.Dispose();
                    KeysOff();
                }

                if (drawn > 0)
                {
                    MoldingPanelHost.Touch(template.Profile.Code);
                    UpdateSchedules(db, settings);
                    ed.WriteMessage($"\nTP-Arch: đã vẽ {drawn} chỉ trần {template.Profile.Code}.");
                    Toasts.Success($"Đã vẽ {drawn} chỉ trần {template.Profile.Code}", "molding");
                }
            }, updateSchedules: false);
        }

        [CommandMethod(InteriorCommandNames.MoldingEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void Edit()
        {
            RoomCommands.RunShared("sửa chỉ trần", (doc, ed, settings) =>
            {
                MoldingPanelHost? panel = InteriorRuntime.MoldingPanel;
                MoldingPatch? patch = panel?.Pending;
                if (panel is null || patch is null || !ReferenceEquals(panel.Owner, doc))
                {
                    return;
                }

                panel.Pending = null;
                Database db = doc.Database;
                var ids = new List<ObjectId>();
                foreach (long handle in panel.Handles.DefaultIfEmpty(panel.Handle))
                {
                    if (db.TryGetObjectId(new Handle(handle), out ObjectId found) && !found.IsErased)
                    {
                        ids.Add(found);
                    }
                }

                if (ids.Count == 0)
                {
                    panel.Hide();
                    ed.WriteMessage("\nTP-Arch: chỉ đang chọn không còn trong bản vẽ.");
                    return;
                }

                // Chọn nhiều chỉ (21/12): ô vừa đổi áp cho mọi chỉ — một lệnh, một bước UNDO.
                var results = new List<(long Handle, CeilingMolding Molding)>();
                int deleted = 0;
                MoldingWriter.KeptLines = 0;
                db.Run(tr =>
                {
                    foreach (ObjectId id in ids)
                    {
                        if (!(tr.GetObject(id, OpenMode.ForWrite, false, true) is Polyline carrier) || !(MoldingEntities.Read(tr, carrier) is CeilingMolding before))
                        {
                            continue;
                        }

                        if (patch.Delete)
                        {
                            carrier.Erase();
                            MoldingWriter.Erased(tr, db, carrier);
                            deleted++;
                            continue;
                        }

                        CeilingMolding after = before.Clone();
                        patch.ApplyTo(after);
                        bool reshape = patch.Flip || patch.Profile != null || patch.Width.HasValue || patch.Height.HasValue || patch.SquareEnds.HasValue
                            || patch.EndA.HasValue || patch.EndB.HasValue;
                        if (reshape)
                        {
                            MoldingWriter.Reshape(tr, db, carrier, before, after, patch.Flip);
                        }
                        else
                        {
                            MoldingWriter.Write(tr, db, carrier, after);
                        }

                        results.Add((id.Handle.Value, after));
                    }
                });

                if (deleted > 0 || results.Count > 0)
                {
                    UpdateSchedules(db, settings); // bảng chỉ trần: dài / đơn giá / mã đổi
                }

                ReportKept();

                if (deleted > 0)
                {
                    panel.Hide();
                    ed.WriteMessage(deleted == 1 ? "\nTP-Arch: đã xóa chỉ trần." : $"\nTP-Arch: đã xóa {deleted} chỉ trần.");
                    return;
                }

                if (results.Count > 0)
                {
                    ed.SetImpliedSelection(ids.Where(i => results.Any(r => r.Handle == i.Handle.Value)).ToArray());
                    panel.ShowEdit(doc, results);
                }
            }, updateSchedules: false);
        }

        /// <summary>
        /// ⌖ Nét trần: bấm trong phòng (mặt bằng) hoặc bấm NÉT TRẦN trên mặt cắt triển khai (người dùng 21/12) → chỉ gắn phòng, cos theo trần chỗ bấm (vùng giật cấp cộng phần nâng;
        /// mặt cắt: cao tấm trần được bấm, làm tròn về cao trần gần nhất của phòng). Chọn nhiều chỉ → gắn cả nhóm. Vẫn sửa cos tự do sau đó.
        /// </summary>
        [CommandMethod(InteriorCommandNames.MoldingBind, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void Bind()
        {
            RoomCommands.RunShared("gắn chỉ vào phòng", (doc, ed, settings) =>
            {
                MoldingPanelHost? panel = InteriorRuntime.MoldingPanel;
                if (panel is null || !panel.IsEditing || !ReferenceEquals(panel.Owner, doc))
                {
                    return;
                }

                Database db = doc.Database;
                List<ObjectId> ids = Live(db, panel);
                if (ids.Count == 0)
                {
                    panel.Hide();
                    return;
                }

                PromptPointResult picked = ed.GetPoint(new PromptPointOptions("\nBấm trong phòng hoặc nét trần trên mặt cắt") { AllowNone = true });
                var results = new List<(long Handle, CeilingMolding Molding)>();
                CeilingMolding? bound = null;
                if (picked.Status == PromptStatus.OK)
                {
                    Vector2 point = picked.Value.TransformBy(ed.CurrentUserCoordinateSystem).ToVector2();
                    bool inPlan = doc.ReadOnly(tr => RoomAt(tr, db, point) != null);
                    MoldingCeilingPick? section = inPlan ? null : MoldingCeilingPick.At(ed, db, picked.Value);
                    db.Run(tr =>
                    {
                        Room? room = inPlan ? RoomAt(tr, db, point) : section != null ? RoomById(tr, db, section.RoomId) : null;
                        foreach (ObjectId id in ids)
                        {
                            if (!(tr.GetObject(id, OpenMode.ForWrite, false, true) is Polyline carrier) || !(MoldingEntities.Read(tr, carrier) is CeilingMolding molding))
                            {
                                continue;
                            }

                            if (room != null)
                            {
                                Attach(molding, room, inPlan ? point : (Vector2?)null);
                                if (!inPlan && section?.Height is double height)
                                {
                                    molding.Elevation = MoldingRules.SnapCeilingElevation(room, room.FloorElevation + height);
                                }

                                MoldingWriter.Write(tr, db, carrier, molding);
                                bound = molding;
                            }

                            results.Add((id.Handle.Value, molding));
                        }
                    });
                }

                if (picked.Status == PromptStatus.OK && bound is null)
                {
                    ed.WriteMessage("\nTP-Arch: điểm bấm không nằm trong phòng TP-Arch nào, cũng không trên nét trần mặt cắt — chỉ giữ cos tự do.");
                    Toasts.Warning("Không thấy phòng / nét trần ở điểm này — chỉ giữ Tự do", "molding");
                }
                else if (bound != null)
                {
                    UpdateSchedules(db, settings); // cột Phòng của bảng chỉ trần
                    Toasts.Success($"Chỉ theo {bound.RoomName} · cos {MoldingRules.ElevationText(bound.Elevation)}", "molding");
                }

                if (results.Count == 0)
                {
                    results = doc.ReadOnly(tr => ids.Select(id => (id.Handle.Value, MoldingEntities.Read(tr, id))).Where(r => r.Item2 != null)
                        .Select(r => (r.Item1, r.Item2!)).ToList());
                }

                if (results.Count > 0)
                {
                    ed.SetImpliedSelection(ids.ToArray());
                    panel.ShowEdit(doc, results);
                }
            }, updateSchedules: false);
        }

        /// <summary>Bảng thống kê chỉ trần (CT4): AutoCAD Table — mã, tên, mã NCC, cỡ, phòng, dài theo mặt tường, đơn giá, thành tiền; vẽ / sửa / xóa chỉ là bảng tự cập nhật.</summary>
        [CommandMethod(InteriorCommandNames.MoldingSchedule)]
        public void PlaceSchedule()
        {
            RoomCommands.RunShared("đặt bảng thống kê chỉ trần", (doc, ed, settings) =>
            {
                PromptPointResult result = ed.GetPoint("\nGóc trái trên bảng thống kê chỉ trần: ");
                if (result.Status != PromptStatus.OK)
                {
                    return;
                }

                Point3d topLeft = result.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                Database db = doc.Database;
                var schedule = new MoldingSchedule { Scale = settings.DrawingScale > 0 ? settings.DrawingScale : 100 };
                int rows = 0;
                db.Run(tr => MoldingScheduleRenderer.Create(tr, db, settings, schedule, topLeft, out rows));
                ed.WriteMessage($"\nTP-Arch: đã đặt bảng thống kê chỉ trần ({rows} dòng) — vẽ / sửa / xóa chỉ là bảng tự cập nhật.");
                Toasts.Success(rows == 0 ? "Đã đặt bảng chỉ trần (chưa có chỉ nào)" : $"Đã đặt bảng chỉ trần · {rows} dòng", "molding");
            }, updateSchedules: false);
        }

        /// <summary>⌖ lấy biên dạng: chọn polyline kín vẽ trên mặt cắt + góc trần – tường → biên dạng mới (bảng nhập Mã / Tên / Vật liệu) hoặc thay hình biên dạng đang có.</summary>
        [CommandMethod(InteriorCommandNames.MoldingPick)]
        public void Pick()
        {
            RoomCommands.RunShared("lấy biên dạng chỉ", (doc, ed, settings) =>
            {
                MoldingPanelHost? panel = InteriorRuntime.MoldingPanel;
                MoldingPickRequest request = panel?.PendingPick ?? new MoldingPickRequest();
                if (panel != null)
                {
                    panel.PendingPick = null;
                }

                var options = new PromptEntityOptions("\nChọn polyline kín (biên dạng chỉ)");
                options.SetRejectMessage("\nChỉ nhận polyline.");
                options.AddAllowedClass(typeof(Polyline), false);
                PromptEntityResult picked = ed.GetEntity(options);
                if (picked.Status != PromptStatus.OK)
                {
                    return;
                }

                (List<Vector2> Points, bool Closed)? read = doc.ReadOnly(tr => CurvePoints.Read((Entity)tr.GetObject(picked.ObjectId, OpenMode.ForRead)));
                if (read is null || read.Value.Points.Count < 3)
                {
                    Toasts.Warning("Cần polyline kín có từ 3 đỉnh", "molding");
                    return;
                }

                List<Vector2> outline = read.Value.Points;
                var corner = new Vector2(outline.Min(p => p.X), outline.Max(p => p.Y)); // Enter = góc trên trái khung bao
                var cornerOptions = new PromptPointOptions("\nGóc trần – tường <trên trái>") { AllowNone = true };
                PromptPointResult cornerResult = ed.GetPoint(cornerOptions);
                if (cornerResult.Status == PromptStatus.OK)
                {
                    corner = cornerResult.Value.TransformBy(ed.CurrentUserCoordinateSystem).ToVector2();
                }
                else if (cornerResult.Status != PromptStatus.None)
                {
                    return;
                }

                List<Vector2>? local = MoldingRules.Normalize(outline, corner);
                if (local is null)
                {
                    Toasts.Warning($"Hình quá nhỏ (dưới {MoldingRules.MinSize:0} mm)", "molding");
                    return;
                }

                IReadOnlyList<MoldingProfile> library = panel?.Library ?? MoldingLibraryRules.Merge(null);
                var points = local.Select(p => new MoldingPoint(p.X, p.Y)).ToList();
                if (!string.IsNullOrEmpty(request.Code) && MoldingDrawState.Find(library, request.Code) is MoldingProfile existing && !MoldingProfiles.IsBuiltIn(existing.Code))
                {
                    MoldingProfile updated = existing.Clone();
                    updated.Points = points;
                    MoldingLibraryStore.Write(TpaFolder.MoldingsFolder, updated);
                    panel?.ReloadLibrary();
                    Toasts.Success($"Đã lấy lại hình {updated.Code} ({updated.Height:0}×{updated.Width:0})", "molding");
                    return;
                }

                var profile = new MoldingProfile
                {
                    Code = MoldingLibraryRules.NextCode(library.Select(p => p.Code)),
                    Name = string.Empty,
                    Material = string.Empty,
                    SupplierCode = string.Empty,
                    Points = points,
                };
                if (panel is null)
                {
                    MoldingLibraryStore.Write(TpaFolder.MoldingsFolder, profile);
                    ed.WriteMessage($"\nTP-Arch: đã lưu biên dạng {profile.Code}.");
                    return;
                }

                panel.SavedNew(profile, request);
            }, updateSchedules: false);
        }

        /// <summary>Chuột phải biên dạng → Chèn ra bản vẽ: polyline kín cỡ thật (góc trần – tường tại điểm bấm) để sửa rồi "Lấy lại hình".</summary>
        [CommandMethod(InteriorCommandNames.MoldingInsert)]
        public void Insert()
        {
            RoomCommands.RunShared("chèn biên dạng chỉ", (doc, ed, settings) =>
            {
                MoldingPanelHost? panel = InteriorRuntime.MoldingPanel;
                string code = panel?.PendingInsert ?? MoldingDrawState.Code;
                if (panel != null)
                {
                    panel.PendingInsert = null;
                }

                IReadOnlyList<MoldingProfile> library = panel?.Library ?? MoldingLibraryRules.Merge(null);
                MoldingProfile profile = MoldingDrawState.Find(library, code) ?? MoldingProfiles.BuiltIn[0];
                PromptPointResult at = ed.GetPoint(new PromptPointOptions($"\nĐiểm đặt {profile.Code} (góc trần – tường)"));
                if (at.Status != PromptStatus.OK)
                {
                    return;
                }

                Vector2 corner = at.Value.TransformBy(ed.CurrentUserCoordinateSystem).ToVector2();
                Database db = doc.Database;
                db.Run(tr => MoldingWriter.CreatePlain(tr, db, MoldingRules.SectionOutline(profile.Vectors(), corner, false)));
                Toasts.Info($"Sửa hình {profile.Code} rồi bấm Lấy lại hình (Thư viện)", "molding");
            }, updateSchedules: false);
        }

        /// <summary>
        /// EditSync tự gửi sau MOVE / ROTATE / MIRROR / SCALE / COPY / ERASE / grip polyline chỉ (AGENTS mục 29 — tool nhận lại, không trả về): mặt bằng vẽ lại nét gân theo hình mới;
        /// mặt cắt bị SCALE → cỡ theo; bản chép thành chỉ riêng (nét gân chép theo bị bỏ, vẽ lại — không nét trùng); xóa polyline → xóa nét gân. Ctrl+Z một lần lùi cả thao tác.
        /// </summary>
        [CommandMethod(InteriorCommandNames.MoldingSyncAuto, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void SyncAuto()
        {
            Database? current = AcApp.DocumentManager.MdiActiveDocument?.Database;
            HashSet<long>? scope = current is null ? null : EditSync.TakeScope(current, InteriorCommandNames.MoldingSyncAuto);
            if (scope is null)
            {
                return;
            }

            RoomCommands.RunShared("đồng bộ chỉ trần", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                int changed = 0;
                int erased = 0;
                MoldingWriter.KeptLines = 0;
                db.Run(tr =>
                {
                    var parts = new List<ObjectId>();
                    foreach (long handle in scope)
                    {
                        if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || !id.ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(Polyline))))
                        {
                            continue;
                        }

                        DBObject obj = tr.GetObject(id, OpenMode.ForRead, true);
                        if (id.IsErased)
                        {
                            if (MoldingEntities.IsCarrier(obj))
                            {
                                MoldingWriter.Erased(tr, db, obj);
                                erased++;
                            }

                            continue;
                        }

                        if (MoldingEntities.PartOwner(obj) != 0)
                        {
                            parts.Add(id);
                            continue;
                        }

                        if (!MoldingEntities.IsCarrier(obj) || !MoldingEntities.Changed((Polyline)obj) || !(MoldingEntities.Read(tr, obj) is CeilingMolding molding))
                        {
                            continue;
                        }

                        obj.UpgradeOpen();
                        MoldingWriter.Resync(tr, db, (Polyline)obj, molding);
                        changed++;
                    }

                    foreach (ObjectId id in parts)
                    {
                        if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Entity part && StrayPart(tr, db, part))
                        {
                            part.UpgradeOpen();
                            part.Erase(); // nét gân chép theo bản COPY / mồ côi — bản chép đã có nét riêng
                        }
                    }
                });

                if (changed > 0 || erased > 0)
                {
                    UpdateSchedules(db, settings); // MOVE / grip / COPY / ERASE chỉ → dài trong bảng đổi
                }

                ReportKept();

                MoldingPanelHost? panel = InteriorRuntime.MoldingPanel;
                if (panel?.IsEditing == true && ReferenceEquals(panel.Owner, doc) && (changed > 0 || erased > 0))
                {
                    // Bảng đang sửa một / nhiều chỉ: số mới sau MOVE / grip; chỉ bị xóa rời khỏi nhóm; hết chỉ → đóng.
                    List<ObjectId> live = Live(db, panel);
                    var items = doc.ReadOnly(tr => live.Select(id => (id.Handle.Value, MoldingEntities.Read(tr, id))).Where(r => r.Item2 != null).Select(r => (r.Item1, r.Item2!)).ToList());
                    if (items.Count == 0)
                    {
                        panel.Hide();
                    }
                    else
                    {
                        panel.ShowEdit(doc, items);
                    }
                }
            }, updateSchedules: false);
        }

        /// <summary>Phạm vi có polyline chỉ vừa đổi hình / bị xóa / là bản chép, hoặc nét gân chép theo → cần lệnh đồng bộ (chỉ đọc).</summary>
        internal static bool NeedsSync(Transaction tr, Database db, ICollection<long> scope)
        {
            RXClass polylineClass = RXObject.GetClass(typeof(Polyline));
            foreach (long handle in scope)
            {
                if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || !id.ObjectClass.IsDerivedFrom(polylineClass))
                {
                    continue;
                }

                try
                {
                    DBObject obj = tr.GetObject(id, OpenMode.ForRead, true);
                    if (MoldingEntities.IsCarrier(obj) && (obj.IsErased || MoldingEntities.Changed((Polyline)obj)))
                    {
                        return true;
                    }

                    if (!obj.IsErased && obj is Entity part && StrayPart(tr, db, part))
                    {
                        return true;
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Không mở được (đang xóa / UNDO) — bỏ qua.
                }
            }

            return false;
        }

        /// <summary>Nét gân không còn thuộc chỉ nào (chỉ gốc mất / không liệt kê nét này — tức là bản COPY chép theo).</summary>
        private static bool StrayPart(Transaction tr, Database db, Entity part)
        {
            long owner = MoldingEntities.PartOwner(part);
            if (owner == 0)
            {
                return false;
            }

            if (!db.TryGetObjectId(new Handle(owner), out ObjectId ownerId) || ownerId.IsErased)
            {
                return true;
            }

            MoldingMark? mark = MoldingEntities.ReadMark(tr.GetObject(ownerId, OpenMode.ForRead));
            return mark is null || !mark.Parts.Contains(part.Handle.Value);
        }

        /// <summary>Rê như PLINE: bấm = thêm điểm, F lật, U lùi, Enter / Space xong; Esc = dừng (giữ đoạn đã bấm như PLINE). false = không có gì để vẽ.</summary>
        private static bool Path(Editor ed, MoldingPathJig jig)
        {
            while (true)
            {
                PromptResult result = ed.Drag(jig);
                if (result.Status == PromptStatus.Keyword)
                {
                    if (result.StringResult == MoldingPathJig.KeyFlip)
                    {
                        jig.Template.WallLeft = !jig.Template.WallLeft;
                        MoldingDrawState.WallLeft = jig.Template.WallLeft;
                    }
                    else if (result.StringResult == MoldingPathJig.KeyUndo && !jig.Undo())
                    {
                        return false;
                    }

                    continue;
                }

                if (result.Status == PromptStatus.OK)
                {
                    jig.Add(jig.Cursor);
                    continue;
                }

                return jig.Points.Count >= 2;
            }
        }

        /// <summary>Nét CAD người dùng đã tự sửa nên chỉ không trả lại / không cắt → một dòng báo (spec ceiling-molding "Chỉ che nét thấy").</summary>
        private static void ReportKept()
        {
            int kept = MoldingWriter.KeptLines;
            MoldingWriter.KeptLines = 0;
            if (kept > 0)
            {
                Toasts.Warning($"Giữ {kept} nét bạn đã tự sửa sau chỉ", "molding");
            }
        }

        /// <summary>
        /// C: chỉ trên mặt cắt (người dùng 21/12): bấm góc trần → bấm các góc gấp của tường → điểm cuối, Enter xong (MỘT điểm + Enter = biên dạng cắt đơn như cũ). Trong lúc bấm:
        /// F lật biên dạng ở góc vừa bấm, C đổi đầu (cắt → thấy → cụt), U lùi. Enter khi chưa bấm góc trần / Esc → về lời nhắc chính.
        /// </summary>
        private static (int Placed, string? Next) Section(Editor ed, Database db, ProjectSettings settings, MoldingSectionJig jig, CeilingMolding template,
            Action<MoldingRunJig?> track, MoldingPanelHost? host)
        {
            int placed = 0;
            while (true)
            {
                PromptResult result = ed.Drag(jig);
                if (result.Status == PromptStatus.Keyword)
                {
                    if (result.StringResult == MoldingSectionJig.KeyFlip)
                    {
                        jig.Flip = !jig.Flip;
                        MoldingDrawState.SectionFlip = jig.Flip;
                    }
                    else
                    {
                        return (placed, MoldingModeKeys.ModeOf(result.StringResult));
                    }

                    continue;
                }

                if (result.Status != PromptStatus.OK || double.IsNaN(jig.Cursor.X))
                {
                    return (placed, null);
                }

                var run = new MoldingRunJig(jig.Cursor, template, jig.Flip, MoldingPreview.DashSize(ed)) { EndB = MoldingDrawState.RunEnd };
                track(run);
                host?.RefreshDraw(template, "mặt cắt · bấm góc gấp, điểm cuối");
                bool? done = null;
                try
                {
                    while (done is null)
                    {
                        PromptResult step = ed.Drag(run);
                        if (step.Status == PromptStatus.Keyword)
                        {
                            switch (step.StringResult)
                            {
                                case MoldingRunJig.KeyFlip:
                                    run.FlipLast();
                                    break;
                                case MoldingRunJig.KeyEnd:
                                    run.NextEnd();
                                    MoldingDrawState.RunEnd = run.EndB; // nhớ cho lần vẽ sau (AGENTS mục 22)
                                    break;
                                case MoldingRunJig.KeyUndo:
                                    if (!run.Undo())
                                    {
                                        done = false; // lùi hết → bấm lại góc trần
                                    }

                                    break;
                            }

                            continue;
                        }

                        if (step.Status == PromptStatus.OK)
                        {
                            if (!double.IsNaN(run.Cursor.X))
                            {
                                run.Add(run.Cursor);
                            }
                        }
                        else
                        {
                            done = step.Status == PromptStatus.None;
                        }
                    }
                }
                finally
                {
                    track(null);
                    host?.RefreshDraw(template, "mặt cắt · bấm góc trần");
                }

                if (done != true)
                {
                    if (done is null)
                    {
                        return (placed, null);
                    }

                    continue;
                }

                CeilingMolding molding = Fresh(template);
                MoldingRun? data = run.Run(false);
                if (data is null)
                {
                    jig.Flip = run.Flip;
                    MoldingDrawState.SectionFlip = run.Flip;
                    List<Vector2> outline = MoldingRules.SectionOutline(MoldingRules.Scaled(molding), run.First, run.Flip);
                    db.Run(tr => MoldingWriter.CreateSection(tr, db, settings, db.CurrentSpaceId, outline, molding));
                }
                else
                {
                    MoldingWriter.KeptLines = 0;
                    db.Run(tr => MoldingWriter.CreateRun(tr, db, settings, db.CurrentSpaceId, data, molding));
                    ReportKept();
                }

                placed++;
            }
        }

        /// <summary>N: chọn nét có sẵn (Line / Polyline / Arc) làm mặt tường. Nét kín → chỉ nằm TRONG; nét hở → phía nhớ lần trước, F lật trước khi xong.</summary>
        private static bool FromLine(Editor ed, Database db, ProjectSettings settings, CeilingMolding template, ObjectId picked)
        {
            (List<Vector2> Points, bool Closed)? read = db.Run(tr => CurvePoints.Read((Entity)tr.GetObject(picked, OpenMode.ForRead)));
            if (read is null || read.Value.Points.Count < 2)
            {
                Toasts.Warning("Nét này chưa đọc được — vẽ bằng cách bấm điểm", "molding");
                return false;
            }

            List<Vector2> wall = Polyline2.RemoveDuplicates(read.Value.Points, read.Value.Closed);
            bool closed = read.Value.Closed && wall.Count >= 3;
            CeilingMolding molding = Fresh(template);
            if (closed)
            {
                molding.WallLeft = Polyline2.SignedArea(wall) < 0; // CCW: trong = bên trái → tường bên phải
            }
            else if (!ConfirmSide(ed, wall, molding))
            {
                return false;
            }

            List<Vector2> edge = MoldingRules.EdgeFromWall(wall, closed, molding.WallLeft, molding.Width, molding.SquareEnds);
            if (edge.Count < 2)
            {
                return false;
            }

            BindAt(db, molding, Polyline2.Centroid(edge), MoldingPanelHost.DrawInRoom);
            db.Run(tr => MoldingWriter.CreatePlan(tr, db, settings, db.CurrentSpaceId, edge, closed, molding));
            return true;
        }

        /// <summary>Nét hở: hiện chỉ tạm, F lật phía, Enter / Space xong.</summary>
        private static bool ConfirmSide(Editor ed, IReadOnlyList<Vector2> wall, CeilingMolding molding)
        {
            double dash = MoldingPreview.DashSize(ed);
            using (var preview = new TransientPreview())
            {
                while (true)
                {
                    MoldingPreview.Freeze(preview, MoldingPreview.Plan(wall, false, molding, dash));
                    var ask = new PromptKeywordOptions("\nPhía chỉ") { AllowNone = true, AppendKeywordsToMessage = true };
                    ask.Keywords.AddKey(KeyFlip, "F", "Lật");
                    PromptResult result = ed.GetKeywords(ask);
                    if (result.Status == PromptStatus.Keyword && result.StringResult == KeyFlip)
                    {
                        molding.WallLeft = !molding.WallLeft;
                        MoldingDrawState.WallLeft = molding.WallLeft;
                        continue;
                    }

                    return result.Status == PromptStatus.OK || result.Status == PromptStatus.None;
                }
            }
        }

        /// <summary>P: bấm trong phòng → chỉ quanh mặt trong tường (phòng TP-Arch, không có thì vùng kín nét CAD như BOUNDARY). Không cắt ở cửa (chỉ trần — người dùng chốt 20/12).</summary>
        private static bool AroundRoom(Editor ed, Database db, ProjectSettings settings, CeilingMolding template, Point3d picked)
        {
            Vector2 point = picked.TransformBy(ed.CurrentUserCoordinateSystem).ToVector2();
            Room? room = db.Run(tr => RoomAt(tr, db, point));
            List<Vector2>? boundary = room != null ? room.Points.ToList() : RoomCommands.TraceCadBoundary(ed, picked);
            if (boundary is null || boundary.Count < 3)
            {
                Toasts.Warning("Không thấy vùng kín ở điểm này", "molding");
                return false;
            }

            boundary = Polyline2.RemoveDuplicates(boundary, true);
            if (Polyline2.SignedArea(boundary) < 0)
            {
                boundary.Reverse(); // CCW: trong phòng bên trái → tường bên phải
            }

            CeilingMolding molding = Fresh(template);
            molding.WallLeft = false;
            List<Vector2> edge = MoldingRules.EdgeFromWall(boundary, true, false, molding.Width, molding.SquareEnds);
            if (edge.Count < 3)
            {
                return false;
            }

            if (room != null && MoldingPanelHost.DrawInRoom)
            {
                Attach(molding, room, point);
            }

            db.Run(tr => MoldingWriter.CreatePlan(tr, db, settings, db.CurrentSpaceId, edge, true, molding));
            return true;
        }

        /// <summary>Chỉ mới từ mẫu (mã riêng, giữ cỡ / cos / tùy chọn).</summary>
        private static CeilingMolding Fresh(CeilingMolding template)
        {
            CeilingMolding molding = template.Clone();
            molding.Id = Guid.NewGuid().ToString("N");
            return molding;
        }

        /// <summary>Gạt Phòng lúc vẽ → gắn phòng chứa điểm (nếu có). Đọc bản vẽ trong giao dịch riêng.</summary>
        private static void BindAt(Database db, CeilingMolding molding, Vector2 point, bool inRoom)
        {
            if (inRoom)
            {
                db.Run(tr => BindAt(tr, db, molding, point, true));
            }
        }

        /// <summary>Chỉ đang chọn (một hoặc nhiều) còn trong bản vẽ.</summary>
        private static List<ObjectId> Live(Database db, MoldingPanelHost panel)
        {
            var ids = new List<ObjectId>();
            foreach (long handle in panel.Handles.DefaultIfEmpty(panel.Handle))
            {
                if (handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && !ids.Contains(id))
                {
                    ids.Add(id);
                }
            }

            return ids;
        }

        /// <summary>Vẽ lại bảng thống kê chỉ trần (nếu có) — cùng lệnh, cùng bước UNDO.</summary>
        private static void UpdateSchedules(Database db, ProjectSettings settings) => db.Run(tr => MoldingScheduleRenderer.UpdateAll(tr, db, settings));

        private static Room? RoomById(Transaction tr, Database db, string id) =>
            RoomReader.All(tr, db).Select(r => r.Room).FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.Ordinal));

        private static bool BindAt(Transaction tr
, Database db, CeilingMolding molding, Vector2 point, bool inRoom)
        {
            if (!inRoom || !(RoomAt(tr, db, point) is Room room))
            {
                return false;
            }

            Attach(molding, room, point);
            return true;
        }

        private static void Attach(CeilingMolding molding, Room room, Vector2? point)
        {
            molding.RoomId = room.Id;
            molding.RoomName = string.IsNullOrWhiteSpace(room.Number) ? room.Name : $"{room.Name} {room.Number}";
            molding.Elevation = MoldingRules.RoomCeilingElevation(room, point);
        }

        /// <summary>Phòng TP-Arch có biên chứa điểm (đọc một lần cho lệnh).</summary>
        private static Room? RoomAt(Transaction tr, Database db, Vector2 point)
        {
            foreach (RoomItem item in RoomReader.All(tr, db))
            {
                IReadOnlyList<Vector2> pts = item.Room.Points;
                if (pts.Count >= 3 && PolygonClip.Contains(pts, point))
                {
                    return item.Room;
                }
            }

            return null;
        }
    }
}
