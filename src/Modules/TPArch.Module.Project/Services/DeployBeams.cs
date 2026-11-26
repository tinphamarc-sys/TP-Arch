using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Dầm tự thêm cho bộ triển khai phòng (24/11 — người dùng: "Thiếu dầm, nếu bản vẽ chưa thiết lập dầm thì vẫn phải tự động thêm cấu kiện dầm"; chốt "Tạo dầm thật" + "Theo trục
    /// lưới"). Mỗi bộ chỉ xét MỘT lần (<see cref="RoomDeploy.AutoBeams"/>) — dầm người dùng xóa / sửa sau đó không bị thêm lại (AGENTS.md mục 29). Các phòng chưa xét của cùng
    /// một tầng xét CHUNG một lần (tầng chưa có dầm → dầm qua mọi phòng đó). Gọi trong lệnh, ngoài transaction; lỗi chỉ báo, không làm hỏng lệnh gọi.
    /// </summary>
    internal static class DeployBeams
    {
        /// <summary>Mọi bộ chưa xét dầm trong bản vẽ (⟳): thêm dầm cho tầng phòng nếu tầng chưa có dầm, ghi cờ vào bộ.</summary>
        public static void EnsureAll(Database db, ProjectModel project, ICollection<string> warnings)
        {
            IBeamBuilder? builder = ProjectRuntime.Host?.GetService<IBeamBuilder>();
            if (builder is null)
            {
                return;
            }

            try
            {
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                List<(ObjectId Id, RoomDeploy Deploy, List<Vector2> Area, double Margin, string Level)> todo = db.Run(tr =>
                {
                    var list = new List<(ObjectId, RoomDeploy, List<Vector2>, double, string)>();
                    List<(ObjectId Id, RoomDeploy Deploy)> deploys = ViewReader.All(tr, db).RoomDeploys.Where(d => !d.Deploy.AutoBeams).ToList();
                    if (deploys.Count == 0)
                    {
                        return list;
                    }

                    var renderer = new ViewRenderer(tr, db, settings, project);
                    foreach ((ObjectId id, RoomDeploy deploy) in deploys)
                    {
                        if (renderer.ReadDeploySource(deploy) is RoomDeploySource source && source.Input.Room.Points.Count >= 3)
                        {
                            list.Add((id, deploy, source.Input.Room.Points.ToList(), source.Input.WallMargin, source.Input.Room.LevelId ?? string.Empty));
                        }
                    }

                    return list;
                });

                foreach (IGrouping<string, (ObjectId Id, RoomDeploy Deploy, List<Vector2> Area, double Margin, string Level)> level in todo.GroupBy(x => x.Level))
                {
                    var items = level.ToList();
                    if (!Ensure(builder, items.Select(x => (IReadOnlyList<Vector2>)x.Area).ToList(), items.Max(x => x.Margin), level.Key, warnings))
                    {
                        continue;
                    }

                    db.Run(tr =>
                    {
                        foreach ((ObjectId id, RoomDeploy deploy, _, _, _) in items)
                        {
                            deploy.AutoBeams = true;
                            EnvelopeStore.Write(tr, tr.GetObject(id, OpenMode.ForWrite), RoomDeployStorage.Serializer.Wrap(deploy));
                        }
                    });
                }
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Không xét được dầm tự động cho bộ triển khai.", ex);
                warnings.Add("Chưa xét được dầm tự động — " + ex.Message);
            }
        }

        /// <summary>Phòng của một tầng: gọi dịch vụ dầm, báo kết quả. true = đã xét xong (ghi cờ); false = lỗi / chưa xét được lúc này (lần ⟳ sau thử lại).</summary>
        public static bool Ensure(IBeamBuilder builder, IReadOnlyList<IReadOnlyList<Vector2>> areas, double margin, string levelId, ICollection<string> warnings)
        {
            int added = builder.AddGridBeams(levelId, areas, margin, out string error);
            if (added == BeamBuilderResults.NotNow)
            {
                return false;
            }

            if (added < 0)
            {
                warnings.Add("Chưa thêm được dầm tự động — " + error);
                return false;
            }

            if (added > 0)
            {
                warnings.Add($"Tầng chưa có dầm — đã thêm {added} dầm 200×400 theo trục lưới qua phòng (sửa / xóa được như dầm thường).");
            }

            return true;
        }
    }
}
