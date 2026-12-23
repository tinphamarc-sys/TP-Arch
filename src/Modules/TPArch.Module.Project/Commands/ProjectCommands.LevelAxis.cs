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
using TPArch.Module.Project.Views;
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

        /// <summary>
        /// Vẽ cao độ (13/12 — như Vẽ lưới): bảng gọn (Mẫu · Cao tầng · Cos đầu · Tên đầu) → bấm ±0.000 → đầu phải. Nhập số / mẫu ★ = bộ trục cos RIÊNG (không đổi Bảng cao độ);
        /// mẫu "Bảng cao độ" = mỗi tầng một trục Đồng bộ như nút Trục cos trước đây (phím T chọn tầng).
        /// </summary>
        [CommandMethod(ProjectCommandNames.LevelAxis)]
        public void LevelAxis()
        {
            Run("vẽ cao độ", (doc, ed, service) =>
            {
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                bool hasLevels = project.Levels.Count > 0;
                List<BuildingLevel> table = ProjectRules.Sorted(ProjectRules.EffectiveLevels(project.Levels, settings.Levels));
                var viewModel = new LevelQuickViewModel(table, hasLevels);
                var dialog = new LevelQuickDialog(viewModel);
                if (Autodesk.AutoCAD.ApplicationServices.Application.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                DrawLevelSet(doc, ed, settings, project, dialog.Result, viewModel.IsSynced, viewModel.SavedLabel);
            });
        }

        /// <summary>Thẻ cao độ đã lưu ★ trên tab → bấm ±0.000 → đầu phải → bộ trục cos Riêng theo mẫu (gõ lệnh trần → hỏi tên mẫu).</summary>
        [CommandMethod(ProjectCommandNames.LevelPlace)]
        public void LevelPlace()
        {
            Run("đặt cao độ đã lưu", (doc, ed, service) =>
            {
                PersonalLevelLibrary library = FileLevelTemplateStore.Default.Load();
                string? name = PendingLevelTemplate;
                PendingLevelTemplate = null;
                if (string.IsNullOrWhiteSpace(name))
                {
                    if (library.Templates.Count == 0)
                    {
                        ed.WriteMessage("\nTP-Arch: chưa có cao độ đã lưu — bấm một trục cos, ★ Lưu trên mini panel.");
                        return;
                    }

                    var ask = new PromptStringOptions($"\nTên cao độ đã lưu <{library.Templates[0].Name}>: ") { AllowSpaces = true };
                    PromptResult typed = ed.GetString(ask);
                    if (typed.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    name = string.IsNullOrWhiteSpace(typed.StringResult) ? library.Templates[0].Name : typed.StringResult.Trim();
                }

                if (!(library.Find(name!) is PersonalLevelTemplate template))
                {
                    ed.WriteMessage($"\nTP-Arch: không có cao độ đã lưu tên \"{name}\".");
                    return;
                }

                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                List<BuildingLevel> levels = template.Levels.Select(l => new BuildingLevel { Id = string.Empty, Name = l.Name, Elevation = l.Elevation }).ToList();
                DrawLevelSet(doc, ed, settings, service.GetCurrent(), levels, synced: false, PersonalLevelLibrary.Marker + template.Name);
            });
        }

        /// <summary>Mẫu ★ thẻ trên tab vừa bấm — lệnh <see cref="LevelPlace"/> lấy một lần.</summary>
        internal static string? PendingLevelTemplate { get; set; }

        /// <summary>
        /// Bấm ±0.000 (đầu trái) → đầu phải → mỗi tầng một trục cos. <paramref name="synced"/>: tầng của Bảng cao độ (Đồng bộ, phím T chọn tầng); ngược lại bộ Riêng (mã tầng rỗng).
        /// Tỷ lệ ký hiệu = tỷ lệ chọn lần trước trên máy (<see cref="LevelAxisQuickViewModel.ScaleKey"/>), chưa chọn = 1/100.
        /// </summary>
        private static void DrawLevelSet(Document doc, Editor ed, ProjectSettings settings, ProjectModel project, List<BuildingLevel> levels, bool synced, string? label)
        {
            List<BuildingLevel> all = ProjectRules.Sorted(levels);
            List<BuildingLevel> chosen = all;
            Point3d first;
            while (true)
            {
                string which = chosen.Count == all.Count ? "mọi tầng" : $"{chosen.Count} tầng";
                var options = new PromptPointOptions($"\nĐiểm cos ±0.000 — đầu trái ({which})") { AllowNone = false, AppendKeywordsToMessage = true };
                if (synced)
                {
                    options.Keywords.AddKey("Levels", "T", "Chọn tầng");
                }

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
            double scale = TPArch.Core.Grids.GridScales.ForNew(0, ToolState.GetNumber(LevelAxisQuickViewModel.ScaleKey, 0));
            List<LevelAxisDraft> drafts = LevelAxisRules.Layout(chosen, new Vector2(first.X, first.Y), end.Value.X, textHeight);
            foreach (LevelAxisDraft draft in drafts)
            {
                draft.Axis.Angle = angle;
                draft.Axis.Scale = scale;
                if (!synced)
                {
                    draft.Axis.LevelId = string.Empty; // bộ Riêng (Nhập số / ★) hoặc tầng mặc định ⚙ chưa có trong dữ liệu (vẽ trước, định nghĩa sau — ADR-0025)
                    draft.Axis.AutoName = true; // bộ mới tự đánh tên (14/12 — người dùng chốt "luôn bật sẵn")
                }

                draft.Line = new Segment2(ToWorld(draft.Line.Start, first.Z, ucs), ToWorld(draft.Line.End, first.Z, ucs));
            }

            ProjectRuntime.GroupEdit?.OpenWorkingLevel(); // block tầng đang vẽ đã đóng → tự mở (như Vẽ lưới) — chỉ khi đã bấm đủ điểm
            CreateLevelAxes(doc.Database, settings, project, drafts);
            string what = $"{drafts.Count} trục cos" + (synced ? " theo Bảng cao độ" : " riêng") + (label is null ? string.Empty : $" ({label})");
            ed.WriteMessage($"\nTP-Arch: đã vẽ {what}. Bấm một nét để sửa tên / cos, tỷ lệ, ★ Lưu.");
            Toasts.Success("Đã vẽ " + what);
        }

        /// <summary>Ghi các trục cos (một giao dịch, một bước UNDO) + sổ trục cos; mẫu ký hiệu lấy theo bộ triển khai nếu bản vẽ chưa lưu (07/12). Trả mã các nét.</summary>
        private static List<ObjectId> CreateLevelAxes(Database db, ProjectSettings settings, ProjectModel project, IReadOnlyList<LevelAxisDraft> drafts)
        {
            return db.Run(tr =>
            {
                var context = new LevelAxisContext(settings, project, LevelMarkSharing.LookForNewAxes(tr, db, out bool seeded));
                List<ObjectId> ids = drafts.Select(d => LevelAxes.Create(tr, db, context, d)).ToList();
                LevelAxes.Register(tr, db, ids);
                LevelAutoNaming.RenumberAll(tr, db, context); // bộ Tự đánh tên: trục mới nhập bộ → tên nhảy lại (14/12)
                if (seeded || context.LookChanged)
                {
                    LevelAxes.WriteLook(tr, db, context.Look);
                }

                return ids;
            });
        }

        /// <summary>
        /// Mini panel trục cos gửi: tên / cos / mẫu ký hiệu — chỉ nét này (đang theo tầng thì tách ra cos riêng — 23/12, bỏ nút gạt); ẩn / hiện tên, ký hiệu hai đầu (theo phía /
        /// Riêng), khóa gióng; ↺ theo lại Bảng cao độ. Nút "Áp cho …": tên / cos → ghi vào TẦNG trong Bảng cao độ (mọi nơi đổi), mẫu → mọi ký hiệu cos. Một bước UNDO.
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
                    string? sharedTemplate = null; // lan mẫu → bộ triển khai + mặt cắt công trình theo (07/12, mục 31)
                    bool sectionsToo = false;
                    BuildingLevel? followed = null; // tầng nét này theo trước khi sửa tên / cos → nút "Áp cho cả tầng …"
                    bool recreate = false; // người dùng vừa bấm bật ký hiệu → vẽ lại cả ký hiệu họ đã tự xóa
                    bool renumber = false; // bộ Tự đánh tên: vừa bật / đổi tên / đổi cos trục Riêng → tên cả bộ nhảy lại (14/12)
                    string? typedName = null;
                    foreach (LevelAxisPatch patch in patches)
                    {
                        var line = (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true);
                        Segment2 segment = LevelAxes.LineOf(line);
                        BuildingLevel? level = axis.Synced ? project.Levels.Find(l => l.Id == axis.LevelId) : null;
                        if (patch.Spread && patch.ChangesLevel)
                        {
                            // Lan tên / cos → tầng của Bảng cao độ; nét này theo lại tầng đó. Trùng tên / cos tầng khác → báo, giữ nguyên.
                            BuildingLevel? target = project.Levels.Find(l => l.Id == patch.LevelId);
                            if (target is null)
                            {
                                error = "Tầng này không còn trong Bảng cao độ";
                                continue;
                            }

                            (string oldName, double oldElevation) = (target.Name, target.Elevation);
                            target.Name = patch.Name ?? target.Name;
                            target.Elevation = patch.Cos != null || patch.CosValue != null ? axis.Cos : target.Elevation; // cos nét đang vẽ = số vừa sửa
                            if (ProjectRules.Validate(project).FirstOrDefault() is string problem)
                            {
                                (target.Name, target.Elevation) = (oldName, oldElevation);
                                error = problem;
                                continue;
                            }

                            axis.LevelId = target.Id;
                            LevelAxes.Shift(tr, db, context, id, axis, target.Elevation - axis.Cos, target.Name);
                            levelsChanged = true;
                            done = $"Đã đổi tầng \"{target.Name}\" ở mọi nơi";
                        }
                        else if (patch.FollowTable)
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
                            Detach(level, patch);
                            LevelAxes.Shift(tr, db, context, id, axis, 0, patch.Name);
                            renumber |= axis.AutoName;
                            typedName = patch.Name;
                        }
                        else if (patch.Cos != null || patch.CosValue != null)
                        {
                            double cos = patch.CosValue ?? 0;
                            if (patch.CosValue is null && !ProjectRules.TryParseCos(patch.Cos, out cos))
                            {
                                error = $"\"{patch.Cos}\" không phải cos (vd. +3.600)";
                                continue;
                            }

                            Detach(level, patch);
                            LevelAxes.Shift(tr, db, context, id, axis, cos - axis.Cos, null);
                            renumber |= axis.AutoName;
                        }
                        else if (patch.AutoName is bool auto)
                        {
                            // Ô "Tự đánh" (14/12): cả bộ (các trục Riêng) cùng bật / tắt; bật → đánh lại tên ngay.
                            foreach ((ObjectId memberId, LevelAxis member) in LevelAxes.SetOf(tr, db, id, axis, settings.DrawingScale).Where(m => !m.Axis.Synced))
                            {
                                if (member.AutoName == auto)
                                {
                                    continue;
                                }

                                member.AutoName = auto;
                                var memberLine = (Polyline)tr.GetObject(memberId, OpenMode.ForWrite, false, true);
                                LevelAxes.Write(tr, memberLine, member);
                                TPArch.Cad.AutoCAD.Interop.Fingerprints.Stamp(tr, memberLine, member.Id, TPArch.Core.Interop.BimKinds.LevelAxis);
                            }

                            renumber |= auto;
                            done = auto ? "Tự đánh tên — cả bộ trục cos" : "Tắt tự đánh tên";
                        }
                        else if (patch.Scale is double scale)
                        {
                            // Tỷ lệ (13/12, như lưới): cả BỘ trục cos chứa nét này (cùng ±0.000, cùng cột) — ký hiệu đổi cỡ, nét không dời.
                            int count = 0;
                            foreach ((ObjectId memberId, LevelAxis member) in SetOf(tr, db, id, axis, settings.DrawingScale))
                            {
                                LevelAxis target = memberId == id ? axis : member;
                                if (memberId != id && target.Legacy)
                                {
                                    LevelAxes.Convert(tr, db, context, memberId, target);
                                }

                                target.Scale = scale;
                                var memberLine = (Polyline)tr.GetObject(memberId, OpenMode.ForWrite, false, true);
                                LevelAxes.RefreshMarks(tr, db, context, memberLine, target, keepUserErased: true);
                                LevelAxes.ApplyLinetypeScale(tr, db, memberLine, target, settings); // nét gạch chấm theo tỷ lệ mới, như lưới trục (14/12)
                                count++;
                            }

                            done = $"Tỷ lệ {TPArch.Core.Grids.GridScales.Text(scale)} — {count} trục cos";
                        }
                        else if (patch.Template != null)
                        {
                            string template = LevelMarkTemplates.Normalize(patch.Template);
                            string shared = LevelMarkTemplates.Normalize(context.Look.Template);
                            if (patch.Spread)
                            {
                                context.Look.Template = template;
                                context.LookChanged |= shared != template;
                                sectionsToo |= shared != template;
                                LevelMarkSharing.SpreadAxes(tr, db, context, shared, id, axis);
                                sharedTemplate = template;
                                done = "Đã đổi mẫu mọi ký hiệu cos";
                            }
                            else
                            {
                                axis.Template = template == shared ? null : template; // chỉ trục này
                                LevelAxes.RefreshMarks(tr, db, context, line, axis, keepUserErased: true);
                            }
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

                    void Detach(BuildingLevel? from, LevelAxisPatch patch)
                    {
                        if (from is null)
                        {
                            return;
                        }

                        followed = from;
                        axis.LevelId = string.Empty; // chỉ nét này đổi: tách khỏi tầng, giữ cos / tên đang vẽ
                        axis.Name = from.Name;
                        axis.AutoName = false; // tên người dùng / tên tầng, không tự đánh lại
                    }

                    if (renumber && !axis.Synced)
                    {
                        int renamed = LevelAutoNaming.Renumber(tr, db, context, LevelAxes.SetOf(tr, db, id, axis, settings.DrawingScale));
                        if (typedName != null && !string.Equals(axis.Name, typedName, StringComparison.Ordinal))
                        {
                            error = "Đang tự đánh tên theo cos — bỏ ô Tự đánh để đặt tên riêng";
                        }
                        else if (renamed > 0 && done is null)
                        {
                            done = $"Đánh lại tên {renamed} trục cos";
                        }
                    }

                    OfferAxisSpread(tr, db, doc, panel, settings, project, context, id, axis, followed, patches);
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
                        redrawnDeploys.AddRange(LevelMarkSharing.ToDrawings(tr, db, settings, project, sharedTemplate, sectionsToo)); // SAU khi ghi thiết lập chung: mặt cắt đọc mẫu từ đó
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
        /// Vừa sửa một trục cos → mời lan: tên / cos của nét đang theo tầng → "Áp cho cả tầng …" (ghi Bảng cao độ); mẫu → mọi ký hiệu cos khác mẫu (trục cos, triển khai phòng, mặt cắt
        /// công trình). Không còn ký hiệu nào khác → mẫu này thành mẫu chung (trục vẽ sau theo). Việc khác không đụng lời mời đang có.
        /// </summary>
        private static void OfferAxisSpread(Transaction tr, Database db, Document doc, LevelAxisPanelHost panel, ProjectSettings settings, ProjectModel project, LevelAxisContext context,
            ObjectId id, LevelAxis axis, BuildingLevel? followed, List<LevelAxisPatch> patches)
        {
            LevelAxisPatch last = patches[patches.Count - 1];
            if (last.Spread || last.FollowTable)
            {
                panel.Spread.Clear();
                return;
            }

            if (last.ChangesLevel)
            {
                List<LevelAxisPatch> edits = patches.Where(p => p.ChangesLevel && !p.Spread).ToList();
                if (followed != null)
                {
                    edits[0].LevelId = followed.Id;
                }

                string levelId = LevelAxisPatch.Merge(panel.Spread.Remember(doc, panel.MarkKey, "level", edits)).LevelId;
                if (axis.Synced || !(project.Levels.Find(l => l.Id == levelId) is BuildingLevel level))
                {
                    panel.Spread.Clear(); // cos riêng từ đầu: không có tầng nào để ghi
                    return;
                }

                List<long> same = LevelAxes.All(tr, db).Where(a => a.Id != id && a.Axis.LevelId == levelId).Select(a => a.Id.Handle.Value).ToList();
                panel.Spread.Offer($"Áp cho cả tầng \"{level.Name}\"", same, "Ghi vào Bảng cao độ — mọi nơi cùng đổi");
                return;
            }

            if (last.Template is null)
            {
                return;
            }

            panel.Spread.Remember(doc, panel.MarkKey, "template", patches.Where(p => p.Template != null && !p.Spread));
            string template = LevelMarkTemplates.Normalize(last.Template);
            List<long> others = LevelAxes.All(tr, db).Where(a => a.Id != id && a.Axis.TemplateOr(context.Look) != template).Select(a => a.Id.Handle.Value).ToList();
            var edit = new LevelMarkEdit { Kind = LevelMarkRules.Floor, Template = template };
            ViewSet set = ViewReader.All(tr, db);
            foreach ((ObjectId _, RoomDeploy deploy) in set.RoomDeploys)
            {
                others.AddRange(MarksChangedBy(tr, db, deploy, _ => null, new[] { edit }).Select(m => m.Id.Handle.Value));
            }

            bool sections = set.Sections.Count > 0 && LevelMarkTemplates.Normalize(context.Look.Template) != template;
            if (others.Count > 0 || sections)
            {
                panel.Spread.Offer(others.Count > 0 ? $"Áp cho {others.Count} ký hiệu cos khác" : "Áp cho mặt cắt công trình", others, sections ? "Cả mặt cắt, mặt đứng công trình" : null);
                return;
            }

            panel.Spread.Clear();
            if (axis.Template != null)
            {
                axis.Template = null;
                context.Look.Template = template;
                context.LookChanged = true;
                LevelAxes.RefreshMarks(tr, db, context, (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true), axis, keepUserErased: true);
            }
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
            ends.Add(LevelAxes.EndsOf(tr, line, axis)); // kèm phần ký hiệu thò ra: nét gióng ở mép ngoài ký hiệu (14/12)
            LevelAxisInfo info = LevelAxisInfoOf(axis, project, look, segment);
            info.Guides = LevelAxisAlignment.Guides(ends, axis.Id);
            info.Dims = LevelAxisDims.For(ends, axis.Id, LevelAxes.UpOf(line, axis)); // dim ảo tới trục cos dưới / trên (14/12)
            return info;
        }

        internal static LevelAxisInfo LevelAxisInfoOf(LevelAxis axis, ProjectModel project, LevelAxisLook look, Segment2 line)
        {
            BuildingLevel? level = axis.Synced ? project.Levels.Find(l => l.Id == axis.LevelId) : null;
            return new LevelAxisInfo
            {
                Name = level?.Name ?? axis.Name,
                Cos = LevelAxisRules.CosText(axis, project.Levels),
                CosValue = level?.Elevation ?? axis.Cos,
                Synced = level != null,
                LevelName = level?.Name ?? string.Empty,
                Template = axis.TemplateOr(look),
                NameHidden = axis.NameHidden,
                AutoName = axis.AutoName,
                Marks = LevelAxisMarks.State(axis, look, line),
                StartFree = axis.StartFree,
                EndFree = axis.EndFree,
                Scale = axis.ScaleOr(ProjectRuntime.Settings?.GetCurrent()?.DrawingScale ?? 0),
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
