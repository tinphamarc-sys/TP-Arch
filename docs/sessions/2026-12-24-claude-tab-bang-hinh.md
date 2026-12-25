# 2026-12-24 — Claude Code (Claude 1) — tường khép góc, tab bằng hình

Nhánh: `claude1/tuong-khep-goc` (nền PR #168), rồi `claude1/tab-bang-hinh` (nền nhánh trước) → `thu-nghiem`.

## Người dùng yêu cầu
- "Hãy đóng vai là một người dùng tool … thiết kế các tab, minitab giao diện trực quan, tinh tế, gọn gàng, nhiều hình, icon, ít chữ, người dùng nhìn vào là thao tác nhanh để vẽ nhanh được ngay."
- "Tôi cho phép bạn, tùy chỉnh lại tool tùy ý bạn, miễn sao đạt được hiệu quả công cụ triển khai bản vẽ hiệu quả và thân thiện với người dùng nhất có thể."
- Mọi công cụ vẽ được tự do ở mặt bằng, mặt cắt, mặt đứng (vd. dầm, sàn trên mặt cắt). Mọi đối tượng tool vẽ ra sửa tự do bằng mọi cách, tool không chặn, không hoàn lại. → AGENTS mục 36, 37.
- In PDF và file đối tác: làm sau cùng.

## Đã làm
- **Tường khép góc**: vẽ về điểm đầu là tường kín (Core `WallPath.CloseLoop`), cả khi hụt không quá bề dày; kéo đầu tường về điểm đầu cũng khép.
- **Tab bằng hình** (ADR-0035, spec `ui/picture-tabs.md`): 10 tab theo thứ tự làm hồ sơ, có tên; mỗi nút một hình (Core `ToolPictures`); hàng "vẽ ngay" (`QuickStrip`); mặt bằng theo nội dung, mẫu phòng, mẫu
  dự án thành thẻ; thông tin dự án là khung tên gõ thẳng; xóa mẫu có Hoàn tác (`Toasts.Undoable`).
- Sửa lỗi gặp khi đi thử: mặt bằng lát sàn / trần không có ô gạch (thứ tự đặt mẫu hatch); chữ "template" còn sót; tên tab cũ trong lời nhắc.
- Robot: rê chuột lên thẻ như chuột thật, gõ chữ hoa đúng thứ tự; bốn kịch bản mới.

## Tự chốt (người dùng đổi lại được)
- Tab Vẽ tách thành Kiến trúc + Nội thất; Triển khai thành Bản vẽ + Ghi chú; Xuất bản đổi tên Hồ sơ. "Từ nét / Từ block" về cạnh nút vẽ cùng loại.
- Hàng "vẽ ngay" xếp theo thứ tự thư viện, không đảo chỗ khi dùng; không có nút thêm kiểu ở đó.
- Xóa mẫu phòng: xóa luôn + Hoàn tác 8 giây, không hỏi lại.

## Kiểm tra
- Core 3153 test xanh; build 2021 + 2025 không lỗi.
- AutoCAD 2021 thật: 10 kịch bản robot đạt hết 141/141 mục — mới: `the-mau` 14, `tab-bang-hinh` 22, `mat-bang-noi-dung` 4, `tuong-khep-goc` 7; chạy lại: `trien-khai-phong` 8, `thiet-lap-bo` 16, `dat-cua` 7, `keo-cua` 17, `cua-roi-tuong` 23, `phong-net-cad` 23.
- Chưa kiểm: palette hẹp 300 px, nhập / xuất file mẫu, ô vẽ ngay với đồ lấy từ thư viện .dwg.

## Tìm ra (chưa sửa)
- Đặt phòng ở chỗ chưa khép kín: AutoCAD bật hộp thoại tiếng Anh "A closed boundary cannot be determined".
- Đầu tường chạm giữa đoạn đầu của chính nó: chưa tự nối chữ T.
