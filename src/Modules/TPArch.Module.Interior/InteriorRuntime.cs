using System;
using System.Collections.Generic;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Interior.Services;
using TPArch.UI.State;

namespace TPArch.Module.Interior
{
    /// <summary>Dịch vụ dùng chung cho lệnh / panel. Gán trong <see cref="InteriorModule.Initialize"/>.</summary>
    internal static class InteriorRuntime
    {
        public static ISettingsService? Settings { get; set; }

        public static IProjectService? Project { get; set; }

        public static ITpaLogger? Logger { get; set; }

        /// <summary>Host — lấy dịch vụ module khác lúc chạy lệnh (vd. <c>IGroupBlockEditor</c>: tự mở block tầng, ADR-0022 B3).</summary>
        public static ITpaHost? Host { get; set; }

        public static RoomQuickPanelHost? Panel { get; set; }

        /// <summary>Thay đổi chờ lệnh TPA_ROOM_QUICKEDIT.</summary>
        public static RoomQuickPatch? PendingPatch { get; set; }

        public static FurnitureQuickPanelHost? FurniturePanel { get; set; }

        /// <summary>Mini panel chỉ trần (spec interior/ceiling-molding.md).</summary>
        public static MoldingPanelHost? MoldingPanel { get; set; }

        /// <summary>Mini panel len chân tường (spec interior/skirting.md) — cùng lớp với panel chỉ trần, chỗ = sàn.</summary>
        public static MoldingPanelHost? SkirtingPanel { get; set; }

        /// <summary>Số đo ảo của món đồ đang chọn (Tab gõ số).</summary>
        public static FurnitureDimsHost? FurnitureDims { get; set; }

        /// <summary>Thay đổi chờ lệnh TPA_FURNITURE_QUICKEDIT.</summary>
        public static FurnitureQuickPatch? PendingFurniturePatch { get; set; }

        private static FurnitureChoice? _currentFurniture = LoadFurniture();

        /// <summary>Đồ đang chọn để đặt: khóa lựa chọn + kích thước — nhớ trên máy (nguyên tắc 22; chỉ Id / rộng / sâu có nghĩa với bản nạp lại).</summary>
        public static FurnitureChoice? CurrentFurniture
        {
            get => _currentFurniture;
            set
            {
                _currentFurniture = value;
                if (value != null)
                {
                    ToolState.SetString("interior.furniture.id", value.Id);
                    ToolState.SetNumber("interior.furniture.width", value.Width);
                    ToolState.SetNumber("interior.furniture.depth", value.Depth);
                }
            }
        }

        /// <summary>Đồ dùng gần đây (khóa lựa chọn, mới nhất trước) — 5 ô hình trên mini panel, phím 1–5.</summary>
        public static List<string> RecentFurniture => RecentList.Parse(ToolState.GetString("interior.furniture.recent"));

        public static void TouchFurniture(string id) => ToolState.SetString("interior.furniture.recent", RecentList.Format(RecentList.Touch(RecentFurniture, id)));

        /// <summary>Đặt đồ: áp tường (tắt = Tự do).</summary>
        public static bool FurnitureSnap
        {
            get => ToolState.GetFlag("interior.furniture.snap", true);
            set => ToolState.SetFlag("interior.furniture.snap", value);
        }

        /// <summary>Đặt đồ: bước làm tròn khoảng cách (mm, 0 = tắt). Chưa chọn riêng → theo bước của tường / cửa.</summary>
        public static double FurnitureStep
        {
            get => ToolState.GetNumber("interior.furniture.step", ToolState.GetNumber("walls.snapStep", 10));
            set => ToolState.SetNumber("interior.furniture.step", value < 0 ? 0 : value);
        }

        /// <summary>Đặt đồ ở chỗ trống: số lần xoay 90° (phím R).</summary>
        public static int FurnitureTurn
        {
            get => (int)ToolState.GetNumber("interior.furniture.turn", 0);
            set => ToolState.SetNumber("interior.furniture.turn", ((value % 4) + 4) % 4);
        }

        /// <summary>Đặt đồ: đang lật gương trái ↔ phải (phím F).</summary>
        public static bool FurnitureMirrored
        {
            get => ToolState.GetFlag("interior.furniture.mirror", false);
            set => ToolState.SetFlag("interior.furniture.mirror", value);
        }

        private static FurnitureChoice? LoadFurniture()
        {
            string id = ToolState.GetString("interior.furniture.id");
            int colon = id.IndexOf(':');
            if (colon <= 0)
            {
                return null;
            }

            return new FurnitureChoice(id.Substring(0, colon), id.Substring(colon + 1), string.Empty, string.Empty,
                ToolState.GetNumber("interior.furniture.width", 0), ToolState.GetNumber("interior.furniture.depth", 0));
        }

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

    /// <summary>Giá trị cho phòng mới — nhớ trên máy (nguyên tắc 22).</summary>
    internal sealed class RoomDefaults
    {
        public string Name
        {
            get => ToolState.GetString("interior.room.name", "Phòng ngủ");
            set => ToolState.SetString("interior.room.name", value);
        }

        public string FloorFinish
        {
            get => ToolState.GetString("interior.room.floor", "Gạch 600×600");
            set => ToolState.SetString("interior.room.floor", value);
        }

        public string WallFinish
        {
            get => ToolState.GetString("interior.room.wall", "Sơn nước");
            set => ToolState.SetString("interior.room.wall", value);
        }

        public string CeilingFinish
        {
            get => ToolState.GetString("interior.room.ceiling", "Trần thạch cao");
            set => ToolState.SetString("interior.room.ceiling", value);
        }
    }
}
