using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.UI.State;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Chọn / quét mặt bằng (V6-3 / V6-4 / V6-7, spec docs/specs/ui/free-drawing.md "V6") — dùng chung cho mặt cắt, mặt đứng, nút Mặt bằng. Mặt bằng đã quét nhớ trong bản vẽ
    /// (<see cref="PlanScanStore"/>); quét = 2 góc → tầng (số trong Bảng cao độ hoặc cos gõ tay) → điểm gốc.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>Chữ chọn mặt bằng lần trước (nhớ trên máy — AGENTS mục 22).</summary>
        private const string PlanPickKey = "views.plans.pick";

        /// <summary>Kết quả hỏi mặt bằng: Esc = <see cref="Cancelled"/>; danh sách rỗng = không dùng mặt bằng quét (cách cũ: theo lưới / toạ độ thật).</summary>
        private sealed class PlanChoice
        {
            public bool Cancelled { get; set; }

            public List<PlanScan> Plans { get; } = new List<PlanScan>();
        }

        /// <summary>
        /// Liệt kê mặt bằng đã quét, hỏi chọn ("1,3", Enter = như lần trước / tất cả, Q = quét thêm). Chưa có mặt bằng nào → quét luôn (Enter ở góc đầu = không dùng mặt bằng quét).
        /// </summary>
        private static PlanChoice AskPlans(Editor ed, Database db, ProjectModel project, ProjectSettings settings, string purpose)
        {
            var choice = new PlanChoice();
            List<BuildingLevel> levels = ProjectRules.Sorted(ProjectRules.EffectiveLevels(project.Levels, settings.Levels));
            while (true)
            {
                List<PlanScan> all = PlanScans.Ordered(db.Run(tr => PlanScanStore.All(tr, db, project, settings)), levels);
                if (all.Count == 0)
                {
                    ed.WriteMessage($"\nTP-Arch: chưa có mặt bằng đã quét — quét vùng mặt bằng dùng cho {purpose}.");
                    PlanScan? first = ScanPlan(ed, db, levels, all, allowSkip: true, out bool cancelled);
                    if (cancelled)
                    {
                        choice.Cancelled = true;
                        return choice;
                    }

                    if (first is null)
                    {
                        return choice; // Enter: không dùng mặt bằng quét
                    }

                    continue;
                }

                for (int i = 0; i < all.Count; i++)
                {
                    PlanScan scan = all[i];
                    ed.WriteMessage($"\n  {i + 1}. {PlanScans.NameOf(scan, levels)}  {ProjectRules.FormatCos(PlanScans.CosOf(scan, levels))}");
                }

                string last = ToolState.GetString(PlanPickKey, "*");
                var ask = new PromptStringOptions($"\nMặt bằng cho {purpose} (vd. 1,3; * = tất cả; Q = quét thêm) <{(last.Length == 0 ? "*" : last)}>: ") { AllowSpaces = true };
                PromptResult typed = ed.GetString(ask);
                if (typed.Status != PromptStatus.OK)
                {
                    choice.Cancelled = true;
                    return choice;
                }

                string text = string.IsNullOrWhiteSpace(typed.StringResult) ? last : typed.StringResult.Trim();
                if (string.Equals(text, "Q", System.StringComparison.OrdinalIgnoreCase))
                {
                    ScanPlan(ed, db, levels, all, allowSkip: false, out bool cancelled);
                    if (cancelled)
                    {
                        choice.Cancelled = true;
                        return choice;
                    }

                    continue;
                }

                List<int>? picked = LevelAxisRules.ParsePick(text, all.Count, out string error);
                if (picked is null || picked.Count == 0)
                {
                    ed.WriteMessage($"\nTP-Arch: {(error.Length > 0 ? error.Replace("tầng", "mặt bằng") : "chưa chọn mặt bằng nào.")}");
                    continue;
                }

                ToolState.SetString(PlanPickKey, text);
                choice.Plans.AddRange(picked.Select(i => all[i]));
                return choice;
            }
        }

        /// <summary>Quét một mặt bằng: 2 góc → tầng → điểm gốc; ghi vào bản vẽ. Esc → <paramref name="cancelled"/>; Enter ở góc đầu (khi cho bỏ qua) → null.</summary>
        private static PlanScan? ScanPlan(Editor ed, Database db, List<BuildingLevel> levels, List<PlanScan> existing, bool allowSkip, out bool cancelled)
        {
            cancelled = false;
            var firstOptions = new PromptPointOptions(allowSkip ? "\nGóc thứ nhất vùng mặt bằng <Enter = cả bản vẽ, không quét>: " : "\nGóc thứ nhất vùng mặt bằng: ")
            {
                AllowNone = allowSkip,
            };
            PromptPointResult first = ed.GetPoint(firstOptions);
            if (first.Status == PromptStatus.None && allowSkip)
            {
                return null;
            }

            if (first.Status != PromptStatus.OK)
            {
                cancelled = true;
                return null;
            }

            PromptPointResult second = ed.GetCorner("\nGóc đối diện: ", first.Value);
            if (second.Status != PromptStatus.OK)
            {
                cancelled = true;
                return null;
            }

            PlanLevelChoice? level = AskPlanLevel(ed, levels, existing);
            if (level is null)
            {
                cancelled = true;
                return null;
            }

            PromptPointResult origin = ed.GetPoint("\nĐiểm gốc — cùng một chỗ ở mọi mặt bằng (vd. giao trục 1-A, góc nhà): ");
            if (origin.Status != PromptStatus.OK)
            {
                cancelled = true;
                return null;
            }

            Matrix3d ucs = ed.CurrentUserCoordinateSystem;
            PlanScan scan = PlanScans.Create(ToPlan(first.Value, ucs), ToPlan(second.Value, ucs), ToPlan(origin.Value, ucs), level);
            db.Run(tr => PlanScanStore.Add(tr, db, scan));
            ed.WriteMessage($"\nTP-Arch: đã nhớ mặt bằng {scan.Name} ({ProjectRules.FormatCos(scan.Cos)}) trong bản vẽ.");
            return scan;
        }

        /// <summary>"Tầng của mặt bằng này": liệt kê Bảng cao độ, gợi ý tầng chưa quét thấp nhất; số → tầng, cos → tự do. Esc → null.</summary>
        private static PlanLevelChoice? AskPlanLevel(Editor ed, List<BuildingLevel> levels, List<PlanScan> existing)
        {
            for (int i = 0; i < levels.Count; i++)
            {
                ed.WriteMessage($"\n  {i + 1}. {levels[i].Name}  {ProjectRules.FormatCos(levels[i].Elevation)}");
            }

            int suggested = PlanScans.NextLevelIndex(levels, existing);
            string hint = suggested >= 0 ? levels[suggested].Name : "±0.000";
            while (true)
            {
                string range = levels.Count > 0 ? $"1–{levels.Count} hoặc cos, vd. +3300" : "cos, vd. +3300";
                PromptResult typed = ed.GetString(new PromptStringOptions($"\nTầng của mặt bằng này ({range}) <{hint}>: ") { AllowSpaces = false });
                if (typed.Status != PromptStatus.OK)
                {
                    return null;
                }

                PlanLevelChoice? choice = PlanScans.ParseLevel(typed.StringResult, levels, suggested, out string error);
                if (choice != null)
                {
                    return choice;
                }

                ed.WriteMessage("\nTP-Arch: " + error);
            }
        }

        private static Vector2 ToPlan(Point3d ucsPoint, Matrix3d ucs)
        {
            Point3d world = ucsPoint.TransformBy(ucs);
            return new Vector2(world.X, world.Y);
        }
    }
}
