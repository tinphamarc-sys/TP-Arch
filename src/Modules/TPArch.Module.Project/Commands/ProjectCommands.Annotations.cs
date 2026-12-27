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
        // Nút Dim (TPA_DIM_AUTO) từ V8a là dim QUÉT CHỌN — ProjectCommands.DimRegions.cs. Nhánh "dims" của CreateAnnotations không còn lệnh nào gọi (dọn ở V8b khi làm lại Tag).
        [CommandMethod(ProjectCommandNames.TagWall)]
        public void TagWallCommand() => CreateAnnotations(dims: false, TagContents.Walls);

        // Nút Tag cửa (TPA_TAG_DOOR) từ V8b là ký hiệu cửa QUÉT CHỌN — ProjectCommands.DoorTags.cs.

        /// <summary>Lệnh cũ: tag tường + cửa một lần (giữ cho bản vẽ / thói quen cũ; giao diện dùng hai nút riêng).</summary>
        [CommandMethod(ProjectCommandNames.TagAuto)]
        public void TagAutoCommand() => CreateAnnotations(dims: false, TagContents.All);

        private static void CreateAnnotations(bool dims, string content)
        {
            string what = dims ? "dim tự động" : content == TagContents.Walls ? "tag tường" : content == TagContents.Doors ? "tag cửa" : "tag tường + cửa";
            Run("tạo " + what, (doc, ed, service) =>
            {
                ProjectModel project = service.GetCurrent();
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                string sides = DimSides.All;
                bool all = false;
                Point3d? picked = null;
                while (picked is null && !all)
                {
                    string sideText = sides == DimSides.All ? "4 phía" : "dưới + trái";
                    var options = new PromptPointOptions(dims ? $"\nBấm vào mặt bằng cần dim ({sideText})" : $"\nBấm vào mặt bằng cần {what}")
                    {
                        AppendKeywordsToMessage = true,
                    };
                    options.Keywords.AddKey("All", "M", "Mọi mặt bằng");
                    if (dims)
                    {
                        options.Keywords.AddKey("Sides", "P", "Đổi phía (4 phía / dưới + trái)");
                    }

                    PromptPointResult result = ed.GetPoint(options);
                    if (result.Status == PromptStatus.Keyword)
                    {
                        if (result.StringResult == "All")
                        {
                            all = true;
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
                var overhangNeed = new GridOverhangNeeds();
                bool found = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    List<(ObjectId Id, PlacedGrid Grid)> targets;
                    if (all)
                    {
                        targets = renderer.PlanGrids();
                    }
                    else
                    {
                        Point3d p = picked!.Value;
                        var hit = renderer.GridAt(new TPArch.Core.Geometry.Vector2(p.X, p.Y));
                        targets = hit is null ? new List<(ObjectId Id, PlacedGrid Grid)>() : new List<(ObjectId Id, PlacedGrid Grid)> { hit.Value };
                    }

                    if (targets.Count == 0)
                    {
                        return false;
                    }

                    ViewSet existing = ViewReader.All(tr, db);
                    List<(ObjectId Id, AnnotationSet Set)> tagSets = renderer.OwnSets(existing.TagSets); // bộ chép theo cả mặt bằng là bộ của mặt bằng chép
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
                                var old = tagSets.FirstOrDefault(s => s.Set.GridHandle == handle && s.Set.Content == part);
                                var legacy = tagSets.FirstOrDefault(s => s.Set.GridHandle == handle && s.Set.Content == TagContents.All);
                                if (old.Set is null && legacy.Set != null)
                                {
                                    // Bộ tag cũ (tường + cửa): phần này dùng lại bộ cũ, phần kia tách sang bộ mới (giữ nguyên tag đang có).
                                    legacy.Set.Content = part;
                                    old = legacy;
                                    string other = part == TagContents.Walls ? TagContents.Doors : TagContents.Walls;
                                    if (!tagSets.Any(s => s.Set.GridHandle == handle && s.Set.Content == other))
                                    {
                                        AnnotationSet split = renderer.SplitTags(legacy.Set, other);
                                        tagSets.Add((renderer.CreateAnnotation(split, false, target.Grid), split));
                                        created++;
                                    }
                                }

                                if (old.Set != null)
                                {
                                    renderer.UpdateAnnotation((BlockReference)tr.GetObject(old.Id, OpenMode.ForRead), old.Set, false, again: true);
                                    updated++;
                                }
                                else
                                {
                                    renderer.CreateAnnotation(new AnnotationSet { GridHandle = handle, Content = part }, false, target.Grid);
                                    created++;
                                }
                            }
                        }

                        // Khung mặt bằng của lưới này: tên chừa chỗ cho dim phía dưới (nếu dim lòi khỏi bóng trục).
                        foreach (var plan in existing.Plans.Where(p => p.View.GridHandle == handle))
                        {
                            var planReference = (BlockReference)tr.GetObject(plan.Id, OpenMode.ForWrite, false, true);
                            if (!ViewUpdater.HasPendingText(tr, planReference)) // tên đối tác sửa chưa quét → giữ (ADR-0011)
                            {
                                renderer.UpdatePlanView(planReference, plan.View);
                            }
                        }
                    }

                    if (dims)
                    {
                        DimStyles.PurgeLegacy(tr, db); // dim vừa vẽ lại theo kiểu mẫu → kiểu cũ TPA_DIM_ hết dùng thì xóa
                    }

                    overhangNeed = renderer.DimOverhangNeeds;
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

                // Bóng trục cách chuỗi dim ngoài cùng 0,5 × dimspace, ĐỀU mọi phía (người dùng 24/10: "xa quá xấu", "không đều"): đặt đoạn
                // thò riêng từng đầu trục của TỪNG nhóm song song trong lưới chung (G2b; làm tròn lên 50 mm); đầu không có dim → theo đoạn thò chung.
                if (dims && overhangNeed.Any && overhangNeed.Apply(service.GetCurrent().Grid) is GridSystem fitted)
                {
                    SetSharedGrid(doc, ed, service, fitted);
                    warnings.RemoveAll(w => w.StartsWith("Dim tự động: đoạn thò trục", StringComparison.Ordinal));
                    double common = fitted.Overhang;
                    IEnumerable<string> parts = fitted.Groups.Where(g => g.Kind == GridGroupKind.Parallel).Select(g =>
                    {
                        GridAxisDef? first = fitted.AxesOf(g.Id).FirstOrDefault();
                        string Text(string name, double? v) => v.HasValue ? $"{name} {v.Value:0}" : $"{name} theo chung ({common:0})";
                        string label = GridTable.Row(fitted, g.Id)?.Title ?? g.Label();
                        return $"{label}: {Text("đầu", first?.StartOverhang)}, {Text("cuối", first?.EndOverhang)}";
                    });
                    ed.WriteMessage("\nTP-Arch: đã chỉnh đoạn thò trục để bóng trục cách dim đều 0,5 × dimspace — "
                        + string.Join("; ", parts) + " mm (U để trả lại).");
                }

                ed.WriteMessage($"\nTP-Arch: {what}: tạo {created}, cập nhật {updated} bộ."
                    + (dims ? " Sửa tường / cửa rồi bấm ⟳ là dim vẽ lại theo."
                        : " Sửa tường / cửa rồi bấm ⟳ là tag theo; tag bạn đã dời, sửa chữ hay xóa thì giữ nguyên. Tag đã xóa: bấm lại nút này là hiện."));
                TPArch.UI.Feedback.Toasts.Success($"{what}: tạo {created}, cập nhật {updated} bộ");
                PrintWarnings(ed, warnings);
            });
        }
    }
}
