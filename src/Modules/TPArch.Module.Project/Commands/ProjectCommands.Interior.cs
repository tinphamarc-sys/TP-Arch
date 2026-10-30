using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// TPA_INTERIOR_ELEVATION — khai triển nội thất (chặng M8, spec docs/specs/model3d/README.md): bấm trong một phòng → bấm điểm đặt → mỗi mặt tường đủ dài
    /// của phòng một khung (A, B, C…) xếp thành hàng; ⟳ vẽ lại theo mô hình.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.InteriorElevation, CommandFlags.Modal)]
        public void InteriorElevationCommand()
        {
            Run("tạo khai triển nội thất", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                ProjectModel project = service.GetCurrent();
                PromptPointResult inside = ed.GetPoint("\nBấm vào trong phòng cần khai triển (phòng đã đặt bằng tab Nội thất): ");
                if (inside.Status != PromptStatus.OK)
                {
                    return;
                }

                Point3d p = inside.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                (Room? room, long handle) = db.Run(tr => new ViewRenderer(tr, db, settings, project).RoomAt(new Vector2(p.X, p.Y)));
                if (room is null)
                {
                    ed.WriteMessage("\nTP-Arch: chỗ bấm không thuộc phòng nào — đặt phòng trước (tab Nội thất › Phòng).");
                    return;
                }

                List<(int Edge, Vector2 A, Vector2 B)> faces = InteriorElevationRules.Faces(room);
                if (faces.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: phòng không có mặt tường đủ dài để khai triển.");
                    return;
                }

                PromptPointResult place = ed.GetPoint($"\nĐiểm đặt khai triển (góc dưới trái mặt A; {faces.Count} mặt xếp sang phải): ");
                if (place.Status != PromptStatus.OK)
                {
                    return;
                }

                Point3d origin = place.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                double gap = Math.Max(3000, SettingsRules.TextHeight(settings) * 20);
                var warnings = new List<string>();
                int created = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    double x = origin.X;
                    int count = 0;
                    for (int i = 0; i < faces.Count; i++)
                    {
                        var view = new InteriorElevation
                        {
                            RoomId = room.Id,
                            RoomHandle = handle,
                            Edge = faces[i].Edge,
                            Name = InteriorElevationRules.FaceName(i),
                            Scale = settings.DrawingScale,
                        };
                        renderer.CreateInteriorElevation(view, new Point3d(x, origin.Y, 0));
                        x += faces[i].A.DistanceTo(faces[i].B) + gap;
                        count++;
                    }

                    warnings.AddRange(renderer.Warnings);
                    return count;
                });

                PrintWarnings(ed, warnings);
                ed.WriteMessage($"\nTP-Arch: đã tạo {created} khai triển của {(room.Number + " " + room.Name).Trim()} — sửa phòng / tường / cửa / đồ / hoàn thiện rồi ⟳ là khai triển vẽ lại.");
            });
        }
    }
}
