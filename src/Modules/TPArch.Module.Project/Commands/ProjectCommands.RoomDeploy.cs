using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;
using TPArch.Core.Walls;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.State;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// TPA_ROOM_DEPLOY — Triển khai phòng (TK2–TK5, ADR-0015; workflow v2 08/11, spec docs/specs/project/room-deploy.md): bấm vào trong phòng → phòng có sẵn ở đó, hoặc
    /// phòng mới theo vùng kín của mặt tường (dò như Đặt phòng, tên theo mẫu) → bộ theo mẫu đang chọn trên tab, KHÔNG mở bảng → bấm chỗ đặt. Từ khóa B = bật / tắt mở
    /// bảng giữa màn hình (có xem trước; nhớ trên máy), C = chọn tag phòng / polyline kín / khung triển khai có sẵn như trước (luôn mở bảng). Ghi phòng / cửa / tường
    /// qua dịch vụ của module Nội thất / Tường → khung <c>TPA_TK_PHONG_…</c> (+ khung bản vẽ). Cả lệnh = một bước UNDO. Sửa mô hình rồi ⟳ là bộ vẽ lại.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        private const string DeployGroup = "Triển khai phòng";
        private const string DeployKeywordSelect = "Select";


        [CommandMethod(ProjectCommandNames.RoomDeploy, CommandFlags.Redraw)] // Redraw: giữ ký hiệu hướng nhìn của bộ vừa tạo được chọn → mini panel hiện ngay (V6-8)
        public void RoomDeployCommand()
        {
            Run("triển khai phòng", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                RoomDeployPresetSet presets = FileRoomDeployPresetStore.Default.Load();
                RoomDeployPreset? active = RoomDeployPresetRules.Find(presets, presets.DefaultName);
                var warnings = new List<string>();
                DeployTarget? target = null;
                while (target is null)
                {
                    string mode = active != null ? $"mẫu \"{active.Name}\"" : "thiết lập lần trước";
                    var ask = new PromptPointOptions($"\nBấm vào trong phòng ({mode})") { AllowNone = true, AppendKeywordsToMessage = true };
                    ask.Keywords.AddKey(DeployKeywordSelect, "C", "Chọn");
                    ask.Keywords.Add(DeployKeywordPartner, "N", "N", false, true); // ẩn (V6-8): chỉ lại layer đối tác
                    ask.Keywords.Add(DeployKeywordOpening, "T", "T", false, true); // ẩn: thêm ô cửa nền đối tác trước khi bấm phòng (sau đó: icon trên mini panel hướng nhìn)
                    PromptPointResult picked = ed.GetPoint(ask);
                    if (picked.Status == PromptStatus.Keyword && picked.StringResult == DeployKeywordPartner)
                    {
                        PartnerBaseSettings partner = db.Run(tr => PartnerBaseStore.Read(tr, db)); // chỉ lại layer tường / cột / cửa của đối tác
                        if (!AskPartnerLayers(ed, db, partner))
                        {
                            return;
                        }

                        continue;
                    }

                    if (picked.Status == PromptStatus.Keyword && picked.StringResult == DeployKeywordOpening)
                    {
                        // Nền đối tác: ô cửa không có block (phòng hở) → bấm 2 mép, rồi bấm lại vào phòng (đợt 2b).
                        PartnerBaseSettings partner = db.Run(tr => PartnerBaseStore.Read(tr, db));
                        if (!partner.HasLayers && !AskPartnerLayers(ed, db, partner))
                        {
                            return;
                        }

                        if (!(AskManualOpening(ed, partner) is PartnerManualOpening added))
                        {
                            return; // Esc / bấm sai chỗ (đã báo)
                        }

                        int redrawn = SavePartnerAndRedraw(db, service, partner, out List<string> openingWarnings);
                        ReportPartner(ed, $"Đã thêm {added.Code} — bấm vào phòng", redrawn, openingWarnings);
                        continue;
                    }

                    if (picked.Status == PromptStatus.Keyword)
                    {
                        target = PickTarget(ed, db, project, settings, warnings);
                        if (target is null && warnings.Count == 0)
                        {
                            return; // Esc
                        }

                        if (target is null)
                        {
                            PrintWarnings(ed, warnings); // chọn nhầm đối tượng → hỏi lại
                            warnings.Clear();
                            continue;
                        }

                        if (!target.Frame.IsNull)
                        {
                            OpenDeploySettings(doc, ed, db, project, settings, target, warnings); // bộ có sẵn → panel Thiết lập bộ (thay bảng — V6-8)
                            return;
                        }

                        break;
                    }

                    if (picked.Status != PromptStatus.OK)
                    {
                        return; // Esc / Enter / Space
                    }

                    Point3d wcs = picked.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    target = FromPoint(db, project, settings, new Vector2(wcs.X, wcs.Y), active, warnings);
                    if (target is null && PartnerApplies(db, project, settings))
                    {
                        warnings.Clear(); // file đối tác (27/11): dò trên nét đối tác thay cho tường tool
                        target = FromPartner(ed, db, service, project, settings, new Vector2(wcs.X, wcs.Y), presets, active, warnings);
                        if (target is null && warnings.Count == 0)
                        {
                            return; // Esc
                        }
                    }

                    if (target is null)
                    {
                        PrintWarnings(ed, warnings); // bấm lại chỗ khác, hoặc C
                        warnings.Clear();
                    }
                }

                if (!target.Deploy.PartnerBase && !target.IsDraft && target.Frame.IsNull && IsPartnerRoom(db, project, settings, target.Room))
                {
                    target.Deploy.PartnerBase = true; // phòng đã khai báo trên nền đối tác, triển khai thêm bộ mới
                }

                // Không bảng (V6-8): mẫu đang chọn áp lúc tạo; phòng có sẵn chỉ nhận phần thiết lập bộ (không ghi đè im lặng cao trần / cấu tạo). Sửa sau = Thiết lập bộ.
                RoomDeployDialogViewModel? model = DeployModel(db, project, settings, target, presetToRoom: target.IsDraft, warnings, out RoomDeploySource? source);
                if (model is null || source is null)
                {
                    ed.WriteMessage("\nTP-Arch: chưa đọc được phòng để triển khai.");
                    return;
                }

                // Người dùng 04/12 (thay PR #70): bộ MỚI mặc định KHÔNG có mặt bằng lát sàn — muốn có thì tick ở Thiết lập bộ › Mặt bằng thêm.
                model.UncheckTemplates(source.TemplateList.Where(t => t.Overlay == ViewOverlays.Floor).Select(t => t.Id));
                RoomDeployDialogResult? result = model.TryBuild();
                if (result is null)
                {
                    ed.WriteMessage($"\nTP-Arch: chưa triển khai được — {model.Error}");
                    TPArch.UI.Feedback.Toasts.Error("Chưa triển khai được phòng");
                    return;
                }

                warnings.AddRange(result.Drawing?.Warnings ?? Enumerable.Empty<string>());
                IWallBuilder? walls = ProjectRuntime.Host?.GetService<IWallBuilder>();
                RoomDeploy deploy = result.Deploy;

                // 1. Ghi mô hình: tường bao → phòng → cửa (dịch vụ module khác, mỗi việc một transaction, cùng lệnh).
                if (!WriteModel(ed, target, result, walls, warnings))
                {
                    PrintWarnings(ed, warnings);
                    return;
                }

                deploy.RoomId = result.Room.Id;
                EnsureDeployBeams(deploy, result, source, warnings);
                ObjectId created = CreateDeploy(ed, db, project, settings, deploy, result, warnings);
                SelectElevSymbol(ed, db, project, settings, created, deploy);
            });
        }

        /// <summary>
        /// Panel Thiết lập bộ đang mở: bộ nào + các ô LẦN ÁP TRƯỚC. Bản vẽ đổi sau mỗi lần áp (nét mới, khung, chỗ hình) nên lần sau chỉ lấy ô vừa đổi, đặt lên bộ đang có trong bản vẽ
        /// (<see cref="DeployPanelEdits"/>) — không ghi lại bản sao lúc mở panel.
        /// </summary>
        private sealed class SettingsSession
        {
            public SettingsSession(Autodesk.AutoCAD.ApplicationServices.Document doc, DeployTarget target, RoomDeployDialogViewModel model)
            {
                Doc = doc;
                Frame = target.Frame;
                Model = model;
                Applied = model.CurrentDeploy();
                AppliedRoom = model.ConstructionFilled ? target.Room.Clone() : model.CurrentRoom(); // cấu tạo điền từ ⚙ Tiêu chuẩn = ô chưa ghi vào phòng → ghi ở lần áp đầu
            }

            public Autodesk.AutoCAD.ApplicationServices.Document Doc { get; }

            public ObjectId Frame { get; }

            public RoomDeployDialogViewModel Model { get; }

            public RoomDeploy Applied { get; set; }

            public Room AppliedRoom { get; set; }
        }

        private static SettingsSession? _settingsSession;

        /// <summary>
        /// TPA_ROOM_DEPLOY_SETTINGS (V6-8): panel "Thiết lập bộ" của MỘT bộ — gửi từ nút trên mini panel ký hiệu hướng nhìn (khung bộ đã biết), gõ tay thì chọn khung / ký hiệu.
        /// Đọc mô hình như bảng cũ, panel không gọi AutoCAD; đổi ô → TPA_ROOM_DEPLOY_APPLY.
        /// </summary>
        [CommandMethod(ProjectCommandNames.RoomDeploySettings, CommandFlags.NoHistory)] // đọc mô hình có thể nạp block ký hiệu (ViewUpdater.Prepare) → giữ bước UNDO
        public void RoomDeploySettingsCommand()
        {
            Run("thiết lập bộ triển khai", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var warnings = new List<string>();
                long handle = ProjectRuntime.MarkupPanel?.TakeSettingsTarget() ?? 0;
                DeployTarget? target = null;
                if (handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId frame) && !frame.IsErased)
                {
                    target = db.Run(tr => ReadTarget(tr, db, frame, project, settings, warnings));
                }
                else
                {
                    target = PickTarget(ed, db, project, settings, warnings);
                }

                if (target is null || target.Frame.IsNull)
                {
                    if (target != null)
                    {
                        warnings.Add("Chọn khung triển khai (hoặc bấm ký hiệu hướng nhìn → Thiết lập bộ).");
                    }

                    PrintWarnings(ed, warnings);
                    return;
                }

                OpenDeploySettings(doc, ed, db, project, settings, target, warnings);
            });
        }

        /// <summary>TPA_ROOM_DEPLOY_APPLY (V6-8): áp thay đổi của panel Thiết lập bộ lên bộ đang mở — như bấm Cập nhật ở bảng cũ. Một bước UNDO.</summary>
        [CommandMethod(ProjectCommandNames.RoomDeployApply, CommandFlags.NoHistory)]
        public void RoomDeployApplyCommand()
        {
            Run("áp thiết lập bộ triển khai", (doc, ed, service) =>
            {
                DeploySettingsPanelHost? panel = ProjectRuntime.SettingsPanel;
                panel?.Applied(); // trước mọi return: lần đổi ô sau vẫn gửi lệnh
                RoomDeployDialogViewModel? model = panel?.Model;
                if (panel is null || model is null || !ReferenceEquals(panel.Owner, doc) || !(_settingsSession is { } session) || !ReferenceEquals(session.Doc, doc)
                    || !ReferenceEquals(session.Model, model))
                {
                    panel?.Hide(); // panel của bản vẽ khác / phiên cũ: đóng, bấm lại ký hiệu để mở
                    _settingsSession = null;
                    return;
                }

                RoomDeployDialogResult? result;
                model.Live = false; // TryBuild dựng lại — không tự gửi lệnh lần nữa
                try
                {
                    result = model.TryBuild();
                }
                finally
                {
                    model.Live = true;
                }

                if (result is null)
                {
                    TPArch.UI.Feedback.Toasts.Warning(model.Error.Length > 0 ? model.Error : "Chưa áp được", "deploy.settings");
                    return;
                }

                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var warnings = new List<string>();
                DeployTarget? target = session.Frame.IsErased ? null : db.Run(tr => ReadTarget(tr, db, session.Frame, project, settings, warnings));
                if (target is null || target.Frame.IsNull)
                {
                    panel.Hide(); // bộ (hoặc phòng của nó) đã xóa khi panel còn mở
                    _settingsSession = null;
                    TPArch.UI.Feedback.Toasts.Warning("Bộ triển khai này không còn trong bản vẽ", "deploy.settings");
                    PrintWarnings(ed, warnings);
                    return;
                }

                // Chỉ ô vừa đổi → bộ + phòng ĐANG CÓ trong bản vẽ (24/12: ghi bản sao lúc mở panel thì từ lần đổi thứ hai mất dim, mất khung, ghi đè sửa ở chỗ khác).
                RoomDeploy shown = result.Deploy;
                Room shownRoom = result.Room;
                bool changed = DeployPanelEdits.MergeDeploy(target.Deploy, session.Applied, shown);
                result.RoomChanged = DeployPanelEdits.MergeRoom(target.Room, session.AppliedRoom, shownRoom);
                result.Deploy = target.Deploy;
                result.Room = target.Room;
                if (!changed && !result.RoomChanged && result.ChangedOpenings.Count == 0 && !result.BuildWalls && !result.DiscardEdits)
                {
                    return; // gõ lại đúng số cũ → không vẽ lại
                }

                if (!WriteModel(ed, target, result, ProjectRuntime.Host?.GetService<IWallBuilder>(), warnings))
                {
                    PrintWarnings(ed, warnings);
                    return;
                }

                session.AppliedRoom = shownRoom;
                model.MarkApplied();
                RoomDeploy deploy = target.Deploy;
                Remember(result);
                bool done = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    bool ok = renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(target.Frame, OpenMode.ForWrite), deploy, result.DiscardEdits);
                    warnings.AddRange(renderer.Warnings);
                    SectionMatchNotice.Show(renderer.SectionMismatches, warnings);
                    return ok;
                });
                if (done)
                {
                    session.Applied = shown;
                    DeploySheetSync.Sync(db, new[] { deploy.Id }); // tỷ lệ / khổ đổi → khung tên đi theo (B6b)
                    TPArch.UI.Feedback.Toasts.Success("Đã cập nhật bộ triển khai", "deploy.settings");
                }
                else
                {
                    TPArch.UI.Feedback.Toasts.Warning("Chưa cập nhật được bộ triển khai", "deploy.settings");
                }

                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>Đọc mô hình của bộ có sẵn → panel Thiết lập bộ (V6-8).</summary>
        private static void OpenDeploySettings(Autodesk.AutoCAD.ApplicationServices.Document doc, Editor ed, Database db, ProjectModel project, ProjectSettings settings,
            DeployTarget target, List<string> warnings)
        {
            RoomDeployDialogViewModel? model = DeployModel(db, project, settings, target, presetToRoom: true, warnings, out RoomDeploySource? source);
            if (model is null || source is null || ProjectRuntime.SettingsPanel is null)
            {
                ed.WriteMessage("\nTP-Arch: chưa đọc được phòng của bộ này.");
                PrintWarnings(ed, warnings);
                return;
            }

            _settingsSession = new SettingsSession(doc, target, model);
            ProjectRuntime.SettingsPanel.Show(doc, model, target.Frame.Handle.Value, RoomDeployRules.RoomTitle(target.Room, target.Deploy));
            PrintWarnings(ed, warnings);
        }

        /// <summary>
        /// Đọc mô hình một lần (bảng / panel không gọi AutoCAD) → ViewModel thiết lập bộ (cùng logic bảng cũ). null = không đọc được phòng.
        /// <paramref name="presetToRoom"/>: mẫu áp cả phần phòng (cao trần, cấu tạo) — chỉ phòng mới / người dùng tự chọn mẫu trên panel.
        /// </summary>
        private static RoomDeployDialogViewModel? DeployModel(Database db, ProjectModel project, ProjectSettings settings, DeployTarget target, bool presetToRoom,
            List<string> warnings, out RoomDeploySource? source)
        {
            ViewUpdater.Prepare(db, project, warnings);
            (RoomDeploySource? read, bool needsWalls) = db.Run(tr =>
            {
                var renderer = new ViewRenderer(tr, db, settings, project);
                RoomDeploySource? s = renderer.ReadDeploySource(target.Deploy, target.Room);
                if (s != null && renderer.PlannedElev(target.Deploy, s) is Vector2 elev)
                {
                    s.Input.CutPoint = s.ToModel(elev); // cắt đúng chỗ ký hiệu hướng nhìn sẽ đặt (27/11)
                }

                // Nền đối tác / mặt bằng xref: không dựng tường tool đè lên nền (03/12 — file tổng KIMTON_T3 tự vẽ tường thay mặt bằng xref).
                bool walls = target.IsDraft && !target.Deploy.PartnerBase && !renderer.HasWallsAround(target.Room) && !renderer.OnXref(target.Room);
                return (s, walls);
            });
            source = read;
            if (read is null)
            {
                return null;
            }

            IWallBuilder? wallBuilder = ProjectRuntime.Host?.GetService<IWallBuilder>();
            return new RoomDeployDialogViewModel(read.Input, target.Deploy, target.Room, settings.PaperTextHeightMm, target.Frame.IsNull, needsWalls,
                read.Templates, wallBuilder?.WallTypes() ?? new List<WallType>(),
                ToolState.GetString("deploy.wallType", wallBuilder?.CurrentWallTypeId ?? string.Empty), // phòng trống: tường bao theo kiểu lần trước, không hỏi
                target.Frame.IsNull ? ToolState.GetFlag("deploy.withSheet", false) : false, FileRoomDeployPresetStore.Default, new RoomDeployFiles(),
                settings.Construction, presetToRoom: presetToRoom);
        }

        /// <summary>Tầng chưa có dầm → dầm thật theo trục lưới qua phòng (24/11), trước khi cắt mặt cắt; mỗi bộ một lần.</summary>
        private static void EnsureDeployBeams(RoomDeploy deploy, RoomDeployDialogResult result, RoomDeploySource source, List<string> warnings)
        {
            if (!deploy.AutoBeams && ProjectRuntime.Host?.GetService<IBeamBuilder>() is IBeamBuilder beams
                && DeployBeams.Ensure(beams, new[] { result.Room.Points }, source.Input.WallMargin, result.Room.LevelId ?? string.Empty, warnings))
            {
                deploy.AutoBeams = true;
            }
        }

        /// <summary>Bộ vừa tạo: chọn sẵn ký hiệu hướng nhìn → mini panel (4 ô, Thiết lập bộ) hiện ngay (V6-8).</summary>
        private static void SelectElevSymbol(Editor ed, Database db, ProjectModel project, ProjectSettings settings, ObjectId frame, RoomDeploy deploy)
        {
            if (frame.IsNull)
            {
                return;
            }

            try
            {
                ObjectId elev = db.Run(tr =>
                {
                    DataEnvelope? envelope = EnvelopeStore.Read(tr, tr.GetObject(frame, OpenMode.ForRead));
                    RoomDeploy saved = envelope != null && RoomDeployStorage.IsDeploy(envelope) ? RoomDeployStorage.Serializer.Unwrap(envelope) : deploy;
                    return new ViewRenderer(tr, db, settings, project).MarkupEntity(saved, DeployMarkupRules.ElevId);
                });
                if (!elev.IsNull)
                {
                    ed.SetImpliedSelection(new[] { elev });
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Chọn ký hiệu hướng nhìn sau triển khai.", ex);
            }
        }

        /// <summary>
        /// TPA_ROOM_DEPLOY_SYNC (TK6): vẽ lại các bộ triển khai có dữ liệu nguồn đổi (phòng, tường, cửa, dầm, đồ, cấu tạo…) hoặc neo bị dời — giữ nét sửa tay. Bộ theo dõi
        /// <see cref="RoomDeployWatcher"/> tự gửi sau lệnh sửa mô hình; gõ tay cũng được. Một lệnh = một bước UNDO.
        /// </summary>
        [CommandMethod(ProjectCommandNames.RoomDeploySync, CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)] // tự chạy: giữ lựa chọn
        public void RoomDeploySyncCommand()
        {
            Run("vẽ lại bộ triển khai phòng", (doc, ed, service) =>
            {
                if (TPArch.Cad.AutoCAD.BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + TPArch.Cad.AutoCAD.BlockEditState.Message + ".");
                    return; // nét tool vẽ lúc REFEDIT / BEDIT sẽ lọt vào block đang sửa (16/11)
                }

                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var warnings = new List<string>();
                var timer = new RedrawTimer(); // đo cả lệnh kể cả ghi giao dịch (mục 33)
                ViewUpdater.Prepare(db, project, warnings);
                timer.Step("chuanBi");
                long checkMs = 0;
                long drawMs = 0;
                var redrawn = new List<string>();
                (Autodesk.AutoCAD.ApplicationServices.Document Doc, List<ObjectId> Ids)? copied = PendingDeployCopies;
                PendingDeployCopies = null;

                // Bộ theo dõi đã biết lệnh vừa rồi chỉ đụng nét của bộ nào (13/12 — chỉ xét bộ đó, bỏ đọc nguồn); gõ tay → xét mọi bộ như cũ.
                (Autodesk.AutoCAD.ApplicationServices.Document Doc, Dictionary<string, bool> Sets)? only = PendingDeploySync;
                PendingDeploySync = null;
                Dictionary<string, bool>? limit = only.HasValue && ReferenceEquals(only.Value.Doc, doc) ? only.Value.Sets : null;
                int reconnected = 0;
                int adopted = 0;
                int pasted = 0;

                // Xét bộ nào cần vẽ lại bằng giao dịch CHỈ ĐỌC (OpenClose — đo 16/12 trên bản sao Kim Ton: 12 bộ 400 ms, trong giao dịch ghi 750 ms); không bộ nào cần → khỏi mở
                // giao dịch ghi. Có nét chép chờ nhận → xét trong giao dịch ghi như cũ (nhận chép đổi dữ liệu bộ trước khi xét).
                Dictionary<ObjectId, DeployDirt>? prechecked = null;
                if (!(copied.HasValue && ReferenceEquals(copied.Value.Doc, doc)))
                {
                    long checkStart = timer.ElapsedMs;
                    prechecked = doc.ReadOnly(tr =>
                    {
                        var dirty = new Dictionary<ObjectId, DeployDirt>();
                        var checker = new ViewRenderer(tr, db, settings, project);
                        checker.CacheModel();
                        foreach ((ObjectId id, RoomDeploy deploy) in ViewReader.RoomDeploys(tr, db))
                        {
                            bool modelChanged = true;
                            if ((limit == null || limit.TryGetValue(deploy.Id, out modelChanged)) && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference
                                && checker.CheckDeploy(reference, deploy, modelUnchanged: !modelChanged) is DeployDirt dirt && dirt != DeployDirt.None)
                            {
                                dirty[id] = dirt;
                            }
                        }

                        return dirty;
                    });
                    checkMs = timer.ElapsedMs - checkStart;
                }

                int updated = prechecked != null && prechecked.Count == 0 ? 0 : db.Run(tr =>
                {
                    ClipFilters.HardenOnce(tr, db); // khung cắt bản vẽ cũ → liên kết chặt (một lần mỗi phiên): chép sang bản vẽ khác không mất khung cắt (08/12)
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    renderer.CacheModel(); // đọc mô hình một lần cho mọi bộ (16/12, B2 — 13 bộ từng mất 8 giây)
                    if (copied.HasValue && ReferenceEquals(copied.Value.Doc, doc))
                    {
                        adopted = renderer.AdoptDeployCopies(copied.Value.Ids);
                    }

                    int count = 0;
                    foreach ((ObjectId id, RoomDeploy deploy) in ViewReader.RoomDeploys(tr, db))
                    {
                        bool modelChanged = true;
                        if (prechecked != null ? !prechecked.ContainsKey(id) : limit != null && !limit.TryGetValue(deploy.Id, out modelChanged))
                        {
                            continue;
                        }

                        var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                        long at = timer.ElapsedMs;
                        DeployDirt dirt = prechecked != null ? prechecked[id] : renderer.CheckDeploy(reference, deploy, modelUnchanged: !modelChanged);
                        checkMs += timer.ElapsedMs - at;
                        if (dirt == DeployDirt.None)
                        {
                            continue;
                        }

                        at = timer.ElapsedMs;
                        if (dirt == DeployDirt.NotesOnly && renderer.ReconnectNotes(deploy))
                        {
                            reconnected++; // chỉ chữ ghi chú bị dời: nối lại leader tại chỗ, không vẽ lại cả bộ
                            drawMs += timer.ElapsedMs - at;
                            continue;
                        }

                        reference.UpgradeOpen();
                        if (renderer.UpdateRoomDeploy(reference, deploy))
                        {
                            count++;
                            redrawn.Add(deploy.Id);
                        }

                        drawMs += timer.ElapsedMs - at;
                    }

                    pasted = renderer.PastedSets; // gồm bộ dán bộ theo dõi chưa nhận (UpdateRoomDeploy → AdoptMissedPaste)
                    warnings.AddRange(renderer.Warnings.Distinct());
                    SectionMatchNotice.Show(renderer.SectionMismatches, warnings);
                    timer.Step("trong(xet=" + checkMs + " ve=" + drawMs + ")");
                    return count;
                });
                timer.Step(prechecked != null && prechecked.Count == 0 ? "chiXet" : "ghi");
                if (updated > 0)
                {
                    DeploySheetSync.Sync(db, redrawn); // khung tên đi theo tỷ lệ chung mới (B6) — chỉ bộ vừa vẽ lại: khung dời tay của bộ khác không bị kéo về
                    timer.Step("khung");
                    ed.WriteMessage($"\nTP-Arch: đã vẽ lại {updated} bộ triển khai phòng theo mô hình.");
                }

                timer.Log($"Lệnh đồng bộ triển khai ({(limit is null ? "mọi bộ" : limit.Count + " bộ vừa đụng")}: {updated} vẽ lại, {reconnected} nối ghi chú)");

                if (adopted > 0)
                {
                    TPArch.UI.Feedback.Toasts.Info("Hình vừa chép: độc lập với hình gốc", "deploy.copy");
                }
                else if (pasted > 0)
                {
                    TPArch.UI.Feedback.Toasts.Info("Đã nhận bộ triển khai vừa dán", "deploy.copy");
                }

                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>
        /// Bộ triển khai mà lệnh vừa rồi đụng tới (bộ theo dõi đặt ngay trước khi gửi đồng bộ, lệnh đồng bộ lấy): chỉ xét các bộ này — giá trị false = chỉ nét của bộ đổi, bỏ bước
        /// đọc nguồn (mô hình không đổi); true = tag phòng của bộ đổi, đọc lại nguồn — người dùng 13/12: dời chữ ghi chú / cả mặt cắt / tên phòng mà mọi bộ bị xét + vẽ lại.
        /// </summary>
        internal static (Autodesk.AutoCAD.ApplicationServices.Document Doc, Dictionary<string, bool> Sets)? PendingDeploySync { get; set; }

        /// <summary>Nét triển khai người dùng vừa COPY / dán, chờ thành bộ riêng (bộ theo dõi đặt, lệnh đồng bộ lấy).</summary>
        internal static (Autodesk.AutoCAD.ApplicationServices.Document Doc, List<ObjectId> Ids)? PendingDeployCopies { get; set; }

        /// <summary>Ghi bộ sau khi đặt khung bản vẽ + vẽ lại ký hiệu mặt bằng gốc để ký hiệu trích đoạn có số hiệu khung vừa đặt (V3).</summary>
        private static void SaveWithSheets(Database db, ProjectModel project, ProjectSettings settings, ObjectId id, RoomDeploy deploy, List<string> warnings)
        {
            RoomDeployRules.AttachSheetHandles(deploy); // khung vừa đặt → khung cần có (B6b)
            db.Run(tr => EnvelopeStore.Write(tr, tr.GetObject(id, OpenMode.ForWrite), RoomDeployStorage.Serializer.Wrap(deploy))); // khung đã đặt: ghi trước, chắc chắn
            try
            {
                db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    renderer.RedrawMarkup((BlockReference)tr.GetObject(id, OpenMode.ForWrite), deploy);
                    warnings.AddRange(renderer.Warnings);
                });
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Không vẽ lại được ký hiệu trích đoạn sau khi đặt khung.", ex);
                warnings.Add("Ký hiệu trích đoạn chưa có số khung bản vẽ — bấm ⟳ để cập nhật.");
            }
        }

        /// <summary>Đối tượng người dùng chọn → bộ triển khai (mới / có sẵn) + phòng (có sẵn hoặc phòng nháp từ polyline).</summary>
        private sealed class DeployTarget
        {
            public RoomDeploy Deploy { get; set; } = null!;

            public Room Room { get; set; } = null!;

            /// <summary>Phòng nháp (polyline chưa có phòng) — tạo khi bấm Triển khai.</summary>
            public bool IsDraft { get; set; }

            public ObjectId Frame { get; set; } = ObjectId.Null;

            public List<Vector2> Points { get; } = new List<Vector2>();

            public List<double> Bulges { get; } = new List<double>();
        }

        /// <summary>Từ khóa C: chọn tag phòng / polyline kín / khung triển khai (cách trước workflow v2). null = Esc hoặc đối tượng không dùng được.</summary>
        private static DeployTarget? PickTarget(Editor ed, Database db, ProjectModel project, ProjectSettings settings, List<string> warnings)
        {
            var options = new PromptEntityOptions("\nChọn tag phòng, polyline kín (mặt trong phòng) hoặc khung triển khai: ");
            options.SetRejectMessage("\nChỉ chọn tag phòng, polyline hoặc khung triển khai.");
            options.AddAllowedClass(typeof(BlockReference), false);
            options.AddAllowedClass(typeof(Polyline), true);
            PromptEntityResult picked = ed.GetEntity(options);
            return picked.Status != PromptStatus.OK ? null : db.Run(tr => ReadTarget(tr, db, picked.ObjectId, project, settings, warnings));
        }

        /// <summary>
        /// Bấm điểm (workflow v2): chỗ đó đã có phòng (cùng tầng đang vẽ) → dùng phòng đó; chưa → biên thông thủy = vùng kín của mặt tường quanh điểm (module Nội
        /// thất dò, như Đặt phòng) → phòng nháp tên theo mẫu, biên THEO TƯỜNG (không cố định — ⟳ tìm lại khi tường đổi). null = không thấy vùng kín (+ lý do).
        /// </summary>
        private static DeployTarget? FromPoint(Database db, ProjectModel project, ProjectSettings settings, Vector2 point, RoomDeployPreset? preset, List<string> warnings)
        {
            BuildingLevel? level = project.CurrentLevel;
            (Room? existing, string number) = db.Run(tr =>
            {
                var renderer = new ViewRenderer(tr, db, settings, project);
                return (renderer.RoomAt(point, level?.Id), renderer.NextRoomNumber());
            });
            if (existing != null)
            {
                return new DeployTarget { Room = existing, Deploy = NewDeploy(existing.Id) };
            }

            IRoomBuilder? rooms = ProjectRuntime.Host?.GetService<IRoomBuilder>();
            if (rooms is null)
            {
                warnings.Add("Không có module Nội thất — chưa dò được phòng (gõ C để chọn tag / polyline).");
                return null;
            }

            IReadOnlyList<Vector2>? boundary = rooms.FindBoundary(point, level?.Id ?? string.Empty, out string error);
            if (boundary is null || boundary.Count < 3)
            {
                warnings.Add("Chưa triển khai được: " + (error.Length > 0 ? error : "không thấy vùng kín quanh điểm này."));
                return null;
            }

            Room room = DraftRoom(boundary, point, number, RoomDeployPresetRules.NewRoomName(preset), project);
            var target = new DeployTarget { IsDraft = true, Room = room, Deploy = NewDeploy(room.Id) };
            target.Points.AddRange(boundary);
            target.Bulges.AddRange(boundary.Select(_ => 0.0));
            return target;
        }

        /// <summary>Phòng nháp ở tầng đang vẽ (cos tầng, cao trần mặc định theo chiều cao tầng) — tạo thật khi triển khai.</summary>
        private static Room DraftRoom(IReadOnlyList<Vector2> boundary, Vector2 label, string number, string name, ProjectModel project)
        {
            Room room = RoomRules.Create(boundary, label, number, name);
            BuildingLevel? level = project.CurrentLevel;
            if (level != null)
            {
                LevelSettings l = ProjectRules.ToLevelSettings(project, level);
                room.LevelId = level.Id;
                room.LevelElevation = l.WallBaseElevation;
                room.CeilingHeight = RoomRules.DefaultCeiling(l.UpperSlabElevation - l.WallBaseElevation);
            }
            else
            {
                room.CeilingHeight = 2800;
            }

            return room;
        }

        private static DeployTarget? ReadTarget(Transaction tr, Database db, ObjectId id, ProjectModel project, ProjectSettings settings, List<string> warnings)
        {
            DBObject picked = tr.GetObject(id, OpenMode.ForRead);
            var renderer = new ViewRenderer(tr, db, settings, project);
            if (picked is Polyline polyline)
            {
                return FromPolyline(tr, db, polyline, project, renderer, warnings);
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, picked);
            if (RoomDeployStorage.IsDeploy(envelope))
            {
                RoomDeploy deploy = RoomDeployStorage.Serializer.Unwrap(envelope!);
                Room? room = renderer.ReadRoom(deploy.RoomId);
                if (room is null)
                {
                    warnings.Add("Phòng của bộ triển khai này đã xóa — xóa khung hoặc triển khai phòng khác.");
                    return null;
                }

                return new DeployTarget { Deploy = deploy, Room = room, Frame = id };
            }

            if (RoomStorage.IsRoom(envelope))
            {
                Room room = RoomStorage.Serializer.Unwrap(envelope!);
                return new DeployTarget { Deploy = NewDeploy(room.Id), Room = renderer.ReadRoom(room.Id) ?? room };
            }

            warnings.Add("Đối tượng chọn không phải tag phòng / polyline / khung triển khai.");
            return null;
        }

        /// <summary>Polyline kín: chỗ đó đã có phòng → dùng phòng đó; chưa → phòng nháp biên cố định ở tầng đang vẽ.</summary>
        private static DeployTarget? FromPolyline(Transaction tr, Database db, Polyline polyline, ProjectModel project, ViewRenderer renderer, List<string> warnings)
        {
            var target = new DeployTarget { IsDraft = true };
            for (int i = 0; i < polyline.NumberOfVertices; i++)
            {
                Point3d p = polyline.GetPoint3dAt(i);
                target.Points.Add(new Vector2(p.X, p.Y));
                target.Bulges.Add(polyline.Normal.Z < 0 ? -polyline.GetBulgeAt(i) : polyline.GetBulgeAt(i));
            }

            bool closed = polyline.Closed;
            if (target.Points.Count > 3 && target.Points[0].IsEqualTo(target.Points[target.Points.Count - 1], 1))
            {
                target.Points.RemoveAt(target.Points.Count - 1); // khép tay
                target.Bulges.RemoveAt(target.Bulges.Count - 1);
                closed = true;
            }

            List<string> errors = RoomGeometry.Validate(target.Points, closed, target.Bulges);
            if (errors.Count > 0)
            {
                warnings.Add("Polyline chưa dùng được: " + string.Join(" ", errors));
                return null;
            }

            List<Vector2> boundary = RoomGeometry.Densify(target.Points, target.Bulges);
            Vector2 label = RoomGeometry.LabelPoint(boundary);
            BuildingLevel? level = project.CurrentLevel;
            Room? existing = renderer.RoomAt(label, level?.Id);
            if (existing != null)
            {
                target.IsDraft = false;
                target.Room = existing;
                target.Deploy = NewDeploy(existing.Id);
                return target;
            }

            RoomDeployPresetSet presets = FileRoomDeployPresetStore.Default.Load();
            Room room = DraftRoom(boundary, label, renderer.NextRoomNumber(),
                RoomDeployPresetRules.NewRoomName(RoomDeployPresetRules.Find(presets, presets.DefaultName)), project);
            room.FixedBoundary = true; // polyline = biên cố định (TK1)
            target.Room = room;
            target.Deploy = NewDeploy(room.Id);
            return target;
        }

        /// <summary>Bộ mới theo thiết lập lần trước trên máy này (quy tắc 22) + kiểu ký hiệu mặt bằng gốc chung (V4).</summary>
        private static RoomDeploy NewDeploy(string roomId)
        {
            RoomDeploy deploy = NewDeployCore(roomId);
            DeployMarkupRules.ApplyStyle(deploy.Markup, MarkupStyle());
            LevelMarkSharing.Seed(deploy); // mẫu ký hiệu cos mặt cắt đang dùng của bản vẽ (trục cos / bộ khác — 07/12)
            return deploy;
        }

        /// <summary>Kiểu chung ký hiệu mặt bằng gốc (mini panel — nhớ trên máy).</summary>
        internal static DeployMarkupStyle MarkupStyle() => ToolState.GetObject<DeployMarkupStyle>(MarkupStyleKey) ?? new DeployMarkupStyle();

        internal const string MarkupStyleKey = "deploy.markup.style";

        private static RoomDeploy NewDeployCore(string roomId) => new RoomDeploy
        {
            RoomId = roomId,
            Layout = RoomDeployLayouts.Normalize(ToolState.GetString("deploy.layout", RoomDeployLayouts.Around)),
            Scale = ToolState.GetNumber("deploy.scale", RoomDeploy.DefaultScale),
            Gap = ToolState.GetNumber("deploy.gap", 0),
            ShowDims = ToolState.GetFlag("deploy.showDims", true),
            ShowLevels = ToolState.GetFlag("deploy.showLevels", true),
            ShowTitles = ToolState.GetFlag("deploy.showTitles", true),
            ShowOpeningCodes = ToolState.GetFlag("deploy.doorCodes", false),
            PlanTemplateIds = ToolState.GetObject<List<string>>("deploy.templates") ?? new List<string>(),
            Paper = SheetPapers.Normalize(ToolState.GetString("deploy.paper", string.Empty)),
            Landscape = ToolState.GetFlag("deploy.landscape", true),
            AutoScale = ToolState.GetFlag("deploy.autoScale", true), // B6a: mặc định Tự (khổ chuẩn A3, tỷ lệ chung)
            Frame = ToolState.GetObject<DeployFrameSettings>("deploy.frame") ?? new DeployFrameSettings(),
            SheetPerView = ToolState.GetFlag("deploy.sheetPerView", true),
        };

        /// <summary>Thiết lập của bộ vừa áp = mặc định của bộ sau (quy tắc 22). "Đặt vào khung bản vẽ" không ở đây: panel chỉ mở cho bộ có sẵn, ô đó chỉ nói lúc tạo.</summary>
        private static void Remember(RoomDeployDialogResult result)
        {
            RoomDeploy d = result.Deploy;
            ToolState.SetString("deploy.layout", d.Layout);
            ToolState.SetNumber("deploy.scale", d.Scale);
            ToolState.SetNumber("deploy.gap", d.Gap);
            ToolState.SetFlag("deploy.showDims", d.ShowDims);
            ToolState.SetFlag("deploy.showLevels", d.ShowLevels);
            ToolState.SetFlag("deploy.showTitles", d.ShowTitles);
            ToolState.SetFlag("deploy.doorCodes", d.ShowOpeningCodes);
            ToolState.SetObject("deploy.templates", d.PlanTemplateIds.ToList());
            ToolState.SetString("deploy.paper", d.Paper);
            ToolState.SetFlag("deploy.landscape", d.Landscape);
            ToolState.SetFlag("deploy.autoScale", d.AutoScale);
            ToolState.SetObject("deploy.frame", d.Frame);
            ToolState.SetFlag("deploy.sheetPerView", d.SheetPerView);
            if (result.WallTypeId.Length > 0)
            {
                ToolState.SetString("deploy.wallType", result.WallTypeId);
            }
        }

        /// <summary>Tường bao (nếu chọn) → tạo / ghi phòng → sửa cửa. Lỗi tạo phòng → dừng (không vẽ khung cho phòng không có).</summary>
        private static bool WriteModel(Editor ed, DeployTarget target, RoomDeployDialogResult result, IWallBuilder? walls, List<string> warnings)
        {
            if (result.BuildWalls)
            {
                if (walls is null)
                {
                    warnings.Add("Không có module Tường — chưa dựng tường bao.");
                }
                else if (!walls.BuildAround(target.Points, target.Bulges, result.WallTypeId, out string wallError))
                {
                    warnings.Add("Chưa dựng được tường bao: " + wallError);
                }
                else
                {
                    ed.WriteMessage("\nTP-Arch: đã dựng tường bao phía ngoài polyline.");
                }
            }

            IRoomBuilder? rooms = ProjectRuntime.Host?.GetService<IRoomBuilder>();
            if (target.IsDraft || result.RoomChanged)
            {
                if (rooms is null)
                {
                    warnings.Add("Không có module Nội thất — không ghi được phòng.");
                    return !target.IsDraft;
                }

                bool ok = target.IsDraft ? rooms.CreateRoom(result.Room, out string error) : rooms.SaveRoom(result.Room, out error);
                if (!ok)
                {
                    warnings.Add((target.IsDraft ? "Chưa tạo được phòng: " : "Chưa ghi được phòng: ") + error);
                    if (target.IsDraft)
                    {
                        return false;
                    }
                }
            }

            foreach (DeployOpeningRow row in result.ChangedOpenings)
            {
                if (walls is null)
                {
                    warnings.Add("Không có module Tường — chưa sửa cửa.");
                    break;
                }

                if (walls.EditOpening(row.Source.WallId, row.Source.OpeningId, row.Width, row.Height, row.Sill, out string error))
                {
                    row.MarkApplied();
                }
                else
                {
                    row.Revert(); // ô về số đang có — không thử lại (và báo lại) ở mọi lần đổi ô sau
                    warnings.Add($"Cửa {row.Code}: {error}");
                }
            }

            return true;
        }

        /// <summary>
        /// Bấm chỗ đặt → bộ. "Đặt vào khung bản vẽ" → điểm là góc trái dưới khung khổ đã chọn / tự chọn (TK11), bộ nằm giữa vùng vẽ; không → điểm là tâm mặt bằng phòng.
        /// </summary>
        private static ObjectId CreateDeploy(Editor ed, Database db, ProjectModel project, ProjectSettings settings, RoomDeploy deploy, RoomDeployDialogResult result,
            List<string> warnings)
        {
            RoomDeployDrawing? drawing = result.Drawing;
            double scale = drawing != null && drawing.Scale > 0 ? drawing.Scale : deploy.Scale > 0 ? deploy.Scale : RoomDeploy.DefaultScale;
            deploy.Scale = scale;

            // Dựng lại từ phòng ĐÃ GHI vào bản vẽ — đúng như lúc vẽ thật. Bảng / xem trước dựng từ phòng nháp: lệch vài chục mm có thể đổi khổ giấy của một hình (A2 ↔ A1)
            // → khung đặt theo bản xem trước còn hình vẽ theo bản thật, hình lệch khỏi khung (thử nền đối tác 27/11).
            if (drawing != null)
            {
                drawing = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    RoomDeploySource? source = renderer.ReadDeploySource(deploy);
                    return source is null ? null : renderer.BuildDeploy(source, deploy.Clone());
                }) ?? drawing;
            }

            bool perView = drawing != null && drawing.Sheets.Count > 0;
            DeploySheet? fit = result.WithSheet && drawing != null && drawing.Sheet.Paper.Length > 0 ? drawing.Sheet : null;
            string paper = fit?.PlacePaper ?? string.Empty;
            bool landscape = fit?.PlaceLandscape ?? true;
            if (fit != null && !perView && !fit.Fits)
            {
                warnings.Add(fit.SuggestedPaper.Length == 0 ? $"Bộ triển khai lớn hơn khổ A0 ở 1:{scale:0} — đổi tỷ lệ của bộ."
                    : fit.KeepChosen ? $"Khổ {fit.Paper} không đủ ở 1:{scale:0} — hình tràn khung, nên chọn {fit.SuggestedPaper} {(fit.SuggestedLandscape ? "ngang" : "dọc")}."
                    : $"Khổ {fit.Paper} không đủ ở 1:{scale:0} — đặt khung {paper} {(landscape ? "ngang" : "dọc")} để không đè hình (đổi khổ / tick Tự ở bảng rồi Cập nhật nếu cần).");
            }

            string message = perView
                ? (result.WithSheet ? $"\nGóc trái dưới khung đầu tiên (mặt bằng; {drawing!.Sheets.Count} khung xếp sang phải): " : "\nGóc trái dưới hàng hình triển khai: ")
                : fit is null
                    ? "\nĐiểm đặt mặt bằng phòng (các mặt cắt xếp quanh): "
                    : $"\nGóc trái dưới khung {paper} {(landscape ? "ngang" : "dọc")} 1:{scale:0}: ";
            PromptPointResult point = ed.GetPoint(new PromptPointOptions(message));
            if (point.Status != PromptStatus.OK)
            {
                return ObjectId.Null;
            }

            // Lần đầu triển khai trên tầng → đóng block tầng TRƯỚC khi vẽ bộ (ADR-0022 câu 8; B4: mặt bằng triển khai là bản chèn block tầng cắt theo đường bao) — sau khi
            // bấm chỗ đặt (Esc ở trên thì không đóng). Dựng lại hình để chỗ đặt / khung theo đúng hình sẽ vẽ (khổ, tỷ lệ giữ như đã chọn).
            if (PackLevelFirstTime(ed, db, project, settings, result.Room, warnings) && drawing != null)
            {
                drawing = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    RoomDeploySource? source = renderer.ReadDeploySource(deploy);
                    return source is null ? null : renderer.BuildDeploy(source, deploy.Clone());
                }) ?? drawing;
                perView = perView && drawing.Sheets.Count > 0;
            }

            Point3d picked = point.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            var sheetOrigin = new Vector2(picked.X, picked.Y);
            Vector2 at = sheetOrigin;
            if (perView)
            {
                at = sheetOrigin - drawing!.Sheets[0].Origin; // các khung đã xếp sẵn trong toạ độ của bộ
            }
            else if (fit != null && drawing != null)
            {
                (Vector2 areaMin, Vector2 areaMax) = SheetFit.DrawingArea(paper, landscape, scale);
                at = sheetOrigin + ((areaMin + areaMax) / 2) - ((drawing.Min + drawing.Max) / 2);
            }

            ObjectId id = db.Run(tr =>
            {
                var renderer = new ViewRenderer(tr, db, settings, project);
                ObjectId created = renderer.CreateRoomDeploy(deploy, at);
                warnings.AddRange(renderer.Warnings);
                return created;
            });
            if (id.IsNull)
            {
                ed.WriteMessage("\nTP-Arch: chưa triển khai được phòng.");
                PrintWarnings(ed, warnings);
                return ObjectId.Null;
            }

            if (perView && result.WithSheet)
            {
                ISheetPlacer? placer = ProjectRuntime.Host?.GetService<ISheetPlacer>();
                if (placer is null)
                {
                    warnings.Add("Không có module Bộ bản vẽ — chưa đặt khung (bộ triển khai vẫn tạo).");
                }
                else
                {
                    // Mỗi hình một khung (TK13): NGOÀI transaction (module Bộ bản vẽ tự mở).
                    foreach ((DeploySheet sheet, RoomViewDrawing view) in drawing!.Sheets.Zip(drawing.Views, (x, v) => (x, v)))
                    {
                        Vector2 corner = at + sheet.Origin;
                        long handle = placer.CreateSheet(view.Title, DeployGroup, sheet.PlacePaper, sheet.PlaceLandscape, view.Scale > 0 ? view.Scale : scale, corner.X, corner.Y);
                        if (handle != 0)
                        {
                            deploy.SheetHandles.Add(handle);
                            deploy.SheetKeys.Add(view.Key); // khung nào của hình nào (B6b — mini panel khung tên)
                        }
                    }

                    deploy.SheetHandle = deploy.SheetHandles.FirstOrDefault();
                    SaveWithSheets(db, project, settings, id, deploy, warnings);
                }
            }
            else if (fit != null)
            {
                ISheetPlacer? placer = ProjectRuntime.Host?.GetService<ISheetPlacer>();
                long sheetHandle = placer?.CreateSheet("TRIỂN KHAI " + RoomDeployRules.RoomTitle(result.Room, deploy), DeployGroup, paper, landscape, scale,
                    sheetOrigin.X, sheetOrigin.Y) ?? 0; // NGOÀI transaction (module Bộ bản vẽ tự mở)
                if (sheetHandle != 0)
                {
                    deploy.SheetHandle = sheetHandle;
                    SaveWithSheets(db, project, settings, id, deploy, warnings);
                }
                else
                {
                    warnings.Add("Không có module Bộ bản vẽ — chưa đặt khung (bộ triển khai vẫn tạo).");
                }
            }

            int elevations = deploy.Elevations.Count(e => e.Enabled);
            ed.WriteMessage($"\nTP-Arch: đã triển khai {result.Room.Number} {result.Room.Name}: mặt bằng + {elevations} mặt cắt"
                + (deploy.PlanTemplateIds.Count > 0 ? $" + {deploy.PlanTemplateIds.Count} mặt bằng kịch bản" : string.Empty)
                + (deploy.SheetHandles.Count > 1 ? $", {deploy.SheetHandles.Count} khung bản vẽ" : deploy.SheetHandle != 0 ? $", trong khung {paper}" : string.Empty)
                + ", 1:" + scale.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                + ". Ký hiệu hướng nhìn đang chọn → Thiết lập bộ; sửa mô hình là bộ tự vẽ lại.");
            TPArch.UI.Feedback.Toasts.Success($"Đã triển khai {result.Room.Number} {result.Room.Name}".Trim());
            PrintWarnings(ed, warnings);
            return id;
        }

        /// <summary>
        /// Triển khai lần đầu trên tầng → đóng block tầng (ADR-0022, câu chốt 8) trước khi vẽ bộ. Lỗi chỉ thành cảnh báo — bộ vẫn tạo (vẽ nét như cũ). Trả true khi vừa đóng.
        /// </summary>
        private static bool PackLevelFirstTime(Editor ed, Database db, ProjectModel project, ProjectSettings settings, Room room, List<string> warnings)
        {
            if (room.Boundary.Count == 0)
            {
                return false;
            }

            var center = new Vector2(room.Boundary.Average(v => v.X), room.Boundary.Average(v => v.Y));
            try
            {
                GroupPackResult? packed = db.Run(tr => GroupBlockPacker.PackFirstTime(tr, db, project, settings, center, room.LevelId ?? string.Empty));
                if (packed != null && packed.Total > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: lần đầu triển khai trên tầng này — đã đóng block tầng: {string.Join(", ", packed.Packed.Keys)}. Sửa tường: bấm block tầng → Sửa.");
                    ProjectRuntime.GroupEdit?.RaiseChanged();
                    return true;
                }
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Đóng block tầng sau triển khai phòng.", ex);
                warnings.Add("Chưa đóng được block tầng (" + ex.Message + ") — bộ triển khai vẫn tạo; dùng Ribbon › Đóng block tầng.");
            }

            return false;
        }
    }
}
