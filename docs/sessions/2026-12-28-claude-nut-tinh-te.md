# 2026-12-28 — Claude Code (Claude 1) — nút icon nét mảnh, một tab Vẽ

Nhánh: `claude1/nut-tinh-te` (nền `thu-nghiem` sau #186) → `thu-nghiem`. Spec: `docs/specs/ui/icon-tabs.md`, ADR-0037. Máy thứ hai của người dùng (chỉ có AutoCAD 2021).

## Người dùng yêu cầu
- 28/12, kèm ảnh tab Vẽ của bản 0.6.3 đang dùng: "tôi muốn điều chỉnh để các tab không còn phân chia ra mặt bằng, mặt đứng, mặt cắt nữa vì người dùng có thể thay đổi chức năng đó nhanh dưới thanh command, các nút icon
  nên điều chỉnh lại tinh tế hơn như kiểu này, cho tôi xem lại demo".
- Xem demo xong: "DUYỆT DEMO". Demo: `docs/reference/kieu-f/demo.html`.
- Rồi: "Chốt ba điều, đổi thử ở hàng nút trên cùng của demo: 1.một tab Vẽ 2.gom thành nhóm Chuẩn hóa như ảnh 3.bỏ Hàng kiểu hay dùng".

## Người dùng đã chốt
- Bỏ hàng Bằng · Cắt · Đứng ở đầu tab; đổi hình bằng M / C / D trên dòng lệnh.
- Icon nét mảnh, chữ nhỏ mờ, không nền, tên nhóm ở cột trái (dáng kiểu D đã chọn 18/12), thay nút hình to của kiểu E (AI tự chốt 24/12).
- Một tab Vẽ; nút lấy từ nét CAD gom vào nhóm Chuẩn hóa (sáu nút, đúng ảnh); bỏ hàng kiểu hay dùng dưới nút Tường, Cửa, Đồ nội thất.

## Đã làm
- **Một tab Vẽ**: tường, cửa, kết cấu, nội thất, sàn, trần, chuẩn hóa, sửa. Palette 370 × 660 px là thấy hết, không lăn chuột.
- **Bộ icon mới** (Core `ToolIcons`): nét chính 1,3 px, nét phụ mờ; mỗi icon là hình của thứ sẽ vẽ ra; nút lấy từ nét, từ block có bốn góc ngắm. Icon thanh tab, đầu khung nét lại cho cùng bộ.
- **Bỏ hàng kiểu hay dùng** (có từ 24/12, chưa phát hành). Kiểu vẫn chọn trên bảng nhỏ lúc đang vẽ: ô Kiểu tường, năm ô mã cửa, năm ô món đồ, hàng ô hình của cấu kiện mặt cắt.
- **Tab Bản vẽ, Ghi chú, Hồ sơ, Đối tác** cùng dáng; mẫu phòng là hàng tên bấm được; icon nhập, xuất, lưu lên đầu khối.
- **Thanh tab chỉ icon**; nút ở góc phải đầu khung hiện, ẩn tên tab, nhớ trên máy.
- **Thanh cuộn nằm trong lề phải**: hiện ra không đẩy nút xuống hàng.
- Hình đang vẽ (mặt bằng / cắt / đứng) chỉ nhớ trong phiên: mở AutoCAD lần sau về mặt bằng, vì trên tab không còn chỗ báo.
- Bỏ `ToolPictures`, `PictureButton`, `ToolPictureView`, `TileGrid`, `DrawViewSwitch`, `FurnitureStrip`.
- **Gõ số mà tay chạm chuột đúng lúc Enter thì số vẫn đúng** (tường gõ 4000 từng ra 4015): lộ ra khi chuột thật của người dùng lướt qua cửa sổ thử. Core `TypedPoint`, robot có bước `rung`.
- Robot: kịch bản dùng tên tab mới, đổi hình bằng cách gõ C / D / M (`_sang-cat`, `_sang-dung`, `_sang-bang`); `nut` ưu tiên nút thật trước chữ trên dòng lệnh của AutoCAD.

## Tự chốt (người dùng đổi lại được)
- Tab nhớ từ bản trước (Kiến trúc, Nội thất, Tường, Cửa…) mở về tab Vẽ.
- Nút "cột, dầm, sàn" ở tab Bản vẽ ghi ngắn là "Kết cấu".
- Bảng nhỏ của đồ nội thất và chỉ trần vẫn có ô chọn hình (Bằng · Đứng · Bên; Mặt bằng | Mặt cắt).

## Kiểm tra
- Core: 4690 bài đạt. Bản dựng AutoCAD 2021 và 2025 không lỗi.
- AutoCAD 2021 thật (robot), bản cuối: `tab-cong-cu` 34 điểm; vẽ và sửa cửa, tường, sàn, dầm, chỉ, len, đồ, trần trên mặt cắt và mặt đứng (26 kịch bản); `go-so-rung-tay` 4 điểm. Tất cả đạt.
- `than-cua-2` hỏng một lần khi chuột thật của người dùng lướt qua cửa sổ thử (gõ 4000 ra 4015): lỗi thật của tool, đã sửa, chạy lại đạt.
- Chạy tiếp các kịch bản cũ khác (đặt đồ, đặt cửa, tường, bộ triển khai, bảng): kết quả ghi ở PR.
- Chưa thử: AutoCAD 2025 thật, chuột thật, bản vẽ thật.

## Việc tiếp
Dán, chèn cả nhà sang bản vẽ khác (nhánh `claude1/dan-nha`), rồi trích đoạn lấy từ mặt cắt, mặt đứng (nhánh `claude1/trich-mat-cat`).
