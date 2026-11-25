using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Components;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// TPA_ROOM_DEPLOY_LINTEL — áp thay đổi từ mini panel lanh tô (R5, spec room-deploy câu 23): ghi thiết lập lanh tô của bản vẽ (NOD <see cref="LintelStorage.Key"/> — cùng chỗ
    /// bảng Lanh tô của tab Cấu kiện) rồi vẽ lại MỌI bộ triển khai. Một lệnh = một bước UNDO.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.RoomDeployLintel, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void RoomDeployLintelCommand()
        {
            Run("sửa lanh tô", (doc, ed, service) =>
            {
                DeployLintelPanelHost? panel = ProjectRuntime.LintelPanel;
                List<DeployLintelPatch> patches = panel?.TakePending() ?? new List<DeployLintelPatch>();
                if (panel is null || patches.Count == 0 || !ReferenceEquals(panel.Owner, doc))
                {
                    return;
                }

                if (BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                    TPArch.UI.Feedback.Toasts.Warning("Đang sửa block — đóng rồi đổi lại", "deploy.lintel");
                    return; // nét vẽ lại lúc REFEDIT / BEDIT lọt vào block đang sửa
                }

                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var warnings = new List<string>();
                var redrawn = new List<string>();
                LintelSettings? result = db.Run(tr =>
                {
                    DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, LintelStorage.Key);
                    LintelSettings lintel = envelope != null && string.Equals(envelope.Type, LintelStorage.DataType, StringComparison.Ordinal)
                        ? LintelStorage.Serializer.Unwrap(envelope)
                        : new LintelSettings();
                    bool changed = false;
                    foreach (DeployLintelPatch patch in patches)
                    {
                        changed |= LintelRules.Apply(lintel, patch.Enabled, patch.Height, patch.Bearing);
                    }

                    if (!changed)
                    {
                        return null;
                    }

                    EnvelopeStore.WriteNamed(tr, db, LintelStorage.Key, LintelStorage.Serializer.Wrap(lintel));
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    foreach ((ObjectId id, RoomDeploy deploy) in ViewReader.All(tr, db).RoomDeploys)
                    {
                        if (renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(id, OpenMode.ForWrite), deploy))
                        {
                            redrawn.Add(deploy.Id);
                        }
                    }

                    warnings.AddRange(renderer.Warnings.Distinct());
                    SectionMatchNotice.Show(renderer.SectionMismatches, warnings);
                    return lintel;
                });

                if (result is null)
                {
                    return;
                }

                DeploySheetSync.Sync(db, redrawn);
                // Bảng thống kê cấu kiện / tường đọc cùng thiết lập lanh tô → vẽ lại theo (một bước UNDO với lệnh này).
                EditSync.SendFollowUp(doc, "TPA_COMPONENT_SCHEDULE_UPDATE", false);
                EditSync.SendFollowUp(doc, "TPA_WALL_SCHEDULE_UPDATE", false);
                string text = result.Enabled ? $"Đã đổi lanh tô: cao {result.Height:0}, gối {result.Bearing:0} mm" : "Đã bỏ lanh tô";
                ed.WriteMessage("\nTP-Arch: " + text + (redrawn.Count > 0 ? $" — vẽ lại {redrawn.Count} bộ triển khai." : "."));
                if (warnings.Count > 0)
                {
                    TPArch.UI.Feedback.Toasts.Warning(text + " — " + warnings[0], "deploy.lintel");
                }
                else
                {
                    TPArch.UI.Feedback.Toasts.Success(text, "deploy.lintel");
                }
            });
        }
    }
}
