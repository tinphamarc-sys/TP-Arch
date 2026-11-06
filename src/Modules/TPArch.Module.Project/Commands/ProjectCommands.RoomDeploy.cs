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
    /// TPA_ROOM_DEPLOY — Triển khai phòng (TK2–TK5, ADR-0015, spec docs/specs/project/room-deploy.md): chọn tag phòng / polyline kín / khung triển khai có sẵn →
    /// bảng giữa màn hình có xem trước (phòng, mặt đứng, mặt bằng kịch bản, hiển thị, bố trí, cửa, tường bao, mẫu) → ghi phòng / cửa / tường qua dịch vụ của
    /// module Nội thất / Tường → khung <c>TPA_TK_PHONG_…</c> (+ khung bản vẽ). Cả lệnh = một bước UNDO. Sửa mô hình rồi ⟳ là bộ vẽ lại.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        private const string DeployGroup = "Triển khai phòng";

        [CommandMethod(ProjectCommandNames.RoomDeploy)]
        public void RoomDeployCommand()
        {
            Run("triển khai phòng", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var options = new PromptEntityOptions("\nChọn tag phòng, polyline kín (mặt trong phòng) hoặc khung triển khai: ");
                options.SetRejectMessage("\nChỉ chọn tag phòng, polyline hoặc khung triển khai.");
                options.AddAllowedClass(typeof(BlockReference), false);
                options.AddAllowedClass(typeof(Polyline), true);
                PromptEntityResult picked = ed.GetEntity(options);
                if (picked.Status != PromptStatus.OK)
                {
                    return;
                }

                var warnings = new List<string>();
                DeployTarget? target = db.Run(tr => ReadTarget(tr, db, picked.ObjectId, project, settings, warnings));
                if (target is null)
                {
                    PrintWarnings(ed, warnings);
                    return;
                }

                // Đọc mô hình một lần cho xem trước (bảng không gọi AutoCAD).
                ViewUpdater.Prepare(db, project, warnings);
                (RoomDeploySource? source, bool needsWalls) = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    RoomDeploySource? read = renderer.ReadDeploySource(target.Deploy, target.Room);
                    bool walls = target.IsDraft && !renderer.HasWallsAround(target.Room);
                    return (read, walls);
                });
                if (source is null)
                {
                    ed.WriteMessage("\nTP-Arch: chưa đọc được phòng để triển khai.");
                    return;
                }

                IWallBuilder? walls = ProjectRuntime.Host?.GetService<IWallBuilder>();
                var model = new RoomDeployDialogViewModel(source.Input, target.Deploy, target.Room, settings.PaperTextHeightMm, target.Frame.IsNull, needsWalls,
                    source.Templates, walls?.WallTypes() ?? new List<WallType>(), ToolState.GetString("deploy.wallType", walls?.CurrentWallTypeId ?? string.Empty),
                    target.Frame.IsNull ? ToolState.GetFlag("deploy.withSheet", false) : false, FileRoomDeployPresetStore.Default, new RoomDeployFiles(),
                    settings.Construction);
                var dialog = new RoomDeployDialog(model);
                if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                RoomDeployDialogResult result = dialog.Result;
                Remember(result, source.Templates);
                RoomDeploy deploy = result.Deploy;

                // 1. Ghi mô hình: tường bao → phòng → cửa (dịch vụ module khác, mỗi việc một transaction, cùng lệnh).
                if (!WriteModel(ed, target, result, walls, warnings))
                {
                    PrintWarnings(ed, warnings);
                    return;
                }

                deploy.RoomId = result.Room.Id;

                // 2. Khung triển khai: sửa tại chỗ hoặc tạo mới (+ khung bản vẽ).
                if (!target.Frame.IsNull)
                {
                    bool done = db.Run(tr =>
                    {
                        var renderer = new ViewRenderer(tr, db, settings, project);
                        bool ok = renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(target.Frame, OpenMode.ForWrite), deploy, result.DiscardEdits);
                        warnings.AddRange(renderer.Warnings);
                        return ok;
                    });
                    ed.WriteMessage(done ? "\nTP-Arch: đã cập nhật bộ triển khai phòng." : "\nTP-Arch: chưa cập nhật được bộ triển khai.");
                    PrintWarnings(ed, warnings);
                    return;
                }

                CreateDeploy(ed, db, project, settings, deploy, result, warnings);
            });
        }

        /// <summary>
        /// TPA_ROOM_DEPLOY_SYNC (TK6): vẽ lại các bộ triển khai có dữ liệu nguồn đổi (phòng, tường, cửa, dầm, đồ, cấu tạo…) hoặc neo bị dời — giữ nét sửa tay. Bộ theo dõi
        /// <see cref="RoomDeployWatcher"/> tự gửi sau lệnh sửa mô hình; gõ tay cũng được. Một lệnh = một bước UNDO.
        /// </summary>
        [CommandMethod(ProjectCommandNames.RoomDeploySync, CommandFlags.NoHistory)]
        public void RoomDeploySyncCommand()
        {
            Run("vẽ lại bộ triển khai phòng", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var warnings = new List<string>();
                ViewUpdater.Prepare(db, project, warnings);
                int updated = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    int count = 0;
                    foreach ((ObjectId id, RoomDeploy deploy) in ViewReader.All(tr, db).RoomDeploys)
                    {
                        var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                        if (!renderer.NeedsDeployUpdate(reference, deploy))
                        {
                            continue;
                        }

                        reference.UpgradeOpen();
                        if (renderer.UpdateRoomDeploy(reference, deploy))
                        {
                            count++;
                        }
                    }

                    warnings.AddRange(renderer.Warnings.Distinct());
                    return count;
                });
                if (updated > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: đã vẽ lại {updated} bộ triển khai phòng theo mô hình.");
                }

                PrintWarnings(ed, warnings);
            });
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

            Room room = RoomRules.Create(boundary, label, renderer.NextRoomNumber(), "Phòng");
            room.FixedBoundary = true;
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

            target.Room = room;
            target.Deploy = NewDeploy(room.Id);
            return target;
        }

        /// <summary>Bộ mới theo thiết lập lần trước trên máy này (quy tắc 22).</summary>
        private static RoomDeploy NewDeploy(string roomId) => new RoomDeploy
        {
            RoomId = roomId,
            Layout = RoomDeployLayouts.Normalize(ToolState.GetString("deploy.layout", RoomDeployLayouts.Around)),
            Scale = ToolState.GetNumber("deploy.scale", RoomDeploy.DefaultScale),
            Gap = ToolState.GetNumber("deploy.gap", 0),
            ShowDims = ToolState.GetFlag("deploy.showDims", true),
            ShowLevels = ToolState.GetFlag("deploy.showLevels", true),
            ShowTitles = ToolState.GetFlag("deploy.showTitles", true),
            ShowOpeningCodes = ToolState.GetFlag("deploy.showCodes", true),
            PlanTemplateIds = ToolState.GetObject<List<string>>("deploy.templates") ?? new List<string>(),
            Paper = SheetPapers.Normalize(ToolState.GetString("deploy.paper", string.Empty)),
            Landscape = ToolState.GetFlag("deploy.landscape", true),
            AutoScale = ToolState.GetFlag("deploy.autoScale", false),
            Frame = ToolState.GetObject<DeployFrameSettings>("deploy.frame") ?? new DeployFrameSettings(),
            SheetPerView = ToolState.GetFlag("deploy.sheetPerView", true),
        };

        private static void Remember(RoomDeployDialogResult result, IReadOnlyList<(string Id, string Name)> templates)
        {
            RoomDeploy d = result.Deploy;
            ToolState.SetString("deploy.layout", d.Layout);
            ToolState.SetNumber("deploy.scale", d.Scale);
            ToolState.SetNumber("deploy.gap", d.Gap);
            ToolState.SetFlag("deploy.showDims", d.ShowDims);
            ToolState.SetFlag("deploy.showLevels", d.ShowLevels);
            ToolState.SetFlag("deploy.showTitles", d.ShowTitles);
            ToolState.SetFlag("deploy.showCodes", d.ShowOpeningCodes);
            ToolState.SetObject("deploy.templates", d.PlanTemplateIds.ToList());
            ToolState.SetFlag("deploy.withSheet", result.WithSheet);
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

                if (!walls.EditOpening(row.Source.WallId, row.Source.OpeningId, row.Width, row.Height, row.Sill, out string error))
                {
                    warnings.Add($"Cửa {row.Code}: {error}");
                }
            }

            return true;
        }

        /// <summary>
        /// Bấm chỗ đặt → bộ. "Đặt vào khung bản vẽ" → điểm là góc trái dưới khung khổ đã chọn / tự chọn (TK11), bộ nằm giữa vùng vẽ; không → điểm là tâm mặt bằng phòng.
        /// </summary>
        private static void CreateDeploy(Editor ed, Database db, ProjectModel project, ProjectSettings settings, RoomDeploy deploy, RoomDeployDialogResult result,
            List<string> warnings)
        {
            RoomDeployDrawing? drawing = result.Drawing;
            double scale = drawing != null && drawing.Scale > 0 ? drawing.Scale : deploy.Scale > 0 ? deploy.Scale : RoomDeploy.DefaultScale;
            deploy.Scale = scale;
            bool perView = drawing != null && drawing.Sheets.Count > 0;
            DeploySheet? fit = result.WithSheet && drawing != null && drawing.Sheet.Paper.Length > 0 ? drawing.Sheet : null;
            string paper = fit?.PlacePaper ?? string.Empty;
            bool landscape = fit?.PlaceLandscape ?? true;
            if (fit != null && !perView && !fit.Fits)
            {
                warnings.Add(fit.SuggestedPaper.Length > 0
                    ? $"Khổ {fit.Paper} không đủ ở 1:{scale:0} — đặt khung {paper} {(landscape ? "ngang" : "dọc")} để không đè hình (đổi khổ / tick Tự ở bảng rồi Cập nhật nếu cần)."
                    : $"Bộ triển khai lớn hơn khổ A0 ở 1:{scale:0} — đổi tỷ lệ của bộ.");
            }

            string message = perView
                ? (result.WithSheet ? $"\nGóc trái dưới khung đầu tiên (mặt bằng; {drawing!.Sheets.Count} khung xếp sang phải): " : "\nGóc trái dưới hàng hình triển khai: ")
                : fit is null
                    ? "\nĐiểm đặt mặt bằng phòng (các mặt cắt xếp quanh): "
                    : $"\nGóc trái dưới khung {paper} {(landscape ? "ngang" : "dọc")} 1:{scale:0}: ";
            PromptPointResult point = ed.GetPoint(new PromptPointOptions(message));
            if (point.Status != PromptStatus.OK)
            {
                return;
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
                return;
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
                        }
                    }

                    deploy.SheetHandle = deploy.SheetHandles.FirstOrDefault();
                    db.Run(tr => EnvelopeStore.Write(tr, tr.GetObject(id, OpenMode.ForWrite), RoomDeployStorage.Serializer.Wrap(deploy)));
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
                    db.Run(tr => EnvelopeStore.Write(tr, tr.GetObject(id, OpenMode.ForWrite), RoomDeployStorage.Serializer.Wrap(deploy)));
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
                + ". Bấm một nét = mở cấu kiện gốc; sửa mô hình là bộ tự vẽ lại.");
            TPArch.UI.Feedback.Toasts.Success($"Đã triển khai {result.Room.Number} {result.Room.Name}".Trim());
            PrintWarnings(ed, warnings);
        }
    }
}
