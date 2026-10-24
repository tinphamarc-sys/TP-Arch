using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Dim + tag tự động cho mặt bằng (R6b, spec docs/specs/project/annotations.md, tags-v2.md). Mỗi lưới (mặt bằng) có tối đa một bộ dim,
    /// một bộ tag tường và một bộ tag cửa (tách hai nút 24/10; bộ tag cũ "tường + cửa" tự tách khi tag lại một phần); tạo lại trên lưới đã
    /// có bộ → cập nhật bộ đó. ⟳ vẽ lại theo tường hiện tại.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.DimAuto)]
        public void DimAutoCommand() => CreateAnnotations(dims: true, TagContents.All);

        [CommandMethod(ProjectCommandNames.TagWall)]
        public void TagWallCommand() => CreateAnnotations(dims: false, TagContents.Walls);

        [CommandMethod(ProjectCommandNames.TagDoor)]
        public void TagDoorCommand() => CreateAnnotations(dims: false, TagContents.Doors);

        /// <summary>Lệnh cũ: tag tường + cửa một lần (giữ cho bản vẽ / thói quen cũ; giao diện dùng hai nút riêng).</summary>
        [CommandMethod(ProjectCommandNames.TagAuto)]
        public void TagAutoCommand() => CreateAnnotations(dims: false, TagContents.All);

        private static void CreateAnnotations(bool dims, string content)
        {
            bool walls = !dims && content != TagContents.Doors;
            string what = dims ? "dim tự động" : content == TagContents.Walls ? "tag tường" : content == TagContents.Doors ? "tag cửa" : "tag tường + cửa";
            Run("tạo " + what, (doc, ed, service) =>
            {
                ProjectModel project = service.GetCurrent();
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                string sides = DimSides.All;
                string mode = TagModes.Full;
                bool all = false;
                Point3d? picked = null;
                while (picked is null && !all)
                {
                    string sideText = sides == DimSides.All ? "4 phía" : "dưới + trái";
                    string modeText = TagModes.IsFull(mode) ? "đầy đủ" : "gọn: chỉ kiểu khác kiểu chính + ghi chú";
                    var options = new PromptPointOptions(dims
                        ? $"\nBấm vào mặt bằng cần dim ({sideText})"
                        : walls ? $"\nBấm vào mặt bằng cần {what} (tag tường {modeText})" : $"\nBấm vào mặt bằng cần {what}")
                    {
                        AppendKeywordsToMessage = true,
                    };
                    options.Keywords.Add("All", "Moi", "Mọi mặt bằng");
                    if (dims)
                    {
                        options.Keywords.Add("Sides", "Phia", "đổi Phía (4 phía / dưới + trái)");
                    }
                    else if (walls)
                    {
                        options.Keywords.Add("Mode", "Kieu", "đổi Kiểu ghi (đầy đủ / gọn)");
                    }

                    PromptPointResult result = ed.GetPoint(options);
                    if (result.Status == PromptStatus.Keyword)
                    {
                        if (result.StringResult == "All")
                        {
                            all = true;
                        }
                        else if (result.StringResult == "Mode")
                        {
                            mode = TagModes.IsFull(mode) ? TagModes.Compact : TagModes.Full;
                        }
                        else
                        {
                            sides = sides == DimSides.All ? DimSides.BottomLeft : DimSides.All;
                        }

                        continue;
                    }

                    if (result.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    picked = result.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                }

                var warnings = new List<string>();
                int created = 0;
                int updated = 0;
                double overhangNeed = 0;
                bool found = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    List<(ObjectId Id, AxisGrid Grid)> targets;
                    if (all)
                    {
                        targets = renderer.PlanGrids();
                    }
                    else
                    {
                        Point3d p = picked!.Value;
                        var hit = renderer.GridAt(new TPArch.Core.Geometry.Vector2(p.X, p.Y));
                        targets = hit is null ? new List<(ObjectId Id, AxisGrid Grid)>() : new List<(ObjectId Id, AxisGrid Grid)> { hit.Value };
                    }

                    if (targets.Count == 0)
                    {
                        return false;
                    }

                    ViewSet existing = ViewReader.All(tr, db);
                    foreach (var target in targets)
                    {
                        long handle = target.Id.Handle.Value;
                        if (dims)
                        {
                            var old = existing.DimSets.FirstOrDefault(s => s.Set.GridHandle == handle);
                            if (old.Set != null)
                            {
                                old.Set.Sides = sides;
                                renderer.UpdateAnnotation((BlockReference)tr.GetObject(old.Id, OpenMode.ForWrite), old.Set, true);
                                updated++;
                            }
                            else
                            {
                                renderer.CreateAnnotation(new AnnotationSet { GridHandle = handle, Sides = sides }, true, target.Grid);
                                created++;
                            }
                        }
                        else
                        {
                            foreach (string part in content == TagContents.All ? new[] { TagContents.Walls, TagContents.Doors } : new[] { content })
                            {
                                var old = existing.TagSets.FirstOrDefault(s => s.Set.GridHandle == handle && s.Set.Content == part);
                                var legacy = existing.TagSets.FirstOrDefault(s => s.Set.GridHandle == handle && s.Set.Content == TagContents.All);
                                if (old.Set is null && legacy.Set != null)
                                {
                                    // Bộ tag cũ (tường + cửa): phần này dùng lại bộ cũ, phần kia tách sang bộ mới (giữ nguyên tag đang có).
                                    legacy.Set.Content = part;
                                    old = legacy;
                                    string other = part == TagContents.Walls ? TagContents.Doors : TagContents.Walls;
                                    if (content != TagContents.All // tag cả hai: lượt sau của vòng lặp tự tạo phần kia
                                        && !existing.TagSets.Any(s => s.Set.GridHandle == handle && s.Set.Content == other))
                                    {
                                        renderer.CreateAnnotation(new AnnotationSet { GridHandle = handle, Content = other, TagMode = legacy.Set.TagMode }, false, target.Grid);
                                        created++;
                                    }
                                }

                                if (old.Set != null)
                                {
                                    if (part == TagContents.Walls)
                                    {
                                        old.Set.TagMode = mode;
                                    }

                                    renderer.UpdateAnnotation((BlockReference)tr.GetObject(old.Id, OpenMode.ForWrite), old.Set, false);
                                    updated++;
                                }
                                else
                                {
                                    renderer.CreateAnnotation(new AnnotationSet { GridHandle = handle, Content = part, TagMode = mode }, false, target.Grid);
                                    created++;
                                }
                            }
                        }

                        // Khung mặt bằng của lưới này: tên chừa chỗ cho dim phía dưới (nếu dim lòi khỏi bóng trục); ghi chú tag tường kiểu Gọn.
                        foreach (var plan in existing.Plans.Where(p => p.View.GridHandle == handle))
                        {
                            renderer.UpdatePlanView((BlockReference)tr.GetObject(plan.Id, OpenMode.ForWrite), plan.View);
                        }
                    }

                    overhangNeed = renderer.DimOverhangNeed;
                    warnings.AddRange(renderer.Warnings);
                    return true;
                });

                if (!found)
                {
                    ed.WriteMessage(all
                        ? "\nTP-Arch: chưa có lưới trục / mặt bằng nào."
                        : "\nTP-Arch: điểm bấm không nằm trong lưới trục nào — bấm vào trong một mặt bằng tầng.");
                    return;
                }

                // Bóng trục sát chuỗi dim ngoài cùng như bản vẽ mẫu (người dùng 24/10: "xa quá xấu"): chỉnh đoạn thò lưới chung
                // về vừa khít dim (làm tròn lên 50 mm) — áp cho mọi mặt bằng dùng lưới chung.
                double fit = Math.Ceiling(overhangNeed / 50) * 50;
                double current = service.GetCurrent().Grid.Overhang;
                if (dims && fit > 0 && Math.Abs(fit - current) >= 50)
                {
                    SetGridOverhang(doc, ed, service, fit);
                    warnings.RemoveAll(w => w.StartsWith("Dim tự động: đoạn thò trục", System.StringComparison.Ordinal));
                    ed.WriteMessage($"\nTP-Arch: đã chỉnh đoạn thò trục {current:0} → {fit:0} mm để bóng trục nằm sát dim (U để trả lại).");
                }

                ed.WriteMessage($"\nTP-Arch: {what}: tạo {created}, cập nhật {updated} bộ."
                    + " Sửa tường / cửa rồi bấm ⟳ là " + (dims ? "dim" : "tag") + " vẽ lại theo.");
                PrintWarnings(ed, warnings);
            });
        }
    }
}
