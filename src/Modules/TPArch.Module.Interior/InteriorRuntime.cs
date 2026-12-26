using System;
using System.Collections.Generic;
using TPArch.Core.Abstractions;
using TPArch.Core.Interior;
using TPArch.Core.Palette;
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

        /// <summary>Món (handle) vừa bấm tay nắm giữa — chờ lệnh TPA_FURNITURE_MOVE.</summary>
        public static long PendingFurnitureMove { get; set; }

        /// <summary>Hình thu nhỏ của một block trong bản vẽ (tên block) — <see cref="FurnitureLibrary.BlockPicture"/>.</summary>
        public static Func<string, FurnitureModel?>? BlockPicture { get; set; }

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
                    ToolState.SetNumber("interior.furniture.height", value.Height);
                    ToolState.SetNumber("interior.furniture.elevation", value.Elevation);
                    ToolState.SetNumber("interior.furniture.clear", value.Clear);
                    ToolState.SetNumber("interior.furniture.middle", value.Middle);
                }
            }
        }

        /// <summary>Đồ dùng gần đây (khóa lựa chọn, mới nhất trước) — 5 ô hình trên mini panel, phím 1–5.</summary>
        public static List<string> RecentFurniture => RecentList.Parse(ToolState.GetString("interior.furniture.recent"));

        public static void TouchFurniture(string id) => ToolState.SetString("interior.furniture.recent", RecentList.Format(RecentList.Touch(RecentFurniture, id)));

        /// <summary>Phòng đang mở trong thư viện đồ.</summary>
        public static string FurnitureRoom
        {
            get => ToolState.GetString("interior.furniture.room", FurnitureRooms.Bedroom);
            set => ToolState.SetString("interior.furniture.room", value);
        }

        /// <summary>Chủ đề đang chọn của từng phòng (rỗng = tất cả).</summary>
        public static string FurnitureTopic(string room) => ToolState.GetString("interior.furniture.topic." + room);

        public static void SetFurnitureTopic(string room, string topic) => ToolState.SetString("interior.furniture.topic." + room, topic);

        /// <summary>Các món đã tích để Đặt lần lượt, nhớ theo phòng (thứ tự tích).</summary>
        public static List<string> FurnitureTicks(string room) => RecentList.Parse(ToolState.GetString("interior.furniture.tick." + room));

        public static void SetFurnitureTicks(string room, IEnumerable<string> ids) => ToolState.SetString("interior.furniture.tick." + room, RecentList.Format(ids));

        /// <summary>Ghim: giữ khối Thư viện mở sau khi bấm món.</summary>
        public static bool FurnitureLibraryPinned
        {
            get => ToolState.GetFlag("interior.furniture.pin", false);
            set => ToolState.SetFlag("interior.furniture.pin", value);
        }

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

        /// <summary>Mặt đang dùng khi đặt đồ trên mặt cắt / mặt đứng (mỗi hình nhớ riêng): mặt đứng hoặc mặt bên.</summary>
        public static FurnitureView FurnitureFace(string view) =>
            ToolState.GetString("interior.furniture.face." + DrawViews.Normalize(view)) == nameof(FurnitureView.Side) ? FurnitureView.Side : FurnitureView.Front;

        public static void SetFurnitureFace(string view, FurnitureView face) => ToolState.SetString("interior.furniture.face." + DrawViews.Normalize(view), face.ToString());

        /// <summary>Hình dùng lần trước ngoài mặt bằng: đang đặt trên mặt bằng mà chọn Mặt đứng / Mặt bên của món thì sang hình này.</summary>
        public static string FurnitureSheet
        {
            get => ToolState.GetString("interior.furniture.sheet") == DrawViews.Section ? DrawViews.Section : DrawViews.Elevation;
            set => ToolState.SetString("interior.furniture.sheet", value);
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
                ToolState.GetNumber("interior.furniture.width", 0), ToolState.GetNumber("interior.furniture.depth", 0))
            {
                Height = ToolState.GetNumber("interior.furniture.height", -1), // -1 = nhớ từ bản cũ, chưa có → theo mẫu
                Elevation = ToolState.GetNumber("interior.furniture.elevation", -1),
                Clear = ToolState.GetNumber("interior.furniture.clear", -1),
                Middle = ToolState.GetNumber("interior.furniture.middle", -1),
            };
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
