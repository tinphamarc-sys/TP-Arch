# 2026-12-16 — Claude — Bảng cửa tỷ lệ 1/50 A4

**Nhánh:** `claude/bang-cua-ty-le` (nền main ced0ae5 = 0.4.6)

## Người dùng yêu cầu

"nâng cấp nút thông kê cửa có thêm lựa chọn tỷ lệ, hiện tại bảng tạo ra đang là tỷ lệ 1/100, bảng đặt trong khung a3, tôi muốn có thêm lựa chọn tỷ lệ 1/50 đặt trong khung a4,
tỷ lệ 1/50 để mặc định, 1/100 sẽ là lựa chọn chuyển qua dưới thanh command, yêu cầu khi giảm tỉ lệ chỉ giảm những thứ xung quanh (kí hiệu, khung, chữ, nét, ...) còn model cửa
vẫn phải đúng kích thước"

## Người dùng đã chốt (3 câu — spec `docs/specs/project/door-board.md` câu B9)

1. A4 **ngang** (297 × 210). 2. Lề bảng trong A4 **15 mm giấy** (30 như A3 thì cửa 2,4 m chạm hàng KÍ HIỆU). 3. **Luôn 1/50 mỗi lần, gõ T đổi** — cố ý không nhớ lần trước
(ngoại lệ AGENTS mục 22).

## Đã làm

- Core `Project/DoorBoards.cs`: `DoorBoardRules.NewBoardScale` / `AltScale`, `PaperA3` / `PaperA4`, `PaperSize`, `PaperFor`, `ScaleLabel`, `ToggleScale`; `Layout(…, paper)`
  dùng khổ + lề theo khổ (khung, lề, cột, khoảng giữa các khung); `DoorBoard.Paper` (JSON `paper`, Order 9, tùy chọn — JSON cũ / trống → A3, không tăng schema), `UseScale`.
- Module Project: `DoorBoardJig` thêm từ khóa `T` (`AddKey`, chữ tắt đứng đầu) — Sampler trả OK khi gõ từ khóa; lệnh `TPA_DOOR_BOARD` lặp `ed.Drag`: từ khóa → đổi tỷ lệ,
  tạo jig mới tại `jig.At` (hình tạm vẽ lại ngay). `DoorBoardService.Render` truyền `board.Paper` cho `Layout` (⟳ / tự theo giữ khổ của bảng). Thông báo xong ghi "1/50 A4".
- Hình cửa (mặt đứng, mặt bằng) vẫn kích thước thật; khung / chữ / ký hiệu cửa / cos / khoảng dim / tỷ lệ nét theo mm giấy × tỷ lệ; kiểu dim `M-Dim_1.50`.
- Test `DoorBoardsTests`: khung A4 1/50 (14850 × 10500, lề 750), cửa cùng cỡ ở hai tỷ lệ, cửa 2,7 m dưới hàng KÍ HIỆU, mặc định + đổi T, JSON cũ → A3. Core 2376 xanh;
  build module Project cho AutoCAD 2021 + 2025 xanh.

## Chưa kiểm

- AutoCAD: chưa chạy thử (AutoCAD của người dùng đang mở — không chạy bản thử song song). Mục F 1808–1812.
- BC2 (đổi tỷ lệ / khổ của bảng ĐÃ vẽ trên mini panel bảng) vẫn chưa làm.
