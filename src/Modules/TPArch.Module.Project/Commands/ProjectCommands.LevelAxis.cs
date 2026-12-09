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
    /// Trục cos (V4 06/12, spec docs/specs/ui/free-drawing.md câu V4-4): bấm 2 điểm — điểm 1 = cos ±0.000 (đầu trái), điểm 2 = đầu phải; mỗi tầng một nét
    /// ngang + ký hiệu cos dùng chung với triển khai (tên dưới vạch) ở đầu trái — hai đầu bật / tắt theo phía (V4-4b). Phím T trước điểm 1 = chọn tầng (mặc định tất cả). Chưa có tầng → tầng mặc định ⚙ (cos riêng). Bấm nét → mini panel.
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

                var second = new PromptPointOptions("\nĐầu phải") { UseBasePoint = true, BasePoint = first };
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
                }

                Database db = doc.Database;
                db.Run(tr =>
                {
                    var context = new LevelAxisContext(settings, project, LevelMarkSharing.LookForNewAxes(tr, db, out bool seeded)); // chưa lưu thiết lập → mẫu của bộ triển khai (07/12)
                    List<ObjectId> ids = drafts.Select(d => LevelAxes.Create(tr, db, context, d)).ToList();
                    LevelAxes.Register(tr, db, ids);
                    if (seeded || context.LookChanged)
                    {
                        LevelAxes.WriteLook(tr, db, context.Look);
                    }
                });

                string what = $"{drafts.Count} trục cos" + (hasLevels ? string.Empty : " (tầng mặc định ⚙ — cos riêng)");
                ed.WriteMessage($"\nTP-Arch: đã vẽ {what}. Bấm một nét để sửa tên / cos, ký hiệu hai đầu, khóa gióng.");
                Toasts.Success("Đã vẽ " + what);
            });
        }

        /// <summary>
        /// Mini panel trục cos gửi: tên / cos / Đồng bộ | Riêng (tầng); mẫu ký hiệu (chung mọi trục cos), ẩn / hiện tên, ký hiệu hai đầu (theo phía / Riêng), khóa gióng. Đồng bộ:
        /// sửa tầng trong Bảng cao độ (mọi nơi đổi); Riêng: chỉ nét này. Một bước UNDO.
        /// </summary>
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
                string? done = null;
                var redrawnDeploys = new List<string>();
                db.Run(tr =>
                {
                    if (!(LevelAxes.TryRead(tr, tr.GetObject(id, OpenMode.ForRead)) is LevelAxis axis))
                    {
                        return;
                    }

                    var context = new LevelAxisContext(settings, project, LevelAxes.ReadLook(tr, db));
                    if (axis.Synced && project.Levels.Find(l => l.Id == axis.LevelId) is null)
                    {
                        axis.LevelId = string.Empty; // tầng đã xóa → coi là cos riêng (như panel đang hiện)
                    }

                    LevelAxes.AdoptCopy(tr, db, context, id, axis); // bản COPY → trục riêng của nó TRƯỚC (không đụng ký hiệu / chữ của bản gốc)
                    LevelAxes.Convert(tr, db, context, id, axis); // trục bản cũ → ký hiệu dùng chung (giữ ký hiệu ở đầu cũ)
                    bool allMarks = false;
                    string? sharedTemplate = null; // mẫu vừa đổi → bộ triển khai + mặt cắt công trình theo (07/12, mục 31)
                    bool recreate = false; // người dùng vừa bấm bật ký hiệu → vẽ lại cả ký hiệu họ đã tự xóa
                    foreach (LevelAxisPatch patch in patches)
                    {
                        var line = (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true);
                        Segment2 segment = LevelAxes.LineOf(line);
                        BuildingLevel? level = axis.Synced ? project.Levels.Find(l => l.Id == axis.LevelId) : null;
                        if (patch.Own == true && axis.Synced)
                        {
                            axis.LevelId = string.Empty; // giữ cos / tên đang vẽ, thành số riêng
                            LevelAxes.RefreshMarks(tr, db, context, line, axis, keepUserErased: true);
                        }
                        else if (patch.Own == false && !axis.Synced)
                        {
                            if (!(LevelAxisRules.MatchLevel(axis, project.Levels) is BuildingLevel match))
                            {
                                error = "Chưa có tầng — mở Bảng cao độ trước";
                                continue;
                            }

                            axis.LevelId = match.Id;
                            LevelAxes.Shift(tr, db, context, id, axis, match.Elevation - axis.Cos, string.Equals(match.Name, axis.Name, StringComparison.Ordinal) ? null : match.Name);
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
                                LevelAxes.Shift(tr, db, context, id, axis, 0, patch.Name);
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
                                LevelAxes.Shift(tr, db, context, id, axis, cos - axis.Cos, null);
                            }
                        }
                        else if (patch.Template != null)
                        {
                            context.Look.Template = LevelMarkTemplates.Normalize(patch.Template); // chung mọi trục cos (mục 31)
                            context.LookChanged = true;
                            allMarks = true;
                            sharedTemplate = context.Look.Template;
                        }
                        else if (patch.NameHidden != null)
                        {
                            axis.NameHidden = patch.NameHidden.Value;
                            LevelAxes.RefreshMarks(tr, db, context, line, axis, keepUserErased: true);
                        }
                        else if (patch.MarkOwn != null)
                        {
                            LevelAxisMarks.SetOwn(axis, context.Look, segment, patch.MarkOwn.Value);
                            recreate = true;
                            LevelAxes.RefreshMarks(tr, db, context, line, axis);
                            done = patch.MarkOwn.Value ? "Ký hiệu riêng — chỉ trục này" : "Ký hiệu theo phía";
                        }
                        else if (patch.MarkShow != null)
                        {
                            recreate = true;
                            if (LevelAxisMarks.SetSide(axis, context.Look, segment, patch.MarkAtEnd, patch.MarkShow.Value))
                            {
                                context.LookChanged = true;
                                allMarks = true; // mọi trục cos cùng phía
                            }
                            else
                            {
                                LevelAxes.RefreshMarks(tr, db, context, line, axis);
                            }
                        }
                        else if (patch.Free != null)
                        {
                            bool end = patch.FreeAtEnd;
                            if (end)
                            {
                                axis.EndFree = patch.Free.Value;
                            }
                            else
                            {
                                axis.StartFree = patch.Free.Value;
                            }

                            if (!patch.Free.Value)
                            {
                                // Khóa lại → về hàng gần nhất của các đầu cùng phía đang khóa (như trục mặt bằng — GridEndAlignment.SetFree).
                                List<LevelAxisEnds> ends = LevelAxes.Ends(tr, LevelAxes.All(tr, db).Where(a => a.Id != id));
                                ends.Add(new LevelAxisEnds(axis.Id, segment, axis.StartFree, axis.EndFree));
                                if (LevelAxisAlignment.Realign(ends, axis.Id, end) is Vector2 point)
                                {
                                    Vector2 from = end ? segment.End : segment.Start;
                                    LevelAxes.SetEnd(line, end, point);
                                    LevelAxes.FollowEnd(tr, db, axis, end, from, point);
                                    axis.Store(LevelAxes.LineOf(line));
                                    done = "Đã khóa gióng — đầu trục về hàng";
                                }
                            }

                            LevelAxes.Write(tr, line, axis);
                            TPArch.Cad.AutoCAD.Interop.Fingerprints.Stamp(tr, line, axis.Id, TPArch.Core.Interop.BimKinds.LevelAxis);
                        }
                    }

                    if (allMarks)
                    {
                        foreach ((ObjectId otherId, LevelAxis other) in LevelAxes.All(tr, db))
                        {
                            if (otherId == id)
                            {
                                LevelAxes.RefreshMarks(tr, db, context, (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true), axis, keepUserErased: !recreate);
                            }
                            else if (other.Legacy)
                            {
                                LevelAxes.Convert(tr, db, context, otherId, other);
                            }
                            else
                            {
                                LevelAxes.RefreshMarks(tr, db, context, (Polyline)tr.GetObject(otherId, OpenMode.ForWrite, false, true), other, keepUserErased: !recreate);
                            }
                        }
                    }

                    if (context.LookChanged)
                    {
                        LevelAxes.WriteLook(tr, db, context.Look);
                    }

                    if (sharedTemplate != null)
                    {
                        redrawnDeploys.AddRange(LevelMarkSharing.ToDrawings(tr, db, settings, project, sharedTemplate)); // SAU khi ghi thiết lập chung: mặt cắt đọc mẫu từ đó
                    }
                });

                DeploySheetSync.Sync(db, redrawnDeploys); // chỉ bộ vừa vẽ lại (khung dời tay của bộ khác không bị kéo về)
                if (redrawnDeploys.Count > 0)
                {
                    ed.SetImpliedSelection(new[] { id }); // vẽ lại bộ triển khai làm mất vùng chọn → chọn lại trục đang sửa (như TPA_ROOM_DEPLOY_LEVEL)
                }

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
                else if (done != null)
                {
                    Toasts.Info(done, "levelaxis");
                }

                ShowLevelAxisPanel(doc, id);
            });
        }

        /// <summary>
        /// EditSync tự gửi sau grip / MOVE / STRETCH / COPY / ERASE nét trục cos (06/12): đầu thẳng hàng đang khóa chạy theo, ký hiệu theo đầu nét, bản chép thành trục riêng, xóa nét
        /// → xóa ký hiệu. Ctrl+Z một lần lùi cả thao tác (lệnh theo sau — AGENTS mục 20).
        /// </summary>
        [CommandMethod(ProjectCommandNames.LevelAxisSyncAuto, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void LevelAxisSyncAuto()
        {
            Database? current = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument?.Database;
            HashSet<long>? scope = current is null ? null : TPArch.Cad.AutoCAD.Interop.EditSync.TakeScope(current, ProjectCommandNames.LevelAxisSyncAuto);
            if (scope is null)
            {
                return;
            }

            Run("đồng bộ trục cos", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                ProjectModel project = service.GetCurrent();
                List<string> messages = db.Run(tr => LevelAxisSync.Sync(tr, db, new LevelAxisContext(settings, project, LevelAxes.ReadLook(tr, db)), scope));
                foreach (string message in messages)
                {
                    ed.WriteMessage($"\nTP-Arch: {message}.");
                }

                if (messages.Count > 0)
                {
                    Toasts.Info(string.Join(" · ", messages), "levelaxis");
                }

                LevelAxisPanelHost? panel = ProjectRuntime.LevelAxisPanel;
                if (panel != null && panel.IsEditing && ReferenceEquals(panel.Owner, doc) && db.TryGetObjectId(new Handle(panel.Anchor), out ObjectId id) && !id.IsErased)
                {
                    ShowLevelAxisPanel(doc, id); // vừa kéo đầu trục đang chọn → panel + nét gióng theo chỗ mới
                }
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

            LevelAxisInfo? info = doc.ReadOnly(tr => ReadLevelAxisInfo(tr, doc.Database, id, service.GetCurrent()));
            if (info != null)
            {
                panel.ShowEdit(doc, info, id.Handle.Value);
                Services.GridSelectionWatcher.ShowLevelGuides(info.Guides);
            }
        }

        /// <summary>Đọc trục cos đang chọn → thông tin mini panel (kèm nét gióng hai đầu). Chỉ đọc.</summary>
        internal static LevelAxisInfo? ReadLevelAxisInfo(Transaction tr, Database db, ObjectId id, ProjectModel project)
        {
            if (!(tr.GetObject(id, OpenMode.ForRead) is Polyline line) || (!LevelAxes.IsCarrier(line) && line.ExtensionDictionary.IsNull) // polyline thường: chỉ đọc XData, không mở dictionary (mục 33)
                || !(LevelAxes.TryRead(tr, line) is LevelAxis axis))
            {
                return null;
            }

            LevelAxisLook look = LevelAxes.ReadLook(tr, db);
            Segment2 segment = LevelAxes.LineOf(line);
            if (axis.Legacy && axis.Mark != 0)
            {
                look = look.Clone();
                LevelAxisMarks.AdoptLegacy(axis, look, segment); // bản cũ: panel hiện đúng ký hiệu đang ở đầu cuối (lần sửa đầu sẽ chuyển thật)
            }

            List<LevelAxisEnds> ends = LevelAxes.Ends(tr, LevelAxes.All(tr, db).Where(a => a.Id != id));
            ends.Add(new LevelAxisEnds(axis.Id, segment, axis.StartFree, axis.EndFree));
            LevelAxisInfo info = LevelAxisInfoOf(axis, project, look, segment);
            info.Guides = LevelAxisAlignment.Guides(ends, axis.Id);
            return info;
        }

        internal static LevelAxisInfo LevelAxisInfoOf(LevelAxis axis, ProjectModel project, LevelAxisLook look, Segment2 line)
        {
            BuildingLevel? level = axis.Synced ? project.Levels.Find(l => l.Id == axis.LevelId) : null;
            return new LevelAxisInfo
            {
                Name = level?.Name ?? axis.Name,
                Cos = LevelAxisRules.CosText(axis, project.Levels),
                Synced = level != null,
                LevelName = level?.Name ?? string.Empty,
                Template = look.Template,
                NameHidden = axis.NameHidden,
                Marks = LevelAxisMarks.State(axis, look, line),
                StartFree = axis.StartFree,
                EndFree = axis.EndFree,
            };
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
