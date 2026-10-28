# Thao tác vẽ nhanh: phím tắt, phím trong lệnh, hình tạm, mini panel (27/10)

Người dùng gửi ảnh tab Tường + đặt cửa (27/10):
- thao tác dùng liên tục nên gán được phím tắt như lệnh tắt AutoCAD;
- kiểu tường nhiều chữ, khó phân biệt — nên có hình cấu tạo;
- nút chính / phụ phải phân rõ bằng màu;
- nét ảo khi vẽ phải khác nét thật;
- phím phải trong tầm tay như CAD / Revit: Space kết thúc; Enter và mũi tên quá xa;
- Tab đổi đường vẽ mà nét ảo không nhảy;
- mini panel nhảy lung tung;
- bước kéo cửa không khớp số trên dim;
- Tab khi đặt cửa = gõ khoảng cách ngay trên dim cạnh nách.

Người dùng yêu cầu chuẩn hóa như chuyên gia và lưu thành quy tắc chung (AGENTS.md "Nguyên tắc giao diện" mục 16–19).

## 1. Hai tầng phím tắt (bảng ⌨ Phím tắt ở đầu palette, lệnh `TPA_SHORTCUTS`)

- **Gõ tắt lệnh** — như AutoCAD:
  - mỗi lệnh có nút ribbon gán được 1–8 chữ / số;
  - mặc định:

    | Gõ tắt | Lệnh | Gõ tắt | Lệnh |
    | --- | --- | --- | --- |
    | TT | vẽ tường | DM | dầm |
    | CC | cửa | SN | sàn |
    | TC | tách | PG | phòng |
    | GT | gộp | VT | vẽ trục |
    | F1 | bo / vát tường (FILLET) | BD | bo góc đặc | LT / XT | lên / xuống tầng |
    | CT | cột | | |

  - Ghi vào **acad.pgp** trong một khối riêng có đánh dấu, ở CUỐI file (gõ tắt cuối file thắng), rồi nạp lại (`RE-INIT` 16).
  - Phần của AutoCAD giữ nguyên từng byte (đọc / ghi Latin-1); khối TP-Arch chỉ chữ không dấu.
  - Trùng gõ tắt sẵn của AutoCAD → cảnh báo vàng "đè lệnh …", vẫn lưu được.
  - Trùng nhau / sai dạng → lỗi đỏ, không lưu.
  - Máy mới / vừa nạp hồ sơ dự án (shortcuts.json nằm trong %AppData%\TPArch nên đi theo `.tpaproj`) → lúc khởi động tự ghi lại khối.
- **Phím một chạm trong lệnh**:
  - phím bị chặn trước AutoCAD (`KeyHook`), không cần Enter;
  - mặc định ở vùng tay trái trên bàn phím (tay phải giữ chuột — như vẽ CAD):

    | Thao tác | Phím mặc định | Dùng ở |
    | --- | --- | --- |
    | Đổi đường vẽ | Tab | tường |
    | Lật phía / bản lề | F | tường, cửa |
    | Mở vào / ra | V | cửa |
    | Gõ khoảng cách | Tab | cửa |
    | Hút giữa | G | cửa |
    | Thông số riêng | T | cửa |

  - Mũi tên vẫn dùng được cho cửa (thói quen cũ).
  - **Space / Enter = xong, Esc = hủy — không gán được** (giống mọi lệnh CAD).
  - Hai thao tác trong cùng một lệnh không được trùng phím.
- Lưu: `%AppData%\TPArch\shortcuts.json`. Core `TPArch.Core.Shortcuts` (ShortcutSet, ShortcutRules, ToolActions — test `ShortcutTests`); Cad
  `TPArch.Cad.AutoCAD.Shortcuts.ToolShortcuts`; bảng `TPArch.UI.Shortcuts.ShortcutsDialog`.

## 2. Vẽ tường

- Hình tạm = **nét đứt màu cam** (ACI 30, nét 8 px / khe 5 px theo độ phóng — Core `Dashes`), có cả hai đầu tường.
  - Chạy theo con trỏ ngay từ đoạn đầu (trước đây chỉ khi vẽ cung).
  - Vẽ trong PointMonitor (`DrawTentative`).
- Tab / F / đổi trên mini panel → hình tạm vẽ lại ngay (dịch con trỏ 1 điểm ảnh).
- Space = xong (không còn chặn Space để lật).

## 3. Đặt / sửa cửa

- Hình cửa tạm màu cam (khác nét thật).
- Phím: F lật, V vào / ra, G hút giữa, T thông số, **Tab = ô gõ số đè lên dim tạm phía nách gần con trỏ**.
  - Trong ô: Enter áp, Tab sang nách bên kia, Esc thôi.
  - Gửi từ khóa `_Distance` vào lệnh, `DimInputBox.Ask`.
- **Bước kéo làm tròn khoảng cách tới nách GẦN HƠN** — đúng số người dùng đang nhìn (`OpeningPlacementSolver`, test
  `Solve_Rounds_Clearance_To_Nearer_Jamb`).
- Space = xong (sửa cửa: Space = giữ chỗ).

## 4. Mini panel cố định

- Mọi mini panel hiện ở CÙNG một chỗ: chỗ người dùng kéo tới gần nhất (nhớ `ui.json` panelLeft / panelTop).
- Chưa kéo lần nào → lần đầu cạnh con trỏ, rồi đứng yên cả phiên.
- Đang hiện thì không tự dời.

## 5. Giao diện tab (thứ bậc nút)

- `Tpa.Button.Primary` (nền cam đặc) = MỘT thao tác chính mỗi nhóm: Vẽ tường, Đặt cửa.
- `Tpa.Button` = nút phụ (icon + 1–2 chữ).
- `Tpa.IconButton` = thao tác sửa (Tách, Gộp, Bo góc, Trim, Xóa) — tên khi rê chuột.
- `Tpa.Button.Good` không còn chữ xanh.
- Kiểu tường:
  - **hình cấu tạo thu nhỏ** (`WallTypeSwatch`: lõi gạch chéo + trát, cùng tỷ lệ 300 mm = cao ô) + mã + bề dày tổng;
  - mô tả dài chuyển vào chú thích rê chuột;
  - mini panel tường dùng cùng hình.
- Dòng phím trong lúc vẽ dưới tab Tường / Cửa lấy từ bảng Phím tắt.

## Thử tay

F 550–566 (`docs/user-guide/test-autocad-2021.md`).

## Lệnh theo nhịp AutoCAD (người dùng chốt 28/10 — AGENTS.md mục 21)

- Lệnh sửa đối tượng của tool đi đúng nhịp lệnh AutoCAD cùng việc: gõ tắt = gõ tắt AutoCAD + `1` (F1 = FILLET tường; dự kiến TR1, EX1, O1, M1, CO1, MI1…),
  chọn lần lượt đối tượng → gõ số (Enter giữ số cũ), từ khóa cùng nghĩa, rê chuột lên đối tượng thì nét tim sáng cam, xem trước kết quả trước khi bấm.
- Đổi gõ tắt mặc định → `ShortcutSet.CurrentVersion` tăng + migration bộ đã lưu (v2 28/10: BG → F1 nếu người dùng chưa đổi; thêm BD).

