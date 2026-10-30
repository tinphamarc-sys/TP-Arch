using System;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Interior.Services;

namespace TPArch.Module.Interior
{
    /// <summary>Dịch vụ dùng chung cho lệnh / panel. Gán trong <see cref="InteriorModule.Initialize"/>.</summary>
    internal static class InteriorRuntime
    {
        /// <summary>Đối tượng cần sửa theo handle (cửa sổ 3D, chặng M4) — lệnh sửa nhanh dùng thay cho đối tượng đang chọn trên mini panel.</summary>
        public static System.Collections.Generic.IReadOnlyList<long>? ForcedHandles { get; set; }

        /// <summary>Lấy + xóa <see cref="ForcedHandles"/>.</summary>
        public static System.Collections.Generic.IReadOnlyList<long>? TakeForcedHandles()
        {
            System.Collections.Generic.IReadOnlyList<long>? handles = ForcedHandles;
            ForcedHandles = null;
            return handles;
        }

        public static ISettingsService? Settings { get; set; }

        public static IProjectService? Project { get; set; }

        public static ITpaLogger? Logger { get; set; }

        public static RoomQuickPanelHost? Panel { get; set; }

        /// <summary>Thay đổi chờ lệnh TPA_ROOM_QUICKEDIT.</summary>
        public static RoomQuickPatch? PendingPatch { get; set; }

        public static FurnitureQuickPanelHost? FurniturePanel { get; set; }

        /// <summary>Thay đổi chờ lệnh TPA_FURNITURE_QUICKEDIT.</summary>
        public static FurnitureQuickPatch? PendingFurniturePatch { get; set; }

        /// <summary>Đồ đang chọn để đặt (nhớ trong phiên): khóa lựa chọn + kích thước.</summary>
        public static FurnitureChoice? CurrentFurniture { get; set; }

        /// <summary>Tên / hoàn thiện dùng cho phòng mới (bảng nhỏ khi đặt phòng).</summary>
        public static RoomDefaults Defaults { get; } = new RoomDefaults();

        public static ProjectSettings CurrentSettings()
        {
            try
            {
                return Settings?.GetCurrent() ?? new ProjectSettings();
            }
            catch (Exception)
            {
                return new ProjectSettings();
            }
        }

        /// <summary>Tầng đang vẽ: id, tên, cos tầng, cos sàn tầng trên.</summary>
        public static (string Id, string Name, double Bottom, double Top) CurrentLevel()
        {
            try
            {
                ProjectModel? project = Project?.GetCurrent();
                BuildingLevel? level = project?.CurrentLevel;
                if (project != null && level != null)
                {
                    LevelSettings l = ProjectRules.ToLevelSettings(project, level);
                    return (level.Id, level.Name, l.WallBaseElevation, l.UpperSlabElevation);
                }
            }
            catch (Exception ex)
            {
                Logger?.Error("Không đọc được tầng đang vẽ — dùng cao độ ở Cài đặt.", ex);
            }

            LevelSettings levels = CurrentSettings().Levels;
            return (levels.LevelId ?? string.Empty, string.Empty, levels.WallBaseElevation, levels.UpperSlabElevation);
        }
    }

    /// <summary>Giá trị cho phòng mới (nhớ trong phiên).</summary>
    internal sealed class RoomDefaults
    {
        public string Name { get; set; } = "Phòng ngủ";

        public string FloorFinish { get; set; } = "Gạch 600×600";

        public string WallFinish { get; set; } = "Sơn nước";

        public string CeilingFinish { get; set; } = "Trần thạch cao";
    }
}
