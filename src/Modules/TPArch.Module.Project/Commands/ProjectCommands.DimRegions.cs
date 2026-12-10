using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;
using TPArch.UI.Feedback;
using TPArch.UI.State;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Dim QUÉT CHỌN (V8a, spec <c>docs/specs/project/annotate-free.md</c> mục 1 — người dùng chốt 08/12: "Quét chọn vùng", "Tự theo, giữ chỗ sửa tay", "Dim được" trên nét
    /// CAD chưa chuẩn hóa):
    /// <list type="bullet">
    /// <item><c>TPA_DIM_AUTO</c> (nút Dim): quét chọn tường / cửa / cột / nét CAD (nhận cả lựa chọn sẵn) → bộ dim 4 phía theo quy chuẩn dim chung (AGENTS.md mục 30). Chạy
    /// trên bản vẽ trống lưới / tầng (mục 34); có trục lưới đi qua vùng thì thêm hàng trục + tổng theo trục. Một bước UNDO.</item>
    /// <item><c>TPA_DIM_SYNC_AUTO</c>: tool tự gửi sau khi tường / cửa của một bộ đang Đồng bộ đổi (<see cref="DimRegionWatcher"/>) — chỉ vẽ lại dim đổi.</item>
    /// <item><c>TPA_DIM_SET_EDIT</c>: mini panel Bộ dim gửi — bật / tắt phía, Đồng bộ | Riêng, Cập nhật, Gốc, Xóa.</item>
    /// </list>
    /// </summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>Các phía dim lần trước người dùng chọn trên mini panel — bộ mới dùng luôn (mục 22).</summary>
        private const string DimSidesKey = "annotate.dim.sides";

        [CommandMethod(ProjectCommandNames.DimAuto, CommandFlags.UsePickSet)]
        public void DimAutoCommand()
        {
            Run("dim", (doc, ed, service) =>
            {
                if (BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                    return; // dim vẽ lúc REFEDIT / BEDIT sẽ lọt vào block đang sửa (16/11)
                }

                ObjectId[]? ids = AskDimSelection(ed);
                if (ids is null)
                {
                    return;
                }

                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                Vector3d ucsX = ed.CurrentUserCoordinateSystem.CoordinateSystem3d.Xaxis;
                double angle = Math.Atan2(ucsX.Y, ucsX.X); // phương dim = UCS lúc quét (mặt bằng xoay: đặt UCS theo mặt bằng rồi dim)
                string sides = DimRegionRules.NormalizeSides(ToolState.GetString(DimSidesKey, DimSides.All));
                var timer = new RedrawTimer();
                var warnings = new List<string>();
                bool unreadable = false;
                DimRegionOutcome? outcome = db.Run(tr =>
                {
                    DimRegionSet? set = DimRegionStore.Read(tr, db);
                    if (set is null)
                    {
                        unreadable = true;
                        return null;
                    }

                    var renderer = new ViewRenderer(tr, db, settings, project);
                    List<long> members = renderer.DimMembers(ids);
                    timer.Step("doc");
                    if (members.Count == 0)
                    {
                        return null;
                    }

                    DimRegionOutcome result = renderer.DimSelection(set, members, angle, sides);
                    timer.Step("ve");
                    DimRegionStore.Write(tr, db, set);
                    if (result.LegacyReplaced > 0)
                    {
                        DimStyles.PurgeLegacy(tr, db); // bộ dim cũ vừa thay → kiểu dim cũ TPA_DIM_ hết dùng thì xóa
                    }

                    warnings.AddRange(renderer.Warnings);
                    return result;
                });
                timer.Step("ghi");
                timer.Log("Dim quét chọn");

                try
                {
                    ed.SetImpliedSelection(Array.Empty<ObjectId>());
                }
                catch (System.Exception)
                {
                    // Không bỏ chọn được.
                }

                if (unreadable)
                {
                    ed.WriteMessage("\nTP-Arch: " + DimRegionStore.UnreadableMessage);
                    Toasts.Warning("Dữ liệu bộ dim không đọc được — cập nhật TP-Arch");
                    return;
                }

                if (outcome is null || outcome.Dims == 0)
                {
                    ed.WriteMessage("\nTP-Arch: vùng quét không có gì để dim — quét tường, cửa, cột hoặc nét CAD.");
                    Toasts.Info("Vùng quét không có gì để dim");
                    return;
                }

                string kept = outcome.Hand > 0 ? $", giữ {outcome.Hand} dim đã sửa tay" : string.Empty;
                string legacy = outcome.LegacyReplaced > 0 ? " Bộ dim cũ theo lưới đã được thay." : string.Empty;
                ed.WriteMessage($"\nTP-Arch: đã dim {outcome.Dims} đoạn (vẽ mới {outcome.Created}{kept}).{legacy} Sửa tường / cửa là dim tự theo; bấm một dim để chỉnh bộ dim.");
                Toasts.Success($"Đã dim {outcome.Dims} đoạn");
                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>Tool tự gửi sau khi tường / cửa của bộ dim đang Đồng bộ đổi: vẽ lại đúng các dim đổi (không hỏi, không báo — như các lệnh đồng bộ khác).</summary>
        [CommandMethod(ProjectCommandNames.DimSyncAuto, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void DimSyncAutoCommand()
        {
            Run("cập nhật dim", (doc, ed, service) =>
            {
                Database db = doc.Database;
                List<string> ids = DimRegionWatcher.TakePending(db);
                bool doorTags = DimRegionWatcher.TakeDoorTags(db); // ký hiệu cửa tool vẽ (V8b) cần cập nhật chữ — chung lệnh theo sau
                bool doorBoards = DimRegionWatcher.TakeDoorBoards(db); // bảng thống kê cửa (spec project/door-board.md B3)
                if (ids.Count == 0 && !doorTags && !doorBoards)
                {
                    return; // lệnh gửi trùng / người dùng tự gõ
                }

                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var timer = new RedrawTimer();
                bool unmatched = false;
                db.Run(tr =>
                {
                    if (doorTags)
                    {
                        SyncDoorTags(tr, db, settings, link => link.WallHandle != 0);
                    }

                    if (doorBoards)
                    {
                        SyncDoorBoards(tr, db, settings, project);
                    }

                    DimRegionSet? set = ids.Count == 0 ? null : DimRegionStore.Read(tr, db);
                    if (set is null)
                    {
                        return;
                    }

                    var renderer = new ViewRenderer(tr, db, settings, project);
                    foreach (DimRegion region in set.Regions.Where(r => r.Follows && ids.Contains(r.Id)).ToList())
                    {
                        unmatched |= renderer.SyncDimRegion(set, region, discardEdits: false, userRun: false).Unmatched;
                    }

                    timer.Step("ve");
                    DimRegionStore.Write(tr, db, set);
                });
                timer.Step("ghi");
                timer.Log("Dim tự theo");
                if (unmatched)
                {
                    // Cả hình bị lật / phóng kèm dim: không nhận lại được → giữ nguyên, báo ngắn (mục 29).
                    ed.WriteMessage("\nTP-Arch: " + ViewRenderer.UnmatchedMessage);
                    Toasts.Warning("Bộ dim không còn khớp hình — đã chuyển Riêng");
                }

                RefreshDimPanel(doc);
            });
        }

        /// <summary>Mini panel Bộ dim gửi: bật / tắt phía, Đồng bộ | Riêng, Cập nhật (giữ sửa tay), Gốc (bỏ sửa tay), Xóa bộ. Một bước UNDO.</summary>
        [CommandMethod(ProjectCommandNames.DimSetEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void DimSetEditCommand()
        {
            Run("sửa bộ dim", (doc, ed, service) =>
            {
                DimRegionPanelHost? panel = ProjectRuntime.DimPanel;
                List<DimSetPatch> patches = panel?.TakePending() ?? new List<DimSetPatch>();
                if (patches.Count == 0 || panel is null)
                {
                    return;
                }

                if (!ReferenceEquals(panel.Owner, doc))
                {
                    panel.Hide(); // panel của bản vẽ khác (đã chuyển bản vẽ)
                    return;
                }

                if (BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                    return;
                }

                Database db = doc.Database;
                string regionId = patches[0].RegionId;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                bool unreadable = false;
                bool gone = false;
                bool deleted = false;
                string? sides = null;
                DimRegionOutcome? outcome = null;
                var timer = new RedrawTimer();
                db.Run(tr =>
                {
                    DimRegionSet? set = DimRegionStore.Read(tr, db);
                    if (set is null)
                    {
                        unreadable = true;
                        return;
                    }

                    DimRegion? region = set.Regions.FirstOrDefault(r => string.Equals(r.Id, regionId, StringComparison.Ordinal));
                    if (region is null)
                    {
                        gone = true;
                        return;
                    }

                    bool redraw = false;
                    bool discard = false;
                    foreach (DimSetPatch patch in patches.Where(p => string.Equals(p.RegionId, regionId, StringComparison.Ordinal)))
                    {
                        if (patch.Side is char side)
                        {
                            region.Sides = DimRegionRules.ToggleSide(region.Sides, side);
                            sides = region.Sides;
                            redraw = true;
                        }

                        if (patch.Own is bool own)
                        {
                            region.Own = own;
                            redraw |= !own; // về Đồng bộ → theo tường ngay
                        }

                        switch (patch.Action)
                        {
                            case DimSetPatch.Update:
                                redraw = true;
                                break;
                            case DimSetPatch.Reset:
                                redraw = true;
                                discard = true;
                                break;
                            case DimSetPatch.Delete:
                                deleted = true;
                                break;
                        }
                    }

                    var renderer = new ViewRenderer(tr, db, settings, project);
                    if (deleted)
                    {
                        renderer.EraseDimRegion(set, region);
                    }
                    else if (redraw)
                    {
                        outcome = renderer.SyncDimRegion(set, region, discard, userRun: discard, adopt: true); // người dùng bấm trên panel: hình đã lật / phóng thì vẽ lại cho khớp
                    }

                    timer.Step("ve");
                    DimRegionStore.Write(tr, db, set);
                });
                timer.Step("ghi");
                timer.Log("Sửa bộ dim");

                if (sides != null)
                {
                    ToolState.SetString(DimSidesKey, sides);
                }

                if (unreadable)
                {
                    ed.WriteMessage("\nTP-Arch: " + DimRegionStore.UnreadableMessage);
                    Toasts.Warning("Dữ liệu bộ dim không đọc được — cập nhật TP-Arch");
                    panel.Hide();
                    return;
                }

                if (gone || deleted || outcome?.Dropped == true)
                {
                    panel.Hide();
                    if (deleted)
                    {
                        ed.WriteMessage("\nTP-Arch: đã xóa bộ dim.");
                        Toasts.Success("Đã xóa bộ dim");
                    }
                    else if (outcome?.Dropped == true)
                    {
                        ed.WriteMessage("\nTP-Arch: bộ dim không còn đoạn nào để đo — đã bỏ bộ dim.");
                        Toasts.Info("Bộ dim không còn gì để đo");
                    }

                    return;
                }

                if (outcome != null)
                {
                    ed.WriteMessage($"\nTP-Arch: bộ dim — {DimRegionRules.Describe(outcome.Dims, outcome.Hand)}.");
                    Toasts.Success("Bộ dim: " + DimRegionRules.Describe(outcome.Dims, outcome.Hand), "dimset");
                }

                DimSetInfo? info = doc.ReadOnly(tr => ReadDimSetInfo(tr, db, regionId));
                if (info != null)
                {
                    panel.ShowEdit(doc, info, keep: true); // dim đang chọn có thể vừa bị vẽ lại — panel ở lại cho lần bấm kế
                }
                else
                {
                    panel.Hide();
                }
            });
        }

        /// <summary>Lựa chọn chỉ gồm dim của MỘT bộ dim quét chọn → thông tin mini panel; khác → null. Chỉ đọc.</summary>
        internal static DimSetInfo? ReadDimSetInfo(Transaction tr, Database db, IReadOnlyList<ObjectId> dims)
        {
            string? regionId = null;
            foreach (ObjectId id in dims)
            {
                if (id.IsNull || id.IsErased)
                {
                    return null;
                }

                string? owner = ViewRenderer.DimRegionIdOf(tr.GetObject(id, OpenMode.ForRead));
                if (string.IsNullOrEmpty(owner) || (regionId != null && !string.Equals(regionId, owner, StringComparison.Ordinal)))
                {
                    return null;
                }

                regionId = owner;
            }

            if (regionId is null)
            {
                return null;
            }

            DimRegionSet? set = DimRegionStore.Read(tr, db);
            long first = dims[0].Handle.Value;
            // Dim mang dấu của bộ nhưng không có trong sổ = bản COPY của người dùng → dim thường, không mở panel.
            DimRegion? region = DimRegionRules.Owner(set, first);
            return region is null ? null : DimSetInfoOf(tr, db, region);
        }

        internal static DimSetInfo? ReadDimSetInfo(Transaction tr, Database db, string regionId)
        {
            DimRegion? region = DimRegionStore.Read(tr, db)?.Regions.FirstOrDefault(r => string.Equals(r.Id, regionId, StringComparison.Ordinal));
            return region is null ? null : DimSetInfoOf(tr, db, region);
        }

        private static DimSetInfo? DimSetInfoOf(Transaction tr, Database db, DimRegion region)
        {
            ProjectService? service = ProjectRuntime.Service;
            if (service is null)
            {
                return null;
            }

            var renderer = new ViewRenderer(tr, db, ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings(), service.GetCurrent());
            (int count, int hand) = renderer.DimRegionCounts(region);
            return new DimSetInfo { RegionId = region.Id, Sides = region.Sides, Own = region.Own, Count = count, Hand = hand };
        }

        /// <summary>Panel Bộ dim đang hiện → nạp lại số dim sau khi tool tự cập nhật.</summary>
        private static void RefreshDimPanel(Document doc)
        {
            DimRegionPanelHost? panel = ProjectRuntime.DimPanel;
            if (panel is null || !panel.IsEditing || !ReferenceEquals(panel.Owner, doc))
            {
                return;
            }

            string regionId = panel.RegionId;
            DimSetInfo? info = doc.ReadOnly(tr => ReadDimSetInfo(tr, doc.Database, regionId));
            if (info != null)
            {
                panel.ShowEdit(doc, info, keep: panel.Keep);
            }
            else
            {
                panel.Hide();
            }
        }

        /// <summary>Lựa chọn sẵn (chọn trước rồi bấm Dim) hoặc hỏi quét chọn; Esc / không chọn gì → null.</summary>
        private static ObjectId[]? AskDimSelection(Editor ed)
        {
            PromptSelectionResult implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
            {
                return implied.Value.GetObjectIds();
            }

            var options = new PromptSelectionOptions
            {
                MessageForAdding = "\nQuét chọn tường / cửa / nét cần dim",
                MessageForRemoval = "\nBỏ chọn đối tượng",
            };
            PromptSelectionResult result = ed.GetSelection(options);
            return result.Status == PromptStatus.OK && result.Value != null && result.Value.Count > 0 ? result.Value.GetObjectIds() : null;
        }
    }
}
