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
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.Grids;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Project.Commands.ProjectCommands))]

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Lệnh của module Công trình (spec docs/specs/project/README.md). Ghi khung công trình vào NOD bản vẽ — một transaction / lệnh,
    /// UNDO được. Tab chỉ gửi lệnh, không ghi trực tiếp (rule wpf-mvvm).
    /// </summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>Lưu bản nháp trên tab Công trình (tầng / cao độ, thông tin chung, tầng đang vẽ) vào bản vẽ.</summary>
        [CommandMethod(ProjectCommandNames.Save)]
        public void Save()
        {
            Run("lưu khung công trình", (doc, ed, service) =>
            {
                // Không có bản nháp (gõ lệnh tay) → lưu khung đang dùng (vd. tạo từ cao độ ở Cài đặt) vào bản vẽ.
                ProjectModel project = service.Pending ?? service.GetCurrent();
                LevelScales.KeepStored(project.Levels, service.GetCurrent().Levels); // tỷ lệ tầng chỉ đổi ở bảng nhỏ khung / tên bản vẽ (B6c)
                IReadOnlyList<string> errors = ProjectRules.Validate(project);
                if (errors.Count > 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa lưu được khung công trình:");
                    foreach (string error in errors)
                    {
                        ed.WriteMessage("\n  - " + error);
                    }

                    return;
                }

                WriteAndRefresh(doc, ed, project);
                service.Pending = null;
                ed.WriteMessage(
                    $"\nTP-Arch: đã lưu khung công trình — {project.Levels.Count} tầng, đang vẽ \"{project.CurrentLevel?.Name}\".");
                service.RaiseChanged();
            });
        }

        /// <summary>
        /// Bảng "Thiết lập tầng &amp; cao độ" giữa màn hình → OK ghi tầng / cao dầm / tầng đang vẽ vào khung công trình đã lưu
        /// (phần thông tin chung đang sửa dở trên tab không bị ghi kèm, chỉ nhận tầng mới).
        /// </summary>
        [CommandMethod(ProjectCommandNames.LevelsForm)]
        public void LevelsForm()
        {
            Run("thiết lập tầng & cao độ", (doc, ed, service) =>
            {
                var dialog = new LevelsDialog(new LevelsDialogViewModel(service.GetEffective()));
                if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                ProjectModel result = dialog.Result;
                ProjectModel stored = service.GetCurrent();
                ApplyLevels(stored, result);
                if (service.Pending != null)
                {
                    ApplyLevels(service.Pending, result);
                }

                WriteAndRefresh(doc, ed, stored);
                ed.WriteMessage(
                    $"\nTP-Arch: đã lưu {result.Levels.Count} tầng, đang vẽ \"{result.CurrentLevel?.Name}\"."
                    + " Tường đã vẽ: bấm \"⟳ Cập nhật tất cả\" (tab Công trình) để tính lại cao độ theo tầng.");
                service.SetWorkingLevel(result.CurrentLevelId); // báo tab + Shop Tường nạp lại
            });
        }

        /// <summary>
        /// Bảng lưới trục CHUNG của công trình (v2, G2 — nhóm song song / xiên / quạt / cung, trục phụ, mẫu nhanh, Kiểm tra lưới): sửa lưới → lưu vào
        /// khung công trình → cập nhật MỌI block lưới trong không gian hiện tại (mỗi block giữ điểm gốc + góc riêng: mặt bằng tầng, trích đoạn...).
        /// Chưa có block nào → chọn điểm gốc để vẽ.
        /// </summary>
        [CommandMethod(ProjectCommandNames.GridForm)]
        public void GridForm()
        {
            Run("vẽ lưới trục", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                List<(ObjectId Id, PlacedGrid Grid)> blocks = db.Run(tr => GridReader.All(tr, db));

                ProjectModel effective = service.GetEffective();
                var picked = new List<ObjectId>(); // G8: nét CAD đã thêm thành trục ("＋ Thêm từ nét CAD…")
                GridSystem? edited = ShowGridDialog(ed, db, settings, blocks, effective.Grid, null, null, picked);
                if (edited is null)
                {
                    return;
                }

                GridSystem shared = edited;
                PlacedGrid? fresh = null;
                if (blocks.Count == 0)
                {
                    PromptPointResult origin = ed.GetPoint("\nĐiểm gốc lưới (điểm \"gốc\" của bảng lưới — thường là giao trục đầu tiên dọc × ngang): ");
                    if (origin.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    Matrix3d ucs = ed.CurrentUserCoordinateSystem;
                    Point3d o = origin.Value.TransformBy(ucs);
                    Vector3d x = Vector3d.XAxis.TransformBy(ucs);
                    fresh = new PlacedGrid(shared.Clone(), o.X, o.Y, Math.Atan2(x.Y, x.X));
                }

                SaveSharedGrid(doc, ed, service, settings, blocks, shared, fresh);
                ed.WriteMessage(
                    $"\nTP-Arch: lưới chung {GridTable.Summary(shared)} — "
                    + (fresh != null ? "đã vẽ tại điểm gốc." : $"đã cập nhật {blocks.Count} lưới trong bản vẽ.")
                    + " Bấm \"Áp tường\" (tab Shop Tường) rồi chọn lưới để dựng tường.");
                service.RaiseChanged();
                OfferEraseCurves(ed, db, picked);
            });
        }

        /// <summary>
        /// Lưu lưới chung (khung đã LƯU + bản nháp tab) → vẽ block mới <paramref name="fresh"/> (nếu có) + cập nhật các block lưới <paramref name="blocks"/>
        /// → vẽ lại khung nhìn. Một giao dịch cho lưới, một cho khung công trình (như trước G2).
        /// </summary>
        private static void SaveSharedGrid(Document doc, Editor ed, ProjectService service, ProjectSettings settings, List<(ObjectId Id, PlacedGrid Grid)> blocks,
            GridSystem shared, PlacedGrid? fresh)
        {
            Database db = doc.Database;

            // G6: cấu kiện đã gắn lưới đi theo — đếm trước, hỏi một lần (Enter = dời theo), dời SAU khi lưới đã ghi, cùng lệnh → một bước UNDO.
            GridFollowContext? follow = AskGridFollow(ed, db, blocks, shared);

            // Ghi vào khung đã LƯU (không kéo theo phần tầng đang sửa dở trên tab); bản nháp nhận lưới mới luôn.
            ProjectModel stored = service.GetCurrent();
            stored.Grid = shared.Clone();
            if (service.Pending != null)
            {
                service.Pending.Grid = shared.Clone();
            }

            var gridWarnings = new List<string>();
            db.Run(tr =>
            {
                var renderer = new GridRenderer(tr, db, settings);
                if (fresh != null)
                {
                    renderer.Create(fresh);
                }

                GridSync.UpdateBlocks(tr, db, renderer, blocks, shared, gridWarnings);
            });

            PrintWarnings(ed, gridWarnings);
            if (follow != null)
            {
                var followWarnings = new List<string>();
                var moved = new List<GridFollowCount>();
                foreach (IGridFollower follower in GridFollowers.All)
                {
                    moved.AddRange(follower.Apply(doc, follow, followWarnings));
                }

                string summary = GridFollowers.Summary(moved);
                if (summary.Length > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: cấu kiện đi theo lưới — {summary}.");
                }

                PrintWarnings(ed, followWarnings);
            }

            WriteAndRefresh(doc, ed, stored); // tên bản vẽ dưới lưới dời theo lưới mới
        }

        /// <summary>
        /// G6 (spec grid-v2 "G6 — đi theo lưới"): lưới bật "cấu kiện đi theo" và có cấu kiện đã gắn sẽ dời / bỏ gắn → hiện số ("12 cột, 8 dầm, 6 tường") và
        /// hỏi [Dời theo / Bỏ qua lần này]; ESC = bỏ qua lần này (lưới vẫn lưu). Trả về bối cảnh để dời; null = không dời.
        /// </summary>
        private static GridFollowContext? AskGridFollow(Editor ed, Database db, List<(ObjectId Id, PlacedGrid Grid)> blocks, GridSystem shared)
        {
            if (!shared.FollowComponents || blocks.Count == 0 || GridFollowers.All.Count == 0)
            {
                return null;
            }

            var context = new GridFollowContext(blocks.Select(b => b.Grid), shared);
            List<GridFollowCount> counts = db.Run(tr => GridFollowers.All.SelectMany(f => f.Count(tr, db, context)).ToList());
            string summary = GridFollowers.Summary(counts);
            if (summary.Length == 0)
            {
                return null;
            }

            var options = new PromptKeywordOptions($"\nCấu kiện gắn lưới sẽ đi theo: {summary}")
            {
                AllowNone = true,
                AppendKeywordsToMessage = true,
            };
            options.Keywords.Add("Follow", "Doi", "Dời theo");
            options.Keywords.Add("Skip", "Boqua", "Bỏ qua lần này");
            options.Keywords.Default = "Follow";
            PromptResult answer = ed.GetKeywords(options);
            bool yes = answer.Status == PromptStatus.None || (answer.Status == PromptStatus.OK && answer.StringResult == "Follow");
            if (!yes)
            {
                ed.WriteMessage("\nTP-Arch: cấu kiện đứng yên lần này (vẫn gắn lưới).");
            }

            return yes ? context : null;
        }

        /// <summary>
        /// Thay lưới chung bằng <paramref name="shared"/> (vd. đoạn thò từng nhóm vừa khít dim tự động) — mọi block lưới + khung mặt bằng vẽ lại. Cùng lệnh
        /// với dim → một lần U trả lại cả hai. Bản nháp tab nhận lưới mới (như TPA_GRID_FORM).
        /// </summary>
        private static void SetSharedGrid(Document doc, Editor ed, ProjectService service, GridSystem shared)
        {
            Database db = doc.Database;
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel stored = service.GetCurrent();
            stored.Grid = shared.Clone();
            if (service.Pending != null)
            {
                service.Pending.Grid = shared.Clone();
            }

            var gridWarnings = new List<string>();
            db.Run(tr =>
            {
                var renderer = new GridRenderer(tr, db, settings);
                GridSync.UpdateBlocks(tr, db, renderer, GridReader.All(tr, db), shared, gridWarnings);
            });

            PrintWarnings(ed, gridWarnings);

            WriteAndRefresh(doc, ed, stored);
            service.RaiseChanged();
        }

        /// <summary>Ghi khung công trình + vẽ lại mọi khung mặt bằng / ký hiệu cos trong MỘT transaction.</summary>
        private static void WriteAndRefresh(Document doc, Editor ed, ProjectModel project)
        {
            Database db = doc.Database;
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            var warnings = new List<string>();
            ViewUpdater.Prepare(db, project, warnings);
            (int plans, int marks) = db.Run(tr =>
            {
                ProjectService.Write(tr, db, project);
                return ViewUpdater.UpdateAll(tr, db, project, settings, warnings);
            });
            DeploySheetSync.Sync(db); // cao trần / tầng đổi → tỷ lệ chung của bộ triển khai đổi → khung đi theo (B6)

            if (plans + marks > 0)
            {
                ed.WriteMessage($"\nTP-Arch: đã cập nhật {plans} khung nhìn (mặt bằng / trích đoạn), {marks} ký hiệu cos.");
            }

            PrintWarnings(ed, warnings);
        }

        private static void PrintWarnings(Editor ed, IEnumerable<string> warnings)
        {
            List<string> list = warnings.Distinct().ToList();
            foreach (string warning in list)
            {
                ed.WriteMessage("\n  - " + warning);
            }

            if (list.Count > 0)
            {
                TPArch.UI.Feedback.Toasts.Warning(list.Count == 1 ? list[0] : list.Count + " cảnh báo — xem dòng lệnh");
            }
        }

        private static void ApplyLevels(ProjectModel target, ProjectModel source)
        {
            List<BuildingLevel> before = target.Levels;
            target.Levels = source.Levels.Select(l => l.Clone()).ToList();
            LevelScales.KeepStored(target.Levels, before); // bảng tầng không sửa tỷ lệ tầng (B6c)
            target.DefaultBeamDepth = source.DefaultBeamDepth;
            target.CurrentLevelId = source.CurrentLevelId;
        }

        private static void Run(string action, Action<Document, Editor, ProjectService> body)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            ProjectService? service = ProjectRuntime.Service;
            if (doc is null || service is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            try
            {
                body(doc, ed, service);
            }
            catch (ArgumentException ex)
            {
                ed.WriteMessage($"\nTP-Arch: chưa {action} được — {ex.Message}");
                TPArch.UI.Feedback.Toasts.Warning($"Chưa {action} được — {ex.Message}");
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error($"Lỗi khi {action}.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi {action} — {ex.Message} (chi tiết trong file log).");
                TPArch.UI.Feedback.Toasts.Error($"Lỗi khi {action} — gõ TPA_DIAG, gửi file log");
            }
        }
    }
}
