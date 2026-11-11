using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Block nhóm (ADR-0022, spec room-deploy "Workflow v3", chặng B2): TPA_GROUP_PACK đóng mặt bằng một tầng (bấm vào mặt bằng) thành 3 block có tên
    /// (Tường / Hệ trục / Vật dụng, gốc 1-A); TPA_GROUP_UNPACK trả về đối tượng rời. Mỗi lệnh = một bước UNDO.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        private const string GroupToast = "Block tầng";

        [CommandMethod(ProjectCommandNames.GroupPack)]
        public void GroupPackCommand()
        {
            Run("đóng block tầng", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                PromptPointResult picked = ed.GetPoint(new PromptPointOptions("\nBấm vào mặt bằng tầng cần đóng block"));
                if (picked.Status != PromptStatus.OK)
                {
                    return;
                }

                Point3d p = picked.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                string? problem = null;
                GroupPackResult? result = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    var hit = renderer.GridAt(new TPArch.Core.Geometry.Vector2(p.X, p.Y));
                    if (hit is null)
                    {
                        problem = "chỗ bấm không thuộc mặt bằng nào có lưới trục";
                        return null;
                    }

                    // Tầng: khung mặt bằng của lưới này; không có khung → tầng đang vẽ.
                    long gridHandle = hit.Value.Id.Handle.Value;
                    string? levelId = ViewReader.All(tr, db).Plans.Select(x => x.View).FirstOrDefault(v => v.GridHandle == gridHandle)?.LevelId
                        ?? project.CurrentLevelId;
                    BuildingLevel? level = project.Levels.FirstOrDefault(l => l.Id == levelId);
                    if (level is null)
                    {
                        problem = "chưa xác định được tầng của mặt bằng (tạo khung mặt bằng tầng hoặc chọn tầng đang vẽ)";
                        return null;
                    }

                    return GroupBlockPacker.Pack(tr, db, project, settings, hit.Value.Id, hit.Value.Grid, level);
                });

                if (problem != null)
                {
                    ed.WriteMessage($"\nTP-Arch: {problem}.");
                    TPArch.UI.Feedback.Toasts.Warning("Chưa đóng block — " + problem, GroupToast);
                    return;
                }

                if (result is null || result.Total == 0)
                {
                    ed.WriteMessage("\nTP-Arch: mặt bằng này không còn đối tượng rời nào để đóng block.");
                    TPArch.UI.Feedback.Toasts.Info("Không có đối tượng rời để đóng block", GroupToast);
                    return;
                }

                string names = string.Join(", ", result.Packed.Select(x => $"{x.Key} ({x.Value})"));
                ed.WriteMessage($"\nTP-Arch: đã đóng block tầng — {names}.");
                TPArch.UI.Feedback.Toasts.Success($"Đã đóng {result.Packed.Count} block tầng", GroupToast);
            });
        }

        [CommandMethod(ProjectCommandNames.GroupUnpack)]
        public void GroupUnpackCommand()
        {
            Run("trả block tầng", (doc, ed, service) =>
            {
                Database db = doc.Database;
                var options = new PromptEntityOptions("\nChọn block tầng cần tách");
                options.SetRejectMessage("\nChỉ chọn block tầng (block nhóm).");
                options.AddAllowedClass(typeof(BlockReference), false);
                PromptEntityResult picked = ed.GetEntity(options);
                if (picked.Status != PromptStatus.OK)
                {
                    return;
                }

                int count = db.Run(tr =>
                {
                    var reference = (BlockReference)tr.GetObject(picked.ObjectId, OpenMode.ForRead);
                    return GroupBlockPacker.Unpack(tr, db, reference.BlockTableRecord);
                });

                if (count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: đối tượng chọn không phải block tầng.");
                    TPArch.UI.Feedback.Toasts.Warning("Không phải block tầng", GroupToast);
                    return;
                }

                ed.WriteMessage($"\nTP-Arch: đã tách {count} đối tượng khỏi block tầng.");
                TPArch.UI.Feedback.Toasts.Success($"Đã tách {count} đối tượng khỏi block tầng", GroupToast);
            });
        }
    }
}
