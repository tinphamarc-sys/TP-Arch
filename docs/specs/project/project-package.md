# Tab Dự án gọn lại + Hồ sơ dự án (.tpaproj) + Về mặc định (27/10)

Người dùng gửi ảnh tab Dự án (27/10): "Review, nâng cấp và điều chỉnh giao diện đẹp và tinh tế hơn, phần cos ±0.000 phải là Ghi chú, các thông tin nào không
thuộc phần dự án thì bỏ ra. Thêm chức năng lưu lại toàn bộ thông tin của một dự án làm việc với tool, chỉ cần người dùng tool dùng ở máy khác load lại thông
tin dự án đó thì sẽ có đủ các thiết lập tool như máy kia; có thêm nút đưa về trạng thái mặc định của tool."

## Tab Dự án (chốt khi code)

- **Chỉ thông tin của dự án**:
  - các ô: Tên công trình, Chủ đầu tư, Địa điểm, **Ghi chú** (nhiều dòng, thay ô "Cos ±0.000 =");
  - kiểu ô: nhãn nhỏ phía trên ô nhập, trong một thẻ "Thông tin dự án".
- **Bỏ ra khỏi tab**:
  - "Đơn vị thiết kế" và "Người vẽ" thuộc hồ sơ công ty / cá nhân, chuyển sang ⚙ Tiêu chuẩn › **7. Khung tên** (`ProjectSettings.TitleBlock`, thêm trường có mặc định → không tăng version).
    Ô khung tên lấy giá trị ở ⚙ Tiêu chuẩn, để trống thì lấy giá trị cũ của dự án (`TitleBlockSettings.Pick`, bản vẽ trước 27/10).
  - Thẻ "Các bước tiếp theo" (hướng dẫn, không phải thông tin dự án).
- **Dữ liệu**: `tpa.project` lên **schema 3**. Migration 2 → 3: `info.zeroElevation` thành dòng đầu của `info.note` ("Cos ±0.000 = …"). Giữ `company` / `author`
  trong dữ liệu dự án để khung tên cũ còn đúng.

## Hồ sơ dự án `.tpaproj` (Core `Persistence/ProjectPackage.cs`, test `ProjectPackageTests`)

- **Cách bấm**: thẻ "Hồ sơ dự án" có nút **⤓ Lưu hồ sơ…** (`TPA_PROJECT_EXPORT`), **⤒ Nạp hồ sơ…** (`TPA_PROJECT_IMPORT`) và **↺ Về mặc định của tool** (`TPA_PROJECT_RESET`).
- **Nội dung file** (JSON, `format = tpa.package`, v1):
  - mọi bản ghi TP-Arch trong Named Objects Dictionary của bản vẽ (khóa `TPA_…`):
    - thông tin dự án + tầng + lưới;
    - ⚙ Tiêu chuẩn;
    - kiểu tường / cửa / cột / dầm / sàn, lanh tô;
    - kịch bản bản vẽ;
    - lưới dùng lần cuối;
    - các loại sau này cũng tự vào;
  - TRỪ bản ghi riêng từng file: `TPA_INDEX` (mục lục vân tay), `TPA_CHANGELOG` (nhật ký đối tác);
  - mỗi bản ghi giữ nguyên phong bì (loại + schema + dữ liệu) → máy nạp tự chạy migration của từng loại;
  - thư viện cá nhân `%AppData%\TPArch\…` (thư viện cửa, đồ nội thất, ký hiệu cos / tag, mẫu lưới, ui.json): mỗi file base64, tối đa 50 MB / file, bỏ thư mục `Backups`.
- **Lưu**: chọn chỗ lưu, gợi ý tên = tên công trình (bỏ ký tự cấm), cùng thư mục bản vẽ. Tab đang sửa dở chưa Lưu → báo, hồ sơ lấy bản đã lưu.
- **Nạp**:
  - hiện mô tả hồ sơ → hỏi `[Nạp/Hủy]`;
  - nếu hồ sơ có thư viện, hỏi thêm `[Thêm file chưa có/Ghi đè cả file trùng tên/Bỏ qua]`;
  - **tự sao lưu** thiết lập hiện tại vào `%AppData%\TPArch\Backups\<tên> <ngày giờ>.tpaproj` (kèm thư viện nếu chọn Ghi đè);
  - ghi các bản ghi vào bản vẽ, thay bản ghi cùng khóa; đối tượng đã vẽ giữ nguyên;
  - tab + kho kiểu nạp lại (`ISettingsService.RaiseChanged` thêm vào Abstractions, `ProjectService.RaiseChanged`);
  - nhắc ⟳ Cập nhật tất cả / Áp dụng lại cho tường để vẽ lại theo thiết lập mới.
  - Chỉ ghi file có đường dẫn tương đối an toàn (không tuyệt đối, không "..", không ổ đĩa).
  - Hồ sơ của bản TP-Arch mới hơn → báo cập nhật tool.
- **Về mặc định**:
  - hỏi (mặc định Không) → tự sao lưu → bỏ ⚙ Tiêu chuẩn (`TPA_SETTINGS`, mặc định lấy lại từ `standards/`) + kịch bản bản vẽ (`TPA_VIEWTEMPLATES`);
  - GIỮ thông tin dự án, tầng, lưới, kiểu tường / cửa / cấu kiện và mọi đối tượng (bỏ kiểu đang dùng sẽ làm đối tượng mất kiểu);
  - muốn lấy lại: Nạp hồ sơ… → file sao lưu.

## Thử tay

F 524–532 (`docs/user-guide/test-autocad-2021.md`).
