# Tab Dự án gọn lại + Hồ sơ dự án (.tpaproj) + Khôi phục gốc (27/10)

> **Từ V5 (07/12): "Hồ sơ dự án" thành "Template dự án"** — spec `docs/specs/ui/free-drawing.md` mục "V5". Cùng file `.tpaproj`, cùng tên lệnh, nhưng: template nằm trong
> danh sách trên máy, nạp qua bảng TICK NHÓM (gộp theo mã, không xóa trắng), không mang thông tin dự án / lưới / bản ghi riêng từng file / thiết lập cá nhân (phím tắt…),
> thư viện chỉ THÊM. Phần "Hồ sơ dự án" và "Khôi phục gốc" bên dưới là mô tả bản 27/10 — giữ để hiểu file cũ (vẫn nhập được).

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

- **Cách bấm** (gọn lại 27/10 lần 2): thẻ "Hồ sơ dự án" có 3 nút icon + 1 chữ: **Xuất** (`TPA_PROJECT_EXPORT`), **Nạp** (`TPA_PROJECT_IMPORT`), **Gốc** (`TPA_PROJECT_RESET`,
  khôi phục thiết lập gốc).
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
- **Thư mục mở sẵn** (chốt 27/10, quy tắc chung AGENTS.md mục 13): hộp Xuất / Nạp mở ở thư mục xuất / nạp lần trước (nhớ ở `%AppData%\TPArch\recent-folder.txt`,
  riêng từng máy, không vào hồ sơ) → thư mục bản vẽ. Nạp chọn sẵn file `.tpaproj` mới nhất trong thư mục đó (`ProjectPackages.PickFolder` / `NewestPackage`).
- **Xuất**: gợi ý tên = tên công trình (bỏ ký tự cấm). Tab đang sửa dở chưa Lưu → báo, hồ sơ lấy bản đã lưu.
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

## Giao diện tab (sửa 27/10 lần 2, người dùng góp ý ảnh)

- Nút Lưu ở đáy tab làm quy trình ngược → bỏ thanh Lưu / Bỏ thay đổi. **Lưu = icon bên phải tên tab** (`TabHeader.Actions`): mờ khi không có gì để lưu,
  màu nhấn khi có thay đổi. Tab Chú thích cũng vậy. "Bỏ thay đổi" bỏ hẳn (ít tác dụng).
- Chữ gọn: mô tả tab "Thông tin và hồ sơ dự án."; thẻ Hồ sơ một dòng "Mang toàn bộ thiết lập sang máy khác."; lời nhắc dòng lệnh ngắn.

## Thử tay

F 524–532, 533–538 (`docs/user-guide/test-autocad-2021.md`).
