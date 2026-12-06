using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Bản vẽ theo kịch bản (R5a, spec docs/specs/project/scenarios.md): chép mặt bằng tầng theo hạng mục của kịch bản, xếp thành
    /// bảng (cột = tầng, hàng = kịch bản), tùy chọn đặt sẵn vào khung bản vẽ khổ vừa đủ. Bảng kịch bản giữa màn hình.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.ScenarioView)]
        public void ScenarioViewCommand()
        {
            Run("tạo bản vẽ theo kịch bản", (doc, ed, service) =>
            {
                ProjectModel project = service.GetCurrent();
                Database db = doc.Database;
                List<ViewTemplate> templates = db.Run(tr => ViewTemplateStore.Read(tr, db, out _));
                ScenarioRequest? request = service.PendingScenario;
                service.PendingScenario = null;

                List<ViewTemplate> chosen;
                List<string> levelIds;
                bool withSheet;
                if (request != null)
                {
                    chosen = request.TemplateIds.Select(id => ScenarioRules.Find(templates, id)).Where(t => t != null).Select(t => t!).ToList();
                    levelIds = request.LevelIds.ToList();
                    withSheet = request.WithSheet;
                }
                else
                {
                    // V6-6: nút Mặt bằng — chọn mặt bằng đã quét → tick kịch bản trên mini panel → điểm đặt. Chưa quét mà Enter → cách cũ (tầng + khung).
                    ProjectSettings scanSettings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                    PlanChoice planChoice = AskPlans(ed, db, project, scanSettings, "mặt bằng");
                    if (planChoice.Cancelled)
                    {
                        return;
                    }

                    if (planChoice.Plans.Count > 0)
                    {
                        CreateScanScenarios(ed, db, service, project, scanSettings, planChoice.Plans, templates);
                        return;
                    }

                    List<ViewTemplate>? picked = AskTemplates(ed, templates);
                    if (picked is null)
                    {
                        return;
                    }

                    chosen = picked;
                    BuildingLevel? level = ChooseLevel(ed, project, "\nTầng (0 = mọi tầng đã có mặt bằng)", allowAuto: true);
                    levelIds = level is null ? new List<string>() : new List<string> { level.Id };
                    bool? sheet = AskYesNo(ed, "\nĐặt sẵn vào khung bản vẽ?");
                    if (sheet is null)
                    {
                        return;
                    }

                    withSheet = sheet.Value;
                }

                if (chosen.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa chọn kịch bản nào.");
                    return;
                }

                // Mặt bằng tầng nguồn (mỗi tầng lấy khung mặt bằng đầu tiên).
                List<(ObjectId Id, PlanView View)> plans = db.Run(tr => ViewReader.All(tr, db).Plans);
                var sources = new List<(BuildingLevel Level, long PlanHandle)>();
                var warnings = new List<string>();
                foreach (BuildingLevel level in ProjectRules.Sorted(project.Levels))
                {
                    if (levelIds.Count > 0 && !levelIds.Contains(level.Id))
                    {
                        continue;
                    }

                    var plan = plans.FirstOrDefault(p => p.View.LevelId == level.Id);
                    if (plan.View is null)
                    {
                        if (levelIds.Count > 0)
                        {
                            warnings.Add($"Tầng \"{level.Name}\" chưa có mặt bằng tầng — bấm \"Mặt bằng tầng\" (tab Trục & Cos) trước.");
                        }

                        continue;
                    }

                    sources.Add((level, plan.Id.Handle.Value));
                }

                if (sources.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa có mặt bằng tầng nào để chép — bấm \"Mặt bằng tầng\" (tab Trục & Cos) trước.");
                    PrintWarnings(ed, warnings);
                    return;
                }

                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                // Kịch bản mới theo tỷ lệ tầng nguồn (B6c3 — chưa đặt riêng); nhiều tầng → tỷ lệ thô nhất để ô / khung đủ chỗ cho mọi bản.
                double LevelScaleOf((BuildingLevel Level, long PlanHandle) s) =>
                    LevelScales.Plan(project, settings, s.Level.Id, plans.FirstOrDefault(p => p.Id.Handle.Value == s.PlanHandle).View?.Scale ?? 0);
                double scale = sources.Max(LevelScaleOf);
                ProjectSettings scaled = LevelScales.With(settings, scale);
                double textHeight = SettingsRules.TextHeight(scaled);
                double radius = GridRenderer.BubbleRadius(scaled);
                (Vector2 min, Vector2 max) = ScenarioRules.ContentBounds(project.Grid, radius, textHeight, textHeight * 2);
                double width = max.X - min.X;
                double height = max.Y - min.Y;

                SheetFitResult? fit = null;
                double cellWidth;
                double cellHeight;
                if (withSheet)
                {
                    fit = SheetFit.Choose(width, height, scale);
                    cellWidth = fit.Width + (30 * scale);
                    cellHeight = fit.Height + (30 * scale);
                    if (!fit.Fits)
                    {
                        warnings.Add($"Bản vẽ lớn hơn vùng vẽ khổ A0 ở 1:{scale:0} — khung A0 đặt giữa bản vẽ; bấm chọn khung rồi đổi tỷ lệ ở bảng nhỏ.");
                    }
                }
                else
                {
                    cellWidth = width + Math.Max(5000, width * 0.3);
                    cellHeight = height + Math.Max(5000, height * 0.3);
                }

                string where = withSheet ? $"khung {fit!.Paper} đầu tiên" : "bản vẽ đầu tiên";
                var pointOptions = new PromptPointOptions(
                    $"\nGóc trái dưới {where} ({chosen.Count} kịch bản × {sources.Count} tầng: tầng xếp sang phải, kịch bản xếp xuống dưới)");
                PromptPointResult pointResult = ed.GetPoint(pointOptions);
                if (pointResult.Status != PromptStatus.OK)
                {
                    return;
                }

                Point3d p = pointResult.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                var start = new Vector2(p.X, p.Y);
                Vector2 contentCenter = (min + max) / 2;
                var created = new List<(ObjectId Id, ScenarioView View, ViewTemplate Template, string LevelName, Vector2 FrameOrigin)>();

                ViewUpdater.Prepare(db, project, warnings);
                db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    for (int row = 0; row < chosen.Count; row++)
                    {
                        for (int column = 0; column < sources.Count; column++)
                        {
                            Vector2 cell = start + ScenarioRules.CellOffset(row, column, cellWidth, cellHeight);
                            Vector2 gridAt = fit is null ? cell - min : cell + fit.AreaCenter - contentCenter;
                            var view = new ScenarioView
                            {
                                TemplateId = chosen[row].Id,
                                LevelId = sources[column].Level.Id,
                                PlanHandle = sources[column].PlanHandle,
                                Scale = Math.Abs(LevelScaleOf(sources[column]) - scale) < 1e-9 ? 0 : scale, // tầng khác tỷ lệ chung của ô / khung → tỷ lệ riêng = tỷ lệ khung
                            };
                            ObjectId id = renderer.CreateScenario(view, chosen[row], gridAt.ToPoint3d());
                            created.Add((id, view, chosen[row], sources[column].Level.Name, cell));
                        }
                    }

                    warnings.AddRange(renderer.Warnings);
                });

                int sheets = 0;
                if (fit != null)
                {
                    ISheetPlacer? placer = ProjectRuntime.Host?.GetService<ISheetPlacer>();
                    if (placer is null)
                    {
                        warnings.Add("Không có module Bộ bản vẽ — chưa đặt khung (bản vẽ vẫn tạo).");
                    }
                    else
                    {
                        var handles = new List<(ObjectId Id, ScenarioView View, long Sheet)>();
                        foreach (var item in created)
                        {
                            long sheet = placer.CreateSheet(ScenarioRules.SheetName(item.Template, item.LevelName), item.Template.Group,
                                fit.Paper, fit.Landscape, scale, item.FrameOrigin.X, item.FrameOrigin.Y);
                            if (sheet != 0)
                            {
                                handles.Add((item.Id, item.View, sheet));
                                sheets++;
                            }
                        }

                        db.Run(tr =>
                        {
                            foreach ((ObjectId id, ScenarioView view, long sheet) in handles)
                            {
                                view.SheetHandle = sheet;
                                EnvelopeStore.Write(tr, tr.GetObject(id, OpenMode.ForWrite), ScenarioStorage.Views.Wrap(view));
                            }
                        });
                    }
                }

                ed.WriteMessage($"\nTP-Arch: đã tạo {created.Count} bản vẽ theo kịch bản"
                    + (sheets > 0 ? $", đặt vào {sheets} khung {fit!.Paper} 1:{scale:0} (xem tab Xuất bản)." : ".")
                    + " Sửa mô hình trên mặt bằng tầng rồi bấm ⟳ là các bản vẽ chép lại.");
                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>
        /// Mặt bằng từ MẶT BẰNG ĐÃ QUÉT (V6-6): mini panel tick kịch bản hiện trong lúc hỏi góc trái dưới (K / ⚙ = bảng Kịch bản rồi hỏi lại) → mỗi (kịch bản × mặt bằng) một bản
        /// chép, cột = mặt bằng (thấp → cao), hàng = kịch bản. Không đặt sẵn vào khung.
        /// </summary>
        private static void CreateScanScenarios(Editor ed, Database db, ProjectService service, ProjectModel project, ProjectSettings settings, List<PlanScan> plans,
            List<ViewTemplate> templates)
        {
            List<PlanScan> ordered = PlanScans.Ordered(plans, project.Levels);
            List<ViewTemplate> chosen;
            Point3d corner;
            using (var panel = new ScenarioPickPanel(ordered.Count))
            {
                while (true)
                {
                    panel.Show(templates);
                    var options = new PromptPointOptions($"\nGóc trái dưới bản vẽ đầu tiên ({ordered.Count} mặt bằng xếp sang phải, kịch bản xếp xuống dưới)")
                    {
                        AppendKeywordsToMessage = true,
                    };
                    options.Keywords.AddKey(ScenarioPickPanel.TemplatesKeyword, "K", "Kịch bản");
                    PromptPointResult result = ed.GetPoint(options);
                    if (result.Status == PromptStatus.Keyword)
                    {
                        panel.Hide();
                        templates = EditTemplates(ed, db, service, project) ?? templates;
                        continue;
                    }

                    if (result.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    var ids = panel.CheckedIds;
                    chosen = ids.Select(id => ScenarioRules.Find(templates, id)).Where(t => t != null).Select(t => t!).ToList();
                    if (chosen.Count == 0)
                    {
                        ed.WriteMessage("\nTP-Arch: tick ít nhất một kịch bản trên bảng nhỏ.");
                        continue;
                    }

                    corner = result.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    break;
                }
            }

            double scale = ordered.Max(p => LevelScales.Of(project, settings, p.LevelId));
            double textHeight = SettingsRules.TextHeight(LevelScales.With(settings, scale));
            double width = ordered.Max(p => p.MaxX - p.MinX);
            double height = ordered.Max(p => p.MaxY - p.MinY);
            double titleReserve = textHeight * 8; // tên bản vẽ + tỷ lệ dưới khung quét
            double cellWidth = width + Math.Max(5000, width * 0.3);
            double cellHeight = height + titleReserve + Math.Max(5000, height * 0.3);
            var start = new Vector2(corner.X, corner.Y);
            var warnings = new List<string>();
            int created = 0;
            ViewUpdater.Prepare(db, project, warnings);
            db.Run(tr =>
            {
                var renderer = new ViewRenderer(tr, db, settings, project);
                for (int row = 0; row < chosen.Count; row++)
                {
                    for (int column = 0; column < ordered.Count; column++)
                    {
                        PlanScan plan = ordered[column];
                        Vector2 cell = start + ScenarioRules.CellOffset(row, column, cellWidth, cellHeight) + new Vector2(0, titleReserve);
                        Vector2 at = cell - (plan.Min - plan.Origin); // khung quét đặt góc trái dưới tại ô
                        double levelScale = LevelScales.Of(project, settings, plan.LevelId);
                        var view = new ScenarioView
                        {
                            TemplateId = chosen[row].Id,
                            LevelId = plan.LevelId,
                            PlanScanId = plan.Id,
                            Scale = Math.Abs(levelScale - scale) < 1e-9 ? 0 : scale,
                        };
                        renderer.CreateScenario(view, chosen[row], at.ToPoint3d());
                        created++;
                    }
                }

                warnings.AddRange(renderer.Warnings);
            });

            ed.WriteMessage($"\nTP-Arch: đã tạo {created} mặt bằng ({chosen.Count} kịch bản × {ordered.Count} mặt bằng đã quét)."
                + " Sửa mô hình rồi bấm ⟳ là các bản vẽ chép lại.");
            TPArch.UI.Feedback.Toasts.Success($"Đã tạo {created} mặt bằng", "plan");
            PrintWarnings(ed, warnings);
        }

        /// <summary>Bảng kịch bản giữa màn hình → lưu + vẽ lại mọi bản vẽ theo kịch bản. Hủy → null; lưu → danh sách mới.</summary>
        private static List<ViewTemplate>? EditTemplates(Editor ed, Database db, ProjectService service, ProjectModel? project = null)
        {
            List<ViewTemplate> templates = db.Run(tr => ViewTemplateStore.Read(tr, db, out _));
            Dictionary<string, int> usage = db.Run(tr => ViewReader.All(tr, db).Scenarios
                .GroupBy(s => s.View.TemplateId).ToDictionary(g => g.Key, g => g.Count()));
            string select = service.PendingTemplate;
            service.PendingTemplate = string.Empty;

            var dialog = new ViewTemplatesDialog(new ViewTemplatesDialogViewModel(templates, usage, select));
            if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
            {
                return null;
            }

            List<ViewTemplate> result = dialog.Result;
            project ??= service.GetCurrent();
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            var warnings = new List<string>();
            ViewUpdater.Prepare(db, project, warnings);
            int views = db.Run(tr =>
            {
                ViewTemplateStore.Write(tr, db, result);
                return ViewUpdater.UpdateAll(tr, db, project, settings, warnings).Plans;
            });
            DeploySheetSync.Sync(db); // khung tên bộ triển khai đi theo hình (B6)

            ed.WriteMessage($"\nTP-Arch: đã lưu {result.Count} kịch bản, vẽ lại {views} khung nhìn.");
            PrintWarnings(ed, warnings);
            service.RaiseChanged();
            return result;
        }

        /// <summary>Bảng kịch bản giữa màn hình → lưu vào bản vẽ + vẽ lại mọi bản vẽ theo kịch bản.</summary>
        [CommandMethod(ProjectCommandNames.ViewTemplates)]
        public void ViewTemplatesCommand()
        {
            Run("sửa kịch bản bản vẽ", (doc, ed, service) => EditTemplates(ed, doc.Database, service));
        }

        /// <summary>Liệt kê kịch bản, hỏi số (vd. "1,3" hoặc "*"). Hủy → null.</summary>
        private static List<ViewTemplate>? AskTemplates(Editor ed, IReadOnlyList<ViewTemplate> templates)
        {
            for (int i = 0; i < templates.Count; i++)
            {
                ed.WriteMessage($"\n  {i + 1}. {templates[i].Name}");
            }

            while (true)
            {
                PromptResult answer = ed.GetString(new PromptStringOptions("\nKịch bản (số, cách nhau dấu phẩy; * = tất cả)")
                {
                    AllowSpaces = true,
                    DefaultValue = "1",
                    UseDefaultValue = true,
                });
                if (answer.Status != PromptStatus.OK)
                {
                    return null;
                }

                string text = (answer.StringResult ?? string.Empty).Trim();
                if (text == "*")
                {
                    return templates.ToList();
                }

                var result = new List<ViewTemplate>();
                bool ok = true;
                foreach (string part in text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n >= 1 && n <= templates.Count)
                    {
                        if (!result.Contains(templates[n - 1]))
                        {
                            result.Add(templates[n - 1]);
                        }
                    }
                    else
                    {
                        ok = false;
                    }
                }

                if (ok && result.Count > 0)
                {
                    return result;
                }

                ed.WriteMessage($"\nGõ số từ 1 đến {templates.Count}, vd. 1,3 — hoặc * cho tất cả.");
            }
        }

        private static bool? AskYesNo(Editor ed, string message, bool defaultYes = true)
        {
            var options = new PromptKeywordOptions(message) { AllowNone = true, AppendKeywordsToMessage = true };
            options.Keywords.AddKey("Yes", "C", "Có");
            options.Keywords.AddKey("No", "K", "Không");
            options.Keywords.Default = defaultYes ? "Yes" : "No";
            PromptResult result = ed.GetKeywords(options);
            if (result.Status == PromptStatus.None)
            {
                return defaultYes;
            }

            return result.Status == PromptStatus.OK ? result.StringResult == "Yes" : (bool?)null;
        }
    }
}
