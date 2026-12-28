using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Abstractions;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls
{
    /// <summary>
    /// Đối tượng dùng chung giữa module, tab và lệnh (AutoCAD tự tạo instance lớp lệnh nên lệnh lấy dịch vụ ở đây).
    /// Gán trong <see cref="WallsModule.Initialize"/>.
    /// </summary>
    internal static class WallsRuntime
    {
        public static ISettingsService Settings { get; set; } = new FallbackSettingsService();

        public static ITpaLogger? Logger { get; set; }

        /// <summary>Host — lấy dịch vụ module khác lúc chạy lệnh (vd. <c>IGroupBlockEditor</c>: tự mở block tầng, ADR-0022 B3).</summary>
        public static ITpaHost? Host { get; set; }

        public static WallEditSession Session { get; } = new WallEditSession();

        private static bool _autoJoin = TPArch.UI.State.ToolState.GetFlag("walls.autoJoin", true);

        /// <summary>Tự trim giao sau Vẽ / Line→Tường / Cập nhật / Xóa / Vẽ lại tường (spec wall-joins.md). Nhớ trên máy (nguyên tắc 22).</summary>
        public static bool AutoJoin
        {
            get => _autoJoin;
            set
            {
                _autoJoin = value;
                TPArch.UI.State.ToolState.SetFlag("walls.autoJoin", value);
            }
        }

        /// <summary>
        /// Cài đặt cho một tường đã vẽ: tường gắn tầng (khung công trình) → cao độ của TẦNG ĐÓ (không phải tầng đang vẽ);
        /// tường cũ / tầng đã xóa → <paramref name="current"/>. <paramref name="cache"/> (tùy chọn) tránh đọc lại khi duyệt nhiều tường.
        /// </summary>
        public static ProjectSettings SettingsFor(Wall wall, ProjectSettings current, System.Collections.Generic.IDictionary<string, ProjectSettings?>? cache = null)
        {
            if (wall is null || string.IsNullOrEmpty(wall.LevelId) || !(Settings is LevelAwareSettings levels))
            {
                return current;
            }

            if (cache != null && cache.TryGetValue(wall.LevelId, out ProjectSettings? hit))
            {
                return hit ?? current;
            }

            ProjectSettings? found = levels.GetForLevel(wall.LevelId);
            if (cache != null)
            {
                cache[wall.LevelId] = found;
            }

            return found ?? current;
        }

        /// <summary>Bộ kiểu tường của bản vẽ đang mở (R2a). Gán trong <see cref="WallsModule.Initialize"/>.</summary>
        public static WallTypeStore? Types { get; set; }

        /// <summary>Thông số đặt tường khi vẽ: Vẽ từ, lệch, cao (R2b — mini panel, nhớ trên máy).</summary>
        public static WallDrawState Draw { get; } = new WallDrawState();

        /// <summary>Mini panel tường (vẽ / sửa). Gán trong <see cref="WallsModule.Initialize"/>.</summary>
        public static WallQuickPanelHost? Panel { get; set; }

        /// <summary>Thay đổi vừa làm trên mini panel sửa tường, chờ lệnh TPA_WALL_QUICKEDIT.</summary>
        public static WallQuickPatch? PendingPatch { get; set; }

        private static double _snapStep = System.Math.Max(0, TPArch.UI.State.ToolState.GetNumber("walls.snapStep", 10));

        /// <summary>Bước nhảy khi kéo tường / cửa (mm, 0 = tắt) — chọn trên mini panel, nhớ trên máy (R2f, nguyên tắc 22).</summary>
        public static double SnapStep
        {
            get => _snapStep;
            set
            {
                double step = value < 0 ? 0 : value;
                if (System.Math.Abs(step - _snapStep) > 1e-9)
                {
                    _snapStep = step;
                    TPArch.UI.State.ToolState.SetNumber("walls.snapStep", step);
                    SnapStepChanged?.Invoke(null, System.EventArgs.Empty);
                }
            }
        }

        public static event System.EventHandler? SnapStepChanged;

        /// <summary>Đặt cửa: bản lề sát nách gần (spec door-free-place câu 3) — gạt trên mini panel, nhớ trên máy.</summary>
        public static bool DoorHingeNear
        {
            get => TPArch.UI.State.ToolState.GetFlag("walls.door.hingeNear", true);
            set => TPArch.UI.State.ToolState.SetFlag("walls.door.hingeNear", value);
        }

        /// <summary>Đặt cửa: hút vào giữa khoảng trống (EQ — phím G / ô trên mini panel), nhớ trên máy.</summary>
        public static bool DoorCenterSnap
        {
            get => TPArch.UI.State.ToolState.GetFlag("walls.door.center", true);
            set => TPArch.UI.State.ToolState.SetFlag("walls.door.center", value);
        }

        /// <summary>Đặt cửa: hút mép cửa cách nách gần (mm, 0 = tắt — spec door-free-place câu 5), ▸ Nâng cao, nhớ trên máy.</summary>
        public static double DoorNachOffset
        {
            get => System.Math.Max(0, TPArch.UI.State.ToolState.GetNumber("walls.door.nachOffset", 100));
            set => TPArch.UI.State.ToolState.SetNumber("walls.door.nachOffset", System.Math.Max(0, value));
        }

        /// <summary>Đặt cửa ở chỗ trống: số lần xoay 90° (0–3) lần trước — phím R, nhớ trên máy (spec door-free-place phần 3).</summary>
        public static int DoorStandingTurn
        {
            get => (((int)TPArch.UI.State.ToolState.GetNumber("walls.door.standingTurn", 0) % 4) + 4) % 4;
            set => TPArch.UI.State.ToolState.SetNumber("walls.door.standingTurn", ((value % 4) + 4) % 4);
        }

        /// <summary>Id kiểu cửa dùng gần đây (mới nhất trước) — hàng 5 ô mã + phím 1–5 (spec door-free-place câu 4).</summary>
        public static List<string> DoorRecent() =>
            TPArch.Core.Settings.RecentList.Parse(TPArch.UI.State.ToolState.GetString("walls.door.recent", string.Empty));

        /// <summary>Đưa kiểu cửa vừa đặt lên đầu danh sách gần đây.</summary>
        public static void TouchDoorType(string? typeId)
        {
            if (!string.IsNullOrEmpty(typeId))
            {
                TPArch.UI.State.ToolState.SetString(
                    "walls.door.recent", TPArch.Core.Settings.RecentList.Format(TPArch.Core.Settings.RecentList.Touch(DoorRecent(), typeId!, 12)));
            }
        }

        /// <summary>5 kiểu cửa của hàng ô gần đây (mới dùng trước, thiếu thì thêm theo bảng Mã cửa).</summary>
        public static List<DoorType> RecentDoorTypes() =>
            TPArch.Core.Settings.RecentList.Pick(DoorTypes?.Types ?? (IReadOnlyList<DoorType>)System.Array.Empty<DoorType>(), DoorRecent(), t => t.Id, 5);

        /// <summary>Id kiểu tường dùng gần đây (mới nhất trước) — hàng ô kiểu của bảng nhỏ trên mặt cắt; chọn kiểu là nhớ.</summary>
        public static List<string> WallRecent() => TPArch.Core.Settings.RecentList.Parse(TPArch.UI.State.ToolState.GetString("walls.type.recent", string.Empty));

        public static void TouchWallType(string typeId) => TPArch.UI.State.ToolState.SetString(
            "walls.type.recent", TPArch.Core.Settings.RecentList.Format(TPArch.Core.Settings.RecentList.Touch(WallRecent(), typeId)));

        /// <summary>Bộ kiểu cửa của bản vẽ đang mở (R2c).</summary>
        public static DoorTypeStore? DoorTypes { get; set; }

        /// <summary>Mini panel cửa (đặt / sửa).</summary>
        public static DoorQuickPanelHost? DoorPanel { get; set; }

        /// <summary>Mini panel nét thấy chuẩn hóa từ đối tác (01/12).</summary>
        public static SeenPanelHost? SeenPanel { get; set; }

        /// <summary>Mini panel hốc tường (đặt / sửa — spec walls/niche.md).</summary>
        public static NichePanelHost? NichePanel { get; set; }

        /// <summary>Thay đổi trên mini panel cửa, chờ lệnh TPA_OPENING_QUICKEDIT.</summary>
        public static DoorQuickPatch? PendingDoorPatch { get; set; }

        /// <summary>Ô mẫu cửa vừa bấm trên mini panel cửa (lệnh <c>TPA_OPENING_SAMPLE</c> lấy một lần).</summary>
        public static DoorSampleRequest? PendingDoorSample { get; set; }

        /// <summary>Nút "Dời cửa" trên mini panel: cửa cần dời (handle tường, id cửa) — TPA_OPENING_EDIT không hỏi bấm chọn nữa.</summary>
        public static (long WallHandle, string OpeningId)? PendingDoorMove { get; set; }

        /// <summary>Ô mẫu vừa kéo ra khỏi mini panel cửa ("mb" / "md" / "mc" — 14/12): lệnh <c>TPA_DOOR_DRAG</c> lấy một lần.</summary>
        public static string? PendingDoorDrag { get; set; }

        /// <summary>Bộ thông số vẽ: kiểu tường đang chọn (vật liệu, dày, hatch, trát) + Vẽ từ / lệch / cao của mini panel.</summary>
        public static WallTemplate CurrentTemplate(ProjectSettings settings)
        {
            WallTemplate template = WallTemplate.FromSettings(settings);
            WallType? type = Types?.Current;
            if (type != null)
            {
                WallTypeRules.ApplyTo(type, template);
            }

            Draw.ApplyTo(template);
            return template;
        }

        /// <summary>
        /// Thông số cửa mặc định: lần đặt / sửa trước (bảng "Thông tin cửa"); chưa có → loại cửa đầu tiên trong Cài đặt,
        /// kích thước mặc định theo kiểu. (Tab không còn ô nhập cửa — mọi thông số nhập ở bảng nhỏ.)
        /// </summary>
        public static OpeningTemplate CurrentOpening(ProjectSettings settings)
        {
            OpeningTemplate? last = Session.LastOpening;
            if (last != null)
            {
                return last.Clone();
            }

            DoorTypeDefinition? first = settings.DoorTypes.FirstOrDefault();
            return OpeningTemplate.DefaultFor(first?.Id ?? string.Empty, first?.Symbol ?? DoorSymbol.Door1);
        }

        /// <summary>Thư viện model cửa của người dùng (%AppData%\TPArch\DoorLibrary).</summary>
        public static DoorLibraryStore Library { get; } = new DoorLibraryStore();

        /// <summary>
        /// Giá trị ban đầu của bảng "Thông tin cửa": loại / B / H / đáy từ tab, kiểu / tên / bản lề / hướng mở nhớ từ lần trước.
        /// </summary>
        public static OpeningTemplate DialogInitial(ProjectSettings settings)
        {
            OpeningTemplate result = CurrentOpening(settings).Clone();
            OpeningTemplate? last = Session.LastOpening;
            if (last != null)
            {
                result.HingeOnViewerLeft = last.HingeOnViewerLeft;
                result.OpenTowardCursor = last.OpenTowardCursor;
                if (last.DoorTypeId == result.DoorTypeId)
                {
                    result.Symbol = last.Symbol;
                    result.Name = last.Name;
                }
            }

            if (result.Name.Length == 0)
            {
                result.Name = settings.FindDoorType(result.DoorTypeId)?.Code ?? string.Empty;
            }

            return result;
        }

        /// <summary>Kiểu ký hiệu hiệu lực của thông số cửa (kiểu riêng, hoặc theo loại).</summary>
        public static string SymbolOf(ProjectSettings settings, OpeningTemplate template) =>
            DoorSymbol.IsValid(template.Symbol) ? template.Symbol : SymbolOf(settings, template.DoorTypeId);

        public static string CurrentPlacement() => Session.PlacementProvider?.Invoke() ?? OpeningPlacement.Center;

        /// <summary>Kiểu ký hiệu của một loại cửa (loại không còn trong Cài đặt → đoán theo id).</summary>
        public static string SymbolOf(ProjectSettings settings, string doorTypeId) =>
            settings.FindDoorType(doorTypeId)?.Symbol ?? DoorSymbol.Guess(doorTypeId);
    }
}
