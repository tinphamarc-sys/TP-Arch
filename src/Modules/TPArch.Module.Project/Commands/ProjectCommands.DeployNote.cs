using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// TPA_ROOM_DEPLOY_NOTE — áp thay đổi từ mini panel ghi chú vật liệu trên mặt cắt (25/11, spec room-deploy câu 18; người dùng chốt: mẫu trên máy theo loại, sửa chữ = ghi vào
    /// ô hoàn thiện của phòng + nút gạt Đồng bộ | Riêng):
    /// <list type="bullet">
    /// <item>Chữ (Đồng bộ) → ô hoàn thiện trần / tường / sàn của phòng (dịch vụ phòng, ngoài giao dịch) → mọi mặt cắt / tag cùng đổi khi vẽ lại.</item>
    /// <item>Chữ (Riêng) / nút gạt / đầu / dáng leader → thiết lập của ghi chú trong bộ (<see cref="RoomDeploy.Notes"/>) + áp thẳng lên Multileader đang chọn (giữ chỗ đã kéo).</item>
    /// </list>
    /// Một lệnh = một bước UNDO; vẽ lại bộ, chọn lại ghi chú để mini panel giữ nguyên.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.RoomDeployNote, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void RoomDeployNoteCommand()
        {
            Run("sửa ghi chú vật liệu", (doc, ed, service) =>
            {
                DeployNotePanelHost? panel = ProjectRuntime.NotePanel;
                List<DeployNotePatch> patches = panel?.TakePending() ?? new List<DeployNotePatch>();
                if (panel is null || patches.Count == 0 || !ReferenceEquals(panel.Owner, doc))
                {
                    ed.WriteMessage("\nTP-Arch: bấm chọn một ghi chú vật liệu trên mặt cắt rồi sửa ở mini panel.");
                    return;
                }

                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var warnings = new List<string>();
                DeployNotePatch last = patches[patches.Count - 1];

                // 1. Chữ đồng bộ → ô hoàn thiện của phòng (dịch vụ phòng tự mở giao dịch, vẽ lại tag) — trước khi vẽ lại bộ.
                foreach (DeployNotePatch patch in patches.Where(p => p.Text != null && !p.OwnMode && p.Own != true))
                {
                    SaveRoomFinish(db, project, settings, patch, warnings);
                }

                // 2. Thiết lập ghi chú + áp lên Multileader + vẽ lại bộ.
                ObjectId selected = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    (ObjectId Id, RoomDeploy Deploy) target = ViewReader.All(tr, db).RoomDeploys.FirstOrDefault(d => d.Id.Handle.Value == last.Anchor);
                    if (target.Deploy is null)
                    {
                        return ObjectId.Null;
                    }

                    RoomDeploy deploy = target.Deploy;
                    string baseKey = last.View + "/N/" + last.Kind;
                    (ObjectId textId, ObjectId leaderId) = NoteParts(tr, db, deploy, baseKey);
                    foreach (DeployNotePatch patch in patches.Where(p => p.Anchor == last.Anchor && p.View == last.View && p.Kind == last.Kind)) // chỉ ghi chú đang sửa
                    {
                        DeployNoteSetting setting = deploy.NoteOrNew(patch.View, patch.Kind);
                        string? text = patch.Text;
                        if (patch.Own == false)
                        {
                            setting.Text = string.Empty; // về đồng bộ: chữ = ô hoàn thiện của phòng
                            text = renderer.ReadRoom(deploy.RoomId) is Room room ? RoomFinish(room, patch.Kind) : null;
                        }
                        else if (patch.Own == true || (patch.Text != null && patch.OwnMode))
                        {
                            setting.Text = (patch.Text ?? string.Empty).Trim();
                        }

                        setting.Arrow = patch.Arrow ?? setting.Arrow;
                        setting.Shape = patch.Shape ?? setting.Shape;
                        try
                        {
                            renderer.ApplyNoteEdit(textId, leaderId, string.IsNullOrWhiteSpace(text) ? null : text, patch.Arrow, patch.Shape);
                        }
                        catch (Autodesk.AutoCAD.Runtime.Exception ex)
                        {
                            ProjectRuntime.Logger?.Error("Không áp được thay đổi lên ghi chú.", ex);
                            warnings.Add("Ghi chú: chưa áp được lên Multileader đang chọn (" + ex.Message + ") — thiết lập vẫn lưu, ⟳ để vẽ lại.");
                        }
                    }

                    deploy.Notes.RemoveAll(n => n.Text.Length == 0 && n.Arrow.Length == 0 && n.Shape.Length == 0);
                    renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(target.Id, OpenMode.ForWrite, false, true), deploy);
                    warnings.AddRange(renderer.Warnings.Distinct());

                    // Chọn lại chữ ghi chú vừa sửa (đã sửa tay → giữ handle; vẽ lại mới → tìm theo khóa) để mini panel giữ nguyên.
                    return NoteParts(tr, db, deploy, baseKey).Text;
                });

                DeploySheetSync.Sync(db);
                if (!selected.IsNull)
                {
                    ed.SetImpliedSelection(new[] { selected });
                }

                TPArch.UI.Feedback.Toasts.Success("Đã cập nhật ghi chú", "deploy.note");
                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>Chữ + leader của một ghi chú (khóa "&lt;hình&gt;/N/&lt;loại&gt;" + "/T" / "/L") trong các nét của bộ.</summary>
        private static (ObjectId Text, ObjectId Leader) NoteParts(Transaction tr, Database db, RoomDeploy deploy, string baseKey)
        {
            ObjectId text = ObjectId.Null;
            ObjectId leader = ObjectId.Null;
            foreach (long handle in deploy.Handles)
            {
                if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                    || !(DeployRepresentation.Read(entity) is DeployTag tag))
                {
                    continue;
                }

                if (tag.Key == baseKey + "/T" && entity is DBText)
                {
                    text = id;
                }
                else if (tag.Key == baseKey + "/L" && entity is Leader)
                {
                    leader = id;
                }
            }

            return (text, leader);
        }

        /// <summary>Ô hoàn thiện của phòng theo loại ghi chú.</summary>
        private static string RoomFinish(Room room, string kind) =>
            kind == RoomDeployRules.NoteCeiling ? room.CeilingFinish ?? string.Empty
            : kind == RoomDeployRules.NoteFloor ? room.FloorFinish ?? string.Empty
            : room.WallFinish ?? string.Empty;

        /// <summary>Chữ đồng bộ → ô hoàn thiện của phòng (dịch vụ phòng của module Nội thất, ngoài giao dịch).</summary>
        private static void SaveRoomFinish(Database db, ProjectModel project, ProjectSettings settings, DeployNotePatch patch, List<string> warnings)
        {
            IRoomBuilder? rooms = ProjectRuntime.Host?.GetService<IRoomBuilder>();
            if (rooms is null)
            {
                warnings.Add("Chưa có module Nội thất — không ghi được ô hoàn thiện của phòng.");
                return;
            }

            Room? room = db.Run(tr =>
            {
                (ObjectId Id, RoomDeploy Deploy) target = ViewReader.All(tr, db).RoomDeploys.FirstOrDefault(d => d.Id.Handle.Value == patch.Anchor);
                return target.Deploy is null ? null : new ViewRenderer(tr, db, settings, project).ReadRoom(target.Deploy.RoomId);
            });
            if (room is null)
            {
                return;
            }

            string text = (patch.Text ?? string.Empty).Trim();
            if (patch.Kind == RoomDeployRules.NoteCeiling)
            {
                room.CeilingFinish = text;
            }
            else if (patch.Kind == RoomDeployRules.NoteFloor)
            {
                room.FloorFinish = text;
            }
            else
            {
                room.WallFinish = text;
            }

            if (!rooms.SaveRoom(room, out string error))
            {
                warnings.Add("Không ghi được ô hoàn thiện của phòng: " + error);
            }
        }
    }
}
