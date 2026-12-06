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
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;
using TPArch.UI.Feedback;
using TPArch.UI.State;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Trục cos (V4 06/12, spec docs/specs/ui/free-drawing.md câu V4-4): bấm 2 điểm — điểm 1 = cos ±0.000 (đầu trái), điểm 2 = đầu phải (chỗ ký hiệu cos); mỗi tầng một nét
    /// ngang + ký hiệu cos của tool + tên. Phím T trước điểm 1 = chọn tầng (mặc định tất cả). Chưa có tầng → tầng mặc định ⚙ (cos riêng). Bấm nét → mini panel.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        private const string LevelAxisPickKey = "levels.axis.pick";

        [CommandMethod(ProjectCommandNames.LevelAxis)]
        public void LevelAxis()
        {
            Run("vẽ trục cos", (doc, ed, service) =>
            {
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                bool hasLevels = project.Levels.Count > 0;
                List<BuildingLevel> all = ProjectRules.Sorted(ProjectRules.EffectiveLevels(project.Levels, settings.Levels));
                List<BuildingLevel> chosen = all;
                Point3d first;
                while (true)
                {
                    string which = chosen.Count == all.Count ? "mọi tầng" : $"{chosen.Count} tầng";
                    var options = new PromptPointOptions($"\nĐiểm cos ±0.000 — đầu trái ({which})") { AllowNone = false, AppendKeywordsToMessage = true };
                    options.Keywords.AddKey("Levels", "T", "Chọn tầng");
                    PromptPointResult result = ed.GetPoint(options);
                    if (result.Status == PromptStatus.Keyword)
                    {
                        (bool cancelled, List<BuildingLevel>? picked) = PickLevels(ed, all);
                        if (cancelled)
                        {
                            return; // Esc như AutoCAD: hủy cả lệnh
                        }

                        if (picked != null)
                        {
                            chosen = picked;
                        }

                        continue;
                    }

                    if (result.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    first = result.Value;
                    break;
                }

                var second = new PromptPointOptions("\nĐầu phải (chỗ ký hiệu cos)") { UseBasePoint = true, BasePoint = first };
                PromptPointResult end = ed.GetPoint(second);
                if (end.Status != PromptStatus.OK)
                {
                    return;
                }

                Matrix3d ucs = ed.CurrentUserCoordinateSystem;
                double angle = UcsAngle(ed);
                double textHeight = SettingsRules.TextHeight(settings);
                List<LevelAxisDraft> drafts = LevelAxisRules.Layout(chosen, new Vector2(first.X, first.Y), end.Value.X, textHeight);
                foreach (LevelAxisDraft draft in drafts)
                {
                    draft.Axis.Angle = angle;
                    if (!hasLevels)
                    {
                        draft.Axis.LevelId = string.Empty; // tầng mặc định ⚙ chưa có trong dữ liệu → cos riêng (vẽ trước, định nghĩa sau — ADR-0025)
                    }

                    draft.Line = new Segment2(ToWorld(draft.Line.Start, first.Z, ucs), ToWorld(draft.Line.End, first.Z, ucs));
                    draft.MarkAt = ToWorld(draft.MarkAt, first.Z, ucs);
                    draft.NameAt = ToWorld(draft.NameAt, first.Z, ucs);
                }

                Database db = doc.Database;
                var warnings = new List<string>();
                if (!string.IsNullOrEmpty(project.LevelMarkerBlock))
                {
                    SymbolBlocks.Ensure(db, project.LevelMarkerBlock, ProjectRuntime.MarkLibrary.BlockFile(project.LevelMarkerBlock), warnings); // ký hiệu cos tự vẽ — không quét cả Model
                }

                db.Run(tr =>
                {
                    var views = new ViewRenderer(tr, db, settings, project);
                    List<ObjectId> ids = drafts.Select(d => LevelAxes.Create(tr, db, settings, views, d, textHeight)).ToList();
                    LevelAxes.Register(tr, db, ids);
                    warnings.AddRange(views.Warnings);
                });

                PrintWarnings(ed, warnings);
                string what = $"{drafts.Count} trục cos" + (hasLevels ? string.Empty : " (tầng mặc định ⚙ — cos riêng)");
                ed.WriteMessage($"\nTP-Arch: đã vẽ {what}. Bấm một nét để sửa tên / cos, Đồng bộ | Riêng.");
                Toasts.Success("Đã vẽ " + what);
            });
        }

        /// <summary>Mini panel trục cos gửi: tên / cos / Đồng bộ | Riêng. Đồng bộ: sửa tầng trong Bảng cao độ (mọi nơi đổi); Riêng: chỉ nét này. Một bước UNDO.</summary>
        [CommandMethod(ProjectCommandNames.LevelAxisEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void LevelAxisEdit()
        {
            Run("sửa trục cos", (doc, ed, service) =>
            {
                LevelAxisPanelHost? panel = ProjectRuntime.LevelAxisPanel;
                List<LevelAxisPatch> patches = panel?.TakePending() ?? new List<LevelAxisPatch>();
                if (patches.Count == 0 || panel is null)
                {
                    return;
                }

                if (!ReferenceEquals(panel.Owner, doc))
                {
                    panel.Hide(); // panel của bản vẽ khác (đã chuyển bản vẽ) — handle không thuộc bản vẽ này
                    return;
                }

                Database db = doc.Database;
                long anchor = patches[0].Anchor;
                if (!db.TryGetObjectId(new Handle(anchor), out ObjectId id) || id.IsErased)
                {
                    panel.Hide();
                    return;
                }

                ProjectModel project = service.GetCurrent().Clone(); // sửa tầng trên bản sao — sai (trùng cos / tên) thì không đụng dữ liệu đang dùng
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                bool levelsChanged = false;
                string? error = null;
                db.Run(tr =>
                {
                    if (!(LevelAxes.TryRead(tr, tr.GetObject(id, OpenMode.ForRead)) is LevelAxis axis))
                    {
                        return;
                    }

                    LevelAxes.AdoptCopy(tr, db, id, axis); // bản COPY → trục riêng của nó, không sửa ký hiệu / chữ của bản gốc
                    if (axis.Synced && project.Levels.Find(l => l.Id == axis.LevelId) is null)
                    {
                        axis.LevelId = string.Empty; // tầng đã xóa → coi là cos riêng (như panel đang hiện)
                    }

                    var views = new ViewRenderer(tr, db, settings, project);
                    foreach (LevelAxisPatch patch in patches)
                    {
                        BuildingLevel? level = axis.Synced ? project.Levels.Find(l => l.Id == axis.LevelId) : null;
                        if (patch.Own == true && axis.Synced)
                        {
                            axis.LevelId = string.Empty; // giữ cos / tên đang vẽ, thành số riêng
                            SetMark(tr, db, views, axis);
                            LevelAxes.Write(tr, (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true), axis);
                        }
                        else if (patch.Own == false && !axis.Synced)
                        {
                            if (!(LevelAxisRules.MatchLevel(axis, project.Levels) is BuildingLevel match))
                            {
                                error = "Chưa có tầng — mở Bảng cao độ trước";
                                continue;
                            }

                            axis.LevelId = match.Id;
                            LevelAxes.Shift(tr, db, id, axis, match.Elevation - axis.Cos, string.Equals(match.Name, axis.Name, StringComparison.Ordinal) ? null : match.Name);
                            SetMark(tr, db, views, axis);
                        }
                        else if (patch.Name != null)
                        {
                            if (level != null)
                            {
                                level.Name = patch.Name; // Đồng bộ: đổi tên tầng → mọi trục / ký hiệu / mặt cắt (AGENTS mục 31)
                                levelsChanged = true;
                            }
                            else
                            {
                                LevelAxes.Shift(tr, db, id, axis, 0, patch.Name);
                            }
                        }
                        else if (patch.Cos != null)
                        {
                            if (!ProjectRules.TryParseCos(patch.Cos, out double cos))
                            {
                                error = $"\"{patch.Cos}\" không phải cos (vd. +3.600)";
                                continue;
                            }

                            if (level != null)
                            {
                                level.Elevation = cos;
                                levelsChanged = true;
                            }
                            else
                            {
                                LevelAxes.Shift(tr, db, id, axis, cos - axis.Cos, null);
                                SetMark(tr, db, views, axis);
                            }
                        }
                    }
                });

                if (levelsChanged)
                {
                    IReadOnlyList<string> problems = ProjectRules.Validate(project);
                    if (problems.Count > 0)
                    {
                        error = problems[0];
                    }
                    else
                    {
                        ProjectModel stored = service.GetCurrent();
                        ApplyLevels(stored, project);
                        if (service.Pending != null)
                        {
                            ApplyLevels(service.Pending, project);
                        }

                        WriteAndRefresh(doc, ed, stored);
                        service.RaiseChanged();
                    }
                }

                if (error != null)
                {
                    ed.WriteMessage($"\nTP-Arch: {error}.");
                    Toasts.Warning(error);
                }

                ShowLevelAxisPanel(doc, id);
            });
        }

        /// <summary>Nạp lại mini panel trục cos theo dữ liệu mới (sau khi sửa).</summary>
        internal static void ShowLevelAxisPanel(Document doc, ObjectId id)
        {
            LevelAxisPanelHost? panel = ProjectRuntime.LevelAxisPanel;
            ProjectService? service = ProjectRuntime.Service;
            if (panel is null || service is null)
            {
                return;
            }

            LevelAxisInfo? info = doc.ReadOnly(tr => LevelAxes.TryRead(tr, tr.GetObject(id, OpenMode.ForRead)) is LevelAxis axis ? LevelAxisInfoOf(axis, service.GetCurrent()) : null);
            if (info != null)
            {
                panel.ShowEdit(doc, info, id.Handle.Value);
            }
        }

        internal static LevelAxisInfo LevelAxisInfoOf(LevelAxis axis, ProjectModel project)
        {
            BuildingLevel? level = axis.Synced ? project.Levels.Find(l => l.Id == axis.LevelId) : null;
            return new LevelAxisInfo
            {
                Name = level?.Name ?? axis.Name,
                Cos = LevelAxisRules.CosText(axis, project.Levels),
                Synced = level != null,
                LevelName = level?.Name ?? string.Empty,
            };
        }

        /// <summary>Ký hiệu cos đi kèm theo trạng thái trục (Đồng bộ ↔ Riêng, cos riêng mới) — giữ chỗ người dùng đã dời ký hiệu.</summary>
        private static void SetMark(Transaction tr, Database db, ViewRenderer views, LevelAxis axis)
        {
            if (LevelAxes.Open(tr, db, axis.Mark) is BlockReference reference && ViewReader.TryReadMark(tr, reference) is LevelMark mark)
            {
                LevelMark wanted = LevelAxes.MarkFor(axis);
                mark.LevelId = wanted.LevelId;
                mark.Offset = wanted.Offset;
                views.UpdateMark(reference, mark);
            }
        }

        /// <summary>Phím T: liệt kê tầng (dưới → trên), gõ số / đoạn (vd. 1,3-5), Enter = tất cả. Nhớ chữ đã gõ trên máy (AGENTS mục 22).</summary>
        private static (bool Cancelled, List<BuildingLevel>? Levels) PickLevels(Editor ed, List<BuildingLevel> all)
        {
            for (int i = 0; i < all.Count; i++)
            {
                ed.WriteMessage($"\n  {i + 1}. {all[i].Name}  {ProjectRules.FormatCos(all[i].Elevation)}");
            }

            string last = ToolState.GetString(LevelAxisPickKey, string.Empty);
            var ask = new PromptStringOptions($"\nTầng vẽ trục cos (vd. 1,3-{all.Count}; * = tất cả) <{(last.Length == 0 ? "*" : last)}>: ") { AllowSpaces = true };
            PromptResult typed = ed.GetString(ask);
            if (typed.Status != PromptStatus.OK)
            {
                return (true, null);
            }

            string text = string.IsNullOrWhiteSpace(typed.StringResult) ? last : typed.StringResult.Trim();
            List<int>? picked = LevelAxisRules.ParsePick(text, all.Count, out string error);
            if (picked is null || picked.Count == 0)
            {
                ed.WriteMessage($"\nTP-Arch: {(error.Length > 0 ? error : "chưa chọn tầng nào.")}");
                return (false, null);
            }

            ToolState.SetString(LevelAxisPickKey, text);
            return (false, picked.Select(i => all[i]).ToList());
        }

        private static Vector2 ToWorld(Vector2 ucs, double z, Matrix3d matrix)
        {
            Point3d p = new Point3d(ucs.X, ucs.Y, z).TransformBy(matrix);
            return new Vector2(p.X, p.Y);
        }
    }
}
