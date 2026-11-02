using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// TPA_ROOM_DEPLOY — Triển khai phòng (TK2, ADR-0015, spec docs/specs/project/room-deploy.md): chọn tag phòng (hoặc khung triển khai có sẵn để làm lại) →
    /// bấm chỗ đặt → khung <c>TPA_TK_PHONG_…</c> gồm mặt bằng phòng + 4 mặt đứng nội thất sinh từ mô hình chung. Sửa mô hình rồi ⟳ là bộ vẽ lại.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.RoomDeploy)]
        public void RoomDeployCommand()
        {
            Run("triển khai phòng", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var options = new PromptEntityOptions("\nChọn tag phòng (hoặc khung triển khai để làm lại): ");
                options.SetRejectMessage("\nChỉ chọn block.");
                options.AddAllowedClass(typeof(BlockReference), false);
                PromptEntityResult picked = ed.GetEntity(options);
                if (picked.Status != PromptStatus.OK)
                {
                    return;
                }

                (Room? room, RoomDeploy? existing) = db.Run(tr =>
                {
                    DataEnvelope? envelope = EnvelopeStore.Read(tr, tr.GetObject(picked.ObjectId, OpenMode.ForRead));
                    if (RoomDeployStorage.IsDeploy(envelope))
                    {
                        return ((Room?)null, (RoomDeploy?)RoomDeployStorage.Serializer.Unwrap(envelope!));
                    }

                    return (RoomStorage.IsRoom(envelope) ? RoomStorage.Serializer.Unwrap(envelope!) : null, (RoomDeploy?)null);
                });

                var warnings = new List<string>();
                ViewUpdater.Prepare(db, project, warnings);
                if (existing != null)
                {
                    bool done = db.Run(tr =>
                    {
                        var renderer = new ViewRenderer(tr, db, settings, project);
                        bool ok = renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(picked.ObjectId, OpenMode.ForWrite), existing);
                        warnings.AddRange(renderer.Warnings);
                        return ok;
                    });
                    ed.WriteMessage(done ? "\nTP-Arch: đã vẽ lại bộ triển khai phòng." : "\nTP-Arch: chưa vẽ lại được bộ triển khai.");
                    PrintWarnings(ed, warnings);
                    return;
                }

                if (room is null)
                {
                    ed.WriteMessage("\nTP-Arch: đối tượng chọn không phải tag phòng — đặt phòng trước (tab Nội thất › Phòng, hoặc Phòng từ polyline).");
                    return;
                }

                var deploy = new RoomDeploy { RoomId = room.Id };
                PromptPointResult point = ed.GetPoint(new PromptPointOptions("\nĐiểm đặt mặt bằng phòng (các mặt đứng xếp quanh): "));
                if (point.Status != PromptStatus.OK)
                {
                    return;
                }

                Point3d at = point.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                ObjectId id = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    ObjectId created = renderer.CreateRoomDeploy(deploy, at);
                    warnings.AddRange(renderer.Warnings);
                    return created;
                });

                ed.WriteMessage(id.IsNull
                    ? "\nTP-Arch: chưa triển khai được phòng."
                    : $"\nTP-Arch: đã triển khai {room.Number} {room.Name}: mặt bằng + {deploy.Elevations.Count(e => e.Enabled)} mặt đứng. Sửa phòng / tường / cửa rồi bấm ⟳ là bộ vẽ lại.");
                PrintWarnings(ed, warnings);
            });
        }
    }
}
