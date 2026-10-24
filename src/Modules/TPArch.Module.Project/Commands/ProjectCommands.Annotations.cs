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
    /// Dim + tag tự động cho mặt bằng (R6b, spec docs/specs/project/annotations.md). Mỗi lưới (mặt bằng) có tối đa một bộ dim và một bộ
    /// tag; tạo lại trên lưới đã có bộ → cập nhật bộ đó. ⟳ vẽ lại theo tường hiện tại.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.DimAuto)]
        public void DimAutoCommand() => CreateAnnotations(dims: true);

        [CommandMethod(ProjectCommandNames.TagAuto)]
        public void TagAutoCommand() => CreateAnnotations(dims: false);

        private static void CreateAnnotations(bool dims)
        {
            string what = dims ? "dim tự động" : "tag tường + cửa";
            Run("tạo " + what, (doc, ed, service) =>
            {
                ProjectModel project = service.GetCurrent();
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                string sides = DimSides.All;
                string mode = TagModes.Compact;
                bool all = false;
                Point3d? picked = null;
                while (picked is null && !all)
                {
                    string sideText = sides == DimSides.All ? "4 phía" : "dưới + trái";
                    string modeText = TagModes.IsFull(mode) ? "đầy đủ" : "gọn: chỉ kiểu khác kiểu chính + ghi chú";
                    var options = new PromptPointOptions(dims
                        ? $"\nBấm vào mặt bằng cần dim ({sideText})"
                        : $"\nBấm vào mặt bằng cần tag tường + cửa (tag tường {modeText})")
                    {
                        AppendKeywordsToMessage = true,
                    };
                    options.Keywords.Add("All", "Moi", "Mọi mặt bằng");
                    if (dims)
                    {
                        options.Keywords.Add("Sides", "Phia", "đổi Phía (4 phía / dưới + trái)");
                    }
                    else
                    {
                        options.Keywords.Add("Mode", "Kieu", "đổi Kiểu ghi (gọn / đầy đủ)");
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
                    List<(ObjectId Id, AnnotationSet Set)> sets = dims ? existing.DimSets : existing.TagSets;
                    foreach (var target in targets)
                    {
                        long handle = target.Id.Handle.Value;
                        var old = sets.FirstOrDefault(s => s.Set.GridHandle == handle);
                        if (old.Set != null)
                        {
                            if (dims)
                            {
                                old.Set.Sides = sides;
                            }
                            else
                            {
                                old.Set.TagMode = mode;
                            }

                            renderer.UpdateAnnotation((BlockReference)tr.GetObject(old.Id, OpenMode.ForWrite), old.Set, dims);
                            updated++;
                        }
                        else
                        {
                            renderer.CreateAnnotation(new AnnotationSet { GridHandle = handle, Sides = sides, TagMode = mode }, dims, target.Grid);
                            created++;
                        }

                        // Khung mặt bằng của lưới này: tên chừa chỗ cho dim phía dưới; ghi chú tag tường kiểu Gọn.
                        foreach (var plan in existing.Plans.Where(p => p.View.GridHandle == handle))
                        {
                            renderer.UpdatePlanView((BlockReference)tr.GetObject(plan.Id, OpenMode.ForWrite), plan.View);
                        }
                    }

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

                ed.WriteMessage($"\nTP-Arch: {what}: tạo {created}, cập nhật {updated} mặt bằng."
                    + " Sửa tường / cửa rồi bấm ⟳ là " + (dims ? "dim" : "tag") + " vẽ lại theo.");
                PrintWarnings(ed, warnings);
            });
        }
    }
}
