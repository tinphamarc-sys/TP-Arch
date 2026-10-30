using TPArch.Core.Abstractions;

namespace TPArch.Module.Project
{
    /// <summary>Tên lệnh của module Công trình — nguồn duy nhất cho [CommandMethod], nút tab, nút ribbon.</summary>
    public static class ProjectCommandNames
    {
        public const string Save = "TPA_PROJECT_SAVE";          // Lưu khung công trình đang sửa trên tab vào bản vẽ (P2c)
        public const string LevelsForm = "TPA_LEVELS_FORM";     // Bảng thiết lập tầng & cao độ giữa màn hình (P2c)
        public const string LevelUp = "TPA_LEVEL_UP";           // Tầng đang vẽ lên một tầng (gõ được giữa lệnh: 'TPA_LEVEL_UP) (27/10)
        public const string LevelDown = "TPA_LEVEL_DOWN";       // Tầng đang vẽ xuống một tầng (27/10)
        public const string PackageExport = "TPA_PROJECT_EXPORT"; // Lưu hồ sơ dự án .tpaproj: mọi thiết lập + thư viện cá nhân (27/10)
        public const string PackageImport = "TPA_PROJECT_IMPORT"; // Nạp hồ sơ dự án .tpaproj vào bản vẽ / máy này (tự sao lưu trước) (27/10)
        public const string ResetDefaults = "TPA_PROJECT_RESET";  // ⚙ Tiêu chuẩn + kịch bản bản vẽ về mặc định của tool (tự sao lưu trước) (27/10)
        public const string PlanView = "TPA_PLAN_VIEW";          // Mặt bằng tầng: lưới + tên bản vẽ + cos sàn (P2c-3)
        public const string LevelMark = "TPA_LEVELMARK";        // Ghi ký hiệu cos gắn tầng (P2c-3)
        public const string LevelMarkNew = "TPA_LEVELMARK_NEW"; // Tạo ký hiệu cos từ nét vẽ → thư viện cá nhân (P2c-3)
        public const string Callout = "TPA_CALLOUT";            // Trích đoạn: khung vùng trên mặt bằng → bản phóng to (P2c-4)
        public const string SectionView = "TPA_SECTION_VIEW";   // Mặt cắt: đường cắt A-A → khung cos tầng + trục + cấu kiện bị cắt / phía sau (P2c-5, R5b)
        public const string SectionSymbol = "TPA_SECTION_SYMBOL"; // Gắn block động ký hiệu mặt cắt của công ty cho đường cắt (ADR-0011 I8d)
        public const string ElevationView = "TPA_ELEVATION_VIEW"; // Mặt đứng: đường nhìn ngoài công trình → hình chiếu tường / cột / dầm / sàn (R5b)
        public const string Model3dBuild = "TPA_3D_BUILD";      // Dựng / dựng lại mô hình 3D: tường, cột, dầm, sàn mọi tầng (R5c)
        public const string Model3dView = "TPA_3D_VIEW";        // Đổi góc nhìn: mặt bằng ↔ 3D ISO quanh mô hình (R5c)
        public const string Model3dWindow = "TPA_3D_WINDOW";    // Cửa sổ mô hình 3D riêng chạy song song bản vẽ: lọc, hộp cắt, chọn / sửa / kéo (chặng M, ADR-0014)
        public const string Model3dSelect = "TPA_3D_SELECT";    // Cửa sổ 3D gửi: chọn (+ zoom) đối tượng trong CAD (M4)
        public const string Model3dEdit = "TPA_3D_EDIT";        // Cửa sổ 3D gửi: áp một thay đổi / dời — qua bộ sửa của module hoặc MOVE (M4 / M5)
        public const string Model3dViewsSave = "TPA_3D_VIEWS_SAVE"; // Cửa sổ 3D gửi: lưu góc nhìn có tên vào bản vẽ (M3)
        public const string InteriorElevation = "TPA_INTERIOR_ELEVATION"; // Khai triển nội thất: bấm phòng → mỗi mặt tường một khung, tự cập nhật (M8)
        public const string DimAuto = "TPA_DIM_AUTO";           // Dim tự động mặt bằng: 3 lớp mỗi phía (chi tiết / trục / tổng), tự vẽ lại (R6b)
        public const string TagAuto = "TPA_TAG_AUTO";           // Tag tự động tường + cửa một lần (R6b; giao diện dùng TagWall / TagDoor)
        public const string TagWall = "TPA_TAG_WALL";           // Tag tường: mã kiểu tường trong khung, mỗi mặt tường liền một tag (tags-v2 T1)
        public const string TagDoor = "TPA_TAG_DOOR";           // Tag cửa: mã kiểu cửa phía không mở cánh (tags-v2 T1)
        public const string ScenarioView = "TPA_SCENARIO_VIEW"; // Bản vẽ theo kịch bản: chép mặt bằng tầng theo hạng mục, đặt vào khung (R5a)
        public const string ViewTemplates = "TPA_VIEW_TEMPLATES"; // Bảng kịch bản bản vẽ giữa màn hình (R5a)
        public const string ViewUpdate = TpaCommandNames.ViewUpdate;     // Cập nhật mọi khung mặt bằng + ký hiệu cos theo khung công trình (P2c-3)
        public const string SymbolSync = "TPA_SYMBOL_SYNC";         // Đồng bộ ký hiệu cos / tên bản vẽ sửa bằng lệnh AutoCAD — cả Model (ADR-0011 I7)
        public const string SymbolSyncAuto = "TPA_SYMBOL_SYNC_AUTO"; // Như trên, chỉ đối tượng vừa sửa trong phiên (EditSync tự gửi)
        public const string GridForm = TpaCommandNames.GridForm; // Bảng lưới trục chung (v2 từ G2) → cập nhật mọi block lưới (P2c)
        public const string GridFromCurves = "TPA_GRID_FROM_CURVES"; // Nét CAD → trục: chọn line / arc / pline → gợi ý nhóm → bảng lưới (G2)
        public const string GridCheck = "TPA_GRID_CHECK";       // Kiểm tra lưới chung: trùng tên, gần song song / trùng, nút sát, điểm gắn hỏng (G2)
        public const string GridAxis = "TPA_GRID_AXIS";         // Vẽ trục trên bản vẽ: song song cách / vuông góc / xoay quanh nút / đường / cung (G3)
        public const string GridAxisEdit = "TPA_GRID_AXIS_EDIT"; // Mini panel trục gửi: áp một thay đổi cho trục đang sửa (G3)
        public const string GridGripApply = "TPA_GRID_GRIPAPPLY"; // Grip thân / đầu trục vừa kéo → lưới chung (G3)
    }
}
