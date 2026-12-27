using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Sửa lưới ngay trên bản vẽ, không mở bảng (G3, spec grid-v2 mục Giao diện 3–4): vẽ trục mới hút trục / nút (lưu TƯƠNG ĐỐI), mini panel trục,
    /// grip thân / đầu trục. Sửa lưới Đồng bộ → lưới chung + mọi lưới Đồng bộ; lưới Riêng (V4-1) → chỉ lưới đó (một bước UNDO).
    /// </summary>
    public sealed partial class ProjectCommands
    {
        private const string ModeOffset = "Offset";
        private const string ModePerpendicular = "Perpendicular";
        private const string ModePivot = "Pivot";
        private const string ModeLine = "Line";
        private const string ModeArc = "Arc";

        /// <summary>
        /// Vẽ trục: Song song cách (trục phụ "2a" đi theo trục gốc) · Vuông góc (qua nút) · Xoay quanh nút (theo góc) · Đường (hai điểm; đầu hút nút → đi
        /// theo nút) · Cung (ba điểm, cố định). Hút trục / nút trong bán kính 2 × bóng tên.
        /// </summary>
        [CommandMethod(ProjectCommandNames.GridAxis)]
        public void GridAxis()
        {
            Run("vẽ trục", (doc, ed, service) =>
            {
                ProjectRuntime.GroupEdit?.OpenWorkingLevel(); // hệ trục tầng đang vẽ đã đóng block → tự mở để sửa (ADR-0022 B3)
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var options = new GridLayoutOptions { Tolerances = settings.Grid };
                List<(ObjectId Id, PlacedGrid Grid)> blocks = db.Run(tr => GridReader.All(tr, db));
                if (blocks.Count == 0)
                {
                    // Chưa có lưới → mở luôn bảng vẽ lưới gọn (lưới mới), không bắt tạo lưới trước (ADR-0025).
                    ed.WriteMessage("\nTP-Arch: chưa có lưới trục — mở bảng vẽ lưới.");
                    QuickGrid(doc, ed, service);
                    return;
                }

                var ask = new PromptKeywordOptions("\nVẽ trục") { AllowNone = true, AppendKeywordsToMessage = true };
                ask.Keywords.AddKey(ModeOffset, "S", "Song song cách");
                ask.Keywords.AddKey(ModePerpendicular, "V", "Vuông góc");
                ask.Keywords.AddKey(ModePivot, "X", "Xoay quanh nút");
                ask.Keywords.AddKey(ModeLine, "D", "Đường");
                ask.Keywords.AddKey(ModeArc, "C", "Cung");
                ask.Keywords.Default = ModeOffset;
                PromptResult mode = ed.GetKeywords(ask);
                if (mode.Status != PromptStatus.OK && mode.Status != PromptStatus.None)
                {
                    return;
                }

                string kind = mode.Status == PromptStatus.None ? ModeOffset : mode.StringResult;
                GridSystem shared = service.GetEffective().Grid;
                double radius = 2 * GridRenderer.BubbleRadius(settings);
                long target = ProjectRuntime.AxisPanel?.TakeTarget() ?? 0;
                if (target != 0 && blocks.Any(b => b.Id.Handle.Value == target))
                {
                    blocks = blocks.Where(b => b.Id.Handle.Value == target).ToList(); // nút Vẽ trục trên mini panel lưới: trục mới thuộc lưới đang chọn
                }

                (GridTableResult Result, ObjectId Block)? drawn = kind switch
                {
                    ModePerpendicular => DrawPerpendicular(ed, blocks, shared, settings, radius, options),
                    ModePivot => DrawPivot(ed, blocks, shared, settings, radius, options),
                    ModeLine => DrawLine(ed, blocks, shared, settings, radius, options),
                    ModeArc => DrawArc(ed, blocks, shared, settings, options),
                    _ => DrawOffset(ed, blocks, shared, settings, radius, options),
                };
                if (!(drawn is (GridTableResult result, ObjectId block)))
                {
                    return;
                }

                if (!result.Ok)
                {
                    ed.WriteMessage("\nTP-Arch: chưa thêm được trục — " + string.Join(" ", result.Errors));
                    return;
                }

                SaveGrid(doc, ed, service, settings, db.Run(tr => GridReader.All(tr, db)), block, result.System);
                GridAxisDef? added = result.System.FindAxis(result.NewRowId);
                ed.WriteMessage($"\nTP-Arch: đã thêm trục \"{added?.Name}\" — {GridTable.Row(result.System, result.NewRowId)?.Title}. Bấm chọn lưới → mini panel trục để sửa.");
                PrintWarnings(ed, result.Messages);
                service.RaiseChanged();
            });
        }

        /// <summary>Mini panel trục: áp thay đổi đang chờ (<see cref="GridAxisPanelHost.Pending"/>) cho trục đang sửa.</summary>
        [CommandMethod(ProjectCommandNames.GridAxisEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void GridAxisEdit()
        {
            Run("sửa trục", (doc, ed, service) =>
            {
                GridAxisPanelHost? panel = ProjectRuntime.AxisPanel;
                GridAxisPatch? patch = panel?.Pending;
                string? axisId = panel?.AxisId;
                if (panel is null || patch is null || axisId is null)
                {
                    ed.WriteMessage("\nTP-Arch: bấm chọn lưới trục rồi sửa ở mini panel trục.");
                    return;
                }

                panel.Pending = null;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var options = new GridLayoutOptions { Tolerances = settings.Grid };
                Database db = doc.Database;
                List<(ObjectId Id, PlacedGrid Grid)> blocks = db.Run(tr => GridReader.All(tr, db));
                (ObjectId Id, PlacedGrid Grid) entry = blocks.FirstOrDefault(b => b.Id.Handle.Value == panel.Anchor);
                GridSystem shared = service.GetEffective().Grid;
                if (patch.Own.HasValue)
                {
                    SetGridScope(doc, ed, service, settings, blocks, entry, patch.Own.Value);
                    service.RaiseChanged();
                    return;
                }

                if (patch.Scale.HasValue)
                {
                    SetGridScale(doc, ed, service, settings, entry, patch.Scale.Value, panel, axisId);
                    service.RaiseChanged();
                    return;
                }

                GridSystem source = entry.Grid?.Source(shared) ?? shared; // lưới riêng → sửa lưới của nó (V4-1)
                GridTableResult result =
                    patch.Delete ? GridAxisEdits.Remove(source, axisId, options)
                    : patch.AddSub ? GridAxisEdits.AddOffset(source, axisId, 1200, null, options)
                    : patch.AutoEnds ? GridAxisEdits.AutoEnds(source, axisId, options)
                    : patch.StartFree.HasValue ? GridEndAlignment.SetFree(source, axisId, false, patch.StartFree.Value, options)
                    : patch.EndFree.HasValue ? GridEndAlignment.SetFree(source, axisId, true, patch.EndFree.Value, options)
                    : patch.BubbleShow.HasValue ? GridBubbles.SetSide(source, axisId, patch.BubbleAtEnd, patch.BubbleShow.Value, options)
                    : patch.BubbleOwn.HasValue ? GridBubbles.SetOwn(source, axisId, patch.BubbleOwn.Value, options)
                    : patch.Descending.HasValue ? GridAxisEdits.SetDescending(source, axisId, patch.Descending.Value, options)
                    : patch.Name != null ? GridAxisEdits.Rename(source, axisId, patch.Name, patch.Renumber, options)
                    : patch.Gap.HasValue ? GridAxisEdits.SetGap(source, axisId, patch.Gap.Value, options, patch.Chain)
                    : patch.DistanceTo != null ? GridAxisEdits.SetDistance(source, axisId, patch.DistanceTo, patch.Distance, options)
                    : patch.NextGap.HasValue ? GridAxisEdits.SetNextGap(source, axisId, patch.NextGap.Value, options, patch.Chain)
                    : patch.Overhang.HasValue || patch.FollowComponents.HasValue ? GridLook(source, patch)
                    : GridAxisEdits.Chain(source, Array.Empty<Func<GridSystem, GridTableResult>>());
                if (!result.Ok)
                {
                    ed.WriteMessage("\nTP-Arch: chưa sửa được trục — " + string.Join(" ", result.Errors));
                    TPArch.UI.Feedback.Toasts.Warning(string.Join(" ", result.Errors));
                    if (GridAxisEdits.Info(source, axisId) is GridAxisInfo info)
                    {
                        panel.ShowEdit(doc, info, panel.Anchor, entry.Grid); // trả bảng về số cũ
                    }

                    return;
                }

                if (patch.BubbleShow == true)
                {
                    // Bật bóng ở bảng = muốn thấy bóng: cả bóng đã xóa tay cùng phía ở chỗ đặt này.
                    db.Run(tr => GridAxisEditSync.ShowBubbles(tr, db, panel.Anchor, GridBubbles.SameSide(source, axisId, patch.BubbleAtEnd, options)));
                }

                SaveGrid(doc, ed, service, settings, blocks, entry.Id, result.System);
                PrintWarnings(ed, result.Messages);
                if (patch.BubbleOwn.HasValue)
                {
                    TPArch.UI.Feedback.Toasts.Success(patch.BubbleOwn.Value ? "Bóng riêng — chỉ trục này" : "Bóng theo phía");
                }
                else if (patch.StartFree == false || patch.EndFree == false)
                {
                    TPArch.UI.Feedback.Toasts.Success("Đã khóa gióng — đầu trục về hàng"); // khóa lại = về đường gióng gần nhất (GridEndAlignment.Realign)
                }

                if (patch.Delete)
                {
                    panel.Hide();
                    ed.WriteMessage("\nTP-Arch: đã xóa trục (U để lấy lại).");
                }
                else if (GridAxisEdits.Info(result.System, result.NewRowId ?? axisId) is GridAxisInfo now)
                {
                    panel.ShowEdit(doc, now, panel.Anchor, entry.Grid?.With(result.System)); // trục phụ mới → bảng chuyển sang trục mới
                }

                service.RaiseChanged();
            });
        }

        /// <summary>Grip thân / đầu trục vừa kéo (<see cref="GridGripOverrule.TakePending"/>) → lưới chung.</summary>
        [CommandMethod(ProjectCommandNames.GridGripApply, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void GridGripApply()
        {
            Run("kéo grip trục", (doc, ed, service) =>
            {
                List<PendingAxisGrip> moves = GridGripOverrule.TakePending();
                if (moves.Count == 0)
                {
                    return;
                }

                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var options = new GridLayoutOptions { Tolerances = settings.Grid };
                List<(ObjectId Id, PlacedGrid Grid)> blocks = db.Run(tr => GridReader.All(tr, db));
                GridSystem shared = service.GetEffective().Grid;
                var steps = new List<Func<GridSystem, GridTableResult>>();
                var owns = new List<(ObjectId Id, GridSystem System)>();
                var errors = new List<string>();
                foreach (IGrouping<long, PendingAxisGrip> group in moves.GroupBy(m => m.Handle))
                {
                    (ObjectId Id, PlacedGrid Grid) block = blocks.FirstOrDefault(b => b.Id.Handle.Value == group.Key);
                    if (block.Grid is null)
                    {
                        continue;
                    }

                    List<PendingAxisGrip> list = group.ToList();
                    if (block.Grid.Own)
                    {
                        // Lưới riêng (V4-1): grip đổi lưới của RIÊNG nó.
                        GridTableResult own = GridGripOverrule.Apply(block.Grid.System, block.Grid, list, options);
                        if (own.Ok)
                        {
                            owns.Add((block.Id, own.System));
                        }
                        else
                        {
                            errors.AddRange(own.Errors);
                        }

                        continue;
                    }

                    steps.Add(current => GridGripOverrule.Apply(current, block.Grid, list, options));
                }

                GridTableResult result = GridAxisEdits.Chain(shared, steps);
                if (!result.Ok || errors.Count > 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa áp được grip trục — " + string.Join(" ", result.Errors.Concat(errors)));
                    return;
                }

                db.Run(tr =>
                {
                    foreach (IGrouping<long, PendingAxisGrip> group in moves.GroupBy(m => m.Handle))
                    {
                        GridAxisEditSync.ReleaseHand(tr, db, group.Key, group.Select(m => m.AxisId)); // nét sửa tay được kéo grip → vẽ thẳng lại
                    }
                });
                foreach ((ObjectId id, GridSystem system) in owns)
                {
                    SaveGrid(doc, ed, service, settings, blocks, id, system);
                }

                if (steps.Count > 0)
                {
                    SaveSharedGrid(doc, ed, service, settings, blocks, result.System, null);
                }

                PrintWarnings(ed, result.Messages);
                service.RaiseChanged();
            });
        }

        /// <summary>Đoạn thò / cấu kiện đi theo của CẢ lưới (mini panel lưới — V4-2, trước ở bảng lưới). Bóng tên: theo phía (<see cref="GridBubbles"/>).</summary>
        private static GridTableResult GridLook(GridSystem source, GridAxisPatch patch)
        {
            GridSystem system = source.Clone();
            system.Overhang = patch.Overhang ?? system.Overhang;
            system.FollowComponents = patch.FollowComponents ?? system.FollowComponents;
            return GridAxisEdits.Chain(system, Array.Empty<Func<GridSystem, GridTableResult>>());
        }

        /// <summary>
        /// Ô Tỷ lệ của mini panel lưới (13/12): chỉ lưới này vẽ lại theo tỷ lệ mới (bóng tên, nét đứt trục — <see cref="PlacedGrid.Scale"/>); lưới Đồng bộ vẫn theo lưới chung về
        /// hình, tỷ lệ là của chỗ đặt. Một bước UNDO.
        /// </summary>
        private static void SetGridScale(Document doc, Editor ed, ProjectService service, ProjectSettings settings, (ObjectId Id, PlacedGrid Grid) entry, double scale,
            GridAxisPanelHost panel, string axisId)
        {
            if (entry.Grid is null)
            {
                return;
            }

            Database db = doc.Database;
            PlacedGrid scaled = entry.Grid.With(entry.Grid.Source(service.GetEffective().Grid));
            scaled.Scale = scale;
            var warnings = new List<string>();
            bool done = db.Run(tr => UpdateOwnBlock(tr, db, settings, entry.Id, scaled, warnings));
            PrintWarnings(ed, warnings);
            if (!done)
            {
                return;
            }

            WriteAndRefresh(doc, ed, service.GetCurrent()); // tên bản vẽ / dim bám lưới này theo cỡ bóng mới
            TPArch.UI.Feedback.Toasts.Success("Tỷ lệ lưới " + GridScales.Text(scale));
            if (GridAxisEdits.Info(scaled.System, axisId) is GridAxisInfo info)
            {
                panel.ShowEdit(doc, info, panel.Anchor, scaled);
            }
        }

        /// <summary>
        /// Nút gạt Đồng bộ | Riêng của mini panel lưới (V4-1): Riêng → lưới giữ đúng hình đang có, từ nay sửa riêng; Đồng bộ → lưới theo lưới chung (bản vẽ chưa có lưới chung
        /// → lưới này THÀNH lưới chung). Một bước UNDO.
        /// </summary>
        private static void SetGridScope(Document doc, Editor ed, ProjectService service, ProjectSettings settings, List<(ObjectId Id, PlacedGrid Grid)> blocks,
            (ObjectId Id, PlacedGrid Grid) entry, bool own)
        {
            if (entry.Grid is null || entry.Grid.Own == own)
            {
                return;
            }

            Database db = doc.Database;
            if (own)
            {
                PlacedGrid mine = entry.Grid.Clone();
                mine.Own = true;
                var ownWarnings = new List<string>();
                bool done = db.Run(tr => UpdateOwnBlock(tr, db, settings, entry.Id, mine, ownWarnings));
                PrintWarnings(ed, ownWarnings);
                if (done)
                {
                    TPArch.UI.Feedback.Toasts.Success("Lưới riêng — sửa lưới này không đổi lưới khác");
                }

                return;
            }

            GridSystem shared = service.GetEffective().Grid;
            PlacedGrid synced = entry.Grid.Clone();
            synced.Own = false;
            if (shared.Axes.Count == 0)
            {
                ProjectModel stored = service.GetCurrent();
                stored.Grid = entry.Grid.System.Clone(); // chưa có lưới chung → lưới này thành lưới chung
                if (service.Pending != null)
                {
                    service.Pending.Grid = stored.Grid.Clone();
                }

                var adoptWarnings = new List<string>();
                db.Run(tr =>
                {
                    ProjectService.Write(tr, db, stored);
                    UpdateOwnBlock(tr, db, settings, entry.Id, synced, adoptWarnings); // cùng hình — chỉ đổi cờ
                });
                PrintWarnings(ed, adoptWarnings);
                TPArch.UI.Feedback.Toasts.Success("Lưới này thành lưới chung");
                return;
            }

            // Lưới đổi hình theo lưới chung → cấu kiện gắn lưới này hỏi dời theo (như sửa lưới — G6).
            GridFollowContext? follow = AskGridFollow(ed, db, new List<(ObjectId Id, PlacedGrid Grid)> { entry }, shared);
            var warnings = new List<string>();
            bool updated = db.Run(tr => UpdateOwnBlock(tr, db, settings, entry.Id, synced.With(shared), warnings));
            PrintWarnings(ed, warnings);
            if (!updated)
            {
                return;
            }

            ApplyGridFollow(doc, ed, follow);
            WriteAndRefresh(doc, ed, service.GetCurrent());
            TPArch.UI.Feedback.Toasts.Success("Lưới theo lưới chung");
        }

        // ---------------------------------------------------------------- các kiểu vẽ trục

        private static (GridTableResult, ObjectId)? DrawOffset(Editor ed, List<(ObjectId Id, PlacedGrid Grid)> blocks, GridSystem common, ProjectSettings settings,
            double radius, GridLayoutOptions options)
        {
            if (!(PickAxis(ed, blocks, settings, radius, "\nChọn trục gốc: ") is (ObjectId block, PlacedGrid placed, string axisId, Point3d at)))
            {
                return null;
            }

            GridSystem shared = placed.Source(common);

            GridLayoutResult local = GridLayout.Compute(shared, options);
            var side = new PromptPointOptions("\nBấm phía trục mới (hoặc Enter để gõ khoảng cách): ") { AllowNone = true, UseBasePoint = true, BasePoint = at };
            PromptPointResult sidePick = ed.GetPoint(side);
            if (sidePick.Status != PromptStatus.OK && sidePick.Status != PromptStatus.None)
            {
                return null;
            }

            double measured = 1200;
            if (sidePick.Status == PromptStatus.OK)
            {
                Point3d p = sidePick.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                measured = Math.Round(GridAxisEdits.SignedDistance(shared, local, axisId, placed.ToLocal(new Vector2(p.X, p.Y))) / GridGripOverrule.Step)
                    * GridGripOverrule.Step;
            }

            var distance = new PromptDoubleOptions("\nKhoảng cách tới trục gốc (mm, dương = về phía trục sau)")
            {
                DefaultValue = measured,
                UseDefaultValue = true,
            };
            PromptDoubleResult typed = ed.GetDouble(distance);
            if (typed.Status != PromptStatus.OK)
            {
                return null;
            }

            string? name = AskName(ed, GridAxisEdits.SuggestSubName(shared, axisId, typed.Value));
            return name is null ? null : (GridAxisEdits.AddOffset(shared, axisId, typed.Value, name, options), block);
        }

        private static (GridTableResult, ObjectId)? DrawPerpendicular(Editor ed, List<(ObjectId Id, PlacedGrid Grid)> blocks, GridSystem common, ProjectSettings settings,
            double radius, GridLayoutOptions options)
        {
            if (!(PickAxis(ed, blocks, settings, radius, "\nChọn trục để vẽ trục vuông góc: ") is (ObjectId block, PlacedGrid placed, string axisId, Point3d at)))
            {
                return null;
            }

            GridSystem shared = placed.Source(common);

            if (!(PickAnchor(ed, placed, shared, radius, options, "\nTrục mới đi qua (hút nút): ", at) is (GridAnchor anchor, Vector2 local)))
            {
                return null;
            }

            string? name = AskName(ed, GridNameSequence.NextNumber(shared));
            return name is null ? null : (GridAxisEdits.AddPerpendicular(shared, axisId, anchor, local, name, options), block);
        }

        private static (GridTableResult, ObjectId)? DrawPivot(Editor ed, List<(ObjectId Id, PlacedGrid Grid)> blocks, GridSystem common, ProjectSettings settings,
            double radius, GridLayoutOptions options)
        {
            if (!(PickAnchorIn(ed, blocks, settings, common, radius, options, "\nNút trục đi qua: ", null) is (GridAnchor anchor, Vector2 local, PlacedGrid placed, ObjectId block)))
            {
                return null;
            }

            GridSystem shared = placed.Source(common);

            var angle = new PromptAngleOptions("\nPhương trục (gõ góc hoặc bấm điểm)") { UseBasePoint = true, BasePoint = new Point3d(0, 0, 0) };
            angle.BasePoint = placed.ToWorld(local).ToPoint3d().TransformBy(ed.CurrentUserCoordinateSystem.Inverse());
            PromptDoubleResult turn = ed.GetAngle(angle);
            if (turn.Status != PromptStatus.OK)
            {
                return null;
            }

            double world = turn.Value + UcsAngle(ed);
            string? name = AskName(ed, GridNameSequence.NextNumber(shared));
            return name is null ? null : (GridAxisEdits.AddPivot(shared, anchor, world - placed.Angle, name, options), block);
        }

        private static (GridTableResult, ObjectId)? DrawLine(Editor ed, List<(ObjectId Id, PlacedGrid Grid)> blocks, GridSystem common, ProjectSettings settings,
            double radius, GridLayoutOptions options)
        {
            if (!(PickAnchorIn(ed, blocks, settings, common, radius, options, "\nĐiểm đầu trục (hút nút = trục đi theo nút): ", null)
                is (GridAnchor anchor, Vector2 start, PlacedGrid placed, ObjectId block)))
            {
                return null;
            }

            GridSystem shared = placed.Source(common);

            var second = new PromptPointOptions("\nĐiểm cuối: ") { UseBasePoint = true, BasePoint = placed.ToWorld(start).ToPoint3d().TransformBy(ed.CurrentUserCoordinateSystem.Inverse()) };
            PromptPointResult end = ed.GetPoint(second);
            if (end.Status != PromptStatus.OK)
            {
                return null;
            }

            Point3d e = end.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            bool snapped = anchor.Node != null;
            string? name = AskName(ed, GridNameSequence.NextNumber(shared));
            return name is null ? null : (GridAxisEdits.AddLine(shared, start, placed.ToLocal(new Vector2(e.X, e.Y)), snapped ? anchor : null, name, options), block);
        }

        private static (GridTableResult, ObjectId)? DrawArc(Editor ed, List<(ObjectId Id, PlacedGrid Grid)> blocks, GridSystem common, ProjectSettings settings,
            GridLayoutOptions options)
        {
            var world = new List<Vector2>();
            foreach (string prompt in new[] { "\nĐiểm đầu cung: ", "\nĐiểm giữa cung: ", "\nĐiểm cuối cung: " })
            {
                PromptPointResult p = ed.GetPoint(prompt);
                if (p.Status != PromptStatus.OK)
                {
                    return null;
                }

                Point3d w = p.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                world.Add(new Vector2(w.X, w.Y));
            }

            (ObjectId block, PlacedGrid placed) = blocks.OrderBy(b => Distance(b.Grid, settings, world[0])).First(); // lưới gần điểm đầu nhất
            GridSystem shared = placed.Source(common);
            List<Vector2> points = world.Select(placed.ToLocal).ToList();

            string? name = AskName(ed, GridNameSequence.NextLetter(shared));
            return name is null ? null : (GridAxisEdits.AddArc(shared, points[0], points[1], points[2], name, options), block);
        }

        /// <summary>Bấm gần một trục (mọi lưới trong không gian hiện tại) → lưới đó + mã trục + điểm bấm (UCS); trượt → null + báo.</summary>
        private static (ObjectId Block, PlacedGrid Placed, string AxisId, Point3d At)? PickAxis(Editor ed, List<(ObjectId Id, PlacedGrid Grid)> blocks, ProjectSettings settings,
            double radius, string prompt)
        {
            PromptPointResult picked = ed.GetPoint(prompt);
            if (picked.Status != PromptStatus.OK)
            {
                return null;
            }

            Point3d w = picked.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            var at = new Vector2(w.X, w.Y);
            (ObjectId block, PlacedGrid grid) = blocks.OrderBy(b => Distance(b.Grid, settings, at)).First(); // lưới gần điểm bấm nhất
            string? axisId = GridAxisEdits.NearestAxis(grid.Layout(0, settings.Grid), at, radius);
            if (axisId != null)
            {
                return (block, grid, axisId, picked.Value);
            }

            ed.WriteMessage("\nTP-Arch: không có trục nào gần điểm bấm — bấm sát nét trục.");
            return null;
        }

        /// <summary>Bấm điểm: gần nút → điểm gắn NÚT (trục mới đi theo lưới); không → điểm (toạ độ lưới). <paramref name="allowFree"/> = false và không hút nút → vẫn nhận điểm.</summary>
        private static (GridAnchor Anchor, Vector2 Local)? PickAnchor(Editor ed, PlacedGrid placed, GridSystem shared, double radius, GridLayoutOptions options,
            string prompt, Point3d? basePoint, bool allowFree = true) =>
            PickAnchorIn(ed, new List<(ObjectId Id, PlacedGrid Grid)> { (ObjectId.Null, placed) }, null, shared, radius, options, prompt, basePoint, allowFree)
                is (GridAnchor anchor, Vector2 local, PlacedGrid _, ObjectId _) ? (anchor, local) : ((GridAnchor, Vector2)?)null;

        /// <summary>Như <see cref="PickAnchor"/>, lưới = lưới gần điểm bấm nhất trong <paramref name="blocks"/> (bản vẽ có nhiều mặt bằng).</summary>
        private static (GridAnchor Anchor, Vector2 Local, PlacedGrid Placed, ObjectId Block)? PickAnchorIn(Editor ed, List<(ObjectId Id, PlacedGrid Grid)> blocks,
            ProjectSettings? settings, GridSystem common, double radius, GridLayoutOptions options, string prompt, Point3d? basePoint, bool allowFree = true)
        {
            var ask = new PromptPointOptions(prompt);
            if (basePoint.HasValue)
            {
                ask.UseBasePoint = true;
                ask.BasePoint = basePoint.Value;
            }

            PromptPointResult picked = ed.GetPoint(ask);
            if (picked.Status != PromptStatus.OK)
            {
                return null;
            }

            Point3d w = picked.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            var world = new Vector2(w.X, w.Y);
            (ObjectId block, PlacedGrid placed) = blocks.Count == 1 || settings is null
                ? blocks[0]
                : blocks.OrderBy(b => Distance(b.Grid, settings, world)).First();
            Vector2 local = placed.ToLocal(world);
            GridAnchor? node = GridAxisEdits.SnapNode(GridLayout.Compute(placed.Source(common), options), local, radius, out Vector2 snapped);
            if (node != null)
            {
                return (node, snapped, placed, block);
            }

            if (!allowFree)
            {
                ed.WriteMessage("\nTP-Arch: không có nút nào gần điểm bấm.");
                return null;
            }

            ed.WriteMessage("\nTP-Arch: không hút nút — trục đi qua điểm cố định (không đi theo lưới).");
            return (GridAnchor.AtPoint(local.X, local.Y), local, placed, block);
        }

        private static string? AskName(Editor ed, string suggestion)
        {
            var ask = new PromptStringOptions($"\nTên trục <{suggestion}>: ") { AllowSpaces = false };
            PromptResult name = ed.GetString(ask);
            if (name.Status != PromptStatus.OK)
            {
                return null;
            }

            return string.IsNullOrWhiteSpace(name.StringResult) ? suggestion : name.StringResult.Trim();
        }

        private static double Distance(PlacedGrid grid, ProjectSettings settings, Vector2 at)
        {
            GridLayoutResult layout = grid.Layout(0, settings.Grid);
            return layout.Axes.Count == 0 ? double.MaxValue : layout.Axes.Min(a => a.Curve.DistanceTo(at));
        }

        private static double UcsAngle(Editor ed)
        {
            Vector3d x = Vector3d.XAxis.TransformBy(ed.CurrentUserCoordinateSystem);
            return Math.Atan2(x.Y, x.X);
        }
    }
}
